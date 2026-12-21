using System;

namespace Game28.Game.Money
{
    /// <summary>
    /// Every change a phone may make to a wallet. Each one returns the new wallet, or null when it is not allowed. <see cref="WalletRules"/> is
    /// the same list seen from the database's side, and Docs/firebase-rules.json is that again in the rules language: the three must agree.
    /// </summary>
    public static class WalletLogic
    {
        public static WalletState NewWallet(int today) => new WalletState { coins = EconomyConfig.StartCoins, earned = EconomyConfig.StartCoins, day = today };

        /// <summary>The same wallet with today's counters started from zero, if a new day has begun; otherwise the wallet itself.</summary>
        public static WalletState RollDay(WalletState w, int today)
        {
            if (w.day >= today) return w;
            var n = w.Clone();
            n.day = today;
            n.freeUsed = n.adsToday = n.refundsToday = 0;
            return n;
        }

        public static int FreeCap(bool noAds) => noAds ? EconomyConfig.FreePerDayNoAds : EconomyConfig.FreePerDay;
        public static int FreeLeft(WalletState w, int today, bool noAds) => Math.Max(0, FreeCap(noAds) - (w.day == today ? w.freeUsed : 0));
        public static int AdsLeft(WalletState w, int today) => Math.Max(0, EconomyConfig.AdsPerDay - (w.day == today ? w.adsToday : 0));
        public static long AdWaitMs(WalletState w, long nowMs) => Math.Max(0L, w.lastAdAt + EconomyConfig.AdGapMs - nowMs);
        public static bool DailyAvailable(WalletState w, int today) => w.dailyDay < today;

        /// <summary>Whether a table can be started now (a free game or enough coins), and what it would use.</summary>
        public static string EntryKind(WalletState w, int today, bool noAds)
            => FreeLeft(w, today, noAds) > 0 ? "free" : w.coins >= EconomyConfig.GameCost ? "coins" : null;

        public static WalletState AdCredit(WalletState w, int today, long nowMs)
        {
            if (w.day != today || AdsLeft(w, today) <= 0 || AdWaitMs(w, nowMs) > 0) return null;
            var n = w.Clone();
            n.coins += EconomyConfig.AdReward;
            n.earned += EconomyConfig.AdReward;
            n.adsToday++;
            n.lastAdAt = nowMs;
            return n;
        }

        public static WalletState Daily(WalletState w, int today)
        {
            if (w.day != today || !DailyAvailable(w, today)) return null;
            var n = w.Clone();
            n.coins += EconomyConfig.LoginReward;
            n.earned += EconomyConfig.LoginReward;
            n.dailyDay = today;
            return n;
        }

        /// <summary>Opens an entry for <paramref name="key"/>: a free game if one is left, else coins. Null when neither is possible. An entry already open for this key comes back unchanged.</summary>
        public static WalletState Entry(WalletState w, int today, bool noAds, string key)
        {
            if (w.day != today || string.IsNullOrEmpty(key)) return null;
            if (w.lastKey == key && !w.refunded) return w; // already charged: the answer to the first try was lost
            var n = w.Clone();
            n.lastKey = key;
            n.lastDay = today;
            n.refunded = false;
            if (FreeLeft(w, today, noAds) > 0) { n.freeUsed++; n.lastKind = "free"; return n; }
            if (w.coins < EconomyConfig.GameCost) return null;
            n.coins -= EconomyConfig.GameCost;
            n.lastKind = "coins";
            return n;
        }

        /// <summary>Gives back the entry for <paramref name="key"/>, once. Unchanged when it is not the last entry or was already given back; null when today's refunds are used up.</summary>
        public static WalletState Refund(WalletState w, int today, string key)
        {
            if (w.lastKey != key || w.refunded || w.day != today) return w;
            if (w.refundsToday >= EconomyConfig.RefundsPerDay) return null;
            var n = w.Clone();
            n.refunded = true;
            n.refundsToday++;
            if (w.lastKind == "coins") n.coins += EconomyConfig.GameCost;
            else if (w.lastDay == w.day && n.freeUsed > 0) n.freeUsed--;
            return n;
        }
    }

    /// <summary>
    /// The database's side: whether a change from one wallet to another is one of the allowed ones. The in-memory store used by the tests asks
    /// this, so the same rules apply there; the real rules are in Docs/firebase-rules.json.
    /// </summary>
    public static class WalletRules
    {
        public static bool Allows(WalletState old, WalletState next, long nowMs, bool noAds) => OpOf(old, next, nowMs, noAds) != null;

