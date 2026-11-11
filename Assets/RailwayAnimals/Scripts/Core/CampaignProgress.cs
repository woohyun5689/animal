using System;

namespace RailwayAnimals
{
    [Serializable]
    public sealed class StageRecord
    {
        public const int SafeArrival = 1, SpareTime = 2, ShorterRoute = 4;
        public int completions, fewestRails, fewestCollisions, challenges;
        public float mostStopRemaining;
        public int ChallengeCount => ((challenges & SafeArrival) != 0 ? 1 : 0) +
            ((challenges & SpareTime) != 0 ? 1 : 0) + ((challenges & ShorterRoute) != 0 ? 1 : 0);
    }

    public readonly struct RunRecordUpdate
    {
        public readonly bool First, MoreSpareTime, ShorterRoute, FewerCollisions;
        public readonly int NewChallenges;
        public RunRecordUpdate(bool first, bool moreTime, bool shorter, bool fewerHits, int challenges)
        { First = first; MoreSpareTime = moreTime; ShorterRoute = shorter; FewerCollisions = fewerHits; NewChallenges = challenges; }
    }

    // Preserve out-of-order clears from earlier playtesting independently of stage access.
    [Serializable]
    public sealed class CampaignProgress
    {
        public bool[] cleared = new bool[StageCatalog.Count];
        // Added beside the original clear flags. Old completions never invent statistics.
        public StageRecord[] records = new StageRecord[StageCatalog.Count];

        public StageRecord Record(int stage) => stage >= 1 && stage <= StageCatalog.Count &&
            records != null && stage <= records.Length && records[stage - 1] != null &&
            records[stage - 1].completions > 0 ? records[stage - 1] : null;

        public bool ChapterComplete(int stage)
        {
            int first = (Math.Max(1, Math.Min(StageCatalog.Count, stage)) - 1) / 10 * 10 + 1;
            for (int i = first; i < first + 10; i++) if (!IsCleared(i)) return false;
            return true;
        }

        // Call once for an actual win. Metrics are independent personal bests,
        // never a prescribed route, a payout condition, or a stage unlock condition.
        public RunRecordUpdate RecordRun(int stage, float stopRemaining, float stopAllowance, int rails, int collisions)
        {
            if (stage < 1 || stage > StageCatalog.Count) return default;
            Normalize();
            rails = Math.Max(0, rails); collisions = Math.Max(0, collisions);
            stopRemaining = float.IsNaN(stopRemaining) || float.IsInfinity(stopRemaining) ? 0 : Math.Max(0, stopRemaining);
            var record = records[stage - 1] ?? (records[stage - 1] = new StageRecord());
            bool first = record.completions == 0;
            bool moreTime = !first && stopRemaining > record.mostStopRemaining + 0.05f;
            bool shorter = !first && rails < record.fewestRails;
            bool fewerHits = !first && collisions < record.fewestCollisions;
            // Matching a personal shortest route also qualifies, so an optimal
            // first clear can never make the replay challenge impossible.
            int earned = stage == 1 ? 0 : ((collisions == 0 ? StageRecord.SafeArrival : 0) |
                (stopRemaining >= stopAllowance * 0.5f ? StageRecord.SpareTime : 0) |
                (!first && rails <= record.fewestRails ? StageRecord.ShorterRoute : 0));
            int newChallenges = earned & ~record.challenges;
            record.challenges |= earned;
            record.mostStopRemaining = first ? stopRemaining : Math.Max(stopRemaining, record.mostStopRemaining);
            record.fewestRails = first ? rails : Math.Min(rails, record.fewestRails);
            record.fewestCollisions = first ? collisions : Math.Min(collisions, record.fewestCollisions);
            record.completions = Math.Min(999999, record.completions + 1);
            cleared[stage - 1] = true;
            return new RunRecordUpdate(first, moreTime, shorter, fewerHits, newChallenges);
        }

        public int HighestClearedStage => HighestClearedStageWithin(StageCatalog.Count);

        public int HighestClearedStageWithin(int accessibleThrough)
        {
            for (int stage = Math.Max(0, Math.Min(accessibleThrough, StageCatalog.Count)); stage >= 1; stage--)
                if (IsCleared(stage)) return stage;
            return 0;
        }

        // A retained late-stage test clear must not send growth replays into a locked region.
        public bool SupportsGrowthReplay(int stage, int accessibleThrough = StageCatalog.Count) =>
            IsCleared(stage) && stage <= accessibleThrough && stage >= HighestClearedStageWithin(accessibleThrough) - 2;

        public int ClearedCount
        {
            get
            {
                int count = 0;
                for (int stage = 1; stage <= StageCatalog.Count; stage++)
                    if (IsCleared(stage)) count++;
                return count;
            }
        }

        public int NextUnclearedStage
        {
            get
            {
                for (int stage = 1; stage <= StageCatalog.Count; stage++)
                    if (!IsCleared(stage)) return stage;
                return StageCatalog.Count;
            }
        }

        public bool IsCleared(int stage) => stage >= 1 && stage <= StageCatalog.Count &&
            cleared != null && stage <= cleared.Length && cleared[stage - 1];

        public bool RecordClear(int stage)
        {
            if (stage < 1 || stage > StageCatalog.Count || IsCleared(stage)) return false;
            Normalize();
            cleared[stage - 1] = true;
            return true;
        }

        public void Normalize()
        {
            if (cleared == null) cleared = new bool[StageCatalog.Count];
            else if (cleared.Length != StageCatalog.Count) Array.Resize(ref cleared, StageCatalog.Count);
            if (records == null) records = new StageRecord[StageCatalog.Count];
            else if (records.Length != StageCatalog.Count) Array.Resize(ref records, StageCatalog.Count);
            foreach (var record in records)
            {
                if (record == null) continue;
                record.completions = Math.Max(0, Math.Min(999999, record.completions));
                record.fewestRails = Math.Max(0, record.fewestRails);
                record.fewestCollisions = Math.Max(0, record.fewestCollisions);
                record.challenges &= 7;
                if (float.IsNaN(record.mostStopRemaining) || float.IsInfinity(record.mostStopRemaining)) record.mostStopRemaining = 0;
                record.mostStopRemaining = Math.Max(0, record.mostStopRemaining);
            }
        }

        public static CampaignProgress FromLegacy(int highestCleared)
        {
            var progress = new CampaignProgress();
            // The old save cannot distinguish skipped stages. Preserve the badges
            // it already awarded rather than silently taking progress away.
            for (int i = 0; i < Math.Min(highestCleared, StageCatalog.Count); i++)
                progress.cleared[i] = true;
            return progress;
        }
    }
}
