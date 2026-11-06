using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if UNITY_ANDROID && !UNITY_EDITOR
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
#endif

namespace RailwayAnimals
{
    // An explicit result-screen click is the only path to Show. Loading or closing
    // an ad never grants currency; only the SDK's earned-reward callback does.
    public sealed class AdMobRewarded : MonoBehaviour
    {
        GameBootstrap host;
        AdMobConfig config;
        bool applicationFocused = true, applicationPaused;
        bool showing, releasingInput;
        int shownFrame = -1, closedFrame = -1;
        Viewing viewing;
        public bool IsShowing => showing || releasingInput || Time.frameCount <= closedFrame;
        bool Foreground => applicationFocused && !applicationPaused;

        sealed class Viewing
        {
            readonly Action reward;
            public bool Earned { get; private set; }
            public bool Failed;
            public Viewing(Action onEarned) => reward = onEarned;
            public void Grant()
            {
                if (Earned || Failed) return;
                Earned = true;
                reward();
            }
        }

#if UNITY_EDITOR
        FullscreenAdPreview preview;
        float previewElapsed;
        const float PreviewSeconds = 3;
#elif UNITY_ANDROID
        const string TestRewardedId = "ca-app-pub-3940256099942544/5224354917";
        const double MaxAdAgeSeconds = 55 * 60;
        const double MinRequestIntervalSeconds = 60;
        RewardedAd ad;
        bool loading, destroyed;
        int requestVersion;
        double expiresAt, retryAt, nextRequestAt;
        float retryDelay = 60;
        RailwaySimulation preloadRun;

        bool ResultOfferAvailable
        {
            get
            {
                if (host == null || !host.StageAdBonusOffered || host.StageAdBonusClaimed ||
                    host.ScreenTransitionActive || host.Hud.MenuOpen || host.Hud.GameplayMenuOpen ||
                    host.Hud.AudioSettingsOpen) return false;
                var bonus = host.StageAdBonusAmount;
                return bonus.Coins + bonus.Wood + bonus.Ore > 0;
            }
        }
#endif

        public bool EnabledHere
        {
            get
            {
                if (config == null || !config.rewardedEnabled) return false;
#if UNITY_EDITOR
                return config.previewInEditor;
#elif UNITY_ANDROID
                return true;
#else
                return false;
#endif
            }
        }

        public bool Ready
        {
            get
            {
                if (!isActiveAndEnabled || !EnabledHere || host == null || host.AdvertisingOverlayOpen) return false;
#if UNITY_EDITOR
                return true;
#elif UNITY_ANDROID
                return host.Ads.CanRequestAds && ad != null && !loading &&
                    Time.realtimeSinceStartupAsDouble < expiresAt && ad.CanShowAd();
#else
                return false;
#endif
            }
        }

        public bool CanRetry
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return isActiveAndEnabled && EnabledHere && Foreground && !loading && !Ready &&
                    ResultOfferAvailable && host.Ads.CanRequestAds &&
                    Time.realtimeSinceStartupAsDouble >= retryAt && Time.realtimeSinceStartupAsDouble >= nextRequestAt &&
                    Application.internetReachability != NetworkReachability.NotReachable;
#else
                return false;
#endif
            }
        }

        public string ButtonText
        {
            get
            {
                if (Ready) return "광고 보고 보상 +50% 받기";
#if UNITY_ANDROID && !UNITY_EDITOR
                if (loading) return "광고 불러오는 중…";
                if (Application.internetReachability == NetworkReachability.NotReachable)
                    return "인터넷 연결을 확인해 주세요";
                if (host != null && host.Ads.CanRequestAds && retryAt != double.PositiveInfinity)
                {
                    double remaining = Math.Max(retryAt, nextRequestAt) - Time.realtimeSinceStartupAsDouble;
                    if (remaining > 0) return $"{Mathf.CeilToInt((float)remaining)}초 후 다시 시도";
                    return "광고 다시 불러오기";
                }
#endif
                return "광고 준비 중…";
            }
        }

        public void Initialize(GameBootstrap owner)
        {
            host = owner;
            config = Resources.Load<AdMobConfig>("AdMobConfig");
        }

        public void Tick()
        {
            if (!isActiveAndEnabled || host == null) return;
            if (releasingInput && Foreground && Time.frameCount > closedFrame &&
                Input.touchCount == 0 && !Input.anyKey && !Input.GetMouseButtonUp(0))
            {
                releasingInput = false;
                closedFrame = Time.frameCount;
            }
#if UNITY_EDITOR
            if (showing)
            {
                preview.RefreshSafeArea();
                if (Foreground && Time.frameCount > shownFrame)
                {
                    // The editor alone simulates completion, with a cancel-before-complete path.
                    previewElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                    if (previewElapsed >= PreviewSeconds) viewing.Grant();
                    preview.SetRewardProgress(Mathf.Max(0, PreviewSeconds - previewElapsed), viewing.Earned);
                    if (Input.GetKeyDown(KeyCode.Escape)) ClosePreview();
                }
            }
#elif UNITY_ANDROID
            if (!EnabledHere || !Foreground || host.AdvertisingOverlayOpen || !host.Ads.CanRequestAds) return;
            if (ad != null && Time.realtimeSinceStartupAsDouble >= expiresAt) DestroyAd();
            // Prepare at most once for an eligible result. No title/gameplay requests,
            // automatic failure loop, or replacement after the reward has been claimed.
            if (ad == null && preloadRun != host.Game && CanRetry)
                RequestAd();
#endif
        }

        public void RetryLoad()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!CanRetry) return;
            InvalidateLoadedAd();
            RequestAd(); // Preparation only; a fresh click is required once the ad is ready.
