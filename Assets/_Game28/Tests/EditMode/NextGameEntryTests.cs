using System;
using Game28.Game;
using Game28.Game.Money;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>What happens between two games at a hosted online table: the next entry, the limit dialog, no internet, a host who is away.</summary>
    public class NextGameEntryTests
    {
        MemoryWalletStore store;
        MemoryKeyValue kv;
        float now;
        Action retry, leave;
        int limitShown;
        string closed;
        NextGameEntry gate;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryWalletStore();
            kv = new MemoryKeyValue();
            Economy.Reset();
            Economy.Inline = true;
            Economy.Store = store;
            Economy.Kv = kv;
            now = 0; limitShown = 0; closed = null; retry = leave = null;
            gate = new NextGameEntry("KQPM", () => now, (r, l) => { limitShown++; retry = r; leave = l; }, why => closed = why);
            Economy.Refresh();
        }

        [TearDown]
        public void TearDown() { Economy.Inline = false; Economy.Reset(); }

        [Test]
        public void WithAFreeGameLeftTheNextGameStartsAtOnceAndUsesIt()
        {
            Assert.AreEqual(TableSession.Gate.Go, gate.Poll(2, false));
            Assert.AreEqual(1, store.Wallet.freeUsed);
            Assert.AreEqual("KQPM-2", store.Wallet.lastKey);
            Assert.AreEqual("KQPM-2", Economy.Pending().key);
        }

        [Test]
        public void AskingAgainWhileWaitingNeverChargesTwice()
        {
            store.Wallet.freeUsed = 5;
            store.Wallet.coins = 5; // the limit: the table waits
            for (int i = 0; i < 20; i++) Assert.AreEqual(TableSession.Gate.Wait, gate.Poll(2, false));
            Assert.AreEqual(1, limitShown, "the dialog is shown once");
            Assert.AreEqual(5, store.Wallet.coins);
            store.Wallet.coins = 40;
            retry();
            Assert.AreEqual(TableSession.Gate.Go, gate.Poll(2, false));
            Assert.AreEqual(20, store.Wallet.coins, "one entry of 20 coins");
            Assert.AreEqual(TableSession.Gate.Go, gate.Poll(2, false) == TableSession.Gate.Go ? TableSession.Gate.Go : TableSession.Gate.Wait);
        }

        [Test]
        public void TheHostGivingUpAtTheLimitClosesTheTableWithoutACharge()
        {
            store.Wallet.freeUsed = 5;
            store.Wallet.coins = 0;
            Assert.AreEqual(TableSession.Gate.Wait, gate.Poll(2, false));
            leave();
            StringAssert.Contains("no free games or coins", closed);
            Assert.IsNull(Economy.Pending());
            Assert.AreEqual(0, store.Wallet.coins);
        }

        [Test]
        public void NoInternetKeepsTheTableWaitingAndAsksAgainEveryFiveSeconds()
        {
            store.Down = true;
            Assert.AreEqual(TableSession.Gate.Wait, gate.Poll(2, false));
            int loads = store.Loads;
            now = 2f;
            Assert.AreEqual(TableSession.Gate.Wait, gate.Poll(2, false));
            Assert.AreEqual(loads, store.Loads, "not before five seconds have passed");
            store.Down = false;
            now = 6f;
            gate.Poll(2, false);                                                          // asks again
            Assert.AreEqual(TableSession.Gate.Go, gate.Poll(2, false), "and the next look sees the free game");
            Assert.AreEqual(1, store.Wallet.freeUsed);
        }

        [Test]
        public void AHostWhoLetTheReadyTimeRunOutIsNotChargedAndTheTableCloses()
        {
            Assert.AreEqual(TableSession.Gate.Close, gate.Poll(2, true));
            StringAssert.Contains("host was away", closed);
            Assert.AreEqual(0, store.Wallet.freeUsed);
            Assert.IsNull(Economy.Pending());
        }

        [Test]
        public void EachNewGameAsksForItsOwnEntry()
        {
            Assert.AreEqual(TableSession.Gate.Go, gate.Poll(2, false));
            Economy.RoundFinished();
            Assert.AreEqual(TableSession.Gate.Go, gate.Poll(3, false));
            Assert.AreEqual(2, store.Wallet.freeUsed);
            Assert.AreEqual("KQPM-3", store.Wallet.lastKey);
            Economy.RoundFinished(); // a round of game 3 was played
            Economy.SettleEntry();   // then the table closes
            Assert.AreEqual(2, store.Wallet.freeUsed, "game 3 had a round finished, so it stays spent");
        }

        [Test]
        public void AGameThatNeverFinishedARoundIsGivenBackWhenTheTableCloses()
        {
            Assert.AreEqual(TableSession.Gate.Go, gate.Poll(2, false));
            Economy.SettleEntry();
            Assert.AreEqual(0, store.Wallet.freeUsed);
        }
    }
}
