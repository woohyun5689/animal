using UnityEngine;

namespace RailwayAnimals
{
    [System.Serializable]
    public sealed class CampaignCell
    {
        public int x, y;
        public Vector2Int Cell => new Vector2Int(x, y);
    }

    [System.Serializable]
    public sealed class CampaignObstacle
    {
        public int x, y, width, height, cornerCut;
        // 0: solid, 1: elbow, 2: T, 3: cross, 4: diagonal, 5: diamond.
        // Quarter turns rotate the
        // local shape inside its bounds; no field describes a rail route.
        public int shape, rotation, thickness;

        public bool Contains(int column, int row)
        {
            int dx = column - x, dy = row - y;
            if (dx < 0 || dy < 0 || dx >= width || dy >= height) return false;
            int w = width, h = height;
            for (int turn = 0; turn < rotation; turn++)
            {
                int previousX = dx;
                dx = dy;
                dy = w - 1 - previousX;
                int previousWidth = w;
                w = h;
                h = previousWidth;
            }
            int arm = Mathf.Clamp(thickness, 1, Mathf.Min(w, h));
            int middle = (w - arm) / 2;
            if (shape == 1) return dx < arm || dy < arm;
            if (shape == 2) return dy >= h - arm || (dx >= middle && dx < middle + arm);
            if (shape == 3) return (dx >= middle && dx < middle + arm) ||
                (dy >= (h - arm) / 2 && dy < (h - arm) / 2 + arm);
            if (shape == 4) return Mathf.Abs((2 * dx - w + 1) * h - (2 * dy - h + 1) * w)
                <= arm * Mathf.Max(w, h);
            if (shape == 5) return Mathf.Abs(2 * dx - w + 1) * h + Mathf.Abs(2 * dy - h + 1) * w <= w * h;
            return dx + dy >= cornerCut && w - 1 - dx + dy >= cornerCut &&
                dx + h - 1 - dy >= cornerCut &&
                w - 1 - dx + h - 1 - dy >= cornerCut;
        }
    }

    [System.Serializable]
    public sealed class CampaignResource
    {
        public int x, y;
        public Item kind;
        public Vector2Int Cell => new Vector2Int(x, y);
    }

    [System.Serializable]
    public sealed class CampaignStageDefinition
    {
        public string title;
        public string terrainStyle;
        public int width, height;
        public CampaignCell destination;
        public CampaignObstacle[] obstacles;
        public CampaignResource[] resources;
        public Vector2Int Destination => destination.Cell;
    }

    [System.Serializable]
    public sealed class CampaignStageCollection
    {
        public CampaignStageDefinition[] stages;
    }

    // Campaign rules live outside the HUD and never mutate the authoring asset.
    public static class StageCatalog
    {
        public const int Count = 60;
        // Temporary playtesting access; does not mark any stage as cleared.
        public const bool UnlockAllStagesForTesting = true;
        static readonly string[] Chapters = {
            "첫 숲길", "굽이진 산책길", "바위 언덕", "깊은 숲", "산맥 횡단", "마지막 철도 여행"
        };
        static readonly string[] Tips = {
            "목재·광석 채집과 레일 시공을 한 마리씩 맡겨 보세요.",
            "바위와 자원 위치를 보고 우회 방향을 정하세요.",
            "고갈된 자원 대신 다음 지점을 미리 지정하세요.",
            "기차 가까운 자원부터 채집해 운반 시간을 줄이세요.",
            "레일 재고와 시공 담당의 이동 거리를 함께 살피세요.",
            "일시정지를 활용해 보급과 다음 우회 구간을 준비하세요."
        };

        public static string Chapter(int stage) => stage == 1 ? "첫 출발 · 튜토리얼" : Chapters[(Mathf.Clamp(stage, 1, Count) - 1) / 10];
        public static string Tip(int stage) => stage == 1 ? "안내를 따라 배워요. 정차 시간으로 실패하지 않습니다." : Tips[(Mathf.Clamp(stage, 1, Count) - 1) / 10];

        static CampaignStageCollection layouts;

        public static CampaignStageDefinition Layout(int stage)
        {
            if (layouts == null)
            {
                var asset = Resources.Load<TextAsset>("CampaignStages");
                if (asset == null) throw new System.InvalidOperationException("CampaignStages 지형 데이터가 없습니다.");
                var loaded = JsonUtility.FromJson<CampaignStageCollection>(asset.text);
                if (loaded == null || loaded.stages == null || loaded.stages.Length != Count)
                    throw new System.InvalidOperationException("캠페인 지형은 60단계가 필요합니다.");
                layouts = loaded;
            }
            return layouts.stages[Mathf.Clamp(stage, 1, Count) - 1];
        }

        // Stable numeric seeds keep each stage identical across retries and app
        // launches, independently of presentation randomness or saved progress.
        public static int MapSeed(int stage) => 20261022 + Mathf.Clamp(stage, 1, Count) * 7919;

        public static float ResourceReserve(int stage) => Mathf.Lerp(1.6f, 1.4f, Progress(stage));

        static float Progress(int stage) => (Mathf.Clamp(stage, 2, Count) - 2f) / (Count - 2);

        // Keep the opening chapter's stopping allowance and continue smoothly
        // from stage ten. Geometry is authored independently for every stage.
        static float Balance(int stage, float first, float tenth, float last)
        {
            stage = Mathf.Clamp(stage, 2, Count);
            return stage <= 10 ? Mathf.Lerp(first, tenth, (stage - 2f) / 8f) :
                Mathf.Lerp(tenth, last, (stage - 10f) / (Count - 10));
        }

        public static GameConfig Create(GameConfig source, int stage)
        {
            var config = Object.Instantiate(source);
            config.name = "Stage " + stage;
            config.campaignStage = Mathf.Clamp(stage, 1, Count);
            var layout = Layout(config.campaignStage);
            config.width = layout.width;
            config.height = layout.height;
            config.start = new Vector2Int(4, 12);
            config.destination = layout.Destination;
            // A small, consistent buffer requires gathering from stage two and
            // avoids discrete stock reductions coinciding with new obstacles.
            config.initialTrackCells = 8;
            config.initialWood = config.initialOre = 2;
            config.initialRails = 3;
            // Campaigns place finite obstacle groups on open ground. Random
            // rock density remains a sandbox setting.
            config.minRockDensity = config.maxRockDensity = 0;
            // Keep the source train speed unchanged across all stages. Balance
            // difficulty through terrain, supplies and stopping allowance.
            config.stopAllowance = Balance(config.campaignStage, 54f, 48f, 45f);
            if (config.IsTutorial)
            {
                config.initialTrackCells = 8;
                // Learn the real gather -> deposit -> craft -> build cycle.
                config.initialWood = config.initialOre = config.initialRails = 0;
            }
            return config;
        }
    }
}
