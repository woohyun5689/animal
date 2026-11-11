using System;

namespace RailwayAnimals
{
    public enum TrainUpgrade { Production, Recycling, Logistics }

    public readonly struct TrainUpgradeCost
    {
        public readonly int Coins, Wood, Ore;
        public TrainUpgradeCost(int coins) { Coins = coins; Wood = coins / 10; Ore = coins / 20; }
    }

    public static class TrainUpgradeRules
    {
        public const int Count = 3, MaxLevel = 10, RecyclingThreshold = 1000;
        static readonly int[] CoinCosts = { 100, 160, 240, 320, 420, 540, 660, 800, 960, 1200 };
        // Durations at the default 2.4-second recipe; preserve custom base settings proportionally.
        // Modest early gains leave more of the production benefit for later upgrades.
        static readonly float[] CraftDurations = { 2.4f, 2.35f, 2.28f, 2.2f, 2.1f, 2f, 1.9f, 1.8f, 1.7f, 1.6f, 1.5f };
        // Integer accumulation, never a random roll. Only paid recipes add points.
        // Level one still earns a bonus after twenty paid recipes.
        static readonly int[] RecyclingRates = { 0, 50, 60, 70, 90, 110, 135, 160, 190, 220, 250 };

        public static bool Valid(TrainUpgrade upgrade) => (int)upgrade >= 0 && (int)upgrade < Count;
        public static int ClampLevel(int level) => Math.Max(0, Math.Min(MaxLevel, level));
        public static string Name(TrainUpgrade upgrade) => upgrade == TrainUpgrade.Production ? "레일 제작 설비" :
            upgrade == TrainUpgrade.Recycling ? "자재 재활용 설비" : "보급 설비";
        public static string Description(TrainUpgrade upgrade) => upgrade == TrainUpgrade.Production ? "레일을 더 빠르게 제작해요." :
            upgrade == TrainUpgrade.Recycling ? "자투리 자재를 모아 레일을 더 만들어요." : "레일을 넉넉히 비축하고 더 멀리서 주고받아요.";

        public static TrainUpgradeCost Cost(int currentLevel) =>
            new TrainUpgradeCost(currentLevel >= 0 && currentLevel < MaxLevel ? CoinCosts[currentLevel] : 0);
        public static float CraftSeconds(float baseSeconds, int level) =>
            Math.Max(0.05f, baseSeconds * (CraftDurations[ClampLevel(level)] / CraftDurations[0]));
        public static int RecyclingPoints(int level) => RecyclingRates[ClampLevel(level)];
        public static float RecyclingPercent(int level) => RecyclingPoints(level) * 100f / RecyclingThreshold;
        // Every logistics level adds one stocked rail; this is a production target, not a cargo limit.
        public static int StockBonus(int level) => ClampLevel(level);
        public static float SupplyDistance(float baseDistance, int level)
        {
            level = ClampLevel(level);
            return baseDistance + (level <= 5 ? level * 0.06f : 0.30f + (level - 5) * 0.09f);
        }
    }
}
