using System;
using UnityEngine;

namespace Game28.Game.Net
{
    public enum MsgKind
    {
        Hello,    // client to host: who I am (device id, name, avatar)
        Lobby,    // host to clients: the people at the table so far
        Start,    // host to a client: the match begins, this is your seat
        Event,    // host to a client: a table event, already filtered for that client's seat
        Action,   // client to host: the player's choice
        Ping,     // either way: still here
        Bye,      // either way: leaving (the host closing ends the match)
        Refused,  // host to client: cannot join (table full, game running, wrong version)
        Chat,     // a quick-chat phrase: client to host (which phrase), host to clients (which phrase and from which seat)
    }

    /// <summary>One message between phones, written as JSON. Only the fields its kind needs are filled.</summary>
    [Serializable]
    public sealed class NetMessage
    {
        public const int ProtocolVersion = 4; // 4: short messages (fields at their starting values are left out) and the table's instance name in online messages. 3: Single Round (events carry "single"; the beacon names the mode). Earlier: // 2: the overcall round, Thani and the partner rule add events, actions and fields. 3: Single Round (events carry "single"; the beacon names the mode)

        public MsgKind kind;
        public int version = ProtocolVersion;
        public string deviceId, name, text;
        public int avatar, seat = -1;
        public string[] names;   // lobby: names in join order; start: names by seat
        public int[] seats;      // lobby: planned seat of each person
        public int[] faces;      // lobby: face of each person in join order; start: face by seat (-1 a computer)
        public int chat = -1;    // chat: the phrase number (see ChatPhrases)
        public bool rejoin;      // start: this phone came back after dropping out
        public TableEvent ev;
        public PlayerAction act;

        public string ToJson() => CompactJson.Compact(JsonUtility.ToJson(this));

        public static NetMessage FromJson(string json)
        {
            try { return JsonUtility.FromJson<NetMessage>(json); }
            catch (Exception) { return null; }
        }
    }

    /// <summary>The host's side of the connection: many clients, each with a connection id.</summary>
    public interface IHostTransport
    {
        event Action<int> Connected;
        event Action<int, string> Received;
        event Action<int> Disconnected;
        /// <summary>Delivers what arrived since the last call, on the caller's thread (the main thread in the game).</summary>
        void Poll();
        void Send(int connection, string message);
        void Close(int connection);
        void Shutdown();
    }

    /// <summary>A client's side of the connection to the host.</summary>
    public interface IClientTransport
    {
        event Action Connected;
        event Action<string> Received;
        event Action Disconnected;
        bool IsConnected { get; }
        void Poll();
        void Send(string message);
        void Close();
    }
}
