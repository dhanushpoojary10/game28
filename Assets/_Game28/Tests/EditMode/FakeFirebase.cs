using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Game28.Game.Net;

namespace Game28.Tests
{
    /// <summary>
    /// A stand-in for the Realtime Database and its sign-in, in this process, so the online tables can be tested without the internet.
    /// It speaks the part of the web interface the game uses (GET, PUT, PATCH with paths, DELETE, <c>print=silent</c>, the server timestamp,
    /// <c>orderBy="$value"</c> with <c>endAt</c> and <c>limitToFirst</c>) and applies the same decisions as Docs/firebase-rules.json for the
    /// writes the game makes. It is not the real rules engine: the real rules still have to be tried in the Rules Playground.
    /// </summary>
    sealed class FakeFirebase : IDisposable
    {
        public const long StaleMs = 600000;
        readonly HttpListener listener = new HttpListener();
        readonly Thread thread;
        readonly object gate = new object();
        Dictionary<string, object> root = new Dictionary<string, object>();
        int users;
        public string Url { get; }
        public int Requests, Refused;
        public readonly List<string> Log = new List<string>();

        public FakeFirebase()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            Url = "http://localhost:" + port;
            listener.Prefixes.Add(Url + "/");
            listener.Start();
            thread = new Thread(Serve) { IsBackground = true, Name = "fake-firebase" };
            thread.Start();
        }

        public void Dispose()
        {
            try { listener.Stop(); listener.Close(); } catch (Exception) { }
        }

        static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // ------------------------------------------------------------------ data helpers (call with the gate held)

        static string[] Parts(string path) => path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

        object GetAt(string path)
        {
            object node = root;
            foreach (var p in Parts(path))
            {
                if (!(node is Dictionary<string, object> d) || !d.TryGetValue(p, out node)) return null;
            }
            return node;
        }

