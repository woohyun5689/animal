using System.Collections.Generic;
using UnityEngine;

namespace RailwayAnimals
{
    public sealed class RailwaySimulation
    {
        public readonly GameConfig Config;
        public readonly WorldMap Map;
        public readonly JourneyIncidents Incidents;
        public readonly JourneyPacing Pacing = new JourneyPacing();
        public readonly List<AnimalAgent> Animals = new List<AnimalAgent>();
        public readonly List<RailCell> Rails = new List<RailCell>();
        public GamePhase Phase { get; private set; } = GamePhase.Ready;
        public int Wood { get; private set; }
        public int Ore { get; private set; }
        public int RailStock { get; private set; }
        public int DeliveredWood { get; private set; }
        public int DeliveredOre { get; private set; }
        public int CraftedRailCount { get; private set; }
        public int BonusRailCount { get; private set; }
        public int CollisionCount { get; private set; }
        public float RecyclingProgress => recyclingPoints / (float)TrainUpgradeRules.RecyclingThreshold;
        public int CraftingRailOutput => Crafting ? 1 +
            (recyclingPoints + Mathf.Clamp(Config.railBonusPerCraft, 0, TrainUpgradeRules.RecyclingThreshold)) / TrainUpgradeRules.RecyclingThreshold : 0;
        public int CraftingWood { get; private set; }
        public int CraftingOre { get; private set; }
        public bool Crafting { get; private set; }
        public float CraftProgress { get; private set; }
        public float Elapsed { get; private set; }
        public float StopRemaining { get; private set; }
        public float TrainDistance { get; private set; }
        public int CompletedCount { get; private set; }
        public int NewRailsBuilt => CompletedCount - initialComplete;
        public int PendingCount => Rails.Count - CompletedCount;
        public bool Finished => Phase == GamePhase.Won || Phase == GamePhase.Lost;
        // Ready permits tutorial preparation; pause accepts no gameplay commands.
        public bool CanAcceptPlayerCommands => Phase == GamePhase.Ready || Phase == GamePhase.Running;
        public bool CanEditRailPlan => CanAcceptPlayerCommands;
        public bool RouteComplete => CompletedCount >= 3 && CompletedCount == Rails.Count &&
            Rails[CompletedCount - 1].cell == Config.destination &&
            Rails[CompletedCount - 2].cell == Config.destination + Vector2Int.left &&
            Rails[CompletedCount - 3].cell == Config.StationEntry;
        public bool StationAssemblyStarted { get; private set; }
        public bool TrainArrived => RouteComplete && ForwardDistance < 0.001f && Vector2.Distance(TrainPosition, Config.destination) < 0.001f;
        public int CrewAtStation
        {
            get
            {
                int count = 0;
                foreach (var animal in Animals)
                    if (animal.Order == OrderKind.Assemble && animal.State == WorkState.AtStation && !animal.IsStunned &&
                        Vector2.Distance(animal.Position, animal.Destination) < 0.015f) count++;
                return count;
            }
        }
        public bool FastTrainEnabled { get; private set; }
        public float CompletedRouteSpeedMultiplier => Mathf.Max(1f, Config.completedRouteSpeedMultiplier);
        public float CurrentTrainSpeed => Mathf.Max(0.01f, Config.trainSpeed) * (FastTrainEnabled && RouteComplete ? CompletedRouteSpeedMultiplier : 1f);
        public bool TrainStopped => ForwardDistance < 0.001f;
        public float ForwardDistance => Mathf.Min(Mathf.Max(0, CompletedCount - 1 - TrainDistance), Incidents.ClearTrackDistance(this));
        public float SafeSeconds => ForwardDistance / CurrentTrainSpeed;
        public int PlannedRocksideCells
        {
            get
            {
                int count = 0;
                for (int i = CompletedCount; i < Rails.Count; i++)
                    if (Incidents.IsRocksideCell(Map, Rails[i].cell)) count++;
                return count;
            }
        }
        public RailCell Frontier => CompletedCount < Rails.Count ? Rails[CompletedCount] : null;
        readonly int initialComplete;
        readonly HashSet<int> trainContacts = new HashSet<int>();
        int nextRailId;
        int recyclingPoints;

