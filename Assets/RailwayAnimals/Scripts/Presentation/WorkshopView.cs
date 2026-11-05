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
        enum WorkshopMenu { Home, Crew, Equipment, Gifts, Train }
        GameBootstrap host;
        Font font;
        NightHudTheme theme;
        WorkshopSkin skin;
        MenuAtmosphereView detailAtmosphere;
        readonly RectTransform[] giftIcons = new RectTransform[3];
        readonly RectTransform[] equipmentAnimalIcons = new RectTransform[3];
        RectTransform safe, page;
        GameObject modal, noticePanel;
        WorkshopMenu currentMenu;
        UnityAction modalBack;
        Text coinWallet, woodWallet, oreWallet, message, resetLabel, resumeCaption, resumeNote, claimAllCaption;
        Text journeyLabel, crewWallet, trainWallet, giftNotice, growthBadge, giftBadge, trainBadge;
        readonly Text[] trainLevelLabels = new Text[TrainUpgradeRules.Count];
        readonly Text[] trainEffects = new Text[TrainUpgradeRules.Count];
        readonly Text[] trainStates = new Text[TrainUpgradeRules.Count];
        readonly Image[] trainGrowth = new Image[TrainUpgradeRules.Count];
        readonly Image[] menuSurfaces = new Image[5];
        readonly Text[] menuLabels = new Text[5];
        Button resume, claimAll;
        readonly Text[] crewLabels = new Text[3];
        readonly Text[] crewLevels = new Text[3];
        readonly Text[] crewStatus = new Text[3];
        readonly Image[] crewGrowth = new Image[3];
        readonly Text[] giftLabels = new Text[3];
        readonly Button[] gifts = new Button[3];
        readonly Sprite[] equipmentSprites = new Sprite[WorkshopProgress.EquipmentCount];
        Transform equipmentDialog;
        int equipmentAnimal = -1, equipmentItem;
        string equipmentFeedback = "";
        readonly Image[] animalSurfaces = new Image[3], animalSelection = new Image[3];
        readonly Text[] animalSelectionLabels = new Text[3];
        readonly Text[,] animalSlots = new Text[3, WorkshopProgress.SlotCount];
        readonly Image[] slotSurfaces = new Image[WorkshopProgress.SlotCount], slotSelection = new Image[WorkshopProgress.SlotCount];
        readonly Text[] slotLabels = new Text[WorkshopProgress.SlotCount];
        readonly Image[] itemSurfaces = new Image[2], itemSelection = new Image[2], itemIcons = new Image[2];
        readonly Text[] itemNames = new Text[2], itemEffects = new Text[2], itemStates = new Text[2];
        Text equipmentTitle, equipmentComparison, equipmentEffect, equipmentRetained, equipmentNotice, equipmentApplyCaption, equipmentRemoveCaption, equipmentTiming;
        Button equipmentApply, equipmentRemove;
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
            background.texture = Resources.Load<Texture2D>("Art/Workshop-Home-v4");
            background.color = background.texture != null ? Color.white : NightHudTheme.Backdrop;
            background.raycastTarget = false;
            MenuAtmosphereView.Create(page, MenuAtmosphere.Workshop);
            MenuRevealView.Attach(page.gameObject);
            LoadEquipmentArt();
            BuildHeader(); BuildFooter(); BuildNavigation();
            Show();
        }

        void LoadEquipmentArt()
        {
            var atlas = Resources.Load<Texture2D>("Art/Workshop-Equipment-v1");
            for (int i = 0; atlas != null && i < 4; i++)
            {
                float w = atlas.width * 0.5f, h = atlas.height * 0.5f;
                equipmentSprites[i] = Sprite.Create(atlas, new Rect((i % 2) * w, (1 - i / 2) * h, w, h),
                    Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
            }
            var shoes = Resources.Load<Texture2D>("Art/Workshop-Shoes-v1");
            if (shoes != null)
                equipmentSprites[4] = Sprite.Create(shoes, new Rect(0, 0, shoes.width * 0.5f, shoes.height),
                    Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
        }

        void BuildHeader()
        {
            // Only a slim resource row and a title sit over the home illustration.
            coinWallet = Wallet(page, "코인", GameplayArt.Get(GameplaySprite.Coin), new Rect(24, 24, 216, 48));
            woodWallet = Wallet(page, "목재", GameArt.Get(GameSprite.Logs), new Rect(252, 24, 216, 48));
            oreWallet = Wallet(page, "광석", GameArt.Get(GameSprite.Ore), new Rect(480, 24, 216, 48));
            Label(page, "숲속 정비소", new Rect(144, 94, 432, 56), 38).fontStyle = FontStyle.Bold;
            Label(page, "친구들과 떠나는 다음 여행", new Rect(144, 154, 432, 32), 20).color = NightHudTheme.Cream;
            Action(page, "소리", new Rect(608, 96, 88, 88), host.Hud.ShowSoundSettings, out _);
        }

        Text Wallet(Transform parent, string name, Sprite icon, Rect bounds)
        {
            var panel = Panel(name, parent, bounds, HudSurface.Card);
            if (icon != null) Icon(panel.transform, icon, new Rect(10, 8, 28, 28));
            else Label(panel.transform, "●", new Rect(10, 8, 28, 28), 24).color = NightHudTheme.Amber;
            Label(panel.transform, name, new Rect(44, 6, 46, 32), 18).color = NightHudTheme.Muted;
            var amount = Label(panel.transform, "", new Rect(92, 6, bounds.width - 104, 32), 22);
            amount.alignment = TextAnchor.MiddleRight;
            amount.fontStyle = FontStyle.Bold;
            return amount;
        }

        void OpenCrewMenu()
        {
            var card = Dialog("동물 성장", 720, WorkshopMenu.Crew);
            crewWallet = Label(card, "", new Rect(28, 112, 584, 36), 22);
            crewWallet.color = NightHudTheme.Muted;
            Label(card, "성장시킬 친구를 선택하세요", new Rect(28, 156, 584, 34), 24);
            for (int i = 0; i < 3; i++)
            {
                int animal = i;
                var button = Action(card, "", new Rect(28, 208 + i * 168, 584, 148), () => OpenUpgrade(animal), out _);
                Icon(button.transform, GameArt.Animal(i), new Rect(16, 12, 96, 112));
                crewLabels[i] = Label(button.transform, "", new Rect(132, 16, 276, 38), 28);
                crewLabels[i].alignment = TextAnchor.MiddleLeft;
                crewLabels[i].fontStyle = FontStyle.Bold;
                crewLevels[i] = Label(button.transform, "", new Rect(428, 16, 132, 34), 24);
                crewLevels[i].alignment = TextAnchor.MiddleRight;
                crewLevels[i].color = NightHudTheme.Muted;
                crewStatus[i] = Label(button.transform, "", new Rect(132, 56, 428, 58), 21);
                crewStatus[i].alignment = TextAnchor.MiddleLeft;
                var track = MakeRect("Level track", button.transform).gameObject.AddComponent<Image>();
                At(track.rectTransform, new Rect(132, 118, 428, 8));
                track.color = NightHudTheme.Backdrop; track.raycastTarget = false;
                var fill = MakeRect("Level growth", track.transform).gameObject.AddComponent<Image>();
                Stretch(fill.rectTransform); fill.sprite = theme.Fill; fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal; fill.color = NightHudTheme.Mint;
                fill.raycastTarget = false; crewGrowth[i] = fill;
            }
            Refresh();
        }

        void OpenGiftsMenu()
        {
            var card = Dialog("일일 선물", 772, WorkshopMenu.Gifts);
            Label(card, "친구들이 오늘의 선물을 준비했어요", new Rect(28, 112, 584, 40), 26);
            resetLabel = Label(card, "", new Rect(28, 160, 584, 30), 20);
            resetLabel.color = NightHudTheme.Muted;
            for (int i = 0; i < 3; i++)
            {
                int animal = i;
                var row = Panel("Daily gift " + i, card, new Rect(28, 208 + i * 136, 584, 128), HudSurface.Card).transform;
                giftIcons[i] = Icon(row, skin.Gifts[i], new Rect(12, 8, 112, 112)).rectTransform;
                Heading(row, WorkshopProgress.AnimalName(i), new Rect(140, 18, 224, 38), 28);
                Label(row, WorkshopProgress.GiftLabel(i), new Rect(140, 64, 224, 36), 26).alignment = TextAnchor.MiddleLeft;
                gifts[i] = Action(row, "받기", new Rect(384, 20, 176, 88), () => Claim(animal), out giftLabels[i]);
            }
            giftNotice = Label(card, "", new Rect(28, 616, 584, 32), 20);
            claimAll = Action(card, "모두 받기", new Rect(28, 656, 584, 88), ClaimAll, out claimAllCaption);
            Refresh();
        }

        Sprite TrainMenuIcon => skin.TrainMenu != null ? skin.TrainMenu : GameArt.Get(GameSprite.Locomotive);

        Sprite TrainIcon(TrainUpgrade upgrade)
        {
            var icon = skin.TrainEquipment[(int)upgrade];
            if (icon != null) return icon;
            return upgrade == TrainUpgrade.Production ? theme.Rail :
                upgrade == TrainUpgrade.Recycling ? GameArt.Get(GameSprite.Ore) : equipmentSprites[2];
        }

        void OpenTrainMenu()
        {
            var card = Dialog("열차 업그레이드", 916, WorkshopMenu.Train);
            Icon(card, TrainMenuIcon, new Rect(28, 112, 144, 112), true);
            Heading(card, "다음 여행의 열차를 준비해요", new Rect(192, 112, 420, 36), 26);
            trainWallet = Label(card, "", new Rect(192, 156, 420, 64), 22);
            trainWallet.alignment = TextAnchor.MiddleLeft;
            trainWallet.color = NightHudTheme.Muted;
            Label(card, "설비를 선택해 성능과 강화 비용을 확인하세요", new Rect(28, 234, 584, 40), 24);
            for (int i = 0; i < TrainUpgradeRules.Count; i++)
            {
                var upgrade = (TrainUpgrade)i;
                var row = Action(card, "", new Rect(28, 288 + i * 176, 584, 160), () => OpenTrainUpgrade(upgrade), out _);
                Icon(row.transform, TrainIcon(upgrade), new Rect(16, 22, 88, 88), true);
                Heading(row.transform, TrainUpgradeRules.Name(upgrade), new Rect(120, 12, 300, 36), 26);
                trainLevelLabels[i] = Label(row.transform, "", new Rect(428, 12, 132, 36), 24);
                trainLevelLabels[i].alignment = TextAnchor.MiddleRight;
                trainEffects[i] = Label(row.transform, "", new Rect(120, 54, 440, 56), 22);
                trainEffects[i].alignment = TextAnchor.MiddleLeft;
                trainStates[i] = Label(row.transform, "", new Rect(120, 114, 440, 28), 20);
                trainStates[i].alignment = TextAnchor.MiddleLeft;
                var track = MakeRect("Train level track", row.transform).gameObject.AddComponent<Image>();
                At(track.rectTransform, new Rect(120, 148, 440, 4));
                track.color = NightHudTheme.Backdrop; track.raycastTarget = false;
                var fill = MakeRect("Train level growth", track.transform).gameObject.AddComponent<Image>();
                Stretch(fill.rectTransform); fill.sprite = theme.Fill; fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal; fill.color = NightHudTheme.Mint;
                fill.raycastTarget = false; trainGrowth[i] = fill;
            }
            Label(card, $"현재 선택한 {host.StageNumber}단계 기준 · 설비마다 Lv.10까지\n강화한 성능은 새 여행부터 적용됩니다.",
                new Rect(28, 824, 584, 64), 22).color = NightHudTheme.Muted;
            Refresh();
        }

        string TrainEffect(TrainUpgrade upgrade, int level)
        {
            if (upgrade == TrainUpgrade.Production)
                return $"레일 1개 제작 {TrainUpgradeRules.CraftSeconds(host.BaseCraftSeconds, level):0.##}초\nLv.10에서 {TrainUpgradeRules.CraftSeconds(host.BaseCraftSeconds, TrainUpgradeRules.MaxLevel):0.##}초";
            if (upgrade == TrainUpgrade.Recycling)
                return $"제작마다 재활용 {TrainUpgradeRules.RecyclingPercent(level):0.#}% 누적\n100%마다 레일 1개 추가";
            return $"레일 비축 목표 {host.BaseRailStockTarget + TrainUpgradeRules.StockBonus(level)}개\n보급 거리 {TrainUpgradeRules.SupplyDistance(host.BaseSupplyDistance, level):0.##}칸";
        }

        string TrainComparison(TrainUpgrade upgrade, int level)
        {
            if (level >= TrainUpgradeRules.MaxLevel) return TrainEffect(upgrade, level);
            if (upgrade == TrainUpgrade.Production)
                return $"제작 시간 {TrainUpgradeRules.CraftSeconds(host.BaseCraftSeconds, level):0.##}초 → {TrainUpgradeRules.CraftSeconds(host.BaseCraftSeconds, level + 1):0.##}초\nLv.10 목표: 레일 1개 {TrainUpgradeRules.CraftSeconds(host.BaseCraftSeconds, TrainUpgradeRules.MaxLevel):0.##}초";
            if (upgrade == TrainUpgrade.Recycling)
                return $"제작당 누적 {TrainUpgradeRules.RecyclingPercent(level):0.#}% → {TrainUpgradeRules.RecyclingPercent(level + 1):0.#}%\n누적 100%마다 레일 1개 추가\n추가 레일은 재료와 제작 시간을 쓰지 않아요.";
            return $"레일 비축 목표 {host.BaseRailStockTarget + TrainUpgradeRules.StockBonus(level)}개 → {host.BaseRailStockTarget + TrainUpgradeRules.StockBonus(level + 1)}개\n보급 거리 {TrainUpgradeRules.SupplyDistance(host.BaseSupplyDistance, level):0.##}칸 → {TrainUpgradeRules.SupplyDistance(host.BaseSupplyDistance, level + 1):0.##}칸";
        }

        string GrowthReplayHint(int goal)
        {
            return $"이 강화를 목표로 재료를 모으면\n{host.GrowthReplayStage}단계 {host.GrowthClearsNeeded(goal)}회 더 클리어 후 강화 가능";
        }

        void OpenTrainUpgrade(TrainUpgrade upgrade, string feedback = null)
        {
            int goal = WorkshopProgress.TrainGrowthGoal(upgrade);
            var card = Dialog(TrainUpgradeRules.Name(upgrade), 1080, WorkshopMenu.Train, OpenTrainMenu);
            int level = Progress.TrainLevel(upgrade);
            bool maxLevel = level >= TrainUpgradeRules.MaxLevel;
            bool canUpgrade = Progress.CanUpgradeTrain(upgrade);
            TrainUpgradeCost cost = TrainUpgradeRules.Cost(level);
            var upgradeIcon = Icon(card, TrainIcon(upgrade), new Rect(28, 112, 116, 108), true);
            Heading(card, maxLevel ? $"Lv.{level} · 최고 레벨" : $"Lv.{level} → Lv.{level + 1}", new Rect(164, 112, 448, 44), 32);
            Label(card, TrainUpgradeRules.Description(upgrade), new Rect(164, 164, 448, 64), 23).alignment = TextAnchor.MiddleLeft;
            var comparison = Panel("Train performance", card, new Rect(28, 240, 584, 144), HudSurface.Card);
            Label(comparison.transform, TrainComparison(upgrade, level), new Rect(20, 12, 544, 120), 25).color = NightHudTheme.Mint;
            var costs = Panel("Train upgrade materials", card, new Rect(28, 400, 584, 252), HudSurface.Card);
            if (maxLevel)
                Label(costs.transform, "이 설비의 강화를 모두 마쳤어요!\n강화된 열차로 다음 여행을 준비해 보세요.", new Rect(24, 54, 536, 144), 26);
            else
            {
                Label(costs.transform, "재료", new Rect(20, 12, 100, 36), 24);
                Label(costs.transform, "보유 / 필요", new Rect(130, 12, 250, 36), 24);
                Label(costs.transform, "상태", new Rect(396, 12, 164, 36), 24);
                UpgradeCostRow(costs.transform, "코인", Progress.coins, cost.Coins, 62);
                UpgradeCostRow(costs.transform, "목재", Progress.wood, cost.Wood, 124);
                UpgradeCostRow(costs.transform, "광석", Progress.ore, cost.Ore, 186);
            }
            var status = Label(card, feedback ?? (maxLevel ? "최고 레벨 달성!" : canUpgrade ?
                "재료가 준비됐어요. 한 단계 강화할 수 있어요." :
                GrowthReplayHint(goal)), new Rect(28, 670, 584, 72), 23);
            status.color = feedback != null || canUpgrade || maxLevel ? NightHudTheme.Mint : NightHudTheme.Amber;
            var button = Action(card, maxLevel ? "최고 레벨 달성" : canUpgrade ? "업그레이드" : "재료 부족",
                new Rect(28, 760, 584, 88), () => {
                    if (!host.UpgradeTrain(upgrade)) return;
                    string notice = TrainUpgradeRules.Name(upgrade) + $" Lv.{Progress.TrainLevel(upgrade)} 강화 완료!";
                    Notify(notice); Refresh(); OpenTrainUpgrade(upgrade, notice);
                }, out var caption);
            button.interactable = canUpgrade;
            theme.ButtonFace(button.GetComponent<Image>(), caption, canUpgrade ? HudSurface.Primary : HudSurface.Card);
            if (!canUpgrade) caption.color = NightHudTheme.Muted;
            Label(card, $"현재 선택한 {host.StageNumber}단계 기준 · 새 여행부터 적용\n새 성능으로 출발하려면 난이도 선택 → 새로 시작", new Rect(28, 864, 584, 64), 22).color = NightHudTheme.Muted;
            Action(card, canUpgrade || maxLevel ? "설비 목록으로" : "이 강화를 목표로 재료 모으기", new Rect(28, 964, 584, 88), () => {
                if (canUpgrade || maxLevel) BackFromModal();
                else host.PlanGrowthReplay(goal);
            }, out _);
            if (feedback != null) detailAtmosphere.Celebrate(upgradeIcon.rectTransform, NightHudTheme.Amber);
        }

        void BuildFooter()
        {
            journeyLabel = Label(page, "", new Rect(112, 868, 496, 44), 28);
            journeyLabel.fontStyle = FontStyle.Bold;
            resumeNote = Label(page, "", new Rect(88, 914, 544, 28), 20);
            resumeNote.color = NightHudTheme.Muted;
            resume = Action(page, "이어서 하기", new Rect(232, 944, 256, 80),
                () => host.EnterStage(host.StageNumber), out resumeCaption);
            var start = Action(page, "난이도 선택  ▶", new Rect(152, 1036, 416, 92), host.ShowStageSelection, out var caption);
            theme.ButtonFace(start.GetComponent<Image>(), caption, HudSurface.Primary);
            caption.fontSize = caption.resizeTextMaxSize = 30;
            var notice = Panel("Workshop notice", page, new Rect(72, 780, 576, 72));
            noticePanel = notice.gameObject;
            message = Label(notice.transform, "", new Rect(12, 8, 552, 56), 22);
            message.color = NightHudTheme.Mint;
            noticePanel.SetActive(false);
        }

        void BuildNavigation()
        {
            var strip = MakeRect("Workshop navigation", page).gameObject.AddComponent<Image>();
            At(strip.rectTransform, new Rect(0, 1142, 720, 138));
            var tint = NightHudTheme.Backdrop; tint.a = 0.84f;
            strip.color = tint; strip.raycastTarget = false;
            string[] titles = { "동물 성장", "장비 교체", "정비소", "일일 선물", "열차 업그레이드" };
            Sprite[] icons = { GameArt.Animal(0), equipmentSprites[1], GameArt.Get(GameSprite.Locomotive), skin.Gifts[2], TrainMenuIcon };
            for (int i = 0; i < titles.Length; i++)
            {
                int index = i;
                bool home = i == 2;
                var button = Action(page, "", new Rect(12 + i * 140, home ? 1144 : 1160, 136, home ? 112 : 96),
                    () => OpenNavigation(index), out menuLabels[i]);
                menuSurfaces[i] = button.GetComponent<Image>();
                Icon(button.transform, icons[i], new Rect(home ? 32 : 42, 8, home ? 72 : 52, home ? 64 : 52), i == 4);
                At(menuLabels[i].rectTransform, new Rect(4, home ? 78 : 64, 128, 28));
                menuLabels[i].fontSize = menuLabels[i].resizeTextMaxSize = 20;
                menuLabels[i].resizeTextMinSize = 17;
                menuLabels[i].text = titles[i];
                if (i == 0) growthBadge = MenuBadge(button.transform);
                if (i == 3) giftBadge = MenuBadge(button.transform);
                if (i == 4) trainBadge = MenuBadge(button.transform);
            }
        }

        Text MenuBadge(Transform parent)
        {
            var badge = MakeRect("Available actions", parent).gameObject.AddComponent<Image>();
            At(badge.rectTransform, new Rect(100, -8, 32, 32));
            theme.Surface(badge); badge.color = NightHudTheme.Amber; badge.raycastTarget = false;
            var label = Label(badge.transform, "", new Rect(0, 0, 32, 32), 18);
            label.fontStyle = FontStyle.Bold; label.color = NightHudTheme.Ink;
            label.GetComponent<Shadow>().enabled = false;
            return label;
        }

        void OpenNavigation(int index)
        {
            switch (index)
            {
                case 0: OpenCrewMenu(); break;
                case 1: OpenEquipment(0); break;
                case 2: CloseModal(); break;
                case 3: OpenGiftsMenu(); break;
                case 4: OpenTrainMenu(); break;
            }
        }

        void RefreshNavigation()
        {
            int active = currentMenu == WorkshopMenu.Crew ? 0 : currentMenu == WorkshopMenu.Equipment ? 1 :
                currentMenu == WorkshopMenu.Gifts ? 3 : currentMenu == WorkshopMenu.Train ? 4 : 2;
            for (int i = 0; i < menuSurfaces.Length; i++)
                if (menuSurfaces[i] != null)
                {
                    theme.PaintSurface(menuSurfaces[i], i == active ? HudSurface.Selected : HudSurface.Card);
                    menuLabels[i].color = i == active ? NightHudTheme.Mint : NightHudTheme.Cream;
                }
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
            resumeCaption.text = $"{host.StageNumber}단계 이어가기";
            journeyLabel.text = host.StageNumber == 1 ? "첫 출발 · 여행을 준비해요" : $"{host.StageNumber}단계 · {StageCatalog.Chapter(host.StageNumber)}";
            resumeNote.text = resume.gameObject.activeSelf && host.WorkshopChangesPending ? "동물·열차 강화와 장비는 새 여행부터 적용" : "동물 성장 · 열차 업그레이드는 아래 메뉴에서";
            DateTime now = DateTime.Now;
            int availableGifts = 0, availableUpgrades = 0;
            for (int i = 0; i < 3; i++)
            {
                bool maxLevel = Progress.levels[i] >= WorkshopProgress.MaxLevel;
                bool canUpgrade = Progress.CanUpgrade(i);
                if (canUpgrade) availableUpgrades++;
                if (crewLabels[i] != null)
                {
                    crewLabels[i].text = WorkshopProgress.AnimalName(i);
                    crewLevels[i].text = $"Lv.{Progress.levels[i]}";
                    crewStatus[i].text = AnimalSpecialties.Description(host.BaseAnimal(i).specialty) + "\n" +
                        (maxLevel ? "최고 레벨 ✓" : canUpgrade ? "성장 가능 ↑" : "재료 확인 ›");
                    crewStatus[i].color = maxLevel ? NightHudTheme.Amber : canUpgrade ? NightHudTheme.Mint : NightHudTheme.Cream;
                    crewGrowth[i].fillAmount = (Progress.levels[i] - 1f) / (WorkshopProgress.MaxLevel - 1f);
                }
                bool ready = Progress.CanClaim(i, now);
                if (ready) availableGifts++;
                if (gifts[i] != null)
                {
                    gifts[i].interactable = ready;
                    giftLabels[i].text = ready ? "받기" : "수령 완료";
                    theme.PaintSurface(gifts[i].GetComponent<Image>(), ready ? HudSurface.Selected : HudSurface.Card);
                }
            }
            if (crewWallet != null)
                crewWallet.text = $"보유  코인 {Progress.coins:N0} · 목재 {Progress.wood:N0} · 광석 {Progress.ore:N0}";
            if (trainWallet != null)
                trainWallet.text = $"코인 {Progress.coins:N0}\n목재 {Progress.wood:N0} · 광석 {Progress.ore:N0}";
            int availableTrainUpgrades = 0;
            for (int i = 0; i < TrainUpgradeRules.Count; i++)
            {
                var upgrade = (TrainUpgrade)i;
                int level = Progress.TrainLevel(upgrade);
                bool canUpgrade = Progress.CanUpgradeTrain(upgrade);
                bool maxLevel = level >= TrainUpgradeRules.MaxLevel;
                if (canUpgrade) availableTrainUpgrades++;
                if (trainLevelLabels[i] == null) continue;
                trainLevelLabels[i].text = $"Lv.{level} / {TrainUpgradeRules.MaxLevel}";
                trainEffects[i].text = TrainEffect(upgrade, level);
                TrainUpgradeCost cost = TrainUpgradeRules.Cost(level);
                trainStates[i].text = maxLevel ? "최고 레벨 ✓" : canUpgrade ? $"강화 가능 · 코인 {cost.Coins:N0}" :
                    $"코인 {cost.Coins:N0} · 목재 {cost.Wood:N0} · 광석 {cost.Ore:N0}";
                trainStates[i].color = maxLevel ? NightHudTheme.Amber : canUpgrade ? NightHudTheme.Mint : NightHudTheme.Cream;
                trainGrowth[i].fillAmount = level / (float)TrainUpgradeRules.MaxLevel;
            }
            if (claimAll != null)
            {
                claimAll.interactable = availableGifts > 0;
                claimAllCaption.text = availableGifts > 0 ? $"모두 받기 ({availableGifts})" : "오늘 수령 완료";
                theme.ButtonFace(claimAll.GetComponent<Image>(), claimAllCaption, availableGifts > 0 ? HudSurface.Primary : HudSurface.Card);
            }
            TimeSpan remaining = now.Date.AddDays(1) - now;
            if (resetLabel != null)
                resetLabel.text = $"자정 갱신 · {remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00} 후";
            bool showMessage = Time.unscaledTime < messageUntil;
            noticePanel.SetActive(showMessage && modal == null);
            if (giftNotice != null)
            {
                giftNotice.text = showMessage ? message.text : "동물마다 하루에 한 번 받을 수 있어요";
                giftNotice.color = showMessage ? NightHudTheme.Mint : NightHudTheme.Muted;
            }
            UpdateBadge(growthBadge, availableUpgrades);
            UpdateBadge(giftBadge, availableGifts);
            UpdateBadge(trainBadge, availableTrainUpgrades);
            RefreshNavigation();
            if (equipmentDialog != null) RefreshEquipment();
        }

        static void UpdateBadge(Text label, int count)
        {
            label.text = count.ToString();
            label.transform.parent.gameObject.SetActive(count > 0);
        }

        void Claim(int animal)
        {
            if (!host.ClaimAnimalGift(animal)) { Refresh(); return; }
            detailAtmosphere.Celebrate(giftIcons[animal], NightHudTheme.Amber);
            Notify(WorkshopProgress.AnimalName(animal) + "에게서 " + WorkshopProgress.GiftLabel(animal) + " 받았어요!");
            Refresh();
        }

        void ClaimAll()
        {
            int claimed = 0;
            DateTime now = DateTime.Now;
            for (int animal = 0; animal < WorkshopProgress.CrewCount; animal++)
                if (Progress.CanClaim(animal, now) && host.ClaimAnimalGift(animal))
                {
                    claimed++;
                    detailAtmosphere.Celebrate(giftIcons[animal], NightHudTheme.Amber);
                }
            if (claimed > 0) Notify($"오늘 선물 {claimed}개를 받았어요!");
            Refresh();
        }

        void OpenUpgrade(int animal, string feedback = null)
        {
            int goal = WorkshopProgress.AnimalGrowthGoal(animal);
            var card = Dialog(WorkshopProgress.AnimalName(animal) + " 업그레이드", 940, WorkshopMenu.Crew, OpenCrewMenu);
            var upgradeIcon = Icon(card, GameArt.Animal(animal), new Rect(28, 112, 136, 136));
            int level = Progress.levels[animal];
            bool maxLevel = level >= WorkshopProgress.MaxLevel;
            int efficiency = Mathf.RoundToInt((Progress.WorkFactor(animal) - 1) * 100);
            Heading(card, maxLevel ? $"Lv.{level} · 최고 레벨" : $"Lv.{level}  →  Lv.{level + 1}", new Rect(184, 112, 428, 48), 32);
            Label(card, maxLevel ? $"작업 효율 +{efficiency}%\n장비 보너스 포함" :
                $"작업 효율 +{efficiency}% → +{efficiency + 10}%\n장비 보너스 포함", new Rect(184, 168, 428, 80), 24).color = NightHudTheme.Mint;
            var costs = Panel("Upgrade materials", card, new Rect(28, 264, 584, 252), HudSurface.Card);
            if (maxLevel)
                Label(costs.transform, "모든 성장을 마쳤어요!\n장비 교체로 역할에 맞게 준비해 보세요.", new Rect(24, 54, 536, 144), 26);
            else
            {
                Label(costs.transform, "재료", new Rect(20, 12, 100, 36), 24);
                Label(costs.transform, "보유 / 필요", new Rect(130, 12, 250, 36), 24);
                Label(costs.transform, "상태", new Rect(396, 12, 164, 36), 24);
                UpgradeCostRow(costs.transform, "코인", Progress.coins, level * 100, 62);
                UpgradeCostRow(costs.transform, "목재", Progress.wood, level * 10, 124);
                UpgradeCostRow(costs.transform, "광석", Progress.ore, level * 5, 186);
            }
            bool canUpgrade = Progress.CanUpgrade(animal);
            var status = Label(card, feedback ?? (maxLevel ? "최고 레벨 달성!" : canUpgrade ?
                "재료가 준비됐어요. 한 단계 성장시킬 수 있어요." : GrowthReplayHint(goal)), new Rect(28, 532, 584, 64), 24);
            status.color = feedback != null || canUpgrade || maxLevel ? NightHudTheme.Mint : NightHudTheme.Amber;
            var upgrade = Action(card, maxLevel ? "최고 레벨 달성" : canUpgrade ? "업그레이드" : "재료 부족",
                new Rect(28, 614, 584, 88), () => {
                    if (host.UpgradeAnimal(animal))
                    {
                        string notice = $"{WorkshopProgress.AnimalName(animal)} Lv.{Progress.levels[animal]} 성장 완료!";
                        Notify(notice);
                        Refresh(); OpenUpgrade(animal, notice);
                    }
                }, out var upgradeCaption);
            upgrade.interactable = canUpgrade;
            theme.ButtonFace(upgrade.GetComponent<Image>(), upgradeCaption, canUpgrade ? HudSurface.Primary : HudSurface.Card);
            if (!canUpgrade) upgradeCaption.color = NightHudTheme.Muted;
            Label(card, "고유 특기: " + AnimalSpecialties.Description(host.BaseAnimal(animal).specialty) +
                "\n작업 특기는 성장·도구 효율에 곱해집니다. 모두 모든 작업 가능\n성장·장비 변경은 새 여행부터 적용", new Rect(28, 712, 584, 96), 20).color = NightHudTheme.Muted;
            Action(card, canUpgrade || maxLevel ? "친구 목록으로" : "이 강화를 목표로 재료 모으기", new Rect(28, 820, 584, 88), () => {
                if (canUpgrade || maxLevel) BackFromModal();
                else host.PlanGrowthReplay(goal);
            }, out _);
            if (feedback != null) detailAtmosphere.Celebrate(upgradeIcon.rectTransform, NightHudTheme.Mint);
        }

        void UpgradeCostRow(Transform parent, string resource, int owned, int required, float y)
        {
            Label(parent, resource, new Rect(20, y, 100, 50), 24);
            Label(parent, $"{owned:N0} / {required:N0}", new Rect(130, y, 250, 50), 24);
            int missing = Mathf.Max(0, required - owned);
            var status = Label(parent, missing > 0 ? $"{missing:N0} 부족" : "충분", new Rect(396, y, 164, 50), 22);
            status.color = missing > 0 ? NightHudTheme.Danger : NightHudTheme.Mint;
        }

        void OpenEquipment(int item)
        {
            // Explicit animal choice prevents a previous upgrade from deciding
            // who receives equipment. Changes within this dialog retain that choice.
            equipmentItem = item;
            equipmentAnimal = -1;
            equipmentFeedback = "";
            equipmentDialog = Dialog("장비 교체", 1068, WorkshopMenu.Equipment);
            var card = equipmentDialog;
            Heading(card, "1. 장착할 친구 선택", new Rect(28, 108, 584, 34), 24);
            for (int i = 0; i < 3; i++)
            {
                int animal = i;
                var button = Action(card, "", new Rect(28 + i * 198, 152, 188, 192), () => {
                    equipmentAnimal = animal; equipmentFeedback = ""; RefreshEquipment();
                }, out _);
                animalSurfaces[i] = button.GetComponent<Image>();
                animalSelection[i] = theme.Border(animalSurfaces[i], NightHudTheme.Mint, 1);
                equipmentAnimalIcons[i] = Icon(button.transform, GameArt.Animal(i), new Rect(12, 12, 56, 64)).rectTransform;
                Label(button.transform, WorkshopProgress.AnimalName(i), new Rect(76, 12, 100, 32), 24);
                animalSelectionLabels[i] = Label(button.transform, "", new Rect(76, 49, 100, 28), 20);
                for (int slot = 0; slot < WorkshopProgress.SlotCount; slot++)
                    animalSlots[i, slot] = Label(button.transform, "", new Rect(12, 88 + slot * 32, 164, 28), 20);
            }
            Heading(card, "2. 보유한 장비 선택 · 교체 무료", new Rect(28, 360, 584, 34), 24);
            for (int i = 0; i < WorkshopProgress.SlotCount; i++)
            {
                var slot = (EquipmentSlot)i;
                var tab = Action(card, "", new Rect(28 + i * 198, 404, 188, 72), () => ChooseEquipmentSlot(slot), out slotLabels[i]);
                slotSurfaces[i] = tab.GetComponent<Image>();
                slotSelection[i] = theme.Border(slotSurfaces[i], NightHudTheme.Mint, 1);
            }
            for (int i = 0; i < 2; i++)
            {
                int choice = i;
                var option = Action(card, "", new Rect(28 + i * 302, 488, 282, 144), () => {
                    equipmentItem = WorkshopProgress.ItemInSlot(WorkshopProgress.SlotFor(equipmentItem), choice);
                    equipmentFeedback = ""; RefreshEquipment();
                }, out _);
                itemSurfaces[i] = option.GetComponent<Image>();
                itemSelection[i] = theme.Border(itemSurfaces[i], NightHudTheme.Mint, 1);
                itemIcons[i] = Icon(option.transform, null, new Rect(14, 14, 72, 80));
                itemNames[i] = Label(option.transform, "", new Rect(98, 12, 170, 34), 25);
                itemEffects[i] = Label(option.transform, "", new Rect(98, 50, 170, 54), 22);
                itemStates[i] = Label(option.transform, "", new Rect(16, 112, 250, 28), 22);
            }
            var preview = Panel("Equipment comparison", card, new Rect(28, 648, 584, 180), HudSurface.Card);
            equipmentTitle = Label(preview.transform, "", new Rect(16, 8, 552, 32), 24);
            equipmentComparison = Label(preview.transform, "", new Rect(16, 44, 552, 40), 25);
            equipmentEffect = Label(preview.transform, "", new Rect(16, 88, 552, 38), 22);
            equipmentRetained = Label(preview.transform, "", new Rect(16, 132, 552, 32), 21);
            equipmentRetained.color = NightHudTheme.Muted;
            equipmentNotice = Label(card, "", new Rect(28, 836, 584, 36), 22);
            equipmentNotice.color = NightHudTheme.Mint;
            equipmentApply = Action(card, "", new Rect(28, 888, 584, 88), ApplyEquipment, out equipmentApplyCaption);
            theme.ButtonFace(equipmentApply.GetComponent<Image>(), equipmentApplyCaption, HudSurface.Primary);
            equipmentRemove = Action(card, "", new Rect(420, 888, 192, 88), RemoveSelectedEquipment, out equipmentRemoveCaption);
            equipmentRemoveCaption.color = NightHudTheme.Muted;
            equipmentTiming = Label(card, "", new Rect(28, 984, 584, 56), 20);
            equipmentTiming.color = NightHudTheme.Muted;
            RefreshEquipment();
        }

        void ChooseEquipmentSlot(EquipmentSlot slot)
        {
            if (WorkshopProgress.SlotFor(equipmentItem) == slot) return;
            int current = Progress.EquippedItem(equipmentAnimal, slot);
            equipmentItem = current >= 0 ? current : WorkshopProgress.ItemInSlot(slot, 0);
            equipmentFeedback = "";
            RefreshEquipment();
        }

        void RefreshEquipment()
        {
            bool selected = equipmentAnimal >= 0 && equipmentAnimal < WorkshopProgress.CrewCount;
            EquipmentSlot slot = WorkshopProgress.SlotFor(equipmentItem);
            bool removable = slot != EquipmentSlot.Tool;
            for (int i = 0; i < 3; i++)
            {
                bool active = i == equipmentAnimal;
                theme.PaintSurface(animalSurfaces[i], active ? HudSurface.Selected : HudSurface.Card);
                animalSelection[i].gameObject.SetActive(active);
                animalSelectionLabels[i].text = active ? "선택됨 ✓" : "선택하기";
                animalSelectionLabels[i].color = active ? NightHudTheme.Mint : NightHudTheme.Cream;
                for (int s = 0; s < WorkshopProgress.SlotCount; s++)
                    animalSlots[i, s].text = WorkshopProgress.SlotName((EquipmentSlot)s) + ": " + WorkshopProgress.EquipmentName(Progress.EquippedItem(i, (EquipmentSlot)s));
            }
            for (int i = 0; i < WorkshopProgress.SlotCount; i++)
            {
                bool activeSlot = i == (int)slot;
                theme.PaintSurface(slotSurfaces[i], activeSlot ? HudSurface.Selected : HudSurface.Card);
                slotSelection[i].gameObject.SetActive(activeSlot);
                slotLabels[i].text = WorkshopProgress.SlotName((EquipmentSlot)i) + (activeSlot ? " ✓" : "");
            }
            int choices = WorkshopProgress.SlotChoiceCount(slot);
            for (int i = 0; i < itemSurfaces.Length; i++)
            {
                itemSurfaces[i].gameObject.SetActive(i < choices);
                if (i >= choices) continue;
                float width = choices == 1 ? 584 : 282;
                At(itemSurfaces[i].rectTransform, new Rect(28 + i * 302, 488, width, 144));
                At(itemNames[i].rectTransform, new Rect(98, 12, width - 112, 34));
                At(itemEffects[i].rectTransform, new Rect(98, 50, width - 112, 54));
                At(itemStates[i].rectTransform, new Rect(16, 112, width - 32, 28));
                int item = WorkshopProgress.ItemInSlot(slot, i);
                bool activeItem = item == equipmentItem;
                bool worn = selected && Progress.IsEquipped(equipmentAnimal, item);
                theme.PaintSurface(itemSurfaces[i], activeItem ? HudSurface.Selected : HudSurface.Card);
                itemSelection[i].gameObject.SetActive(activeItem);
                itemIcons[i].sprite = equipmentSprites[item];
                itemIcons[i].enabled = itemIcons[i].sprite != null;
                itemNames[i].text = WorkshopProgress.EquipmentName(item);
                itemEffects[i].text = WorkshopProgress.EquipmentEffect(item);
                itemStates[i].text = worn ? $"장착 중 · 남음 {Progress.AvailableCount(item)}" : $"보유 {Progress.OwnedCount(item)} · 남음 {Progress.AvailableCount(item)}";
                itemStates[i].color = worn || activeItem ? NightHudTheme.Mint : NightHudTheme.Muted;
            }
            int current = Progress.EquippedItem(equipmentAnimal, slot);
            bool equipped = selected && current == equipmentItem;
            equipmentTitle.text = selected ? WorkshopProgress.AnimalName(equipmentAnimal) + " · " + WorkshopProgress.SlotName(slot) + " 교체 미리보기" : "위에서 장착할 친구를 선택하세요";
            equipmentComparison.text = !selected ? "친구마다 장비를 따로 장착해요" : equipped ?
                WorkshopProgress.EquipmentName(equipmentItem) + " · 이미 장착 중" :
                WorkshopProgress.EquipmentName(current) + "  →  " + WorkshopProgress.EquipmentName(equipmentItem);
            equipmentEffect.text = !selected ? "도구 · 가방 · 신발을 하나씩 장착할 수 있어요" : equipped ?
                "장비 효과: " + WorkshopProgress.EquipmentEffect(equipmentItem) :
                (current < 0 ? "추가 효과 없음" : WorkshopProgress.EquipmentEffect(current)) + " → " + WorkshopProgress.EquipmentEffect(equipmentItem);
            if (selected && slot == EquipmentSlot.Boots)
            {
                float speed = host.BaseAnimalSpeed(equipmentAnimal);
                equipmentEffect.text = $"이동 속도 {speed * Progress.MoveFactor(equipmentAnimal):0.00} → {speed * (1f + WorkshopProgress.MovementBonus(equipmentItem)):0.00}칸/초";
            }
            if (selected && slot == EquipmentSlot.Bag)
            {
                var definition = host.BaseAnimal(equipmentAnimal);
                int capacity = definition.resourceCapacity;
                equipmentEffect.text = $"자원 {capacity + (current == 2 ? 2 : 0)} → {capacity + (equipmentItem == 2 ? 2 : 0)}개 · " +
                    $"레일 {definition.railCapacity + (current == 3 ? 1 : 0)} → {definition.railCapacity + (equipmentItem == 3 ? 1 : 0)}개";
            }
            string retained = "";
            if (selected)
                for (int s = 0; s < WorkshopProgress.SlotCount; s++)
                    if (s != (int)slot)
                        retained += (retained.Length == 0 ? "" : " · ") + WorkshopProgress.SlotName((EquipmentSlot)s) + ": " + WorkshopProgress.EquipmentName(Progress.EquippedItem(equipmentAnimal, (EquipmentSlot)s));
            equipmentRetained.text = selected ? retained + " 유지" : "친구 선택 후 ‘장착’을 눌러야 변경돼요";
            equipmentNotice.text = equipmentFeedback.Length > 0 ? equipmentFeedback :
                selected && !equipped && Progress.OwnedCount(equipmentItem) > 0 && Progress.AvailableCount(equipmentItem) == 0 ? "다른 친구가 사용 중이에요. 먼저 교체·해제해 주세요." :
                "다음 장비 보상: " + WorkshopProgress.EquipmentName(Progress.NextEquipmentReward) + " +1";
            equipmentApply.interactable = Progress.CanEquip(equipmentAnimal, equipmentItem);
            theme.ButtonFace(equipmentApply.GetComponent<Image>(), equipmentApplyCaption,
                equipmentApply.interactable ? HudSurface.Primary : HudSurface.Card);
            if (!equipmentApply.interactable) equipmentApplyCaption.color = NightHudTheme.Muted;
            equipmentApplyCaption.text = !selected ? "친구를 먼저 선택하세요" : equipped ? WorkshopProgress.AnimalName(equipmentAnimal) + " · 장착 중" :
                Progress.OwnedCount(equipmentItem) == 0 ? "플레이로 장비를 획득하세요" : Progress.AvailableCount(equipmentItem) == 0 ? "다른 친구가 사용 중" :
                WorkshopProgress.AnimalName(equipmentAnimal) + " · " + WorkshopProgress.EquipmentName(equipmentItem) + " 장착";
            At(equipmentApply.GetComponent<RectTransform>(), new Rect(28, 888, removable ? 380 : 584, 88));
            At(equipmentApplyCaption.rectTransform, new Rect(8, 4, removable ? 364 : 568, 80));
            equipmentRemove.gameObject.SetActive(removable);
            equipmentRemove.interactable = selected && Progress.EquippedItem(equipmentAnimal, slot) >= 0;
            equipmentRemoveCaption.text = WorkshopProgress.SlotName(slot) + " 해제";
            equipmentTiming.text = host.HasEnteredStage && !host.Game.Finished ?
                "새 여행부터 적용됩니다.\n진행 중인 판에 적용하려면 난이도 선택 → 새로 시작" : "장착한 장비는 다음에 시작하는 여행에 적용돼요.";
        }

        void ApplyEquipment()
        {
            if (!host.EquipAnimal(equipmentAnimal, equipmentItem)) return;
            detailAtmosphere.Celebrate(equipmentAnimalIcons[equipmentAnimal], NightHudTheme.Mint);
            equipmentFeedback = WorkshopProgress.AnimalName(equipmentAnimal) + " · " + WorkshopProgress.EquipmentName(equipmentItem) + " 장착 완료!";
            Notify(equipmentFeedback);
            Refresh();
        }

        void RemoveSelectedEquipment()
        {
            EquipmentSlot slot = WorkshopProgress.SlotFor(equipmentItem);
            string previous = WorkshopProgress.EquipmentName(Progress.EquippedItem(equipmentAnimal, slot));
            if (!host.RemoveAnimalEquipment(equipmentAnimal, slot)) return;
            detailAtmosphere.Celebrate(equipmentAnimalIcons[equipmentAnimal], NightHudTheme.Mint);
            equipmentFeedback = WorkshopProgress.AnimalName(equipmentAnimal) + " · " + previous + " 해제 완료!";
            Notify(equipmentFeedback);
            Refresh();
        }

        Transform Dialog(string title, float height = 940, WorkshopMenu activeMenu = WorkshopMenu.Home, UnityAction back = null)
        {
            CloseModal(); ClearFocus();
            currentMenu = activeMenu; modalBack = back;
            RefreshNavigation();
            noticePanel.SetActive(false);
            var shade = MakeRect("Dialog blocker", page).gameObject.AddComponent<Image>();
            Stretch(shade.rectTransform);
            shade.color = NightHudTheme.Veil;
            shade.raycastTarget = true;
            modal = shade.gameObject;
            var card = Panel("Workshop detail", shade.transform, new Rect(40, (Height - height) * 0.5f, 640, height));
            MenuRevealView.Attach(card.gameObject);
            detailAtmosphere = MenuAtmosphereView.Create(card.transform, MenuAtmosphere.Frame,
                activeMenu == WorkshopMenu.Crew || activeMenu == WorkshopMenu.Equipment ? NightHudTheme.Mint : NightHudTheme.Amber);
            Heading(card.transform, title, new Rect(28, 20, 480, 56), 30);
            if (back != null)
                Action(card.transform, "뒤로", new Rect(524, 12, 88, 80), BackFromModal, out _);
            else
                AddCloseButton(card.transform);
            Divider(card.transform, 100, 584, 28);
            return card.transform;
        }

        void AddCloseButton(Transform parent)
        {
            var surface = Panel("Close dialog", parent, new Rect(524, 8, 88, 88), HudSurface.Card);
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.onClick.AddListener(() => { CloseModal(); host.PlayUiClick(); });
            NightHudTheme.StyleButton(button);

            // Draw the cross directly: font glyphs and text line height must
            // never make the only close control appear empty.
            for (int i = 0; i < 2; i++)
            {
                var stroke = MakeRect("Close icon stroke " + i, surface.transform).gameObject.AddComponent<Image>();
                var rect = stroke.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(44, 5);
                rect.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45 : -45);
                stroke.color = NightHudTheme.Cream;
                stroke.raycastTarget = false;
            }
        }

        void CloseModal()
        {
            if (modal != null) { modal.SetActive(false); Destroy(modal); }
            modal = null; modalBack = null; currentMenu = WorkshopMenu.Home;
            detailAtmosphere = null;
            equipmentDialog = null;
            crewWallet = trainWallet = resetLabel = giftNotice = claimAllCaption = null;
            claimAll = null;
            for (int i = 0; i < 3; i++)
            {
                crewLabels[i] = crewLevels[i] = crewStatus[i] = giftLabels[i] = null;
                crewGrowth[i] = null; gifts[i] = null;
                giftIcons[i] = equipmentAnimalIcons[i] = null;
            }
            for (int i = 0; i < TrainUpgradeRules.Count; i++)
            {
                trainLevelLabels[i] = trainEffects[i] = trainStates[i] = null;
                trainGrowth[i] = null;
            }
            RefreshNavigation();
            ClearFocus();
        }

        void BackFromModal()
        {
            var back = modalBack;
            CloseModal();
            back?.Invoke();
        }

        void Notify(string text) { message.text = text; messageUntil = Time.unscaledTime + 4f; }
        static void ClearFocus() { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }

        public void GoBack()
        {
            if (modal != null) BackFromModal();
            else if (host.HasEnteredStage && !host.Game.Finished) host.EnterStage(host.StageNumber);
        }

        void Update()
        {
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + 1f; Refresh(); }
        }

        void LateUpdate() { Layout(); }
        void Layout()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = host.ContentSafeArea;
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
        Image Panel(string name, Transform parent, Rect bounds, HudSurface role = HudSurface.Panel)
        {
            var surface = MakeRect(name, parent).gameObject.AddComponent<Image>();
            At(surface.rectTransform, bounds);
            surface.raycastTarget = false; theme.PaintSurface(surface, role);
            return surface;
        }
        Text Heading(Transform parent, string title, Rect bounds, int size)
        {
            var label = Label(parent, title, bounds, size);
            label.alignment = TextAnchor.MiddleLeft;
            label.fontStyle = FontStyle.Bold;
            return label;
        }
        void Divider(Transform parent, float y, float width = 624, float left = 24)
        {
            var line = MakeRect("Section divider", parent).gameObject.AddComponent<Image>();
            At(line.rectTransform, new Rect(left, y, width, 1));
            var color = NightHudTheme.Brass; color.a = 0.45f;
            line.color = color; line.raycastTarget = false;
        }
        Text Label(Transform parent, string value, Rect bounds, int size)
        {
            var label = MakeRect("Label", parent).gameObject.AddComponent<Text>();
            At(label.rectTransform, bounds); label.text = value;
            NightHudTheme.StyleText(label, font, size);
            return label;
        }
        Button Action(Transform parent, string title, Rect bounds, UnityAction action, out Text caption)
        {
            var surface = Panel(title, parent, bounds, HudSurface.Card); surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>(); button.targetGraphic = surface;
            button.onClick.AddListener(() => { action(); host.PlayUiClick(); });
            NightHudTheme.StyleButton(button);
            caption = Label(surface.transform, title, new Rect(8, 4, bounds.width - 16, bounds.height - 8), 25);
            caption.fontStyle = FontStyle.Bold;
            return button;
        }
        Image Icon(Transform parent, Sprite sprite, Rect bounds, bool useSpriteMesh = false)
        {
            var icon = MakeRect("Icon", parent).gameObject.AddComponent<Image>();
            At(icon.rectTransform, bounds); icon.sprite = sprite; icon.preserveAspect = true;
            icon.useSpriteMesh = useSpriteMesh;
            icon.raycastTarget = false; icon.enabled = sprite != null;
            return icon;
        }
        void OnDestroy()
        {
            skin?.Dispose();
            foreach (var sprite in equipmentSprites) if (sprite != null) Destroy(sprite);
        }
    }
}
