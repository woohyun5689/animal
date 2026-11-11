using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
#endif

namespace RailwayAnimals
{
    // Native advertising stays in presentation; it never owns simulation time or rewards.
    public sealed class AdMobBanner : MonoBehaviour
    {
        GameBootstrap host;
        AdMobConfig config;
        bool applicationFocused = true, applicationPaused;
        float heightPixels, gapPixels;
        int preparedFrame = -1;
        public float BottomInsetPixels { get; private set; }
        public float BannerHeightPixels => heightPixels;
        public bool PrivacyOptionsRequired { get; private set; }
        public bool ExternalUiOpen { get; private set; }
        // Full-screen ads share this SDK initialization and UMP consent lifecycle.
        public bool CanRequestAds
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return isActiveAndEnabled && EnabledHere && Foreground && initialized && consentAllowsAds &&
                    !consentUpdating && !consentFormPending && !host.AdvertisingOverlayOpen;
#else
                return false;
#endif
            }
        }
        public Rect ContentSafeArea
        {
            get
            {
                Rect area = Screen.safeArea;
                area.yMin = Mathf.Min(area.yMax - 1, area.yMin + BottomInsetPixels);
                return area;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        const string TestBannerId = "ca-app-pub-3940256099942544/9214589741";
        const double MinRequestIntervalSeconds = 60;
        BannerView banner;
        bool initialized, initializing, loaded, loading, shown, destroyed;
        bool consentUpdating, consentFormPending, consentAllowsAds;
        float widthPixels;
        float nativeWidthPixels, nativeHeightPixels, nextLayoutRead;
        Vector2 nativePixelsPerUnityPixel = Vector2.one;
        Vector2 nativeUnityOrigin;
        bool nativeLayoutReady, nativeLayoutErrorLogged;
        float deviceScale = 1, retryAt, consentRetryAt = float.PositiveInfinity;
        float retryDelay = 60;
        double nextRequestAt;
        Rect requestedSafeArea;
        Vector2Int requestedScreen;
#endif

        bool EnabledHere
        {
            get
            {
                if (config == null || (!config.bannerEnabled && !config.interstitialEnabled && !config.rewardedEnabled)) return false;
#if UNITY_EDITOR
                return config.previewInEditor;
#elif UNITY_ANDROID
                return true;
#else
                // An iOS app and ad unit must be supplied separately before enabling iOS ads.
                return false;
#endif
            }
        }

        bool Foreground => applicationFocused && !applicationPaused;
        // A single banner is shared by every in-app screen, including loading overlays.
        bool ScreenAllowsBanner => isActiveAndEnabled && EnabledHere && config.bannerEnabled && host != null && host.Hud != null;

        public void Initialize(GameBootstrap owner)
        {
            host = owner;
            config = Resources.Load<AdMobConfig>("AdMobConfig");
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!EnabledHere) return;
            MobileAdsEventExecutor.Initialize();
            // There is no age screen. Apply child treatment before UMP or any ad format starts.
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                AgeRestrictedTreatment = AgeRestrictedTreatment.Child,
                MaxAdContentRating = MaxAdContentRating.G
            });
            UpdateConsent();
