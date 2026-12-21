using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Game28.Core;
using Game28.Game;
using Game28.Game.Net;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>
    /// The online table's life: opening, the lease, cleaning up abandoned tables, a phone that dropped out coming back, a host that goes quiet
    /// and returns, and a host phone that was closed opening the same table again. Runs against <see cref="FakeFirebase"/>, so it needs no
    /// internet. The timings are shortened so seconds stand in for minutes.
    /// </summary>
    public class OnlineLifecycleTests
    {
        FakeFirebase fake;
        string hostToken;
        Func<string> savedLoad;
        Action<string> savedSave;
        int poll, slow, heartbeat, timeout, lease, away;
        readonly List<IDisposable> extras = new List<IDisposable>();

        readonly List<Action> stoppers = new List<Action>();
        FirebaseHost Track(FirebaseHost h) { stoppers.Add(h.Shutdown); return h; }
        FirebaseJoin Track(FirebaseJoin j) { stoppers.Add(j.Close); return j; }

        static IEnumerator NoWait(float seconds) { yield break; }

        [SetUp]
        public void SetUp()
        {
            poll = OnlineTiming.PollMs; slow = OnlineTiming.SlowPollMs; heartbeat = OnlineTiming.HeartbeatMs;
            timeout = OnlineTiming.TimeoutMs; lease = OnlineTiming.LeaseMs; away = OnlineTiming.HostAwayMs;
            OnlineTiming.PollMs = 30; OnlineTiming.SlowPollMs = 30; OnlineTiming.HeartbeatMs = 300;
            OnlineTiming.TimeoutMs = 1200; OnlineTiming.LeaseMs = 300; OnlineTiming.HostAwayMs = 5000;
            fake = new FakeFirebase();
            Fb.TestServer = fake.Url;
            hostToken = null;
            savedLoad = FbClient.LoadRefreshToken; savedSave = FbClient.SaveRefreshToken;
            FbClient.LoadRefreshToken = () => null;
            FbClient.SaveRefreshToken = t => { if (hostToken == null) hostToken = t; }; // the first phone to sign in is the host
            Fb.Log = null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var stop in stoppers) { try { stop(); } catch (Exception) { } }
            stoppers.Clear();
            Thread.Sleep(150);
            Fb.TestServer = null;
            FbClient.LoadRefreshToken = savedLoad; FbClient.SaveRefreshToken = savedSave;
            fake.Dispose();
            OnlineTiming.PollMs = poll; OnlineTiming.SlowPollMs = slow; OnlineTiming.HeartbeatMs = heartbeat;
            OnlineTiming.TimeoutMs = timeout; OnlineTiming.LeaseMs = lease; OnlineTiming.HostAwayMs = away;
        }

        static void Until(Func<bool> done, string what, Action pump = null, double seconds = 20)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                pump?.Invoke();
                Thread.Sleep(10);
                if (clock.Elapsed.TotalSeconds > seconds) Assert.Fail("timed out waiting for " + what);
            }
        }

        static string Open(FirebaseHost host)
        {
            string code = null, failed = null;
            host.Opened += c => code = c;
            host.Failed += w => failed = w;
            Until(() => code != null || failed != null, "the table to open", host.Poll);
            Assert.IsNull(failed, failed);
            return code;
        }

        // ------------------------------------------------------------------ opening, the lease, closing

        [Test]
        public void AnOpenTableHasAnOwnerAnInstanceNameAndALeaseAndClosingRemovesAllOfIt()
        {
            var host = Track(new FirebaseHost());
            string code = Open(host);
            Assert.IsInstanceOf<string>(fake.Read("rooms/" + code + "/host"));
            Assert.AreEqual(host.Instance, fake.Read("rooms/" + code + "/i"));
            Assert.IsInstanceOf<double>(fake.Read("live/" + code));

            host.Shutdown();
            Until(() => !fake.Exists("rooms/" + code) && !fake.Exists("live/" + code), "the table and its lease to be removed", host.Poll);
        }

        [Test]
        public void TheLeaseIsRenewedWhileTheTableIsOpen()
        {
            var host = Track(new FirebaseHost());
            string code = Open(host);
            fake.AgeLease(code, 5000); // as if the last renewal was five seconds ago
            Until(() => (double)fake.Read("live/" + code) > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 2000, "the lease to be renewed", host.Poll);
            host.Shutdown();
        }

        [Test]
        public void OpeningATableRemovesOnlyTablesWhoseLeaseRanOut()
        {
            fake.AddTable("AAAA", "gone-host", 11 * 60 * 1000); // abandoned
            fake.AddTable("CCCC", "gone-host-2", 15 * 60 * 1000); // abandoned
            fake.AddTable("BBBB", "busy-host", 60 * 1000);       // alive
            var host = Track(new FirebaseHost());
            string code = Open(host);
            Until(() => !fake.Exists("rooms/AAAA") && !fake.Exists("rooms/CCCC"), "the abandoned tables to be removed", host.Poll);
            Assert.IsFalse(fake.Exists("live/AAAA") || fake.Exists("live/CCCC"), "their leases went too");
            Assert.AreEqual("busy-host", fake.Read("rooms/BBBB/host"), "a table with a fresh lease is never touched");
            Assert.IsTrue(fake.Exists("live/BBBB"));
            Assert.AreEqual(host.Instance, fake.Read("rooms/" + code + "/i"));
            host.Shutdown();
        }

        [Test]
        public void ATableThatIsAliveCannotBeTakenButAnAbandonedOneCan()
        {
            fake.AddTable("KQPM", "other-host", 30 * 1000);
            var taken = Track(new FirebaseHost("KQPM"));
            string other = Open(taken);
            Assert.AreNotEqual("KQPM", other, "a live table keeps its code");
            Assert.AreEqual("other-host", fake.Read("rooms/KQPM/host"));
            taken.Shutdown();

            fake.AddTable("WXYZ", "other-host", 11 * 60 * 1000);
            var again = Track(new FirebaseHost("WXYZ"));
            Assert.AreEqual("WXYZ", Open(again), "an abandoned code is free again");
            Assert.AreEqual(again.Instance, fake.Read("rooms/WXYZ/i"));
            again.Shutdown();
        }

        [Test]
        public void JoiningAClosedTableIsRefusedAndAnOldVersionTableIsRecognised()
        {
            var host = Track(new FirebaseHost());
            string code = Open(host);
            host.Shutdown();
            Until(() => !fake.Exists("rooms/" + code), "the table to close", host.Poll);

            var join = Track(new FirebaseJoin(code));
            bool gone = false;
            join.Disconnected += () => gone = true;
            Until(() => gone, "the join to fail", join.Poll);
            StringAssert.StartsWith("No table", join.Failure);

            fake.Put("rooms/OLDV/host", "someone"); // a table from before the instance name existed
            var old = Track(new FirebaseJoin("OLDV"));
            bool oldGone = false;
            old.Disconnected += () => oldGone = true;
            Until(() => oldGone, "the old table to be refused", old.Poll);
            StringAssert.Contains("older version", old.Failure);
        }

        // ------------------------------------------------------------------ a whole table

        sealed class Table
        {
            public FirebaseHost Net;
            public HostRoom Room;
            public FirebaseJoin Join;
            public ClientRoom Client;
            public string Code;
            public TableSession Session;
            public TestPlayer Guest, HostPlayer;
            public void Pump() { Room.Poll(); Client.Poll(); }
        }

        Table OpenTable(bool start)
        {
            var t = new Table();
            t.Net = Track(new FirebaseHost());
            t.Room = new HostRoom(t.Net, "host-device", "Host");
            t.Code = Open(t.Net);
            t.Join = Track(new FirebaseJoin(t.Code));
            t.Client = null;
            t.Client = new ClientRoom(t.Join, "guest-device", "Guest", 1, (seat, names) =>
            {
                t.Guest = new TestPlayer(seat, () => t.Session, 5) { Send = a => t.Client.SendAction(a) };
                return t.Guest;
            });
            Until(() => t.Room.People.Count == 2, "the guest to appear in the lobby", t.Pump);
            if (start)
            {
                t.Session = t.Room.Start(() => RuleSet.Standard(), 7);
                t.Session.Wait = NoWait;
                int hs = t.Room.HostSeat;
                t.HostPlayer = new TestPlayer(hs, () => t.Session, 3);
                t.HostPlayer.Send = a => t.Session.Submit(hs, a);
                t.Session.AddListener(hs, t.HostPlayer);
                Until(() => t.Guest != null, "the guest to get its seat", t.Pump);
            }
            return t;
        }

        [Test]
        public void ARoundIsPlayedThroughTheTableWithShortMessagesAndInstanceNames()
        {
            var t = OpenTable(true);
            var stack = new Stack<IEnumerator>();
            stack.Push(t.Session.Run());
            Until(() => t.HostPlayer.Results.Count >= 1 && t.Guest.Results.Count >= 1, "a round to finish on both phones", () =>
            {
                t.Pump();
                for (int k = 0; k < 4 && stack.Count > 0; k++)
                {
                    var top = stack.Peek();
                    if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                    else stack.Pop();
                }
            }, 60);
            CollectionAssert.IsEmpty(t.Guest.Leaks);
            Assert.AreEqual(t.HostPlayer.Results[0], t.Guest.Results[0]);
            Assert.AreEqual(0, fake.Refused, "nothing the game sent was refused by the rules");
            t.Room.Shutdown();
            Until(() => !fake.Exists("rooms/" + t.Code), "the table to close", t.Pump);
        }

        // ------------------------------------------------------------------ the background

        [Test]
        public void APausedPhoneAsksForNothing()
        {
            var t = OpenTable(false);
            t.Net.Pace = Pace.Paused;
            t.Join.Pace = Pace.Paused;
            Thread.Sleep(400); // a request that was already on its way
            int before = fake.Requests;
            Thread.Sleep(900);
            Assert.AreEqual(before, fake.Requests, "no request while both phones are in the background");
            t.Net.Pace = Pace.Fast;
            t.Join.Pace = Pace.Fast;
            Until(() => fake.Requests > before + 3, "requests to start again", t.Pump);
            t.Room.Shutdown();
        }

        [Test]
        public void APhoneThatWasSilentTooLongLosesItsSeatToTheComputerAndGetsItBackWhenItReturns()
        {
            var t = OpenTable(true);
            int seat = t.Guest.Seat;
            t.Join.Pace = Pace.Paused; // the guest's app goes to the background: nothing is sent, so the host stops hearing it
            Until(() => !t.Room.People[1].Connected, "the host to drop the silent phone", t.Pump);

            t.Join.Pace = Pace.Fast;   // the app comes back
            Until(() => t.Client.Rejoined && t.Room.People[1].Connected, "the phone to say hello again and get its seat back", t.Pump);
            Assert.AreEqual(seat, t.Client.Seat, "the same seat");
            Assert.AreEqual(0, t.Room.People.Count(p => p.Connection == -2), "nothing is left waiting");
            t.Room.Shutdown();
        }

        [Test]
        public void AHostThatGoesQuietIsWaitedForAndIsWelcomedBack()
        {
            var t = OpenTable(true);
            var changes = new List<bool>();
            t.Client.HostAwayChanged += a => changes.Add(a);
            t.Net.Pace = Pace.Paused; // the host's phone loses the network or goes to the background
            Until(() => changes.Count == 1 && changes[0], "the guest to notice the silence", t.Pump);
            Assert.IsTrue(t.Client.HostAway);
            Assert.Greater(t.Client.AwaySeconds, 0);
            Assert.IsTrue(t.Join.IsConnected, "the guest keeps waiting instead of giving up");

            t.Net.Pace = Pace.Fast;
            Until(() => changes.Count == 2 && !changes[1], "the guest to hear the host again", t.Pump);
            Assert.IsFalse(t.Client.HostAway);
            t.Room.Shutdown();
        }

        [Test]
        public void AGuestGivesUpOnAHostThatNeverComesBack()
        {
            OnlineTiming.HostAwayMs = 1500;
            var t = OpenTable(true);
            string why = null;
            t.Client.HostLeft += w => why = w;
            t.Net.Pace = Pace.Paused;
            Until(() => why != null, "the guest to give up", t.Pump);
            Assert.IsFalse(t.Join.IsConnected);
        }

        // ------------------------------------------------------------------ a host phone that was closed

        [Test]
        public void ASavedTableCanBeOpenedAgainAndTheFriendsComeBackToTheirSeatsWithTheScoreKept()
        {
            var t = OpenTable(true);
            int guestSeat = t.Guest.Seat;
            var snap = t.Room.Snapshot(t.Code);
            Assert.IsNotNull(snap);
            Assert.AreEqual("guest-device", snap.deviceIds[guestSeat]);
            snap.points = new[] { 7, 4 }; snap.roundsPlayed = 3; snap.dealer = 2; // as if some rounds had been played

            t.Net.Suspend(); // the app closes: the table stays, nobody is told
            Thread.Sleep(300);
            Assert.IsTrue(fake.Exists("rooms/" + t.Code + "/host"), "the table is still there");
            string oldInstance = (string)fake.Read("rooms/" + t.Code + "/i");

            FbClient.LoadRefreshToken = () => hostToken; // the same phone signs in again as the same person
            var net2 = Track(new FirebaseHost(t.Code, true));
            var room2 = new HostRoom(net2, "host-device", "Host");
            string code2 = null, failed = null;
            net2.Opened += c => code2 = c;
            net2.Failed += w => failed = w;
            TableSession session2 = null;
            Until(() => code2 != null || failed != null, "the table to open again", () => { net2.Poll(); t.Client.Poll(); });
            Assert.IsNull(failed, failed);
            Assert.AreEqual(t.Code, code2, "the same code");
            Assert.AreNotEqual(oldInstance, fake.Read("rooms/" + t.Code + "/i"), "a new opening has a new instance name");
            session2 = room2.Resume(snap, () => RuleSet.Standard(), 9);
            session2.Wait = NoWait;

            Until(() => t.Client.Rejoined && room2.People.Any(p => p.DeviceId == "guest-device" && p.Connected), "the guest to come back", () => { room2.Poll(); t.Client.Poll(); });
            Assert.AreEqual(guestSeat, t.Client.Seat);

            var stack = new Stack<IEnumerator>();
            stack.Push(session2.Run());
            for (int k = 0; k < 40 && stack.Count > 0; k++)
            {
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); } else stack.Pop();
            }
            Assert.AreEqual(3, session2.Match.RoundsPlayed);
            CollectionAssert.AreEqual(new[] { 7, 4 }, session2.Match.GamePoints);
            Assert.AreEqual(2, session2.Dealer, "the deal that was interrupted is dealt again by the same dealer");
            room2.Shutdown();
        }

        [Test]
        public void ASavedTableCannotBeOpenedByAnotherPhoneWhileItsLeaseIsFresh()
        {
            var t = OpenTable(true);
            t.Net.Suspend();
            Thread.Sleep(300);
            // a different phone (a different sign-in) asks for the same code as a resume
            var other = Track(new FirebaseHost(t.Code, true));
            string failed = null;
            other.Failed += w => failed = w;
            Until(() => failed != null, "the other phone to be refused", other.Poll);
            Assert.AreNotEqual("someone-else", fake.Read("rooms/" + t.Code + "/host"));
            Assert.IsNotNull(fake.Read("rooms/" + t.Code + "/host"));
        }

        [Test]
        public void ASavedTableIsOnlyUsableForAShortWhile()
        {
            long now = HostSnapshot.NowMs;
            var s = new HostSnapshot { code = "KQPM", savedAt = now - 60000, hostSeat = 0 };
            Assert.IsTrue(s.IsUsable(now));
            s.savedAt = now - OnlineTiming.ResumeWindowMs - 1000;
            Assert.IsFalse(s.IsUsable(now), "older than the time friends wait");
            s.savedAt = now + 60000;
            Assert.IsFalse(s.IsUsable(now), "from the future (a wrong clock)");
            s.savedAt = now;
            s.code = "KQ";
            Assert.IsFalse(s.IsUsable(now));
        }
    }
}
