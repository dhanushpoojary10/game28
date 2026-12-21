using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using UnityEngine;

namespace Game28.Game.Money
{
    public enum EntryOutcome { Started, Limit, Offline, Error }

    public sealed class EntryResult
    {
        public EntryOutcome outcome;
        public string kind, key;
    }

    public enum AdResult { Credited, NotReady, LimitReached, TooSoon, Closed, Failed, Offline }

    /// <summary>The entry this phone has open at its online table: what it paid for and whether a round has finished (see Technical Plan, section 5).</summary>
    [Serializable]
    public sealed class PendingEntry
    {
        public string key, room, kind;
        public int matchNo;
        public bool dealFinished;
        public long at;
    }

    /// <summary>
    /// The player's coins and free online games, and every change to them. Calls that reach the database run on a background thread and call
    /// back on the main thread (<see cref="Pump"/> delivers the answers); the game reads <see cref="Wallet"/> for what to show.
    /// </summary>
    public static class Economy
    {
        public static IWalletStore Store = new FbWalletStore();
        public static IAdProvider Ads = new NoAds();
        public static IKeyValue Kv = new PrefsKeyValue();
        public static EconomyConfig Config = EconomyConfig.Defaults();

        /// <summary>Tests: do the work on the calling thread and answer at once.</summary>
        public static bool Inline;

        /// <summary>The wallet as last seen; null until the first answer.</summary>
        public static WalletState Wallet { get; private set; }
        /// <summary>The player owns Remove Ads.</summary>
        public static bool AdFree { get; private set; }
        public static event Action Changed;

        const string PendingKey = "g28.entry", OwedKey = "g28.adowed", AdFreeKey = "g28.noads";
        static readonly object Gate = new object();
        static readonly ConcurrentQueue<Action> Main = new ConcurrentQueue<Action>();
        static bool configLoaded;
        static InterstitialGate inter;

        public static InterstitialGate Inter => inter ?? (inter = new InterstitialGate(Kv));

        public static void Reset()
        {
            Wallet = null; AdFree = false; configLoaded = false; inter = null; Config = EconomyConfig.Defaults();
            Changed = null;
            while (Main.TryDequeue(out _)) { }
        }

        /// <summary>Call every frame from the main thread: delivers the answers of the background work.</summary>
        public static void Pump()
        {
            while (Main.TryDequeue(out var a)) { try { a(); } catch (Exception e) { Debug.LogWarning("[Game28] economy callback: " + e.Message); } }
        }

        public static long Now => Store.NowMs;
        public static int Today => EconomyConfig.DayOf(Now);
        public static bool UpdateRequired => Config.minBuild > BuildInfo.Build;

        // ---- what the screens show
        public static int Coins => Wallet?.coins ?? 0;
        public static int FreeLeft => Wallet == null ? 0 : WalletLogic.FreeLeft(Wallet, Today, AdFree);
        public static int FreeCap => WalletLogic.FreeCap(AdFree);
        public static int AdsLeft => Wallet == null ? 0 : WalletLogic.AdsLeft(Wallet, Today);
        public static int AdWaitSeconds => Wallet == null ? 0 : (int)Math.Ceiling(WalletLogic.AdWaitMs(Wallet, Now) / 1000.0);
        public static bool DailyReady => Wallet != null && WalletLogic.DailyAvailable(Wallet, Today);
        /// <summary>"free" or "coins": what the next online game would use; null when neither is possible.</summary>
        public static string NextEntryKind => Wallet == null ? null : WalletLogic.EntryKind(Wallet, Today, AdFree);

        // ---------------------------------------------------------------- the worker

        enum Code { Ok, Refused, Offline, Conflict }

        sealed class Outcome
        {
            public Code code;
            public WalletState wallet;
            public bool noAds;
        }

        static Outcome Out(Code c, WalletState w = null, bool noAds = false) => new Outcome { code = c, wallet = w, noAds = noAds };

        static void Run(Func<Outcome> job, Action<Outcome> done)
        {
            if (Inline) { done(Safe(job)); return; }
            Task.Run(() =>
            {
                Outcome r;
                lock (Gate) r = Safe(job);
                Main.Enqueue(() => done(r));
            });
        }

        static Outcome Safe(Func<Outcome> job)
        {
            try { return job(); }
            catch (Exception e) { Debug.LogWarning("[Game28] economy: " + e.Message); return Out(Code.Offline); }
        }

