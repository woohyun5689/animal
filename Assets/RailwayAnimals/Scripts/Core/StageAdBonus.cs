namespace RailwayAnimals
{
    // One offer per recorded run. Keep this object in the ad callback so a delayed
    // reward belongs to its original run even after the player navigates away.
    public sealed class StageAdBonus
    {
        readonly StageReward original;
        public bool Claimed { get; private set; }
        public StageReward Awarded { get; private set; } = StageReward.None;

        public StageAdBonus(StageReward originalReward) => original = originalReward;

        public StageReward Preview(WorkshopProgress progress) =>
            Claimed ? Awarded : progress.PreviewStageAdBonus(original);

        // All ad callbacks are dispatched to Unity's main thread before reaching this.
        public bool TryClaim(WorkshopProgress progress)
        {
            if (Claimed) return false;
            Claimed = true;
            Awarded = progress.AwardStageAdBonus(original);
            return true;
        }
    }
}
