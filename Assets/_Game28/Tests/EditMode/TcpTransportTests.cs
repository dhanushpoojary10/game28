using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Game28.Core;
using Game28.Game;
using Game28.Game.Net;
using NUnit.Framework;

namespace Game28.Tests
{
    public class RoomCodeTests
    {
        [TestCase("192.168.1.23", 47828)]
        [TestCase("192.168.43.1", 47838)]
        [TestCase("10.0.255.254", 47858)]
        [TestCase("172.20.0.7", 47848)]
        public void ACodeLeadsBackToTheHost(string address, int port)
        {
            var host = IPAddress.Parse(address);
            string code = RoomCode.Encode(host, port);
            Assert.AreEqual(4, code.Length);
            Assert.IsTrue(code.All(c => RoomCode.Letters.Contains(c)), "only easy-to-read letters");
            var b = host.GetAddressBytes();
            var joiner = new IPAddress(new byte[] { b[0], b[1], 77, 9 }); // another phone on the same network
            Assert.IsTrue(RoomCode.TryDecode(code.ToLowerInvariant() + " ", joiner, out var back, out int p), "typed in lower case with a space");
            Assert.AreEqual(host, back);
            Assert.AreEqual(port, p);
        }

        [Test]
        public void EveryAddressOnANetworkHasItsOwnCode()
        {
            var codes = new HashSet<string>();
            for (int c = 0; c < 256; c += 3)
                for (int d = 0; d < 256; d += 5)
                    foreach (int port in RoomCode.Ports)
                        Assert.IsTrue(codes.Add(RoomCode.Encode(new IPAddress(new byte[] { 192, 168, (byte)c, (byte)d }), port)));
        }

        [TestCase("")]
        [TestCase("ABC")]
        [TestCase("ABCDE")]
        [TestCase("AB1D")]
        [TestCase("OOOO")]
        [TestCase("ZZZZ")] // beyond the last address
        public void ABadCodeIsRefused(string code)
        {
            Assert.IsFalse(RoomCode.TryDecode(code, IPAddress.Parse("192.168.1.5"), out _, out _));
        }
    }

    public class TcpTransportTests
    {
        static IEnumerator NoWait(float seconds) { yield break; }

        /// <summary>Polls until the condition holds, failing after the timeout.</summary>
        static void Until(Func<bool> done, Action tick, double seconds, string what)
        {
            var sw = Stopwatch.StartNew();
            while (!done())
            {
                tick();
                if (sw.Elapsed.TotalSeconds > seconds) Assert.Fail("timed out waiting for " + what);
                Thread.Sleep(2);
            }
        }

        /// <summary>Steps a coroutine like Unity, polling the network on every step, until <paramref name="done"/> or the timeout.</summary>
        static void Drive(IEnumerator root, Action tick, Func<bool> done, double seconds)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            var sw = Stopwatch.StartNew();
            int step = 0;
            while (!done())
            {
                tick();
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                else { stack.Pop(); if (stack.Count == 0) break; }
                if (++step % 200 == 0) Thread.Sleep(0);
                if (sw.Elapsed.TotalSeconds > seconds) Assert.Fail("the match over TCP stopped making progress");
            }
        }