        public RailwaySimulation(GameConfig config)
        {
            Config = config;
            Map = new WorldMap(config);
            Incidents = new JourneyIncidents(config);
            Wood = Mathf.Max(0, config.initialWood);
            Ore = Mathf.Max(0, config.initialOre);
            RailStock = Mathf.Max(0, config.initialRails);
            StopRemaining = Mathf.Max(1, config.stopAllowance);
            for (int i = 0; i < Mathf.Max(2, config.initialTrackCells); i++)
            {
                Vector2Int p = config.start + Vector2Int.right * i;
                if (!Map.Inside(p)) break;
                Rails.Add(new RailCell { id = nextRailId++, cell = p, complete = true });
            }
            CompletedCount = Rails.Count;
            initialComplete = CompletedCount;
            for (int i = 0; i < Mathf.Min(4, config.animals.Length); i++)
                Animals.Add(new AnimalAgent(i, config.animals[i], config.start + new Vector2Int(i, -2)));
        }

        public Vector2 TrainPosition
        {
            get
            {
                int index = Mathf.Min(Mathf.FloorToInt(TrainDistance), CompletedCount - 1);
                int next = Mathf.Min(index + 1, CompletedCount - 1);
                return Vector2.Lerp(Rails[index].cell, Rails[next].cell, TrainDistance - index);
            }
        }

        public Vector2 TrainDirection
        {
            get
            {
                int index = Mathf.Min(Mathf.FloorToInt(TrainDistance), CompletedCount - 1);
                if (index + 1 < CompletedCount) return (Vector2)(Rails[index + 1].cell - Rails[index].cell);
                return index > 0 ? (Vector2)(Rails[index].cell - Rails[index - 1].cell) : Vector2.right;
            }
        }

        public bool CanSupplyAt(Vector2 position) =>
            Vector2.Distance(position, TrainPosition) <= Config.interactionDistance;

        public bool IsTrainRouteClear(Vector2 from, Vector2 to)
        {
            // A planning preference, NOT a movement/transaction prohibition.
            // Prefer routes away from the nose and its next second of travel;
            // committed movement can still meet the train and cause a real stun.
            float remaining = Mathf.Min(ForwardDistance, CurrentTrainSpeed);
            int index = Mathf.Min(Mathf.FloorToInt(TrainDistance), CompletedCount - 1);
            Vector2 origin = TrainPosition;
            while (true)
            {
                Vector2 forward = index + 1 < CompletedCount
                    ? (Vector2)(Rails[index + 1].cell - Rails[index].cell) : TrainDirection;
                float length = index + 1 < CompletedCount
                    ? Mathf.Min(remaining, Vector2.Distance(origin, Rails[index + 1].cell)) : 0;
                Vector2 side = new Vector2(-forward.y, forward.x);
                Vector2 a = new Vector2(Vector2.Dot(from - origin, forward), Vector2.Dot(from - origin, side));
                Vector2 b = new Vector2(Vector2.Dot(to - origin, forward), Vector2.Dot(to - origin, side));
                float width = Mathf.Clamp(Config.trainCollisionRadius, 0.1f, 0.75f) + 0.15f;
                float front = length + Mathf.Max(0, Config.trainCollisionFrontOffset) + 0.2f;
                bool inside = a.x >= -0.15f && a.x <= front && Mathf.Abs(a.y) <= width;
                if (inside)
                {
                    // Leave sideways. Backward travel is only safe when already
                    // behind the bumper, never when it would approach its face.
                    bool retreat = a.x < Mathf.Max(0, Config.trainCollisionFrontOffset) - 0.15f && b.x < a.x - 0.0001f;
                    if (!(Mathf.Abs(b.y) > Mathf.Abs(a.y) + 0.0001f || retreat)) return false;
                }
                else
                {
                    float enter = 0, exit = 1;
                    if (ClipAnimalSegment(a.x, b.x, -0.15f, front, ref enter, ref exit) &&
                        ClipAnimalSegment(a.y, b.y, -width, width, ref enter, ref exit)) return false;
                }
                remaining -= length;
                if (remaining <= 0.0001f || index + 1 >= CompletedCount) return true;
                origin = Rails[++index].cell;
            }
        }

