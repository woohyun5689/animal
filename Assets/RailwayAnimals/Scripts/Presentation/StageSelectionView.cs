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
        RectTransform safe, page;
        Text chapterTitle, chapterCount, progress, selectionTitle, selectionState, selectionTip, startCaption;
        Button previous, next, start, freshStart;
        readonly Image[] rims = new Image[StopsPerChapter];
        readonly Image[] surfaces = new Image[StopsPerChapter];
        readonly Text[] numbers = new Text[StopsPerChapter];
        readonly Text[] states = new Text[StopsPerChapter];
        Texture2D circleTexture;
        Sprite circle;
        int chapter, selected;
        int ChapterCount => (StageCatalog.Count + StopsPerChapter - 1) / StopsPerChapter;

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
            circle = MakeCircle();
            BuildHeader();
            BuildStops();
            BuildSelection();
            Show();
        }

        void BuildHeader()
        {
            var title = Panel("Title sign", page, new Rect(112, 20, 584, 80));
            Caption("Title", title.transform, "난이도 선택 · 철도 지도", new Rect(12, 6, 560, 68), 32);
            Action("Return to game", page, "닫기", new Rect(24, 24, 76, 72), host.Hud.CloseStageSelection, out _);
            var chapterSign = Panel("Chapter sign", page, new Rect(195, 108, 330, 62));
            chapterTitle = Caption("Chapter name", chapterSign.transform, "", new Rect(10, 0, 310, 38), 26);
            chapterCount = Caption("Chapter number", chapterSign.transform, "", new Rect(10, 36, 310, 24), 17);
            previous = Action("Previous chapter", page, "◀", new Rect(111, 108, 72, 62), () => ChangeChapter(-1), out _);
            next = Action("Next chapter", page, "▶", new Rect(537, 108, 72, 62), () => ChangeChapter(1), out _);
            var progressSign = Panel("Campaign progress", page, new Rect(24, 208, 272, 42));
            progress = Caption("Progress", progressSign.transform, "", new Rect(8, 0, 256, 42), 18);
        }

        void BuildStops()
        {
            for (int i = 0; i < StopsPerChapter; i++)
            {
                int index = i;
                Vector2 point = Stops[i];
                var rim = MakeRect("Station " + (i + 1), page).gameObject.AddComponent<Image>();
                At(rim.rectTransform, new Rect(point.x - 38, point.y - 38, 76, 76));
                rim.sprite = circle;
                rim.color = NightHudTheme.Brass;
                rims[i] = rim;
                var shadow = rim.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0, 0, 0, 0.65f);
                shadow.effectDistance = new Vector2(0, -4);
                var face = MakeRect("Station face", rim.transform).gameObject.AddComponent<Image>();
                At(face.rectTransform, new Rect(4, 4, 68, 68));
                face.sprite = circle; face.raycastTarget = false;
                surfaces[i] = face;
                var button = rim.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                Configure(button);
                button.onClick.AddListener(() => SelectStop(index));
                numbers[i] = Caption("Stage number", rim.transform, "", new Rect(6, 4, 64, 45), 31);
                states[i] = Caption("Stage state", rim.transform, "", new Rect(4, 47, 68, 22), 14);
            }
        }

        void BuildSelection()
        {
            var card = Panel("Selected station", page, new Rect(24, 962, 672, 294));
            var emblem = MakeRect("Train emblem", card.transform).gameObject.AddComponent<Image>();
            At(emblem.rectTransform, new Rect(24, 24, 112, 74));
            emblem.sprite = GameArt.Get(GameSprite.Locomotive);
            emblem.preserveAspect = true; emblem.raycastTarget = false;
            selectionTitle = Caption("Selected stage", card.transform, "", new Rect(150, 12, 494, 50), 32, TextAnchor.MiddleLeft);
            selectionState = Caption("Selected status", card.transform, "", new Rect(150, 64, 494, 36), 22, TextAnchor.MiddleLeft);
            selectionState.color = NightHudTheme.Mint;
            selectionTip = Caption("Stage description", card.transform, "", new Rect(28, 108, 616, 80), 20);
            start = Action("Enter selected stage", card.transform, "", new Rect(28, 202, 616, 72),
                () => host.EnterStage(selected), out startCaption);
            start.GetComponent<Image>().color = NightHudTheme.Teal;
            theme.Border(start.GetComponent<Image>(), NightHudTheme.Mint);
            startCaption.fontSize = startCaption.resizeTextMaxSize = 29;
            freshStart = Action("Apply workshop and restart", card.transform, "새로 시작", new Rect(448, 202, 196, 72),
                () => host.StartFreshStage(selected), out _);
            freshStart.GetComponent<Image>().color = NightHudTheme.Teal;
            freshStart.gameObject.SetActive(false);
        }

        public void Show()
        {
            selected = host.StageNumber;
            chapter = (selected - 1) / StopsPerChapter;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Refresh();
            Layout();
        }

        public void Hide()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            gameObject.SetActive(false);
        }

        void ChangeChapter(int direction)
        {
            chapter = Mathf.Clamp(chapter + direction, 0, ChapterCount - 1);
            int first = chapter * StopsPerChapter + 1;
            selected = StageCatalog.UnlockAllStagesForTesting ? first :
                Mathf.Clamp(host.HighestUnlockedStage, first, Mathf.Min(first + 9, StageCatalog.Count));
            Refresh();
        }

        void SelectStop(int index)
        {
            selected = chapter * StopsPerChapter + index + 1;
            Refresh();
        }

        void Refresh()
        {
            int first = chapter * StopsPerChapter + 1;
            // Stage one has a tutorial-specific title; stage two names its chapter.
            chapterTitle.text = StageCatalog.Chapter(Mathf.Min(first + 1, StageCatalog.Count));
            chapterCount.text = $"{chapter + 1} / {ChapterCount}";
            progress.text = $"완료 {host.ClearedStages} / {StageCatalog.Count}  ·  " +
                (StageCatalog.UnlockAllStagesForTesting ? "전체 개방" : "역을 눌러 선택");
            previous.interactable = chapter > 0;
            next.interactable = chapter < ChapterCount - 1;
            for (int i = 0; i < StopsPerChapter; i++)
            {
                int stage = first + i;
                rims[i].gameObject.SetActive(stage <= StageCatalog.Count);
                bool locked = stage > host.HighestUnlockedStage;
                bool cleared = stage <= host.ClearedStages;
                bool chosen = stage == selected;
                rims[i].color = chosen ? NightHudTheme.Mint : cleared ? NightHudTheme.Amber : NightHudTheme.Brass;
                surfaces[i].color = chosen && !locked ? NightHudTheme.Teal : locked ? new Color32(44, 42, 35, 255) : NightHudTheme.Panel;
                numbers[i].text = stage.ToString();
                numbers[i].color = locked ? NightHudTheme.Muted : NightHudTheme.Cream;
                states[i].text = locked ? "잠김" : cleared ? "완료" : stage == 1 ? "배우기" : "출발";
                states[i].color = cleared || (chosen && !locked) ? NightHudTheme.Mint : NightHudTheme.Cream;
            }
            bool available = selected <= host.HighestUnlockedStage;
            bool currentGame = selected == host.StageNumber && !host.Game.Finished && host.HasEnteredStage;
            bool offerRestart = currentGame && host.WorkshopChangesPending;
            freshStart.gameObject.SetActive(offerRestart);
            At(start.GetComponent<RectTransform>(), new Rect(28, 202, offerRestart ? 404 : 616, 72));
            At(startCaption.rectTransform, new Rect(8, 4, offerRestart ? 388 : 600, 64));
            selectionTitle.text = selected == 1 ? "첫 출발" : $"{selected}단계 · {StageCatalog.Chapter(selected)}";
            selectionState.text = !available ? "아직 열리지 않은 역" : selected == 1 ? "1단계 · 튜토리얼" :
                selected <= host.ClearedStages ? "완료한 단계 · 다시 여행할 수 있어요" : "새로운 숲길이 기다려요";
            selectionTip.text = !available ? $"{selected - 1}단계를 완료하면 열립니다." :
                currentGame ? (host.WorkshopChangesPending ? "계속하기는 기존 능력치를 유지합니다.\n‘새로 시작’은 현재 판을 초기화하고 변경을 적용해요." : "진행 중인 여행으로 돌아갑니다.\n출발·재개 버튼을 누르면 기차가 움직여요.") :
                selected != host.StageNumber && host.HasEnteredStage && !host.Game.Finished ?
                "다른 단계를 시작하면 현재 플레이는 초기화됩니다.\n완료한 단계 기록은 유지됩니다." : StageCatalog.Tip(selected);
            start.interactable = available;
            startCaption.text = !available ? "이전 단계를 먼저 완료해 주세요" : currentGame ? "플레이 화면으로" : selected == 1 ? "튜토리얼 시작  ▶" : "출발 준비  ▶";
        }

        void LateUpdate() { Layout(); }

        void Layout()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = Screen.safeArea;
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

        Image Panel(string name, Transform parent, Rect bounds)
        {
            var image = MakeRect(name, parent).gameObject.AddComponent<Image>();
            At(image.rectTransform, bounds);
            image.color = new Color32(12, 34, 39, 248);
            image.raycastTarget = false;
            theme.Surface(image);
            theme.Border(image, NightHudTheme.Brass);
            return image;
        }

        Text Caption(string name, Transform parent, string value, Rect bounds, int size, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = MakeRect(name, parent).gameObject.AddComponent<Text>();
            At(label.rectTransform, bounds);
            label.font = font; label.text = value; label.fontSize = size;
            label.color = NightHudTheme.Cream; label.alignment = alignment;
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(12, size - 6);
            label.resizeTextMaxSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        Button Action(string name, Transform parent, string title, Rect bounds, UnityAction action, out Text caption)
        {
            var surface = Panel(name, parent, bounds);
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            Configure(button);
            button.onClick.AddListener(action);
            caption = Caption("Caption", surface.transform, title, new Rect(8, 4, bounds.width - 16, bounds.height - 8), 23);
            return button;
        }

        static void Configure(Button button)
        {
            var colors = button.colors;
            colors.highlightedColor = new Color(0.85f, 1, 0.94f);
            colors.pressedColor = new Color(0.62f, 0.8f, 0.7f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.55f, 0.55f, 0.85f);
            button.colors = colors;
            // Spatial navigation on a winding route can jump to unrelated nodes.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        Sprite MakeCircle()
        {
            const int size = 128;
            circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            circleTexture.name = "Campaign station disc";
            circleTexture.wrapMode = TextureWrapMode.Clamp;
            circleTexture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * 64);
                    float light = Mathf.Lerp(0.72f, 1, y / 127f);
                    pixels[y * size + x] = new Color(light, light, light, Mathf.Clamp01(63.5f - distance));
                }
            circleTexture.SetPixels(pixels);
            circleTexture.Apply(false, true);
            return Sprite.Create(circleTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100);
        }

        void OnDestroy()
        {
            if (circle != null) Destroy(circle);
            if (circleTexture != null) Destroy(circleTexture);
        }
    }
}
