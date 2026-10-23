using System;

namespace RailwayAnimals
{
    // Completion is independent of stage access: playtesting permits any order.
    [Serializable]
    public sealed class CampaignProgress
    {
        public bool[] cleared = new bool[StageCatalog.Count];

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