        static bool ClipAnimalSegment(float from, float to, float min, float max, ref float enter, ref float exit)
        {
            float delta = to - from;
            if (Mathf.Abs(delta) < 0.00001f) return from >= min && from <= max;
            float a = (min - from) / delta, b = (max - from) / delta;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter <= exit;
        }

        public string CraftStatus
        {
            get
            {
                if (Finished) return "게임 종료";
                if (Phase == GamePhase.Ready) return "출발 대기 · 출발을 누르면 제작합니다";
                if (Phase == GamePhase.Paused) return "일시정지 · 재개하면 제작합니다";
                return ProductionStatus;
            }
        }

        // The paused details menu still needs the actual stock/production state.
        public string ProductionStatus
        {
            get
            {
                if (Incidents.CraftBlocked) return "제작기 고장 · 동물을 보내 수리하세요";
                if (Crafting) return $"레일 제작 중 {Mathf.CeilToInt(CraftProgress * 100)}%";
                if (RailStock >= Config.railStockTarget) return $"재고 {RailStock}/{Config.railStockTarget} · 동물이 수령하면 제작 재개";
                int missingWood = Mathf.Max(0, Config.woodPerRail - Wood);
                int missingOre = Mathf.Max(0, Config.orePerRail - Ore);
                if (missingWood > 0 && missingOre > 0) return $"목재 {missingWood} · 광석 {missingOre} 부족 · 기차에 반납 필요";
                if (missingWood > 0) return $"목재 {missingWood} 부족 · 기차에 반납 필요";
                if (missingOre > 0) return $"광석 {missingOre} 부족 · 기차에 반납 필요";
                return "재료 확보 · 다음 레일 제작 준비";
            }
        }

        public int CarriedRails
        {
            get { int total = 0; foreach (var a in Animals) if (a.CargoKind == Item.Rail) total += a.CargoCount; return total; }
        }

        public int BuilderCarriedRails
        {
            get
            {
                int total = 0;
                foreach (var animal in Animals)
                    if (animal.Order == OrderKind.Build && animal.CargoKind == Item.Rail) total += animal.CargoCount;
                return total;
            }
        }

        // Cargo held by an idle/moving/gathering friend is not committed to building.
        public int RailDemand => Mathf.Max(0, PendingCount - BuilderCarriedRails);

        public void StartOrTogglePause()
        {
            if (Phase == GamePhase.Ready || Phase == GamePhase.Paused) Phase = GamePhase.Running;
            else if (Phase == GamePhase.Running) Phase = GamePhase.Paused;
        }
        public void Pause() { if (Phase == GamePhase.Running) Phase = GamePhase.Paused; }

        public bool ToggleTrainSpeed()
        {
            if (!RouteComplete || Phase != GamePhase.Running || Incidents.Current != null) return false;
            FastTrainEnabled = !FastTrainEnabled;
            return true;
        }

        public void Tick(float dt)
        {
            if (Phase != GamePhase.Running || dt <= 0) return;
            Elapsed += dt;
            Pacing.Tick(this, dt);
            Incidents.Tick(this, dt);
            TickCraft(dt);
            foreach (var animal in Animals) animal.Tick(this, dt);
            // Issue the new orders after every worker has finished its current tick,
            // so the final builder cannot clear a newly assigned movement path.
            if (RouteComplete) Incidents.OnRouteComplete(this);
            if (RouteComplete && Incidents.Current == null && !StationAssemblyStarted) BeginStationAssembly();
            float speed = CurrentTrainSpeed;
            float available = ForwardDistance;
            float travelTime = Mathf.Min(dt, available / speed);
            float previousTrainDistance = TrainDistance;
            TrainDistance += Mathf.Min(available, speed * dt);
            ResolveTrainCollisions(previousTrainDistance, speed * dt);
            if (TrainArrived)
            {
                // Continue crew movement/stun recovery after the train arrives.
                // Waiting at the destination must not consume the failure timer.
                if (StationAssemblyStarted && CrewAtStation == Animals.Count) Phase = GamePhase.Won;
                return;
            }
            if (TrainStopped && !Config.IsTutorial)
            {
                StopRemaining = Mathf.Max(0, StopRemaining - Mathf.Max(0, dt - travelTime));
                if (StopRemaining <= 0) Phase = GamePhase.Lost;
            }
        }

