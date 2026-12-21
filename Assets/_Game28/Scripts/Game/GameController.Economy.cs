using Game28.Game.Money;
using Game28.Game.Net;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>The coins and free games at the online tables this phone hosts (Technical Plan, section 5).</summary>
    public sealed partial class GameController
    {
        CoinsSheet coinsSheet;
        EntryLimitSheet limitSheet;
        System.Action limitRetry, limitLeave;
        bool entryBusy, adBusy;
        float nextLimitRefresh;

        /// <summary>Once, at the start of the app: picks the ad network, reads the wallet and settles anything an earlier run left open.</summary>
        void InitEconomy()
        {
            Economy.Kv = new PrefsKeyValue();
#if UNITY_EDITOR
            // testing aid: g28.fakewallet = true keeps the wallet in memory (no database), for looking at the screens
            if (UnityEditor.EditorPrefs.GetBool("g28.fakewallet", false)) Economy.Store = new MemoryWalletStore();
#endif
            if (Application.isEditor || Debug.isDebugBuild) Economy.Ads = new FakeAds(this);
            else Economy.Ads = AdNetwork.Create(this);
            Shop.Store = Application.isEditor || Debug.isDebugBuild ? (IStoreProvider)new FakeStore(this) : new NoStore();
            Economy.Changed += RefreshEconomyUi;
            Economy.Refresh(_ => Shop.RestoreQuietly());
        }

        void OnDestroy() => Economy.Changed -= RefreshEconomyUi;

        void TickEconomy()
        {
            Economy.Pump();
            Economy.Ads.Tick();
            if (coinsSheet != null && coinsSheet.RefreshDue) RefreshCoinsSheet();
            if (limitSheet != null && limitSheet.IsOpen && Time.unscaledTime >= nextLimitRefresh) { nextLimitRefresh = Time.unscaledTime + 0.5f; limitSheet.RefreshAd(); }
        }

        // ------------------------------------------------------------------ screens

        void BuildEconomyUi(Transform sheets)
        {
            coinsSheet = new CoinsSheet(sheets, art);
            limitSheet = new EntryLimitSheet(sheets, art);
            coinsSheet.CloseBtn.onClick.AddListener(coinsSheet.Hide);
            home.CoinBtn.onClick.AddListener(OpenCoins);
            coinsSheet.WatchBtn.onClick.AddListener(() => WatchAdFor(coinsSheet.Say, null));
            coinsSheet.DailyBtn.onClick.AddListener(() => Economy.ClaimDaily(ok => coinsSheet.Say(ok ? "+" + EconomyConfig.LoginReward + " coins added." : "Couldn't reach the server. Try again.", !ok)));
            coinsSheet.BuyBtn.onClick.AddListener(() => Shop.BuyRemoveAds(ok => coinsSheet.Say(ok ? "Ads removed. Thank you!" : "The purchase did not go through.", !ok)));
            limitSheet.WatchBtn.onClick.AddListener(() => WatchAdFor(limitSheet.Say, ContinueAfterLimit));
            limitSheet.CoinsBtn.onClick.AddListener(OpenCoins);
            limitSheet.LaterBtn.onClick.AddListener(() => { limitSheet.Hide(); var l = limitLeave; limitRetry = limitLeave = null; l?.Invoke(); });
            RefreshEconomyUi();
        }

        void OpenCoins()
        {
            Economy.Refresh();
            RefreshCoinsSheet();
            coinsSheet.Say("", false);
            coinsSheet.Show();
        }

        void RefreshCoinsSheet() => coinsSheet.Refresh(Shop.Store.Available, Shop.Store.Price);

        /// <summary>The wallet changed: the chip on the start screen, the Coins page, the line under Start, and a limit dialog that no longer applies.</summary>
        void RefreshEconomyUi()
        {
            if (home == null) return;
            home.SetCoins(Economy.Coins, Economy.FreeLeft, Economy.Wallet != null);
            if (coinsSheet != null && coinsSheet.IsOpen) RefreshCoinsSheet();
            UpdateEntryLine();
            if (limitSheet != null && limitSheet.IsOpen && Economy.NextEntryKind != null) ContinueAfterLimit();
        }

        void ContinueAfterLimit()
        {
            limitSheet.Hide();
            coinsSheet.Hide();
            var retry = limitRetry;
            limitRetry = limitLeave = null;
            retry?.Invoke();
        }

        static string Bold(string s) => "<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">" + s + "</color></b>";

        /// <summary>The line under Start in an online lobby: what the match will use up.</summary>
        void UpdateEntryLine()
        {
            if (hostSheet == null || onlineHost == null) return;
            string line;
            if (Economy.UpdateRequired) line = "Update the game to open online tables.";
            else if (Economy.Wallet == null) line = "Checking your free games…";
            else if (Economy.FreeLeft > 0) line = "Start uses " + Bold("1 free game") + " · " + Economy.FreeLeft + " left today";
            else if (Economy.NextEntryKind == "coins") line = "No free games left · Start uses " + Bold(EconomyConfig.GameCost + " coins") + " (you have " + Economy.Coins + ")";
            else line = "No free games or coins left · Start offers an ad for coins";
            hostSheet.SetEntryLine(line);
        }

        /// <summary>The player taps Watch: the rewarded ad, then the coins. <paramref name="then"/> runs after the coins were credited.</summary>
        void WatchAdFor(System.Action<string, bool> say, System.Action then)
        {
            if (adBusy) return;
            adBusy = true;
            say("Playing the ad…", false);
            Economy.WatchAd(r =>
            {
                adBusy = false;
                switch (r)
                {
                    case AdResult.Credited: say("+" + EconomyConfig.AdReward + " coins added.", false); then?.Invoke(); break;
                    case AdResult.Closed: say("The ad was closed before the end, so no coins this time.", true); break;
                    case AdResult.TooSoon: say("Please wait a few seconds between ads.", true); break;
                    case AdResult.LimitReached: say("No more ads today.", true); break;
                    case AdResult.NotReady: say("No ad is ready right now. Try again in a moment.", true); break;
                    case AdResult.Offline: say("Couldn't reach the server. The coins are added next time you are online.", true); break;
                    default: say("The ad could not be shown.", true); break;
                }
            });
        }

        // ------------------------------------------------------------------ the first game at a new table

        /// <summary>The host taps Start at an online table: the entry (a free game or 20 coins) is taken first, then the match begins.</summary>
        void BeginOnlineEntry()
        {
            if (entryBusy || hostRoom == null || onlineHost == null || string.IsNullOrEmpty(roomCode)) return;
            if (Economy.UpdateRequired) { UpdateNeeded(); return; }
            entryBusy = true;
            notice.Show("<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Starting…</color></b>", 2f);
            var host = onlineHost;
            Economy.StartEntry(roomCode, 1, r =>
            {
                entryBusy = false;
                if (onlineHost != host || hostRoom == null) { Economy.SettleEntry(); return; }
                switch (r.outcome)
                {
                    case EntryOutcome.Started: LaunchHostedMatch(); break;
                    case EntryOutcome.Limit: ShowEntryLimit(BeginOnlineEntry, null); break;
                    default: notice.Show("<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Can't reach the server.</color></b> Nothing was charged. Try Start again.", 4f); break;
                }
            });
        }

        void UpdateNeeded()
        {
            ShowProblem("This version of the game is out of date. Update Bid Royale 28 from Google Play to play online tables.", null);
        }

        NextGameEntry nextGame;

        /// <summary>Wires an online table's session to the economy: entries are settled by finished rounds and a new game needs a new entry.</summary>
        void WireOnlineEconomy(TableSession s)
        {
            s.RoundFinished = _ => Economy.RoundFinished();
            s.NextGameGate = OnlineNextGameGate;
            string room = roomCode;
            nextGame = new NextGameEntry(room, () => Time.unscaledTime, ShowEntryLimit, reason => StartCoroutine(CloseTableSoon(reason)));
        }

        // ------------------------------------------------------------------ the next game at the same table

        TableSession.Gate OnlineNextGameGate(int matchNo)
        {
            if (onlineHost == null || hostRoom == null || session == null || nextGame == null) return TableSession.Gate.Close;
            return nextGame.Poll(matchNo, session.ReadyTimedOut[hostRoom.HostSeat]);
        }

        System.Collections.IEnumerator CloseTableSoon(string reason)
        {
            yield return null; // not from inside the table's own coroutine
            TableClosed(null, reason);
        }

        // ------------------------------------------------------------------ the limit dialog

        void ShowEntryLimit(System.Action retry, System.Action leave)
        {
            limitRetry = retry;
            limitLeave = leave;
            Economy.Refresh();
            limitSheet.Set(leave != null);
            limitSheet.Show();
        }
    }
}