#endif
        }

        // Driven by GameBootstrap before input and HUD layout, not by a separate simulation loop.
        public void Tick()
        {
            if (!isActiveAndEnabled || !EnabledHere || !Foreground) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!consentUpdating && !consentFormPending && !host.AdvertisingOverlayOpen && Time.unscaledTime >= consentRetryAt)
                UpdateConsent();
            // A delayed network response must not open a consent dialog in the middle of play.
            if (consentFormPending && !host.AdvertisingOverlayOpen && !host.ScreenTransitionActive &&
                (host.Hud.MenuOpen || host.Hud.GameplayMenuOpen || host.Game.Finished))
            {
                consentFormPending = false;
                ExternalUiOpen = true;
                Hide();
                host.SuspendForAdvertising();
                ConsentForm.LoadAndShowConsentFormIfRequired(error => OnMain(() => FinishConsent(error)));
            }
            if (!CanRequestAds || !ScreenAllowsBanner) return;
            if (banner != null && (requestedScreen != new Vector2Int(Screen.width, Screen.height) ||
                requestedSafeArea != Screen.safeArea))
            {
                bool widthChanged = requestedScreen.x != Screen.width ||
                    !Mathf.Approximately(requestedSafeArea.width, Screen.safeArea.width);
                requestedScreen = new Vector2Int(Screen.width, Screen.height);
                requestedSafeArea = Screen.safeArea;
                // System bars/focus can move the safe area without changing the ad width.
                // Reposition the existing banner instead of making another network request.
                Hide();
                nativeLayoutReady = false;
                nextLayoutRead = Time.unscaledTime + 0.5f;
                if (widthChanged)
                {
                    DestroyBanner();
                    retryAt = Mathf.Max(retryAt, Time.unscaledTime + 0.5f);
                }
            }
            if (loaded && !nativeLayoutReady && Time.unscaledTime >= nextLayoutRead)
            {
                nativeLayoutReady = ReadNativeLayout();
                nextLayoutRead = Time.unscaledTime + 0.5f;
                if (nativeLayoutReady)
                {
                    heightPixels = nativeHeightPixels / nativePixelsPerUnityPixel.y;
                    widthPixels = nativeWidthPixels / nativePixelsPerUnityPixel.x;
                }
            }
            if (!loading && !loaded && Time.unscaledTime >= retryAt &&
                Time.realtimeSinceStartupAsDouble >= nextRequestAt &&
                Application.internetReachability != NetworkReachability.NotReachable)
                RequestBanner();
#endif
        }

        // Called before HUD anchors and the world viewport are calculated.
        public void PrepareLayout()
        {
            // Inspector/Scene view focus should pause gameplay without removing its editor
            // layout preview. Real device ads still hide when the application loses focus.
            if ((!Application.isEditor && !Foreground) || !ScreenAllowsBanner || host.AdvertisingOverlayOpen) { Hide(); return; }
#if UNITY_EDITOR
            // The HUD displays Google's bundled sample image in this reserved space.
            // This is an offline layout preview, not an SDK load or a monetized impression.
            heightPixels = 50f * Screen.width / 360f;
            gapPixels = 12f * Screen.width / 360f;
#elif UNITY_ANDROID
            if (!loaded || banner == null || !nativeLayoutReady) { Hide(); return; }
            gapPixels = 12f * deviceScale / nativePixelsPerUnityPixel.y;
#else
            Hide(); return;
#endif
            if (heightPixels <= 0 || Screen.safeArea.height <= heightPixels + gapPixels) { Hide(); return; }
            // Don't move the animal controls underneath a finger when an ad finishes loading.
            if (BottomInsetPixels == 0 && (Input.touchCount > 0 || Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))) return;
            BottomInsetPixels = Mathf.Ceil(heightPixels + gapPixels);
            preparedFrame = Time.frameCount;
        }

        void LateUpdate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (shown || banner == null || !loaded || !nativeLayoutReady || preparedFrame != Time.frameCount ||
                BottomInsetPixels <= 0 || !Foreground || host.AdvertisingOverlayOpen || !ScreenAllowsBanner) return;
            // SetPosition uses dp relative to Android's content parent. Screen.height is
            // relative to Unity's rendering surface, which can start below a status bar
            // and use a different pixel scale. Translate both the origin and the scale.
            Rect safe = Screen.safeArea;
            if (widthPixels <= 0 || widthPixels > safe.width + 1) { Hide(); return; }
            int x = Mathf.Max(0, Mathf.FloorToInt((nativeUnityOrigin.x +
                safe.center.x * nativePixelsPerUnityPixel.x - nativeWidthPixels * 0.5f) / deviceScale));
            int y = Mathf.Max(0, Mathf.FloorToInt((nativeUnityOrigin.y +
                (Screen.height - safe.yMin) * nativePixelsPerUnityPixel.y - nativeHeightPixels) / deviceScale));
            banner.SetPosition(x, y);
            // HUD/world layout already reserved space in Update before the native view appears.
            banner.Show();
            shown = true;
