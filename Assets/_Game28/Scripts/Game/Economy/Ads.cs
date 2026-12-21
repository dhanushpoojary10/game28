using System;
using UnityEngine;

namespace Game28.Game.Money
{
    public enum AdOutcome { Rewarded, Closed, Failed }

    /// <summary>An ad network. All calls are made on Unity's main thread.</summary>
    public interface IAdProvider
    {
        bool RewardedReady { get; }
        /// <summary>Shows a rewarded video. <see cref="AdOutcome.Rewarded"/> only when the player watched it to the end.</summary>
        void ShowRewarded(Action<AdOutcome> done);
        bool InterstitialReady { get; }
        void ShowInterstitial(Action done);
        /// <summary>Called now and then: lets the network load the next ad.</summary>
        void Tick();
    }

    /// <summary>No ad network in this build: nothing can be watched, so nothing is paid.</summary>
    public sealed class NoAds : IAdProvider
    {
        public bool RewardedReady => false;
        public void ShowRewarded(Action<AdOutcome> done) => done(AdOutcome.Failed);
        public bool InterstitialReady => false;
        public void ShowInterstitial(Action done) => done();
        public void Tick() { }
    }

    /// <summary>Stands in for the ad network while developing: a "video" of a few seconds that always pays. Only ever created in the editor and in development builds (see Economy.Boot).</summary>
    public sealed class FakeAds : IAdProvider
    {
        readonly MonoBehaviour host;
        public FakeAds(MonoBehaviour host) { this.host = host; }
        public bool RewardedReady => true;
        public bool InterstitialReady => true;
        public void Tick() { }

        public void ShowRewarded(Action<AdOutcome> done) => host.StartCoroutine(Play(1.5f, () => done(AdOutcome.Rewarded)));
        public void ShowInterstitial(Action done) => host.StartCoroutine(Play(1.0f, done));

        static System.Collections.IEnumerator Play(float seconds, Action then)
        {
            Debug.Log("[Game28] (fake ad) playing for " + seconds + " s");
            yield return new WaitForSecondsRealtime(seconds);
            then();
        }
    }

    /// <summary>
    /// When a full-screen ad may appear after a finished game against the computer (Strategy 4.3): one per few finished games, with a gap between
    /// them, a daily cap, none for new players, none after a run of losses, none for Remove Ads owners. Kept in the phone's preferences.
    /// </summary>
    public sealed class InterstitialGate
    {
        [Serializable]
        public sealed class State
        {
            public int firstDay, games, sinceShown, shownDay, shownToday, loseStreak;
            public long lastShownAt;
        }

        const string Key = "g28.interstitial";
        readonly IKeyValue kv;
        State s;

        public InterstitialGate(IKeyValue kv)
        {
            this.kv = kv;
            string j = kv.GetString(Key);
            try { s = string.IsNullOrEmpty(j) ? null : JsonUtility.FromJson<State>(j); } catch (Exception) { s = null; }
            s = s ?? new State();
        }

        public State Snapshot => s;

        /// <summary>A game against the computer has finished (the player's team won or not).</summary>
        public void GameFinished(bool won, long nowMs)
        {
            if (s.firstDay == 0) s.firstDay = EconomyConfig.DayOf(nowMs);
            s.games++;
            s.sinceShown++;
            s.loseStreak = won ? 0 : s.loseStreak + 1;
            Save();
        }

        public bool ShouldShow(long nowMs, bool noAds, EconomyConfig c)
        {
            if (noAds) return false;
            int today = EconomyConfig.DayOf(nowMs);
            if (s.firstDay == 0 || today - s.firstDay < c.graceDays || s.games <= c.graceGames) return false;
            if (s.loseStreak >= c.lossStreak) return false;
            if (s.sinceShown < c.interEvery) return false;
            if (s.lastShownAt != 0 && nowMs - s.lastShownAt < c.interGapMin * 60000L) return false;
            if (s.shownDay == today && s.shownToday >= c.interPerDay) return false;
            return true;
        }

        public void Shown(long nowMs)
        {
            int today = EconomyConfig.DayOf(nowMs);
            if (s.shownDay != today) { s.shownDay = today; s.shownToday = 0; }
            s.shownToday++;
            s.sinceShown = 0;
            s.lastShownAt = nowMs;
            Save();
        }

        void Save() => kv.SetString(Key, JsonUtility.ToJson(s));
    }

    /// <summary>Small key-value storage: the phone's preferences in the game, a dictionary in tests.</summary>
    public interface IKeyValue
    {
        string GetString(string key);
        void SetString(string key, string value);
        void Delete(string key);
    }

    public sealed class PrefsKeyValue : IKeyValue
    {
        public string GetString(string key) => PlayerPrefs.GetString(key, "");
        public void SetString(string key, string value) { PlayerPrefs.SetString(key, value); PlayerPrefs.Save(); }
        public void Delete(string key) { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
    }

    public sealed class MemoryKeyValue : IKeyValue
    {
        public readonly System.Collections.Generic.Dictionary<string, string> Items = new System.Collections.Generic.Dictionary<string, string>();
        public string GetString(string key) => Items.TryGetValue(key, out var v) ? v : "";
        public void SetString(string key, string value) => Items[key] = value;
        public void Delete(string key) => Items.Remove(key);
    }
}
