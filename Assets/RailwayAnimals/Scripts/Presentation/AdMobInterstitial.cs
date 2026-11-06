using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if UNITY_EDITOR
using UnityEngine.UI;
#elif UNITY_ANDROID
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
#endif

namespace RailwayAnimals
{
    // Presentation only. Run results and rewards are committed before this is called.
    public sealed class AdMobInterstitial : MonoBehaviour
    {
        GameBootstrap host;
        AdMobConfig config;
        const int MinCompletedRounds = 2, MaxCompletedRounds = 5;
        const string IntervalSaveKey = "RailwayAnimals.AdMob.InterstitialRoundsRemaining.v1";
        // Keep ad scheduling out of Unity's shared random state used by presentation/gameplay.
        readonly System.Random intervalRandom = new System.Random();
        int roundsUntilNextAd;
        RailwaySimulation countedRun;
        bool applicationFocused = true, applicationPaused;
        bool showing, releasingInput;
        int shownFrame = -1, closedFrame = -1;
        public bool IsShowing => showing || releasingInput || Time.frameCount <= closedFrame;
        bool Foreground => applicationFocused && !applicationPaused;

#if UNITY_EDITOR
        FullscreenAdPreview preview;
#elif UNITY_ANDROID
        const string TestInterstitialId = "ca-app-pub-3940256099942544/1033173712";
        // Google ads expire after an hour. Refresh before that limit, including time in background.
        const double MaxAdAgeSeconds = 55 * 60;
        const double MinRequestIntervalSeconds = 60;
        InterstitialAd ad;
        bool loading, destroyed, opened;
        int requestVersion;
        double expiresAt, retryAt, nextRequestAt;
        float retryDelay = 60;
        RailwaySimulation preloadRun;

        bool ShouldPreload => roundsUntilNextAd <= 1 && host.HasEnteredStage && !host.Game.Finished &&
            !host.ScreenTransitionActive && !host.Hud.MenuOpen && !host.Hud.GameplayMenuOpen &&
            !host.Hud.AudioSettingsOpen && preloadRun != host.Game;
#endif

        bool EnabledHere
        {
            get
            {
                if (config == null || !config.interstitialEnabled) return false;
#if UNITY_EDITOR
                return config.previewInEditor;
#elif UNITY_ANDROID
                return true;
#else
                return false;
#endif
            }
        }

        public void Initialize(GameBootstrap owner)
        {
            host = owner;
            config = Resources.Load<AdMobConfig>("AdMobConfig");
            roundsUntilNextAd = PlayerPrefs.GetInt(IntervalSaveKey, -1);
            // Zero means an ad is due; one is valid progress within an existing interval.
            if (roundsUntilNextAd < 0 || roundsUntilNextAd > MaxCompletedRounds) ScheduleNextInterval();
        }

        public void OnRoundCompleted()
        {
            if (!isActiveAndEnabled || !EnabledHere || host == null || !host.Game.Finished || countedRun == host.Game) return;
            countedRun = host.Game;
            if (roundsUntilNextAd > 0)
            {
                roundsUntilNextAd--;
                SaveInterval();
            }
            // A missing ad stays due, but is only retried at a later natural round ending.
            if (roundsUntilNextAd == 0) TryShowAtRoundEnd();
        }

        void ScheduleNextInterval()
        {
            roundsUntilNextAd = intervalRandom.Next(MinCompletedRounds, MaxCompletedRounds + 1);
            SaveInterval();
        }

        void SaveInterval()
        {
            PlayerPrefs.SetInt(IntervalSaveKey, roundsUntilNextAd);
            PlayerPrefs.Save();
        }

        // Preload once during the round in which an ad is due, never from title/menus.
        // Failed loads wait for a later round; load callbacks never show an ad.
        public void Tick()
        {
            if (!isActiveAndEnabled || host == null) return;
            if (releasingInput && Foreground && Time.frameCount > closedFrame &&
                Input.touchCount == 0 && !Input.anyKey && !Input.GetMouseButtonUp(0))
            {
                releasingInput = false;
                closedFrame = Time.frameCount; // Also swallow this release frame.
            }
#if UNITY_EDITOR
            if (showing)
            {
                preview?.RefreshSafeArea();
                if (Foreground && Time.frameCount > shownFrame && Input.GetKeyDown(KeyCode.Escape))
                    ClosePreview();
            }
#elif UNITY_ANDROID
            if (!EnabledHere || !Foreground || host.AdvertisingOverlayOpen || !host.Ads.CanRequestAds) return;
            if (ad != null && Time.realtimeSinceStartupAsDouble >= expiresAt) DestroyAd();
            if (ShouldPreload && ad == null && !loading && Time.realtimeSinceStartupAsDouble >= retryAt &&
                Time.realtimeSinceStartupAsDouble >= nextRequestAt &&
                Application.internetReachability != NetworkReachability.NotReachable)
                RequestAd();
#endif
        }

