using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Game28.Game.Net
{
    /// <summary>
    /// Shrinks a message for the wire. <c>JsonUtility</c> writes every field of a message and its event (about 70 fields, most of them at
    /// their starting values), so a short event came to over a kilobyte. This leaves out every field that equals the value a new, empty
    /// object has. <c>JsonUtility.FromJson</c> starts from an empty object and fills in what is present, so the receiver gets exactly the
    /// same message, and an older phone that reads the short text gets it right too. Which fields count as "starting values" is read from a
    /// fresh object, not listed by hand, so a field added to the message later is handled without changing anything here.
    /// </summary>
    public static class CompactJson
    {
        static Dictionary<string, object> blank;

        static Dictionary<string, object> Blank()
        {
            if (blank == null) blank = MiniJson.Parse(JsonUtility.ToJson(new NetMessage { ev = new TableEvent(), act = new PlayerAction() })) as Dictionary<string, object>;
            return blank;
        }

        /// <summary>The short text for a full <c>JsonUtility</c> text of a <see cref="NetMessage"/>.</summary>
        public static string Compact(string fullJson)
        {
            if (!(MiniJson.Parse(fullJson) is Dictionary<string, object> m)) return fullJson;
            var d = Blank();
            var kind = m.TryGetValue("kind", out var k) ? Convert.ToInt32(k, CultureInfo.InvariantCulture) : 0;
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (var kv in m)
            {
                // only an Event carries an event and only an Action carries an action
                if (kv.Key == "ev" && kind != (int)MsgKind.Event) continue;
                if (kv.Key == "act" && kind != (int)MsgKind.Action) continue;
                d.TryGetValue(kv.Key, out var dv);
                if (kv.Key != "ev" && kv.Key != "act" && kv.Key != "version" && Same(kv.Value, dv)) continue; // the version is always sent: a phone with another one must be recognised
                if (!first) sb.Append(',');
                first = false;
                sb.Append(Fb.Quote(kv.Key)).Append(':');
                if ((kv.Key == "ev" || kv.Key == "act") && kv.Value is Dictionary<string, object> o) Object(sb, o, dv as Dictionary<string, object>);
                else Write(sb, kv.Value);
            }
            return sb.Append('}').ToString();
        }

        static void Object(StringBuilder sb, Dictionary<string, object> o, Dictionary<string, object> blankObj)
        {
            sb.Append('{');
            bool first = true;
            foreach (var kv in o)
            {
                object dv = null;
                blankObj?.TryGetValue(kv.Key, out dv);
                if (blankObj != null && Same(kv.Value, dv)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(Fb.Quote(kv.Key)).Append(':');
                Write(sb, kv.Value);
            }
            sb.Append('}');
        }

        static bool Same(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double x && b is double y) return x == y;
            if (a is string s && b is string t) return s == t;
            if (a is bool p && b is bool q) return p == q;
            if (a is List<object> l && b is List<object> r)
            {
                if (l.Count != r.Count) return false;
                for (int i = 0; i < l.Count; i++) if (!Same(l[i], r[i])) return false;
                return true;
            }
            if (a is Dictionary<string, object> da && b is Dictionary<string, object> db)
            {
                if (da.Count != db.Count) return false;
                foreach (var kv in da) if (!db.TryGetValue(kv.Key, out var o) || !Same(kv.Value, o)) return false;
                return true;
            }
            return false;
        }

        /// <summary>Text for any value <see cref="MiniJson"/> reads (objects, lists, strings, numbers, true, false, null).</summary>
        public static string ToJson(object v)
        {
            var sb = new StringBuilder();
            Write(sb, v);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                case string s: sb.Append(Fb.Quote(s)); break;
                case List<object> l:
                    sb.Append('[');
                    for (int i = 0; i < l.Count; i++) { if (i > 0) sb.Append(','); Write(sb, l[i]); }
                    sb.Append(']');
                    break;
                case Dictionary<string, object> o:
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in o) { if (!first) sb.Append(','); first = false; sb.Append(Fb.Quote(kv.Key)).Append(':'); Write(sb, kv.Value); }
                    sb.Append('}');
                    break;
                default: sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); break;
            }
        }
    }
}
