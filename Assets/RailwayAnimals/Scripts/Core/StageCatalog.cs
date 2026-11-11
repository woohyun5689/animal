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
        public CampaignCell start;
        public CampaignCell destination;
        public CampaignObstacle[] obstacles;
        public CampaignResource[] resources;
        // A missing inline cell in older JSON can deserialize as (0, 0).
        // The crew spawns two rows below the track, so the origin cannot be a departure.
        public Vector2Int Start => start == null || start.Cell == Vector2Int.zero
            ? new Vector2Int(4, 12) : start.Cell;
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
        static readonly string[] Chapters = {
            "첫 숲길", "굽이진 산책길", "바위 언덕", "깊은 숲", "산맥 횡단", "마지막 철도 여행"
        };
        static readonly string[] Tips = {
            "시작 보급으로 여유를 만들고 목재·광석 채집을 나눠 맡겨 보세요.",
            "단계가 높아질수록 채집·제작·시공 시간이 늘어나요.\n동물 성장과 레일 제작 설비를 함께 강화해 보세요.",
            "동물 성장으로 채집·시공을 빠르게 이어 가세요.\n제작·재활용 설비로 레일 공급도 준비하세요.",
            "가벼운 신발과 가까운 채집 지점으로 운반 시간을 줄이세요.\n줄어든 정차 여유에 맞춰 작업 담당을 바꿔 보세요.",
            "성장한 동물과 강화한 제작·보급 설비가 중요해요.\n긴 우회 전에 레일을 비축하세요.",
            "동물 성장과 제작·재활용 설비를 충분히 강화하세요.\n채집·제작이 끊기지 않게 보급과 시공을 이어 가세요."
        };

        // Work multipliers describe duration before workshop bonuses. Fixed stage
        // requirements let upgrades earn real headroom, independently of ownership.
        readonly struct Difficulty
        {
            public readonly int Stage;
            public readonly float StopAllowance, GatherTime, CraftTime, BuildTime;
            public Difficulty(int stage, float stopAllowance, float gatherTime, float craftTime, float buildTime)
            {
                Stage = stage; StopAllowance = stopAllowance;
                GatherTime = gatherTime; CraftTime = craftTime; BuildTime = buildTime;
            }
        }

        // Growth adds work efficiency, not travel speed or carrying capacity.
        // Keep recovery time for hauling and incidents while work requirements rise.
        static readonly Difficulty[] BalancePoints = {
            new Difficulty(1,     90f, 1.00f, 1.00f, 1.00f), // Tutorial never spends its stopping budget.
            new Difficulty(2,     90f, 1.00f, 1.00f, 1.00f),
            new Difficulty(10,    80f, 1.04f, 1.02f, 1.05f),
            new Difficulty(20,    72f, 1.12f, 1.08f, 1.14f),
            new Difficulty(30,    64f, 1.22f, 1.16f, 1.28f),
            new Difficulty(40,    56f, 1.32f, 1.24f, 1.41f),
            new Difficulty(50,    50f, 1.44f, 1.32f, 1.53f),
            new Difficulty(Count, 45f, 1.55f, 1.40f, 1.65f)
        };

        public static string Chapter(int stage) => stage == 1 ? "첫 출발 · 튜토리얼" : Chapters[(Mathf.Clamp(stage, 1, Count) - 1) / 10];
        public static string Tip(int stage) => stage == 1 ? "안내를 따라 배워요. 정차 시간으로 실패하지 않습니다." :
            stage == 2 ? "동물 선택 → 기차의 연기 나는 제작기를 터치해 정비해요.\n너구리는 시공·정비가 빠릅니다. 모든 친구가 도울 수 있어요." :
            stage == 3 ? "레일 계획의 ‘바위 옆’ 칸 수로 경로를 비교해요.\n낙석은 동물 선택 → 돌더미 터치. 미완성 계획은 우회할 수 있어요." :
            Tips[(Mathf.Clamp(stage, 1, Count) - 1) / 10];

        static CampaignStageCollection layouts;
        static string layoutSource;

        // Check the actual Resources asset at the boundary of a fresh run.
        // This also picks up terrain edits while the Editor keeps static fields
        // alive. An existing WorldMap and the player's rails stay untouched.
        static void RefreshAuthoredLayouts()
        {
            var asset = Resources.Load<TextAsset>("CampaignStages");
            if (asset == null) throw new System.InvalidOperationException("CampaignStages 지형 데이터가 없습니다.");
            string source = asset.text;
            if (layouts != null && layoutSource == source) return;
            var loaded = JsonUtility.FromJson<CampaignStageCollection>(source);
            if (loaded == null || loaded.stages == null || loaded.stages.Length != Count)
                throw new System.InvalidOperationException("캠페인 지형은 60단계가 필요합니다.");
            layouts = loaded;
            layoutSource = source;
        }

        public static CampaignStageDefinition Layout(int stage)
        {
            if (layouts == null) RefreshAuthoredLayouts();
            return layouts.stages[Mathf.Clamp(stage, 1, Count) - 1];
        }

        // Stable numeric seeds keep each stage identical across retries and app
        // launches, independently of presentation randomness or saved progress.
        public static int MapSeed(int stage) => 20261022 + Mathf.Clamp(stage, 1, Count) * 7919;

        public static float ResourceReserve(int stage) => Mathf.Lerp(2f, 1.7f, Progress(stage));

        static float Progress(int stage) => (Mathf.Clamp(stage, 2, Count) - 2f) / (Count - 2);

        // Interpolate every requirement on the same curve, without chapter jumps.
        // The tutorial keeps its original work times and stopping exemption.
        static Difficulty Balance(int stage)
        {
            stage = Mathf.Clamp(stage, 1, Count);
            for (int i = 1; i < BalancePoints.Length; i++)
            {
                var previous = BalancePoints[i - 1];
                var next = BalancePoints[i];
                if (stage > next.Stage) continue;
                float t = Mathf.InverseLerp(previous.Stage, next.Stage, stage);
                return new Difficulty(stage,
                    Mathf.Lerp(previous.StopAllowance, next.StopAllowance, t),
                    Mathf.Lerp(previous.GatherTime, next.GatherTime, t),
                    Mathf.Lerp(previous.CraftTime, next.CraftTime, t),
                    Mathf.Lerp(previous.BuildTime, next.BuildTime, t));
            }
            return BalancePoints[BalancePoints.Length - 1];
        }

        public static float StoppingAllowance(int stage) => Balance(stage).StopAllowance;

        public static GameConfig Create(GameConfig source, int stage)
        {
            RefreshAuthoredLayouts();
            var config = Object.Instantiate(source);
            config.name = "Stage " + stage;
            config.campaignStage = Mathf.Clamp(stage, 1, Count);
            var layout = Layout(config.campaignStage);
            config.width = layout.width;
            config.height = layout.height;
            config.start = layout.Start;
            config.destination = layout.Destination;
            // A small opening grant covers the first supply trips, not the route.
            // Fade materials and rails on different spans so their one-unit
            // reductions do not coincide. Initial track geometry stays fixed.
            config.initialTrackCells = 8;
            config.initialWood = config.initialOre = Mathf.RoundToInt(Mathf.Lerp(4f, 2f,
                Mathf.InverseLerp(2, 20, config.campaignStage)));
            config.initialRails = Mathf.RoundToInt(Mathf.Lerp(5f, 3f,
                Mathf.InverseLerp(2, 30, config.campaignStage)));
            // Campaigns place finite obstacle groups on open ground. Random
            // rock density remains a sandbox setting.
            config.minRockDensity = config.maxRockDensity = 0;
            // Apply stage work requirements to the fresh copy before workshop
            // upgrades. Preserve train speed, recipes and authored resource amounts.
            var difficulty = Balance(config.campaignStage);
            config.stopAllowance = difficulty.StopAllowance;
            config.woodGatherSeconds *= difficulty.GatherTime;
            config.oreGatherSeconds *= difficulty.GatherTime;
            config.craftSeconds *= difficulty.CraftTime;
            config.buildSeconds *= difficulty.BuildTime;
            // A resource bag carries eight at base stats; each node supports a
            // full trip. Eight stocked rails support two rail-bag loads of four.
            if (!config.IsTutorial)
            {
                config.nodeAmount = Mathf.Max(config.nodeAmount, 8);
                config.railStockTarget = Mathf.Max(config.railStockTarget, 8);
            }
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
