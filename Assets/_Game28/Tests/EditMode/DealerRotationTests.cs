using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using Game28.Game;
using NUnit.Framework;

namespace Game28.Tests
{
    public class DealerRotationTests
    {
        static IEnumerator NoWait(float seconds) { yield break; }

        sealed class DealerLog : ITableListener
        {
            public readonly List<int> Dealers = new List<int>();
            public readonly List<int> Redeals = new List<int>();
            public bool Idle => true;
            public void OnEvent(TableEvent e)
            {
                if (e.type == Ev.RoundStart) Dealers.Add(e.dealer);
            }
        }

        static void Drive(IEnumerator root, Func<bool> done, int maxSteps = 5_000_000)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            for (int i = 0; i < maxSteps && !done(); i++)
            {
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                else { stack.Pop(); if (stack.Count == 0) return; }
            }
            Assert.IsTrue(done(), "the table stopped making progress");
        }

        [Test]
        public void TheDealPassesOneSeatEachDealSoEverySeatOpensEquallyOften()
        {
            var kinds = Enumerable.Repeat(TableSession.SeatKind.Bot, 4).ToArray();
            var session = new TableSession(kinds, new[] { "A", "B", "C", "D" }, () => RuleSet.Standard(), 11) { Wait = NoWait };
            var log = new DealerLog();
            session.AddListener(0, log);
            Drive(session.Run(), () => log.Dealers.Count >= 80);
            // a cancelled deal is dealt again by the same dealer; otherwise the next seat deals
            int seen = 0;
            for (int i = 1; i < log.Dealers.Count; i++)
            {
                int step = (log.Dealers[i] - log.Dealers[i - 1] + 4) & 3;
                Assert.That(step, Is.EqualTo(0).Or.EqualTo(1), "the dealer moves by one seat or stays after a cancelled deal");
                if (step == 1) seen++;
            }
            Assert.Greater(seen, 50);
            for (int s = 0; s < 4; s++) Assert.Greater(log.Dealers.Count(d => d == s), 10, "seat " + s + " dealt");
        }

        [Test]
        public void ADifferentSeedStartsWithADifferentDealer()
        {
            var starts = new HashSet<int>();
            for (int seed = 0; seed < 40; seed++)
            {
                var kinds = Enumerable.Repeat(TableSession.SeatKind.Bot, 4).ToArray();
                var session = new TableSession(kinds, new[] { "A", "B", "C", "D" }, () => RuleSet.Standard(), seed) { Wait = NoWait };
                var log = new DealerLog();
                session.AddListener(0, log);
                Drive(session.Run(), () => log.Dealers.Count >= 1);
                starts.Add(log.Dealers[0]);
            }
            Assert.AreEqual(4, starts.Count);
        }

        [Test]
        public void TheSessionKeepsTheChosenOpponentLevel()
        {
            var kinds = new[] { TableSession.SeatKind.Human, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot };
            var session = new TableSession(kinds, new[] { "You", "B", "C", "D" }, () => RuleSet.Standard(), 3, null, BotLevel.Beginner);
            Assert.AreEqual(BotLevel.Beginner, session.Level);
        }
    }
}