#endif
        }

        public bool TryShow(Action onEarned)
        {
            if (onEarned == null || !Ready || !Foreground || !host.Game.Finished || host.ScreenTransitionActive ||
                host.Hud.MenuOpen || host.Hud.GameplayMenuOpen || host.Hud.AudioSettingsOpen) return false;
#if UNITY_EDITOR
            if (preview == null) preview = new FullscreenAdPreview(transform, ClosePreview, true);
            BeginShowing(new Viewing(onEarned));
            previewElapsed = 0;
            preview.SetRewardProgress(PreviewSeconds, false);
            preview.Show();
            return true;
#elif UNITY_ANDROID
            if (!ConsentInformation.CanRequestAds()) { InvalidateLoadedAd(); return false; }
            var current = ad;
            var attempt = new Viewing(onEarned);
            BeginShowing(attempt);
            try
            {
                // Capture this viewing instead of the active ad. Some adapters may deliver
                // earned-reward after closed; neither a new stage nor a retry changes this reward.
                current.Show(reward => OnMain(attempt.Grant));
                return true;
            }
            catch (Exception error)
            {
                FinishAd(current, "보상형 광고 표시 실패: " + error.Message);
                return false;
            }
#else
            return false;
#endif
        }

        void BeginShowing(Viewing attempt)
        {
            viewing = attempt;
            showing = true;
            shownFrame = Time.frameCount;
            EventSystem.current?.SetSelectedGameObject(null);
            host.Ads.Hide();
            host.SuspendForAdvertising();
            host.Hud.Render();
        }

        void EndShowing()
        {
            viewing = null;
            showing = false;
            releasingInput = true;
            closedFrame = Time.frameCount;
            EventSystem.current?.SetSelectedGameObject(null);
            host.SuspendForAdvertising();
        }

        public void InvalidateLoadedAd()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (showing) return;
            requestVersion++;
            loading = false;
            DestroyAd();
            // Privacy changes must not let manual retries bypass an existing cooldown.
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void RequestAd()
        {
            if (ad != null || !CanRetry) return;
            if (!ConsentInformation.CanRequestAds()) { InvalidateLoadedAd(); ScheduleRetry(); return; }
            string unit = config.UseTestAds ? TestRewardedId : config.androidRewardedAdUnitId;
            if (string.IsNullOrWhiteSpace(unit)) { retryAt = double.PositiveInfinity; return; }
            loading = true;
            preloadRun = host.Game;
            nextRequestAt = Time.realtimeSinceStartupAsDouble + MinRequestIntervalSeconds;
            int version = ++requestVersion;
            try
            {
                RewardedAd.Load(unit.Trim(), new AdRequest(), (loadedAd, error) =>
                    MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (this == null || destroyed || version != requestVersion || !isActiveAndEnabled)
                        {
                            loadedAd?.Destroy();
                            return;
                        }
                        loading = false;
                        if (!EnabledHere) { loadedAd?.Destroy(); return; }
                        if (error != null || loadedAd == null)
                        {
                            loadedAd?.Destroy();
                            ScheduleRetry();
                            Debug.LogWarning("보상형 광고를 불러오지 못했습니다: " +
                                (error != null ? error.ToString() : "광고 응답이 없습니다."));
                            return;
                        }
                        ad = loadedAd;
                        expiresAt = Time.realtimeSinceStartupAsDouble + MaxAdAgeSeconds;
                        retryDelay = 60;
                        loadedAd.OnAdFullScreenContentClosed += () => OnMain(() => FinishAd(loadedAd, null));
                        loadedAd.OnAdFullScreenContentFailed += failure =>
                            OnMain(() => FinishAd(loadedAd, "보상형 광고 표시 실패: " + failure));
                    }));
            }
            catch (Exception error)
            {
                requestVersion++;
                loading = false;
                ScheduleRetry();
                Debug.LogWarning("보상형 광고 요청 실패: " + error.Message);
            }
        }

        void FinishAd(RewardedAd current, string failure)
        {
            if (ad != current) return;
            if (failure != null && viewing != null) viewing.Failed = true;
            DestroyAd();
            EndShowing();
            if (failure != null)
            {
                ScheduleRetry();
                Debug.LogWarning(failure);
            }
            else retryAt = 0;
            // Closing alone never invokes Viewing.Grant().
        }

        void ScheduleRetry()
        {
            retryAt = Time.realtimeSinceStartupAsDouble + retryDelay;
            retryDelay = Mathf.Min(300, retryDelay * 2);
        }

        void DestroyAd()
        {
            var old = ad;
            ad = null;
            old?.Destroy();
        }

        void OnMain(Action action)
        {
            MobileAdsEventExecutor.ExecuteInUpdate(() =>
            {
                if (this != null && !destroyed && isActiveAndEnabled) action();
            });
        }
#endif

#if UNITY_EDITOR
        void ClosePreview()
        {
            if (!showing) return;
            preview.Hide();
            EndShowing();
        }
#endif

        void OnApplicationFocus(bool focused) => applicationFocused = focused;
        void OnApplicationPause(bool paused) => applicationPaused = paused;

        void OnDisable()
        {
#if UNITY_EDITOR
            preview?.Hide();
#elif UNITY_ANDROID
            requestVersion++;
            loading = false;
            DestroyAd();
#endif
            viewing = null;
            showing = releasingInput = false;
            closedFrame = -1;
        }

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            destroyed = true;
#endif
        }
    }
}
