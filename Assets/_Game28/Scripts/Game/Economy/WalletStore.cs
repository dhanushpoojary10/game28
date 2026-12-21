using System;
using System.Net.Http;
using Game28.Game.Net;

namespace Game28.Game.Money
{
    public enum StoreResult
    {
        Ok,
        /// <summary>The database refused the change (the wallet changed under us, or the rules said no): read it again before trying once more.</summary>
        Rejected,
        /// <summary>No answer: no internet, or the server failed.</summary>
        Offline,
    }

    /// <summary>Where a wallet is kept. Calls block, so they run on a background thread (see <see cref="Economy"/>).</summary>
    public interface IWalletStore
    {
        /// <summary>The database's clock in milliseconds (this phone's clock corrected by the last reply).</summary>
        long NowMs { get; }
        /// <summary>Reads the wallet and the Remove Ads flag. <paramref name="wallet"/> is null when this player has none yet.</summary>
        StoreResult Load(out WalletState wallet, out bool noAds);
        /// <summary>Writes the whole wallet (the database checks that it is one allowed change). With <paramref name="stampAd"/> the ad time is the server's.</summary>
        StoreResult Save(WalletState next, bool stampAd, out WalletState saved);
        StoreResult SetNoAds();
        /// <summary>The remote settings in config/economy, or null.</summary>
        StoreResult LoadConfig(out EconomyConfig config);
    }

    /// <summary>The wallet in the Realtime Database over REST, under the signed-in player's uid.</summary>
    public sealed class FbWalletStore : IWalletStore
    {
        readonly FbClient client = new FbClient();
        bool signedIn;
        /// <summary>The wallet as last read or written: what the next write replaces (its kind of change is judged against it).</summary>
        WalletState last;

        public long NowMs { get { long s = Fb.ServerNowMs; return s != 0 ? s : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); } }

        bool Ready()
        {
            if (!signedIn) signedIn = client.SignIn();
            else if (!client.KeepFresh()) signedIn = client.SignIn();
            return signedIn;
        }

        static StoreResult Of(int status) => status >= 200 && status < 300 ? StoreResult.Ok : status == 401 || status == 403 || status == 412 ? StoreResult.Rejected : StoreResult.Offline;

        public StoreResult Load(out WalletState wallet, out bool noAds)
        {
            wallet = null; noAds = false;
            if (!Ready()) return StoreResult.Offline;
            var r = client.Db(HttpMethod.Get, "users/" + client.Uid);
            if (r.Item1 != 200) return r.Item1 == 0 ? StoreResult.Offline : Of(r.Item1);
            if (MiniJson.Parse(r.Item2) is System.Collections.Generic.Dictionary<string, object> d)
            {
                if (d.TryGetValue("wallet", out var w) && w is System.Collections.Generic.Dictionary<string, object> wd) wallet = WalletState.FromDict(wd);
                if (d.TryGetValue("flags", out var f) && f is System.Collections.Generic.Dictionary<string, object> fd && fd.TryGetValue("noAds", out var n) && n is bool b) noAds = b;
            }
            last = wallet?.Clone();
            return StoreResult.Ok;
        }

        public StoreResult Save(WalletState next, bool stampAd, out WalletState saved)
        {
            saved = null;
            if (!Ready()) return StoreResult.Offline;
            // the write says what kind of change it is and counts itself: the rules check one kind at a time
            var n = next.Clone();
            n.seq = last?.seq ?? 0; // the body carries the next number
            var body = n.ToJson(stampAd, WalletRules.GuessOp(last, next));
            var r = client.Db(HttpMethod.Put, "users/" + client.Uid + "/wallet", body);
            var res = r.Item1 == 0 ? StoreResult.Offline : Of(r.Item1);
            if (res != StoreResult.Ok) return res;
            saved = WalletState.FromJson(r.Item2) ?? next;
            last = saved.Clone();
            return StoreResult.Ok;
        }

        public StoreResult SetNoAds()
        {
            if (!Ready()) return StoreResult.Offline;
            var r = client.Db(HttpMethod.Put, "users/" + client.Uid + "/flags/noAds", "true", true);
            return r.Item1 == 0 ? StoreResult.Offline : Of(r.Item1);
        }

        public StoreResult LoadConfig(out EconomyConfig config)
        {
            config = null;
            if (!Ready()) return StoreResult.Offline;
            var r = client.Db(HttpMethod.Get, "config/economy");
            if (r.Item1 != 200) return r.Item1 == 0 ? StoreResult.Offline : Of(r.Item1);
            config = EconomyConfig.FromJson(r.Item2);
            return StoreResult.Ok;
        }
    }

    /// <summary>A wallet held in memory that applies the same rules as the database (<see cref="WalletRules"/>). For tests.</summary>
    public sealed class MemoryWalletStore : IWalletStore
    {
        public WalletState Wallet;
        public bool NoAds, Down, ConfigDown;
        public long Now = 1797572690000L; // a day in December 2026
        public EconomyConfig Config = EconomyConfig.Defaults();
        public int Saves, Loads;
        /// <summary>Called before each save: a test can change the wallet here, as another phone would.</summary>
        public Action BeforeSave;

        public long NowMs => Now;

        public StoreResult Load(out WalletState wallet, out bool noAds)
        {
            Loads++;
            wallet = Wallet?.Clone(); noAds = NoAds;
            return Down ? StoreResult.Offline : StoreResult.Ok;
        }

        public StoreResult Save(WalletState next, bool stampAd, out WalletState saved)
        {
            saved = null;
            if (Down) return StoreResult.Offline;
            BeforeSave?.Invoke();
            BeforeSave = null;
            var n = next.Clone();
            if (stampAd) n.lastAdAt = Now;
            if (!WalletRules.Allows(Wallet, n, Now, NoAds)) return StoreResult.Rejected;
            Saves++;
            Wallet = n;
            saved = n.Clone();
            return StoreResult.Ok;
        }

        public StoreResult SetNoAds() { if (Down) return StoreResult.Offline; NoAds = true; return StoreResult.Ok; }

        public StoreResult LoadConfig(out EconomyConfig config)
        {
            config = Config;
            return ConfigDown ? StoreResult.Offline : StoreResult.Ok;
        }
    }
}
