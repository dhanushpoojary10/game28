using System;
using Game28.Game.Money;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>The Coins page: balance, free online games left, watching an ad for coins, the daily reward and Remove Ads.</summary>
    public sealed class CoinsSheet : LobbySheet
    {
        public readonly Button WatchBtn, DailyBtn, BuyBtn;
        readonly TextMeshProUGUI coins, free, freeCaption, adSub, dailySub, buySub, status;
        readonly TextMeshProUGUI watchLabel, dailyLabel, buyLabel, note;
        float nextRefresh;

        public CoinsSheet(Transform parent, ArtLibrary art) : base(parent, art, "Coins")
        {
            var d = Themes.Current;
            MakeCardPanel(1196f);
            Head("Your wallet", "Coins", true);

            var bal = SK.Box(Panel, "Balance", X0, 248.3f, CW, 176f, SK.Kind.Match, SK.Soft, SK.SoftLine);
            coins = SK.T(bal.transform, "0", SK.Q(8.6f), d.Acc, 36.7f, 14f, 380f, 100f, TextAlignmentOptions.MidlineLeft, true, true);
            SK.T(bal.transform, "COINS", SK.Q(2.3f), d.Dim, 36.7f, 118f, 380f, 36f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            free = SK.T(bal.transform, "0 of 5", SK.Q(8.6f), d.Fg, 450f, 14f, 380f, 100f, TextAlignmentOptions.MidlineLeft, true, true);
            freeCaption = SK.T(bal.transform, "FREE GAMES TODAY", SK.Q(2.3f), d.Dim, 450f, 118f, 390f, 36f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);

            WatchBtn = Row(448f, "Watch an ad", out adSub, out watchLabel, "Watch");
            DailyBtn = Row(642f, "Daily reward", out dailySub, out dailyLabel, "Claim");
            BuyBtn = Row(836f, "Remove ads", out buySub, out buyLabel, "Buy");

            note = SK.T(Panel, "", SK.Q(2.5f), d.Dim, X0, 1042f, CW, 100f, TextAlignmentOptions.TopLeft, false);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.lineSpacing = 10f;
            status = Status(1136f);
        }

        Button Row(float y, string title, out TextMeshProUGUI sub, out TextMeshProUGUI label, string button)
        {
            var d = Themes.Current;
            var box = SK.Box(Panel, title, X0, y, CW, 176f, SK.Kind.Match, SK.Soft, SK.SoftLine);
            SK.T(box.transform, title, SK.Q(3.7f), d.Fg, 36.7f, 24f, 500f, 56f, TextAlignmentOptions.MidlineLeft, true);
            sub = SK.T(box.transform, "", SK.Q(2.6f), d.Dim, 36.7f, 84f, 520f, 76f, TextAlignmentOptions.TopLeft, false);
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.lineSpacing = 8f;
            var b = SK.Btn(box.transform, Art, "Button", CW - 36.7f - 250f, 33f, 250f, 110f, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, button, null, SK.Q(3.4f));
            label = b.GetComponentInChildren<TextMeshProUGUI>();
            return b;
        }

        /// <summary>Redraws every figure from the economy's state. Called when the sheet opens, when the wallet changes, and about twice a second while it is open.</summary>
        public void Refresh(bool storeAvailable, string price)
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            coins.text = Economy.Coins.ToString();
            free.text = Economy.FreeLeft + " of " + Economy.FreeCap;
            long reset = EconomyConfig.UntilNextDayMs(Economy.Now);
            note.text = "New free games arrive at midnight, in " + Hours(reset) + ". Coins buy extra online games for the host: they can't be sold, given away or cashed out, and friends who join a table never pay.";

            int left = Economy.AdsLeft, wait = Economy.AdWaitSeconds;
            bool ready = Economy.Ads.RewardedReady;
            if (left <= 0) { adSub.text = "No more ads today. They come back in " + Hours(reset) + "."; SK.SetEnabled(WatchBtn, false); }
            else if (wait > 0) { adSub.text = "+" + EconomyConfig.AdReward + " coins. The next ad is ready in " + wait + " s."; SK.SetEnabled(WatchBtn, false); }
            else if (!ready) { adSub.text = "No ad is ready right now. Try again in a moment."; SK.SetEnabled(WatchBtn, false); }
            else { adSub.text = "+" + EconomyConfig.AdReward + " coins · " + left + " of " + EconomyConfig.AdsPerDay + " left today"; SK.SetEnabled(WatchBtn, true); }

            if (Economy.DailyReady) { dailySub.text = "+" + EconomyConfig.LoginReward + " coins, once a day."; SK.SetEnabled(DailyBtn, true); dailyLabel.text = "Claim"; }
            else { dailySub.text = "Claimed today. The next one is in " + Hours(reset) + "."; SK.SetEnabled(DailyBtn, false); dailyLabel.text = "Done"; }

            if (Economy.AdFree) { buySub.text = "You own this. No full-screen ads, and " + EconomyConfig.FreePerDayNoAds + " free online games a day."; SK.SetEnabled(BuyBtn, false); buyLabel.text = "Owned"; }
            else
            {
                buySub.text = "One payment. No full-screen ads, and " + EconomyConfig.FreePerDayNoAds + " free online games a day instead of " + EconomyConfig.FreePerDay + ".";
                SK.SetEnabled(BuyBtn, storeAvailable);
                buyLabel.text = storeAvailable ? (price ?? "Buy") : "Soon";
            }
        }

        /// <summary>The page calls this every frame while open; it redraws itself twice a second.</summary>
        public bool RefreshDue => IsOpen && Time.unscaledTime >= nextRefresh;

        public void Say(string text, bool bad)
        {
            status.text = text;
            status.color = bad ? Theme.Coral : Themes.Current.Acc;
        }

        static string Hours(long ms)
        {
            long m = Math.Max(1, ms / 60000);
            return m >= 60 ? (m / 60) + " h " + (m % 60) + " min" : m + " min";
        }
    }

    /// <summary>The host has no free game and too few coins for another table: watch an ad for coins, open the Coins page, or give up.</summary>
    public sealed class EntryLimitSheet : LobbySheet
    {
        public readonly Button WatchBtn, CoinsBtn, LaterBtn;
        readonly TextMeshProUGUI message, status, watchLabel, laterLabel;

        public EntryLimitSheet(Transform parent, ArtLibrary art) : base(parent, art, "EntryLimit")
        {
            var d = Themes.Current;
            MakeCardPanel(890f);
            Head("Online", "No free games left", false);
            NoticeBox(Panel, "", 248.3f, 188f, out message);
            status = Status(452f);
            WatchBtn = SK.Btn(Panel, art, "Watch", X0, 512f, CW, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Watch an ad · +20 coins");
            watchLabel = WatchBtn.GetComponentInChildren<TextMeshProUGUI>();
            CoinsBtn = SK.Btn(Panel, art, "Coins", X0, 682f, 410f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Coins");
            LaterBtn = SK.Btn(Panel, art, "Later", X0 + CW - 410f, 682f, 410f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Not now");
            laterLabel = LaterBtn.GetComponentInChildren<TextMeshProUGUI>();
        }

        /// <summary>Fills the message from the wallet. <paramref name="atTable"/>: the table is waiting for the host (the last button closes it).</summary>
        public void Set(bool atTable)
        {
            int free = Economy.FreeCap;
            message.text = B("All " + free + " free online games are used today.") + " Another game costs " + EconomyConfig.GameCost + " coins and you have " + B(Economy.Coins.ToString()) + ". A short ad gives "
                           + EconomyConfig.AdReward + " coins." + (atTable ? " The table waits for you." : "");
            laterLabel.text = atTable ? "Close table" : "Not now";
            Say("", false);
            RefreshAd();
        }

        public void RefreshAd()
        {
            bool ok = Economy.AdsLeft > 0 && Economy.AdWaitSeconds <= 0 && Economy.Ads.RewardedReady;
            SK.SetEnabled(WatchBtn, ok);
            watchLabel.text = Economy.AdsLeft <= 0 ? "No more ads today" : Economy.AdWaitSeconds > 0 ? "Next ad in " + Economy.AdWaitSeconds + " s" : "Watch an ad · +" + EconomyConfig.AdReward + " coins";
        }

        public void Say(string text, bool bad)
        {
            status.text = text;
            status.color = bad ? Theme.Coral : Themes.Current.Acc;
        }
    }
}
