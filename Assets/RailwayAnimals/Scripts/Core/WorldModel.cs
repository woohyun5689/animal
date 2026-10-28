using System.Collections.Generic;
using UnityEngine;

namespace RailwayAnimals
{
    public enum Item { None, Wood, Ore, Rail }
    public enum GamePhase { Ready, Running, Paused, Won, Lost }
    public enum OrderKind { Idle, Move, Gather, Deposit, Build, Assemble, Respond }
    public enum WorkState { Idle, Moving, Gathering, Depositing, Fetching, Building, Exhausted, NoRails, WaitingResource, WaitingBuild, WaitingPlan, Blocked, Stunned, StationBound = 14, AtStation, Responding, WaitingIncident }

    public sealed class ResourceNode
    {
        public int id, region, amount, initialAmount;
        public Item kind;
        public Vector2Int cell;
        public int owner = -1;
    }

    public sealed class RailCell
    {
        public int id;
        public Vector2Int cell;
        public bool complete;
        public int owner = -1;
    }

    public sealed class WorldMap
    {
        public readonly int Width, Height;
        public readonly List<ResourceNode> Nodes = new List<ResourceNode>();
        public readonly HashSet<Vector2Int> Rocks = new HashSet<Vector2Int>();
        public readonly Dictionary<Vector2Int, int> AccessOwners = new Dictionary<Vector2Int, int>();
        public int Revision { get; private set; }
        readonly Dictionary<Vector2Int, ResourceNode> nodeLookup = new Dictionary<Vector2Int, ResourceNode>();
        // An unmarked connection found AFTER placing terrain, used only for
        // supply estimates. Both rocks and resources already have authored positions.
        readonly List<Vector2Int> campaignRoute = new List<Vector2Int>();
        readonly HashSet<Vector2Int> resourceExclusions = new HashSet<Vector2Int>();
        public int SuggestedNewRails => Mathf.Max(0, campaignRoute.Count - 1);
        public static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        public WorldMap(GameConfig config)
        {
            Width = Mathf.Max(24, config.width);
            Height = Mathf.Max(16, config.height);
            // Campaign stages reproduce terrain and resources on every load.
            // Sandbox maps retain a fresh seed, isolated from presentation RNG.
            int seed = config.campaignStage > 0 ? StageCatalog.MapSeed(config.campaignStage) :
                System.Guid.NewGuid().GetHashCode();
            var random = new System.Random(seed);
            if (config.campaignStage > 0)
            {
                CreateCampaignTerrain(config);
                PlaceCampaignResources(config);
                FindCampaignConnection(config);
                SizeCampaignResources(config);
            }
            else
                for (int x = 6; x < Width - 3; x += 8)
                    AddRandomResources(random, config, x);
            // Campaign obstacles are authored on open ground; sandbox maps
            // retain their scattered random rocks.
            if (config.campaignStage <= 0) AddRandomRocks(random, config);
        }

        void CreateCampaignTerrain(GameConfig config)
        {
            for (int i = 0; i < config.initialTrackCells; i++)
                ProtectAround(resourceExclusions, config.start + Vector2Int.right * i);
            for (int i = 0; i < config.CrewCount; i++)
                ProtectAround(resourceExclusions, config.start + new Vector2Int(i, -2));
            for (int x = config.PlatformLeft; x <= config.PlatformRight; x++)
                ProtectAround(resourceExclusions, new Vector2Int(x, config.destination.y + 1));
            for (int i = 0; i <= 2; i++)
                ProtectAround(resourceExclusions, config.destination + Vector2Int.left * i);

            if (config.IsTutorial) return;
            // Place only finite rock groups. Everything else stays open: there
            // is no authored rail path and no surrounding corridor wall.
            foreach (var obstacle in StageCatalog.Layout(config.campaignStage).obstacles)
                for (int x = obstacle.x; x < obstacle.x + obstacle.width; x++)
                    for (int y = obstacle.y; y < obstacle.y + obstacle.height; y++)
                    {
                        var cell = new Vector2Int(x, y);
                        if (Inside(cell) && obstacle.Contains(x, y) && !resourceExclusions.Contains(cell))
                            Rocks.Add(cell);
                    }
        }