        /// <summary>
        /// Reads the wallet (making it on the first visit and starting a new day's counters), then makes one change to it. A change the database
        /// refuses is tried again from a fresh reading, a few times; <paramref name="change"/> returns null for "not possible", or the wallet itself for "nothing to do".
        /// </summary>
        static Outcome Apply(Func<WalletState, int, long, bool, WalletState> change)
        {
            if (!configLoaded && Store.LoadConfig(out var cfg) == StoreResult.Ok) { Config = cfg; configLoaded = true; }
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (Store.Load(out var w, out bool noAds) != StoreResult.Ok) return Out(Code.Offline);
                long now = Store.NowMs;
                int today = EconomyConfig.DayOf(now);
                if (w == null)
                {
                    var r0 = Store.Save(WalletLogic.NewWallet(today), false, out w);
                    if (r0 == StoreResult.Offline) return Out(Code.Offline);
                    if (r0 == StoreResult.Rejected) continue;
                }
                if (w.day < today)
                {
                    var r1 = Store.Save(WalletLogic.RollDay(w, today), false, out var rolled);
                    if (r1 == StoreResult.Offline) return Out(Code.Offline);
                    if (r1 == StoreResult.Rejected) continue;
                    w = rolled;
                }
                if (change == null) return Out(Code.Ok, w, noAds);
                var next = change(w, today, now, noAds);
                if (next == null) return Out(Code.Refused, w, noAds);
                if (next.SameAs(w)) return Out(Code.Ok, w, noAds);
                var r2 = Store.Save(next, next.lastAdAt != w.lastAdAt, out var saved);
                if (r2 == StoreResult.Offline) return Out(Code.Offline);
                if (r2 == StoreResult.Ok) return Out(Code.Ok, saved, noAds);
            }
            return Out(Code.Conflict);
        }