        [Test]
        public void FourPhonesPlayOverTcpAndAgree()
        {
            var host = new TcpHost(IPAddress.Loopback);
            var room = new HostRoom(host, "host", "Host");
            TableSession session = null;
            var clients = new List<ClientRoom>();
            var players = new List<TestPlayer>();
            for (int i = 1; i < 4; i++)
            {
                int idx = i;
                ClientRoom cr = null;
                cr = new ClientRoom(new TcpJoin(IPAddress.Loopback, host.Port), "dev" + i, "P" + i, 0, (seat, names) =>
                {
                    var p = new TestPlayer(seat, () => session, 100 + idx) { Send = a => cr.SendAction(a) };
                    lock (players) players.Add(p);
                    return p;
                });
                clients.Add(cr);
            }
            Action pump = () => { room.Poll(); foreach (var c in clients) c.Poll(); };
            try
            {
                Until(() => room.People.Count == 4, pump, 10, "three phones to join");
                session = room.Start(() => RuleSet.Standard(), 3);
                session.Wait = NoWait;
                var me = new TestPlayer(room.HostSeat, () => session, 3) { };
                me.Send = a => session.Submit(room.HostSeat, a);
                session.AddListener(room.HostSeat, me);
                Until(() => players.Count == 3, pump, 10, "every phone to get its seat");

                Drive(session.Run(), pump, () => me.Results.Count >= 40, 120);
                Until(() => players.All(p => p.Results.Count >= 40), pump, 10, "the last results to arrive");

                foreach (var p in players.Concat(new[] { me }))
                {
                    CollectionAssert.IsEmpty(p.Leaks, "seat " + p.Seat);
                    CollectionAssert.AreEqual(me.Results.Take(40).ToList(), p.Results.Take(40).ToList(), "seat " + p.Seat + " agrees with the host");
                }
            }
            finally
            {
                room.Shutdown();
                foreach (var c in clients) c.Leave();
            }
        }

        [Test]
        public void ThePhonesHearWhenTheHostLeaves()
        {
            var host = new TcpHost(IPAddress.Loopback);
            var room = new HostRoom(host, "host", "Host");
            string why = null;
            var cr = new ClientRoom(new TcpJoin(IPAddress.Loopback, host.Port), "dev", "P", 0, (s, n) => null);
            cr.HostLeft += w => why = why ?? w;
            Action pump = () => { room.Poll(); cr.Poll(); };
            Until(() => room.People.Count == 2, pump, 10, "the phone to join");
            room.Shutdown();
            Until(() => why != null, cr.Poll, 10, "the phone to notice");
            StringAssert.Contains("host", why.ToLowerInvariant());
        }

        [Test]
        public void ASilentPhoneIsDroppedAfterTheTimeout()
        {
            var host = new TcpHost(IPAddress.Loopback);
            int connected = 0, dropped = 0;
            host.Connected += _ => connected++;
            host.Disconnected += _ => dropped++;
            var raw = new TcpClient();
            raw.Connect(IPAddress.Loopback, host.Port); // connects but never says anything, like a frozen phone
            try
            {
                Until(() => connected == 1, host.Poll, 5, "the connection");
                var sw = Stopwatch.StartNew();
                Until(() => dropped == 1, host.Poll, TcpHost.TimeoutSeconds + 4, "the silent phone to be dropped");
                Assert.GreaterOrEqual(sw.Elapsed.TotalSeconds, TcpHost.TimeoutSeconds - 1.5, "not dropped before the timeout");
            }
            finally
            {
                raw.Close();
                host.Shutdown();
            }
        }

        [Test]
        public void ARoomAnnouncedNearbyIsFound()
        {
            using (var browser = new LanBrowser(IPAddress.Loopback))
            using (var beacon = new LanBeacon("Dhruv", "KQ7M".Replace("7", "P"), RoomCode.Ports[1], 2, new IPEndPoint(IPAddress.Loopback, LanBeacon.DiscoveryPort)))
            {
                FoundRoom found = null;
                Until(() => (found = browser.Rooms.FirstOrDefault()) != null, () => { }, 5, "the announcement");
                Assert.AreEqual("Dhruv", found.HostName);
                Assert.AreEqual("KQPM", found.Code);
                Assert.AreEqual(RoomCode.Ports[1], found.Port);
                Assert.AreEqual(2, found.People);
                Assert.AreEqual(IPAddress.Loopback, found.Address);
            }
            Assert.IsNull(LanBeacon.Parse(System.Text.Encoding.UTF8.GetBytes("G28|99|x|ABCD|1|1"), IPAddress.Loopback), "another version is ignored");
        }
    }
}
