using System;

namespace RailwayAnimals
{
    public enum EquipmentSlot { Tool, Bag, Boots }

    // Persistent workshop economy only. Never transfers cargo to/from a running simulation.
    [Serializable]
    public sealed class WorkshopProgress
    {
        public const int CrewCount = 3, MaxLevel = 10, EquipmentCount = 5, SlotCount = 3;
        public const int CurrentVersion = 3;
        static readonly int[] ClearItems = { 4, 1, 2, 3 };
        public int version = CurrentVersion;
        public int coins = 300, wood = 60, ore = 30;
        public int[] levels = { 1, 1, 1 };
        // Retained only to read existing v1 saves; gameplay uses the slot arrays.
        public int[] equipment = { 0, 0, 0 };
        public int[] toolEquipment = { 0, 0, 0 };
        public int[] bagEquipment = { -1, -1, -1 };
        public int[] bootsEquipment = { -1, -1, -1 };
        // Total copies, including equipped copies. Each friend starts with basic gloves.
        public int[] ownedEquipment = { CrewCount, 0, 0, 0, 0 };
        // Reward order and inventory share one save record. One item is earned per completed run.
        public int equipmentRewardSequence;
        public int[] claimedDays = { 0, 0, 0 };
        public int revision;

        public static string AnimalName(int animal) => animal == 0 ? "비버" : animal == 1 ? "곰" : "너구리";
        public static string EquipmentName(int item) => item == 1 ? "작업 도구" : item == 2 ? "운반 가방" : item == 3 ? "레일 가방" :
            item == 4 ? "가벼운 신발" : item == 0 ? "기본 장갑" : "없음";
        public static string EquipmentEffect(int item) => item == 1 ? "작업 효율 +15%" : item == 2 ? "자원 운반량 +2" : item == 3 ? "레일 운반량 +1" :
            item == 4 ? "이동 속도 +10%" : "기본 능력치";
        public static EquipmentSlot SlotFor(int item) => item >= 4 ? EquipmentSlot.Boots : item >= 2 ? EquipmentSlot.Bag : EquipmentSlot.Tool;
        public static string SlotName(EquipmentSlot slot) => slot == EquipmentSlot.Tool ? "도구" : slot == EquipmentSlot.Bag ? "가방" : "신발";
        public static int ItemInSlot(EquipmentSlot slot, int choice) => (int)slot * 2 + choice;
        public static int SlotChoiceCount(EquipmentSlot slot) => slot == EquipmentSlot.Boots ? 1 : 2;
        public static float MovementBonus(int item) => item == 4 ? 0.1f : 0f;
        public static string GiftLabel(int animal) => animal == 0 ? "목재 50" : animal == 1 ? "광석 30" : "코인 150";
        public static int DayKey(DateTime localTime) => localTime.Year * 10000 + localTime.Month * 100 + localTime.Day;
        static bool ValidAnimal(int animal) => animal >= 0 && animal < CrewCount;
        static bool ValidItem(int item) => item >= 0 && item < EquipmentCount;
        static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

        public void Normalize()
        {
            coins = Clamp(coins, 0, 999999); wood = Clamp(wood, 0, 999999); ore = Clamp(ore, 0, 999999);
            levels = Resize(levels, 1); equipment = Resize(equipment, 0); claimedDays = Resize(claimedDays, 0);
            toolEquipment = Resize(toolEquipment, 0); bagEquipment = Resize(bagEquipment, -1);
            bootsEquipment = Resize(bootsEquipment, -1);
            var inventory = new int[EquipmentCount];
            for (int item = 0; item < EquipmentCount; item++)
                inventory[item] = ownedEquipment != null && item < ownedEquipment.Length ? Clamp(ownedEquipment[item], 0, 999999) : 0;
            // v1/v2 supplied every old item to every friend. Keep those existing possessions.
            if (version < 3)
                for (int item = 0; item < 4; item++) inventory[item] = Math.Max(CrewCount, inventory[item]);
            inventory[0] = Math.Max(CrewCount, inventory[0]);
            ownedEquipment = inventory;
            var assigned = new int[EquipmentCount];
            for (int i = 0; i < CrewCount; i++)
            {
                levels[i] = Clamp(levels[i], 1, MaxLevel);
                equipment[i] = Clamp(equipment[i], 0, 3);
                if (version < 2)
                {
                    toolEquipment[i] = equipment[i] == 1 ? 1 : 0;
                    bagEquipment[i] = equipment[i] >= 2 ? equipment[i] : -1;
                }
                if (toolEquipment[i] != 0 && toolEquipment[i] != 1) toolEquipment[i] = 0;
                if (bagEquipment[i] != 2 && bagEquipment[i] != 3) bagEquipment[i] = -1;
                if (bootsEquipment[i] != 4) bootsEquipment[i] = -1;
                if (assigned[toolEquipment[i]] >= ownedEquipment[toolEquipment[i]]) toolEquipment[i] = 0;
                assigned[toolEquipment[i]]++;
                if (bagEquipment[i] >= 0)
                {
                    if (assigned[bagEquipment[i]] >= ownedEquipment[bagEquipment[i]]) bagEquipment[i] = -1;
                    else assigned[bagEquipment[i]]++;
                }
                if (bootsEquipment[i] >= 0)
                {
                    if (assigned[bootsEquipment[i]] >= ownedEquipment[bootsEquipment[i]]) bootsEquipment[i] = -1;
                    else assigned[bootsEquipment[i]]++;
                }
                claimedDays[i] = Math.Max(0, claimedDays[i]);
            }
            equipmentRewardSequence = Math.Max(0, equipmentRewardSequence) % ClearItems.Length;
            version = Math.Max(version, CurrentVersion);
        }

