using System.Collections.Generic;
using UnityEngine;

namespace RailwayAnimals
{
    public sealed class AnimalAgent
    {
        public readonly int Id;
        public readonly AnimalDefinition Definition;
        public Vector2 Position { get; private set; }
        public Vector2 PreviousPosition { get; private set; }
        public float StunRemaining { get; private set; }
        public bool IsStunned => StunRemaining > 0;
        public float StunFraction => stunDuration > 0 ? Mathf.Clamp01(StunRemaining / stunDuration) : 0;
        public OrderKind Order { get; private set; }
        public WorkState State { get; private set; }
        public Item CargoKind { get; private set; }
        public int CargoCount { get; private set; }
        public int Region { get; private set; } = -1;
        public int CommandVersion { get; private set; }
        public float Progress { get; private set; }
        public string Reason { get; private set; } = "";
        public Vector2Int Destination { get; private set; }
        Item gatherKind;
        ResourceNode node;
        RailCell rail;
        List<Vector2> path;
        int pathIndex;
        Vector2Int access;
        bool returning;
        float retryDelay;
        int supplySide;
        int lastMapRevision;
        float stunDuration;
        bool hasInterruptedOrder, interruptedReturning;
        OrderKind interruptedOrder;
        Vector2Int interruptedDestination;
        int interruptedRegion, respondingTo = -1;
        Item interruptedResource;

        public AnimalAgent(int id, AnimalDefinition definition, Vector2 start)
        { Id = id; Definition = definition; Position = PreviousPosition = start; }

        public void Assign(RailwaySimulation game, OrderKind order, Vector2Int target, int region, Item resource)
        {
            // Repeated taps keep the current work, cargo return and reservations.
            // Build follows the shared frontier, not the blueprint that was tapped.
            if (Order == order && (order == OrderKind.Build || order == OrderKind.Deposit ||
                (order == OrderKind.Gather && Region == region && gatherKind == resource) ||
                (order == OrderKind.Move && Destination == target)))
            {
                retryDelay = 0;
                return;
            }
            if (Order == OrderKind.Respond) game.Incidents.ReleaseResponder(Id);
            hasInterruptedOrder = false;
            respondingTo = -1;
            Release(game);
            CommandVersion++;
            Order = order;
            Destination = target;
            Region = region;
            gatherKind = resource;
            returning = false;
            supplySide = 0;
            retryDelay = 0;
            SetState(WorkState.Idle, "명령 접수");
        }

        public bool CanReachIncident(RailwaySimulation game, JourneyIncident incident)
        {
            bool atTrain = !incident.IsRockfall;
            float radius = atTrain ? game.Config.interactionDistance : 1.01f;
            if (ApproachWork(game, incident.Target(game), radius, out _, out _, atTrain)) return true;
            // A handoff can reuse the old responder's sole access cell. This is a
            // read-only reachability check; the old reservation is released on accept.
            return incident.ResponderId >= 0 && GridPathfinder.Approach(game.Map, Position, incident.Target(game),
                radius, incident.ResponderId, out _, out _, cell => TravelCost(game, cell), null,
                cell => !atTrain || game.CanSupplyAt(cell));
        }

        public void BeginIncidentResponse(RailwaySimulation game, JourneyIncident incident)
        {
            if (Order == OrderKind.Respond) ResumeInterruptedOrder(game);
            var previousOrder = Order;
            var previousDestination = Destination;
            int previousRegion = Region;
            var previousResource = gatherKind;
            bool previousReturning = returning;
            Assign(game, OrderKind.Respond, WorldMap.Cell(incident.Target(game)), -1, Item.None);
            hasInterruptedOrder = true;
            interruptedOrder = previousOrder;
            interruptedDestination = previousDestination;
            interruptedRegion = previousRegion;
            interruptedResource = previousResource;
            interruptedReturning = previousReturning;
            respondingTo = incident.Id;
        }

        public void ResumeInterruptedOrder(RailwaySimulation game)
        {
            if (Order != OrderKind.Respond) return;
            var previousOrder = hasInterruptedOrder ? interruptedOrder : OrderKind.Idle;
            var previousDestination = interruptedDestination;
            int previousRegion = interruptedRegion;
            var previousResource = interruptedResource;
            bool previousReturning = hasInterruptedOrder && interruptedReturning;
            // Assign releases only reservations. Carried items are never moved, cloned
            // or deleted when starting, replacing or finishing an incident response.
            Assign(game, previousOrder, previousDestination, previousRegion, previousResource);
            returning = previousReturning;
        }