        bool TryShowAtRoundEnd()
        {
            if (roundsUntilNextAd != 0 || !isActiveAndEnabled || !EnabledHere || !Foreground || host == null ||
                !host.Game.Finished || host.ScreenTransitionActive || host.AdvertisingOverlayOpen ||
                host.Hud.MenuOpen || host.Hud.GameplayMenuOpen || host.Hud.AudioSettingsOpen) return false;
#if UNITY_EDITOR
            if (preview == null) preview = new FullscreenAdPreview(transform, ClosePreview);
            BeginShowing();
            preview.Show();
            return true;
#elif UNITY_ANDROID
            if (!host.Ads.CanRequestAds || ad == null) return false;
            if (Time.realtimeSinceStartupAsDouble >= expiresAt || !ad.CanShowAd() ||
                !ConsentInformation.CanRequestAds())
            {
                InvalidateLoadedAd();
                return false;
            }
            var current = ad;
            BeginShowing();
            try
            {
                current.Show();
                return true;
            }
            catch (Exception error)
            {
                FinishAd(current, "전면 광고 표시 실패: " + error.Message);
                return false;
            }
#else
            return false;
#endif
        }

        void BeginShowing()
        {
            // Reserve and persist the next interval before opening native UI, so closing
            // the app from an ad cannot cause another interstitial after just one round.
            ScheduleNextInterval();
#if UNITY_ANDROID && !UNITY_EDITOR
            opened = false;
#endif
            showing = true;
            shownFrame = Time.frameCount;
            EventSystem.current?.SetSelectedGameObject(null);
            host.Ads.Hide();
            host.SuspendForAdvertising();
            // Disable result buttons and remove the banner before the native overlay opens.
            host.Hud.Render();
        }

        void EndShowing()
        {
            showing = false;
            releasingInput = true;
            closedFrame = Time.frameCount;
            EventSystem.current?.SetSelectedGameObject(null);
            host.SuspendForAdvertising();
        }

