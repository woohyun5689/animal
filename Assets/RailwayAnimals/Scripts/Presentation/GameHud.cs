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
        bool mapFromWorkshop;
        public bool StageSelectionOpen => stageSelection != null && stageSelection.gameObject.activeSelf;
        public bool WorkshopOpen => workshop != null && workshop.gameObject.activeSelf;
        public bool MenuOpen => StageSelectionOpen || WorkshopOpen;
        RectTransform safeRoot;
        Rect lastSafeArea;
        Text woodStock, oreStock, railStock, craft, craftDetails, phase, warning, planInfo, toast, pauseLabel, planLabel;
        Text resultTitle, resultBody, introBody, introTitle, stageDetails, gameTitle, restartLabel;
        Text tutorialText, introStartLabel;
        GameObject tutorialPanel;
        Button nextStageButton;
        RectTransform resultCard;
        Text fastTrainLabel;
        Button fastTrainButton;
        Image warningBackground, craftProgress;
        Image warningTrim, pauseSurface, planSurface;
        Image fastTrainSurface;
        GameObject planningBar, resultPanel, introPanel;
        readonly List<Text> animalNames = new List<Text>();
        readonly List<Text> animalStates = new List<Text>();
        readonly List<Text> animalCargo = new List<Text>();
        readonly List<Text> animalReasons = new List<Text>();
        readonly List<Image> cards = new List<Image>();
        readonly List<Image> workFills = new List<Image>();
        readonly List<Image> cargoIcons = new List<Image>();
        readonly List<Image> selectionGlows = new List<Image>();
        readonly Dictionary<Image, Image> trims = new Dictionary<Image, Image>();
        float toastUntil;
        const float ReferenceWidth = 720f;
        const float HeaderHeight = 240f;
        const float BottomHeight = 386f;
        static readonly Color Dark = NightHudTheme.Backdrop;
        static readonly Color Panel = NightHudTheme.Panel;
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
            Stretch(safeRoot);
            BuildHeader(); BuildBottom(); BuildPlanning(); BuildMessages(); BuildTutorial(); BuildIntro(); BuildResults();
            stageSelection = Rect("Stage selection screen", transform).gameObject.AddComponent<StageSelectionView>();
            stageSelection.Initialize(host, font, theme);
            stageSelection.Hide();
            workshop = Rect("Workshop lobby", transform).gameObject.AddComponent<WorkshopView>();
            workshop.Initialize(host, font, theme);
            safeRoot.gameObject.SetActive(false);
            RefreshSafeArea();
            // Populate the header immediately, including while waiting for departure.
            Render();
        }

        RectTransform Rect(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj.GetComponent<RectTransform>();
        }
        void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }
        void Position(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 offset, Vector2 size)
        { r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = offset; r.sizeDelta = size; }
        Image Box(string name, Transform parent, Color color)
        { var r = Rect(name, parent); var image = r.gameObject.AddComponent<Image>(); image.color = color; return image; }
        Image FramedBox(string name, Transform parent, Color color, Color trim)
        {
            var image = Box(name, parent, color);
            theme.Surface(image);
            trims.Add(image, theme.Border(image, trim));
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
        static string CardState(WorkState state)
        {
            // Keep the portrait-side label readable with either three or four cards.
            // The detailed reason remains visible on the line beneath the cargo.
            switch (state)
            {
                case WorkState.Depositing: return "반납 이동";
                case WorkState.Fetching: return "레일 수령";
                case WorkState.WaitingResource: return "자리 대기";
                case WorkState.WaitingBuild: return "순서 대기";
                case WorkState.WaitingPlan: return "계획 대기";
                default: return Labels.State(state);
            }
        }
        void ActionIcon(Button button, Text caption, Sprite sprite)
        {
            Icon("Action icon", button.transform, sprite, new Vector2(16, -22), new Vector2(44, 44));
            caption.rectTransform.offsetMin = new Vector2(64, 8);
            caption.rectTransform.offsetMax = new Vector2(-12, -8);
        }
        Image ProgressBar(Transform parent, float top, float height, float inset)
        {
            var track = Box("Progress track", parent, new Color(0.035f, 0.075f, 0.09f));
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
            text.font = font; text.fontSize = size; text.color = color; text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false; text.supportRichText = true;
            return text;
        }
        Text PlaceLabel(string name, Transform parent, string value, int size, Vector2 offset, Vector2 dimensions, Color color)
        {
            var text = Label(name, parent, size, color);
            Position(text.rectTransform, new Vector2(0, 1), new Vector2(0, 1), offset, dimensions);
            text.text = value; return text;
        }
        Button Button(string name, Transform parent, string value, UnityEngine.Events.UnityAction action, Color color, out Text caption)
        {
            Image box = FramedBox(name, parent, color, NightHudTheme.Brass);
            var button = box.gameObject.AddComponent<Button>(); button.targetGraphic = box;
            var shadow = box.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.32f);
            shadow.effectDistance = new Vector2(0, -3);
            var colors = button.colors;
            colors.highlightedColor = new Color(0.90f, 1f, 0.97f);
            colors.pressedColor = new Color(0.62f, 0.82f, 0.76f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.42f, 0.49f, 0.51f, 0.65f);
            colors.fadeDuration = 0.1f;
            button.colors = colors;
            button.onClick.AddListener(action);
            caption = Label("Caption", box.transform, 24, Cream, TextAnchor.MiddleCenter); Stretch(caption.rectTransform); caption.text = value;
            caption.rectTransform.offsetMin = new Vector2(12, 8);
            caption.rectTransform.offsetMax = new Vector2(-12, -8);
            FitHeaderText(caption, 18, 24);
            return button;
        }

        void BuildHeader()
        {
            Image header = FramedBox("Night forest header", safeRoot, Dark, NightHudTheme.Brass);
            var r = header.rectTransform;
            HeaderRect(r, 0, 1, 0, HeaderHeight, 0);
            Icon("Locomotive emblem", r, GameArt.Get(GameSprite.Locomotive), new Vector2(20, -20), new Vector2(64, 36));
            gameTitle = Label("Title", r, 30, Cream);
            HeaderRect(gameTitle.rectTransform, 0, 0.72f, 10, 44, 20);
            gameTitle.rectTransform.offsetMin = new Vector2(96, gameTitle.rectTransform.offsetMin.y);
            FitHeaderText(gameTitle, 18, 30);
            phase = Label("Phase", r, 19, Muted);
            HeaderRect(phase.rectTransform, 0, 0.49f, 56, 36, 20);
            FitHeaderText(phase, 12, 19);
            var stageMap = Button("Workshop", r, "정비소", host.ShowWorkshop, Panel, out var stageMapLabel);
            HeaderRect(stageMap.GetComponent<RectTransform>(), 0.49f, 0.72f, 54, 48, 4);
            FitHeaderText(stageMapLabel, 14, 18);
            var pause = Button("Pause", r, "출발", () => { host.TogglePause(); introPanel.SetActive(false); }, NightHudTheme.Teal, out pauseLabel);
            pauseSurface = pause.GetComponent<Image>();
            HeaderRect(pause.GetComponent<RectTransform>(), 0.72f, 1, 10, 88, 12);
            FitHeaderText(pauseLabel, 14, 22);

            woodStock = StockCard(r, "Wood stock", 0, "목재", Item.Wood);
            oreStock = StockCard(r, "Ore stock", 1, "광석", Item.Ore);
            railStock = StockCard(r, "Rail stock", 2, "레일", Item.Rail);

            craft = Label("Rail crafting status", r, 22, NightHudTheme.Mint);
            HeaderRect(craft.rectTransform, 0, 1, 166, 30, 20);
            FitHeaderText(craft, 13, 22);
            craftDetails = Label("Rail crafting recipe", r, 17, Muted);
            HeaderRect(craftDetails.rectTransform, 0, 1, 198, 24, 20);
            FitHeaderText(craftDetails, 11, 17);
            craftProgress = ProgressBar(r, HeaderHeight - 14, 10, 20);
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

        Text StockCard(RectTransform header, string name, int index, string caption, Item item)
        {
            var card = FramedBox(name, header, Panel, NightHudTheme.Brass);
            HeaderRect(card.rectTransform, index / 3f, (index + 1) / 3f, 108, 54, 8);
            card.raycastTarget = false;
            Icon("Resource icon", card.transform, ItemIcon(item), new Vector2(10, -7), new Vector2(40, 40));
            var text = Label("Value", card.transform, 26, Cream, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(54, 0);
            text.rectTransform.offsetMax = new Vector2(-8, 0);
            FitHeaderText(text, 17, 26);
            text.text = caption + "  0";
            return text;
        }

        void BuildBottom()
        {
            Image bottom = FramedBox("Night forest crew controls", safeRoot, Dark, NightHudTheme.Brass);
            var r = bottom.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.right; r.pivot = new Vector2(0.5f, 0); r.sizeDelta = new Vector2(0, BottomHeight); r.anchoredPosition = Vector2.zero;
            var all = Button("Select all", r, "전체 선택", host.SelectAll, Panel, out _);
            HeaderRect(all.GetComponent<RectTransform>(), 0, 0.5f, 190, 88, 10);
            var clear = Button("Clear selection", r, "선택 해제", host.ClearSelection, Panel, out _);
            HeaderRect(clear.GetComponent<RectTransform>(), 0.5f, 1, 190, 88, 10);
            var crewRoot = Rect("Crew cards", r);
            HeaderRect(crewRoot, 0, 1, 12, 166, 8);
            int count = host.Game.Animals.Count;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var cardButton = Button("Crew " + i, crewRoot, "", () => host.SelectOne(index), Panel, out var blank);
                blank.gameObject.SetActive(false);
                var card = cardButton.GetComponent<Image>(); cards.Add(card);
                var glow = theme.Border(card, new Color(0.47f, 0.94f, 0.73f, 0.28f), 4);
                glow.gameObject.SetActive(false); selectionGlows.Add(glow);
                var cr = card.rectTransform; cr.anchorMin = new Vector2((float)i / count, 0); cr.anchorMax = new Vector2((float)(i + 1) / count, 1); cr.offsetMin = new Vector2(4, 0); cr.offsetMax = new Vector2(-4, 0);
                var avatar = Box("Portrait", cr, host.Game.Animals[i].Definition.color);
                Position(avatar.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(68, 68)); avatar.raycastTarget = false;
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
                HeaderRect(name.rectTransform, 0, 1, 10, 30, 10);
                name.rectTransform.offsetMin = new Vector2(84, name.rectTransform.offsetMin.y);
                FitHeaderText(name, 16, 23); animalNames.Add(name);
                var state = Label("State", cr, 22, NightHudTheme.Mint);
                HeaderRect(state.rectTransform, 0, 1, 43, 30, 10);
                state.rectTransform.offsetMin = new Vector2(84, state.rectTransform.offsetMin.y);
                FitHeaderText(state, 14, 22); animalStates.Add(state);
                cargoIcons.Add(Icon("Carried item", cr, null, new Vector2(12, -82), new Vector2(28, 28)));
                var cargo = Label("Cargo", cr, 21, Cream);
                HeaderRect(cargo.rectTransform, 0, 1, 82, 28, 10);
                cargo.rectTransform.offsetMin = new Vector2(46, cargo.rectTransform.offsetMin.y);
                FitHeaderText(cargo, 16, 21); animalCargo.Add(cargo);
                var reason = Label("Reason", cr, 16, Muted, TextAnchor.UpperLeft);
                HeaderRect(reason.rectTransform, 0, 1, 114, 32, 12);
                reason.resizeTextForBestFit = true; reason.resizeTextMinSize = 12; reason.resizeTextMaxSize = 16;
                animalReasons.Add(reason);
                workFills.Add(ProgressBar(cr, 150, 8, 12));
            }
            var plan = Button("Plan rails", r, "레일 계획", host.TogglePlanning, NightHudTheme.Blue, out planLabel);
            planSurface = plan.GetComponent<Image>();
            HeaderRect(plan.GetComponent<RectTransform>(), 0, 0.5f, 288, 88, 10);
            ActionIcon(plan, planLabel, theme.Rail);
            fastTrainButton = Button("Train speed", r, "기차 5배속", host.ToggleTrainSpeed, NightHudTheme.Teal, out fastTrainLabel);
            fastTrainSurface = fastTrainButton.GetComponent<Image>();
            HeaderRect(fastTrainButton.GetComponent<RectTransform>(), 0, 0.5f, 288, 88, 10);
            ActionIcon(fastTrainButton, fastTrainLabel, GameArt.Get(GameSprite.Locomotive));
            FitHeaderText(fastTrainLabel, 16, 23);
            fastTrainButton.gameObject.SetActive(false);
            var focus = Button("Focus train", r, "기차로 이동", () => host.View.FocusTrain(), NightHudTheme.Teal, out var focusCaption);
            HeaderRect(focus.GetComponent<RectTransform>(), 0.5f, 1, 288, 88, 10);
            ActionIcon(focus, focusCaption, GameArt.Get(GameSprite.Locomotive));
        }

        void BuildPlanning()
        {
            var panel = FramedBox("Planning toolbar", safeRoot, Dark, new Color(0.38f, 0.78f, 0.90f));
            HeaderRect(panel.rectTransform, 0, 1, HeaderHeight + 12, 172, 12);
            planningBar = panel.gameObject;
            planInfo = Label("Plan summary", panel.transform, 21, Cream, TextAnchor.MiddleCenter);
            HeaderRect(planInfo.rectTransform, 0, 1, 6, 64, 12);
            FitHeaderText(planInfo, 18, 21);
            var undo = Button("Undo", panel.transform, "한 칸 취소", () => host.CancelPlan(false), Panel, out _);
            HeaderRect(undo.GetComponent<RectTransform>(), 0, 0.5f, 76, 88, 10);
            var cancel = Button("Cancel all", panel.transform, "계획 취소", () => host.CancelPlan(true), new Color(0.24f, 0.12f, 0.12f), out var cancelCaption);
            cancelCaption.color = NightHudTheme.Danger;
            trims[cancel.GetComponent<Image>()].color = NightHudTheme.Danger;
            HeaderRect(cancel.GetComponent<RectTransform>(), 0.5f, 1, 76, 88, 10);
        }

        void BuildMessages()
        {
            warningBackground = FramedBox("Train warning", safeRoot, new Color(0.22f, 0.15f, 0.08f), Gold);
            warningTrim = trims[warningBackground];
            HeaderRect(warningBackground.rectTransform, 0, 1, HeaderHeight + 12, 76, 12);
            warningBackground.raycastTarget = false;
            warning = Label("Warning text", warningBackground.transform, 21, Cream, TextAnchor.MiddleCenter); Stretch(warning.rectTransform);
            FitHeaderText(warning, 18, 21);
            var toastPanel = FramedBox("Command toast", safeRoot, new Color(0.05f, 0.11f, 0.14f, 0.94f), new Color(0.30f, 0.40f, 0.42f, 0.7f));
            var toastRect = toastPanel.rectTransform;
            toastRect.anchorMin = Vector2.zero; toastRect.anchorMax = Vector2.right;
            toastRect.offsetMin = new Vector2(12, BottomHeight + 12);
            toastRect.offsetMax = new Vector2(-12, BottomHeight + 74);
            toastPanel.raycastTarget = false;
            toast = Label("Message", toastPanel.transform, 21, Cream, TextAnchor.MiddleCenter); Stretch(toast.rectTransform);
            toast.rectTransform.offsetMin = new Vector2(10, 4); toast.rectTransform.offsetMax = new Vector2(-10, -4);
            FitHeaderText(toast, 17, 21);
        }

        void BuildTutorial()
        {
            var panel = FramedBox("Tutorial guide", safeRoot, Dark, NightHudTheme.Mint);
            tutorialPanel = panel.gameObject;
            HeaderRect(panel.rectTransform, 0, 1, HeaderHeight + 12, 144, 12);
            tutorialText = Label("Tutorial instruction", panel.transform, 21, Cream);
            HeaderRect(tutorialText.rectTransform, 0, 0.76f, 8, 128, 12);
            FitHeaderText(tutorialText, 15, 21);
            var focus = Button("Tutorial target", panel.transform, "목표\n보기", host.FocusTutorialTarget, NightHudTheme.Teal, out _);
            HeaderRect(focus.GetComponent<RectTransform>(), 0.76f, 1, 20, 104, 10);
            tutorialPanel.SetActive(false);
        }

        void BuildIntro()
        {
            var panel = FramedBox("Welcome card", safeRoot, Dark, NightHudTheme.Brass); introPanel = panel.gameObject;
            CenterCard(panel.rectTransform, 640);
            introTitle = Label("Welcome title", panel.transform, 30, Gold);
            HeaderRect(introTitle.rectTransform, 0, 1, 16, 54, 22);
            FitHeaderText(introTitle, 21, 30);
            stageDetails = Label("Stage details", panel.transform, 21, NightHudTheme.Mint);
            HeaderRect(stageDetails.rectTransform, 0, 1, 78, 100, 22);
            FitHeaderText(stageDetails, 17, 21);
            introBody = Label("Instructions", panel.transform, 22, Cream);
            HeaderRect(introBody.rectTransform, 0, 1, 184, 156, 22);
            introBody.text = "① 동물 → 나무·광석: 자동 채집\n② 레일 계획 → 금색 끝점 옆 칸 연결\n③ 동물 → 청사진: 자동 시공\n지도: 드래그 이동 · 휠/두 손가락 확대·축소\n일시정지 중에도 명령·계획 가능";
            FitHeaderText(introBody, 19, 22);
            var chooseStage = Button("Choose stage", panel.transform, "철도 지도에서 단계 선택", host.ShowStageSelection, Panel, out _);
            HeaderRect(chooseStage.GetComponent<RectTransform>(), 0, 1, 352, 72, 22);
            var ready = Button("Prepare", panel.transform, "준비하며 둘러보기", () => introPanel.SetActive(false), Panel, out _);
            HeaderRect(ready.GetComponent<RectTransform>(), 0, 1, 436, 88, 22);
            var start = Button("Depart", panel.transform, "출발하기", () => {
                introPanel.SetActive(false);
                if (host.Game.Config.IsTutorial) host.FocusTutorialTarget();
                else host.TogglePause();
            }, NightHudTheme.Teal, out introStartLabel);
            HeaderRect(start.GetComponent<RectTransform>(), 0, 1, 536, 88, 22);
            ActionIcon(start, introStartLabel, GameArt.Get(GameSprite.Locomotive));
            trims[start.GetComponent<Image>()].color = NightHudTheme.Mint;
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
            var veil = Box("Result overlay", safeRoot, new Color(0.025f, 0.06f, 0.07f, 0.85f)); Stretch(veil.rectTransform); resultPanel = veil.gameObject;
            var card = FramedBox("Result card", veil.transform, Dark, NightHudTheme.Brass);
            resultCard = card.rectTransform;
            CenterCard(card.rectTransform, 384);
            resultTitle = Label("Result title", card.transform, 34, Gold);
            HeaderRect(resultTitle.rectTransform, 0, 1, 24, 64, 24);
            FitHeaderText(resultTitle, 24, 34);
            resultBody = Label("Result details", card.transform, 23, Cream);
            HeaderRect(resultBody.rectTransform, 0, 1, 104, 148, 24);
            FitHeaderText(resultBody, 20, 23);
            var restart = Button("Restart", card.transform, "같은 단계 다시 도전", host.Restart, Panel, out restartLabel);
            HeaderRect(restart.GetComponent<RectTransform>(), 0, 1, 276, 88, 24);
            var chooseStage = Button("Return to workshop", card.transform, "정비소로", host.ShowWorkshop, Panel, out _);
            HeaderRect(chooseStage.GetComponent<RectTransform>(), 0, 1, 376, 88, 24);
            nextStageButton = Button("Next stage", card.transform, "다음 스테이지 ▶", host.NextStage, NightHudTheme.Teal, out _);
            HeaderRect(nextStageButton.GetComponent<RectTransform>(), 0, 1, 476, 88, 24);
            resultPanel.SetActive(false);
        }

        public void ShowToast(string message) { toast.text = message; toastUntil = Time.unscaledTime + 3f; }
        public void ResetView() { introPanel.SetActive(true); resultPanel.SetActive(false); toastUntil = 0; Render(); }

        public void ShowStageSelection()
        {
            mapFromWorkshop = WorkshopOpen;
            workshop.Hide();
            safeRoot.gameObject.SetActive(false);
            stageSelection.Show();
        }

        public void CloseStageSelection()
        {
            if (mapFromWorkshop) ShowWorkshop();
            else ShowGameplay();
        }

        public void ShowWorkshop()
        {
            stageSelection.Hide();
            safeRoot.gameObject.SetActive(false);
            workshop.Show();
        }

        public void ShowGameplay()
        {
            stageSelection.Hide();
            workshop.Hide();
            mapFromWorkshop = false;
            safeRoot.gameObject.SetActive(true);
            Render();
        }

        public void BeginSelectedTutorial()
        {
            introPanel.SetActive(false);
            Render();
            host.FocusTutorialTarget();
        }

        public void Render()
        {
            RefreshSafeArea();
            if (MenuOpen) return;
            var g = host.Game;
            if (g.Phase != GamePhase.Ready) introPanel.SetActive(false);
            bool tutorial = g.Config.IsTutorial;
            tutorialPanel.SetActive(tutorial && !g.Finished && !introPanel.activeSelf);
            if (tutorialPanel.activeSelf) tutorialText.text = TutorialGuide.Instruction(g, host.Planning);
            HeaderRect(planningBar.GetComponent<RectTransform>(), 0, 1, HeaderHeight + (tutorial ? 168 : 12), 172, 12);
            gameTitle.text = $"기찻길 동물들 · {host.StageNumber}/{StageCatalog.Count}";
            if (introPanel.activeSelf)
            {
                introTitle.text = $"{host.StageNumber}단계 · {StageCatalog.Layout(host.StageNumber).title}";
                stageDetails.text = tutorial ? "나무와 광석을 모아 첫 철도를 만들어요!\n기차 속도는 일반 스테이지와 같아요.\n정차 시간 제한 없이 천천히 연습하세요." : $"전체 {StageCatalog.Count}단계 · 클리어 {host.ClearedStages}단계\n" +
                    $"연결 경로 예시 {g.Map.SuggestedNewRails}칸 · 정차 여유 {g.Config.stopAllowance:0}초\n" + StageCatalog.Tip(host.StageNumber);
                introStartLabel.text = tutorial ? "튜토리얼 시작" : "출발하기";
                introBody.text = tutorial ? "① 비버에게 나무 채집 맡기기\n② 곰에게 광석 채집 맡기기\n③ 오른쪽으로 역까지 레일 계획\n④ 너구리에게 시공 맡기고 출발\n‘목표 보기’를 누르면 위치를 알려줘요." :
                    "① 동물 → 나무·광석: 자동 채집\n② 레일 계획 → 금색 끝점 옆 칸 연결\n③ 동물 → 청사진: 자동 시공\n지도: 드래그 이동 · 휠/두 손가락 확대·축소\n일시정지 중에도 명령·계획 가능";
            }
            string clock = $"{Mathf.FloorToInt(g.Elapsed / 60):00}:{Mathf.FloorToInt(g.Elapsed % 60):00}";
            string phaseName = g.Phase == GamePhase.Ready ? "출발 준비" : g.Phase == GamePhase.Paused ? "일시정지 · 명령 가능" : g.Finished ? "여행 종료" : "숲길 운행 중";
            if (g.Phase == GamePhase.Running && g.RouteComplete)
                phaseName = g.FastTrainEnabled ? $"목적지로 {g.CompletedRouteSpeedMultiplier:0.#}배속" : "선로 연결 완료";
            if (g.Phase == GamePhase.Running && g.TrainArrived)
                phaseName = $"기차 도착 · 집결 {g.CrewAtStation}/{g.Animals.Count}";
            if (g.Phase == GamePhase.Paused && g.StationAssemblyStarted)
                phaseName = "일시정지 · 정거장 집결";
            phase.text = phaseName + "  /  " + clock;
            woodStock.text = $"목재  {g.Wood}";
            oreStock.text = $"광석  {g.Ore}";
            railStock.text = $"레일  {g.RailStock}";
            craft.text = g.CraftStatus;
            craftDetails.text = $"자동 제작: 목재 {g.Config.woodPerRail} + 광석 {g.Config.orePerRail} → 레일 1 ({g.Config.craftSeconds:0.#}초)  ·  운반 {g.CarriedRails}";
            craftProgress.fillAmount = g.Crafting ? Mathf.Clamp01(g.CraftProgress) : 0;
            pauseLabel.text = g.Phase == GamePhase.Ready ? "출발 ▶" : g.Phase == GamePhase.Paused ? "재개 ▶" : "일시정지 Ⅱ";
            planLabel.text = host.Planning ? "계획 완료 ✓" : "레일 계획";
            planSurface.color = host.Planning ? new Color(0.32f, 0.24f, 0.10f) : NightHudTheme.Blue;
            trims[planSurface].color = host.Planning ? Gold : new Color(0.38f, 0.78f, 0.90f);
            bool showTrainSpeed = g.RouteComplete && !g.Finished && !g.TrainArrived;
            planSurface.gameObject.SetActive(!g.RouteComplete);
            fastTrainButton.gameObject.SetActive(showTrainSpeed);
            fastTrainButton.interactable = g.Phase == GamePhase.Running || g.Phase == GamePhase.Paused;
            fastTrainLabel.text = g.FastTrainEnabled ? "기차 기본 속도" : $"기차 {g.CompletedRouteSpeedMultiplier:0.#}배속";
            fastTrainSurface.color = g.FastTrainEnabled ? new Color(0.32f, 0.24f, 0.10f) : NightHudTheme.Teal;
            trims[fastTrainSurface].color = g.FastTrainEnabled ? Gold : NightHudTheme.Mint;
            pauseSurface.color = g.Phase == GamePhase.Running ? Panel : NightHudTheme.Teal;
            trims[pauseSurface].color = g.Phase == GamePhase.Running ? NightHudTheme.Brass : NightHudTheme.Mint;
            phase.color = g.Phase == GamePhase.Paused ? NightHudTheme.Mint : Muted;
            planningBar.SetActive(host.Planning && !g.RouteComplete && !g.Finished);
            planInfo.text = $"경로 끝의 인접 칸을 선택하세요\n미완성 {g.PendingCount}칸 · 추가 필요 {Mathf.Max(0, g.PendingCount - g.RailStock - g.CarriedRails)}개";
            bool alert = !tutorial && !g.Finished && !g.RouteComplete && g.SafeSeconds <= g.Config.warningSeconds;
            warningBackground.gameObject.SetActive(alert);
            HeaderRect(warningBackground.rectTransform, 0, 1, host.Planning ? HeaderHeight + 196 : HeaderHeight + 12, 76, 12);
            if (alert)
            {
                warning.text = g.TrainStopped ? $"기차 정차! 레일을 이어 주세요\n남은 정차 여유 {g.StopRemaining:0.0}초" : $"레일 끝까지 약 {g.SafeSeconds:0}초\n정차 여유 {g.StopRemaining:0.0}초";
                warningBackground.color = g.TrainStopped ? new Color(0.27f, 0.11f, 0.09f) : new Color(0.22f, 0.15f, 0.08f);
                warning.color = warningTrim.color = g.TrainStopped ? NightHudTheme.Danger : Gold;
            }
            for (int i = 0; i < g.Animals.Count; i++)
            {
                var a = g.Animals[i]; bool selected = host.Selected.Contains(i);
                cards[i].color = selected ? new Color(0.08f, 0.24f, 0.22f) : Panel;
                trims[cards[i]].color = selected ? NightHudTheme.Mint : NightHudTheme.Brass;
                selectionGlows[i].gameObject.SetActive(selected);
                animalNames[i].text = a.Definition.displayName;
                animalNames[i].color = selected ? NightHudTheme.Mint : Cream;
                animalStates[i].text = a.IsStunned ? $"스턴 {a.StunRemaining:0.0}초" : CardState(a.State);
                animalStates[i].color = a.IsStunned ? NightHudTheme.Danger : NightHudTheme.Mint;
                animalCargo[i].text = a.CargoCount > 0 ? $"{Labels.ItemName(a.CargoKind)} {a.CargoCount}개" : "빈 가방";
                cargoIcons[i].sprite = a.CargoCount > 0 ? ItemIcon(a.CargoKind) : null;
                cargoIcons[i].enabled = cargoIcons[i].sprite != null;
                animalReasons[i].text = a.Reason;
                workFills[i].fillAmount = a.IsStunned ? a.StunFraction : Mathf.Clamp01(a.Progress);
                workFills[i].color = a.IsStunned ? NightHudTheme.Danger : NightHudTheme.Mint;
            }
            if (Time.unscaledTime > toastUntil)
                toast.text = g.StationAssemblyStarted && !g.Finished ?
                    $"정거장 집결 {g.CrewAtStation}/{g.Animals.Count} · " +
                    (g.TrainArrived ? "기차가 친구들을 기다립니다" : g.FastTrainEnabled ? "기차 배속 운행 중" : $"기차 {g.CompletedRouteSpeedMultiplier:0.#}배속 선택 가능") :
                    g.RouteComplete && !g.Finished ?
                    (g.FastTrainEnabled ? $"기차 {g.CompletedRouteSpeedMultiplier:0.#}배속 선택 중 · 기본 속도로 전환 가능" : $"선로 연결 완료! ‘기차 {g.CompletedRouteSpeedMultiplier:0.#}배속’으로 빠르게 도착하세요") :
                    host.Planning ? "정거장 앞은 왼쪽 → 오른쪽으로 연결\n청사진은 동물이 시공해야 완성됩니다." :
                    host.Selected.Count == 0 ? "동물 선택 · 드래그로 지도 이동\n휠·두 손가락으로 확대·축소" : "땅: 이동 · 자원: 채집\n청사진: 시공 · 기차: 반납";
            resultPanel.SetActive(g.Finished);
            if (g.Finished)
            {
                introPanel.SetActive(false);
                bool won = g.Phase == GamePhase.Won;
                bool final = won && !host.HasNextStage;
                nextStageButton.gameObject.SetActive(won && host.HasNextStage);
                CenterCard(resultCard, won && host.HasNextStage ? 584 : 484);
                resultTitle.text = tutorial && won ? "튜토리얼 완료!" : final ? "60단계 여행을 모두 마쳤어요!" : won ? $"{host.StageNumber}단계 클리어!" : $"{host.StageNumber}단계 · 다시 도전해요";
                resultBody.text = (tutorial && won ? "채집·제작·시공을 배웠어요!\n2단계부터 정차 시간 제한이 생깁니다." : final ? "동물 친구들과 모든 역에 도착했습니다!\n진행도가 저장되었습니다." : won ?
                    $"{host.StageNumber + 1}단계가 열렸습니다.\n다음 단계에서 새로운 숲길을 만나요." :
                    "레일 부족 정차 여유를 모두 사용했습니다.\n일시정지로 다음 작업을 준비해 보세요.") +
                    $"\n진행 시간  {clock}    새 레일  {g.NewRailsBuilt}칸";
                restartLabel.text = "같은 단계 다시 도전";
            }
            ApplyWorldViewport();
        }

        void ApplyWorldViewport()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            float scale = Screen.width / ReferenceWidth;
            float bottom = safe.yMin + BottomHeight * scale;
            float tutorialHeight = tutorialPanel.activeSelf ? 156 : 0;
            float planningHeight = planningBar.activeSelf ? 184 : 0;
            float top = safe.yMax - (HeaderHeight + tutorialHeight + planningHeight) * scale;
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
            Rect area = Screen.safeArea;
            if (area == lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafeArea = area;
            safeRoot.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            theme?.Dispose();
        }
    }
}
