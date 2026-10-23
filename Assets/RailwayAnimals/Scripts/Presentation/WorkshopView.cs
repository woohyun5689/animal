using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // Live controls over a text-free illustration. No gameplay or ownership logic lives here.
    public sealed class WorkshopView : MonoBehaviour
    {
        const float Width = 720, Height = 1280;
        GameBootstrap host;
        Font font;
        NightHudTheme theme;
        WorkshopSkin skin;
        RectTransform safe, page;
        GameObject modal;
        Text coinWallet, woodWallet, oreWallet, message, resetLabel;
        Button resume;
        readonly Text[] crewLabels = new Text[3];
        readonly Image[] crewGrowth = new Image[3];
        readonly Text[] giftLabels = new Text[3];
        readonly Button[] gifts = new Button[3];
        readonly Sprite[] equipmentSprites = new Sprite[4];
        readonly Text[] equipmentOwners = new Text[4];
        float nextRefresh, messageUntil;
        WorkshopProgress Progress => host.Workshop;

        public void Initialize(GameBootstrap owner, Font koreanFont, NightHudTheme sharedTheme)
        {
            host = owner; font = koreanFont; theme = sharedTheme;
            skin = new WorkshopSkin();
            Stretch((RectTransform)transform);
            var blocker = gameObject.AddComponent<Image>();
            blocker.color = NightHudTheme.Backdrop;
            blocker.raycastTarget = true;
            safe = MakeRect("Safe area", transform); Stretch(safe);
            page = MakeRect("Portrait workshop", safe);
            page.anchorMin = page.anchorMax = page.pivot = Vector2.one * 0.5f;
            page.sizeDelta = new Vector2(Width, Height);
            var background = MakeRect("Workshop illustration", page).gameObject.AddComponent<RawImage>();
            Stretch(background.rectTransform);
            background.texture = Resources.Load<Texture2D>("Art/Workshop-Night-v1");
            background.color = background.texture != null ? Color.white : NightHudTheme.Backdrop;
            background.raycastTarget = false;
            LoadEquipmentArt();
            BuildHeader(); BuildCrew(); BuildEquipment(); BuildGifts(); BuildFooter();
            Show();
        }

        void LoadEquipmentArt()
        {
            var atlas = Resources.Load<Texture2D>("Art/Workshop-Equipment-v1");
            if (atlas == null) return;
            for (int i = 0; i < equipmentSprites.Length; i++)
            {
                float w = atlas.width * 0.5f, h = atlas.height * 0.5f;
                equipmentSprites[i] = Sprite.Create(atlas, new Rect((i % 2) * w, (1 - i / 2) * h, w, h),
                    Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
            }
        }

        void BuildHeader()
        {
            var sign = Plaque(page, "", new Rect(22, 24, 280, 156));
            Label(sign.transform, "기찻길\n동물들", new Rect(28, 14, 224, 120), 42);
            coinWallet = Wallet("코인", null, new Rect(320, 24, 182, 58));
            woodWallet = Wallet("목재", GameArt.Get(GameSprite.Logs), new Rect(514, 24, 184, 58));
            oreWallet = Wallet("광석", GameArt.Get(GameSprite.Ore), new Rect(320, 92, 182, 58));
            resume = Action(page, "게임으로", new Rect(514, 92, 184, 58), () => host.EnterStage(host.StageNumber), out var resumeCaption);
            skin.Surface(resume.GetComponent<Image>(), skin.Plaque);
            resumeCaption.fontSize = resumeCaption.resizeTextMaxSize = 23;
        }

        Text Wallet(string name, Sprite icon, Rect bounds)
        {
            var panel = Panel(name, page, bounds);
            if (icon != null) Icon(panel.transform, icon, new Rect(12, 10, 38, 38));
            else Label(panel.transform, "●", new Rect(10, 8, 42, 42), 34).color = NightHudTheme.Amber;
            return Label(panel.transform, "", new Rect(54, 7, bounds.width - 66, 44), 22);
        }

        void BuildCrew()
        {
            var panel = Panel("Crew upgrades", page, new Rect(16, 520, 346, 278));
            Plaque(panel.transform, "동물 업그레이드", new Rect(14, -26, 318, 64));
            for (int i = 0; i < 3; i++)
            {
                int animal = i;
                var button = Action(panel.transform, "", new Rect(12 + i * 109, 46, 104, 212), () => OpenUpgrade(animal), out _);
                Icon(button.transform, GameArt.Animal(i), new Rect(7, 14, 90, 128));
                crewLabels[i] = Label(button.transform, "", new Rect(7, 144, 90, 47), 19);
                var track = MakeRect("Level track", button.transform).gameObject.AddComponent<Image>();
                At(track.rectTransform, new Rect(14, 194, 76, 7));
                track.color = NightHudTheme.Backdrop; track.raycastTarget = false;
                var fill = MakeRect("Level growth", track.transform).gameObject.AddComponent<Image>();
                Stretch(fill.rectTransform); fill.sprite = theme.Fill; fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal; fill.color = i == 1 ? NightHudTheme.Amber : NightHudTheme.Mint;
                fill.raycastTarget = false; crewGrowth[i] = fill;
            }
        }

        void BuildEquipment()
        {
            var panel = Panel("Equipment cabinet", page, new Rect(370, 520, 334, 278));
            Plaque(panel.transform, "장비 교체", new Rect(28, -26, 278, 64));
            for (int i = 0; i < 4; i++)
            {
                int item = i;
                var button = Action(panel.transform, "", new Rect(14 + (i % 2) * 156, 46 + (i / 2) * 108, 150, 102),
                    () => OpenEquipment(item), out _);
                Icon(button.transform, equipmentSprites[i], new Rect(45, 5, 60, 54));
                Label(button.transform, WorkshopProgress.EquipmentName(i), new Rect(8, 59, 134, 22), 18);
                equipmentOwners[i] = Label(button.transform, "", new Rect(8, 81, 134, 17), 14);
                equipmentOwners[i].color = NightHudTheme.Mint;
            }
        }

        void BuildGifts()
        {
            var panel = Panel("Animal daily gifts", page, new Rect(16, 834, 688, 270));
            Plaque(panel.transform, "일일 보상", new Rect(28, -26, 268, 64));
            Label(panel.transform, "오늘도 고마워요!", new Rect(364, 2, 292, 36), 22).color = NightHudTheme.Amber;
            for (int i = 0; i < 3; i++)
            {
                int animal = i;
                var card = MakeRect("Gift " + i, panel.transform);
                At(card, new Rect(14 + i * 222, 38, 216, 220));
                Icon(card, skin.Gifts[i], new Rect(0, 0, 216, 160));
                Plaque(card, WorkshopProgress.GiftLabel(i), new Rect(36, 132, 154, 38), 20);
                gifts[i] = Action(card, "받기", new Rect(10, 170, 196, 60), () => Claim(animal), out giftLabels[i]);
                skin.Surface(gifts[i].GetComponent<Image>(), skin.Green, 10);
            }
        }

        void BuildFooter()
        {
            resetLabel = Label(page, "", new Rect(20, 1108, 680, 25), 17);
            resetLabel.color = NightHudTheme.Muted;
            message = Label(page, "", new Rect(20, 1137, 680, 26), 18);
            message.color = NightHudTheme.Mint;
            var start = Action(page, "난이도 선택  ▶", new Rect(24, 1170, 672, 88), host.ShowStageSelection, out var caption);
            skin.Surface(start.GetComponent<Image>(), skin.Gold, 7);
            caption.color = NightHudTheme.Backdrop;
            caption.fontSize = caption.resizeTextMaxSize = 38;
            caption.GetComponent<Shadow>().effectColor = new Color(1, 0.87f, 0.52f, 0.55f);
        }

        public void Show()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ClearFocus(); CloseModal(); Refresh(); Layout();
        }

        public void Hide()
        {
            CloseModal(); ClearFocus();
            gameObject.SetActive(false);
        }

        void Refresh()
        {
            coinWallet.text = Progress.coins.ToString("N0");
            woodWallet.text = Progress.wood.ToString("N0");
            oreWallet.text = Progress.ore.ToString("N0");
            resume.gameObject.SetActive(host.HasEnteredStage && !host.Game.Finished);
            DateTime now = DateTime.Now;
            for (int i = 0; i < 3; i++)
            {
                crewLabels[i].text = $"{WorkshopProgress.AnimalName(i)}\nLv.{Progress.levels[i]}  ↑";
                crewGrowth[i].fillAmount = Progress.levels[i] / (float)WorkshopProgress.MaxLevel;
                bool ready = Progress.CanClaim(i, now);
                gifts[i].interactable = ready;
                giftLabels[i].text = ready ? "받기" : "수령 완료";
            }
            for (int item = 0; item < equipmentOwners.Length; item++)
            {
                string owners = "";
                for (int animal = 0; animal < WorkshopProgress.CrewCount; animal++)
                    if (Progress.IsEquipped(animal, item))
                        owners += (owners.Length == 0 ? "" : " · ") + WorkshopProgress.AnimalName(animal);
                equipmentOwners[item].text = owners.Length == 0 ? "장착한 친구 없음" : owners;
            }
            TimeSpan remaining = now.Date.AddDays(1) - now;
            resetLabel.text = $"매일 기기 시간 00시 갱신 · 다음 선물 {remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
            if (Time.unscaledTime >= messageUntil)
                message.text = host.WorkshopChangesPending ? "변경한 능력치는 새로 시작하는 여행부터 적용돼요" : "정비소 재료는 동물 성장에 사용해요";
        }

        void Claim(int animal)
        {
            if (!host.ClaimAnimalGift(animal)) { Refresh(); return; }
            Notify(WorkshopProgress.AnimalName(animal) + "에게서 " + WorkshopProgress.GiftLabel(animal) + " 받았어요!");
            Refresh();
        }

        void OpenUpgrade(int animal)
        {
            var card = Dialog(WorkshopProgress.AnimalName(animal) + " 업그레이드");
            Icon(card, GameArt.Animal(animal), new Rect(220, 78, 200, 170));
            int level = Progress.levels[animal];
            Label(card, level >= WorkshopProgress.MaxLevel ? $"Lv.{level} · 최고 레벨" : $"Lv.{level}  →  Lv.{level + 1}", new Rect(30, 258, 580, 44), 30);
            Label(card, $"현재 작업 효율 +{Mathf.RoundToInt((Progress.WorkFactor(animal) - 1) * 100)}% · 장비 포함\n" +
                (level < WorkshopProgress.MaxLevel ? "성장하면 기본 대비 작업 효율 +10%\n새로 시작하는 여행부터 적용됩니다" : "이 친구는 모든 성장을 마쳤어요"),
                new Rect(28, 308, 584, 82), 22);
            Label(card, level < WorkshopProgress.MaxLevel ? $"비용  코인 {level * 100} · 목재 {level * 10} · 광석 {level * 5}" : "",
                new Rect(24, 398, 592, 40), 22).color = NightHudTheme.Amber;
            var upgrade = Action(card, level >= WorkshopProgress.MaxLevel ? "최고 레벨 달성" : Progress.CanUpgrade(animal) ? "업그레이드" : "재료 부족 · 일일 보상을 받아보세요",
                new Rect(36, 456, 568, 80), () => {
                    if (host.UpgradeAnimal(animal))
                    {
                        Notify(WorkshopProgress.AnimalName(animal) + " 성장 완료!");
                        Refresh(); OpenUpgrade(animal);
                    }
                }, out _);
            upgrade.interactable = Progress.CanUpgrade(animal);
            skin.Surface(upgrade.GetComponent<Image>(), skin.Green);
            Action(card, "닫기", new Rect(36, 554, 568, 68), CloseModal, out _);
        }

        void OpenEquipment(int item, int selectedAnimal = -1)
        {
            EquipmentSlot slot = WorkshopProgress.SlotFor(item);
            bool bagSlot = slot == EquipmentSlot.Bag;
            var card = Dialog(WorkshopProgress.SlotName(slot) + " 장착 · " + WorkshopProgress.EquipmentName(item));
            Icon(card, equipmentSprites[item], new Rect(40, 76, 116, 108));
            Label(card, WorkshopProgress.EquipmentEffect(item), new Rect(176, 94, 420, 44), 27).color = NightHudTheme.Mint;
            Label(card, "도구 1개 + 가방 1개를 함께 장착할 수 있어요", new Rect(28, 190, 584, 30), 21);
            Label(card, "장착할 친구를 선택하세요 · 교체 비용 없음", new Rect(28, 223, 584, 28), 19);
            for (int i = 0; i < 3; i++)
            {
                int animal = i;
                var button = Action(card, "", new Rect(28 + i * 198, 264, 188, 158),
                    () => OpenEquipment(item, animal), out _);
                if (selectedAnimal == i) skin.Surface(button.GetComponent<Image>(), skin.Green);
                Icon(button.transform, GameArt.Animal(i), new Rect(12, 10, 52, 65));
                Label(button.transform, WorkshopProgress.AnimalName(i) + (selectedAnimal == i ? " · 선택" : ""), new Rect(64, 24, 112, 34), 20);
                Label(button.transform, "도구: " + WorkshopProgress.EquipmentName(Progress.EquippedItem(i, EquipmentSlot.Tool)),
                    new Rect(10, 83, 168, 28), 18);
                Label(button.transform, "가방: " + WorkshopProgress.EquipmentName(Progress.EquippedItem(i, EquipmentSlot.Bag)),
                    new Rect(10, 115, 168, 28), 18);
            }
            bool selected = selectedAnimal >= 0 && selectedAnimal < WorkshopProgress.CrewCount;
            bool equipped = selected && Progress.IsEquipped(selectedAnimal, item);
            Label(card, !selected ? "위에서 장착할 친구를 먼저 선택하세요" :
                WorkshopProgress.AnimalName(selectedAnimal) + " · " + (bagSlot ? "도구는 유지하고 가방만 교체해요" : "가방은 유지하고 도구만 교체해요"),
                new Rect(24, 432, 592, 36), 21);
            var equip = Action(card, !selected ? "친구 선택 필요" : equipped ? "이 슬롯에 장착 중" : WorkshopProgress.AnimalName(selectedAnimal) + "에게 장착",
                new Rect(36, 480, bagSlot ? 364 : 568, 68), () => {
                    if (host.EquipAnimal(selectedAnimal, item))
                    {
                        Notify(WorkshopProgress.AnimalName(selectedAnimal) + " " + WorkshopProgress.SlotName(slot) + " 교체 완료 · 다음 새 여행부터 적용");
                        Refresh(); OpenEquipment(item, selectedAnimal);
                    }
                }, out _);
            equip.interactable = selected && !equipped;
            skin.Surface(equip.GetComponent<Image>(), skin.Green);
            if (bagSlot)
            {
                var remove = Action(card, "가방 해제", new Rect(416, 480, 188, 68), () => {
                    if (host.RemoveAnimalBag(selectedAnimal))
                    {
                        Notify(WorkshopProgress.AnimalName(selectedAnimal) + " 가방 해제 · 다음 새 여행부터 적용");
                        Refresh(); OpenEquipment(item, selectedAnimal);
                    }
                }, out _);
                remove.interactable = selected && Progress.EquippedItem(selectedAnimal, EquipmentSlot.Bag) != -1;
            }
            Label(card, "새로 시작하는 여행부터 적용됩니다", new Rect(28, 551, 584, 25), 17).color = NightHudTheme.Muted;
            Action(card, "닫기", new Rect(36, 580, 568, 56), CloseModal, out _);
        }

        Transform Dialog(string title)
        {
            CloseModal(); ClearFocus();
            var shade = MakeRect("Dialog blocker", page).gameObject.AddComponent<Image>();
            Stretch(shade.rectTransform);
            shade.color = new Color(0.015f, 0.035f, 0.05f, 0.92f);
            shade.raycastTarget = true;
            modal = shade.gameObject;
            var card = Panel("Workshop detail", shade.transform, new Rect(40, 298, 640, 650));
            Plaque(card.transform, title, new Rect(24, -18, 592, 80));
            return card.transform;
        }

        void CloseModal()
        {
            if (modal == null) return;
            modal.SetActive(false); Destroy(modal); modal = null;
            ClearFocus();
        }

        void Notify(string text) { message.text = text; messageUntil = Time.unscaledTime + 4f; }
        static void ClearFocus() { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (modal != null) CloseModal();
                else if (host.HasEnteredStage && !host.Game.Finished) host.EnterStage(host.StageNumber);
            }
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + 1f; Refresh(); }
        }

        void LateUpdate() { Layout(); }
        void Layout()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = Screen.safeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            float scale = Mathf.Max(0.01f, Mathf.Min(safe.rect.width / Width, safe.rect.height / Height));
            page.localScale = new Vector3(scale, scale, 1);
        }

        RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); return rect;
        }
        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        static void At(RectTransform rect, Rect bounds)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(bounds.x, -bounds.y); rect.sizeDelta = bounds.size;
        }
        Image Panel(string name, Transform parent, Rect bounds)
        {
            var surface = MakeRect(name, parent).gameObject.AddComponent<Image>();
            At(surface.rectTransform, bounds);
            surface.raycastTarget = false; skin.Surface(surface, skin.Panel);
            return surface;
        }
        Image Plaque(Transform parent, string title, Rect bounds, int size = 27)
        {
            var surface = Panel(title, parent, bounds);
            skin.Surface(surface, skin.Plaque, 8);
            if (!string.IsNullOrEmpty(title)) Label(surface.transform, title, new Rect(22, 7, bounds.width - 44, bounds.height - 14), size);
            return surface;
        }
        Text Label(Transform parent, string value, Rect bounds, int size)
        {
            var label = MakeRect("Label", parent).gameObject.AddComponent<Text>();
            At(label.rectTransform, bounds); label.font = font; label.text = value;
            label.fontSize = size; label.color = NightHudTheme.Cream; label.alignment = TextAnchor.MiddleCenter;
            label.fontStyle = FontStyle.Bold;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.025f, 0.015f, 0.01f, 0.95f);
            shadow.effectDistance = new Vector2(1.5f, -2);
            label.raycastTarget = false; label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(14, size - 4); label.resizeTextMaxSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }
        Button Action(Transform parent, string title, Rect bounds, UnityAction action, out Text caption)
        {
            var surface = Panel(title, parent, bounds); surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>(); button.targetGraphic = surface;
            button.onClick.AddListener(action);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.highlightedColor = new Color(0.87f, 1, 0.94f);
            colors.pressedColor = new Color(0.6f, 0.8f, 0.72f);
            colors.disabledColor = new Color(0.5f, 0.55f, 0.55f, 0.9f);
            button.colors = colors;
            caption = Label(surface.transform, title, new Rect(8, 4, bounds.width - 16, bounds.height - 8), 25);
            return button;
        }
        void Icon(Transform parent, Sprite sprite, Rect bounds)
        {
            var icon = MakeRect("Icon", parent).gameObject.AddComponent<Image>();
            At(icon.rectTransform, bounds); icon.sprite = sprite; icon.preserveAspect = true;
            icon.raycastTarget = false; icon.enabled = sprite != null;
        }
        void OnDestroy()
        {
            skin?.Dispose();
            foreach (var sprite in equipmentSprites) if (sprite != null) Destroy(sprite);
        }
    }
}