        // Privacy changes invalidate both cached ads and outstanding load callbacks.
        public void InvalidateLoadedAd()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (showing) return;
            requestVersion++;
            loading = false;
            DestroyAd();
            // Preserve retry backoff and the per-round request limit through consent changes.
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void RequestAd()
        {
            if (loading || ad != null || !ShouldPreload || !host.Ads.CanRequestAds ||
                Time.realtimeSinceStartupAsDouble < retryAt || Time.realtimeSinceStartupAsDouble < nextRequestAt) return;
            if (!ConsentInformation.CanRequestAds()) { InvalidateLoadedAd(); ScheduleRetry(); return; }
            string unit = config.UseTestAds ? TestInterstitialId : config.androidInterstitialAdUnitId;
            if (string.IsNullOrWhiteSpace(unit)) { retryAt = double.PositiveInfinity; return; }
            loading = true;
            preloadRun = host.Game;
            nextRequestAt = Time.realtimeSinceStartupAsDouble + MinRequestIntervalSeconds;
            int version = ++requestVersion;
            try
            {
                InterstitialAd.Load(unit.Trim(), new AdRequest(), (loadedAd, error) =>
                    MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        // Destroy the returned native ad even when its owner/request is obsolete.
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
                            Debug.LogWarning("전면 광고를 불러오지 못했습니다: " +
                                (error != null ? error.ToString() : "광고 응답이 없습니다."));
                            return;
                        }
                        ad = loadedAd;
                        expiresAt = Time.realtimeSinceStartupAsDouble + MaxAdAgeSeconds;
                        retryDelay = 60;
                        loadedAd.OnAdFullScreenContentOpened += () => OnMain(() =>
                        {
                            if (ad == loadedAd) opened = true;
                        });
                        loadedAd.OnAdFullScreenContentClosed += () => OnMain(() => FinishAd(loadedAd, null));
                        loadedAd.OnAdFullScreenContentFailed += failure =>
                            OnMain(() => FinishAd(loadedAd, "전면 광고 표시 실패: " + failure));
                    }));
            }
            catch (Exception error)
            {
                requestVersion++;
                loading = false;
                ScheduleRetry();
                Debug.LogWarning("전면 광고 요청 실패: " + error.Message);
            }
        }

        void FinishAd(InterstitialAd current, string failure)
        {
            if (ad != current) return;
            if (failure != null && !opened)
            {
                // An unsuccessful presentation does not consume the waiting interval.
                roundsUntilNextAd = 0;
                SaveInterval();
            }
            DestroyAd();
            EndShowing();
            if (failure != null)
            {
                ScheduleRetry();
                Debug.LogWarning(failure);
            }
            else retryAt = 0;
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

#if UNITY_EDITOR
    // Offline editor UI shared by both full-screen formats. The controllers own
    // completion events; this view does not make SDK requests or change Time.timeScale.
    sealed class FullscreenAdPreview
    {
        readonly GameObject root;
        readonly RectTransform safeArea;
        readonly Font font;
        readonly Text rewardProgress, closeCaption;

        public FullscreenAdPreview(Transform parent, Action close, bool rewarded = false)
        {
            string title = rewarded ? "보상형 광고 미리보기" : "전면 광고 미리보기";
            root = new GameObject(title, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.matchWidthOrHeight = 0;
            root.AddComponent<Image>().color = new Color(0.035f, 0.075f, 0.09f, 1);
            font = Resources.Load<Font>("Fonts/NotoSansCJKkr-Regular");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            safeArea = Rect("Safe area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var heading = Rect("Preview heading", safeArea, Vector2.up, Vector2.one, new Vector2(24, -104), new Vector2(-24, -20));
            Label(heading, title + "\nUnity 에디터 · 실제 광고가 아닙니다", 28, Color.white);
            var imageRect = Rect("Sample ad", safeArea, Vector2.zero, Vector2.one, new Vector2(24, rewarded ? 216 : 144), new Vector2(-24, -120));
            var image = imageRect.gameObject.AddComponent<Image>();
            if (!rewarded) image.sprite = Resources.Load<Sprite>("PlaceholderAds/AdImages/768x1024");
            image.preserveAspect = true;
            image.raycastTarget = false;
            if (image.sprite == null)
            {
                var fallback = Rect("Sample fallback", imageRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Label(fallback, rewarded ?
                    "보상형 광고 미리보기\n\n코인 · 목재 · 광석 보상 +50%\n\n3초 동안 시청을 완료하면\n추가 보상이 저장됩니다." :
                    "테스트 전면 광고\n\n한 판이 종료되었습니다.\n광고를 닫으면 결과 화면으로 돌아갑니다.", 30, Color.black);
            }
            if (rewarded)
            {
                var progress = Rect("Reward progress", safeArea, Vector2.zero, Vector2.right,
                    new Vector2(24, 128), new Vector2(-24, 204));
                rewardProgress = Label(progress, "", 26, Color.white);
            }
            var buttonRect = Rect("Close preview", safeArea, Vector2.zero, Vector2.right, new Vector2(32, 28), new Vector2(-32, 116));
            var buttonImage = buttonRect.gameObject.AddComponent<Image>();
            buttonImage.color = new Color(0.16f, 0.43f, 0.39f, 1);
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => close());
            var caption = Rect("Close caption", buttonRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            closeCaption = Label(caption, "광고 닫기 · 결과 보기", 32, Color.white);
            root.SetActive(false);
        }

        public void Show() { RefreshSafeArea(); root.SetActive(true); }
        public void Hide() => root.SetActive(false);

        public void SetRewardProgress(float remaining, bool earned)
        {
            if (rewardProgress == null) return;
            rewardProgress.text = earned ? "시청 완료 · 추가 보상을 저장했어요" :
                $"미리보기 완료까지 {Mathf.CeilToInt(remaining)}초\n지금 닫으면 추가 보상은 지급되지 않습니다";
            closeCaption.text = earned ? "광고 닫기 · 결과 보기" : "닫기 · 추가 보상 없음";
        }

        public void RefreshSafeArea()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var area = Screen.safeArea;
            safeArea.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
            return rect;
        }

        Text Label(RectTransform parent, string value, int size, Color color)
        {
            var text = parent.gameObject.AddComponent<Text>();
            text.font = font; text.fontSize = size; text.color = color;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(16, size - 6);
            text.resizeTextMaxSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = value; text.raycastTarget = false;
            return text;
        }
    }
#endif
}
