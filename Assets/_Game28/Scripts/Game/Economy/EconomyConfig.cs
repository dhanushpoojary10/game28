using System;
using System.Collections.Generic;
using Game28.Game.Net;

namespace Game28.Game.Money
{
    /// <summary>
    /// The numbers of the economy (Docs/monetization, section 5.3 of the Strategy). The first group is also written into the database rules
    /// (Docs/firebase-rules.json, "users" branch), so changing it takes a rules change as well; the second group only shapes this phone's ads and
    /// can be changed from config/economy without a new build.
    /// </summary>
    public sealed class EconomyConfig
    {
        // ---- enforced by the rules: keep equal to Docs/firebase-rules.json
        public const int StartCoins = 100;
        public const int FreePerDay = 5;
        public const int FreePerDayNoAds = 10;
        public const int GameCost = 20;
        public const int AdReward = 20;
        public const int AdsPerDay = 10;
        public const int AdGapMs = 30000;
        public const int LoginReward = 10;
        public const int RefundsPerDay = 5;
        public const long IndiaOffsetMs = 19800000; // +05:30: the day changes at 00:00 India time

        // ---- phone-side, from config/economy
        public int interEvery = 3, interGapMin = 4, interPerDay = 6, graceDays = 2, graceGames = 3, lossStreak = 3;
        /// <summary>The oldest app build allowed to use online play and the economy (the forced update, Strategy 13). 0: every build.</summary>
        public int minBuild;

        public static EconomyConfig Defaults() => new EconomyConfig();

        /// <summary>The defaults, overlaid with whatever the config/economy node says.</summary>
        public static EconomyConfig FromJson(string json)
        {
            var c = Defaults();
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return c;
            c.interEvery = Get(d, "interEvery", c.interEvery, 1, 20);
            c.interGapMin = Get(d, "interGapMin", c.interGapMin, 0, 60);
            c.interPerDay = Get(d, "interPerDay", c.interPerDay, 0, 50);
            c.graceDays = Get(d, "graceDays", c.graceDays, 0, 30);
            c.graceGames = Get(d, "graceGames", c.graceGames, 0, 50);
            c.lossStreak = Get(d, "lossStreak", c.lossStreak, 1, 20);
            c.minBuild = Get(d, "minBuild", c.minBuild, 0, int.MaxValue);
            return c;
        }

        static int Get(Dictionary<string, object> d, string key, int fallback, int min, int max)
        {
            if (!d.TryGetValue(key, out var v) || !(v is double x)) return fallback;
            return (int)Math.Max(min, Math.Min(max, x));
        }

        /// <summary>Days since 1970 in India time: the "day" the rules and the wallet count in.</summary>
        public static int DayOf(long nowMs) => (int)((nowMs + IndiaOffsetMs) / 86400000L);

        /// <summary>Milliseconds until the next 00:00 India time.</summary>
        public static long UntilNextDayMs(long nowMs) => 86400000L - (nowMs + IndiaOffsetMs) % 86400000L;
    }

    /// <summary>The build number the app was made as. Raise it with every release (Android's bundle version code) so the forced update can compare.</summary>
    public static class BuildInfo
    {
        public const int Build = 1;
    }
}
