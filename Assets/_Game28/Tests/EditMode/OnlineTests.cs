using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Game28.Core;
using Game28.Game;
using Game28.Game.Net;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>
    /// A real match over the internet through Firebase (needs a network connection and the project's database), so it only runs when asked for
    /// by name: the Online category is Explicit. It checks the whole path a phone uses: open a table, join by the 4-letter code, start, play a round
    /// with every message going through the database, and see the same result on both sides.
    /// </summary>
    [Explicit("Uses the internet and the project's Firebase database"), Category("Online")]
    public class OnlineTests
    {
        static IEnumerator NoWait(float seconds) { yield break; }

        [Test]
        public void ATableOpenedOnlineIsJoinedByCodeAndARoundIsPlayed()
        {
            Fb.Log = s => UnityEngine.Debug.Log("[online] " + s);
            var clock = Stopwatch.StartNew();
            void Pump(Action a, int limitSeconds, Func<bool> done, string what)
            {
                while (!done())
                {
                    a();
                    Thread.Sleep(15);
                    Assert.Less(clock.Elapsed.TotalSeconds, limitSeconds, "timed out waiting for " + what);
                }
            }

            var net = new FirebaseHost();
            string failed = null;
            net.Failed += why => failed = why;
            var room = new HostRoom(net, "host-device", "Host");
            string code = null;
            net.Opened += c => code = c;
            Pump(room.Poll, 30, () => code != null || failed != null, "the table to open");
            Assert.IsNull(failed, failed);
            Assert.AreEqual(4, code.Length);

            TestPlayer guest = null;
            TableSession session = null;
            ClientRoom client = null;
            string guestFailure = null;
            var join = new FirebaseJoin(code);
            client = new ClientRoom(join, "guest-device", "Guest", 1, (seat, names) =>
            {
                guest = new TestPlayer(seat, () => session, 5) { Send = a => client.SendAction(a) };
                return guest;
            });
            client.HostLeft += why => guestFailure = why;
            Action both = () => { room.Poll(); client.Poll(); };
            net.Connected += id => UnityEngine.Debug.Log("[online] host saw connection " + id);
            net.Received += (id, m) => UnityEngine.Debug.Log("[online] host got " + id + ": " + (m.Length > 80 ? m.Substring(0, 80) : m));
            join.Connected += () => UnityEngine.Debug.Log("[online] guest connected");
            join.Disconnected += () => UnityEngine.Debug.Log("[online] guest disconnected: " + join.Failure);
            Pump(both, 60, () => room.People.Count == 2, "the guest to appear in the lobby (joined=" + join.IsConnected + ", failure=" + join.Failure + ")");
            Assert.IsNull(guestFailure, guestFailure);

            session = room.Start(() => RuleSet.Standard(), 7);
            session.Wait = NoWait;
            int hostSeat = room.HostSeat;
            var host = new TestPlayer(hostSeat, () => session, 3);
            host.Send = a => session.Submit(hostSeat, a);
            session.AddListener(hostSeat, host);

            var root = session.Run();
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            Pump(() =>
            {
                both();
                if (stack.Count == 0) return;
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                else stack.Pop();
            }, 170, () => host.Results.Count >= 1 && guest != null && guest.Results.Count >= 1, "a round to finish on both phones");

            Assert.IsNotNull(guest, "the guest got its seat");
            CollectionAssert.IsEmpty(guest.Leaks, "the guest learned something it must not know");
            CollectionAssert.IsEmpty(host.Leaks);
            Assert.AreEqual(host.Results[0], guest.Results[0], "both phones saw the same result");
            Assert.Greater(guest.Turns, 0, "the guest played its own cards");

            room.Shutdown();
        }

        [Test]
        public void AClosedTableIsGoneFromTheDatabaseAndTheCounterSawTheCalls()
        {
            Fb.UsageReport(true);
            var clock = Stopwatch.StartNew();
            var net = new FirebaseHost();
            string code = null, failed = null;
            net.Opened += c => code = c;
            net.Failed += why => failed = why;
            while (code == null && failed == null && clock.Elapsed.TotalSeconds < 30) { net.Poll(); Thread.Sleep(15); }
            Assert.IsNull(failed, failed);
            net.Shutdown();
            Thread.Sleep(3000); // the table's thread flushes and deletes the room

            var join = new FirebaseJoin(code);
            bool gone = false;
            join.Disconnected += () => gone = true;
            while (!gone && clock.Elapsed.TotalSeconds < 60) { join.Poll(); Thread.Sleep(15); }
            Assert.IsTrue(gone, "joining a closed table fails");
            StringAssert.StartsWith("No table", join.Failure, "the closed table's code is no longer there");

            string report = Fb.UsageReport();
            StringAssert.Contains("GET live:", report, "opening a table looked for abandoned ones");
            StringAssert.Contains("PATCH root:", report, "claiming and closing are single multi-path writes");
        }

        [Test]
        public void JoiningATableThatDoesNotExistSaysSo()
        {
            var join = new FirebaseJoin("ZZZX");
            bool gone = false;
            join.Disconnected += () => gone = true;
            var clock = Stopwatch.StartNew();
            while (!gone && clock.Elapsed.TotalSeconds < 30) { join.Poll(); Thread.Sleep(15); }
            Assert.IsTrue(gone);
            StringAssert.StartsWith("No table", join.Failure);
        }
    }
}