        void SetState(WorkState state, string reason = "")
        {
            State = IsStunned ? WorkState.Stunned : state;
            Reason = IsStunned ? "기차 충돌 · 회복 후 명령 재개" : reason;
        }

        public void ApplyTrainStun(RailwaySimulation game)
        {
            if (game.Phase != GamePhase.Running || IsStunned) return;
            // Free reservations so other crew can work. Cargo, the current order
            // and a pending supply return survive the interruption.
            Release(game);
            retryDelay = 0;
            StunRemaining = stunDuration = Mathf.Max(0.1f, game.Config.trainCollisionStunSeconds);
            SetState(WorkState.Stunned);
        }
        void Release(RailwaySimulation game)
        {
            if (node != null && node.owner == Id) node.owner = -1;
            if (rail != null && rail.owner == Id) rail.owner = -1;
            game.Map.ReleaseAccess(Id);
            node = null; rail = null; path = null; pathIndex = 0; Progress = 0;
        }

        public void CancelRail(RailwaySimulation game, int railId)
        {
            if (rail == null || rail.id != railId) return;
            Release(game);
            retryDelay = 0;
            SetState(WorkState.WaitingPlan, "취소된 시공 예약 해제");
        }

        public void Tick(RailwaySimulation game, float dt)
        {
            PreviousPosition = Position;
            if (IsStunned)
            {
                float frozenTime = Mathf.Min(dt, StunRemaining);
                StunRemaining = Mathf.Max(0, StunRemaining - frozenTime);
                dt -= frozenTime;
                SetState(WorkState.Idle);
                if (IsStunned || dt <= 0) return;
            }
            if (lastMapRevision != game.Map.Revision) { retryDelay = 0; lastMapRevision = game.Map.Revision; }
            if (Order == OrderKind.Respond && (game.Incidents.Current == null ||
                game.Incidents.Current.Id != respondingTo || game.Incidents.Current.ResponderId != Id))
                ResumeInterruptedOrder(game);
            if (retryDelay > 0) { retryDelay -= dt; return; }
            switch (Order)
            {
                case OrderKind.Move: TickMove(game, dt); break;
                case OrderKind.Assemble:
                    if (Vector2.Distance(Position, Destination) < 0.015f)
                        SetState(WorkState.AtStation, "승강장에 나란히 서서 친구들을 기다립니다");
                    else TickMove(game, dt);
                    break;
                case OrderKind.Deposit:
                    if (CargoCount == 0) { Order = OrderKind.Idle; SetState(WorkState.Idle); }
                    else if (Supply(game, dt, false)) { Order = OrderKind.Idle; SetState(WorkState.Idle); }
                    break;
                case OrderKind.Gather: TickGather(game, dt); break;
                case OrderKind.Build: TickBuild(game, dt); break;
                case OrderKind.Respond: TickIncidentResponse(game, dt); break;
                default: SetState(WorkState.Idle); break;
            }
        }

        void TickMove(RailwaySimulation game, float dt)
        {
            if (path == null)
            {
                var route = FindRoute(game, Destination);
                if (route == null) { Block(game, "이동 목적지까지 경로가 없습니다"); return; }
                if (!SetPath(game, route)) { Block(game, "안전한 이동 경로를 다시 찾습니다"); return; }
            }
            bool assembling = Order == OrderKind.Assemble;
            SetState(assembling ? WorkState.StationBound : WorkState.Moving);
            if (Walk(game, dt))
            {
                Release(game);
                if (!assembling) Order = OrderKind.Idle;
                SetState(assembling ? WorkState.AtStation : WorkState.Idle,
                    assembling ? "승강장에 나란히 서서 친구들을 기다립니다" : "");
            }
        }