        void FindCampaignConnection(GameConfig config)
        {
            var trackTip = config.start + Vector2Int.right * (config.initialTrackCells - 1);
            var forbidden = new HashSet<Vector2Int>();
            for (int i = 0; i < config.initialTrackCells - 1; i++)
                forbidden.Add(config.start + Vector2Int.right * i);
            for (int x = config.PlatformLeft; x <= config.PlatformRight; x++)
                forbidden.Add(new Vector2Int(x, config.destination.y + 1));
            forbidden.Add(config.destination);
            forbidden.Add(config.destination + Vector2Int.left);

            var connection = GridPathfinder.Find(this, trackTip, config.StationEntry,
                canTraverse: (from, to) => !forbidden.Contains(Cell(from)) && !forbidden.Contains(Cell(to)));
            if (connection == null)
                throw new System.InvalidOperationException("정거장에 연결할 수 없는 장애물 배치입니다.");
            campaignRoute.Add(trackTip);
            campaignRoute.AddRange(connection);
            campaignRoute.Add(config.destination + Vector2Int.left);
            campaignRoute.Add(config.destination);
            // This connection sizes supplies only; it does not move obstacles or resources.
        }

        void PlaceCampaignResources(GameConfig config)
        {
            // The atlas and the game read the same saved coordinates.
            foreach (var resource in StageCatalog.Layout(config.campaignStage).resources)
            {
                if ((resource.kind != Item.Wood && resource.kind != Item.Ore) ||
                    !CanPlaceResource(resource.Cell, config))
                    throw new System.InvalidOperationException("캠페인 자원 좌표가 올바르지 않습니다.");
                AddNode(resource.Cell, resource.kind, config.nodeAmount);
            }
        }

        void SizeCampaignResources(GameConfig config)
        {
            if (config.IsTutorial)
            {
                foreach (var node in Nodes)
                {
                    int cost = node.kind == Item.Wood ? config.woodPerRail : config.orePerRail;
                    node.amount = node.initialAmount = Mathf.Max(12, SuggestedNewRails * Mathf.Max(1, cost));
                }
                return;
            }
            int woodNodes = 0, oreNodes = 0;
            foreach (var node in Nodes)
                if (node.kind == Item.Wood) woodNodes++; else oreNodes++;
            float reserve = StageCatalog.ResourceReserve(config.campaignStage);
            int crafted = Mathf.Max(0, SuggestedNewRails - config.initialRails);
            int woodNeeded = Mathf.CeilToInt(crafted * Mathf.Max(0, config.woodPerRail) * reserve);
            int oreNeeded = Mathf.CeilToInt(crafted * Mathf.Max(0, config.orePerRail) * reserve);
            foreach (var node in Nodes)
            {
                int required = node.kind == Item.Wood ? woodNeeded : oreNeeded;
                int count = node.kind == Item.Wood ? woodNodes : oreNodes;
                node.amount = node.initialAmount = Mathf.Max(1, config.nodeAmount, Mathf.CeilToInt((float)required / Mathf.Max(1, count)));
            }
        }

