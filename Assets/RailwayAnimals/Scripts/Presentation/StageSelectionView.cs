using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // A presentation-only campaign map. Previewing a stop never creates a simulation
    // or changes saved progress; GameBootstrap validates the final stage selection.
    public sealed class StageSelectionView : MonoBehaviour
    {
        const int StopsPerChapter = 10;
        const float Width = 720, Height = 1280;
        static readonly Vector2[] Stops = {
            new Vector2(200, 858), new Vector2(430, 728),
            new Vector2(500, 650), new Vector2(515, 570),
            new Vector2(320, 505), new Vector2(457, 440),
            new Vector2(541, 366), new Vector2(377, 314),
            new Vector2(485, 260), new Vector2(598, 211)
        };
        GameBootstrap host;
        Font font;
        NightHudTheme theme;
        MenuAtmosphereView atmosphere;
        RectTransform safe, page;
        Text chapterTitle, chapterCount, selectionTitle, selectionState, selectionTip, startCaption, recordSummary;
        GameObject detailPanel;
        Button previous, next, start, freshStart;
        readonly Image[] rims = new Image[StopsPerChapter];
        readonly Image[] surfaces = new Image[StopsPerChapter];
        readonly Text[] numbers = new Text[StopsPerChapter];
        readonly Text[] states = new Text[StopsPerChapter];
        int chapter, selected;
        int ChapterCount => (StageCatalog.Count + StopsPerChapter - 1) / StopsPerChapter;
        int LastUnlockedChapter => (host.HighestUnlockedStage - 1) / StopsPerChapter;

        public void Initialize(GameBootstrap owner, Font koreanFont, NightHudTheme sharedTheme)
        {
            host = owner; font = koreanFont; theme = sharedTheme;
            Stretch((RectTransform)transform);
            var blocker = gameObject.AddComponent<Image>();
            blocker.color = NightHudTheme.Backdrop;
            // This opaque full-screen graphic also intercepts input in unsafe margins.
            blocker.raycastTarget = true;
            safe = MakeRect("Stage map safe area", transform);
            page = MakeRect("Portrait campaign map", safe);
            page.anchorMin = page.anchorMax = page.pivot = Vector2.one * 0.5f;
            page.sizeDelta = new Vector2(Width, Height);
            var art = MakeRect("Night railway background", page).gameObject.AddComponent<RawImage>();
            Stretch(art.rectTransform);
            art.texture = Resources.Load<Texture2D>("Art/StageSelection-NightRailway-v1");
            art.color = art.texture != null ? Color.white : NightHudTheme.Backdrop;
            art.raycastTarget = false;
            atmosphere = MenuAtmosphereView.Create(page, MenuAtmosphere.StageMap);
            MenuRevealView.Attach(page.gameObject);
            BuildNavigation();
            BuildStops();
            BuildSelection();
            Show();
        }

        void BuildNavigation()
        {
            // Compact chapter navigation replaces the former full-width title panel.
            var chapterSign = Panel("Chapter navigator", page, new Rect(24, 24, 272, 168));
            chapterTitle = Caption("Chapter name", chapterSign.transform, "", new Rect(16, 12, 240, 44), 26);
            chapterTitle.fontStyle = FontStyle.Bold;
            chapterCount = Caption("Chapter number", chapterSign.transform, "", new Rect(96, 86, 80, 40), 22);
            previous = Action("Previous chapter", chapterSign.transform, "◀", new Rect(16, 68, 80, 80), () => ChangeChapter(-1), out _);
            next = Action("Next chapter", chapterSign.transform, "▶", new Rect(176, 68, 80, 80), () => ChangeChapter(1), out _);
            Action("Close stage map", page, "닫기", new Rect(608, 24, 88, 88), host.Hud.CloseStageSelection, out _);
            Action("Stage records", page, "기록·도전", new Rect(24, 212, 200, 88), () => ShowDetails(false), out _);
            Action("Travel guide", page, "여행 안내", new Rect(24, 312, 200, 88), () => ShowDetails(true), out _);
        }

        void BuildStops()
        {
            for (int i = 0; i < StopsPerChapter; i++)
            {
                int index = i;
                Vector2 point = Stops[i];
                var face = Panel("Station " + (i + 1), page,
                    new Rect(point.x - 38, point.y - 38, 76, 76), HudSurface.Card);
                face.raycastTarget = true;
                rims[i] = theme.Border(face, Color.clear, 1);
                surfaces[i] = face;
                var button = face.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                NightHudTheme.StyleButton(button);
                button.onClick.AddListener(() => { SelectStop(index); host.PlayUiClick(); });
                numbers[i] = Caption("Stage number", face.transform, "", new Rect(6, 4, 64, 45), 31);
                states[i] = Caption("Stage state", face.transform, "", new Rect(4, 47, 68, 22), 14);
            }
        }

        void BuildSelection()
        {
            var card = Panel("Selected station", page, new Rect(24, 906, 672, 350));
            MenuAtmosphereView.Create(card.transform, MenuAtmosphere.Frame, NightHudTheme.Mint);
            var emblem = MakeRect("Train emblem", card.transform).gameObject.AddComponent<Image>();
            At(emblem.rectTransform, new Rect(24, 24, 112, 74));
            emblem.sprite = GameArt.Get(GameSprite.Locomotive);
            emblem.preserveAspect = true; emblem.raycastTarget = false;
            selectionTitle = Caption("Selected stage", card.transform, "", new Rect(150, 12, 494, 50), 32, TextAnchor.MiddleLeft);
            selectionState = Caption("Selected status", card.transform, "", new Rect(150, 64, 494, 36), 22, TextAnchor.MiddleLeft);
            selectionState.color = NightHudTheme.Mint;
            selectionTip = Caption("Stage description", card.transform, "", new Rect(28, 104, 616, 72), 20);
            selectionTip.color = NightHudTheme.Muted;
            recordSummary = Caption("Personal best", card.transform, "", new Rect(28, 178, 616, 52), 20);
            recordSummary.color = NightHudTheme.Mint;
            start = Action("Enter selected stage", card.transform, "", new Rect(20, 242, 632, 88),
                () => host.EnterStage(selected), out startCaption);
            theme.ButtonFace(start.GetComponent<Image>(), startCaption, HudSurface.Primary);
            startCaption.fontSize = startCaption.resizeTextMaxSize = 30;
            freshStart = Action("Restart selected stage", card.transform, "새로 시작", new Rect(448, 242, 204, 88),
                () => host.StartFreshStage(selected), out _);
            freshStart.gameObject.SetActive(false);
        }

        public void Show() => Show(host.StageNumber);

        public void Show(int preferredStage)
        {
            CloseDetails();
            selected = Mathf.Clamp(preferredStage, 1, host.HighestUnlockedStage);
            chapter = (selected - 1) / StopsPerChapter;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Refresh();
            Layout();
        }

        public void Hide()
        {
            CloseDetails();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            gameObject.SetActive(false);
        }

        void ChangeChapter(int direction)
        {
            chapter = Mathf.Clamp(chapter + direction, 0, LastUnlockedChapter);
            int first = chapter * StopsPerChapter + 1;
            selected = Mathf.Min(host.HighestUnlockedStage, first + StopsPerChapter - 1);
            Refresh();
            atmosphere.SelectStation(Stops[selected - first], true);
        }

        void SelectStop(int index)
        {
            selected = chapter * StopsPerChapter + index + 1;
            Refresh();
            atmosphere.SelectStation(Stops[index], true);
        }

        void Refresh()
        {
            int first = chapter * StopsPerChapter + 1;
            // Stage one has a tutorial-specific title; stage two names its chapter.
            chapterTitle.text = StageCatalog.Chapter(Mathf.Min(first + 1, StageCatalog.Count));
            chapterTitle.color = JourneyChapterArt.Accent(first);
            chapterCount.text = $"{chapter + 1} / {ChapterCount}";
            previous.interactable = chapter > 0;
            next.interactable = chapter < LastUnlockedChapter;
            for (int i = 0; i < StopsPerChapter; i++)
            {
                int stage = first + i;
                surfaces[i].gameObject.SetActive(stage <= StageCatalog.Count);
                bool locked = stage > host.HighestUnlockedStage;
                bool cleared = host.IsStageCleared(stage);
                bool chosen = stage == selected;
                rims[i].color = chosen ? JourneyChapterArt.Accent(stage) : Color.clear;
                theme.PaintSurface(surfaces[i], chosen && !locked ? HudSurface.Selected : HudSurface.Card);
                numbers[i].text = stage.ToString();
                numbers[i].color = locked ? NightHudTheme.Muted : NightHudTheme.Cream;
                var record = host.StageRecord(stage);
                states[i].text = locked ? "잠김" : record != null && stage != 1 ? $"도전 {record.ChallengeCount}/3" :
                    cleared ? "완료 ✓" : chosen ? "선택됨" : stage == 1 ? "배우기" : "출발";
                states[i].color = cleared || (chosen && !locked) ? NightHudTheme.Mint : NightHudTheme.Muted;
            }
            bool available = selected <= host.HighestUnlockedStage;
            bool currentGame = selected == host.StageNumber && !host.Game.Finished && host.HasEnteredStage;
            bool offerRestart = currentGame;
            freshStart.gameObject.SetActive(offerRestart);
            At(start.GetComponent<RectTransform>(), new Rect(20, 242, offerRestart ? 416 : 632, 88));
            At(startCaption.rectTransform, new Rect(12, 8, offerRestart ? 392 : 608, 72));
            selectionTitle.text = $"{selected} · {StageCatalog.Layout(selected).title}";
            recordSummary.text = (selected == 1 ? "튜토리얼 · 정차 제한 없음" :
                $"누적 정차 여유 {StageCatalog.StoppingAllowance(selected):0.#}초") + "\n" +
                JourneyProgressText.Best(host.StageRecord(selected), selected == 1);
            StageReward reward = host.PreviewStageReward(selected);
            selectionState.text = !available ? "아직 열리지 않은 역" :
                $"보상 · 코인 {reward.Coins} · 목재 {reward.Wood} · 광석 {reward.Ore}";
            selectionTip.text = !available ? $"{host.HighestUnlockedStage}단계부터 차례대로 완료해 주세요." :
                currentGame ? (host.WorkshopChangesPending ? "계속하기는 기존 능력치를 유지합니다.\n‘새로 시작’은 현재 판을 초기화하고 변경을 적용해요." : "오른쪽 위 메뉴에서 출발·계속하기를 눌러요.\n‘새로 시작’은 현재 판을 초기화합니다.") :
                selected != host.StageNumber && host.HasEnteredStage && !host.Game.Finished ?
                "다른 단계를 시작하면 현재 플레이는 초기화됩니다.\n완료한 단계 기록은 유지됩니다." : RewardTip(selected);
            start.interactable = available;
            theme.ButtonFace(start.GetComponent<Image>(), startCaption, available ? HudSurface.Primary : HudSurface.Card);
            if (!available) startCaption.color = NightHudTheme.Muted;
            startCaption.text = !available ? "이전 단계를 먼저 완료해 주세요" : currentGame ? "플레이 화면으로" : selected == 1 ? "튜토리얼 시작  ▶" : "출발 준비  ▶";
            atmosphere.SelectStation(Stops[selected - first], false);
        }

        string RewardTip(int stage)
        {
            int goal = host.Workshop.growthGoal;
            if (!host.SupportsGrowthReplay(stage) || host.Workshop.GrowthGoalCoinCost(goal) == 0)
                return StageCatalog.Tip(stage);
            int clears = host.Workshop.ClearsForGrowthGoal(goal, stage, true);
            return $"강화 목표: {host.Workshop.GrowthGoalLabel(goal)}\n" + (clears > 0 ?
                $"다른 곳에 재화를 쓰지 않으면 {clears}회 더 클리어 후 강화 가능" : "재료가 모였어요. 정비소에서 강화하세요.");
        }

        public bool CloseDetails()
        {
            if (detailPanel == null) return false;
            detailPanel.SetActive(false); Destroy(detailPanel); detailPanel = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            return true;
        }

        void ShowDetails(bool guide)
        {
            CloseDetails();
            var shade = MakeRect("Map detail blocker", page).gameObject.AddComponent<Image>();
            Stretch(shade.rectTransform); shade.color = NightHudTheme.Veil; shade.raycastTarget = true;
            detailPanel = shade.gameObject;
            var card = Panel("Travel details", shade.transform, new Rect(32, 220, 656, 840));
            MenuRevealView.Attach(card.gameObject);
            Caption("Heading", card.transform, guide ? "여행 안내" : $"{selected}단계 · 기록과 도전", new Rect(24, 24, 496, 60), 30);
            Action("Close details", card.transform, "닫기", new Rect(544, 16, 88, 88), () => CloseDetails(), out _);
            if (guide)
            {
                Caption("Crew specialties", card.transform,
                    "친구마다 잘하는 일이 달라요\n비버: 벌목 +20% · 곰: 광석 채집 +20%\n너구리: 시공·정비 +15%\n모든 친구가 모든 작업을 맡을 수 있어요.",
                    new Rect(28, 120, 600, 160), 23);
                Caption("Machine lesson", card.transform,
                    "2단계부터 · 제작기 정비\n가까운 친구와 정비가 빠른 너구리 중 골라 보내요.\n회색 연기는 미리 정비 · 검은 연기는 생산 중단\n동물 선택 → 연기 나는 제작기를 터치해요.",
                    new Rect(28, 300, 600, 160), 23);
                Caption("Rockfall lesson", card.transform,
                    "3단계부터 · 바위 옆 낙석\n예고 없이 떨어진 돌더미가 선로를 막아요.\n동물 선택 → 떨어진 돌더미 터치로 정리해요.\n계획의 ‘바위 옆’ 칸 수로 경로를 비교해요.\n미완성 계획은 취소 후 우회할 수 있어요.",
                    new Rect(28, 480, 600, 170), 23);
                Caption("Work resumption", card.transform,
                    "정비·정리가 끝나면 원래 작업으로 돌아가요.\n선로 여유를 되찾으면 음악도 잔잔해져요.\n드래그로 이동 · 두 손가락으로 확대/축소\n일시정지는 계속하기를 누른 뒤 조작해요.",
                    new Rect(28, 680, 600, 122), 21);
            }
            else
            {
                var record = host.StageRecord(selected);
                Caption("Personal records", card.transform, record == null ?
                    "아직 측정된 완주 기록이 없어요.\n기존 완료 표시는 그대로 유지됩니다.\n다시 완주하면 기록이 저장돼요." :
                    $"기록한 완주 {record.completions}회\n최단 시공 {record.fewestRails}칸 · 최소 충돌 {record.fewestCollisions}회\n" +
                        (selected == 1 ? "튜토리얼은 정차 시간이 줄지 않아요." : $"가장 많이 남긴 정차 여유 {record.mostStopRemaining:0.0}초"),
                    new Rect(28, 124, 600, 140), 24);
                for (int i = 0; i < 3; i++)
                {
                    bool earned = record != null && (record.challenges & (1 << i)) != 0;
                    var label = Caption("Optional challenge", card.transform,
                        (selected == 1 ? "2단계부터" : earned ? "달성 ✓" : "도전 중") + "\n" + JourneyProgressText.Challenge(i),
                        new Rect(28, 292 + i * 116, 600, 100), 24);
                    label.color = earned ? NightHudTheme.Mint : NightHudTheme.Cream;
                }
                Caption("Challenge rules", card.transform,
                    "도전은 선택 사항이며 완주·보상·단계 개방을 막지 않아요.\n지름길 도전은 같은 단계의 이전 개인 기록과 비교해요.\n기록은 항목별 최고값이며, 첫 완주부터 측정합니다.",
                    new Rect(28, 690, 600, 116), 21);
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void LateUpdate() { Layout(); }

        void Layout()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = host.ContentSafeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            Vector2 size = safe.rect.size;
            // Uniform fit keeps every touch target and its illustrated station aligned,
            // including tall phones, cutouts and shorter portrait windows.
            float scale = Mathf.Max(0.01f, Mathf.Min(size.x / Width, size.y / Height));
            page.localScale = new Vector3(scale, scale, 1);
        }

        RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static void At(RectTransform rect, Rect bounds)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            rect.sizeDelta = bounds.size;
        }

        Image Panel(string name, Transform parent, Rect bounds, HudSurface role = HudSurface.Panel)
        {
            var image = MakeRect(name, parent).gameObject.AddComponent<Image>();
            At(image.rectTransform, bounds);
            image.raycastTarget = false;
            theme.PaintSurface(image, role);
            return image;
        }

        Text Caption(string name, Transform parent, string value, Rect bounds, int size, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = MakeRect(name, parent).gameObject.AddComponent<Text>();
            At(label.rectTransform, bounds);
            label.text = value;
            NightHudTheme.StyleText(label, font, size, alignment, size >= 28);
            return label;
        }

        Button Action(string name, Transform parent, string title, Rect bounds, UnityAction action, out Text caption)
        {
            var surface = Panel(name, parent, bounds, HudSurface.Card);
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            NightHudTheme.StyleButton(button);
            button.onClick.AddListener(() => { action(); host.PlayUiClick(); });
            caption = Caption("Caption", surface.transform, title, new Rect(12, 8, bounds.width - 24, bounds.height - 16), 25);
            caption.fontStyle = FontStyle.Bold;
            return button;
        }
    }
}
