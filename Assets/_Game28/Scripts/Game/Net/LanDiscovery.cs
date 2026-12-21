using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Game28.Game.Net
{
    /// <summary>A game nearby, as heard from its host's announcement.</summary>
    public sealed class FoundRoom
    {
        public IPAddress Address;
        public int Port, People;
        /// <summary>The host plays Single Round (one deal, no game points).</summary>
        public bool Single;
        public string HostName, Code;
        public float LastSeen;
    }

    /// <summary>
    /// The host announces its room on the local network once a second (UDP broadcast), so phones nearby can list it without typing the
    /// code. Android only: iOS needs a special Apple permission for broadcast, so iPhones join with the code.
    /// </summary>
    public sealed class LanBeacon : IDisposable
    {
        public const int DiscoveryPort = 47827;
        const string Tag = "G28";

        readonly UdpClient udp;
        readonly IPEndPoint target;
        readonly Timer timer;
        volatile string payload;
        // when announcing to the whole network: one socket per network card (Wi-Fi, hotspot), each sending to that network's own broadcast address
        readonly List<KeyValuePair<UdpClient, IPEndPoint>> perCard = new List<KeyValuePair<UdpClient, IPEndPoint>>();
        readonly bool wide;
        int tick;

        /// <param name="target">Where to announce; the local broadcast address by default (tests use loopback).</param>
        public LanBeacon(string hostName, string code, int port, int people, IPEndPoint target = null, bool single = false)
        {
            wide = target == null;
            this.target = target ?? new IPEndPoint(IPAddress.Broadcast, DiscoveryPort);
            udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
            Update(hostName, code, port, people, single);
            timer = new Timer(_ => Announce(), null, 0, 1000);
        }

        /// <param name="single">The table plays Single Round (one deal, no game points); otherwise Multi Round.</param>
        public void Update(string hostName, string code, int port, int people, bool single = false)
        {
            string name = (hostName ?? "").Replace("|", " ");
            payload = Tag + "|" + NetMessage.ProtocolVersion + "|" + name + "|" + code + "|" + port + "|" + people + "|" + (single ? "S" : "M");
        }

        void Announce()
        {
            var bytes = Encoding.UTF8.GetBytes(payload);
            try { udp.Send(bytes, bytes.Length, target); } catch (Exception) { }
            if (!wide) return;
            if (tick++ % 5 == 0) Rescan();
            lock (perCard)
                foreach (var c in perCard)
                    try { c.Key.Send(bytes, bytes.Length, c.Value); } catch (Exception) { }
        }

        /// <summary>A phone with mobile data on may send "everyone" broadcasts out of the wrong card, so each network card also announces to its own network.</summary>
        void Rescan()
        {
            try
            {
                var fresh = new List<KeyValuePair<UdpClient, IPEndPoint>>();
                foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || nic.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        var ip = ua.Address.GetAddressBytes();
                        var mask = ua.IPv4Mask.GetAddressBytes();
                        var bc = new byte[4];
                        for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | ~mask[i]);
                        var sock = new UdpClient(new IPEndPoint(ua.Address, 0)) { EnableBroadcast = true };
                        fresh.Add(new KeyValuePair<UdpClient, IPEndPoint>(sock, new IPEndPoint(new IPAddress(bc), DiscoveryPort)));
                    }
                }
                lock (perCard)
                {
                    foreach (var c in perCard) try { c.Key.Close(); } catch (Exception) { }
                    perCard.Clear();
                    perCard.AddRange(fresh);
                }
            }
            catch (Exception) { }
        }

        public void Dispose()
        {
            timer.Dispose();
            try { udp.Close(); } catch (Exception) { }
            lock (perCard)
            {
                foreach (var c in perCard) try { c.Key.Close(); } catch (Exception) { }
                perCard.Clear();
            }
        }

        /// <summary>Reads an announcement. Returns null for anything else, or for another version of the game.</summary>
        public static FoundRoom Parse(byte[] data, IPAddress from)
        {
            try
            {
                var f = Encoding.UTF8.GetString(data).Split('|');
                if (f.Length < 6 || f.Length > 7 || f[0] != Tag || f[1] != NetMessage.ProtocolVersion.ToString()) return null;
                return new FoundRoom { Address = from, HostName = f[2], Code = f[3], Port = int.Parse(f[4]), People = int.Parse(f[5]), Single = f.Length == 7 && f[6] == "S" };
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>Listens for room announcements and keeps the list of rooms heard in the last few seconds.</summary>
    public sealed class LanBrowser : IDisposable
    {
        public const float ForgetAfter = 3.5f;

        readonly UdpClient udp;
        readonly ConcurrentQueue<FoundRoom> heard = new ConcurrentQueue<FoundRoom>();
        readonly Dictionary<string, FoundRoom> rooms = new Dictionary<string, FoundRoom>();
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        volatile bool running = true;

        /// <param name="bind">The address to listen on; every network by default (tests use loopback).</param>
        public LanBrowser(IPAddress bind = null)
        {
            AndroidMulticast.Acquire();
            udp = new UdpClient(AddressFamily.InterNetwork);
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(bind ?? IPAddress.Any, LanBeacon.DiscoveryPort));
            new Thread(Listen) { IsBackground = true, Name = "g28-lan-browse" }.Start();
        }

        void Listen()
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                try
                {
                    var data = udp.Receive(ref from);
                    var r = LanBeacon.Parse(data, from.Address);
                    if (r != null) heard.Enqueue(r);
                }
                catch (Exception) { if (!running) break; }
            }
        }

        float Now => (float)clock.Elapsed.TotalSeconds;

        /// <summary>The rooms heard recently, newest information first. Call from the main thread.</summary>
        public IReadOnlyList<FoundRoom> Rooms
        {
            get
            {
                while (heard.TryDequeue(out var r))
                {
                    r.LastSeen = Now;
                    rooms[r.Address + ":" + r.Port] = r;
                }
                foreach (var k in rooms.Where(p => Now - p.Value.LastSeen > ForgetAfter).Select(p => p.Key).ToList()) rooms.Remove(k);
                return rooms.Values.OrderBy(r => r.HostName).ToList();
            }
        }

        public void Dispose()
        {
            running = false;
            try { udp.Close(); } catch (Exception) { }
            AndroidMulticast.Release();
        }
    }

    /// <summary>Android drops broadcast packets to save battery unless the app holds a multicast lock while it looks for games.</summary>
    static class AndroidMulticast
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject lockObj;
#endif

        public static void Acquire()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (lockObj == null)
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var wifi = activity.Call<AndroidJavaObject>("getSystemService", "wifi"))
                    {
                        lockObj = wifi.Call<AndroidJavaObject>("createMulticastLock", "g28-discovery");
                        lockObj.Call("setReferenceCounted", false);
                    }
                }
                lockObj.Call("acquire");
            }
            catch (Exception e) { Debug.LogWarning("[Game28] multicast lock: " + e.Message); }
#endif
        }

        public static void Release()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { lockObj?.Call("release"); } catch (Exception) { }
#endif
        }
    }
}
