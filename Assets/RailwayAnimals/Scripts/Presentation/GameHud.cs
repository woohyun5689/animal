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
        DepartureCountdown countdown;
        TouchImpactView touchEffects;
        bool mapFromWorkshop;
        public bool StageSelectionOpen => stageSelection != null && stageSelection.gameObject.activeSelf;
        public bool WorkshopOpen => workshop != null && workshop.gameObject.activeSelf;
        public bool MenuOpen => StageSelectionOpen || WorkshopOpen;
        public bool GameplayMenuOpen => gameplayMenu != null && gameplayMenu.activeSelf;
        RectTransform safeRoot;
        CanvasGroup gameplayInteraction;
        Rect lastSafeArea;
        Text woodStock, oreStock, railStock, craft, craftDetails, phase, warning, planInfo, toast, pauseLabel, planLabel;
        Text resultTitle, resultBody, resultRewards, gameTitle, restartLabel, resultWorkshopCaption;
        GameObject resultRewardPanel;
        Text tutorialText;
        GameObject tutorialPanel;
        Button nextStageButton;
        Button undoPlanButton, cancelPlanButton;
        RectTransform resultCard;
        Text fastTrainLabel;
        Button fastTrainButton;
        Image warningBackground, craftProgress;
        Image warningTrim, pauseSurface, planSurface;
        Image fastTrainSurface, restartSurface, resultWorkshopSurface;
        GameObject planningBar, resultPanel, gameplayMenu, toastPanel;
        readonly List<Text> animalNames = new List<Text>();
        readonly List<Text> animalStates = new List<Text>();
        readonly List<Text> animalDetails = new List<Text>();
        readonly List<Text> animalCargo = new List<Text>();
        readonly List<Text> animalReasons = new List<Text>();
        readonly List<Image> cards = new List<Image>();
        readonly List<Image> workFills = new List<Image>();
        readonly List<Image> cargoIcons = new List<Image>();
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
            countdown = new DepartureCountdown(safeRoot, font);
            stageSelection = Rect("Stage selection screen", transform).gameObject.AddComponent<StageSelectionView>();
            stageSelection.Initialize(host, font, theme);
            stageSelection.Hide();
            workshop = Rect("Workshop lobby", transform).gameObject.AddComponent<WorkshopView>();
            workshop.Initialize(host, font, theme);
            touchEffects = TouchImpactView.Create(transform);
            touchEffects.SetEffectsEnabled(MenuOpen);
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
        static string CardState(WorkState state)
        {
            // Keep the portrait-side label readable with either three or four cards.
            // Cargo and longer task explanations are available in the menu.
            switch (state)
            {
                case WorkState.Depositing: return "반납 이동";
                case WorkState.Fetching: return "레일 수령";
                case WorkState.WaitingResource: return "자리 대기";
                case WorkState.WaitingBuild: return "순서 대기";
                case WorkState.WaitingPlan: return "계획 대기";
                case WorkState.StationBound: return "역 이동";
                case WorkState.AtStation: return "집결 완료";
                default: return Labels.State(state);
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
            woodStock = StockCard(r, "Wood stock", 0, Item.Wood);
            oreStock = StockCard(r, "Ore stock", 1, Item.Ore);
            railStock = StockCard(r, "Rail stock", 2, Item.Rail);
            var menu = Button("Gameplay menu", r, "메뉴", host.ShowGameplayMenu, HudSurface.Card, out _);
            HeaderRect(menu.GetComponent<RectTransform>(), 0.6f, 0.8f, 8, 88, 6);
            var pause = Button("Pause", r, "출발", host.TogglePause, HudSurface.Primary, out pauseLabel);
            pauseSurface = pause.GetComponent<Image>();
            HeaderRect(pause.GetComponent<RectTransform>(), 0.8f, 1, 8, 88, 6);
            FitHeaderText(pauseLabel, 18, 22);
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
            HeaderRect(card.rectTransform, index * 0.2f, (index + 1) * 0.2f, 8, 88, 6);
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
            var plan = Button("Plan rails", r, "레일 계획", host.TogglePlanning, HudSurface.Card, out planLabel);
            planSurface = plan.GetComponent<Image>();
            HeaderRect(plan.GetComponent<RectTransform>(), 0.75f, 1, 8, 96, 6);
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
            var focus = Button("Tutorial target", panel.transform, "목표\n보기", host.FocusTutorialTarget, HudSurface.Selected, out _);
            HeaderRect(focus.GetComponent<RectTransform>(), 0.82f, 1, 20, 88, 8);
            tutorialPanel.SetActive(false);
        }

        void BuildGameplayMenu()
        {
            var veil = Box("Gameplay details and controls", safeRoot, NightHudTheme.Veil);
            Stretch(veil.rectTransform);
            gameplayMenu = veil.gameObject;
            var card = FramedBox("Gameplay menu card", veil.transform, HudSurface.Panel);
            int count = host.Game.Animals.Count;
            CenterCard(card.rectTransform, 528 + count * 72);
            gameTitle = Label("Stage title", card.transform, 30, Cream);
            HeaderRect(gameTitle.rectTransform, 0, 0.8f, 20, 44, 24);
            FitHeaderText(gameTitle, 22, 30);
            phase = Label("Phase and elapsed time", card.transform, 20, Muted);
            HeaderRect(phase.rectTransform, 0, 0.8f, 68, 48, 24);
            FitHeaderText(phase, 16, 20);
            var close = Button("Close gameplay menu", card.transform, "닫기", CloseGameplayMenu, HudSurface.Card, out _);
            HeaderRect(close.GetComponent<RectTransform>(), 0.82f, 1, 12, 80, 12);
            craft = Label("Rail crafting status", card.transform, 22, NightHudTheme.Mint);
            HeaderRect(craft.rectTransform, 0, 1, 124, 32, 24);
            FitHeaderText(craft, 18, 22);
            craftDetails = Label("Rail crafting recipe", card.transform, 20, Muted);
            HeaderRect(craftDetails.rectTransform, 0, 1, 164, 48, 24);
            FitHeaderText(craftDetails, 17, 20);
            craftProgress = ProgressBar(card.transform, 218, 8, 24);
            for (int i = 0; i < count; i++)
            {
                var row = Rect("Crew details " + i, card.transform);
                HeaderRect(row, 0, 1, 244 + i * 72, 64, 24);
                var detail = Label("Name and task", row, 22, Cream);
                HeaderRect(detail.rectTransform, 0, 0.66f, 0, 32, 0);
                FitHeaderText(detail, 18, 22); animalDetails.Add(detail);
                var cargo = Label("Cargo", row, 21, Cream);
                HeaderRect(cargo.rectTransform, 0.72f, 1, 0, 32, 0);
                FitHeaderText(cargo, 17, 21); animalCargo.Add(cargo);
                var cargoIcon = Icon("Carried item", row, null, Vector2.zero, new Vector2(26, 26));
                Position(cargoIcon.rectTransform, new Vector2(0.66f, 1), new Vector2(0, 1), new Vector2(0, -3), new Vector2(26, 26));
                cargoIcons.Add(cargoIcon);
                var reason = Label("Task detail", row, 18, Muted);
                HeaderRect(reason.rectTransform, 0, 1, 34, 28, 0);
                FitHeaderText(reason, 16, 18); animalReasons.Add(reason);
            }
            float actionsTop = 256 + count * 72;
            var all = Button("Select all", card.transform, "전체 선택", () => { CloseGameplayMenu(); host.SelectAll(); }, HudSurface.Card, out _);
            HeaderRect(all.GetComponent<RectTransform>(), 0, 0.5f, actionsTop, 88, 12);
            var clear = Button("Clear selection", card.transform, "선택 해제", () => { CloseGameplayMenu(); host.ClearSelection(); }, HudSurface.Card, out _);
            HeaderRect(clear.GetComponent<RectTransform>(), 0.5f, 1, actionsTop, 88, 12);
            var focus = Button("Focus train", card.transform, "기차로 이동", () => { CloseGameplayMenu(); host.View.FocusTrain(); }, HudSurface.Card, out _);
            HeaderRect(focus.GetComponent<RectTransform>(), 0, 0.5f, actionsTop + 100, 88, 12);
            var workshopButton = Button("Workshop", card.transform, "정비소", host.ShowWorkshop, HudSurface.Card, out _);
            HeaderRect(workshopButton.GetComponent<RectTransform>(), 0.5f, 1, actionsTop + 100, 88, 12);
            var help = Label("Touch controls", card.transform, 20, Muted, TextAnchor.MiddleCenter);
            HeaderRect(help.rectTransform, 0, 1, actionsTop + 200, 56, 24);
            help.text = "동물 선택 → 땅: 이동 · 자원: 채집 · 청사진: 시공\n기차: 반납 · 드래그: 지도 이동 · 두 손가락/휠: 확대·축소";
            FitHeaderText(help, 16, 20);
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
            var card = FramedBox("Result card", veil.transform, HudSurface.Panel);
            resultCard = card.rectTransform;
            CenterCard(card.rectTransform, 384);
            resultTitle = Label("Result title", card.transform, 34, Gold);
            HeaderRect(resultTitle.rectTransform, 0, 1, 24, 64, 24);
            FitHeaderText(resultTitle, 24, 34);
            resultBody = Label("Result details", card.transform, 23, Cream);
            HeaderRect(resultBody.rectTransform, 0, 1, 104, 148, 24);
            FitHeaderText(resultBody, 20, 23);
            var rewards = FramedBox("Clear rewards", card.transform, HudSurface.Card);
            HeaderRect(rewards.rectTransform, 0, 1, 264, 104, 24);
            resultRewardPanel = rewards.gameObject;
            resultRewards = Label("Earned equipment and materials", rewards.transform, 22, NightHudTheme.Mint);
            HeaderRect(resultRewards.rectTransform, 0, 1, 8, 88, 12);
            FitHeaderText(resultRewards, 18, 22);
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

        public void ShowStageSelection()
        {
            CloseGameplayMenu();
            mapFromWorkshop = WorkshopOpen;
            workshop.Hide();
            safeRoot.gameObject.SetActive(false);
            stageSelection.Show();
            touchEffects.SetEffectsEnabled(true);
        }

        public void CloseStageSelection()
        {
            if (mapFromWorkshop) ShowWorkshop();
            else ShowGameplay();
        }

        public void HandleMenuBack()
        {
            if (StageSelectionOpen) CloseStageSelection();
            else if (WorkshopOpen) workshop.GoBack();
        }

        public void ShowWorkshop()
        {
            CloseGameplayMenu();
            stageSelection.Hide();
            safeRoot.gameObject.SetActive(false);
            workshop.Show();
            touchEffects.SetEffectsEnabled(true);
        }

        public void ShowGameplay()
        {
            CloseGameplayMenu();
            touchEffects.SetEffectsEnabled(false);
            stageSelection.Hide();
            workshop.Hide();
            mapFromWorkshop = false;
            safeRoot.gameObject.SetActive(true);
            Render();
        }

        public void BeginSelectedTutorial()
        {
            Render();
            host.FocusTutorialTarget();
        }

        public void Render()
        {
            RefreshSafeArea();
            if (MenuOpen) return;
            var g = host.Game;
            bool tutorial = g.Config.IsTutorial;
            gameplayInteraction.interactable = !host.CountingDown;
            countdown.Render(host.CountdownElapsed, $"{host.StageNumber}단계 · {StageCatalog.Layout(host.StageNumber).title}", tutorial);
            tutorialPanel.SetActive(tutorial && !g.Finished && !host.CountingDown);
            if (tutorialPanel.activeSelf) tutorialText.text = TutorialGuide.Instruction(g, host.Planning);
            HeaderRect(planningBar.GetComponent<RectTransform>(), 0, 1,
                HeaderHeight + 8 + (tutorialPanel.activeSelf ? TutorialHeight + 8 : 0), PlanningHeight, 8);
            gameTitle.text = $"{host.StageNumber}단계 · 숲길 여행";
            string clock = $"{Mathf.FloorToInt(g.Elapsed / 60):00}:{Mathf.FloorToInt(g.Elapsed % 60):00}";
            string phaseName = g.Phase == GamePhase.Ready ? "출발 준비" : g.Phase == GamePhase.Paused ? "일시정지 · 닫은 뒤 재개" : g.Finished ? "여행 종료" : "숲길 운행 중";
            if (g.Phase == GamePhase.Running && g.RouteComplete)
                phaseName = g.FastTrainEnabled ? $"목적지로 {g.CompletedRouteSpeedMultiplier:0.#}배속" : "선로 연결 완료";
            if (g.Phase == GamePhase.Running && g.TrainArrived)
                phaseName = $"기차 도착 · 집결 {g.CrewAtStation}/{g.Animals.Count}";
            if (g.Phase == GamePhase.Paused && g.StationAssemblyStarted)
                phaseName = "일시정지 · 정거장 집결";
            phase.text = phaseName + "  /  " + clock + "\n" +
                (tutorial ? "튜토리얼 · 정차 제한 없음" : $"정차 여유 {g.StopRemaining:0.0}초");
            woodStock.text = g.Wood.ToString();
            oreStock.text = g.Ore.ToString();
            railStock.text = g.RailStock.ToString();
            craft.text = g.ProductionStatus;
            craftDetails.text = $"재고 목재 {g.Wood} · 광석 {g.Ore} · 레일 {g.RailStock} (운반 {g.CarriedRails})\n" +
                $"자동 제작: 목재 {g.Config.woodPerRail} + 광석 {g.Config.orePerRail} → 레일 1 · {g.Config.craftSeconds:0.#}초";
            craftProgress.fillAmount = g.Crafting ? Mathf.Clamp01(g.CraftProgress) : 0;
            pauseLabel.text = g.Phase == GamePhase.Ready ? "출발 ▶" : g.Phase == GamePhase.Paused ? "재개 ▶" : "일시정지";
            bool planningBlocked = host.RailPlanningBlocked;
            planLabel.text = host.Planning ? "계획\n완료 ✓" : planningBlocked ? "확대 후\n계획" : "레일\n계획";
            theme.ButtonFace(planSurface, planLabel, host.Planning ? HudSurface.Primary : HudSurface.Card);
            bool showTrainSpeed = g.RouteComplete && !g.Finished;
            planSurface.gameObject.SetActive(!g.RouteComplete);
            fastTrainButton.gameObject.SetActive(showTrainSpeed);
            fastTrainButton.interactable = !g.TrainArrived && (g.Phase == GamePhase.Running || g.Phase == GamePhase.Paused);
            fastTrainLabel.text = g.TrainArrived ? $"집결\n{g.CrewAtStation}/{g.Animals.Count}" :
                g.FastTrainEnabled ? "기차\n기본 속도" : $"기차\n{g.CompletedRouteSpeedMultiplier:0.#}배속";
            theme.ButtonFace(fastTrainSurface, fastTrainLabel, g.FastTrainEnabled ? HudSurface.Selected : HudSurface.Card);
            trims[fastTrainSurface].color = g.FastTrainEnabled ? NightHudTheme.Mint : Color.clear;
            theme.ButtonFace(pauseSurface, pauseLabel,
                g.Phase == GamePhase.Ready || g.Phase == GamePhase.Paused ? HudSurface.Primary : HudSurface.Card);
            phase.color = g.Phase == GamePhase.Paused ? NightHudTheme.Mint : Muted;
            planningBar.SetActive(host.Planning && !g.RouteComplete && !g.Finished && !host.CountingDown);
            undoPlanButton.interactable = cancelPlanButton.interactable = g.PendingCount > 0 && !g.Finished;
            planInfo.text = planningBlocked ? "지도를 확대해 주세요\n청사진은 유지됩니다" :
                $"미완성 {g.PendingCount}칸 · 레일 {Mathf.Max(0, g.RailDemand - g.RailStock - (g.Crafting ? 1 : 0))}개 필요\n끝점 옆 칸을 선택하세요";
            bool alert = !tutorial && g.Phase == GamePhase.Running && !g.RouteComplete && g.SafeSeconds <= g.Config.warningSeconds;
            warningBackground.gameObject.SetActive(alert);
            HeaderRect(warningBackground.rectTransform, 0, 1,
                HeaderHeight + 8 + (tutorialPanel.activeSelf ? TutorialHeight + 8 : 0) +
                (planningBar.activeSelf ? PlanningHeight + 8 : 0), WarningHeight, 8);
            if (alert)
            {
                warning.text = g.TrainStopped ? $"기차 정차 · 남은 여유 {g.StopRemaining:0.0}초" : $"선로 끝 {g.SafeSeconds:0}초 · 정차 여유 {g.StopRemaining:0.0}초";
                warning.color = warningTrim.color = g.TrainStopped ? NightHudTheme.Danger : Gold;
            }
            for (int i = 0; i < g.Animals.Count; i++)
            {
                var a = g.Animals[i]; bool selected = host.Selected.Contains(i);
                theme.PaintSurface(cards[i], selected ? HudSurface.Selected : HudSurface.Card);
                trims[cards[i]].color = selected ? NightHudTheme.Mint : Color.clear;
                selectionGlows[i].gameObject.SetActive(selected);
                animalNames[i].text = a.Definition.displayName;
                animalNames[i].color = selected ? NightHudTheme.Mint : Cream;
                animalStates[i].text = a.IsStunned ? $"스턴 {Mathf.CeilToInt(a.StunRemaining)}" : CardState(a.State);
                animalStates[i].color = a.IsStunned ? NightHudTheme.Danger : NightHudTheme.Mint;
                animalDetails[i].text = a.Definition.displayName + " · " +
                    (a.IsStunned ? $"스턴 {a.StunRemaining:0.0}초" : Labels.State(a.State));
                animalDetails[i].color = selected ? NightHudTheme.Mint : Cream;
                animalCargo[i].text = a.CargoCount > 0 ? $"{Labels.ItemName(a.CargoKind)} {a.CargoCount}개" : "빈 가방";
                cargoIcons[i].sprite = a.CargoCount > 0 ? ItemIcon(a.CargoKind) : null;
                cargoIcons[i].enabled = cargoIcons[i].sprite != null;
                animalReasons[i].text = a.Reason;
                workFills[i].fillAmount = a.IsStunned ? a.StunFraction : Mathf.Clamp01(a.Progress);
                workFills[i].color = a.IsStunned ? NightHudTheme.Danger : NightHudTheme.Mint;
            }
            toastPanel.SetActive(Time.unscaledTime < toastUntil && !g.Finished && !host.CountingDown && !GameplayMenuOpen);
            resultPanel.SetActive(g.Finished);
            if (g.Finished)
            {
                bool won = g.Phase == GamePhase.Won;
                bool final = won && host.CampaignComplete;
                theme.ButtonFace(restartSurface, restartLabel, won ? HudSurface.Card : HudSurface.Primary);
                theme.ButtonFace(resultWorkshopSurface, resultWorkshopCaption,
                    won && !host.HasNextStage ? HudSurface.Primary : HudSurface.Card);
                nextStageButton.gameObject.SetActive(won && host.HasNextStage);
                float rewardSpace = won ? 116 : 0;
                CenterCard(resultCard, (won && host.HasNextStage ? 584 : 484) + rewardSpace);
                HeaderRect(restartSurface.rectTransform, 0, 1, 276 + rewardSpace, 88, 24);
                HeaderRect(resultWorkshopSurface.rectTransform, 0, 1, 376 + rewardSpace, 88, 24);
                HeaderRect(nextStageButton.GetComponent<RectTransform>(), 0, 1, 476 + rewardSpace, 88, 24);
                resultRewardPanel.SetActive(won);
                if (won)
                {
                    int item = host.LastEquipmentReward;
                    resultRewards.text = item >= 0 ? "완주 보상: " + WorkshopProgress.EquipmentName(item) + " +1\n" +
                        WorkshopProgress.EquipmentEffect(item) + " · 정비소에서 장착하세요" : "";
                }
                resultTitle.text = final ? "60단계 여행을 모두 마쳤어요!" : tutorial && won ? "튜토리얼 완료!" : won ? $"{host.StageNumber}단계 클리어!" : $"{host.StageNumber}단계 · 다시 도전해요";
                resultBody.text = (final ? "동물 친구들과 모든 역에 도착했습니다!\n진행도가 저장되었습니다." : tutorial && won ? "채집·제작·시공을 배웠어요!\n2단계부터 정차 시간 제한이 생깁니다." : won ?
                    $"완료한 단계 {host.ClearedStages} / {StageCatalog.Count}\n" + (host.HasNextStage ? "다음 단계에서 새로운 숲길을 만나요." : "정비소의 난이도 선택에서 남은 역을 찾아보세요.") :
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
            Rect area = Screen.safeArea;
            if (area == lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafeArea = area;
            safeRoot.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            countdown?.Dispose();
            theme?.Dispose();
        }
    }
}
