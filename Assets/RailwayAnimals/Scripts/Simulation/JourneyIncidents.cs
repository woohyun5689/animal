using System.Collections.Generic;
using UnityEngine;

namespace RailwayAnimals
{
    public enum JourneyIncidentKind { CraftJam, Rockfall }

    // Temporary incidents never rewrite authored terrain or delete the player's rails.
    public sealed class JourneyIncident
    {
        // Physical falling time, shared with the view. Rockfalls start falling
        // immediately; this is not a player-facing warning or repair window.
        public const float RockfallFallSeconds = 0.82f;
        public readonly int Id;
        public readonly JourneyIncidentKind Kind;
        public readonly Vector2Int Cell, SourceRock;
        public readonly int OriginalRouteIndex;
        public float WarningRemaining { get; internal set; }
        public float FallRemaining { get; internal set; }
        public float Progress { get; internal set; }
        public int ResponderId { get; internal set; } = -1;
        public bool Active => WarningRemaining <= 0 && FallRemaining <= 0;
        public bool IsRockfall => Kind == JourneyIncidentKind.Rockfall;
        public bool IsFalling => IsRockfall && FallRemaining > 0;
        public bool CanRespond => !IsRockfall || Active;

        public JourneyIncident(int id, JourneyIncidentKind kind, float warning,
            Vector2Int cell = default, Vector2Int sourceRock = default, int routeIndex = -1)
        {
            Id = id; Kind = kind; Cell = cell; SourceRock = sourceRock; OriginalRouteIndex = routeIndex;
            WarningRemaining = IsRockfall ? 0 : Mathf.Max(0, warning);
            FallRemaining = IsRockfall ? RockfallFallSeconds : 0;
        }

        public Vector2 Target(RailwaySimulation game) => IsRockfall ? (Vector2)Cell : game.TrainPosition;
        public string Title => IsRockfall ? "바위 옆 낙석" : "제작기 이상";
        public string Action => IsRockfall ? "낙석 정리" : "정비";
    }

    public sealed class JourneyIncidents
    {
        public JourneyIncident Current { get; private set; }
        public int StartedCount { get; private set; }
        public int HandledCount { get; private set; }
        public int RockfallCount { get; private set; }
        public int FinishedCount { get; private set; }
        public string LastMessage { get; private set; } = "";
        public IReadOnlyList<string> Messages => messages;
        readonly GameConfig config;
        readonly List<string> messages = new List<string>();
        readonly List<Vector2Int> previousRockfalls = new List<Vector2Int>();
        float nextAt, nextCraftJamAt, nextRockfallAt;

        public JourneyIncidents(GameConfig settings)
        {
            config = settings;
            nextCraftJamAt = Mathf.Max(1, settings.firstIncidentSeconds);
            nextRockfallAt = Mathf.Max(1, settings.firstRockfallSeconds);
            nextAt = Mathf.Min(nextCraftJamAt, nextRockfallAt);
        }

        public bool CraftBlocked => Current != null && Current.Active && !Current.IsRockfall;
        public bool BlocksRail(Vector2Int cell) => Current != null && Current.IsRockfall && Current.Active && Current.Cell == cell;

        int RockfallRouteIndex(RailwaySimulation game)
        {
            if (Current == null || !Current.IsRockfall) return -1;
            int original = Current.OriginalRouteIndex;
            if (original >= 0 && original < game.Rails.Count && game.Rails[original].cell == Current.Cell) return original;
            for (int i = 0; i < game.Rails.Count; i++)
                if (game.Rails[i].cell == Current.Cell) return i;
            return -1;
        }

        public float ClearTrackDistance(RailwaySimulation game)
        {
            if (Current == null || !Current.IsRockfall || !Current.Active) return float.PositiveInfinity;
            int index = RockfallRouteIndex(game);
            if (index < 0 || index >= game.CompletedCount || game.TrainDistance >= index) return float.PositiveInfinity;
            return Mathf.Max(0, index - Mathf.Max(0, config.trainCollisionFrontOffset) - 0.2f - game.TrainDistance);
        }

        public void Tick(RailwaySimulation game, float dt)
        {
            if (Current != null)
            {
                bool wasActive = Current.Active;
                Current.WarningRemaining = Mathf.Max(0, Current.WarningRemaining - dt);
                Current.FallRemaining = Mathf.Max(0, Current.FallRemaining - dt);
                if (Current.IsRockfall)
                {
                    int index = RockfallRouteIndex(game);
                    // A shorter route may pass the target while stones are falling.
                    // Cancelling a blueprint alone must not erase a rockfall.
                    if ((index >= 0 && game.TrainDistance >= index) ||
                        (index < 0 && (game.RouteComplete || game.TrainDistance >= Current.OriginalRouteIndex + 2)))
                    {
                        Finish(game, "낙석 구간 통과 · 다음 작업을 이어 가세요");
                        return;
                    }
                    if (!wasActive && Current.Active)
                        PostMessage("낙석이 떨어졌습니다 · 선로를 정리해 주세요");
                }
                return;
            }
            if (!config.journeyIncidentsEnabled || config.campaignStage < 2 || game.RouteComplete || game.Elapsed < nextAt) return;

            if (!game.Pacing.CanStartIncident(game))
            {
                nextAt = game.Elapsed + 2f;
                return;
            }

            // Use an existing incident slot; rockfalls never add overlapping events.
            if (TryStartRockfall(game)) return;
            if (game.Elapsed >= nextCraftJamAt && (game.Crafting || game.RailDemand > game.RailStock))
            {
                var candidate = new JourneyIncident(StartedCount + 1, JourneyIncidentKind.CraftJam,
                    Mathf.Max(6, config.incidentWarningSeconds));
                foreach (var animal in game.Animals)
                    if (!animal.IsStunned && animal.CanReachIncident(game, candidate))
                    {
                        StartedCount++;
                        Current = candidate;
                        return;
                    }
            }
            // No eligible fall must not bypass the machine's separate cooldown.
            // Recheck a newly planned rock-side route at most once every two seconds.
            nextAt = game.Elapsed + 2f;
        }

