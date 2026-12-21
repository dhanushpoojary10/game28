using System;
using System.Collections.Generic;

namespace Game28.Game.Net
{
    /// <summary>
    /// Connections that live in memory: the host and its clients in one process. Used by the tests, and it behaves like the network
    /// transport in the ways that matter (messages arrive in order, only when polled, and a closed side is noticed by the other).
    /// </summary>
    public sealed class MemoryHost : IHostTransport
    {
        sealed class Link
        {
            public MemoryClient Client;
            public readonly Queue<string> ToHost = new Queue<string>();
            public bool Open = true, Announced, Gone;
        }

        readonly Dictionary<int, Link> links = new Dictionary<int, Link>();
        int nextId = 1;

        public event Action<int> Connected;
        public event Action<int, string> Received;
        public event Action<int> Disconnected;

        /// <summary>A new client connected to this host. Call <see cref="Poll"/> on both sides to exchange messages.</summary>
        public MemoryClient Connect()
        {
            int id = nextId++;
            var link = new Link();
            var client = new MemoryClient(this, id);
            link.Client = client;
            links[id] = link;
            return client;
        }

        internal void FromClient(int id, string msg)
        {
            if (links.TryGetValue(id, out var l) && l.Open) l.ToHost.Enqueue(msg);
        }

        internal void ClientClosed(int id)
        {
            if (links.TryGetValue(id, out var l)) l.Open = false;
        }

        public void Poll()
        {
            foreach (var kv in new List<KeyValuePair<int, Link>>(links))
            {
                var l = kv.Value;
                if (!l.Announced) { l.Announced = true; Connected?.Invoke(kv.Key); }
                while (l.ToHost.Count > 0) Received?.Invoke(kv.Key, l.ToHost.Dequeue());
                if (!l.Open && !l.Gone) { l.Gone = true; Disconnected?.Invoke(kv.Key); }
            }
        }

        public void Send(int connection, string message)
        {
            if (links.TryGetValue(connection, out var l) && l.Open) l.Client.Deliver(message);
        }

        public void Close(int connection)
        {
            if (!links.TryGetValue(connection, out var l)) return;
            l.Open = false;
            l.Gone = true;
            l.Client.HostClosed();
        }

        public void Shutdown()
        {
            foreach (var id in new List<int>(links.Keys)) Close(id);
        }
    }

    public sealed class MemoryClient : IClientTransport
    {
        readonly MemoryHost host;
        readonly int id;
        readonly Queue<string> inbox = new Queue<string>();
        bool announced, closed, closeAnnounced;

        public event Action Connected;
        public event Action<string> Received;
        public event Action Disconnected;

        internal MemoryClient(MemoryHost host, int id)
        {
            this.host = host;
            this.id = id;
        }

        public bool IsConnected => !closed;

        internal void Deliver(string msg) { if (!closed) inbox.Enqueue(msg); }
        internal void HostClosed() => closed = true;

        public void Poll()
        {
            if (!announced) { announced = true; Connected?.Invoke(); }
            while (inbox.Count > 0) Received?.Invoke(inbox.Dequeue());
            if (closed && !closeAnnounced) { closeAnnounced = true; Disconnected?.Invoke(); }
        }

        public void Send(string message)
        {
            if (!closed) host.FromClient(id, message);
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            host.ClientClosed(id);
        }
    }
}
