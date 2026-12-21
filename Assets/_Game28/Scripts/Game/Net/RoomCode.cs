using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Game28.Game.Net
{
    /// <summary>
    /// The 4-letter room code the host shows and the others type in. It holds the last two numbers of the host's local address and which
    /// of the four room ports it uses; the joining phone takes the first two numbers from its own address, since phones on one Wi-Fi or
    /// hotspot share them (192.168.x.x, 10.x.x.x and 172.x.x.x home networks). Letters I and O are left out so they are not misread.
    /// </summary>
    public static class RoomCode
    {
        public const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        public const int Length = 4;
        public static readonly int[] Ports = { 47828, 47838, 47848, 47858 };

        public static string Encode(IPAddress host, int port)
        {
            var b = host.GetAddressBytes();
            if (b.Length != 4) throw new ArgumentException("An IPv4 address is needed.", nameof(host));
            int p = Array.IndexOf(Ports, port);
            if (p < 0) throw new ArgumentException("Not a room port.", nameof(port));
            int v = (b[2] << 10) | (b[3] << 2) | p;
            var chars = new char[Length];
            for (int i = Length - 1; i >= 0; i--)
            {
                chars[i] = Letters[v % Letters.Length];
                v /= Letters.Length;
            }
            return new string(chars);
        }

        /// <summary>The room port a code stands for. A host on another network (a VPN) is found by its own address, so only the port comes from the code.</summary>
        public static bool TryPort(string code, out int port)
        {
            port = 0;
            if (string.IsNullOrEmpty(code)) return false;
            code = code.Trim().ToUpperInvariant();
            if (code.Length != Length) return false;
            int v = 0;
            foreach (char c in code)
            {
                int d = Letters.IndexOf(c);
                if (d < 0) return false;
                v = v * Letters.Length + d;
            }
            port = Ports[v & 3];
            return true;
        }

        /// <summary>Turns a typed code back into the host's address, using this phone's own address for the first two numbers.</summary>
        public static bool TryDecode(string code, IPAddress local, out IPAddress host, out int port)
        {
            host = null;
            port = 0;
            if (string.IsNullOrEmpty(code) || local == null) return false;
            code = code.Trim().ToUpperInvariant();
            if (code.Length != Length) return false;
            int v = 0;
            foreach (char c in code)
            {
                int d = Letters.IndexOf(c);
                if (d < 0) return false;
                v = v * Letters.Length + d;
            }
            int p = v & 3, b3 = (v >> 2) & 255, b2 = v >> 10;
            if (b2 > 255) return false;
            var lb = local.GetAddressBytes();
            if (lb.Length != 4) return false;
            host = new IPAddress(new[] { lb[0], lb[1], (byte)b2, (byte)b3 });
            port = Ports[p];
            return true;
        }
    }

    /// <summary>Finds this phone's address on the local Wi-Fi or hotspot.</summary>
    public static class LanAddress
    {
        public static bool IsPrivate(IPAddress a)
        {
            var b = a.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168));
        }

        /// <summary>
        /// The best local IPv4 address: a private address on a Wi-Fi or hotspot interface first (wlan, ap, swlan), then any private one,
        /// then whatever the system would use to reach the internet. Null when there is no network.
        /// </summary>
        public static IPAddress Find()
        {
            var found = new List<KeyValuePair<int, IPAddress>>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string n = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    bool wifi = n.Contains("wlan") || n.Contains("wi-fi") || n.Contains("wifi") || n.Contains("ap") || n.Contains("wireless");
                    bool cell = n.Contains("rmnet") || n.Contains("ccmni") || n.Contains("pdp") || n.Contains("vpn") || n.Contains("tun");
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        var a = ua.Address;
                        if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a) || !IsPrivate(a)) continue;
                        found.Add(new KeyValuePair<int, IPAddress>(cell ? 2 : wifi ? 0 : 1, a));
                    }
                }
            }
            catch (Exception) { }
            if (found.Count > 0) return found.OrderBy(p => p.Key).First().Value;

            // fallback: the address of the route to the internet (no packet is sent)
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect("10.255.255.255", 9);
                    var a = ((IPEndPoint)s.LocalEndPoint).Address;
                    if (!IPAddress.IsLoopback(a) && !a.Equals(IPAddress.Any)) return a;
                }
            }
            catch (Exception) { }
            return null;
        }
    }
}