        bool TryStartRockfall(RailwaySimulation game)
        {
            if (config.campaignStage < 3 || game.Elapsed < nextRockfallAt ||
                RockfallCount >= Mathf.Max(0, config.maxRockfallsPerStage)) return false;
            // A local stretch creates a choice between clearing and detouring.
            // Remote blueprints do not trigger a fall across the whole map.
            // The response window is internal: there is no advance warning.
            float speed = game.CurrentTrainSpeed;
            float nose = Mathf.Max(0, config.trainCollisionFrontOffset) + 0.2f;
            int first = Mathf.CeilToInt(game.TrainDistance + nose + Mathf.Max(2f,
                speed * Mathf.Max(JourneyIncident.RockfallFallSeconds, JourneyPacing.MinimumRockfallLeadSeconds)));
            int last = Mathf.Min(game.Rails.Count - 1,
                Mathf.FloorToInt(game.TrainDistance + nose + speed * JourneyPacing.RockfallHorizonSeconds));
            for (int i = first; i <= last; i++)
            {
                Vector2Int cell = game.Rails[i].cell;
                if (config.IsStationApproach(cell) || !FindSourceRock(game.Map, cell, out var source)) continue;
                bool repeatedArea = false;
                foreach (var previous in previousRockfalls)
                    if (WorldMap.Distance(cell, previous) < 6) { repeatedArea = true; break; }
                if (repeatedArea) continue;
                bool reachable = false;
                foreach (var animal in game.Animals)
                    if (GridPathfinder.Approach(game.Map, animal.Position, cell, 1.01f, animal.Id, out _, out _))
                    { reachable = true; break; }
                if (!reachable) continue;
                // Only authored rocks are sources. No event ever adds to Map.Rocks.
                Current = new JourneyIncident(++StartedCount, JourneyIncidentKind.Rockfall, 0, cell, source, i);
                RockfallCount++;
                previousRockfalls.Add(cell);
                return true;
            }
            return false;
        }

        // Terrain information for a player-opened route plan, not a prediction of
        // when/where an incident will occur. Use exactly the same cardinal rule.
        public bool IsRocksideCell(WorldMap map, Vector2Int cell) =>
            config.journeyIncidentsEnabled && config.campaignStage >= 3 &&
            !config.IsStationApproach(cell) && FindSourceRock(map, cell, out _);

        static bool FindSourceRock(WorldMap map, Vector2Int cell, out Vector2Int source)
        {
            // Fixed cardinal order is deterministic. Diagonal or more distant rocks
            // cannot cause a fall: the receiving rail must directly border a rock.
            foreach (var direction in WorldMap.Directions)
            {
                source = cell + direction;
                if (map.Rocks.Contains(source)) return true;
            }
            source = default;
            return false;
        }

        public void OnRouteComplete(RailwaySimulation game)
        {
            if (Current == null) return;
            if (!Current.IsRockfall)
                Finish(game, "선로 완성 · 제작기 대응을 종료하고 역으로 이동합니다");
            else if (game.RailAt(Current.Cell) == null)
                Finish(game, "낙석 구간 우회 완료 · 역으로 이동합니다");
        }

        public bool Work(RailwaySimulation game, AnimalAgent animal, float dt)
        {
            var incident = Current;
            if (game.Phase != GamePhase.Running || dt <= 0 || incident == null || !incident.CanRespond || incident.ResponderId != animal.Id ||
                animal.Order != OrderKind.Respond || animal.IsStunned) return false;
            float radius = incident.IsRockfall ? 1.01f : config.interactionDistance;
            if (Vector2.Distance(animal.Position, incident.Target(game)) > radius) return false;
            incident.Progress = Mathf.Clamp01(incident.Progress + dt * Mathf.Max(0.1f, animal.Definition.RepairMultiplier) /
                Mathf.Max(0.5f, config.incidentWorkSeconds));
            if (incident.Progress < 1) return false;
            HandledCount++;
            Finish(game, incident.IsRockfall ?
                "낙석 정리 완료 · 선로를 사용할 수 있어요" :
                (incident.Active ? "제작기 수리 완료 · 레일 생산 재개" : "예방 정비 완료 · 제작기 고장을 막았어요"));
            return true;
        }

        public void ReleaseResponder(int id)
        { if (Current != null && Current.ResponderId == id) Current.ResponderId = -1; }

        void Finish(RailwaySimulation game, string message)
        {
            if (Current != null && Current.IsRockfall)
                nextRockfallAt = game.Elapsed + Mathf.Max(30, config.rockfallIntervalSeconds);
            else if (Current != null)
                nextCraftJamAt = game.Elapsed + Mathf.Max(30, config.craftJamIntervalSeconds);
            Current = null;
            FinishedCount++;
            PostMessage(message);
            nextAt = game.Elapsed + Mathf.Max(10, config.incidentIntervalSeconds);
        }

        void PostMessage(string message)
        {
            LastMessage = message;
            messages.Add(message);
        }
    }
}
