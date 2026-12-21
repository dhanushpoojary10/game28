using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Game28.Game.Net;

namespace Game28.Game.Money
{
    /// <summary>
    /// One player's wallet as stored at users/{uid}/wallet (Docs/monetization Technical Plan, section 4.1). Counters belong to the India day in
    /// <see cref="day"/>; a new day starts them again from zero (see <see cref="WalletLogic.RollDay"/>).
    /// </summary>
    public sealed class WalletState
    {
        public int coins, earned;
        public int day;            // India day number the counters below belong to
        public int freeUsed;       // free online games used today
        public int adsToday;       // rewarded ads credited today
        public int refundsToday;   // entries refunded today
        public long lastAdAt;      // server time of the last ad credit
        public int dailyDay;       // the India day the daily reward was last claimed
        public int lastDay;        // the day of the last entry
        public string lastKey = "", lastKind = "";
        public bool refunded = true;
        /// <summary>Counts the writes of this wallet; the database accepts a write only if it is exactly one more than the stored one (see Docs/monetization/PHASE1-implementation.md).</summary>
        public int seq;

        public WalletState Clone() => (WalletState)MemberwiseClone();

        public bool SameAs(WalletState o) =>
            o != null && coins == o.coins && earned == o.earned && day == o.day && freeUsed == o.freeUsed && adsToday == o.adsToday && refundsToday == o.refundsToday
            && lastAdAt == o.lastAdAt && dailyDay == o.dailyDay && lastDay == o.lastDay && lastKey == o.lastKey && lastKind == o.lastKind && refunded == o.refunded;

        /// <summary>
        /// The body written to the database. With <paramref name="stampAd"/> the ad time is left to the server's clock. With <paramref name="op"/>
        /// (new, roll, ad, daily, entry or refund) the body also says what kind of change this is and carries the next write counter, which is what
        /// the database rules ask for.
        /// </summary>
        public string ToJson(bool stampAd, string op = null)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("{");
            sb.Append("\"coins\":").Append(coins.ToString(ci));
            sb.Append(",\"earned\":").Append(earned.ToString(ci));
            sb.Append(",\"day\":").Append(day.ToString(ci));
            sb.Append(",\"freeUsed\":").Append(freeUsed.ToString(ci));
            sb.Append(",\"adsToday\":").Append(adsToday.ToString(ci));
            sb.Append(",\"refundsToday\":").Append(refundsToday.ToString(ci));
            sb.Append(",\"lastAdAt\":").Append(stampAd ? "{\".sv\":\"timestamp\"}" : lastAdAt.ToString(ci));
            sb.Append(",\"dailyDay\":").Append(dailyDay.ToString(ci));
            sb.Append(",\"lastDay\":").Append(lastDay.ToString(ci));
            sb.Append(",\"lastKey\":").Append(Fb.Quote(lastKey ?? ""));
            sb.Append(",\"lastKind\":").Append(Fb.Quote(lastKind ?? ""));
            sb.Append(",\"refunded\":").Append(refunded ? "true" : "false");
            if (op != null) sb.Append(",\"op\":").Append(Fb.Quote(op)).Append(",\"seq\":").Append((seq + 1).ToString(ci));
            return sb.Append('}').ToString();
        }

        /// <summary>Reads a wallet from the database's reply. Null when the text is not a wallet (for example "null": no wallet yet).</summary>
        public static WalletState FromJson(string json)
        {
            return MiniJson.Parse(json) is Dictionary<string, object> d ? FromDict(d) : null;
        }

        public static WalletState FromDict(Dictionary<string, object> d)
        {
            var w = new WalletState();
            w.coins = I(d, "coins");
            w.earned = I(d, "earned");
            w.day = I(d, "day");
            w.freeUsed = I(d, "freeUsed");
            w.adsToday = I(d, "adsToday");
            w.refundsToday = I(d, "refundsToday");
            w.lastAdAt = d.TryGetValue("lastAdAt", out var a) && a is double ad ? (long)ad : 0;
            w.dailyDay = I(d, "dailyDay");
            w.lastDay = I(d, "lastDay");
            w.lastKey = d.TryGetValue("lastKey", out var k) ? k as string ?? "" : "";
            w.lastKind = d.TryGetValue("lastKind", out var kd) ? kd as string ?? "" : "";
            w.refunded = !d.TryGetValue("refunded", out var r) || !(r is bool b) || b;
            w.seq = I(d, "seq");
            return w;
        }

        static int I(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) && v is double x ? (int)x : 0;
    }
}