        static void Take(Outcome o)
        {
            if (o == null || o.wallet == null) return;
            Wallet = o.wallet;
            AdFree = o.noAds || Kv.GetString(AdFreeKey) == "1";
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- reading

        /// <summary>Reads the wallet (and owed ad credit). <paramref name="done"/> gets whether the database answered.</summary>
        public static void Refresh(Action<bool> done = null)
        {
            bool owed = Kv.GetString(OwedKey) == "1";
            Run(() => Apply(owed ? (Func<WalletState, int, long, bool, WalletState>)((w, t, n, _) => WalletLogic.AdCredit(w, t, n) ?? w) : null), o =>
            {
                Take(o);
                if (o != null && o.code == Code.Ok && owed) Kv.Delete(OwedKey);
                done?.Invoke(o != null && (o.code == Code.Ok || o.code == Code.Refused));
            });
        }

        // ---------------------------------------------------------------- earning

        /// <summary>The player taps "Watch ad": shows a rewarded video and, if it was watched to the end, credits the coins.</summary>
        public static void WatchAd(Action<AdResult> done)
        {
            if (Wallet == null) { done(AdResult.Offline); return; }
            if (AdsLeft <= 0) { done(AdResult.LimitReached); return; }
            if (AdWaitSeconds > 0) { done(AdResult.TooSoon); return; }
            if (!Ads.RewardedReady) { done(AdResult.NotReady); return; }
            Ads.ShowRewarded(outcome =>
            {
                if (outcome == AdOutcome.Failed) { done(AdResult.Failed); return; }
                if (outcome == AdOutcome.Closed) { done(AdResult.Closed); return; }
                Kv.SetString(OwedKey, "1"); // watched: if the credit cannot be written now it is written next time
                int before = Coins;
                Run(() => Apply((w, t, n, _) => WalletLogic.AdCredit(w, t, n)), o =>
                {
                    Take(o);
                    if (o == null || o.code == Code.Offline || o.code == Code.Conflict) { done(AdResult.Offline); return; }
                    Kv.Delete(OwedKey);
                    done(o.code == Code.Ok && o.wallet.coins > before ? AdResult.Credited : AdResult.TooSoon);
                });
            });
        }

        public static void ClaimDaily(Action<bool> done)
        {
            Run(() => Apply((w, t, n, _) => WalletLogic.Daily(w, t)), o => { Take(o); done(o != null && o.code == Code.Ok); });
        }

        // ---------------------------------------------------------------- online entries

        public static string KeyFor(string room, int matchNo) => room + "-" + matchNo;

        public static PendingEntry Pending()
        {
            string j = Kv.GetString(PendingKey);
            if (string.IsNullOrEmpty(j)) return null;
            try { return JsonUtility.FromJson<PendingEntry>(j); } catch (Exception) { return null; }
        }

        static void SavePending(PendingEntry p) => Kv.SetString(PendingKey, JsonUtility.ToJson(p));

        /// <summary>
        /// The host opens game number <paramref name="matchNo"/> at the table with this code: a free game or 20 coins, once. Asking again for the
        /// same key (a table opened again after the app closed) costs nothing.
        /// </summary>
        public static void StartEntry(string room, int matchNo, Action<EntryResult> done)
        {
            string key = KeyFor(room, matchNo);
            var p = Pending();
            if (p != null && p.key == key) { done(new EntryResult { outcome = EntryOutcome.Started, kind = p.kind, key = key }); return; }
            string stale = p != null && !p.dealFinished ? p.key : null; // an earlier entry no round ever finished: give it back first
            Run(() =>
            {
                if (stale != null) Apply((w, t, n, _) => WalletLogic.Refund(w, t, stale) ?? w);
                return Apply((w, t, n, noAds) => WalletLogic.Entry(w, t, noAds, key));
            }, o =>
            {
                Take(o);
                var r = new EntryResult { key = key };
                if (o == null || o.code == Code.Offline) r.outcome = EntryOutcome.Offline;
                else if (o.code == Code.Refused) r.outcome = EntryOutcome.Limit;
                else if (o.code == Code.Conflict) r.outcome = EntryOutcome.Error;
                else
                {
                    r.outcome = EntryOutcome.Started;
                    r.kind = o.wallet.lastKind;
                    SavePending(new PendingEntry { key = key, room = room, matchNo = matchNo, kind = r.kind, dealFinished = false, at = Store.NowMs });
                }
                done(r);
            });
        }

        /// <summary>A round was finished at the table: the entry is now for a game that was played, and is never given back.</summary>
        public static void RoundFinished()
        {
            var p = Pending();
            if (p == null || p.dealFinished) return;
            p.dealFinished = true;
            SavePending(p);
        }

        /// <summary>A saved table is being opened again: its entry is the one still open. Brings this phone's note of it in line with the snapshot.</summary>
        public static void Adopt(string key, string room, int matchNo, string kind, bool dealFinished)
        {
            if (string.IsNullOrEmpty(key)) return;
            var p = Pending();
            if (p != null && p.key == key) { if (dealFinished && !p.dealFinished) { p.dealFinished = true; SavePending(p); } return; }
            SavePending(new PendingEntry { key = key, room = room, matchNo = matchNo, kind = kind, dealFinished = dealFinished, at = Store.NowMs });
        }

        /// <summary>The table is closed for good. An entry for a game in which a round finished stays spent; otherwise it is given back.</summary>
        public static void SettleEntry(Action<bool> done = null)
        {
            var p = Pending();
            if (p == null) { done?.Invoke(true); return; }
            if (p.dealFinished) { Kv.Delete(PendingKey); done?.Invoke(true); return; }
            string key = p.key;
            Run(() => Apply((w, t, n, _) => WalletLogic.Refund(w, t, key) ?? w), o =>
            {
                Take(o);
                bool ok = o != null && o.code == Code.Ok;
                if (ok) Kv.Delete(PendingKey); // offline: it stays, and is tried again at the next launch
                done?.Invoke(ok);
            });
        }

        /// <summary>
        /// At launch: an entry left open by an earlier run is settled as closed, unless the snapshot of that table can still be opened again
        /// (<paramref name="resumableKey"/>), in which case the host decides.
        /// </summary>
        public static void SettleLeftOver(string resumableKey)
        {
            var p = Pending();
            if (p == null || (!string.IsNullOrEmpty(resumableKey) && p.key == resumableKey)) return;
            SettleEntry();
        }

        // ---------------------------------------------------------------- Remove Ads

        public static void SetAdFree()
        {
            Kv.SetString(AdFreeKey, "1");
            AdFree = true;
            Changed?.Invoke();
            Run(() => { Store.SetNoAds(); return Out(Code.Ok); }, _ => { });
        }

        // ---------------------------------------------------------------- full-screen ads

        /// <summary>A game against the computer has finished.</summary>
        public static void GameFinished(bool won) => Inter.GameFinished(won, Now);

        /// <summary>The player leaves the result sheet after a finished game against the computer: an ad now if the rules allow one, then <paramref name="then"/>.</summary>
        public static void BeforeLeavingResult(Action then)
        {
            if (Ads.InterstitialReady && Inter.ShouldShow(Now, AdFree, Config)) Ads.ShowInterstitial(() => { Inter.Shown(Now); then(); });
            else then();
        }
    }
}
