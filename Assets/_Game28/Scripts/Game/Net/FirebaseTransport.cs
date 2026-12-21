using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace Game28.Game.Net
{
    /// <summary>
    /// Online tables through Firebase's Realtime Database, over its plain web interface (no Firebase SDK). The host's phone is still the
    /// only real game; the database only carries the same text messages the Wi-Fi version carries, in two kinds of mailbox:
    ///   rooms/CODE/host          the uid of the phone that opened the table
    ///   rooms/CODE/seen          when the host last checked in (the server's clock), so an abandoned code can be reused
    ///   rooms/CODE/toHost/KEY    {f: sender uid, s: sender's session, m: message}, written by the other phones, read and cleared by the host
    ///   rooms/CODE/toClient/UID/KEY  {m: message}, written by the host, read and cleared by that phone
    /// Keys sort in the order they were written. Each side checks its mailbox a few times a second on a background thread and hands what it
    /// found to the main thread through <c>Poll</c>, exactly like the TCP version. An empty message is a heartbeat; 20 seconds of silence
    /// from the other side counts as gone.
    /// </summary>
    /// <summary>How often a phone looks at its mailbox. Fast while a match is played, Slow in the lobby and on result screens, Paused while the app is in the background.</summary>
    public enum Pace { Fast, Slow, Paused }

    /// <summary>A transport whose checking speed the game can change from the main thread.</summary>
    public interface IPaced
    {
        Pace Pace { get; set; }
    }

    /// <summary>A guest's transport that can tell the game the host has gone quiet and may come back.</summary>
    public interface IReconnecting
    {
        /// <summary>True when the host has been silent too long; false again when it is heard from. Raised on the main thread through Poll.</summary>
        event Action<bool> HostAwayChanged;
        /// <summary>Milliseconds left to wait for the host, while it is away.</summary>
        int AwayLeftMs { get; }
    }

    public static class Fb
    {
        /// <summary>Sleeps until the next check: the pace's interval, or in short steps while paused (so a resume is noticed quickly). Returns at once when asked to stop.</summary>
        internal static void Wait(Pace pace, Func<Pace> current, Func<bool> stopped)
        {
            int ms = pace == Pace.Fast ? OnlineTiming.PollMs : OnlineTiming.SlowPollMs;
            var w = Stopwatch.StartNew();
            while (w.ElapsedMilliseconds < ms && !stopped())
            {
                Thread.Sleep(50);
                var now = current();
                if (now != pace && (now == Pace.Fast || pace == Pace.Paused)) return; // sped up or resumed: check at once
            }
        }

        public static int PollMs => OnlineTiming.PollMs;
        public static int HeartbeatMs => OnlineTiming.HeartbeatMs;
        public static int TimeoutMs => OnlineTiming.TimeoutMs;
        public static readonly HttpMethod Patch = new HttpMethod("PATCH");

        /// <summary>Where problems with the connection are reported (the game sends them to the Unity console).</summary>
        public static Action<string> Log;

        /// <summary>Where the usage counters are reported once a minute (see <see cref="UsageReport"/>). Null: not reported.</summary>
        public static Action<string> UsageLog;

        /// <summary>Tests only: the address of a stand-in server that takes the place of the database and the sign-in. Null in the game.</summary>
        public static string TestServer;

        /// <summary>A message body only the transports understand: the host tells a phone it dropped that it must say hello again.</summary>
        public const string DroppedMark = "!dropped";

        // ---- usage counters: what this phone asked of Firebase, by kind of call. Bytes are an approximation: bodies, URLs and header text
        // (the real wire size also has TLS overhead, which Firebase counts too, so compare with the console's Usage tab).
        static readonly object usageLock = new object();
        static readonly Dictionary<string, long[]> usage = new Dictionary<string, long[]>();
        static readonly Stopwatch usageClock = Stopwatch.StartNew();
        static long lastUsageLog;

        public static void Count(string method, string url, long bytesOut, long bytesIn)
        {
            string op = method + " " + Category(url);
            lock (usageLock)
            {
                if (!usage.TryGetValue(op, out var c)) usage[op] = c = new long[3];
                c[0]++;
                c[1] += bytesOut;
                c[2] += bytesIn;
            }
        }

        /// <summary>"rooms/KQPM/toClient/UID.json?auth=..." becomes "toClient"; the sign-in calls become "auth".</summary>
        public static string Category(string url)
        {
            if (url.IndexOf("identitytoolkit", StringComparison.Ordinal) >= 0 || url.IndexOf("securetoken", StringComparison.Ordinal) >= 0) return "auth";
            int j = url.IndexOf(".json", StringComparison.Ordinal);
            int h = url.IndexOf("://", StringComparison.Ordinal);
            int s = h < 0 ? -1 : url.IndexOf('/', h + 3);
            if (s < 0 || j < s) return "other";
            var parts = url.Substring(s + 1, j - s - 1).Split('/');
            return parts.Length >= 3 ? parts[2] : parts.Length == 2 ? "room" : parts[0].Length == 0 ? "root" : parts[0];
        }

        /// <summary>One line per kind of call: requests, bytes sent, bytes received. With <paramref name="reset"/> the counters start again.</summary>
        public static string UsageReport(bool reset = false)
        {
            var sb = new StringBuilder();
            long req = 0, o = 0, i = 0;
            lock (usageLock)
            {
                foreach (var kv in usage)
                {
                    sb.Append("  ").Append(kv.Key).Append(": ").Append(kv.Value[0]).Append(" calls, out ").Append(kv.Value[1]).Append(" B, in ").Append(kv.Value[2]).Append(" B\n");
                    req += kv.Value[0]; o += kv.Value[1]; i += kv.Value[2];
                }
                if (reset) usage.Clear();
            }
            return "online usage: " + req + " calls, out " + o + " B, in " + i + " B\n" + sb;
        }

        /// <summary>Called from the background loops: writes the usage report about once a minute.</summary>
        internal static void LogUsageIfDue()
        {
            if (UsageLog == null) return;
            long now = usageClock.ElapsedMilliseconds;
            lock (usageLock)
            {
                if (now - lastUsageLog < OnlineTiming.UsageLogMs) return;
                lastUsageLog = now;
            }
            try { UsageLog(UsageReport(true)); } catch (Exception) { }
        }

        static long serverOffsetMs;
        static bool haveServerTime;
        /// <summary>The database's clock: this phone's clock corrected by the Date header of the last reply. 0 until a reply arrived.</summary>
        public static long ServerNowMs => haveServerTime ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + serverOffsetMs : 0;
        public static void NoteServerTime(DateTimeOffset serverDate)
        {
            serverOffsetMs = serverDate.ToUnixTimeMilliseconds() - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            haveServerTime = true;
        }

        static int seq;
        static readonly string Salt = Guid.NewGuid().ToString("N").Substring(0, 4);

        /// <summary>A key that sorts after every key this phone made before.</summary>
        public static string NewKey()
        {
            int n = Interlocked.Increment(ref seq) & 0xFFFF;
            return DateTime.UtcNow.Ticks.ToString("x16", CultureInfo.InvariantCulture) + n.ToString("x4", CultureInfo.InvariantCulture) + Salt;
        }

        public static string Quote(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }

    /// <summary>A small JSON reader for what the database sends back: objects, strings, numbers, null.</summary>
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            int i = 0;
            try { return Value(text, ref i); } catch (Exception) { return null; }
        }

        static void Skip(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        static object Value(string t, ref int i)
        {
            Skip(t, ref i);
            char c = t[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++;
                Skip(t, ref i);
                if (t[i] == '}') { i++; return d; }
                while (true)
                {
                    Skip(t, ref i);
                    string k = Str(t, ref i);
                    Skip(t, ref i);
                    if (t[i++] != ':') throw new FormatException();
                    d[k] = Value(t, ref i);
                    Skip(t, ref i);
                    if (t[i] == ',') { i++; continue; }
                    if (t[i] == '}') { i++; return d; }
                    throw new FormatException();
                }
            }
            if (c == '"') return Str(t, ref i);
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                Skip(t, ref i);
                if (t[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(t, ref i));
                    Skip(t, ref i);
                    if (t[i] == ',') { i++; continue; }
                    if (t[i] == ']') { i++; return l; }
                    throw new FormatException();
                }
            }
            int s = i;
            while (i < t.Length && ",}] \t\r\n".IndexOf(t[i]) < 0) i++;
            string w = t.Substring(s, i - s);
            if (w == "null") return null;
            if (w == "true") return true;
            if (w == "false") return false;
            return double.Parse(w, CultureInfo.InvariantCulture);
        }

        static string Str(string t, ref int i)
        {
            if (t[i++] != '"') throw new FormatException();
            var sb = new StringBuilder();
            while (true)
            {
                char c = t[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                c = t[i++];
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)int.Parse(t.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; break;
                    default: sb.Append(c); break;
                }
            }
        }
    }

    /// <summary>Signs in anonymously and talks to the database. Used from one background thread at a time.</summary>
    public sealed class FbClient
    {
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };

        /// <summary>Lets the app keep the sign-in between runs, so a phone keeps the same uid. Both are optional.</summary>
        public static Func<string> LoadRefreshToken;
        public static Action<string> SaveRefreshToken;

        readonly string dbUrl, apiKey;
        readonly Stopwatch clock = Stopwatch.StartNew();
        string idToken, refreshToken;
        long expiresAtMs;

        public string Uid { get; private set; }

        public FbClient(string dbUrl = null, string apiKey = null)
        {
            this.dbUrl = (dbUrl ?? Fb.TestServer ?? OnlineConfig.DatabaseUrl).TrimEnd('/');
            this.apiKey = apiKey ?? OnlineConfig.ApiKey;
        }

        public bool SignIn()
        {
            string saved = null;
            try { saved = LoadRefreshToken?.Invoke(); } catch (Exception) { }
            if (!string.IsNullOrEmpty(saved) && Refresh(saved)) return true;
            var r = Send(HttpMethod.Post, (Fb.TestServer != null ? Fb.TestServer + "/identitytoolkit/signUp" : "https://identitytoolkit.googleapis.com/v1/accounts:signUp") + "?key=" + apiKey, "{\"returnSecureToken\":true}", "application/json");
            return TakeTokens(r.Item1, r.Item2, "idToken", "refreshToken", "localId", "expiresIn");
        }

        bool Refresh(string token)
        {
            var r = Send(HttpMethod.Post, (Fb.TestServer != null ? Fb.TestServer + "/securetoken/token" : "https://securetoken.googleapis.com/v1/token") + "?key=" + apiKey,
                "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(token), "application/x-www-form-urlencoded");
            return TakeTokens(r.Item1, r.Item2, "id_token", "refresh_token", "user_id", "expires_in");
        }

        bool TakeTokens(int status, string body, string idKey, string refreshKey, string uidKey, string expKey)
        {
            if (status != 200 || !(MiniJson.Parse(body) is Dictionary<string, object> d)) return false;
            if (!d.TryGetValue(idKey, out var id) || !d.TryGetValue(refreshKey, out var rt) || !d.TryGetValue(uidKey, out var uid)) return false;
            idToken = id as string;
            refreshToken = rt as string;
            Uid = uid as string;
            double secs = 3600;
            if (d.TryGetValue(expKey, out var e)) double.TryParse(Convert.ToString(e, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out secs);
            expiresAtMs = clock.ElapsedMilliseconds + (long)(secs * 1000);
            try { SaveRefreshToken?.Invoke(refreshToken); } catch (Exception) { }
            return idToken != null && refreshToken != null && Uid != null;
        }

        /// <summary>Renews the sign-in when it is about to run out.</summary>
        public bool KeepFresh()
        {
            if (expiresAtMs - clock.ElapsedMilliseconds > 300000) return true;
            return Refresh(refreshToken);
        }

        /// <summary>One database call. Returns the HTTP status (0 when the network failed) and the body.</summary>
        public Tuple<int, string> Db(HttpMethod method, string path, string json = null, bool silent = false, string query = null)
            => Send(method, dbUrl + "/" + path + ".json?auth=" + Uri.EscapeDataString(idToken ?? "") + (silent ? "&print=silent" : "") + (query != null ? "&" + query : ""), json, "application/json");

        static Tuple<int, string> Send(HttpMethod method, string url, string body, string type)
        {
            try
            {
                long sent = url.Length + (body != null ? Encoding.UTF8.GetByteCount(body) : 0) + 200; // 200: the request line and headers, roughly
                using (var req = new HttpRequestMessage(method, url))
                {
                    if (body != null) req.Content = new StringContent(body, Encoding.UTF8, type);
                    using (var res = Http.SendAsync(req).GetAwaiter().GetResult())
                    {
                        var r = Tuple.Create((int)res.StatusCode, res.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                        if (res.Headers.Date.HasValue) Fb.NoteServerTime(res.Headers.Date.Value);
                        Fb.Count(method.Method, url, sent, Encoding.UTF8.GetByteCount(r.Item2) + res.Headers.ToString().Length + res.Content.Headers.ToString().Length + 20);
                        if (r.Item1 >= 300) Fb.Log?.Invoke(method + " " + Redact(url) + " -> " + r.Item1 + " " + (r.Item2.Length > 200 ? r.Item2.Substring(0, 200) : r.Item2));
                        return r;
                    }
                }
            }
            catch (Exception e)
            {
                Fb.Count(method.Method, url, url.Length + 200, 0);
                Fb.Log?.Invoke(method + " " + Redact(url) + " failed: " + e.GetType().Name + ": " + e.Message);
                return Tuple.Create(0, "");
            }
        }

        static string Redact(string url)
        {
            int i = url.IndexOf("auth=", StringComparison.Ordinal);
            int j = url.IndexOf("key=", StringComparison.Ordinal);
            if (i >= 0) url = url.Substring(0, i) + "auth=…";
            else if (j >= 0) url = url.Substring(0, j) + "key=…";
            return url;
        }

        public static bool Ok(Tuple<int, string> r) => r.Item1 >= 200 && r.Item1 < 300;

        /// <summary>The children of a mailbox, oldest first.</summary>
        public static List<KeyValuePair<string, Dictionary<string, object>>> Mailbox(Tuple<int, string> r)
        {
            var list = new List<KeyValuePair<string, Dictionary<string, object>>>();
            if (r.Item1 != 200 || !(MiniJson.Parse(r.Item2) is Dictionary<string, object> d)) return list;
            foreach (var kv in d) if (kv.Value is Dictionary<string, object> m) list.Add(new KeyValuePair<string, Dictionary<string, object>>(kv.Key, m));
            list.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            return list;
        }

        public static string Text(Dictionary<string, object> m, string key) => m.TryGetValue(key, out var v) ? v as string : null;

        /// <summary>A write that removes these children.</summary>
        public static string Removing(IEnumerable<string> keys)
        {
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (var k in keys) { if (!first) sb.Append(','); first = false; sb.Append(Fb.Quote(k)).Append(":null"); }
            return sb.Append('}').ToString();
        }
    }

    /// <summary>The host's side through the database: opens a table under a random 4-letter code and serves the other phones.</summary>
    public sealed class FirebaseHost : IHostTransport, IPaced
    {
        sealed class Peer
        {
            public int Id;
            public string Uid, Session, LastKey = "";
            public long Heard, Sent;
            public bool Closing;
        }

        struct Out { public string Key, Body; }

        readonly FbClient fb = new FbClient();
        readonly ConcurrentQueue<Action> pending = new ConcurrentQueue<Action>();
        readonly ConcurrentDictionary<int, string> uidOf = new ConcurrentDictionary<int, string>();
        readonly ConcurrentQueue<KeyValuePair<int, Out>> outbox = new ConcurrentQueue<KeyValuePair<int, Out>>();
        readonly ConcurrentQueue<int> closing = new ConcurrentQueue<int>();
        readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();
        readonly Dictionary<string, List<Out>> unsent = new Dictionary<string, List<Out>>();
        readonly Dictionary<string, string> dead = new Dictionary<string, string>(); // uid -> the session that was dropped
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Random rng = new Random();
        readonly string wanted;
        readonly bool resumeOnly;
        volatile bool stop, keepRoom;
        volatile Pace pace = Pace.Fast;
        int nextId = 1;
        long lastSeen;
        bool rulesChecked, lostOwner, deleted;
        readonly string instance = Guid.NewGuid().ToString("N").Substring(0, 8);

        public event Action<int> Connected;
        public event Action<int, string> Received;
        public event Action<int> Disconnected;
        /// <summary>The table is open; the argument is its 4-letter code.</summary>
        public event Action<string> Opened;
        /// <summary>The table could not be opened (no internet, sign-in refused, rules not set up).</summary>
        public event Action<string> Failed;

        /// <summary>The room code, empty until <see cref="Opened"/>.</summary>
        public string Code { get; private set; } = "";

        public Pace Pace { get => pace; set => pace = value; }

        /// <summary>Names this opening of the table. Messages from other phones must carry it; a table opened again later has another one.</summary>
        public string Instance => instance;

        /// <param name="code">A code to use (tests); by default a random free one is chosen.</param>
        /// <param name="resume">Open this phone's own table again (<paramref name="code"/> is required): it works only if the table is still this phone's, and never takes another code.</param>
        public FirebaseHost(string code = null, bool resume = false)
        {
            wanted = code;
            resumeOnly = resume && code != null;
            new Thread(Run) { IsBackground = true, Name = "g28-fb-host" }.Start();
        }

        string RandomCode()
        {
            var c = new char[RoomCode.Length];
            for (int i = 0; i < c.Length; i++) c[i] = RoomCode.Letters[rng.Next(RoomCode.Letters.Length)];
            return new string(c);
        }

        void Fail(string why) { pending.Enqueue(() => Failed?.Invoke(why)); }

        void Run()
        {
            try
            {
                if (!fb.SignIn()) { Fail("Could not sign in. Check the internet connection."); return; }
                Sweep();
                if (!Claim()) return;
                if (!stop) pending.Enqueue(() => Opened?.Invoke(Code));
                long badSince = -1;
                while (!stop)
                {
                    if (pace == Pace.Paused) { Fb.Wait(Pace.Paused, () => pace, () => stop); continue; } // in the background: no requests at all
                    bool ok = Tick();
                    if (lostOwner) { Fail("Another phone has taken over this table."); return; } // not ours any more: leave it alone
                    long now = clock.ElapsedMilliseconds;
                    if (ok) badSince = -1;
                    else if (badSince < 0) badSince = now;
                    else if (now - badSince > OnlineTiming.HostAwayMs) { Fail("Lost the connection to the internet."); DeleteRoom(); return; } // friends wait this long too
                    Fb.Wait(pace, () => pace, () => stop);
                }
                Flush();
                if (!keepRoom) DeleteRoom();
            }
            catch (Exception e) { Fb.Log?.Invoke(e.ToString()); Fail("Online play stopped: " + e.Message); DeleteRoom(); }
        }

        /// <summary>Removes the table from the database, once, whichever way the host stops (a closed table, lost internet, an error).</summary>
        void DeleteRoom()
        {
            if (deleted || lostOwner || Code.Length == 0) return;
            deleted = true;
            try { fb.Db(Fb.Patch, "", "{\"rooms/" + Code + "\":null,\"live/" + Code + "\":null}", true); }
            catch (Exception e) { Fb.Log?.Invoke("could not delete the table: " + e.Message); }
        }

        /// <summary>A refused read of our own mailbox means either our sign-in lapsed or the table is no longer ours: the table's owner decides which.</summary>
        void CheckOwner()
        {
            var h = fb.Db(HttpMethod.Get, "rooms/" + Code + "/host");
            if (h.Item1 != 200) return;
            if (!(MiniJson.Parse(h.Item2) is string uid && uid == fb.Uid)) { lostOwner = true; return; }
            var i = fb.Db(HttpMethod.Get, "rooms/" + Code + "/i");
            if (i.Item1 == 200 && !(MiniJson.Parse(i.Item2) is string inst && inst == instance)) lostOwner = true; // another opening of this table (the same phone twice)
        }

        /// <summary>
        /// Removes tables whose lease ran out (their host is gone: app killed, no internet for good), a few at a time, each time a table is
        /// opened. Only entries older than the stale limit are asked for, and the rules check that again, so a live table can never go.
        /// Running it twice, or on two phones at once, is harmless. Needs a reply from the server first (its clock); without one it does nothing.
        /// </summary>
        void Sweep()
        {
            try
            {
                long server = Fb.ServerNowMs;
                if (server == 0 || OnlineTiming.SweepCount <= 0) return;
                long before = server - OnlineTiming.StaleMs - 5000;
                var r = fb.Db(HttpMethod.Get, "live", null, false,
                    "orderBy=%22%24value%22&endAt=" + before.ToString(CultureInfo.InvariantCulture) + "&limitToFirst=" + OnlineTiming.SweepCount);
                if (r.Item1 != 200 || !(MiniJson.Parse(r.Item2) is Dictionary<string, object> d) || d.Count == 0) return;
                var sb = new StringBuilder("{");
                bool first = true;
                foreach (var code in d.Keys)
                {
                    if (code.Length != RoomCode.Length) continue; // never touch anything that is not a table code
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(Fb.Quote("rooms/" + code)).Append(":null,").Append(Fb.Quote("live/" + code)).Append(":null");
                }
                if (first) return;
                var w = fb.Db(Fb.Patch, "", sb.Append('}').ToString(), true);
                Fb.Log?.Invoke("removed " + d.Count + " abandoned table(s): " + w.Item1);
            }
            catch (Exception e) { Fb.Log?.Invoke("sweep failed: " + e.Message); }
        }

        bool Claim()
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                if (stop) return false; // a second tap on Host, or Back, while the code was being chosen: do not open a table nobody wants
                string code = attempt == 0 && wanted != null ? wanted : RandomCode();
                var r = fb.Db(Fb.Patch, "", ClaimBody(code));
                if (r.Item1 == 0) { Fail("Could not reach the server. Check the internet connection."); return false; }
                if (resumeOnly && r.Item1 >= 400) { Fail("The table could not be opened again."); return false; }
                if (r.Item1 == 401 || r.Item1 == 403)
                {
                    // either this code is taken (its table is alive), or the rules refuse everybody: check once which
                    if (!rulesChecked)
                    {
                        rulesChecked = true;
                        if (!TestRules()) { Fail("The online tables are not set up yet (database rules)."); return false; }
                    }
                    continue;
                }
                if (!FbClient.Ok(r)) { Fail("Could not open an online table (" + r.Item1 + ")."); return false; }
                Code = code;
                lastSeen = clock.ElapsedMilliseconds;
                fb.Db(HttpMethod.Delete, "rooms/" + code + "/toHost", null, true);
                fb.Db(HttpMethod.Delete, "rooms/" + code + "/toClient", null, true);
                return true;
            }
            Fail("Could not find a free table code. Try again.");
            return false;
        }

        /// <summary>One write that opens a table: its owner, this opening's name and its lease (the server's clock). All three or none.</summary>
        string ClaimBody(string code) =>
            "{\"rooms/" + code + "/host\":" + Fb.Quote(fb.Uid) + ",\"rooms/" + code + "/i\":" + Fb.Quote(instance) + ",\"live/" + code + "\":{\".sv\":\"timestamp\"}}";

        // Tells "this code is taken" from "the rules refuse everything" (or are the old ones): the same kind of write on a code nobody uses.
        bool TestRules()
        {
            string probe = "ZZ" + RandomCode().Substring(0, 2);
            var r = fb.Db(Fb.Patch, "", ClaimBody(probe));
            if (!FbClient.Ok(r)) return false;
            fb.Db(Fb.Patch, "", "{\"rooms/" + probe + "\":null,\"live/" + probe + "\":null}", true);
            return true;
        }

        void RenewLease()
        {
            var r = fb.Db(HttpMethod.Put, "live/" + Code, "{\".sv\":\"timestamp\"}", true);
            if (r.Item1 == 401 || r.Item1 == 403) CheckOwner();
            lastSeen = clock.ElapsedMilliseconds;
        }

        bool Tick()
        {
            bool ok = fb.KeepFresh();
            long now = clock.ElapsedMilliseconds;

            var r = fb.Db(HttpMethod.Get, "rooms/" + Code + "/toHost");
            ok &= r.Item1 == 200;
            if (r.Item1 == 401 || r.Item1 == 403) CheckOwner();
            var items = FbClient.Mailbox(r);
            if (items.Count > 0)
            {
                foreach (var it in items) TakeIn(it.Key, it.Value, now);
                fb.Db(Fb.Patch, "rooms/" + Code + "/toHost", FbClient.Removing(items.ConvertAll(i => i.Key)), true);
            }

            foreach (var p in new List<Peer>(peers.Values))
                if (!p.Closing && now - p.Heard > Fb.TimeoutMs)
                {
                    int id = p.Id;
                    string uid = p.Uid;
                    Drop(p);
                    pending.Enqueue(() => Disconnected?.Invoke(id));
                    // a phone that was only in the background must learn it lost its seat, or it would wait for a host that has forgotten it
                    fb.Db(Fb.Patch, "rooms/" + Code + "/toClient/" + uid, "{" + Fb.Quote(Fb.NewKey()) + ":{\"m\":" + Fb.Quote(Fb.DroppedMark) + "}}", true);
                }

            ok &= Flush();
            if (now - lastSeen > OnlineTiming.LeaseMs) RenewLease();
            Fb.LogUsageIfDue();
            return ok;
        }

        void TakeIn(string key, Dictionary<string, object> m, long now)
        {
            string uid = FbClient.Text(m, "f"), session = FbClient.Text(m, "s") ?? "", body = FbClient.Text(m, "m") ?? "";
            if (uid == null || FbClient.Text(m, "i") != instance) return; // a message meant for another opening of this table
            if (dead.TryGetValue(uid, out var gone) && gone == session) return;
            peers.TryGetValue(uid, out var p);
            if (p != null && p.Session != session)
            {
                // the same phone starting over: the old connection is over
                int old = p.Id;
                Drop(p);
                pending.Enqueue(() => Disconnected?.Invoke(old));
                p = null;
            }
            if (p == null)
            {
                p = new Peer { Id = nextId++, Uid = uid, Session = session, Heard = now, Sent = now };
                peers[uid] = p;
                uidOf[p.Id] = uid;
                int id = p.Id;
                pending.Enqueue(() => Connected?.Invoke(id));
            }
            if (string.CompareOrdinal(key, p.LastKey) <= 0) return; // already handled
            p.LastKey = key;
            p.Heard = now;
            if (body.Length > 0)
            {
                int id = p.Id;
                pending.Enqueue(() => Received?.Invoke(id, body));
            }
        }

        void Drop(Peer p)
        {
            peers.Remove(p.Uid);
            dead[p.Uid] = p.Session;
            uidOf.TryRemove(p.Id, out _);
            unsent.Remove(p.Uid);
        }

        bool Flush()
        {
            while (closing.TryDequeue(out int cid))
                if (uidOf.TryGetValue(cid, out var cu) && peers.TryGetValue(cu, out var cp)) cp.Closing = true;
            while (outbox.TryDequeue(out var o))
            {
                if (!uidOf.TryGetValue(o.Key, out var uid) || !peers.ContainsKey(uid)) continue;
                if (!unsent.TryGetValue(uid, out var list)) unsent[uid] = list = new List<Out>();
                list.Add(o.Value);
            }
            long now = clock.ElapsedMilliseconds;
            bool ok = true;
            // one write carries everything for every phone (rooms/CODE/toClient/UID/KEY paths), instead of one request per phone
            var body = new StringBuilder("{");
            var sending = new List<Peer>();
            bool any = false;
            foreach (var p in new List<Peer>(peers.Values))
            {
                unsent.TryGetValue(p.Uid, out var list);
                if ((list == null || list.Count == 0) && !p.Closing && now - p.Sent >= Fb.HeartbeatMs)
                {
                    if (list == null) unsent[p.Uid] = list = new List<Out>();
                    list.Add(new Out { Key = Fb.NewKey(), Body = "" });
                }
                if (list != null && list.Count > 0)
                {
                    foreach (var o in list)
                    {
                        if (any) body.Append(',');
                        any = true;
                        body.Append(Fb.Quote(p.Uid + "/" + o.Key)).Append(":{\"m\":").Append(Fb.Quote(o.Body)).Append('}');
                    }
                    sending.Add(p);
                }
                else if (p.Closing) Drop(p);
            }
            if (any)
            {
                var r = fb.Db(Fb.Patch, "rooms/" + Code + "/toClient", body.Append('}').ToString(), true);
                if (r.Item1 == 401 || r.Item1 == 403) CheckOwner();
                if (FbClient.Ok(r))
                    foreach (var p in sending)
                    {
                        unsent[p.Uid].Clear();
                        p.Sent = now;
                        if (p.Closing) Drop(p);
                    }
                else ok = false;
            }
            return ok;
        }

        public void Poll()
        {
            while (pending.TryDequeue(out var a)) a();
        }

        public void Send(int connection, string message)
        {
            if (message == null) return;
            outbox.Enqueue(new KeyValuePair<int, Out>(connection, new Out { Key = Fb.NewKey(), Body = message }));
        }

        /// <summary>Sends what is already queued to that phone, then lets it go (no Disconnected event, like closing a TCP link).</summary>
        public void Close(int connection) => closing.Enqueue(connection);

        public void Shutdown() => stop = true;

        /// <summary>Stops without removing the table, so the same phone can open it again soon (the app is being closed in the middle of a match).</summary>
        public void Suspend()
        {
            keepRoom = true;
            stop = true;
        }
    }

    /// <summary>A joining phone's side through the database. Connected arrives once the table is found; Disconnected if it is not, or is lost.</summary>
    public sealed class FirebaseJoin : IClientTransport, IPaced, IReconnecting
    {
        struct Out { public string Key, Body; }

        readonly FbClient fb = new FbClient();
        readonly ConcurrentQueue<Action> pending = new ConcurrentQueue<Action>();
        readonly ConcurrentQueue<Out> outbox = new ConcurrentQueue<Out>();
        readonly List<Out> unsent = new List<Out>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly string code;
        string session = Guid.NewGuid().ToString("N").Substring(0, 8);
        volatile bool connected, stop, flushThenStop;
        volatile Pace pace = Pace.Fast;
        bool away;
        long awayStart;
        volatile int awayLeft;
        string lastKey = "", instance = "";
        long heard, sent;

        public event Action Connected;
        public event Action<string> Received;
        public event Action Disconnected;

        public bool IsConnected => connected;
        public Pace Pace { get => pace; set => pace = value; }
        public event Action<bool> HostAwayChanged;
        public int AwayLeftMs => awayLeft;
        /// <summary>Why joining or staying failed, for the screen. Set before Disconnected.</summary>
        public string Failure { get; private set; }

        public FirebaseJoin(string code)
        {
            this.code = (code ?? "").Trim().ToUpperInvariant();
            new Thread(Run) { IsBackground = true, Name = "g28-fb-join" }.Start();
        }

        void Lost(string why)
        {
            if (flushThenStop || (stop && !connected)) return;
            Failure = why;
            connected = false;
            stop = true;
            pending.Enqueue(() => Disconnected?.Invoke());
        }

        void Run()
        {
            try
            {
                if (!fb.SignIn()) { Lost("Could not sign in. Check the internet connection."); return; }
                var r = fb.Db(HttpMethod.Get, "rooms/" + code + "/host");
                if (r.Item1 == 0) { Lost("Could not reach the server. Check the internet connection."); return; }
                if (r.Item1 != 200) { Lost("The online tables are not set up yet (database rules)."); return; }
                if (!(MiniJson.Parse(r.Item2) is string)) { Lost("No table has the code " + code + "."); return; }
                var ri = fb.Db(HttpMethod.Get, "rooms/" + code + "/i");
                if (ri.Item1 == 0) { Lost("Could not reach the server. Check the internet connection."); return; }
                if (!(MiniJson.Parse(ri.Item2) is string inst)) { Lost("This table was opened by an older version of the game."); return; }
                instance = inst;
                heard = sent = clock.ElapsedMilliseconds;
                connected = true;
                pending.Enqueue(() => Connected?.Invoke());
                while (!stop)
                {
                    if (pace == Pace.Paused && !flushThenStop) { Fb.Wait(Pace.Paused, () => pace, () => stop); continue; }
                    Tick();
                    if (flushThenStop && unsent.Count == 0 && outbox.IsEmpty) break;
                    Fb.Wait(away ? Pace.Slow : pace, () => pace, () => stop);
                }
            }
            catch (Exception e) { Fb.Log?.Invoke(e.ToString()); Lost("Online play stopped: " + e.Message); }
        }

        void Tick()
        {
            fb.KeepFresh();
            long now = clock.ElapsedMilliseconds;

            var r = fb.Db(HttpMethod.Get, "rooms/" + code + "/toClient/" + fb.Uid);
            var items = FbClient.Mailbox(r);
            if (items.Count > 0)
            {
                heard = now;
                foreach (var it in items)
                {
                    if (string.CompareOrdinal(it.Key, lastKey) <= 0) continue;
                    lastKey = it.Key;
                    string body = FbClient.Text(it.Value, "m") ?? "";
                    if (body == Fb.DroppedMark) { SayHelloAgain(now); continue; }
                    if (body.Length > 0) pending.Enqueue(() => { if (connected) Received?.Invoke(body); });
                }
                fb.Db(Fb.Patch, "rooms/" + code + "/toClient/" + fb.Uid, FbClient.Removing(items.ConvertAll(i => i.Key)), true);
            }

            while (outbox.TryDequeue(out var o)) unsent.Add(o);
            if (unsent.Count == 0 && now - sent >= Fb.HeartbeatMs && !flushThenStop) unsent.Add(new Out { Key = Fb.NewKey(), Body = "" });
            if (unsent.Count > 0)
            {
                var sb = new StringBuilder("{");
                for (int i = 0; i < unsent.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(Fb.Quote(unsent[i].Key)).Append(":{\"f\":").Append(Fb.Quote(fb.Uid)).Append(",\"s\":").Append(Fb.Quote(session))
                      .Append(",\"i\":").Append(Fb.Quote(instance)).Append(",\"m\":").Append(Fb.Quote(unsent[i].Body)).Append('}');
                }
                var w = fb.Db(Fb.Patch, "rooms/" + code + "/toHost", sb.Append('}').ToString(), true);
                if (FbClient.Ok(w)) { unsent.Clear(); sent = now; }
                else if (w.Item1 == 401 || w.Item1 == 403) CheckRoom(now);
            }

            Fb.LogUsageIfDue();
            if (now - heard > Fb.TimeoutMs)
            {
                // quiet for too long: the host may only be away (no internet, another app in front). Wait for it for a while before giving up.
                if (!away)
                {
                    away = true;
                    awayStart = now;
                    pending.Enqueue(() => { if (connected) HostAwayChanged?.Invoke(true); });
                }
                awayLeft = (int)Math.Max(0, OnlineTiming.HostAwayMs - (now - awayStart));
                if (now - awayStart > OnlineTiming.HostAwayMs) Lost("The host did not come back.");
            }
            else if (away)
            {
                away = false;
                awayLeft = 0;
                pending.Enqueue(() => { if (connected) HostAwayChanged?.Invoke(false); });
            }
        }

        /// <summary>The host dropped this phone (it was silent too long) and has put its seat in the computer's hands: ask for the seat again as a new visitor.</summary>
        void SayHelloAgain(long now)
        {
            session = Guid.NewGuid().ToString("N").Substring(0, 8);
            unsent.Clear();
            while (outbox.TryDequeue(out _)) { }
            heard = sent = now;
            pending.Enqueue(() => { if (connected) Connected?.Invoke(); });
        }

        /// <summary>
        /// A write was refused: the table is gone (the host closed it, or it was swept), or the host opened it again (a new instance after
        /// coming back), in which case this phone takes the new name and says hello again as it did when it first joined.
        /// </summary>
        void CheckRoom(long now)
        {
            var h = fb.Db(HttpMethod.Get, "rooms/" + code + "/host");
            if (h.Item1 != 200) return;
            if (!(MiniJson.Parse(h.Item2) is string)) { Lost("The host closed the table."); return; }
            var i = fb.Db(HttpMethod.Get, "rooms/" + code + "/i");
            if (i.Item1 != 200 || !(MiniJson.Parse(i.Item2) is string inst) || inst == instance) return;
            instance = inst;
            unsent.Clear();
            while (outbox.TryDequeue(out _)) { }
            heard = sent = now;
            lastKey = "";
            pending.Enqueue(() => { if (connected) Connected?.Invoke(); });
        }

        public void Poll()
        {
            while (pending.TryDequeue(out var a)) a();
        }

        public void Send(string message)
        {
            if (message == null || (!connected && !flushThenStop)) return;
            outbox.Enqueue(new Out { Key = Fb.NewKey(), Body = message });
        }

        /// <summary>Sends what is queued (a goodbye, say), then stops. Nothing more arrives.</summary>
        public void Close()
        {
            connected = false;
            flushThenStop = true;
        }
    }
}