        /// <summary>
        /// The kind of change this write is, as the database rules name it in the field "op" (new, roll, ad, daily, entry, refund), or null when the
        /// rules would refuse it. A change fits at most one kind.
        /// </summary>
        public static string OpOf(WalletState old, WalletState next, long nowMs, bool noAds)
        {
            int today = EconomyConfig.DayOf(nowMs);
            if (next == null) return null;
            if (next.coins < 0 || next.earned < 0 || next.freeUsed < 0 || next.adsToday < 0 || next.refundsToday < 0) return null;
            if (next.lastKey == null || next.lastKey.Length > 24 || next.lastKind == null) return null;
            if (old == null)
                return next.coins == EconomyConfig.StartCoins && next.earned == EconomyConfig.StartCoins && next.day == today && next.freeUsed == 0 && next.adsToday == 0
                    && next.refundsToday == 0 && next.lastAdAt == 0 && next.dailyDay == 0 && next.lastDay == 0 && next.lastKey == "" && next.lastKind == "" && next.refunded ? "new" : null;

            if (old.day < today)
                return next.day == today && next.freeUsed == 0 && next.adsToday == 0 && next.refundsToday == 0 && SameCore(old, next) && next.lastAdAt == old.lastAdAt
                    && next.dailyDay == old.dailyDay && next.lastDay == old.lastDay && next.lastKey == old.lastKey && next.lastKind == old.lastKind && next.refunded == old.refunded ? "roll" : null;

            if (old.day != today || next.day != today) return null;

            if (IsAd(old, next, nowMs)) return "ad";
            if (IsDaily(old, next, today)) return "daily";
            if (IsEntry(old, next, today, noAds)) return "entry";
            if (IsRefund(old, next)) return "refund";
            return null;
        }

        /// <summary>
        /// The kind of change by its shape alone, without the limits: used to label a write, the database is the one that decides if it is allowed.
        /// </summary>
        public static string GuessOp(WalletState old, WalletState next)
        {
            if (old == null) return "new";
            if (next.day > old.day) return "roll";
            if (next.adsToday != old.adsToday) return "ad";
            if (next.dailyDay != old.dailyDay) return "daily";
            if (next.refunded && !old.refunded) return "refund";
            return "entry";
        }

        // a rewarded ad: +20 coins, one more ad today, 30 s after the last
        static bool IsAd(WalletState old, WalletState next, long nowMs)
            => next.coins == old.coins + EconomyConfig.AdReward && next.earned == old.earned + EconomyConfig.AdReward && next.adsToday == old.adsToday + 1
               && next.adsToday <= EconomyConfig.AdsPerDay && next.lastAdAt == nowMs && nowMs - old.lastAdAt >= EconomyConfig.AdGapMs
               && next.freeUsed == old.freeUsed && next.refundsToday == old.refundsToday && SameEntry(old, next) && next.dailyDay == old.dailyDay;

        // the daily reward: +10 coins, once a day
        static bool IsDaily(WalletState old, WalletState next, int today)
            => next.coins == old.coins + EconomyConfig.LoginReward && next.earned == old.earned + EconomyConfig.LoginReward && old.dailyDay < today && next.dailyDay == today
               && next.adsToday == old.adsToday && next.lastAdAt == old.lastAdAt && next.freeUsed == old.freeUsed && next.refundsToday == old.refundsToday && SameEntry(old, next);

        // opening an entry: a free game or 20 coins
        static bool IsEntry(WalletState old, WalletState next, int today, bool noAds)
        {
            if (next.lastKey == "" || !(next.lastKey != old.lastKey || old.refunded) || next.refunded || next.lastDay != today) return false;
            bool rest = next.earned == old.earned && next.adsToday == old.adsToday && next.lastAdAt == old.lastAdAt && next.dailyDay == old.dailyDay && next.refundsToday == old.refundsToday;
            if (next.lastKind == "free") return rest && next.coins == old.coins && next.freeUsed == old.freeUsed + 1 && next.freeUsed <= WalletLogic.FreeCap(noAds);
            if (next.lastKind == "coins") return rest && old.coins >= EconomyConfig.GameCost && next.coins == old.coins - EconomyConfig.GameCost && next.freeUsed == old.freeUsed;
            return false;
        }

        // giving an entry back, once
        static bool IsRefund(WalletState old, WalletState next)
        {
            if (old.refunded || !next.refunded || old.lastKey == "") return false;
            bool rest = next.earned == old.earned && next.adsToday == old.adsToday && next.lastAdAt == old.lastAdAt && next.dailyDay == old.dailyDay
                && next.lastKey == old.lastKey && next.lastKind == old.lastKind && next.lastDay == old.lastDay && next.refundsToday == old.refundsToday + 1 && next.refundsToday <= EconomyConfig.RefundsPerDay;
            if (!rest) return false;
            if (old.lastKind == "coins") return next.coins == old.coins + EconomyConfig.GameCost && next.freeUsed == old.freeUsed;
            return next.coins == old.coins && next.freeUsed == old.freeUsed - (old.lastDay == old.day ? 1 : 0);
        }

        static bool SameCore(WalletState a, WalletState b) => a.coins == b.coins && a.earned == b.earned;
        static bool SameEntry(WalletState a, WalletState b) => a.lastKey == b.lastKey && a.lastKind == b.lastKind && a.lastDay == b.lastDay && a.refunded == b.refunded;
    }
}