        void BeginStationAssembly()
        {
            // Fixed left-to-right slots on the platform, in crew/card order.
            // Validate every route before releasing any current work reservation.
            for (int i = 0; i < Animals.Count; i++)
            {
                var target = Config.StationAssemblySlot(i);
                if (!Map.Walkable(target) || RailAt(target) != null ||
                    GridPathfinder.Find(Map, WorldMap.Cell(Animals[i].Position), target) == null) return;
            }
            StationAssemblyStarted = true;
            for (int i = 0; i < Animals.Count; i++)
                Animals[i].Assign(this, OrderKind.Assemble, Config.StationAssemblySlot(i), -1, Item.None);
        }

        void ResolveTrainCollisions(float previousDistance, float tickTravel)
        {
            float halfWidth = Mathf.Clamp(Config.trainCollisionRadius, 0.1f, 0.75f);
            float frontOffset = Mathf.Max(0, Config.trainCollisionFrontOffset);
            Vector2 front = TrainPosition + TrainDirection * frontOffset;
            foreach (var animal in Animals)
            {
                // A stopped train cannot inflict a new hit. A contact already
                // handled cannot keep resetting the timer while the train passes.
                if (TrainDistance > previousDistance && !trainContacts.Contains(animal.Id) &&
                    TrainFrontHit(animal, previousDistance, tickTravel, frontOffset, halfWidth))
                {
                    trainContacts.Add(animal.Id);
                    CollisionCount++;
                    animal.ApplyTrainStun(this);
                }
                if ((animal.Position - front).sqrMagnitude > halfWidth * halfWidth)
                    trainContacts.Remove(animal.Id);
            }
        }

        bool TrainFrontHit(AnimalAgent animal, float previousDistance, float tickTravel, float frontOffset, float halfWidth)
        {
            // Sweep only the front bumper along each actual rail segment. An
            // animal must approach its forward face, not catch up from behind
            // or merely enter the side of a circular body collider.
            float cursor = previousDistance;
            while (cursor < TrainDistance)
            {
                int index = Mathf.FloorToInt(cursor);
                float end = Mathf.Min(TrainDistance, index + 1f);
                Vector2 trainFrom = Vector2.Lerp(Rails[index].cell, Rails[index + 1].cell, cursor - index);
                Vector2 trainTo = Vector2.Lerp(Rails[index].cell, Rails[index + 1].cell, end - index);
                float fromTime = (cursor - previousDistance) / tickTravel;
                float toTime = (end - previousDistance) / tickTravel;
                Vector2 relativeFrom = Vector2.Lerp(animal.PreviousPosition, animal.Position, fromTime) - trainFrom;
                Vector2 relativeTo = Vector2.Lerp(animal.PreviousPosition, animal.Position, toTime) - trainTo;
                Vector2 forward = (Vector2)(Rails[index + 1].cell - Rails[index].cell);
                float fromAhead = Vector2.Dot(relativeFrom, forward) - frontOffset;
                float toAhead = Vector2.Dot(relativeTo, forward) - frontOffset;
                // Crossing front-to-back means the bumper and animal are closing.
                // Rear-to-front crossings and side contacts never inflict a stun.
                if (fromAhead >= 0 && toAhead <= 0 && fromAhead > toAhead)
                {
                    float impact = fromAhead / (fromAhead - toAhead);
                    Vector2 relativeImpact = Vector2.Lerp(relativeFrom, relativeTo, impact);
                    Vector2 side = new Vector2(-forward.y, forward.x);
                    if (Mathf.Abs(Vector2.Dot(relativeImpact, side)) <= halfWidth) return true;
                }
                cursor = end;
            }
            return false;
        }

