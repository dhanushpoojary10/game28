using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;

namespace Game28.Game.Net
{
    /// <summary>
    /// The host's room: the people who joined (the host first), their seats, and the match. The host's phone runs the only TableSession;
    /// each other person gets the events of their own seat over the connection and sends back their choices.
    /// </summary>
    public sealed class HostRoom
    {
        public sealed class Person
        {
            public int Connection = -1; // -1: the host itself
            public string DeviceId, Name;
            public int Avatar;
            public int Seat = -1;
            public bool Connected = true;
            internal RemoteSeat Listener;
            internal bool Restored; // came from a saved table: not connected yet, but its phone may come back
            internal long LastChat;
        }

        static readonly string[] BotNames = { "Lena", "Asha", "Marco", "Dev" };

        readonly IHostTransport net;
        readonly List<Person> people = new List<Person>();

        public TableSession Session { get; private set; }
        /// <summary>The computer level for the computer seats (the host's choice).</summary>
        public BotLevel Level = BotLevel.Intermediate;
        public bool Started => Session != null;
        public IReadOnlyList<Person> People => people;
        /// <summary>Someone joined, left or dropped out.</summary>
        public event Action Changed;
        /// <summary>Another player said a quick-chat phrase: their seat and the phrase number.</summary>
        public event Action<int, int> ChatHeard;

        public HostRoom(IHostTransport transport, string hostDeviceId, string hostName, int hostAvatar = 0)
        {
            net = transport;
            people.Add(new Person { DeviceId = hostDeviceId, Name = hostName, Avatar = hostAvatar });
            net.Received += OnReceived;
            net.Disconnected += OnDisconnected;
        }

        public void Poll() => net.Poll();

        void Send(int conn, NetMessage m) => net.Send(conn, m.ToJson());

        void Refuse(int conn, string why)
        {
            Send(conn, new NetMessage { kind = MsgKind.Refused, text = why });
            net.Close(conn);
        }

        void OnReceived(int conn, string json)
        {
            var m = NetMessage.FromJson(json);
            if (m == null) return;
            var who = people.FirstOrDefault(p => p.Connection == conn);
            switch (m.kind)
            {
                case MsgKind.Hello:
                    if (m.version != NetMessage.ProtocolVersion) { Refuse(conn, "This phone has a different version of the game."); return; }
                    if (Started)
                    {
                        // someone who dropped out comes back from the same phone: they get their seat again from the next deal
                        var back = people.FirstOrDefault(p => !p.Connected && (p.Connection >= 0 || p.Restored) && p.DeviceId == m.deviceId);
                        if (back == null) { Refuse(conn, "The match has already started."); return; }
                        back.Connection = conn;
                        back.Connected = true;
                        back.Restored = false;
                        back.Listener = new RemoteSeat(net, conn);
                        Send(conn, new NetMessage { kind = MsgKind.Start, seat = back.Seat, names = seatNames, faces = seatFaces, rejoin = true });
                        Session.Rejoin(back.Seat, back.Listener);
                        Changed?.Invoke();
                        return;
                    }
                    if (people.Count >= 4) { Refuse(conn, "The table is full."); return; }
                    if (who != null) return;
                    people.Add(new Person { Connection = conn, DeviceId = m.deviceId, Name = string.IsNullOrEmpty(m.name) ? "Player " + (people.Count + 1) : m.name, Avatar = m.avatar });
                    BroadcastLobby();
                    break;
                case MsgKind.Action:
                    if (who != null && Session != null && who.Seat >= 0 && m.act != null) Session.Submit(who.Seat, m.act);
                    break;
                case MsgKind.Chat:
                    if (who != null && Session != null && who.Seat >= 0 && ChatPhrases.Valid(m.chat) && ChatAllowed(who))
                    {
                        ChatHeard?.Invoke(who.Seat, m.chat);
                        RelayChat(who, who.Seat, m.chat);
                    }
                    break;
                case MsgKind.Bye:
                    net.Close(conn);
                    OnDisconnected(conn);
                    break;
            }
        }

        /// <summary>At most one phrase a second from each person, so nobody can flood the table.</summary>
        static bool ChatAllowed(Person p)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp(), gap = System.Diagnostics.Stopwatch.Frequency;
            if (p.LastChat != 0 && now - p.LastChat < gap) return false;
            p.LastChat = now;
            return true;
        }

        void RelayChat(Person except, int seat, int phrase)
        {
            foreach (var p in people)
                if (p != except && p.Connection >= 0 && p.Connected)
                    Send(p.Connection, new NetMessage { kind = MsgKind.Chat, seat = seat, chat = phrase });
        }

        /// <summary>The host says a phrase: everyone else at the table gets it.</summary>
        public void SendChat(int phrase)
        {
            if (Session == null || !ChatPhrases.Valid(phrase)) return;
            RelayChat(null, people[0].Seat, phrase);
        }