        void SetAt(string path, object v)
        {
            var parts = Parts(path);
            if (parts.Length == 0) { root = v as Dictionary<string, object> ?? new Dictionary<string, object>(); return; }
            var node = root;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                if (!node.TryGetValue(parts[i], out var next) || !(next is Dictionary<string, object> nd))
                {
                    if (v == null) return;
                    nd = new Dictionary<string, object>();
                    node[parts[i]] = nd;
                }
                node = nd;
            }
            if (v == null) node.Remove(parts[parts.Length - 1]); else node[parts[parts.Length - 1]] = v;
            Prune(root);
        }

        static void Prune(Dictionary<string, object> d)
        {
            foreach (var k in d.Keys.ToList())
                if (d[k] is Dictionary<string, object> c) { Prune(c); if (c.Count == 0) d.Remove(k); }
        }

        static object Resolve(object v)
        {
            if (v is Dictionary<string, object> d)
            {
                if (d.Count == 1 && d.TryGetValue(".sv", out var sv) && sv as string == "timestamp") return (double)NowMs;
                foreach (var k in d.Keys.ToList()) d[k] = Resolve(d[k]);
            }
            return v;
        }

        // ------------------------------------------------------------------ test controls

        public object Read(string path) { lock (gate) return GetAt(path); }
        public bool Exists(string path) { lock (gate) return GetAt(path) != null; }
        public void Put(string path, object v) { lock (gate) SetAt(path, v); }

        /// <summary>Makes a table look as if its host stopped renewing the lease <paramref name="ageMs"/> ago.</summary>
        public void AgeLease(string code, long ageMs) { lock (gate) SetAt("live/" + code, (double)(NowMs - ageMs)); }

        /// <summary>A table as an old host phone left it: owned by someone else, with a lease of the given age.</summary>
        public void AddTable(string code, string hostUid, long leaseAgeMs)
        {
            lock (gate)
            {
                SetAt("rooms/" + code + "/host", hostUid);
                SetAt("rooms/" + code + "/i", "old00000");
                SetAt("live/" + code, (double)(NowMs - leaseAgeMs));
            }
        }

        public int Count(string path) { lock (gate) return GetAt(path) is Dictionary<string, object> d ? d.Count : 0; }

        // ------------------------------------------------------------------ the rules (the decisions the game depends on)

        bool Allowed(string uid, List<KeyValuePair<string, object>> writes)
        {
            foreach (var w in writes)
            {
                var p = Parts(w.Key);
                if (p.Length == 0) return false;
                if (p[0] == "live")
                {
                    if (p.Length != 2) return false;
                    string code = p[1];
                    var host = GetAt("rooms/" + code + "/host") as string;
                    var live = GetAt("live/" + code) as double?;
                    if (host == null || host == uid || live == null || live < NowMs - StaleMs) continue;
                    return false;
                }
                if (p[0] != "rooms" || p.Length < 2) return false;
                {
                    string code = p[1];
                    var host = GetAt("rooms/" + code + "/host") as string;
                    var live = GetAt("live/" + code) as double?;
                    bool stale = live == null || live < NowMs - StaleMs;
                    if (p.Length == 2)
                    {
                        if (host == uid || (w.Value == null && stale)) continue;
                        return false;
                    }
                    string sub = p[2];
                    if (sub == "host" || sub == "i")
                    {
                        if (host == null || host == uid || stale) continue;
                        return false;
                    }
                    if (sub == "toHost")
                    {
                        if (host == null) return false;
                        if (host == uid) continue;
                        if (p.Length == 4 && w.Value is Dictionary<string, object> m
                            && m.TryGetValue("f", out var f) && f as string == uid
                            && m.TryGetValue("i", out var i) && i as string == GetAt("rooms/" + code + "/i") as string
                            && GetAt(w.Key) == null) continue;
                        return false;
                    }
                    if (sub == "toClient")
                    {
                        if (host == uid) continue;
                        if (host != null && p.Length >= 4 && p[3] == uid) continue;
                        return false;
                    }
                    if (host == uid) continue;
                    return false;
                }
            }
            return true;
        }

        bool Readable(string uid, string path, Dictionary<string, string> query)
        {
            var p = Parts(path);
            if (p.Length == 1 && p[0] == "live")
            {
                return query.TryGetValue("orderBy", out var ob) && ob == "\"$value\"" && query.TryGetValue("endAt", out var e)
                       && long.TryParse(e, out var end) && end <= NowMs - StaleMs && query.TryGetValue("limitToFirst", out var l) && int.Parse(l) <= 10;
            }
            if (p.Length >= 3 && p[0] == "rooms" && p[2] == "toHost") return GetAt("rooms/" + p[1] + "/host") as string == uid;
            if (p.Length >= 4 && p[0] == "rooms" && p[2] == "toClient") return p[3] == uid;
            if (p.Length >= 3 && p[0] == "rooms" && (p[2] == "host" || p[2] == "i")) return true;
            return false;
        }

        // ------------------------------------------------------------------ the web interface

        void Serve()
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = listener.GetContext(); } catch (Exception) { return; }
                try { Handle(ctx); }
                catch (Exception e) { Reply(ctx, 500, e.Message); }
            }
        }

        static void Reply(HttpListenerContext ctx, int status, string body)
        {
            try
            {
                var bytes = Encoding.UTF8.GetBytes(body ?? "");
                ctx.Response.StatusCode = status;
                ctx.Response.Headers["Date"] = DateTime.UtcNow.ToString("R", CultureInfo.InvariantCulture);
                ctx.Response.ContentType = "application/json";
                ctx.Response.ContentLength64 = bytes.Length;
                ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                ctx.Response.Close();
            }
            catch (Exception) { }
        }

        void Handle(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            string body = req.HasEntityBody ? new StreamReader(req.InputStream, Encoding.UTF8).ReadToEnd() : "";
            string path = req.Url.AbsolutePath;
            Interlocked.Increment(ref Requests);

            if (path.StartsWith("/identitytoolkit/"))
            {
                int n = Interlocked.Increment(ref users);
                Reply(ctx, 200, "{\"idToken\":\"tok-user" + n + "\",\"refreshToken\":\"ref-user" + n + "\",\"localId\":\"user" + n + "\",\"expiresIn\":\"3600\"}");
                return;
            }
            if (path.StartsWith("/securetoken/"))
            {
                var m = System.Text.RegularExpressions.Regex.Match(body, "refresh_token=(ref-user\\d+)");
                if (!m.Success) { Reply(ctx, 400, "{}"); return; }
                string u = m.Groups[1].Value.Substring(4);
                Reply(ctx, 200, "{\"id_token\":\"tok-" + u + "\",\"refresh_token\":\"" + m.Groups[1].Value + "\",\"user_id\":\"" + u + "\",\"expires_in\":\"3600\"}");
                return;
            }

            var query = new Dictionary<string, string>();
            foreach (var pair in (req.Url.Query ?? "").TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                query[Uri.UnescapeDataString(eq < 0 ? pair : pair.Substring(0, eq))] = eq < 0 ? "" : Uri.UnescapeDataString(pair.Substring(eq + 1));
            }
            string auth = query.TryGetValue("auth", out var a) ? a : "";
            string uid = auth.StartsWith("tok-") ? auth.Substring(4) : null;
            if (uid == null) { Reply(ctx, 401, "{\"error\":\"Permission denied\"}"); return; }
            string dbPath = path.TrimStart('/');
            if (dbPath.EndsWith(".json")) dbPath = dbPath.Substring(0, dbPath.Length - 5);
            bool silent = query.TryGetValue("print", out var pr) && pr == "silent";

            lock (gate)
            {
                Log.Add(req.HttpMethod + " " + dbPath + (query.ContainsKey("orderBy") ? "?q" : ""));
                if (req.HttpMethod == "GET")
                {
                    if (!Readable(uid, dbPath, query)) { Refused++; Reply(ctx, 401, "{\"error\":\"Permission denied\"}"); return; }
                    var v = GetAt(dbPath);
                    if (query.ContainsKey("orderBy") && v is Dictionary<string, object> d)
                    {
                        long end = long.Parse(query["endAt"]);
                        int limit = int.Parse(query["limitToFirst"]);
                        var picked = d.Where(kv => kv.Value is double x && x <= end).OrderBy(kv => (double)kv.Value).Take(limit).ToDictionary(kv => kv.Key, kv => kv.Value);
                        v = picked;
                    }
                    Reply(ctx, 200, CompactJson.ToJson(v));
                    return;
                }
                var writes = new List<KeyValuePair<string, object>>();
                object parsed = string.IsNullOrWhiteSpace(body) ? null : Resolve(MiniJson.Parse(body));
                if (req.HttpMethod == "PUT") writes.Add(new KeyValuePair<string, object>(dbPath, parsed));
                else if (req.HttpMethod == "DELETE") writes.Add(new KeyValuePair<string, object>(dbPath, null));
                else if (req.HttpMethod == "PATCH" && parsed is Dictionary<string, object> upd)
                    foreach (var kv in upd) writes.Add(new KeyValuePair<string, object>(dbPath.TrimEnd('/') + "/" + kv.Key, kv.Value));
                else { Reply(ctx, 400, "{}"); return; }
                if (!Allowed(uid, writes)) { Refused++; Reply(ctx, 401, "{\"error\":\"Permission denied\"}"); return; }
                foreach (var w in writes) SetAt(w.Key, w.Value);
                Reply(ctx, silent ? 204 : 200, silent ? "" : CompactJson.ToJson(parsed));
            }
        }
    }
}