        void AddRandomRocks(System.Random random, GameConfig config)
        {
            var protectedCells = new HashSet<Vector2Int>(resourceExclusions);
            var previousTrack = new HashSet<Vector2Int>();
            Vector2Int trackTip = config.start;
            for (int i = 0; i < Mathf.Max(2, config.initialTrackCells); i++)
            {
                var cell = config.start + Vector2Int.right * i;
                if (!Inside(cell)) break;
                previousTrack.Add(cell);
                ProtectAround(protectedCells, cell);
                trackTip = cell;
            }
            previousTrack.Remove(trackTip);
            for (int i = 0; i < Mathf.Min(4, config.animals.Length); i++)
                ProtectAround(protectedCells, config.start + new Vector2Int(i, -2));
            for (int i = 0; i <= 2; i++)
                ProtectAround(protectedCells, config.destination + Vector2Int.left * i);
            for (int x = config.PlatformLeft; x <= config.PlatformRight; x++)
            {
                var platform = new Vector2Int(x, config.destination.y + 1);
                ProtectAround(protectedCells, platform);
                // Animals can walk here, but rail routes cannot use the platform.
                previousTrack.Add(platform);
            }
            // Reach the station entry without crossing the final two reserved
            // cells first: the train must traverse those from left to right.
            previousTrack.Add(config.destination);
            previousTrack.Add(config.destination + Vector2Int.left);

            float minDensity = Mathf.Clamp01(Mathf.Min(config.minRockDensity, config.maxRockDensity));
            float maxDensity = Mathf.Clamp01(Mathf.Max(config.minRockDensity, config.maxRockDensity));
            float density = Mathf.Lerp(minDensity, maxDensity, (float)random.NextDouble());
            var candidates = new List<Vector2Int>();
            // Independently vary local density to create both rocky clumps and
            // open areas. There is no fixed target count or maximum rock count.
            const int areaSize = 4;
            for (int areaX = 0; areaX < Width; areaX += areaSize)
                for (int areaY = 0; areaY < Height; areaY += areaSize)
                {
                    // Campaign regions use a narrower density range, with fixed
                    // layouts per stage; the sandbox retains its wider range.
                    float variation = config.campaignStage > 0 ? 0.2f : 0.5f;
                    float localDensity = Mathf.Clamp01(density * Mathf.Lerp(1f - variation, 1f + variation, (float)random.NextDouble()));
                    for (int x = areaX; x < Mathf.Min(areaX + areaSize, Width); x++)
                        for (int y = areaY; y < Mathf.Min(areaY + areaSize, Height); y++)
                        {
                            var cell = new Vector2Int(x, y);
                            if (protectedCells.Contains(cell) || Rocks.Contains(cell) || NodeAt(cell) != null) continue;
                            if (random.NextDouble() < localDensity) candidates.Add(cell);
                        }
                }

            // Random order avoids favoring one side when preserving passages.
            ShuffleCells(candidates, random);
            var reachable = new bool[Width, Height];
            var frontier = new Queue<Vector2Int>();
            foreach (var cell in candidates)
            {
                Rocks.Add(cell);
                if (!KeepsTerrainAccessible(trackTip, previousTrack, reachable, frontier)) Rocks.Remove(cell);
            }
        }

        static void ProtectAround(HashSet<Vector2Int> cells, Vector2Int center)
        {
            cells.Add(center);
            foreach (var direction in Directions) cells.Add(center + direction);
        }

        bool KeepsTerrainAccessible(Vector2Int trackTip, HashSet<Vector2Int> previousTrack, bool[,] reachable, Queue<Vector2Int> frontier)
        {
            // Exclude built track, the platform and the final two station cells so
            // reaching the station entry never relies on an invalid rail route.
            if (!Walkable(trackTip)) return false;
            System.Array.Clear(reachable, 0, reachable.Length);
            frontier.Clear();
            reachable[trackTip.x, trackTip.y] = true;
            frontier.Enqueue(trackTip);
            while (frontier.Count > 0)
            {
                var current = frontier.Dequeue();
                foreach (var direction in Directions)
                {
                    var next = current + direction;
                    if (!Walkable(next) || previousTrack.Contains(next) || reachable[next.x, next.y]) continue;
                    reachable[next.x, next.y] = true;
                    frontier.Enqueue(next);
                }
            }
            // Keep every remaining open cell connected, including the station
            // and crew spawns, and leave a reachable work tile at every resource.
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (Walkable(cell) && !previousTrack.Contains(cell) && !reachable[x, y]) return false;
                }
            foreach (var node in Nodes)
            {
                if (node.amount <= 0) continue;
                bool accessible = false;
                foreach (var direction in Directions)
                {
                    var access = node.cell + direction;
                    if (Inside(access) && reachable[access.x, access.y]) { accessible = true; break; }
                }
                if (!accessible) return false;
            }
            return true;
        }

