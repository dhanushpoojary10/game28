using Game28.Game.Money;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>The coins and free online games: every change a phone may make, the rules that refuse the rest, and the entry life cycle.</summary>
    public class EconomyTests
    {
        MemoryWalletStore store;
        MemoryKeyValue kv;
        EntryResult last;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryWalletStore();
            kv = new MemoryKeyValue();
            Economy.Reset();
            Economy.Inline = true;
            Economy.Store = store;
            Economy.Kv = kv;
            Economy.Ads = new NoAds();
        }

        [TearDown]
        public void TearDown()
        {
            Economy.Inline = false;
            Economy.Reset();
        }

        EntryResult Start(string room, int match)
        {
            Economy.StartEntry(room, match, r => last = r);
            return last;
        }

        void Settle() => Economy.SettleEntry();

        int Today => EconomyConfig.DayOf(store.Now);

        // ---------------------------------------------------------------- the wallet

        [Test]
        public void ANewPlayerGetsTheStartingCoinsAndTheFreeGames()
        {
            Economy.Refresh();
            Assert.AreEqual(100, Economy.Coins);
            Assert.AreEqual(5, Economy.FreeLeft);
            Assert.AreEqual(10, Economy.AdsLeft);
            Assert.IsTrue(Economy.DailyReady);
        }

        [Test]
        public void TheFirstFiveGamesAreFreeThenEachCostsTwentyCoins()
        {
            for (int i = 1; i <= 5; i++)
            {
                Assert.AreEqual(EntryOutcome.Started, Start("KQPM", i).outcome);
                Assert.AreEqual("free", last.kind);
                Economy.RoundFinished();
            }
            Assert.AreEqual(100, Economy.Coins);
            Assert.AreEqual(0, Economy.FreeLeft);
            Assert.AreEqual(EntryOutcome.Started, Start("KQPM", 6).outcome);
            Assert.AreEqual("coins", last.kind);
            Assert.AreEqual(80, Economy.Coins);
        }

        [Test]
        public void WithNoFreeGamesAndTooFewCoinsTheLimitIsReached()
        {
            Economy.Refresh();
            store.Wallet.freeUsed = 5;
            store.Wallet.coins = 19;
            Assert.AreEqual(EntryOutcome.Limit, Start("KQPM", 1).outcome);
            Assert.AreEqual(19, store.Wallet.coins);
            Assert.IsNull(Economy.Pending(), "nothing was charged, so nothing is open");
        }

        [Test]
        public void RemoveAdsOwnersGetFiveMoreFreeGamesADay()
        {
            store.NoAds = true;
            Economy.Refresh();
            Assert.AreEqual(10, Economy.FreeLeft);
        }

        // ---------------------------------------------------------------- entries

        [Test]
        public void OpeningTheSameEntryAgainChargesOnce()
        {
            Start("KQPM", 1);
            int used = store.Wallet.freeUsed;
            Start("KQPM", 1); // the table was opened again after the app closed
            Assert.AreEqual(used, store.Wallet.freeUsed);
            Assert.AreEqual(1, used);
        }

        [Test]
        public void AnEntryWhoseReplyWasLostIsNotChargedTwice()
        {
            Start("KQPM", 1);
            kv.Delete("g28.entry");   // the phone never learned that the charge went through
            Start("KQPM", 1);
            Assert.AreEqual(1, store.Wallet.freeUsed);
            Assert.AreEqual("free", last.kind);
        }

        [Test]
        public void ATableThatClosedBeforeAnyRoundFinishedIsGivenBack()
        {
            Start("KQPM", 1);
            Assert.AreEqual(1, store.Wallet.freeUsed);
            Settle();
            Assert.AreEqual(0, store.Wallet.freeUsed);
            Assert.IsNull(Economy.Pending());
        }

        [Test]
        public void ACoinEntryThatClosedBeforeAnyRoundFinishedGivesTheCoinsBack()
        {
            Economy.Refresh();
            store.Wallet.freeUsed = 5;
            Start("KQPM", 1);
            Assert.AreEqual(80, store.Wallet.coins);
            Settle();
            Assert.AreEqual(100, store.Wallet.coins);
        }

        [Test]
        public void AGameThatWasPlayedIsNeverGivenBack()
        {
            Start("KQPM", 1);
            Economy.RoundFinished();
            Settle();
            Assert.AreEqual(1, store.Wallet.freeUsed);
            Assert.IsNull(Economy.Pending());
        }

        [Test]
        public void AnEntryCanBeGivenBackOnlyOnce()
        {
            Start("KQPM", 1);
            var open = Economy.Pending();
            Settle();
            kv.SetString("g28.entry", UnityEngine.JsonUtility.ToJson(open)); // the same note again, as after a crash
            Settle();
            Assert.AreEqual(0, store.Wallet.freeUsed, "not given back twice");
            Assert.AreEqual(1, store.Wallet.refundsToday);
        }

        [Test]
        public void ATableOpenedAgainKeepsItsEntryAndIsNotSettledAtLaunch()
        {
            Start("KQPM", 1);
            Economy.SettleLeftOver("KQPM-1"); // a snapshot can still be opened: the host decides
            Assert.IsNotNull(Economy.Pending());
            Assert.AreEqual(1, store.Wallet.freeUsed);
            Economy.SettleLeftOver(null);     // no snapshot: the table is gone
            Assert.IsNull(Economy.Pending());
            Assert.AreEqual(0, store.Wallet.freeUsed);
        }

        [Test]
        public void AnEntryLeftByAnEarlierTableIsGivenBackWhenANewOneStarts()
        {
            Start("AAAA", 1);
            Start("BBBB", 1);
            Assert.AreEqual(1, store.Wallet.freeUsed, "the first was given back, the second charged");
            Assert.AreEqual("BBBB-1", store.Wallet.lastKey);
        }

        [Test]
        public void TheNextGameAtTheSameTableIsANewEntry()
        {
            Start("KQPM", 1);
            Economy.RoundFinished();
            Start("KQPM", 2);
            Assert.AreEqual(2, store.Wallet.freeUsed);
            Assert.AreEqual("KQPM-2", store.Wallet.lastKey);
        }

        [Test]
        public void AtMostFiveEntriesAreGivenBackADay()
        {
            Economy.Refresh();
            store.Wallet.coins = 1000;
            store.Wallet.freeUsed = 5;
            for (int i = 1; i <= 7; i++) { Start("T" + i, 1); Settle(); }
            Assert.AreEqual(5, store.Wallet.refundsToday);
            Assert.AreEqual(1000 - 2 * EconomyConfig.GameCost, store.Wallet.coins, "the last two stayed spent");
        }

        [Test]
        public void ANetworkFailureKeepsTheEntryOpenToSettleLater()
        {
            Start("KQPM", 1);
            store.Down = true;
            Settle();
            Assert.IsNotNull(Economy.Pending());
            store.Down = false;
            Settle();
            Assert.IsNull(Economy.Pending());
            Assert.AreEqual(0, store.Wallet.freeUsed);
        }

        [Test]
        public void NoInternetMeansNoTableAndNoCharge()
        {
            store.Down = true;
            Assert.AreEqual(EntryOutcome.Offline, Start("KQPM", 1).outcome);
            Assert.IsNull(Economy.Pending());
        }

        [Test]
        public void ASnapshotsEntryIsAdoptedWithoutACharge()
        {
            Start("KQPM", 1);
            kv.Delete("g28.entry");
            Economy.Adopt("KQPM-1", "KQPM", 1, "free", true);
            var p = Economy.Pending();
            Assert.AreEqual("KQPM-1", p.key);
            Assert.IsTrue(p.dealFinished);
            Assert.AreEqual(1, store.Wallet.freeUsed);
        }

        // ---------------------------------------------------------------- earning

        [Test]
        public void ARewardedAdPaysTwentyCoinsAndNoMoreThanTenADayThirtySecondsApart()
        {
            Economy.Ads = new TestAds { Outcome = AdOutcome.Rewarded };
            Economy.Refresh();
            AdResult r = AdResult.Failed;
            for (int i = 0; i < 10; i++)
            {
                Economy.WatchAd(x => r = x);
                Assert.AreEqual(AdResult.Credited, r, "ad " + (i + 1));
                if (i < 9)
                {
                    Economy.WatchAd(x => r = x);
                    Assert.AreEqual(AdResult.TooSoon, r, "30 s gap");
                }
                store.Now += 31000;
            }
            Economy.WatchAd(x => r = x);
            Assert.AreEqual(AdResult.LimitReached, r);
            Assert.AreEqual(100 + 200, Economy.Coins);
        }

        [Test]
        public void AnAdClosedEarlyPaysNothing()
        {
            Economy.Ads = new TestAds { Outcome = AdOutcome.Closed };
            Economy.Refresh();
            AdResult r = AdResult.Credited;
            Economy.WatchAd(x => r = x);
            Assert.AreEqual(AdResult.Closed, r);
            Assert.AreEqual(100, Economy.Coins);
        }

        [Test]
        public void AnAdWatchedWhileOfflineIsPaidNextTime()
        {
            Economy.Ads = new TestAds { Outcome = AdOutcome.Rewarded };
            Economy.Refresh();
            store.Down = true;
            AdResult r = AdResult.Credited;
            Economy.WatchAd(x => r = x);
            Assert.AreEqual(AdResult.Offline, r);
            store.Down = false;
            Economy.Refresh();
            Assert.AreEqual(120, Economy.Coins);
        }

        [Test]
        public void ADailyRewardIsPaidOncePerDay()
        {
            Economy.Refresh();
            bool ok = false;
            Economy.ClaimDaily(x => ok = x);
            Assert.IsTrue(ok);
            Assert.AreEqual(110, Economy.Coins);
            Assert.IsFalse(Economy.DailyReady);
            Economy.ClaimDaily(x => ok = x);
            Assert.AreEqual(110, Economy.Coins);
            store.Now += 86400000L;
            Economy.Refresh();
            Assert.IsTrue(Economy.DailyReady);
        }

        [Test]
        public void ANewDayStartsTheCountersAgain()
        {
            Start("KQPM", 1);
            Economy.RoundFinished();
            Economy.Ads = new TestAds { Outcome = AdOutcome.Rewarded };
            Economy.WatchAd(_ => { });
            store.Now += 86400000L;
            Economy.Refresh();
            Assert.AreEqual(5, Economy.FreeLeft);
            Assert.AreEqual(10, Economy.AdsLeft);
            Assert.AreEqual(120, Economy.Coins, "coins stay");
        }

        [Test]
        public void TheDayChangesAtMidnightInIndia()
        {
            long justBefore = new System.DateTimeOffset(2026, 12, 18, 18, 29, 0, System.TimeSpan.Zero).ToUnixTimeMilliseconds(); // 23:59 IST
            long justAfter = justBefore + 2 * 60000;                                                                            // 00:01 IST
            Assert.AreEqual(EconomyConfig.DayOf(justBefore) + 1, EconomyConfig.DayOf(justAfter));
            Assert.Greater(EconomyConfig.UntilNextDayMs(justBefore), 0);
            Assert.LessOrEqual(EconomyConfig.UntilNextDayMs(justBefore), 60000);
        }

        // ---------------------------------------------------------------- two phones, and cheating

        [Test]
        public void AChangeMadeByAnotherPhoneInBetweenIsRetriedFromAFreshReading()
        {
            Economy.Refresh();
            store.BeforeSave = () => store.Wallet.coins += 20; // another phone paid an ad meanwhile (as far as the rules are concerned, a legal state)
            store.Wallet.earned += 20;
            store.Wallet.freeUsed = 5;
            Assert.AreEqual(EntryOutcome.Started, Start("KQPM", 1).outcome);
            Assert.AreEqual(100, store.Wallet.coins, "120 after the other phone, 100 after our 20");
        }

        [Test]
        public void TheRulesRefuseWhatNoGameActionDoes()
        {
            Economy.Refresh();
            var w = store.Wallet.Clone();
            long now = store.Now;
            bool Ok(System.Action<WalletState> edit) { var n = w.Clone(); edit(n); return WalletRules.Allows(w, n, now, false); }

            Assert.IsFalse(Ok(n => n.coins += 1000), "coins from nowhere");
            Assert.IsFalse(Ok(n => { n.coins += 20; n.earned += 20; }), "an ad credit without the ad being counted");
            Assert.IsFalse(Ok(n => { n.coins += 20; n.earned += 20; n.adsToday = 1; n.lastAdAt = now - 1; }), "an ad time that is not the server's");
            Assert.IsFalse(Ok(n => n.freeUsed = 0 - 1), "negative");
            Assert.IsFalse(Ok(n => { n.coins = 0; }), "spending without an entry");
            Assert.IsFalse(Ok(n => { n.lastKey = "X-1"; n.lastKind = "free"; n.refunded = false; n.lastDay = Today; }), "an entry that costs nothing");
            Assert.IsFalse(Ok(n => { n.lastKey = "X-1"; n.lastKind = "free"; n.refunded = false; n.lastDay = Today; n.freeUsed = 2; }), "two free games in one entry");
            Assert.IsFalse(Ok(n => { n.day = Today - 1; }), "going back a day");
            Assert.IsFalse(Ok(n => { n.dailyDay = Today; }), "the daily reward without the coins is no use to anyone, but is not a game action either");

            // the legal ones
            Assert.IsTrue(Ok(n => { n.lastKey = "X-1"; n.lastKind = "free"; n.refunded = false; n.lastDay = Today; n.freeUsed = 1; }));
            Assert.IsTrue(Ok(n => { n.coins += 10; n.earned += 10; n.dailyDay = Today; }));
        }

        [Test]
        public void TheRulesRefuseASixthFreeGameAndATwentyCoinEntryWithoutTheCoins()
        {
            Economy.Refresh();
            var w = store.Wallet.Clone();
            w.freeUsed = 5;
            var free = w.Clone(); free.freeUsed = 6; free.lastKey = "X-1"; free.lastKind = "free"; free.refunded = false; free.lastDay = Today;
            Assert.IsFalse(WalletRules.Allows(w, free, store.Now, false));
            Assert.IsTrue(WalletRules.Allows(w, free, store.Now, true), "Remove Ads owners have ten");

            w.coins = 19;
            var coin = w.Clone(); coin.coins = -1; coin.lastKey = "X-1"; coin.lastKind = "coins"; coin.refunded = false; coin.lastDay = Today;
            Assert.IsFalse(WalletRules.Allows(w, coin, store.Now, false));
        }

        [Test]
        public void TheRulesRefuseGivingBackTwiceOrGivingBackMoreThanWasPaid()
        {
            Economy.Ads = new NoAds();
            Start("KQPM", 1);
            var w = store.Wallet.Clone();
            var twice = w.Clone(); twice.refunded = true; twice.freeUsed = 0; twice.refundsToday = 1;
            Assert.IsTrue(WalletRules.Allows(w, twice, store.Now, false));
            var again = twice.Clone(); again.freeUsed = -1; again.refundsToday = 2;
            Assert.IsFalse(WalletRules.Allows(twice, again, store.Now, false));
            var rich = w.Clone(); rich.refunded = true; rich.freeUsed = 0; rich.refundsToday = 1; rich.coins += 20;
            Assert.IsFalse(WalletRules.Allows(w, rich, store.Now, false), "a free game gives back a free game, not coins");
        }

        [Test]
        public void AWalletSurvivesItsJson()
        {
            var w = WalletLogic.NewWallet(20000);
            w.lastKey = "KQPM-3"; w.lastKind = "coins"; w.refunded = false; w.lastAdAt = 1797572690123L; w.freeUsed = 2;
            var back = WalletState.FromJson(w.ToJson(false));
            Assert.IsTrue(w.SameAs(back));
            StringAssert.Contains("\".sv\":\"timestamp\"", w.ToJson(true));
        }

        // ---------------------------------------------------------------- full-screen ads

        [Test]
        public void AFullScreenAdWaitsForNewPlayersToSettleInThenComesAfterEveryThirdGame()
        {
            var gate = new InterstitialGate(kv);
            var c = EconomyConfig.Defaults();
            long t = store.Now;
            for (int i = 0; i < 6; i++) { gate.GameFinished(true, t); Assert.IsFalse(gate.ShouldShow(t, false, c), "a new player: no ads in the first two days"); }
            t += 3 * 86400000L;
            Assert.IsTrue(gate.ShouldShow(t, false, c));
            Assert.IsFalse(gate.ShouldShow(t, true, c), "Remove Ads");
            gate.Shown(t);
            gate.GameFinished(true, t);
            gate.GameFinished(true, t);
            Assert.IsFalse(gate.ShouldShow(t + 10 * 60000, false, c), "two games since the last ad");
            gate.GameFinished(true, t);
            Assert.IsFalse(gate.ShouldShow(t + 60000, false, c), "four minutes apart");
            Assert.IsTrue(gate.ShouldShow(t + 5 * 60000, false, c));
        }

        [Test]
        public void NoFullScreenAdInTheFirstThreeGamesEvenAfterTheFirstDays()
        {
            var gate = new InterstitialGate(kv);
            var c = EconomyConfig.Defaults();
            gate.GameFinished(true, store.Now);
            long later = store.Now + 5 * 86400000L;
            gate.GameFinished(true, later);
            gate.GameFinished(true, later);
            Assert.IsFalse(gate.ShouldShow(later, false, c), "three games so far");
            gate.GameFinished(true, later);
            Assert.IsTrue(gate.ShouldShow(later, false, c));
        }

        [Test]
        public void NoFullScreenAdAfterThreeLossesOrBeyondTheDailyCap()
        {
            var gate = new InterstitialGate(kv);
            var c = EconomyConfig.Defaults();
            long t = store.Now + 5 * 86400000L;
            gate.GameFinished(true, store.Now);
            for (int i = 0; i < 3; i++) gate.GameFinished(false, t);
            Assert.IsFalse(gate.ShouldShow(t, false, c), "three losses in a row");
            gate.GameFinished(true, t);
            Assert.IsTrue(gate.ShouldShow(t, false, c));
            for (int i = 0; i < 6; i++) { gate.Shown(t + i * 600000L); for (int g = 0; g < 3; g++) gate.GameFinished(true, t + i * 600000L); }
            Assert.IsFalse(gate.ShouldShow(t + 7 * 600000L, false, c), "six a day");
        }

        [Test]
        public void TheGateSurvivesARestart()
        {
            var gate = new InterstitialGate(kv);
            gate.GameFinished(true, store.Now);
            gate.GameFinished(false, store.Now);
            var again = new InterstitialGate(kv);
            Assert.AreEqual(2, again.Snapshot.games);
            Assert.AreEqual(1, again.Snapshot.loseStreak);
        }

        [Test]
        public void ARemoteSettingCanChangeTheAdPace()
        {
            var c = EconomyConfig.FromJson("{\"interEvery\":2,\"interPerDay\":3,\"minBuild\":7,\"nonsense\":\"x\"}");
            Assert.AreEqual(2, c.interEvery);
            Assert.AreEqual(3, c.interPerDay);
            Assert.AreEqual(7, c.minBuild);
            Assert.AreEqual(4, c.interGapMin, "what the node does not say stays as it was");
        }

        sealed class TestAds : IAdProvider
        {
            public AdOutcome Outcome;
            public bool RewardedReady => true;
            public bool InterstitialReady => true;
            public void ShowRewarded(System.Action<AdOutcome> done) => done(Outcome);
            public void ShowInterstitial(System.Action done) => done();
            public void Tick() { }
        }
    }
}