        static int[] Resize(int[] source, int fallback)
        {
            var result = new int[CrewCount];
            for (int i = 0; i < CrewCount; i++) result[i] = source != null && i < source.Length ? source[i] : fallback;
            return result;
        }

        public bool CanUpgrade(int animal) => ValidAnimal(animal) && levels[animal] < MaxLevel &&
            coins >= levels[animal] * 100 && wood >= levels[animal] * 10 && ore >= levels[animal] * 5;

        public bool Upgrade(int animal)
        {
            if (!CanUpgrade(animal)) return false;
            int level = levels[animal];
            coins -= level * 100; wood -= level * 10; ore -= level * 5;
            levels[animal]++; revision++;
            return true;
        }

        public int EquippedItem(int animal, EquipmentSlot slot) => !ValidAnimal(animal) ? -1 :
            slot == EquipmentSlot.Tool ? toolEquipment[animal] : slot == EquipmentSlot.Bag ? bagEquipment[animal] :
            slot == EquipmentSlot.Boots ? bootsEquipment[animal] : -1;

        public bool IsEquipped(int animal, int item) => ValidAnimal(animal) && ValidItem(item) &&
            EquippedItem(animal, SlotFor(item)) == item;

        public int OwnedCount(int item) => ValidItem(item) ? ownedEquipment[item] : 0;

        public int EquippedCount(int item)
        {
            if (!ValidItem(item)) return 0;
            int count = 0;
            for (int animal = 0; animal < CrewCount; animal++) if (IsEquipped(animal, item)) count++;
            return count;
        }

        public int AvailableCount(int item) => Math.Max(0, OwnedCount(item) - EquippedCount(item));
        public bool CanEquip(int animal, int item) => ValidAnimal(animal) && ValidItem(item) &&
            !IsEquipped(animal, item) && AvailableCount(item) > 0;

        // Equip a free owned copy. Swapping releases the previous item without changing totals.
        public bool Equip(int animal, int item)
        {
            if (!CanEquip(animal, item)) return false;
            if (SlotFor(item) == EquipmentSlot.Tool) toolEquipment[animal] = item;
            else if (SlotFor(item) == EquipmentSlot.Bag) bagEquipment[animal] = item;
            else bootsEquipment[animal] = item;
            revision++;
            return true;
        }

        public bool RemoveBag(int animal) => RemoveEquipment(animal, EquipmentSlot.Bag);

        public bool RemoveEquipment(int animal, EquipmentSlot slot)
        {
            if (!ValidAnimal(animal) || (slot != EquipmentSlot.Bag && slot != EquipmentSlot.Boots) || EquippedItem(animal, slot) < 0) return false;
            if (slot == EquipmentSlot.Bag) bagEquipment[animal] = -1;
            else bootsEquipment[animal] = -1;
            revision++;
            return true;
        }

        public int NextEquipmentReward => ClearItems[equipmentRewardSequence % ClearItems.Length];

        // Called once per won run by the host, including repeat clears.
        public int AwardStageClear()
        {
            int item = NextEquipmentReward;
            ownedEquipment[item] = Math.Min(999999, ownedEquipment[item] + 1);
            equipmentRewardSequence = (equipmentRewardSequence + 1) % ClearItems.Length;
            return item;
        }

        public bool CanClaim(int animal, DateTime localTime) => ValidAnimal(animal) && DayKey(localTime) > claimedDays[animal];

        public bool Claim(int animal, DateTime localTime)
        {
            if (!CanClaim(animal, localTime)) return false;
            claimedDays[animal] = DayKey(localTime);
            if (animal == 0) wood = Math.Min(999999, wood + 50);
            else if (animal == 1) ore = Math.Min(999999, ore + 30);
            else coins = Math.Min(999999, coins + 150);
            return true;
        }

        public float WorkFactor(int animal) => 1f + (levels[animal] - 1) * 0.1f + (toolEquipment[animal] == 1 ? 0.15f : 0f);
        public float MoveFactor(int animal) => 1f + MovementBonus(EquippedItem(animal, EquipmentSlot.Boots));

        // Called only on a fresh runtime config, never on the source asset or existing agents.
        public void ApplyTo(GameConfig config)
        {
            var definitions = new AnimalDefinition[config.animals.Length];
            for (int i = 0; i < definitions.Length; i++)
            {
                var original = config.animals[i];
                bool supported = i < CrewCount;
                definitions[i] = new AnimalDefinition(original.displayName, original.color) {
                    speed = original.speed * (supported ? MoveFactor(i) : 1f),
                    workMultiplier = original.workMultiplier * (supported ? WorkFactor(i) : 1f),
                    resourceCapacity = original.resourceCapacity + (supported && bagEquipment[i] == 2 ? 2 : 0),
                    railCapacity = original.railCapacity + (supported && bagEquipment[i] == 3 ? 1 : 0)
                };
            }
            config.animals = definitions;
        }
    }
}
