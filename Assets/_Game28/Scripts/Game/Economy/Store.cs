using System;
using UnityEngine;

namespace Game28.Game.Money
{
    /// <summary>The store behind Remove Ads. Calls are made on Unity's main thread.</summary>
    public interface IStoreProvider
    {
        bool Available { get; }
        /// <summary>The price as the store writes it ("₹199"); null when unknown.</summary>
        string Price { get; }
        /// <summary>Buys the product. <paramref name="done"/> gets whether the player now owns it.</summary>
        void BuyRemoveAds(Action<bool> done);
        /// <summary>Asks the store whether this account already owns it (a new phone, a reinstall).</summary>
        void RestoreRemoveAds(Action<bool> done);
    }

    /// <summary>No store in this build: the button says the purchase is not available yet.</summary>
    public sealed class NoStore : IStoreProvider
    {
        public bool Available => false;
        public string Price => null;
        public void BuyRemoveAds(Action<bool> done) => done(false);
        public void RestoreRemoveAds(Action<bool> done) => done(false);
    }

    /// <summary>A pretend store for the editor and development builds: the purchase always succeeds after a moment. Never created in a release build.</summary>
    public sealed class FakeStore : IStoreProvider
    {
        readonly MonoBehaviour host;
        public FakeStore(MonoBehaviour host) { this.host = host; }
        public bool Available => true;
        public string Price => "₹199";
        public void BuyRemoveAds(Action<bool> done) => host.StartCoroutine(After(done));
        public void RestoreRemoveAds(Action<bool> done) => done(false);

        static System.Collections.IEnumerator After(Action<bool> done)
        {
            Debug.Log("[Game28] (fake store) buying Remove Ads");
            yield return new WaitForSecondsRealtime(0.8f);
            done(true);
        }
    }

    public static class Shop
    {
        public static IStoreProvider Store = new NoStore();
        public const string RemoveAdsProduct = "remove_ads";

        /// <summary>The purchase button on the Coins page.</summary>
        public static void BuyRemoveAds(Action<bool> done)
        {
            Store.BuyRemoveAds(ok => { if (ok) Economy.SetAdFree(); done(ok); });
        }

        /// <summary>At start: an owner on a new phone gets Remove Ads back.</summary>
        public static void RestoreQuietly()
        {
            if (Economy.AdFree || !Store.Available) return;
            Store.RestoreRemoveAds(ok => { if (ok) Economy.SetAdFree(); });
        }
    }
}
