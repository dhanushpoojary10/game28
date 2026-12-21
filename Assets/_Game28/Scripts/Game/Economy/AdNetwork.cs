using UnityEngine;

namespace Game28.Game.Money
{
    /// <summary>
    /// Picks the real ad network for a release build. Until the Google Mobile Ads Unity plugin is imported and GOOGLE_MOBILE_ADS is added to the
    /// scripting define symbols (Docs/monetization/PHASE1-implementation.md, "SDK steps"), a release build has no ads: <see cref="NoAds"/>, so
    /// nothing can be watched and nothing is paid.
    /// </summary>
    public static class AdNetwork
    {
        public static IAdProvider Create(MonoBehaviour host)
        {
#if GOOGLE_MOBILE_ADS
            return new AdMobAds();
#else
            return new NoAds();
#endif
        }
    }

#if GOOGLE_MOBILE_ADS
    /// <summary>
    /// Google AdMob through the Google Mobile Ads Unity plugin. NOT COMPILED YET: written against the plugin's documented API before the plugin
    /// was imported, so expect small fixes when it is. The unit ids below are Google's public TEST ids; put the real ones from the AdMob
    /// console here before a release (an app that ships with test ids earns nothing).
    /// </summary>
    public sealed class AdMobAds : IAdProvider
    {
        const string RewardedUnit = "ca-app-pub-3940256099942544/5224354917";     // Google's sample rewarded unit
        const string InterstitialUnit = "ca-app-pub-3940256099942544/1033173712"; // Google's sample interstitial unit

        GoogleMobileAds.Api.RewardedAd rewarded;
        GoogleMobileAds.Api.InterstitialAd interstitial;
        bool ready, loadingRewarded, loadingInter;
        float nextTry;

        public AdMobAds()
        {
            GoogleMobileAds.Api.MobileAds.RaiseAdEventsOnUnityMainThread = true;
            GoogleMobileAds.Api.MobileAds.Initialize(_ => ready = true);
        }

        public bool RewardedReady => rewarded != null && rewarded.CanShowAd();
        public bool InterstitialReady => interstitial != null && interstitial.CanShowAd();

        public void Tick()
        {
            if (!ready || Time.unscaledTime < nextTry) return;
            nextTry = Time.unscaledTime + 10f;
            if (rewarded == null && !loadingRewarded)
            {
                loadingRewarded = true;
                GoogleMobileAds.Api.RewardedAd.Load(RewardedUnit, new GoogleMobileAds.Api.AdRequest(), (ad, error) => { loadingRewarded = false; rewarded = error == null ? ad : null; });
            }
            if (interstitial == null && !loadingInter)
            {
                loadingInter = true;
                GoogleMobileAds.Api.InterstitialAd.Load(InterstitialUnit, new GoogleMobileAds.Api.AdRequest(), (ad, error) => { loadingInter = false; interstitial = error == null ? ad : null; });
            }
        }

        public void ShowRewarded(System.Action<AdOutcome> done)
        {
            var ad = rewarded;
            rewarded = null;
            if (ad == null || !ad.CanShowAd()) { done(AdOutcome.Failed); return; }
            bool earned = false;
            ad.OnAdFullScreenContentClosed += () => done(earned ? AdOutcome.Rewarded : AdOutcome.Closed);
            ad.OnAdFullScreenContentFailed += _ => done(AdOutcome.Failed);
            ad.Show(_ => earned = true);
        }

        public void ShowInterstitial(System.Action done)
        {
            var ad = interstitial;
            interstitial = null;
            if (ad == null || !ad.CanShowAd()) { done(); return; }
            ad.OnAdFullScreenContentClosed += () => done();
            ad.OnAdFullScreenContentFailed += _ => done();
            ad.Show();
        }
    }
#endif
}