        void TickGather(RailwaySimulation game, float dt)
        {
            if (returning || (CargoCount > 0 && CargoKind != gatherKind) || CargoCount >= Definition.resourceCapacity)
            {
                returning = true;
                if (node != null) Release(game);
                if (Supply(game, dt, false)) returning = false;
                return;
            }
            if (node == null)
            {
                bool remaining = false, unreserved = false;
                ResourceNode chosen = null;
                List<Vector2Int> chosenPath = null;
                Vector2Int chosenAccess = default;
                foreach (var candidate in game.Map.Nodes)
                {
                    if (candidate.region != Region || candidate.kind != gatherKind || candidate.amount <= 0) continue;
                    remaining = true;
                    if (candidate.owner != -1 && candidate.owner != Id) continue;
                    unreserved = true;
                    if (!ApproachWork(game, candidate.cell, 1.01f, out var point, out var route)) continue;
                    if (chosenPath != null && route.Count >= chosenPath.Count) continue;
                    chosen = candidate; chosenPath = route; chosenAccess = point;
                }
                if (chosen == null)
                {
                    if (!remaining)
                    {
                        if (CargoCount > 0) { returning = true; Supply(game, dt, false); }
                        else { SetState(WorkState.Exhausted, "지정한 지점 고갈 · 새 자원을 선택하세요"); retryDelay = 2f; }
                    }
                    else if (!unreserved) { SetState(WorkState.WaitingResource); retryDelay = 0.5f; }
                    else Block(game, "자원 주변의 작업 위치에 접근할 수 없습니다");
                    return;
                }
                if (!game.Map.ReserveAccess(chosenAccess, Id)) return;
                chosen.owner = Id; node = chosen; access = chosenAccess;
                if (!SetPath(game, chosenPath)) { Block(game, "안전한 채집 경로를 다시 찾습니다"); return; }
            }
            if (node.owner != Id || node.amount <= 0) { Release(game); return; }
            if (!Walk(game, dt)) { SetState(WorkState.Moving, "채집 지점으로 이동"); return; }
            SetState(WorkState.Gathering);
            float duration = gatherKind == Item.Wood ? game.Config.woodGatherSeconds : game.Config.oreGatherSeconds;
            Progress += dt * Mathf.Max(0.1f, Definition.GatherMultiplier(gatherKind)) / Mathf.Max(0.05f, duration);
            if (Progress < 1) return;
            // This synchronous transaction is only reachable through the current command and reservation.
            node.amount--;
            CargoKind = gatherKind;
            CargoCount++;
            Progress = 0;
            if (node.amount == 0) { game.Map.Depleted(); Release(game); }
            if (CargoCount >= Definition.resourceCapacity) { returning = true; Release(game); }
        }

        void TickBuild(RailwaySimulation game, float dt)
        {
            if (CargoCount > 0 && (CargoKind != Item.Rail || game.PendingCount == 0))
            {
                if (rail != null) Release(game);
                Supply(game, dt, false);
                return;
            }
            if (game.PendingCount == 0)
            { Release(game); SetState(WorkState.WaitingPlan); retryDelay = 0.3f; return; }
            if (game.Incidents.BlocksRail(game.Frontier.cell))
            { Release(game); SetState(WorkState.WaitingIncident, "낙석 정리 또는 경로 우회가 필요합니다"); retryDelay = 0.25f; return; }
            if (CargoCount == 0)
            {
                if (game.RailDemand == 0)
                { Release(game); SetState(WorkState.WaitingBuild, "다른 동물이 필요한 레일을 운반 중입니다"); retryDelay = 0.4f; return; }
                if (game.RailStock == 0)
                {
                    Release(game);
                    SetState(WorkState.NoRails, game.CarriedRails > game.BuilderCarriedRails ?
                        "레일을 가진 친구에게 시공·반납을 맡겨 주세요" : game.CraftStatus);
                    retryDelay = 0.4f;
                    return;
                }
                Supply(game, dt, true);
                return;
            }
            if (rail != null && rail != game.Frontier) Release(game);
            if (rail == null)
            {
                RailCell candidate = game.Frontier;
                if (candidate.owner != -1 && candidate.owner != Id)
                { SetState(WorkState.WaitingBuild); retryDelay = 0.25f; return; }
                if (!ApproachWork(game, candidate.cell, 1.01f, out var point, out var route))
                { Block(game, "시공 칸 주변에 접근할 수 없습니다"); return; }
                if (!game.Map.ReserveAccess(point, Id)) return;
                rail = candidate; rail.owner = Id; access = point;
                if (!SetPath(game, route)) { Block(game, "안전한 시공 경로를 다시 찾습니다"); return; }
            }
            if (!Walk(game, dt)) { SetState(WorkState.Moving, "시공 위치로 이동"); return; }
            SetState(WorkState.Building);
            Progress += dt * Mathf.Max(0.1f, Definition.BuildMultiplier) / Mathf.Max(0.05f, game.Config.buildSeconds);
            if (Progress < 1) return;
            game.CompleteRail(rail, this);
            Release(game);
        }