        void OnDisconnected(int conn)
        {
            var who = people.FirstOrDefault(p => p.Connection == conn);
            if (who == null || !who.Connected) return;
            if (!Started)
            {
                people.Remove(who);
                BroadcastLobby();
                return;
            }
            // during a match a computer player takes the seat, so the others can play on
            who.Connected = false;
            Session.SetKind(who.Seat, TableSession.SeatKind.Bot);
            if (who.Listener != null) Session.RemoveListener(who.Listener);
            Changed?.Invoke();
        }

        void BroadcastLobby()
        {
            var plan = SeatPlanner.Seats(people.Count);
            var names = people.Select(p => p.Name).ToArray();
            var faces = people.Select(p => p.Avatar).ToArray();
            for (int i = 0; i < people.Count; i++)
                if (people[i].Connection >= 0)
                    Send(people[i].Connection, new NetMessage { kind = MsgKind.Lobby, names = names, seats = plan, faces = faces, seat = i }); // seat: your place in the join order
            Changed?.Invoke();
        }

        string[] seatNames;
        int[] seatFaces;

        /// <summary>Seats everyone (see <see cref="SeatPlanner"/>), fills the other seats with computer players and starts the match.</summary>
        public TableSession Start(Func<RuleSet> rules, int seed)
        {
            var plan = SeatPlanner.Seats(people.Count);
            var kinds = new TableSession.SeatKind[4];
            var names = new string[4];
            for (int s = 0; s < 4; s++) kinds[s] = TableSession.SeatKind.Bot;
            for (int i = 0; i < people.Count; i++)
            {
                people[i].Seat = plan[i];
                kinds[plan[i]] = TableSession.SeatKind.Human;
                names[plan[i]] = people[i].Name;
            }
            var spare = BotNames.Where(b => !people.Any(p => p.Name == b)).ToList();
            for (int s = 0; s < 4; s++) if (names[s] == null) { names[s] = spare[0]; spare.RemoveAt(0); }
            var faces = new[] { -1, -1, -1, -1 };
            foreach (var p in people) faces[p.Seat] = p.Avatar;
            seatNames = names;
            seatFaces = faces;

            Session = new TableSession(kinds, names, rules, seed, faces, Level) { TurnSeconds = 30f, ReadySeconds = OnlineTiming.ReadySeconds }; // people waiting for each other: a slow player is helped after 30 seconds
            foreach (var p in people)
            {
                if (p.Connection < 0) continue;
                p.Listener = new RemoteSeat(net, p.Connection);
                Session.AddListener(p.Seat, p.Listener);
                Send(p.Connection, new NetMessage { kind = MsgKind.Start, seat = p.Seat, names = names, faces = faces });
            }
            Changed?.Invoke();
            return Session;
        }

        /// <summary>What to save so this table can be opened again (see <see cref="HostSnapshot"/>). Null before the match has started.</summary>
        public HostSnapshot Snapshot(string code)
        {
            if (Session == null || seatNames == null) return null;
            var s = new HostSnapshot
            {
                code = code, dealer = Math.Max(0, Session.Dealer), roundsPlayed = Session.Match?.RoundsPlayed ?? 0, hostSeat = HostSeat, matchNo = Session.MatchNo,
                points = Session.Match != null ? new[] { Session.Match.GamePoints[0], Session.Match.GamePoints[1] } : new int[2],
                names = (string[])seatNames.Clone(), faces = (int[])seatFaces.Clone(), deviceIds = new[] { "", "", "", "" },
            };
            foreach (var p in people) if (p.Seat >= 0 && p.Connection != -1) s.deviceIds[p.Seat] = p.DeviceId ?? "";
            return s;
        }

        /// <summary>
        /// Opens a saved table again: the people who sat there are expected back (their seats are played by the computer until they say hello
        /// again), and the match goes on from the saved score with the interrupted deal dealt again.
        /// </summary>
        public TableSession Resume(HostSnapshot snap, Func<RuleSet> rules, int seed)
        {
            var kinds = new TableSession.SeatKind[4];
            for (int s = 0; s < 4; s++) kinds[s] = s == snap.hostSeat ? TableSession.SeatKind.Human : TableSession.SeatKind.Bot;
            people[0].Seat = snap.hostSeat;
            for (int s = 0; s < 4; s++)
            {
                if (s == snap.hostSeat || string.IsNullOrEmpty(snap.deviceIds[s])) continue;
                people.Add(new Person { Connection = -2, Restored = true, Connected = false, DeviceId = snap.deviceIds[s], Name = snap.names[s], Avatar = Math.Max(0, snap.faces[s]), Seat = s });
            }
            seatNames = (string[])snap.names.Clone();
            seatFaces = (int[])snap.faces.Clone();
            people[0].Name = seatNames[snap.hostSeat];
            Session = new TableSession(kinds, seatNames, rules, seed, seatFaces, Level) { TurnSeconds = 30f, ReadySeconds = OnlineTiming.ReadySeconds };
            Session.Restore(snap.dealer, snap.roundsPlayed, snap.points[0], snap.points[1], snap.matchNo);
            Changed?.Invoke();
            return Session;
        }

