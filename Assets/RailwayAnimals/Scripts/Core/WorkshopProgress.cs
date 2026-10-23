using System;

namespace RailwayAnimals
{
    public enum EquipmentSlot { Tool, Bag }

    // Persistent workshop economy only. Never transfers cargo to/from a running simulation.
    [Serializable]
    public sealed class WorkshopProgress
    {
        public const int CrewCount = 3, MaxLevel = 10, EquipmentCount = 4;
        public const int CurrentVersion = 2;
        public int version = CurrentVersion;
        public int coins = 300, wood = 60, ore = 30;
        public int[] levels = { 1, 1, 1 };
        // Retained only to read existing v1 saves; gameplay uses the two slot arrays.
        public int[] equipment = { 0, 0, 0 };
        public int[] toolEquipment = { 0, 0, 0 };
        public int[] bagEquipment = { -1, -1, -1 };
        public int[] claimedDays = { 0, 0, 0 };
        public int revision;

        public static string AnimalName(int animal) => animal == 0 ? "비버" : animal == 1 ? "곰" : "너구리";
        public static string EquipmentName(int item) => item == 1 ? "작업 도구" : item == 2 ? "운반 가방" : item == 3 ? "레일 가방" : item == 0 ? "기본 장갑" : "없음";
        public static string EquipmentEffect(int item) => item == 1 ? "작업 효율 +15%" : item == 2 ? "자원 운반량 +2" : item == 3 ? "레일 운반량 +1" : "기본 능력치";
        public static EquipmentSlot SlotFor(int item) => item >= 2 ? EquipmentSlot.Bag : EquipmentSlot.Tool;
        public static string SlotName(EquipmentSlot slot) => slot == EquipmentSlot.Tool ? "도구" : "가방";
        public static string GiftLabel(int animal) => animal == 0 ? "목재 50" : animal == 1 ? "광석 30" : "코인 150";
        public static int DayKey(DateTime localTime) => localTime.Year * 10000 + localTime.Month * 100 + localTime.Day;
        static bool ValidAnimal(int animal) => animal >= 0 && animal < CrewCount;
        static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

        public void Normalize()
        {
            coins = Clamp(coins, 0, 999999); wood = Clamp(wood, 0, 999999); ore = Clamp(ore, 0, 999999);
            levels = Resize(levels, 1); equipment = Resize(equipment, 0); claimedDays = Resize(claimedDays, 0);
            toolEquipment = Resize(toolEquipment, 0); bagEquipment = Resize(bagEquipment, -1);
            for (int i = 0; i < CrewCount; i++)
            {
                levels[i] = Clamp(levels[i], 1, MaxLevel);
                equipment[i] = Clamp(equipment[i], 0, EquipmentCount - 1);
                if (version < CurrentVersion)
                {
                    toolEquipment[i] = equipment[i] == 1 ? 1 : 0;
                    bagEquipment[i] = equipment[i] >= 2 ? equipment[i] : -1;
                }
                if (toolEquipment[i] != 0 && toolEquipment[i] != 1) toolEquipment[i] = 0;
                if (bagEquipment[i] != 2 && bagEquipment[i] != 3) bagEquipment[i] = -1;
                claimedDays[i] = Math.Max(0, claimedDays[i]);
            }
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
            slot == EquipmentSlot.Tool ? toolEquipment[animal] : bagEquipment[animal];

        public bool IsEquipped(int animal, int item) => ValidAnimal(animal) && item >= 0 && item < EquipmentCount &&
            EquippedItem(animal, SlotFor(item)) == item;

        // Each animal owns its starter equipment; replacing one slot leaves the other intact.
        public bool Equip(int animal, int item)
        {
            if (!ValidAnimal(animal) || item < 0 || item >= EquipmentCount || IsEquipped(animal, item)) return false;
            if (SlotFor(item) == EquipmentSlot.Tool) toolEquipment[animal] = item;
            else bagEquipment[animal] = item;
            revision++;
            return true;
        }

        public bool RemoveBag(int animal)
        {
            if (!ValidAnimal(animal) || bagEquipment[animal] == -1) return false;
            bagEquipment[animal] = -1; revision++;
            return true;
        }

        public bool CanClaim(int animal, DateTime localTime) => ValidAnimal(animal) && DayKey(localTime) > claimedDays[animal];

        public bool Claim(int animal, DateTime localTime)
        {
            if (!CanClaim(animal, localTime)) return false;
            // Monotonic date stamp prevents a clock rollback from claiming an older day again.
            claimedDays[animal] = DayKey(localTime);
            if (animal == 0) wood = Math.Min(999999, wood + 50);
            else if (animal == 1) ore = Math.Min(999999, ore + 30);
            else coins = Math.Min(999999, coins + 150);
            return true;
        }

        public float WorkFactor(int animal) => 1f + (levels[animal] - 1) * 0.1f + (toolEquipment[animal] == 1 ? 0.15f : 0f);

        // Called only on a fresh runtime config, never on the source asset or existing agents.
        public void ApplyTo(GameConfig config)
        {
            var definitions = new AnimalDefinition[config.animals.Length];
            for (int i = 0; i < definitions.Length; i++)
            {
                var original = config.animals[i];
                bool supported = i < CrewCount;
                definitions[i] = new AnimalDefinition(original.displayName, original.color) {
                    speed = original.speed,
                    workMultiplier = original.workMultiplier * (supported ? WorkFactor(i) : 1f),
                    resourceCapacity = original.resourceCapacity + (supported && bagEquipment[i] == 2 ? 2 : 0),
                    railCapacity = original.railCapacity + (supported && bagEquipment[i] == 3 ? 1 : 0)
                };
            }
            config.animals = definitions;
        }
    }
}