        void TickIncidentResponse(RailwaySimulation game, float dt)
        {
            var incident = game.Incidents.Current;
            if (incident == null || incident.Id != respondingTo || incident.ResponderId != Id)
            { ResumeInterruptedOrder(game); return; }
            if (incident.IsRockfall)
            {
                if (path == null)
                {
                    if (!ApproachWork(game, incident.Cell, 1.01f, out var point, out var route))
                    { Block(game, "낙석 주변에 접근할 수 없습니다"); return; }
                    if (!game.Map.ReserveAccess(point, Id)) return;
                    access = point;
                    if (!SetPath(game, route)) { Block(game, "낙석 대응 경로를 다시 찾습니다"); return; }
                }
                if (!Walk(game, dt)) { SetState(WorkState.Moving, "낙석 정리하러 이동"); return; }
            }
            else if (!game.CanSupplyAt(Position))
            {
                if (!KeepSupplyRoute(game))
                {
                    game.Map.ReleaseAccess(Id);
                    if (!ApproachWork(game, game.TrainPosition, game.Config.interactionDistance, out var point, out var route, true))
                    { Block(game, "제작기 정비 위치에 접근할 수 없습니다"); return; }
                    if (!game.Map.ReserveAccess(point, Id)) return;
                    access = point;
                    if (!SetPath(game, route)) { Block(game, "정비 이동 경로를 다시 찾습니다"); return; }
                    supplySide = SupplySide(game, point);
                }
                SetState(WorkState.Moving, "제작기 정비하러 이동");
                Walk(game, dt);
                return;
            }
            SetState(WorkState.Responding, incident.Action);
            if (game.Incidents.Work(game, this, dt)) { ResumeInterruptedOrder(game); return; }
            Progress = incident.Progress;
        }

        bool Supply(RailwaySimulation game, float dt, bool fetch)
        {
            SetState(fetch ? WorkState.Fetching : WorkState.Depositing);
            if (game.CanSupplyAt(Position))
            {
                if (fetch) game.TakeRails(this); else game.Deposit(this);
                Release(game);
                supplySide = 0;
                return true;
            }
            // Keep the selected rendezvous while it is in range and reachable.
            // Changing train danger must not flip the destination mid-approach.
            if (!KeepSupplyRoute(game))
            {
                game.Map.ReleaseAccess(Id);
                if (!ApproachWork(game, game.TrainPosition, game.Config.interactionDistance, out var point, out var route, true))
                { Block(game, "기차 보급 지점에 접근할 수 없습니다"); return false; }
                if (!game.Map.ReserveAccess(point, Id)) return false;
                access = point;
                if (!SetPath(game, route)) { Block(game, "안전한 보급 경로를 다시 찾습니다"); return false; }
                supplySide = SupplySide(game, point);
            }
            Walk(game, dt);
            return false;
        }

        bool KeepSupplyRoute(RailwaySimulation game)
        {
            if (path == null || !game.CanSupplyAt(access) || !game.Map.Walkable(access) || !game.Map.AccessFree(access, Id)) return false;
            Vector2 from = Position;
            for (int i = pathIndex; i < path.Count; i++)
            {
                if (!GridPathfinder.CanWalkSegment(game.Map, from, path[i], null))
                {
                    // Try a different route to the SAME place before choosing
                    // another side of the train. Existing ownership survives.
                    var route = FindRoute(game, access);
                    return route != null && SetPath(game, route);
                }
                from = path[i];
            }
            return true;
        }