        static void ShuffleCells(List<Vector2Int> cells, System.Random random)
        {
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                var swap = cells[i]; cells[i] = cells[other]; cells[other] = swap;
            }
        }

        void AddRandomResources(System.Random random, GameConfig config, int bandX)
        {
            var candidates = new List<Vector2Int>();
            for (int x = bandX; x <= Mathf.Min(bandX + 7, Width - 2); x++)
                for (int y = 1; y < Height - 1; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (CanPlaceResource(cell, config)) candidates.Add(cell);
                }
            ShuffleCells(candidates, random);
            bool woodFirst = random.Next(2) == 0;
            int placed = 0;
            // Preserve six wood and six ore nodes per stretch, but choose every
            // node independently across the available height, without clusters.
            foreach (var cell in candidates)
            {
                if (!CanPlaceResource(cell, config)) continue;
                Item kind = (placed % 2 == 0) == woodFirst ? Item.Wood : Item.Ore;
                AddNode(cell, kind, config.nodeAmount);
                if (++placed == 12) break;
            }
        }

        void AddNode(Vector2Int cell, Item kind, int amount)
        {
            int id = Nodes.Count;
            var node = new ResourceNode { id = id, region = id, kind = kind,
                amount = Mathf.Max(1, amount), initialAmount = Mathf.Max(1, amount), cell = cell };
            Nodes.Add(node);
            nodeLookup.Add(cell, node);
        }

        bool CanPlaceResource(Vector2Int cell, GameConfig config)
        {
            if (!Inside(cell) || Rocks.Contains(cell)) return false;
            // Preserve the initial track, crew spawn row and station approach.
            // Rocks may interrupt this band beyond the protected starting area.
            if (config.campaignStage == 0 && Mathf.Abs(cell.y - config.start.y) <= 2) return false;
            if (resourceExclusions.Contains(cell) || Distance(cell, config.destination) <= 1) return false;
            for (int i = 0; i < config.CrewCount; i++)
                if (Distance(cell, config.start + new Vector2Int(i, -2)) <= 1) return false;
            for (int i = 0; i <= 2; i++)
                if (Distance(cell, config.destination + Vector2Int.left * i) <= 1) return false;
            for (int x = config.PlatformLeft; x <= config.PlatformRight; x++)
                if (Distance(cell, new Vector2Int(x, config.destination.y + 1)) <= 1) return false;
            // Every resource is separated from all others, including diagonals
            // and nodes in neighboring stretches. No three-node region remains.
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    if (nodeLookup.ContainsKey(cell + new Vector2Int(x, y))) return false;
            return true;
        }

        public bool Inside(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < Width && p.y < Height;
        public ResourceNode NodeAt(Vector2Int p) => nodeLookup.TryGetValue(p, out var node) && node.amount > 0 ? node : null;
        public bool Walkable(Vector2Int p) => Inside(p) && !Rocks.Contains(p) && NodeAt(p) == null;
        public bool AccessFree(Vector2Int p, int owner) => !AccessOwners.TryGetValue(p, out int other) || other == owner;
        public bool ReserveAccess(Vector2Int p, int owner)
        {
            if (!Walkable(p) || !AccessFree(p, owner)) return false;
            AccessOwners[p] = owner;
            return true;
        }
        public void ReleaseAccess(int owner)
        {
            var release = new List<Vector2Int>();
            foreach (var pair in AccessOwners) if (pair.Value == owner) release.Add(pair.Key);
            foreach (var key in release) AccessOwners.Remove(key);
        }
        public void Depleted() { Revision++; }
        public static Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y));
        public static int Distance(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    public static class Labels
    {
        public static string ItemName(Item item) => item == Item.Wood ? "목재" : item == Item.Ore ? "광석" : item == Item.Rail ? "레일" : "없음";
        public static string State(WorkState s)
        {
            switch (s)
            {
                case WorkState.Moving: return "이동";
                case WorkState.Gathering: return "채집";
                case WorkState.Depositing: return "반납하러 이동";
                case WorkState.Fetching: return "레일 수령하러 이동";
                case WorkState.Building: return "시공";
                case WorkState.Exhausted: return "자원 고갈";
                case WorkState.NoRails: return "레일 부족";
                case WorkState.WaitingResource: return "작업 자리 대기";
                case WorkState.WaitingBuild: return "시공 순서 대기";
                case WorkState.WaitingPlan: return "청사진 대기";
                case WorkState.Blocked: return "길 막힘";
                case WorkState.Stunned: return "스턴";
                case WorkState.StationBound: return "정거장 이동";
                case WorkState.AtStation: return "집결 완료";
                case WorkState.Responding: return "돌발 대응";
                case WorkState.WaitingIncident: return "낙석 대기";
                default: return "대기";
            }
        }
    }
}