        void TickCraft(float dt)
        {
            // Preserve already paid materials and progress until the machine is repaired.
            if (Incidents.CraftBlocked) return;
            if (!Crafting)
            {
                if (RailStock >= Config.railStockTarget || Wood < Config.woodPerRail || Ore < Config.orePerRail) return;
                CraftingWood = Mathf.Max(0, Config.woodPerRail);
                CraftingOre = Mathf.Max(0, Config.orePerRail);
                Wood -= CraftingWood;
                Ore -= CraftingOre;
                CraftProgress = 0;
                Crafting = true;
            }
            CraftProgress += dt / Mathf.Max(0.05f, Config.craftSeconds);
            if (CraftProgress < 1) return;
            // One paid recipe adds recycling progress once. Bonus rails never
            // feed this accumulator. Stock target pauses production; it is not
            // a capacity limit, so a completed bonus must not be discarded.
            recyclingPoints += Mathf.Clamp(Config.railBonusPerCraft, 0, TrainUpgradeRules.RecyclingThreshold);
            int bonus = recyclingPoints / TrainUpgradeRules.RecyclingThreshold;
            recyclingPoints %= TrainUpgradeRules.RecyclingThreshold;
            RailStock += 1 + bonus;
            CraftedRailCount += 1 + bonus;
            BonusRailCount += bonus;
            CraftingWood = CraftingOre = 0;
            CraftProgress = 0;
            Crafting = false;
        }

        public RailCell RailAt(Vector2Int p)
        {
            foreach (var rail in Rails) if (rail.cell == p) return rail;
            return null;
        }

        public bool CanAppend(Vector2Int p, out string reason)
        {
            if (!CanEditRailPlan)
            {
                reason = Phase == GamePhase.Paused ? "일시정지 중에는 레일 계획을 바꿀 수 없습니다. 재개 후 계획해 주세요." : "게임이 종료되었습니다";
                return false;
            }
            if (!Map.Inside(p)) { reason = "지도 밖입니다"; return false; }
            if (Incidents.BlocksRail(p)) { reason = "낙석을 치우거나 바위에서 떨어진 칸으로 우회해 주세요"; return false; }
            if (Config.IsStationPlatform(p)) { reason = "승강장은 동물들이 나란히 모이는 자리입니다"; return false; }
            if (Rails[Rails.Count - 1].cell == Config.destination) { reason = "목적지까지 계획했습니다"; return false; }
            if (RailAt(p) != null) { reason = "이미 경로에 포함된 칸입니다"; return false; }
            if (WorldMap.Distance(Rails[Rails.Count - 1].cell, p) != 1) { reason = "경로 끝의 상하좌우 칸을 눌러 주세요"; return false; }
            var previous = Rails[Rails.Count - 1].cell;
            if (Config.IsTutorial && p != previous + Vector2Int.right)
            { reason = "튜토리얼에서는 금색 끝점 오른쪽 칸을 이어 역까지 직선으로 연결해요"; return false; }
            if ((Config.IsStationApproach(p) && p != Config.StationEntry && previous != p + Vector2Int.left) ||
                (Config.IsStationApproach(previous) && p != previous + Vector2Int.right))
            { reason = "정거장 왼쪽 진입 칸에서 오른쪽으로 두 칸 연결해 주세요"; return false; }
            if (!Map.Walkable(p)) { reason = Map.Rocks.Contains(p) ? "바위에는 설치할 수 없습니다" : "자원을 먼저 채집해야 합니다"; return false; }
            reason = "청사진 추가";
            return true;
        }

        public bool Append(Vector2Int p, out string reason)
        {
            if (!CanAppend(p, out reason)) return false;
            Rails.Add(new RailCell { id = nextRailId++, cell = p });
            return true;
        }

        public void CancelPlan(bool all)
        {
            if (!CanEditRailPlan || PendingCount == 0) return;
            int from = all ? CompletedCount : Rails.Count - 1;
            for (int i = Rails.Count - 1; i >= from; i--)
            {
                foreach (var animal in Animals) animal.CancelRail(this, Rails[i].id);
                Rails.RemoveAt(i);
            }
        }