        static int SupplySide(RailwaySimulation game, Vector2 point)
        {
            Vector2 offset = point - game.TrainPosition;
            Vector2 forward = game.TrainDirection;
            float side = forward.x * offset.y - forward.y * offset.x;
            return Mathf.Abs(side) < 0.15f ? 0 : side > 0 ? 1 : -1;
        }

        int SupplySideCost(RailwaySimulation game, Vector2Int point)
        {
            int side = SupplySide(game, point);
            // A small preference avoids side-flipping without forcing a long
            // trip around an obstacle just to remain on the previous side.
            return supplySide != 0 && side != 0 && side != supplySide ? 2 : 0;
        }

        void Block(RailwaySimulation game, string reason)
        { Release(game); SetState(WorkState.Blocked, reason); retryDelay = 2f; }

        bool ApproachWork(RailwaySimulation game, Vector2 target, float radius,
            out Vector2Int point, out List<Vector2Int> route, bool supply = false)
        {
            // Side workplaces are preferable, but a narrow route or a large
            // detour may justify using the rails. No train tile is forbidden.
            return GridPathfinder.Approach(game.Map, Position, target, radius, Id, out point, out route,
                cell => TravelCost(game, cell), null,
                cell => !supply || game.CanSupplyAt(cell),
                cell => (game.RailAt(cell) != null ? 3 : 0) +
                    (game.IsTrainRouteClear(cell, cell) ? 0 : 4) +
                    (supply ? SupplySideCost(game, cell) : 0));
        }

        static int TravelCost(RailwaySimulation game, Vector2Int cell) =>
            (game.RailAt(cell) != null ? 1 : 0) + (game.IsTrainRouteClear(cell, cell) ? 0 : 3);

        List<Vector2Int> FindRoute(RailwaySimulation game, Vector2Int target) =>
            GridPathfinder.Find(game.Map, WorldMap.Cell(Position), target,
                cell => TravelCost(game, cell), null, Position);

        bool SetPath(RailwaySimulation game, List<Vector2Int> route)
        {
            Vector2 first = route.Count > 0 ? route[0] : WorldMap.Cell(Position);
            // Prefer the sideways connector from a fractional position. If both
            // connectors meet train danger, retain a terrain-valid route anyway.
            if (!GridPathfinder.TryConnect(game.Map, Position, first, game.IsTrainRouteClear, out var corner) &&
                !GridPathfinder.TryConnect(game.Map, Position, first, null, out corner)) return false;
            var waypoints = new List<Vector2>();
            if ((corner - Position).sqrMagnitude > 0.00000001f) waypoints.Add(corner);
            if ((first - corner).sqrMagnitude > 0.00000001f) waypoints.Add(first);
            for (int i = 1; i < route.Count; i++) waypoints.Add(route[i]);
            path = waypoints;
            pathIndex = 0;
            return true;
        }

        bool Walk(RailwaySimulation game, float dt)
        {
            if (path == null) return false;
            float budget = Mathf.Max(0.1f, Definition.speed) * dt;
            bool replanned = false;
            while (pathIndex < path.Count)
            {
                Vector2 target = path[pathIndex];
                if (!GridPathfinder.CanWalkSegment(game.Map, Position, target, null))
                {
                    // Only terrain invalidates committed movement. Train danger
                    // does not trigger a wait/replan; the real collision handles it.
                    var route = replanned ? null : FindRoute(game, WorldMap.Cell(path[path.Count - 1]));
                    if (route != null && SetPath(game, route))
                    {
                        replanned = true;
                        continue; // Use the remaining movement budget this tick.
                    }
                    Release(game); retryDelay = 0.25f;
                    return false;
                }
                float distance = Vector2.Distance(Position, target);
                if (distance > budget) { Position = Vector2.MoveTowards(Position, target, budget); return false; }
                Position = target; budget -= distance; pathIndex++;
            }
            return true;
        }

        public void ClearCargo() { CargoKind = Item.None; CargoCount = 0; }
        public void AddRails(int count) { if (count <= 0) return; CargoKind = Item.Rail; CargoCount += count; }
        public bool ConsumeRail()
        {
            if (CargoKind != Item.Rail || CargoCount <= 0) return false;
            CargoCount--; if (CargoCount == 0) CargoKind = Item.None;
            return true;
        }
    }
}
