using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // Screen-transition presentation only. Progress is supplied by completed
    // preparation steps; the walkers never use or advance simulation animals.
    public sealed class LoadingScreenView : MonoBehaviour
    {
        const float MinimumVisibleSeconds = 1.4f;
        const float CoverSeconds = 0.42f;
        const float CompleteHoldSeconds = 0.16f;
        const float RevealSeconds = 0.4f;
        const float BarWidth = 548f;
        const float BodyScale = 106f;
        static readonly string[] LoadingCaptions = { "불러오는 중", "불러오는 중.", "불러오는 중..", "불러오는 중..." };
        GameBootstrap host;
        readonly Image[] walkers = new Image[3];
        readonly Sprite[,] walkFrames = new Sprite[3, AnimalAnimationArt.WalkFrameCount];
        readonly Image[] footShadows = new Image[3];
        RectTransform safe, content, fillClip, gleam, leadingLight;
        CanvasGroup visibility;
        RawImage background;
        TitleAtmosphereView atmosphere;
        Text heading, loadingLabel;
        float elapsed, progress, targetProgress, coverElapsed, completeElapsed, revealElapsed;
        float titleTimeOffset = -1f;
        bool revealing, applicationPaused;

        public bool CoverComplete => coverElapsed >= CoverSeconds;
        public bool ReadyToReveal => CoverComplete && elapsed >= MinimumVisibleSeconds && completeElapsed >= CompleteHoldSeconds;
        public bool RevealComplete => revealing && revealElapsed >= RevealSeconds;

        public void Initialize(GameBootstrap owner, Font font, NightHudTheme theme)
        {
            host = owner;
            Stretch((RectTransform)transform);
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 300;
            gameObject.AddComponent<GraphicRaycaster>();
            visibility = gameObject.AddComponent<CanvasGroup>();
            var blocker = gameObject.AddComponent<Image>();
            blocker.color = NightHudTheme.Backdrop;
            blocker.raycastTarget = true;

            background = MakeRect("Quiet starlight background", transform).gameObject.AddComponent<RawImage>();
            Stretch(background.rectTransform);
            background.texture = Resources.Load<Texture2D>("Art/Title-Starlight-Background-v1");
            background.color = new Color(0.30f, 0.39f, 0.40f, 1f);
            background.enabled = background.texture != null;
            background.raycastTarget = false;
            atmosphere = TitleAtmosphereView.Create(transform);

            safe = MakeRect("Loading safe area", transform);
            content = MakeRect("Walking crew and loading bar", safe);
            Place(content, Vector2.zero, new Vector2(640, 480));
            heading = Label("Destination", content, font, 34, new Vector2(0, 202), new Vector2(620, 56), true);
            var company = Label("Journey message", content, font, 23, new Vector2(0, 151), new Vector2(620, 40));
            company.text = "동물 친구들과 함께 가요";
            company.color = NightHudTheme.Muted;

            // Small sleepers make the progress bar read as a little railway.
            for (int i = 0; i < 17; i++)
            {
                var sleeper = Surface("Rail sleeper " + i, content, theme, new Color(0.39f, 0.31f, 0.20f, 1f));
                Place(sleeper.rectTransform, new Vector2(-256 + i * 32, -19), new Vector2(12, 45));
            }
            var rim = Surface("Brass loading rail", content, theme, NightHudTheme.Brass);
            Place(rim.rectTransform, new Vector2(0, -14), new Vector2(568, 32));
            var track = Surface("Empty loading track", content, theme, NightHudTheme.Backdrop);
            Place(track.rectTransform, new Vector2(0, -14), new Vector2(560, 24));
            fillClip = MakeRect("Completed work clip", content);
            Place(fillClip, new Vector2(-BarWidth * 0.5f, -14), new Vector2(0, 16));
            fillClip.pivot = new Vector2(0, 0.5f);
            fillClip.gameObject.AddComponent<RectMask2D>();
            var fill = Surface("Mint progress", fillClip, theme, NightHudTheme.Mint);
            fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = new Vector2(0, 0.5f);
            fill.rectTransform.pivot = new Vector2(0, 0.5f);
            fill.rectTransform.anchoredPosition = Vector2.zero;
            fill.rectTransform.sizeDelta = new Vector2(BarWidth, 16);
            gleam = Surface("Moving rail gleam", fillClip, theme, new Color(1f, 0.91f, 0.68f, 0.75f)).rectTransform;
            Place(gleam, Vector2.zero, new Vector2(38, 16));
            gleam.anchorMin = gleam.anchorMax = new Vector2(0, 0.5f);
            leadingLight = Surface("Leading gold light", content, theme, NightHudTheme.Amber).rectTransform;
            Place(leadingLight, new Vector2(-BarWidth * 0.5f, -14), new Vector2(10, 16));

            // Sprite pivots contain the measured foot anchor. Preserve it on UI
            // Images as well, so differently cropped poses do not slide or jump.
            for (int i = 0; i < walkers.Length; i++)
            {
                footShadows[i] = Surface("Foot shadow " + i, content, theme, new Color(0.02f, 0.04f, 0.04f, 0.48f));
                Place(footShadows[i].rectTransform, Vector2.zero, new Vector2(66, 7));
                walkers[i] = MakeRect("Walking " + WorkshopProgress.AnimalName(i), content).gameObject.AddComponent<Image>();
                walkers[i].raycastTarget = false;
                walkers[i].rectTransform.anchorMin = walkers[i].rectTransform.anchorMax = Vector2.one * 0.5f;
                for (int frame = 0; frame < AnimalAnimationArt.WalkFrameCount; frame++)
                    walkFrames[i, frame] = AnimalAnimationArt.Get(i, AnimalMotion.Walk, frame);
            }
            loadingLabel = Label("Loading status", content, font, 25, new Vector2(0, -85), new Vector2(620, 42));
            loadingLabel.color = NightHudTheme.Cream;
            var note = Label("Loading hint", content, font, 20, new Vector2(0, -128), new Vector2(620, 36));
            note.text = "잠시만 기다려 주세요";
            note.color = NightHudTheme.Muted;
            gameObject.SetActive(false);
        }

        public void Show(string destination, float titleTime = -1f)
        {
            elapsed = progress = targetProgress = coverElapsed = completeElapsed = revealElapsed = 0;
            titleTimeOffset = titleTime;
            revealing = false;
            heading.text = destination;
            // The outgoing screen stays alive underneath until this overlay is
            // fully opaque. Its input is blocked from the very first frame.
            visibility.alpha = 0;
            visibility.blocksRaycasts = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Layout();
            Animate();
        }

        public void SetProgress(float value) => targetProgress = Mathf.Max(targetProgress, Mathf.Clamp01(value));
        public void Reveal() { revealing = true; revealElapsed = 0; }
        public void Hide() => gameObject.SetActive(false);

        void Update()
        {
            if (applicationPaused || !Application.isFocused || host.AdvertisingOverlayOpen) return;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            elapsed += delta;
            coverElapsed = Mathf.Min(CoverSeconds, coverElapsed + delta);
            progress = Mathf.MoveTowards(progress, targetProgress, delta / 1.05f);
            completeElapsed = progress >= 1f ? completeElapsed + delta : 0;
            if (revealing)
            {
                revealElapsed = Mathf.Min(RevealSeconds, revealElapsed + delta);
                visibility.alpha = 1 - Mathf.SmoothStep(0, 1, revealElapsed / RevealSeconds);
            }
            else visibility.alpha = Mathf.SmoothStep(0, 1, coverElapsed / CoverSeconds);
        }

        void LateUpdate() { Layout(); Animate(); }

        void Layout()
        {
            if (safe == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = host.ContentSafeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            float scale = Mathf.Max(0.01f, Mathf.Min(safe.rect.width / 720f, safe.rect.height / 640f));
            content.localScale = new Vector3(scale, scale, 1);
            if (background.texture != null)
            {
                float viewAspect = (float)Screen.width / Screen.height;
                float artAspect = (float)background.texture.width / background.texture.height;
                float width = Mathf.Min(1, viewAspect / artAspect);
                float height = Mathf.Min(1, artAspect / viewAspect);
                // Continue the title's exact crop and motion phase while its
                // logo fades away; the bridge must not jump to a different zoom.
                background.uvRect = titleTimeOffset >= 0 ?
                    TitleScreenView.CalculateBackgroundUv(titleTimeOffset + elapsed, viewAspect, artAspect) :
                    new Rect((1 - width) * 0.5f, (1 - height) * 0.5f, width, height);
            }
        }

        void Animate()
        {
            if (fillClip == null) return;
            fillClip.sizeDelta = new Vector2(BarWidth * progress, 16);
            gleam.anchoredPosition = new Vector2(Mathf.Repeat(elapsed * 180, BarWidth + 80) - 40, 0);
            leadingLight.gameObject.SetActive(progress > 0.015f);
            leadingLight.anchoredPosition = new Vector2(-BarWidth * 0.5f + BarWidth * progress - 5, -14);
            for (int i = 0; i < walkers.Length; i++)
            {
                int frame = Mathf.FloorToInt(elapsed * 8 + i * 1.3f) % AnimalAnimationArt.WalkFrameCount;
                Sprite sprite = walkFrames[i, frame];
                bool fallback = sprite == null;
                if (fallback) sprite = GameArt.Animal(i);
                walkers[i].enabled = sprite != null;
                if (sprite == null) continue;
                walkers[i].sprite = sprite;
                var rect = walkers[i].rectTransform;
                rect.pivot = fallback ? new Vector2(0.5f, 0) : new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
                rect.sizeDelta = fallback ? new Vector2(96 * sprite.rect.width / sprite.rect.height, 96) :
                    sprite.rect.size / sprite.pixelsPerUnit * BodyScale;
                float x = Mathf.Lerp(-210, -50, Mathf.SmoothStep(0, 1, progress)) + i * 118;
                rect.anchoredPosition = new Vector2(x, 3);
                footShadows[i].rectTransform.anchoredPosition = new Vector2(x, 2);
            }
            int dots = Mathf.FloorToInt(elapsed * 2.8f) % 4;
            loadingLabel.text = progress >= 1 ? "준비가 끝났어요" : LoadingCaptions[dots];
            atmosphere.Render(Mathf.Max(0, titleTimeOffset) + elapsed, background.uvRect);
        }

        void OnApplicationPause(bool paused) { applicationPaused = paused; }

        static Text Label(string name, Transform parent, Font font, int size, Vector2 position, Vector2 bounds, bool bold = false)
        {
            var label = MakeRect(name, parent).gameObject.AddComponent<Text>();
            NightHudTheme.StyleText(label, font, size, TextAnchor.MiddleCenter, bold);
            Place(label.rectTransform, position, bounds);
            return label;
        }

        static Image Surface(string name, Transform parent, NightHudTheme theme, Color color)
        {
            var image = MakeRect(name, parent).gameObject.AddComponent<Image>();
            theme.Surface(image);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