#endif
        }

        public void Hide()
        {
            BottomInsetPixels = 0;
            preparedFrame = -1;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (shown && banner != null) banner.Hide();
            shown = false;
#endif
        }

        public void ShowPrivacyOptions()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!PrivacyOptionsRequired || host.AdvertisingOverlayOpen || !Foreground || host.ScreenTransitionActive) return;
            host.InterstitialAds?.InvalidateLoadedAd();
            host.RewardedAds?.InvalidateLoadedAd();
            DestroyBanner();
            ExternalUiOpen = true;
            host.SuspendForAdvertising();
            ConsentForm.ShowPrivacyOptionsForm(error => OnMain(() => FinishConsent(error)));
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        bool ReadNativeLayout()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return false;
            try
            {
                using (var geometry = new AndroidJavaClass("com.railwayanimals.presentation.RailwayBannerGeometry"))
                {
                    int[] frame = geometry.CallStatic<int[]>("read");
                    if (frame == null || frame.Length != 6 || frame[4] <= 0 || frame[5] <= 0) return false;
                    nativeUnityOrigin = new Vector2(frame[2] - frame[0], frame[3] - frame[1]);
                    nativePixelsPerUnityPixel = new Vector2((float)frame[4] / Screen.width, (float)frame[5] / Screen.height);
                }
                nativeLayoutErrorLogged = false;
                return true;
            }
            catch (AndroidJavaException error)
            {
                // Keep the ad hidden if its coordinate space cannot be measured. Never
                // fall back to coordinates that could cover the player's controls.
                if (!nativeLayoutErrorLogged) Debug.LogWarning("광고 표시 영역을 확인하지 못했습니다: " + error.Message);
                nativeLayoutErrorLogged = true;
                return false;
            }
        }

        void UpdateConsent()
        {
            host.InterstitialAds?.InvalidateLoadedAd();
            host.RewardedAds?.InvalidateLoadedAd();
            consentUpdating = true;
            consentRetryAt = float.PositiveInfinity;
            var parameters = new ConsentRequestParameters { TagForUnderAgeOfConsent = true };
            ConsentInformation.Update(parameters, error => OnMain(() =>
            {
                consentUpdating = false;
                RefreshConsentState();
                if (error != null)
                {
                    Debug.LogWarning("광고 동의 정보 확인 실패: " + error.Message);
                    consentRetryAt = Time.unscaledTime + 60;
                    InitializeIfAllowed(); // UMP may still permit ads using prior-session consent.
                    return;
                }
                consentFormPending = true;
            }));
        }

        void FinishConsent(FormError error)
        {
            ExternalUiOpen = false;
            RefreshConsentState();
            if (error != null)
            {
                Debug.LogWarning("광고 개인정보 화면 처리 실패: " + error.Message);
                consentRetryAt = Time.unscaledTime + 60;
            }
            if (!consentAllowsAds) { DestroyBanner(); return; }
            InitializeIfAllowed();
            retryAt = 0;
            // Closing an ad or consent form never resumes the simulation automatically.
        }

        void RefreshConsentState()
        {
            PrivacyOptionsRequired = ConsentInformation.PrivacyOptionsRequirementStatus ==
                PrivacyOptionsRequirementStatus.Required;
            consentAllowsAds = ConsentInformation.CanRequestAds();
        }

        void InitializeIfAllowed()
        {
            if (initialized || initializing || !consentAllowsAds) return;
            initializing = true;
            MobileAds.Initialize(status => OnMain(() =>
            {
                initializing = false;
                if (status == null)
                {
                    Debug.LogWarning("광고 SDK 초기화 실패. 광고 없이 게임을 계속합니다.");
                    consentRetryAt = Time.unscaledTime + 60;
                    return;
                }
                initialized = true;
            }));
        }

        void RequestBanner()
        {
            if (loading || loaded || !CanRequestAds || !ScreenAllowsBanner ||
                Time.unscaledTime < retryAt || Time.realtimeSinceStartupAsDouble < nextRequestAt) return;
            // Check UMP again at request time; avoid a JNI permission lookup on every frame.
            if (!ConsentInformation.CanRequestAds()) { consentAllowsAds = false; DestroyBanner(); return; }
            if (banner == null)
            {
                if (!ReadNativeLayout()) { retryAt = Time.unscaledTime + 1; return; }
                deviceScale = Mathf.Max(0.1f, MobileAds.Utils.GetDeviceScale());
                int width = Mathf.Min(MobileAds.Utils.GetDeviceSafeWidth(),
                    Mathf.FloorToInt(Screen.safeArea.width * nativePixelsPerUnityPixel.x / deviceScale));
                if (width <= 0) { retryAt = Time.unscaledTime + 1; return; }
                var size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(width);
                string unit = config.UseTestAds ? TestBannerId : config.androidBannerAdUnitId;
                if (string.IsNullOrWhiteSpace(unit)) { retryAt = float.PositiveInfinity; return; }
                var current = new BannerView(unit.Trim(), size, AdPosition.Bottom);
                banner = current;
                requestedSafeArea = Screen.safeArea;
                requestedScreen = new Vector2Int(Screen.width, Screen.height);
                // Hide BEFORE loading: Android otherwise auto-shows the native view on load,
                // ahead of the main-thread callback that makes room in the Unity canvas.
                current.Hide();
                current.OnBannerAdLoaded += () => OnMain(() =>
                {
                    if (banner != current) return;
                    // These SDK calls synchronously wait for Android's UI thread. Cache them
                    // on load instead of blocking Unity's main thread once per rendered frame.
                    nativeHeightPixels = current.GetHeightInPixels();
                    nativeWidthPixels = current.GetWidthInPixels();
                    current.Hide();
                    shown = false;
                    preparedFrame = -1;
                    nativeLayoutReady = false;
                    nextLayoutRead = 0;
                    loading = false;
                    loaded = nativeHeightPixels > 0 && nativeWidthPixels > 0;
                    retryDelay = 60;
                    if (!loaded) retryAt = Time.unscaledTime + retryDelay;
                });
                current.OnBannerAdLoadFailed += error => OnMain(() =>
                {
                    if (banner != current) return;
                    loading = false;
                    retryAt = Time.unscaledTime + retryDelay;
                    retryDelay = Mathf.Min(300, retryDelay * 2);
                    // A failed automatic refresh can leave a valid visible banner in place.
                    Debug.LogWarning("배너 광고를 불러오지 못했습니다: " + error);
                });
                current.OnAdClicked += () => OnMain(() =>
                {
                    if (banner == current) host.SuspendForAdvertising();
                });
                current.OnAdFullScreenContentOpened += () => OnMain(() =>
                {
                    if (banner != current) return;
                    ExternalUiOpen = true;
                    Hide();
                    host.SuspendForAdvertising();
                });
                current.OnAdFullScreenContentClosed += () => OnMain(() =>
                {
                    if (banner != current) return;
                    ExternalUiOpen = false;
                    host.SuspendForAdvertising();
                });
            }
            loading = true;
            // This floor survives layout/consent invalidation. SDK-managed visible-banner
            // refresh remains separate and follows the AdMob console configuration.
            nextRequestAt = Time.realtimeSinceStartupAsDouble + MinRequestIntervalSeconds;
            banner.LoadAd(new AdRequest());
        }

        void OnMain(Action action)
        {
            MobileAdsEventExecutor.ExecuteInUpdate(() =>
            {
                if (this != null && !destroyed) action();
            });
        }

        void DestroyBanner()
        {
            Hide();
            var old = banner;
            banner = null; // Invalidate late callbacks before releasing the native view.
            loaded = loading = false;
            nativeLayoutReady = false;
            heightPixels = widthPixels = nativeHeightPixels = nativeWidthPixels = 0;
            old?.Destroy();
        }
#endif

        void OnApplicationFocus(bool focused)
        {
            applicationFocused = focused;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (focused) { nativeLayoutReady = false; nextLayoutRead = 0; }
#endif
            if (!focused && !Application.isEditor) Hide();
        }

        void OnApplicationPause(bool paused)
        {
            applicationPaused = paused;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!paused) { nativeLayoutReady = false; nextLayoutRead = 0; }
#endif
            if (paused && !Application.isEditor) Hide();
        }

        void OnDisable()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            DestroyBanner();
#else
            Hide();
#endif
        }
        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            destroyed = true;
            DestroyBanner();
#endif
        }
    }
}
