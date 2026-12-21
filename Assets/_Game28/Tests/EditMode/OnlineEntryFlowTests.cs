using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using Game28.Game;
using Game28.Game.Money;
using Game28.Game.Net;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>The table's side of the entries: which game is being played, when a round counts as finished, and the hold before each new game.</summary>
    public class OnlineEntryFlowTests
    {
        sealed class Watch : ITableListener
        {
            public int RoundStarts, RoundEnds;
            public bool Idle => true;
            public void OnEvent(TableEvent e)
            {
                if (e.type == Ev.RoundStart) RoundStarts++;
                if (e.type == Ev.RoundEnd) RoundEnds++;
            }
        }

        static IEnumerator NoWait(float seconds) { yield break; }

        static TableSession NewSession(bool single, bool humanAtSeat0 = false, int seed = 11)
        {
            var kinds = Enumerable.Repeat(TableSession.SeatKind.Bot, 4).ToArray();
            if (humanAtSeat0) kinds[0] = TableSession.SeatKind.Human;
            var s = new TableSession(kinds, new[] { "A", "B", "C", "D" }, () => { var r = RuleSet.Standard(); if (single) r.Mode = MatchMode.Single; return r; }, seed) { Wait = NoWait };
            return s;
        }

        /// <summary>Runs the session until <paramref name="until"/> is true or it ends. Returns whether it ended by itself.</summary>
        static bool Drive(TableSession s, Func<bool> until, Action each = null)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(s.Run());
            for (long i = 0; i < 20_000_000; i++)
            {
                each?.Invoke();
                if (until()) return false;
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                else { stack.Pop(); if (stack.Count == 0) return true; }
            }
            Assert.Fail("the session stopped making progress");
            return false;
        }

        [Test]
        public void EveryScoredRoundIsReportedWithTheNumberOfItsGame()
        {
            var s = NewSession(single: true);
            var w = new Watch();
            s.AddListener(0, w);
            var seen = new List<int>();
            s.RoundFinished = n => seen.Add(n);
            s.NextGameGate = _ => TableSession.Gate.Go;
            Drive(s, () => w.RoundEnds >= 4);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, seen, "a Single Round is one game, so each round starts the next number");
        }

        [Test]
        public void ASeveralRoundGameKeepsItsNumberUntilItIsOver()
        {
            var s = NewSession(single: false);
            var w = new Watch();
            s.AddListener(0, w);
            var seen = new List<int>();
            s.RoundFinished = n => seen.Add(n);
            s.NextGameGate = _ => TableSession.Gate.Go;
            Drive(s, () => seen.Count >= 40);
            Assert.AreEqual(1, seen[0]);
            for (int i = 1; i < seen.Count; i++) Assert.IsTrue(seen[i] == seen[i - 1] || seen[i] == seen[i - 1] + 1, "numbers only go up by one");
            Assert.Greater(seen.Last(), 1, "40 rounds are more than one game");
            Assert.Greater(seen.Count(n => n == 1), 1, "the first game took several rounds");
        }

        [Test]
        public void TheNextGameIsHeldUntilTheGateSaysGo()
        {
            var s = NewSession(single: true);
            var w = new Watch();
            s.AddListener(0, w);
            int asked = 0, startsWhenAsked = -1;
            s.NextGameGate = n =>
            {
                asked++;
                if (startsWhenAsked < 0) startsWhenAsked = w.RoundStarts;
                Assert.AreEqual(2, n, "the first game needs no gate");
                return asked < 50 ? TableSession.Gate.Wait : TableSession.Gate.Go;
            };
            Drive(s, () => w.RoundStarts >= 2);
            Assert.GreaterOrEqual(asked, 50);
            Assert.AreEqual(1, startsWhenAsked, "no deal was started while it waited");
        }

        [Test]
        public void ACloseAnswerEndsTheTable()
        {
            var s = NewSession(single: true);
            var w = new Watch();
            s.AddListener(0, w);
            s.NextGameGate = _ => TableSession.Gate.Close;
            bool ended = Drive(s, () => false);
            Assert.IsTrue(ended, "the table's coroutine finished");
            Assert.AreEqual(1, w.RoundStarts, "and no second game was dealt");
        }

        [Test]
        public void ATableWithNoGateGoesStraightOn()
        {
            var s = NewSession(single: true);
            var w = new Watch();
            s.AddListener(0, w);
            Drive(s, () => w.RoundEnds >= 3);
            Assert.AreEqual(3, w.RoundEnds);
        }

        [Test]
        public void ATableOpenedAgainKeepsItsGameNumberAndIsNotGatedBeforeItsFirstDeal()
        {
            var s = NewSession(single: false);
            var w = new Watch();
            s.AddListener(0, w);
            s.Restore(2, 1, 5, 3, 4);
            bool gateUsed = false;
            s.NextGameGate = _ => { gateUsed = true; return TableSession.Gate.Go; };
            int first = -1;
            s.RoundFinished = n => { if (first < 0) first = n; };
            Drive(s, () => first > 0);
            Assert.AreEqual(4, first, "still game 4");
            Assert.IsFalse(gateUsed, "the game that was open is not a new game");
        }

        [Test]
        public void APersonWhoLetTheReadyTimeRunOutIsNoted()
        {
            var s = NewSession(single: true, humanAtSeat0: true);
            s.TurnSeconds = 0.0005f; // nobody answers: the turn timer plays seat 0
            s.ReadySeconds = 45f;
            double now = 0;
            s.Seconds = () => now;
            var w = new Watch();
            bool timedOut = false;
            s.NextGameGate = _ => { timedOut = s.ReadyTimedOut[0]; return TableSession.Gate.Close; };
            Drive(s, () => false, () => now += 0.5);
            Assert.IsTrue(timedOut, "seat 0 never tapped Ready");
            Assert.IsFalse(s.ReadyTimedOut[1], "computer seats are always ready");
        }

        [Test]
        public void ASnapshotCarriesTheGameNumberAndTheEntry()
        {
            var snap = new HostSnapshot { code = "KQPM", matchNo = 3, entryKey = "KQPM-3", entryKind = "coins", dealFinished = true, names = new[] { "a", "b", "c", "d" }, savedAt = HostSnapshot.NowMs };
            var back = UnityEngine.JsonUtility.FromJson<HostSnapshot>(UnityEngine.JsonUtility.ToJson(snap));
            Assert.AreEqual(3, back.matchNo);
            Assert.AreEqual("KQPM-3", back.entryKey);
            Assert.AreEqual("coins", back.entryKind);
            Assert.IsTrue(back.dealFinished);
            Assert.AreEqual(1, new HostSnapshot().matchNo, "a snapshot from before the economy reads as game 1 with no entry");
            Assert.AreEqual("", new HostSnapshot().entryKey);
        }
    }
}
