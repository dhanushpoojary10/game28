using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Game28.Game.Net
{
    /// <summary>
    /// One TCP connection: each message is a 4-byte big-endian length and UTF-8 JSON. An empty message is a heartbeat: each side sends
    /// one every second and gives up on the other after <see cref="TimeoutSeconds"/> of silence (Wi-Fi gone, app killed, phone asleep).
    /// 12 seconds lets a phone survive a short Wi-Fi hiccup.
    /// Reading happens on a background thread; everything it receives waits in a queue for the main thread.
    /// </summary>
    sealed class TcpLink
    {
        public const float HeartbeatSeconds = 1f, TimeoutSeconds = 12f;
        const int MaxMessage = 1 << 20;

        readonly TcpClient client;
        readonly NetworkStream stream;
        readonly object sendLock = new object();
        readonly Action<string> onMessage;
        readonly Action onClosed;
        readonly Stopwatch clock = Stopwatch.StartNew();
        long lastHeard, lastSent;
        int closed;

        public bool IsOpen => Volatile.Read(ref closed) == 0;

        /// <param name="onMessage">Called on the reader thread for each message (not heartbeats).</param>
        /// <param name="onClosed">Called once, on whichever thread notices the connection is gone.</param>
        public TcpLink(TcpClient client, Action<string> onMessage, Action onClosed)
        {
            this.client = client;
            client.NoDelay = true;
            stream = client.GetStream();
            this.onMessage = onMessage;
            this.onClosed = onClosed;
            lastHeard = lastSent = clock.ElapsedMilliseconds;
            new Thread(ReadLoop) { IsBackground = true, Name = "g28-tcp-read" }.Start();
        }

        void ReadLoop()
        {
            var header = new byte[4];
            try
            {
                while (IsOpen)
                {
                    if (!ReadExactly(header, 4)) break;
                    int len = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
                    if (len < 0 || len > MaxMessage) break;
                    var body = new byte[len];
                    if (len > 0 && !ReadExactly(body, len)) break;
                    Interlocked.Exchange(ref lastHeard, clock.ElapsedMilliseconds);
                    if (len > 0) onMessage(Encoding.UTF8.GetString(body));
                }
            }
            catch (Exception) { }
            Close();
        }

        bool ReadExactly(byte[] buf, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = stream.Read(buf, got, count - got);
                if (n <= 0) return false;
                got += n;
            }
            return true;
        }

        public void Send(string message)
        {
            if (!IsOpen) return;
            var body = message.Length == 0 ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(message);
            var frame = new byte[4 + body.Length];
            frame[0] = (byte)(body.Length >> 24);
            frame[1] = (byte)(body.Length >> 16);
            frame[2] = (byte)(body.Length >> 8);
            frame[3] = (byte)body.Length;
            Buffer.BlockCopy(body, 0, frame, 4, body.Length);
            try
            {
                lock (sendLock) stream.Write(frame, 0, frame.Length);
                Interlocked.Exchange(ref lastSent, clock.ElapsedMilliseconds);
            }
            catch (Exception) { Close(); }
        }

        /// <summary>Called from the main thread's poll: sends the heartbeat and drops a silent connection.</summary>
        public void Tick()
        {
            if (!IsOpen) return;
            long now = clock.ElapsedMilliseconds;
            if (now - Interlocked.Read(ref lastSent) >= HeartbeatSeconds * 1000f) Send("");
            if (now - Interlocked.Read(ref lastHeard) >= TimeoutSeconds * 1000f) Close();
        }

        public void Close()
        {
            if (Interlocked.Exchange(ref closed, 1) != 0) return;
            try { stream.Close(); } catch (Exception) { }
            try { client.Close(); } catch (Exception) { }
            onClosed?.Invoke();
        }
    }

    /// <summary>The host's side over TCP: listens on one of <see cref="RoomCode.Ports"/> and accepts up to three other phones.</summary>
    public sealed class TcpHost : IHostTransport
    {
        readonly ConcurrentQueue<Action> pending = new ConcurrentQueue<Action>();
        readonly Dictionary<int, TcpLink> links = new Dictionary<int, TcpLink>();
        readonly HashSet<int> closedByHost = new HashSet<int>();
        readonly object linksLock = new object();
        TcpListener listener;
        int nextId = 1;
        volatile bool running;

        public event Action<int> Connected;
        public event Action<int, string> Received;
        public event Action<int> Disconnected;

        /// <summary>A phone that has said nothing (not even a heartbeat) for this long is dropped.</summary>
        public const float TimeoutSeconds = TcpLink.TimeoutSeconds;

        /// <summary>The port it listens on, one of <see cref="RoomCode.Ports"/>.</summary>
        public int Port { get; private set; }

        /// <summary>Starts listening on the first free room port. <paramref name="bind"/> defaults to every network (tests use loopback).</summary>
        public TcpHost(IPAddress bind = null)
        {
            Exception last = null;
            foreach (int port in RoomCode.Ports)
            {
                try
                {
                    listener = new TcpListener(bind ?? IPAddress.Any, port);
                    listener.Start();
                    Port = port;
                    break;
                }
                catch (SocketException e) { last = e; listener = null; }
            }
            if (listener == null) throw new IOException("No free port for the room.", last);
            running = true;
            new Thread(AcceptLoop) { IsBackground = true, Name = "g28-tcp-accept" }.Start();
        }

        void AcceptLoop()
        {
            while (running)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); }
                catch (Exception) { break; }
                int id = Interlocked.Increment(ref nextId) - 1;
                TcpLink link = null;
                link = new TcpLink(c,
                    msg => pending.Enqueue(() => Received?.Invoke(id, msg)),
                    () => pending.Enqueue(() =>
                    {
                        lock (linksLock) links.Remove(id);
                        bool byHost;
                        lock (linksLock) byHost = closedByHost.Remove(id);
                        if (!byHost) Disconnected?.Invoke(id);
                    }));
                lock (linksLock) links[id] = link;
                pending.Enqueue(() => Connected?.Invoke(id));
            }
        }

        public void Poll()
        {
            TcpLink[] all;
            lock (linksLock) { all = new TcpLink[links.Count]; links.Values.CopyTo(all, 0); }
            foreach (var l in all) l.Tick();
            while (pending.TryDequeue(out var a)) a();
        }

        public void Send(int connection, string message)
        {
            TcpLink l;
            lock (linksLock) links.TryGetValue(connection, out l);
            l?.Send(message);
        }

        public void Close(int connection)
        {
            TcpLink l;
            lock (linksLock)
            {
                if (!links.TryGetValue(connection, out l)) return;
                closedByHost.Add(connection);
            }
            l.Close();
        }

        public void Shutdown()
        {
            running = false;
            try { listener?.Stop(); } catch (Exception) { }
            TcpLink[] all;
            lock (linksLock)
            {
                all = new TcpLink[links.Count];
                links.Values.CopyTo(all, 0);
                foreach (var id in links.Keys) closedByHost.Add(id);
            }
            foreach (var l in all) l.Close();
        }
    }

    /// <summary>A joining phone's side over TCP. It connects in the background and reports Connected or Disconnected through Poll.</summary>
    public sealed class TcpJoin : IClientTransport
    {
        public const int ConnectTimeoutMs = 5000;

        readonly ConcurrentQueue<Action> pending = new ConcurrentQueue<Action>();
        TcpLink link;
        volatile bool connected, closedByUs;

        public event Action Connected;
        public event Action<string> Received;
        public event Action Disconnected;

        public bool IsConnected => connected;

        public TcpJoin(IPAddress host, int port)
        {
            new Thread(() => Connect(host, port)) { IsBackground = true, Name = "g28-tcp-connect" }.Start();
        }

        void Connect(IPAddress host, int port)
        {
            var c = new TcpClient(host.AddressFamily);
            try
            {
                var task = c.ConnectAsync(host, port);
                if (!task.Wait(ConnectTimeoutMs) || !c.Connected) throw new TimeoutException();
            }
            catch (Exception)
            {
                try { c.Close(); } catch (Exception) { }
                pending.Enqueue(() => Disconnected?.Invoke());
                return;
            }
            if (closedByUs) { c.Close(); return; }
            connected = true;
            link = new TcpLink(c,
                msg => pending.Enqueue(() => Received?.Invoke(msg)),
                () => { connected = false; if (!closedByUs) pending.Enqueue(() => Disconnected?.Invoke()); });
            pending.Enqueue(() => Connected?.Invoke());
        }

        public void Poll()
        {
            link?.Tick();
            while (pending.TryDequeue(out var a)) a();
        }

        public void Send(string message) => link?.Send(message);

        public void Close()
        {
            closedByUs = true;
            connected = false;
            link?.Close();
        }
    }
}
