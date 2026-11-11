using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RailwayAnimals
{
    public sealed class GameHud : MonoBehaviour
    {
        GameBootstrap host;
        Font font;
        NightHudTheme theme;
        StageSelectionView stageSelection;
        WorkshopView workshop;
        TitleScreenView titleScreen;
        LoadingScreenView loadingScreen;
        SoundSettingsView soundSettings;
        public bool AudioSettingsOpen => soundSettings != null && soundSettings.gameObject.activeSelf;
        DepartureCountdown countdown;
        TouchImpactView touchEffects;
        MenuAtmosphereView resultAtmosphere, resultFrame;
        bool mapFromWorkshop;
        public bool StageSelectionOpen => stageSelection != null && stageSelection.gameObject.activeSelf;
        public bool WorkshopOpen => workshop != null && workshop.gameObject.activeSelf;
        public bool TitleScreenOpen => titleScreen != null && titleScreen.gameObject.activeSelf;
        public bool MenuOpen => TitleScreenOpen || StageSelectionOpen || WorkshopOpen;
        public bool GameplayMenuOpen => gameplayMenu != null && gameplayMenu.activeSelf;
        RectTransform safeRoot;
        RectTransform bannerSlot;
        Image editorBannerPreview;
        CanvasGroup gameplayInteraction;
        Rect lastSafeArea;
        Text woodStock, oreStock, railStock, phase, warning, planInfo, toast, resumeLabel, planLabel;
        Text resultTitle, resultBody, resultRewards, resultRecords, gameTitle, restartLabel, resultWorkshopCaption;
        Text resultBonusDetails, resultBonusCaption;
        Button resultBonusAdButton;
        Image resultBonusSurface;
        RectTransform resultRewardRect;
        JourneyArrivalView arrivalView;
        int arrivalStage;
        GameObject resultRewardPanel;
        const float ResultRewardHeight = 132;
        const float ResultAdBonusHeight = 188;
        Text tutorialText;
        GameObject tutorialPanel;
        Button nextStageButton, planButton, pauseMenuButton, resumeButton;
        Button undoPlanButton, cancelPlanButton;
        Button tutorialFocusButton;
        RectTransform resultCard;
        Text fastTrainLabel;
        Button fastTrainButton;
        Image warningBackground;
        Image warningTrim, resumeSurface, planSurface;
        Sprite pauseMenuSprite;
        Image fastTrainSurface, restartSurface, resultWorkshopSurface;
        GameObject planningBar, resultPanel, gameplayMenu, toastPanel;
        readonly List<Text> animalNames = new List<Text>();
        readonly List<Text> animalStates = new List<Text>();
        readonly List<Image> cards = new List<Image>();
        readonly List<Button> crewButtons = new List<Button>();
        readonly List<Image> workFills = new List<Image>();
        readonly List<Image> selectionGlows = new List<Image>();
        readonly Dictionary<Image, Image> trims = new Dictionary<Image, Image>();
        float toastUntil;
        const float ReferenceWidth = 720f;
        const float HeaderHeight = 104f;
        const float BottomHeight = 112f;
        const float TutorialHeight = 128f, PlanningHeight = 104f, WarningHeight = 44f;
        static readonly Color Dark = NightHudTheme.Backdrop;
        static readonly Color Cream = NightHudTheme.Cream;
        static readonly Color Muted = NightHudTheme.Muted;
        static readonly Color Gold = NightHudTheme.Amber;

        public void Initialize(GameBootstrap owner)
        {
            host = owner;
            theme = new NightHudTheme();
            font = Resources.Load<Font>("Fonts/NotoSansCJKkr-Regular");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, 1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
            {
                var events = new GameObject("Event System", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }
            safeRoot = Rect("Safe area", transform);
            gameplayInteraction = safeRoot.gameObject.AddComponent<CanvasGroup>();
            Stretch(safeRoot);
            BuildHeader(); BuildBottom(); BuildPlanning(); BuildMessages(); BuildTutorial(); BuildGameplayMenu(); BuildResults();
            BuildBannerSlot();
            countdown = new DepartureCountdown(safeRoot, font);
            stageSelection = Rect("Stage selection screen", transform).gameObject.AddComponent<StageSelectionView>();
            stageSelection.Initialize(host, font, theme);
            stageSelection.Hide();
            titleScreen = Rect("Title screen", transform).gameObject.AddComponent<TitleScreenView>();
            titleScreen.Initialize(host, font, ContinueFromTitle);
            touchEffects = TouchImpactView.Create(transform, host);
            touchEffects.SetEffectsEnabled(true);
            loadingScreen = Rect("Screen transition", transform).gameObject.AddComponent<LoadingScreenView>();
            loadingScreen.Initialize(host, font, theme);
            soundSettings = Rect("Sound settings", transform).gameObject.AddComponent<SoundSettingsView>();
            soundSettings.Initialize(host, font, theme);
            safeRoot.gameObject.SetActive(false);
            RefreshSafeArea();
            // Populate the header immediately, including while waiting for departure.
            Render();
        }

        void Start()
        {
            // WorkshopSkin overrides sprite geometry. Create it in the player loop,
            // after the scene-loading Awake chain has finished.
            workshop = Rect("Workshop lobby", transform).gameObject.AddComponent<WorkshopView>();
            workshop.Initialize(host, font, theme);
            workshop.Hide();
        }

        RectTransform Rect(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj.GetComponent<RectTransform>();
        }

        void BuildBannerSlot()
        {
            var backing = Box("Bottom banner space", transform, NightHudTheme.Backdrop);
            backing.raycastTarget = true;
            bannerSlot = backing.rectTransform;
            // Above menu backgrounds (100), touch effects (200) and loading (300).
            // A separate raycaster also keeps title/menu input out of the banner band.
            var canvas = bannerSlot.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 400;
            bannerSlot.gameObject.AddComponent<GraphicRaycaster>();
#if UNITY_EDITOR
            // Use the SDK's editor-only sample creative inside our HUD canvas. Google's
            // independent mock canvas can be covered by this game's sortingOrder=100 HUD.
            // Rendering the image here also keeps its size tied to our reserved safe area.
            editorBannerPreview = Box("AdMob editor sample banner", bannerSlot, Color.white);
            editorBannerPreview.sprite = Resources.Load<Sprite>("PlaceholderAds/AdImages/320x50");
            editorBannerPreview.preserveAspect = true;
            editorBannerPreview.raycastTarget = false;
            Stretch(editorBannerPreview.rectTransform);
            if (editorBannerPreview.sprite == null)
            {
                var fallback = Label("Editor sample fallback", editorBannerPreview.transform, 24,
                    new Color(0.15f, 0.18f, 0.22f), TextAnchor.MiddleCenter);
                Stretch(fallback.rectTransform);
                fallback.text = "AdMob 테스트 배너 · 에디터 미리보기";
                fallback.raycastTarget = false;
            }
#endif
            bannerSlot.gameObject.SetActive(false);
        }

        void LayoutBannerSlot()
        {
            float inset = host.Ads != null ? host.Ads.BottomInsetPixels : 0;
            bannerSlot.gameObject.SetActive(inset > 0);
            if (inset <= 0 || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            bannerSlot.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            bannerSlot.anchorMax = new Vector2(safe.xMax / Screen.width, (safe.yMin + inset) / Screen.height);
            bannerSlot.offsetMin = bannerSlot.offsetMax = Vector2.zero;
            if (editorBannerPreview != null)
            {
                var preview = editorBannerPreview.rectTransform;
                preview.anchorMin = Vector2.zero;
                preview.anchorMax = new Vector2(1, Mathf.Clamp01(host.Ads.BannerHeightPixels / inset));
                preview.offsetMin = preview.offsetMax = Vector2.zero;
            }
        }
        void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }
        void Position(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 offset, Vector2 size)
        { r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = offset; r.sizeDelta = size; }
        Image Box(string name, Transform parent, Color color)
        { var r = Rect(name, parent); var image = r.gameObject.AddComponent<Image>(); image.color = color; return image; }
        Image FramedBox(string name, Transform parent, HudSurface role, Color? accent = null)
        {
            var image = Box(name, parent, Color.white);
            theme.PaintSurface(image, role);
            trims.Add(image, theme.Border(image, accent ?? Color.clear));
            return image;
        }
        Image Icon(string name, Transform parent, Sprite sprite, Vector2 offset, Vector2 size)
        {
            var image = Box(name, parent, Color.white);
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            image.enabled = sprite != null;
            Position(image.rectTransform, new Vector2(0, 1), new Vector2(0, 1), offset, size);
            return image;
        }
        Sprite ItemIcon(Item item)
        {
            return item == Item.Wood ? GameArt.Get(GameSprite.Logs) : item == Item.Ore ? GameArt.Get(GameSprite.Ore) : item == Item.Rail ? theme.Rail : null;
        }
        static string CardState(AnimalAgent animal, GamePhase phase)
        {
            if (phase == GamePhase.Ready)
            {
                switch (animal.Order)
                {
                    case OrderKind.Gather: return "채집 예약";
                    case OrderKind.Build: return "시공 예약";
                    case OrderKind.Move: return "이동 예약";
                    case OrderKind.Deposit: return "반납 예약";
                }
            }
            // Keep the portrait-side label readable with either three or four cards.
            switch (animal.State)
            {
                case WorkState.Depositing: return "반납 이동";
                case WorkState.Fetching: return "레일 수령";
                case WorkState.WaitingResource: return "자리 대기";
                case WorkState.WaitingBuild: return "순서 대기";
                case WorkState.WaitingPlan: return "계획 대기";
                case WorkState.StationBound: return "역 이동";
                case WorkState.AtStation: return "집결 완료";
                default: return Labels.State(animal.State);
            }
        }
        Image ProgressBar(Transform parent, float top, float height, float inset)
        {
            var track = Box("Progress track", parent, NightHudTheme.Backdrop);
            theme.Surface(track); track.raycastTarget = false;
            HeaderRect(track.rectTransform, 0, 1, top, height, inset);
            var fill = Box("Progress fill", track.transform, NightHudTheme.Mint);
            fill.sprite = theme.Fill; fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0;
            fill.fillAmount = 0; fill.raycastTarget = false;
            Stretch(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(2, 2);
            fill.rectTransform.offsetMax = new Vector2(-2, -2);
            return fill;
        }
        Text Label(string name, Transform parent, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var r = Rect(name, parent);
            var text = r.gameObject.AddComponent<Text>();
            NightHudTheme.StyleText(text, font, size, alignment, size >= 28);
            text.color = color; text.supportRichText = true;
            return text;
        }
        Text PlaceLabel(string name, Transform parent, string value, int size, Vector2 offset, Vector2 dimensions, Color color)
        {
            var text = Label(name, parent, size, color);
            Position(text.rectTransform, new Vector2(0, 1), new Vector2(0, 1), offset, dimensions);
            text.text = value; return text;
        }
        Button Button(string name, Transform parent, string value, UnityEngine.Events.UnityAction action, HudSurface role, out Text caption)
        {
            Image box = FramedBox(name, parent, role);
            var button = box.gameObject.AddComponent<Button>(); button.targetGraphic = box;
            // Space is a gameplay shortcut and also the project's Submit key.
            // Do not leave a clicked button selected for a second Submit action.
            NightHudTheme.StyleButton(button);
            button.onClick.AddListener(() => { action(); host.PlayUiClick(); });
            caption = Label("Caption", box.transform, 24, Cream, TextAnchor.MiddleCenter); Stretch(caption.rectTransform); caption.text = value;
            caption.rectTransform.offsetMin = new Vector2(12, 8);
            caption.rectTransform.offsetMax = new Vector2(-12, -8);
            FitHeaderText(caption, 18, 24);
            caption.fontStyle = FontStyle.Bold;
            theme.ButtonFace(box, caption, role);
            return button;
        }

        void BuildHeader()
        {
            var r = Rect("Compact gameplay header", safeRoot);
            HeaderRect(r, 0, 1, 0, HeaderHeight, 0);
            var stocks = Rect("Resource stocks", r);
            HeaderRect(stocks, 0, 1, 0, HeaderHeight, 0);
            stocks.offsetMax = new Vector2(-104, stocks.offsetMax.y);
            woodStock = StockCard(stocks, "Wood stock", 0, Item.Wood);
            oreStock = StockCard(stocks, "Ore stock", 1, Item.Ore);
            railStock = StockCard(stocks, "Rail stock", 2, Item.Rail);

            var surface = Box("Pause and gameplay menu", r, Color.white);
            Position(surface.rectTransform, Vector2.one, Vector2.one, new Vector2(-8, -8), new Vector2(88, 88));
            var texture = Resources.Load<Texture2D>("Art/PauseMenu-Button-v1");
            if (texture != null)
            {
                pauseMenuSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
                pauseMenuSprite.name = "Pause menu button";
                surface.sprite = pauseMenuSprite;
                surface.preserveAspect = true;
            }
            else
            {
                theme.PaintSurface(surface, HudSurface.Card);
                var fallback = Label("Menu fallback", surface.transform, 22, Cream, TextAnchor.MiddleCenter);
                Stretch(fallback.rectTransform); fallback.text = "메뉴";
            }
            pauseMenuButton = surface.gameObject.AddComponent<Button>();
            pauseMenuButton.targetGraphic = surface;
            NightHudTheme.StyleButton(pauseMenuButton);
            pauseMenuButton.onClick.AddListener(() => { host.ShowGameplayMenu(); host.PlayUiClick(); });
        }

        void HeaderRect(RectTransform r, float left, float right, float top, float height, float inset)
        {
            r.anchorMin = new Vector2(left, 1);
            r.anchorMax = new Vector2(right, 1);
            r.pivot = new Vector2(0.5f, 1);
            r.offsetMin = new Vector2(inset, -top - height);
            r.offsetMax = new Vector2(-inset, -top);
        }

        void FitHeaderText(Text text, int minSize, int maxSize)
        {
            // Fixed-height Text with Truncate can omit a whole line when font metrics
            // exceed the box. Keep a single, fitted line in the available header width.
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minSize;
            text.resizeTextMaxSize = maxSize;
            text.alignByGeometry = true;
        }

        Text StockCard(RectTransform header, string name, int index, Item item)
        {
            var card = FramedBox(name, header, HudSurface.Card);
            HeaderRect(card.rectTransform, index / 3f, (index + 1) / 3f, 8, 88, 6);
            card.raycastTarget = false;
            Icon("Resource icon", card.transform, ItemIcon(item), new Vector2(8, -24), new Vector2(40, 40));
            var text = Label("Value", card.transform, 26, Cream, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(50, 0);
            text.rectTransform.offsetMax = new Vector2(-8, 0);
            FitHeaderText(text, 17, 26);
            text.text = "0";
            return text;
        }

        void BuildBottom()
        {
            var r = Rect("Compact crew dock", safeRoot);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.right; r.pivot = new Vector2(0.5f, 0); r.sizeDelta = new Vector2(0, BottomHeight); r.anchoredPosition = Vector2.zero;
            var crewRoot = Rect("Crew cards", r);
            HeaderRect(crewRoot, 0, 0.75f, 8, 96, 4);
            int count = host.Game.Animals.Count;
            float portraitSize = count > 3 ? 40 : 56;
            float textInset = count > 3 ? 56 : 76;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var cardButton = Button("Crew " + i, crewRoot, "", () => host.SelectOne(index), HudSurface.Card, out var blank);
                crewButtons.Add(cardButton);
                blank.gameObject.SetActive(false);
                var card = cardButton.GetComponent<Image>(); cards.Add(card);
                var glowColor = NightHudTheme.Mint; glowColor.a = 0.22f;
                var glow = theme.Border(card, glowColor, 3);
                glow.gameObject.SetActive(false); selectionGlows.Add(glow);
                var cr = card.rectTransform; cr.anchorMin = new Vector2((float)i / count, 0); cr.anchorMax = new Vector2((float)(i + 1) / count, 1); cr.offsetMin = new Vector2(4, 0); cr.offsetMax = new Vector2(-4, 0);
                var avatar = Box("Portrait", cr, host.Game.Animals[i].Definition.color);
                Position(avatar.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -12), new Vector2(portraitSize, portraitSize)); avatar.raycastTarget = false;
                var portrait = GameArt.Animal(i);
                if (portrait != null)
                {
                    avatar.sprite = portrait;
                    avatar.color = Color.white;
                    avatar.preserveAspect = true;
                }
                else
                {
                    var initial = Label("Portrait initial", avatar.transform, 24, Dark, TextAnchor.MiddleCenter);
                    Stretch(initial.rectTransform); initial.text = host.Game.Animals[i].Definition.displayName.Substring(0, 1);
                }
                var name = Label("Name", cr, 23, Cream);
                name.fontStyle = FontStyle.Bold;
                HeaderRect(name.rectTransform, 0, 1, 10, 30, 8);
                name.rectTransform.offsetMin = new Vector2(textInset, name.rectTransform.offsetMin.y);
                FitHeaderText(name, 16, 23); animalNames.Add(name);
                var state = Label("State", cr, 20, NightHudTheme.Mint);
                HeaderRect(state.rectTransform, 0, 1, 42, 28, 8);
                state.rectTransform.offsetMin = new Vector2(textInset, state.rectTransform.offsetMin.y);
                FitHeaderText(state, 14, 20); animalStates.Add(state);
                workFills.Add(ProgressBar(cr, 84, 8, 10));
            }
            planButton = Button("Plan rails", r, "레일 계획", host.TogglePlanning, HudSurface.Card, out planLabel);
            planSurface = planButton.GetComponent<Image>();
            HeaderRect(planButton.GetComponent<RectTransform>(), 0.75f, 1, 8, 96, 6);
            fastTrainButton = Button("Train speed", r, "기차 5배속", host.ToggleTrainSpeed, HudSurface.Card, out fastTrainLabel);
            fastTrainSurface = fastTrainButton.GetComponent<Image>();
            HeaderRect(fastTrainButton.GetComponent<RectTransform>(), 0.75f, 1, 8, 96, 6);
            FitHeaderText(fastTrainLabel, 16, 23);
            fastTrainButton.gameObject.SetActive(false);
        }

        void BuildPlanning()
        {
            var panel = FramedBox("Planning toolbar", safeRoot, HudSurface.Panel);
            HeaderRect(panel.rectTransform, 0, 1, HeaderHeight + 8, PlanningHeight, 8);
            planningBar = panel.gameObject;
            planInfo = Label("Plan summary", panel.transform, 20, Cream, TextAnchor.MiddleCenter);
            HeaderRect(planInfo.rectTransform, 0, 0.56f, 8, 88, 12);
            FitHeaderText(planInfo, 17, 20);
            undoPlanButton = Button("Undo", panel.transform, "한 칸\n취소", () => host.CancelPlan(false), HudSurface.Card, out _);
            HeaderRect(undoPlanButton.GetComponent<RectTransform>(), 0.56f, 0.78f, 8, 88, 6);
            cancelPlanButton = Button("Cancel all", panel.transform, "전체\n취소", () => host.CancelPlan(true), HudSurface.Card, out var cancelCaption);
            cancelCaption.color = NightHudTheme.Danger;
            HeaderRect(cancelPlanButton.GetComponent<RectTransform>(), 0.78f, 1, 8, 88, 6);
        }

        void BuildMessages()
        {
            warningBackground = FramedBox("Train warning", safeRoot, HudSurface.Panel, Gold);
            warningTrim = trims[warningBackground];
            HeaderRect(warningBackground.rectTransform, 0, 1, HeaderHeight + 8, WarningHeight, 8);
            warningBackground.raycastTarget = false;
            warning = Label("Warning text", warningBackground.transform, 21, Cream, TextAnchor.MiddleCenter); Stretch(warning.rectTransform);
            FitHeaderText(warning, 18, 21);
            var messagePanel = FramedBox("Command toast", safeRoot, HudSurface.Panel);
            toastPanel = messagePanel.gameObject;
            var toastRect = messagePanel.rectTransform;
            toastRect.anchorMin = Vector2.zero; toastRect.anchorMax = Vector2.right;
            toastRect.offsetMin = new Vector2(12, BottomHeight + 12);
            toastRect.offsetMax = new Vector2(-12, BottomHeight + 74);
            messagePanel.raycastTarget = false;
            toast = Label("Message", messagePanel.transform, 21, Cream, TextAnchor.MiddleCenter); Stretch(toast.rectTransform);
            toast.rectTransform.offsetMin = new Vector2(10, 4); toast.rectTransform.offsetMax = new Vector2(-10, -4);
            FitHeaderText(toast, 17, 21);
            toastPanel.SetActive(false);
        }

        void BuildTutorial()
        {
            var panel = FramedBox("Tutorial guide", safeRoot, HudSurface.Panel);
            tutorialPanel = panel.gameObject;
            HeaderRect(panel.rectTransform, 0, 1, HeaderHeight + 8, TutorialHeight, 8);
            tutorialText = Label("Tutorial instruction", panel.transform, 21, Cream);
            HeaderRect(tutorialText.rectTransform, 0, 0.82f, 8, 112, 12);
            FitHeaderText(tutorialText, 15, 21);
            tutorialFocusButton = Button("Tutorial target", panel.transform, "목표\n보기", host.FocusTutorialTarget, HudSurface.Selected, out _);
            HeaderRect(tutorialFocusButton.GetComponent<RectTransform>(), 0.82f, 1, 20, 88, 8);
            tutorialPanel.SetActive(false);
        }

        void BuildGameplayMenu()
        {
            var veil = Box("Pause menu overlay", safeRoot, NightHudTheme.Veil);
            Stretch(veil.rectTransform);
            gameplayMenu = veil.gameObject;
            MenuAtmosphereView.Create(veil.transform, MenuAtmosphere.Pause);
            var card = FramedBox("Gameplay menu card", veil.transform, HudSurface.Panel);
            CenterCard(card.rectTransform, 456);
            card.rectTransform.offsetMin = new Vector2(64, -228);
            card.rectTransform.offsetMax = new Vector2(-64, 228);
            MenuRevealView.Attach(card.gameObject);
            MenuAtmosphereView.Create(card.transform, MenuAtmosphere.Frame, NightHudTheme.Mint);
            gameTitle = Label("Pause menu title", card.transform, 32, Cream, TextAnchor.MiddleCenter);
            HeaderRect(gameTitle.rectTransform, 0, 1, 24, 44, 104);
            FitHeaderText(gameTitle, 24, 32);
            phase = Label("Stage and elapsed time", card.transform, 20, Muted, TextAnchor.MiddleCenter);
            HeaderRect(phase.rectTransform, 0, 1, 76, 28, 28);
            FitHeaderText(phase, 16, 20);
            var soundButton = Button("Sound settings", card.transform, "소리", ShowSoundSettings, HudSurface.Card, out _);
            Position(soundButton.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -12), new Vector2(88, 88));
            var close = Button("Close gameplay menu", card.transform, "", host.DismissGameplayMenu, HudSurface.Card, out var closeCaption);
            closeCaption.gameObject.SetActive(false);
            Position(close.GetComponent<RectTransform>(), Vector2.one, Vector2.one, new Vector2(-12, -12), new Vector2(88, 88));
            // Match the workshop close control without relying on a font glyph.
            for (int i = 0; i < 2; i++)
            {
                var stroke = Box("Close icon stroke " + i, close.transform, Cream);
                Position(stroke.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f,
                    Vector2.zero, new Vector2(44, 5));
                stroke.rectTransform.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45 : -45);
                stroke.raycastTarget = false;
            }
            resumeButton = Button("Continue gameplay", card.transform, "계속하기", host.ContinueGameplayFromMenu,
                HudSurface.Primary, out resumeLabel);
            resumeSurface = resumeButton.GetComponent<Image>();
            HeaderRect(resumeButton.GetComponent<RectTransform>(), 0, 1, 132, 88, 28);
            var restart = Button("Restart current stage", card.transform, "다시 시작", host.Restart, HudSurface.Card, out _);
            HeaderRect(restart.GetComponent<RectTransform>(), 0, 1, 236, 88, 28);
            var workshopButton = Button("Return to workshop", card.transform, "정비소로", host.ShowWorkshop, HudSurface.Card, out _);
            HeaderRect(workshopButton.GetComponent<RectTransform>(), 0, 1, 340, 88, 28);
            gameplayMenu.SetActive(false);
        }

        void CenterCard(RectTransform rect, float height)
        {
            rect.anchorMin = new Vector2(0, 0.5f);
            rect.anchorMax = new Vector2(1, 0.5f);
            rect.pivot = Vector2.one * 0.5f;
            rect.offsetMin = new Vector2(24, -height * 0.5f);
            rect.offsetMax = new Vector2(-24, height * 0.5f);
        }

        void BuildResults()
        {
            var veil = Box("Result overlay", safeRoot, NightHudTheme.Veil); Stretch(veil.rectTransform); resultPanel = veil.gameObject;
            resultAtmosphere = MenuAtmosphereView.Create(veil.transform, MenuAtmosphere.Retry);
            var card = FramedBox("Result card", veil.transform, HudSurface.Panel);
            resultCard = card.rectTransform;
            CenterCard(card.rectTransform, 384);
            MenuRevealView.Attach(card.gameObject);
            resultFrame = MenuAtmosphereView.Create(card.transform, MenuAtmosphere.Frame);
            resultTitle = Label("Result title", card.transform, 34, Gold);
            HeaderRect(resultTitle.rectTransform, 0, 1, 24, 64, 24);
            FitHeaderText(resultTitle, 24, 34);
            resultBody = Label("Result details", card.transform, 23, Cream);
            HeaderRect(resultBody.rectTransform, 0, 1, 104, 148, 24);
            FitHeaderText(resultBody, 20, 23);
            resultRecords = Label("Run records and challenges", card.transform, 21, NightHudTheme.Mint);
            HeaderRect(resultRecords.rectTransform, 0, 1, 264, 100, 24);
            FitHeaderText(resultRecords, 17, 21);
            resultRecords.gameObject.SetActive(false);
            var rewards = FramedBox("Clear rewards", card.transform, HudSurface.Card);
            resultRewardRect = rewards.rectTransform;
            HeaderRect(rewards.rectTransform, 0, 1, 264, ResultRewardHeight, 24);
            resultRewardPanel = rewards.gameObject;
            resultRewards = Label("Earned equipment and materials", rewards.transform, 22, NightHudTheme.Mint);
            HeaderRect(resultRewards.rectTransform, 0, 1, 8, ResultRewardHeight - 16, 12);
            FitHeaderText(resultRewards, 18, 22);
            resultBonusDetails = Label("Optional ad reward offer", card.transform, 22, NightHudTheme.Mint, TextAnchor.MiddleCenter);
            FitHeaderText(resultBonusDetails, 18, 22);
            resultBonusAdButton = Button("Watch ad for extra stage rewards", card.transform,
                "광고 보고 보상 +50% 받기", host.WatchStageBonusAd, HudSurface.Primary, out resultBonusCaption);
            resultBonusSurface = resultBonusAdButton.GetComponent<Image>();
            var restart = Button("Restart", card.transform, "같은 단계 다시 도전", host.Restart, HudSurface.Card, out restartLabel);
            restartSurface = restart.GetComponent<Image>();
            HeaderRect(restart.GetComponent<RectTransform>(), 0, 1, 276, 88, 24);
            var chooseStage = Button("Return to workshop", card.transform, "정비소로", host.ShowWorkshop, HudSurface.Card, out resultWorkshopCaption);
            resultWorkshopSurface = chooseStage.GetComponent<Image>();
            HeaderRect(chooseStage.GetComponent<RectTransform>(), 0, 1, 376, 88, 24);
            nextStageButton = Button("Next stage", card.transform, "다음 스테이지 ▶", host.NextStage, HudSurface.Primary, out _);
            HeaderRect(nextStageButton.GetComponent<RectTransform>(), 0, 1, 476, 88, 24);
            resultPanel.SetActive(false);
        }

        public void ShowToast(string message) { toast.text = message; toastUntil = Time.unscaledTime + 3f; }
        public void ResetView() { CloseGameplayMenu(); resultPanel.SetActive(false); toastUntil = 0; Render(); }

        public void ShowGameplayMenu()
        {
            gameplayMenu.SetActive(true);
            gameplayMenu.transform.SetAsLastSibling();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Render();
        }

        public void CloseGameplayMenu()
        {
            gameplayMenu.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void ShowStageSelection() => ShowStageSelection(host.StageNumber);

        public void ShowStageSelection(int selectedStage)
        {
            CloseGameplayMenu();
            titleScreen.Hide();
            mapFromWorkshop = WorkshopOpen;
            workshop.Hide();
            safeRoot.gameObject.SetActive(false);
            stageSelection.Show(selectedStage);
            touchEffects.SetEffectsEnabled(!host.ScreenTransitionActive);
        }

        public void CloseStageSelection()
        {
            if (host.ScreenTransitionActive) return;
            if (stageSelection.CloseDetails()) return;
            if (mapFromWorkshop) host.ShowWorkshop();
            else host.EnterStage(host.StageNumber);
        }

        public void HandleMenuBack()
        {
            if (host.ScreenTransitionActive) return;
            if (AudioSettingsOpen) { CloseSoundSettings(); return; }
            if (TitleScreenOpen) return;
            if (StageSelectionOpen) CloseStageSelection();
            else if (WorkshopOpen) workshop.GoBack();
        }

        public void ShowSoundSettings()
        {
            if (host.ScreenTransitionActive || (!MenuOpen && !GameplayMenuOpen)) return;
            soundSettings.Show();
        }

        public void CloseSoundSettings() { soundSettings.Hide(); }

        void ContinueFromTitle()
        {
            if (!TitleScreenOpen) return;
            host.PlayUiClick();
            host.ShowWorkshop();
        }

        public void ShowWorkshop()
        {
            CloseGameplayMenu();
            titleScreen.Hide();
            stageSelection.Hide();
            safeRoot.gameObject.SetActive(false);
            workshop.Show();
            touchEffects.SetEffectsEnabled(!host.ScreenTransitionActive);
        }

        public void ShowGameplay()
        {
            CloseGameplayMenu();
            titleScreen.Hide();
            touchEffects.SetEffectsEnabled(false);
            stageSelection.Hide();
            workshop.Hide();
            mapFromWorkshop = false;
            safeRoot.gameObject.SetActive(true);
            Render();
        }

        public void BeginLoading(string destination)
        {
            soundSettings.Hide();
            touchEffects.FinishCurrentEffects();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            loadingScreen.Show(destination, TitleScreenOpen ? titleScreen.PresentationTime : -1f);
        }

        public void SetLoadingProgress(float progress) => loadingScreen.SetProgress(progress);
        public bool LoadingCoverComplete => loadingScreen.CoverComplete;
        public bool LoadingReadyToReveal => loadingScreen.ReadyToReveal;
        public bool LoadingRevealComplete => loadingScreen.RevealComplete;
        public void RevealAfterLoading() => loadingScreen.Reveal();

        public void EndLoading()
        {
            loadingScreen.Hide();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            touchEffects.SetEffectsEnabled(MenuOpen);
        }

        public void BeginSelectedTutorial()
        {
            Render();
            host.FocusTutorialTarget();
        }

        public void Render()
        {
            host.Ads?.PrepareLayout();
            LayoutBannerSlot();
            RefreshSafeArea();
            if (MenuOpen) return;
            var g = host.Game;
            bool tutorial = g.Config.IsTutorial;
            bool canUseGameplay = host.CanUseGameplayControls;
            gameplayInteraction.interactable = !host.CountingDown && !host.ScreenTransitionActive &&
                !host.AdvertisingOverlayOpen;
            tutorialFocusButton.interactable = canUseGameplay;
            countdown.Render(host.CountdownElapsed, $"{host.StageNumber}단계 · {StageCatalog.Layout(host.StageNumber).title}", tutorial);
            tutorialPanel.SetActive(tutorial && !g.Finished && !host.CountingDown);
            if (tutorialPanel.activeSelf) tutorialText.text = TutorialGuide.Instruction(g, host.Planning);
            HeaderRect(planningBar.GetComponent<RectTransform>(), 0, 1,
                HeaderHeight + 8 + (tutorialPanel.activeSelf ? TutorialHeight + 8 : 0), PlanningHeight, 8);
            gameTitle.text = g.Phase == GamePhase.Ready ? "출발 준비" : "일시정지";
            string clock = $"{Mathf.FloorToInt(g.Elapsed / 60):00}:{Mathf.FloorToInt(g.Elapsed % 60):00}";
            phase.text = $"{host.StageNumber}단계 · {clock}";
            woodStock.text = g.Wood.ToString();
            oreStock.text = g.Ore.ToString();
            railStock.text = g.RailStock.ToString();
            pauseMenuButton.interactable = !host.CountingDown && !g.Finished;
            resumeButton.interactable = !host.CountingDown && !g.Finished;
            resumeLabel.text = g.Phase == GamePhase.Ready ? "출발" : "계속하기";
            bool planningBlocked = host.RailPlanningBlocked;
            planLabel.text = g.Phase == GamePhase.Paused ? "재개 후\n계획" : host.Planning ? "계획\n완료 ✓" : planningBlocked ? "확대 후\n계획" : "레일\n계획";
            planButton.interactable = canUseGameplay && !g.RouteComplete && (host.Planning || !planningBlocked);
            theme.ButtonFace(planSurface, planLabel, host.Planning ? HudSurface.Primary : HudSurface.Card);
            if (!planButton.interactable) planLabel.color = Muted;
            bool showTrainSpeed = g.RouteComplete && !g.Finished;
            planSurface.gameObject.SetActive(!g.RouteComplete);
            fastTrainButton.gameObject.SetActive(showTrainSpeed);
            fastTrainButton.interactable = canUseGameplay && !g.TrainArrived && g.Phase == GamePhase.Running && g.Incidents.Current == null;
            fastTrainLabel.text = g.TrainArrived ? $"집결\n{g.CrewAtStation}/{g.Animals.Count}" :
                g.Phase == GamePhase.Paused ? "재개 후\n배속" : g.Incidents.Current != null ? "돌발\n대응 필요" :
                g.FastTrainEnabled ? "기차\n기본 속도" : $"기차\n{g.CompletedRouteSpeedMultiplier:0.#}배속";
            theme.ButtonFace(fastTrainSurface, fastTrainLabel, g.FastTrainEnabled ? HudSurface.Selected : HudSurface.Card);
            if (!fastTrainButton.interactable) fastTrainLabel.color = Muted;
            trims[fastTrainSurface].color = g.FastTrainEnabled ? NightHudTheme.Mint : Color.clear;
            theme.ButtonFace(resumeSurface, resumeLabel, HudSurface.Primary);
            planningBar.SetActive(host.Planning && canUseGameplay && !g.RouteComplete);
            undoPlanButton.interactable = cancelPlanButton.interactable = g.PendingCount > 0 && canUseGameplay;
            planInfo.text = planningBlocked ? "지도를 확대해 주세요\n청사진은 유지됩니다" :
                $"미완성 {g.PendingCount}칸 · 레일 {Mathf.Max(0, g.RailDemand - g.RailStock - g.CraftingRailOutput)}개 필요\n" +
                (planningBar.activeSelf && g.Config.campaignStage >= 3 && g.Config.journeyIncidentsEnabled ?
                    $"계획 중 바위 옆 {g.PlannedRocksideCells}칸\n" : "") + "끝점 옆 칸을 선택하세요";
            bool alert = !tutorial && g.Phase == GamePhase.Running && (!g.RouteComplete || g.Incidents.Current != null) && g.SafeSeconds <= g.Config.warningSeconds;
            warningBackground.gameObject.SetActive(alert);
            HeaderRect(warningBackground.rectTransform, 0, 1,
                HeaderHeight + 8 + (tutorialPanel.activeSelf ? TutorialHeight + 8 : 0) +
                (planningBar.activeSelf ? PlanningHeight + 8 : 0), WarningHeight, 8);
            if (alert)
            {
                warning.text = g.TrainStopped ? $"기차 정차 · 남은 여유 {g.StopRemaining:0.0}초" : $"정차까지 {g.SafeSeconds:0}초 · 정차 여유 {g.StopRemaining:0.0}초";
                warning.color = warningTrim.color = g.TrainStopped ? NightHudTheme.Danger : Gold;
            }
            for (int i = 0; i < g.Animals.Count; i++)
            {
                var a = g.Animals[i]; bool selected = host.Selected.Contains(i);
                crewButtons[i].interactable = canUseGameplay;
                theme.PaintSurface(cards[i], selected ? HudSurface.Selected : HudSurface.Card);
                trims[cards[i]].color = selected ? NightHudTheme.Mint : Color.clear;
                selectionGlows[i].gameObject.SetActive(selected);
                animalNames[i].text = a.Definition.displayName;
                animalNames[i].color = selected ? NightHudTheme.Mint : Cream;
                animalStates[i].text = a.IsStunned ? $"스턴 {Mathf.CeilToInt(a.StunRemaining)}" :
                    a.Order == OrderKind.Respond && a.State == WorkState.Moving ? "대응 이동" : CardState(a, g.Phase);
                animalStates[i].color = a.IsStunned ? NightHudTheme.Danger : NightHudTheme.Mint;
                workFills[i].fillAmount = a.IsStunned ? a.StunFraction : Mathf.Clamp01(a.Progress);
                workFills[i].color = a.IsStunned ? NightHudTheme.Danger : NightHudTheme.Mint;
            }
            toastPanel.SetActive(Time.unscaledTime < toastUntil && !g.Finished && !host.CountingDown && !GameplayMenuOpen);
            if (g.Finished)
            {
                bool won = g.Phase == GamePhase.Won;
                resultAtmosphere.SetAppearance(won ? MenuAtmosphere.Victory : MenuAtmosphere.Retry, won ? Gold : NightHudTheme.Mint);
                resultFrame.SetAppearance(MenuAtmosphere.Frame, won ? Gold : NightHudTheme.Mint);
            }
            resultPanel.SetActive(g.Finished);
            if (g.Finished)
            {
                bool won = g.Phase == GamePhase.Won;
                bool final = won && host.CampaignComplete && (host.LastCompletedCampaign || host.StageNumber == StageCatalog.Count);
                bool milestone = won && (final || host.LastCompletedChapter ||
                    (host.StageNumber % 10 == 0 && host.IsChapterComplete(host.StageNumber)));
                bool offerNext = won && host.HasNextStage && !final;
                theme.ButtonFace(restartSurface, restartLabel, won ? HudSurface.Card : HudSurface.Primary);
                theme.ButtonFace(resultWorkshopSurface, resultWorkshopCaption,
                    won && !offerNext ? HudSurface.Primary : HudSurface.Card);
                nextStageButton.gameObject.SetActive(offerNext);
                float arrivalSpace = milestone ? 112 : 0, recordsSpace = won ? 108 : 0;
                bool offerBonus = host.StageAdBonusOffered;
                float rewardTop = 264 + arrivalSpace + recordsSpace;
                float bonusTop = rewardTop + ResultRewardHeight + 24;
                float buttonTop = bonusTop + (offerBonus ? ResultAdBonusHeight : 0);
                float height = buttonTop + (offerNext ? 208 : 108);
                CenterCard(resultCard, height);
                resultCard.localScale = Vector3.one * Mathf.Clamp((safeRoot.rect.height - 32) / height, 0.1f, 1f);
                HeaderRect(resultBody.rectTransform, 0, 1, 104 + arrivalSpace, 148, 24);
                HeaderRect(resultRecords.rectTransform, 0, 1, 264 + arrivalSpace, 100, 24);
                resultRecords.gameObject.SetActive(won);
                if (won) resultRecords.text = JourneyProgressText.Result(host);
                HeaderRect(resultRewardRect, 0, 1, rewardTop, ResultRewardHeight, 24);
                resultBonusDetails.gameObject.SetActive(offerBonus);
                resultBonusAdButton.gameObject.SetActive(offerBonus);
                if (offerBonus)
                {
                    HeaderRect(resultBonusDetails.rectTransform, 0, 1, bonusTop, 76, 24);
                    HeaderRect(resultBonusSurface.rectTransform, 0, 1, bonusTop + 84, 88, 24);
                    RenderStageAdBonus();
                }
                // Share one navigation row so the optional reward keeps full-height touch targets.
                HeaderRect(restartSurface.rectTransform, 0, 0.5f, buttonTop, 88, 24);
                restartSurface.rectTransform.offsetMax = new Vector2(-6, restartSurface.rectTransform.offsetMax.y);
                HeaderRect(resultWorkshopSurface.rectTransform, 0.5f, 1, buttonTop, 88, 24);
                resultWorkshopSurface.rectTransform.offsetMin = new Vector2(6, resultWorkshopSurface.rectTransform.offsetMin.y);
                HeaderRect(nextStageButton.GetComponent<RectTransform>(), 0, 1, buttonTop + 100, 88, 24);
                if (milestone && (arrivalView == null || arrivalStage != host.StageNumber))
                {
                    if (arrivalView != null) { arrivalView.gameObject.SetActive(false); Destroy(arrivalView.gameObject); }
                    var arrival = Rect("Chapter arrival celebration", resultCard);
                    HeaderRect(arrival, 0, 1, 94, 106, 24);
                    arrivalView = arrival.gameObject.AddComponent<JourneyArrivalView>();
                    arrivalView.Initialize(JourneyChapterArt.Accent(host.StageNumber));
                    arrivalStage = host.StageNumber;
                }
                if (arrivalView != null) arrivalView.gameObject.SetActive(milestone);
                resultRewardPanel.SetActive(true);
                StageReward reward = host.LastStageReward;
                StageReward bonus = host.StageAdBonusClaimed ? host.StageAdBonusAmount : StageReward.None;
                string earnedMaterials = $"코인 +{reward.Coins + bonus.Coins:N0} · 목재 +{reward.Wood + bonus.Wood:N0} · 광석 +{reward.Ore + bonus.Ore:N0}";
                if (won && reward.Equipment >= 0)
                {
                    resultRewards.text = earnedMaterials + "\n" +
                        WorkshopProgress.EquipmentName(reward.Equipment) +
                        (reward.EquipmentCopies > 0 ? $" +{reward.EquipmentCopies}\n" +
                            WorkshopProgress.EquipmentEffect(reward.Equipment) + " · 정비소에서 장착하세요" :
                            " · 보관 한도에 도달했어요");
                }
                else
                    resultRewards.text = (won ? "클리어 보상" : "이번 도전 보상 · 시공한 레일 반영") + "\n" + earnedMaterials + "\n" +
                        (reward.Coins + reward.Wood + reward.Ore > 0 ? "정비소에 저장했어요" : "재화 보유 한도에 도달했어요");
                resultTitle.text = final ? "60개 역, 우리의 철도가 완성됐어요!" : milestone ?
                    $"{StageCatalog.Chapter((host.StageNumber - 1) / 10 * 10 + 2)} 완주!" : tutorial && won ? "튜토리얼 완료!" : won ? $"{host.StageNumber}단계 클리어!" : $"{host.StageNumber}단계 · 다시 도전해요";
                resultBody.text = (final ? "동물 친구들과 모든 역에 도착했습니다!\n진행도가 저장되었습니다." : tutorial && won ? "채집·제작·시공을 배웠어요!\n2단계부터 정차 제한과 돌발 상황이 생깁니다." : won ?
                    $"완료한 단계 {host.ClearedStages} / {StageCatalog.Count}\n" + (host.HasNextStage ? "다음 단계에서 새로운 숲길을 만나요." : "정비소의 난이도 선택에서 남은 역을 찾아보세요.") :
                    "누적 정차 여유를 모두 사용했습니다.\n도전 보상을 모아 친구들과 열차를 성장시켜 보세요.") +
                    $"\n{clock} · 새 레일 {g.NewRailsBuilt}칸 · 충돌 {g.CollisionCount}회";
                restartLabel.text = "같은 단계 다시 도전";
            }
            ApplyWorldViewport();
        }

        void RenderStageAdBonus()
        {
            StageReward bonus = host.StageAdBonusAmount;
            bool claimed = host.StageAdBonusClaimed;
            bool hasReward = bonus.Coins + bonus.Wood + bonus.Ore > 0;
            string amounts = $"코인 +{bonus.Coins:N0} · 목재 +{bonus.Wood:N0} · 광석 +{bonus.Ore:N0}";
            resultBonusDetails.text = claimed ? "광고 추가 보상 지급 완료\n" + amounts : hasReward ?
                "광고를 보고 재화 보상 50% 더 받을까요?\n" + amounts : "추가로 받을 수 있는 재화가 없습니다.";
            resultBonusCaption.text = claimed ? "추가 보상 받음" : !hasReward ? "추가 보상 없음" : host.RewardedAds.ButtonText;
            resultBonusAdButton.interactable = !claimed && hasReward && !host.AdvertisingOverlayOpen &&
                !host.ScreenTransitionActive && (host.RewardedAds.Ready || host.RewardedAds.CanRetry);
            theme.ButtonFace(resultBonusSurface, resultBonusCaption, claimed ? HudSurface.Card : HudSurface.Primary);
        }

        void ApplyWorldViewport()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = host.ContentSafeArea;
            float scale = Screen.width / ReferenceWidth;
            float bottom = safe.yMin + BottomHeight * scale;
            float tutorialHeight = tutorialPanel.activeSelf ? TutorialHeight + 8 : 0;
            float planningHeight = planningBar.activeSelf ? PlanningHeight + 8 : 0;
            float warningHeight = warningBackground.gameObject.activeSelf ? WarningHeight + 8 : 0;
            float top = safe.yMax - (HeaderHeight + tutorialHeight + planningHeight + warningHeight) * scale;
            // Reserve the main HUD bands; never let the camera receive a negative viewport
            // if the user temporarily resizes the Editor Game view to a short landscape panel.
            if (top - bottom < 80 * scale)
            {
                bottom = safe.yMin + safe.height * 0.30f;
                top = safe.yMax - safe.height * 0.20f;
            }
            host.View.SetViewport(new Rect(safe.xMin / Screen.width, bottom / Screen.height,
                safe.width / Screen.width, (top - bottom) / Screen.height));
        }

        void RefreshSafeArea()
        {
            Rect area = host.ContentSafeArea;
            if (area == lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafeArea = area;
            safeRoot.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            if (pauseMenuSprite != null) Destroy(pauseMenuSprite);
            countdown?.Dispose();
            theme?.Dispose();
        }
    }
}