        /// <summary>The host's own seat (0 once the match has started).</summary>
        public int HostSeat => people[0].Seat;

        /// <summary>The host leaves: everyone is told and the connections close.</summary>
        public void Shutdown(bool tellEveryone = true)
        {
            if (tellEveryone) foreach (var p in people) if (p.Connection >= 0 && p.Connected) Send(p.Connection, new NetMessage { kind = MsgKind.Bye, text = "The host left the game." });
            net.Shutdown();
        }
    }

    /// <summary>Another phone's seat at the host's table: its events go out over the connection.</summary>
    sealed class RemoteSeat : ITableListener
    {
        readonly IHostTransport net;
        readonly int conn;

        public RemoteSeat(IHostTransport net, int connection)
        {
            this.net = net;
            conn = connection;
        }

        public void OnEvent(TableEvent e) => net.Send(conn, new NetMessage { kind = MsgKind.Event, ev = e }.ToJson());

        /// <summary>The host does not wait for other phones' animations; they play the events in order on their own.</summary>
        public bool Idle => true;
    }

    /// <summary>A phone that joined someone else's table: it shows its own seat and sends the player's choices to the host.</summary>
    public sealed class ClientRoom
    {
        readonly IClientTransport net;
        readonly Func<int, string[], ITableListener> makeTable;
        ITableListener table;

        public int Seat { get; private set; } = -1;
        public string[] Names { get; private set; }
        /// <summary>Faces by seat from the host (-1 a computer).</summary>
        public int[] Faces { get; private set; }
        /// <summary>This phone came back to a match it had dropped out of.</summary>
        public bool Rejoined { get; private set; }
        public NetMessage LastLobby { get; private set; }

        public event Action<NetMessage> LobbyChanged;
        public event Action Started;
        public event Action<string> Refused;
        public event Action<string> HostLeft;
        /// <summary>The host has gone quiet and may come back (true), or has been heard from again (false). Online tables only.</summary>
        public event Action<bool> HostAwayChanged;
        /// <summary>The host is quiet at the moment.</summary>
        public bool HostAway { get; private set; }
        /// <summary>Seconds left to wait for a host who is away.</summary>
        public int AwaySeconds => ((net as IReconnecting)?.AwayLeftMs ?? 0) / 1000;
        /// <summary>Another player said a quick-chat phrase: their seat and the phrase number.</summary>
        public event Action<int, int> ChatHeard;

        /// <param name="makeTable">Builds what shows the table for the seat the host gives this phone (the presenter, or a test player).</param>
        public ClientRoom(IClientTransport transport, string deviceId, string name, int avatar, Func<int, string[], ITableListener> makeTable)
        {
            net = transport;
            this.makeTable = makeTable;
            net.Connected += () => net.Send(new NetMessage { kind = MsgKind.Hello, deviceId = deviceId, name = name, avatar = avatar }.ToJson());
            net.Received += OnReceived;
            net.Disconnected += () => HostLeft?.Invoke("Lost the connection to the host.");
            if (transport is IReconnecting away) away.HostAwayChanged += a => { HostAway = a; HostAwayChanged?.Invoke(a); };
        }

        public void Poll() => net.Poll();

        public void SendAction(PlayerAction a) => net.Send(new NetMessage { kind = MsgKind.Action, act = a }.ToJson());

        public void SendChat(int phrase) { if (ChatPhrases.Valid(phrase)) net.Send(new NetMessage { kind = MsgKind.Chat, chat = phrase }.ToJson()); }

        public void Leave()
        {
            net.Send(new NetMessage { kind = MsgKind.Bye }.ToJson());
            net.Close();
        }

        void OnReceived(string json)
        {
            var m = NetMessage.FromJson(json);
            if (m == null) return;
            switch (m.kind)
            {
                case MsgKind.Lobby:
                    LastLobby = m;
                    LobbyChanged?.Invoke(m);
                    break;
                case MsgKind.Start:
                    Seat = m.seat;
                    Names = m.names;
                    Rejoined = m.rejoin;
                    Faces = m.faces;
                    table = makeTable(Seat, Names);
                    Started?.Invoke();
                    break;
                case MsgKind.Event:
                    if (m.ev != null) table?.OnEvent(m.ev);
                    break;
                case MsgKind.Chat:
                    if (ChatPhrases.Valid(m.chat) && m.seat >= 0 && m.seat < 4) ChatHeard?.Invoke(m.seat, m.chat);
                    break;
                case MsgKind.Refused:
                    Refused?.Invoke(m.text);
                    break;
                case MsgKind.Bye:
                    HostLeft?.Invoke(string.IsNullOrEmpty(m.text) ? "The host left the game." : m.text);
                    break;
            }
        }
    }
}