        public bool CompleteRail(RailCell rail, AnimalAgent animal)
        {
            if (Phase != GamePhase.Running || animal.IsStunned || rail != Frontier || rail.complete || rail.owner != animal.Id || animal.CargoKind != Item.Rail || animal.CargoCount < 1 || Incidents.BlocksRail(rail.cell)) return false;
            if (!animal.ConsumeRail()) return false;
            rail.complete = true;
            rail.owner = -1;
            CompletedCount++;
            return true;
        }

        public bool Deposit(AnimalAgent animal)
        {
            if (Phase != GamePhase.Running || animal.IsStunned || !CanSupplyAt(animal.Position)) return false;
            int amount = animal.CargoCount;
            switch (animal.CargoKind)
            {
                case Item.Wood: Wood += amount; DeliveredWood += amount; break;
                case Item.Ore: Ore += amount; DeliveredOre += amount; break;
                case Item.Rail: RailStock += amount; break;
            }
            animal.ClearCargo();
            return true;
        }

        public int TakeRails(AnimalAgent animal)
        {
            if (Phase != GamePhase.Running || animal.IsStunned || !CanSupplyAt(animal.Position)) return 0;
            if (animal.CargoKind != Item.None && animal.CargoKind != Item.Rail) return 0;
            int demand = RailDemand;
            int count = Mathf.Min(RailStock, Mathf.Min(Mathf.Max(0, animal.Definition.railCapacity - animal.CargoCount), demand));
            RailStock -= count;
            animal.AddRails(count);
            return count;
        }

        public bool GiveOrder(AnimalAgent animal, OrderKind kind, Vector2Int target, int region, Item resource, out string reason)
        {
            if (kind == OrderKind.Respond) return RespondToIncident(animal, out reason);
            reason = "명령 접수";
            if (!CanAcceptPlayerCommands)
            {
                reason = Phase == GamePhase.Paused ? "일시정지 중에는 동물에게 지시할 수 없습니다. 재개 후 지시해 주세요." : "게임이 종료되었습니다";
                return false;
            }
            if (StationAssemblyStarted) { reason = "선로 완성 · 동물들이 정거장에 모이고 있습니다"; return false; }
            if (kind == OrderKind.Move && (!Map.Walkable(target) || GridPathfinder.Find(Map, WorldMap.Cell(animal.Position), target) == null))
            { reason = "이동할 수 없는 위치입니다"; return false; }
            if (kind == OrderKind.Gather)
            {
                bool exists = false;
                foreach (var n in Map.Nodes) if (n.region == region && n.kind == resource && n.amount > 0) exists = true;
                if (!exists) { reason = "이 지점의 자원이 고갈되었습니다"; return false; }
            }
            animal.Assign(this, kind, target, region, resource);
            return true;
        }

        public bool RespondToIncident(AnimalAgent animal, out string reason)
        {
            reason = "운행 중인 돌발 상황에만 대응할 수 있습니다";
            var incident = Incidents.Current;
            if (Phase != GamePhase.Running || incident == null || StationAssemblyStarted || !Animals.Contains(animal)) return false;
            if (!incident.CanRespond) { reason = "돌이 떨어진 뒤 정리할 수 있습니다"; return false; }
            if (animal.IsStunned) { reason = "회복 중인 동물입니다 · 다른 친구를 선택해 주세요"; return false; }
            if (incident.ResponderId == animal.Id && animal.Order == OrderKind.Respond)
            { reason = animal.Definition.displayName + " · 이미 대응 중입니다"; return true; }
            if (!animal.CanReachIncident(this, incident))
            { reason = "대응 위치로 이동할 수 없습니다 · 다른 친구를 선택해 주세요"; return false; }
            // Validate the new worker before releasing the old one. Partial incident
            // work belongs to the incident and survives worker changes and stuns.
            foreach (var previous in Animals)
                if (previous.Id == incident.ResponderId) { previous.ResumeInterruptedOrder(this); break; }
            animal.BeginIncidentResponse(this, incident);
            incident.ResponderId = animal.Id;
            reason = animal.Definition.displayName + " · " + incident.Action + " 후 이전 작업 복귀";
            return true;
        }
    }
}
