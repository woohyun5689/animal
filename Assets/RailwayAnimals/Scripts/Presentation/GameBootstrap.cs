using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RailwayAnimals
{
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] GameConfig config;
        public RailwaySimulation Game { get; private set; }
        public WorldView View { get; private set; }
        public GameHud Hud { get; private set; }
        public WorkshopProgress Workshop { get; private set; }
        public bool WorkshopChangesPending => Workshop.revision != appliedWorkshopRevision;
        public bool HasEnteredStage { get; private set; }
        public readonly HashSet<int> Selected = new HashSet<int>();
        public bool Planning { get; private set; }
        public int StageNumber { get; private set; }
        public int ClearedStages { get; private set; }
        public int HighestUnlockedStage => StageCatalog.UnlockAllStagesForTesting ?
            StageCatalog.Count : Mathf.Min(StageCatalog.Count, ClearedStages + 1);
        public bool HasNextStage => StageNumber < StageCatalog.Count;
        const string ProgressKey = "RailwayAnimals.Campaign.v1.Cleared";
        const string CurrentStageKey = "RailwayAnimals.Campaign.v1.Current";
        GameConfig stageConfig;
        int appliedWorkshopRevision;
        bool recordedWin;
        bool pointerActive, pointerDragged, pointerOnUI;
        Vector2 pointerStart, pointerLast;
        int trackedFinger = -1;
        bool pinchActive, pinchBlocked, suppressTouchUntilRelease;
        int pinchFingerA = -1, pinchFingerB = -1;
        float pinchDistance;
        Vector2 pinchMidpoint;
        float accumulator;
        const float Step = 1f / 30f;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.orientation = ScreenOrientation.Portrait;
            Input.simulateMouseWithTouches = false;
            if (config == null) config = Resources.Load<GameConfig>("GameConfig");
            if (config == null) config = ScriptableObject.CreateInstance<GameConfig>();
            ClearedStages = Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey, 0), 0, StageCatalog.Count);
            StageNumber = Mathf.Clamp(PlayerPrefs.GetInt(CurrentStageKey, ClearedStages + 1), 1, HighestUnlockedStage);
            Workshop = WorkshopSave.Load();
            CreateStage();
            View = new GameObject("World Presentation").AddComponent<WorldView>(); View.transform.SetParent(transform, false); View.Initialize(Game);
            Hud = new GameObject("Game HUD", typeof(RectTransform)).AddComponent<GameHud>(); Hud.transform.SetParent(transform, false); Hud.Initialize(this);
        }

        void Update()
        {
            if (Hud.MenuOpen)
            {
                Hud.Render();
                return;
            }
            HandleKeyboard(); HandlePointer();
            if (Game.Phase == GamePhase.Running)
            {
                accumulator += Mathf.Min(Time.unscaledDeltaTime, 0.15f);
                while (accumulator >= Step && Game.Phase == GamePhase.Running) { Game.Tick(Step); accumulator -= Step; }
            }
            // Retain the fractional tick while paused so interpolation resumes
            // from the same displayed position instead of stepping backwards.
            if (Game.RouteComplete && Planning)
            {
                Planning = false; pointerActive = false;
                View.HidePlanCursor();
            }
            RecordStageWin();
            float interpolation = Game.Finished ? 1f : Mathf.Clamp01(accumulator / Step);
            View.ClampCamera(); View.Render(Selected, Planning, interpolation); Hud.Render();
        }

        public void Restart()
        {
            LoadStage(StageNumber);
        }

        void CreateStage()
        {
            if (stageConfig != null) Destroy(stageConfig);
            stageConfig = StageCatalog.Create(config, StageNumber);
            Workshop.ApplyTo(stageConfig);
            appliedWorkshopRevision = Workshop.revision;
            Game = new RailwaySimulation(stageConfig);
            HasEnteredStage = false;
            recordedWin = false;
        }

        void RecordStageWin()
        {
            if (recordedWin || Game.Phase != GamePhase.Won) return;
            recordedWin = true;
            ClearedStages = Mathf.Max(ClearedStages, StageNumber);
            PlayerPrefs.SetInt(ProgressKey, ClearedStages);
            PlayerPrefs.SetInt(CurrentStageKey, Mathf.Min(StageNumber + 1, StageCatalog.Count));
            PlayerPrefs.Save();
        }

        public void NextStage()
        {
            if (Game.Phase != GamePhase.Won || !HasNextStage) return;
            RecordStageWin();
            LoadStage(StageNumber + 1);
        }

        public void BrowseStage(int direction)
        {
            if (Game.Phase != GamePhase.Ready) return;
            LoadStage(Mathf.Clamp(StageNumber + direction, 1, HighestUnlockedStage));
        }

        public void ShowStageSelection()
        {
            RecordStageWin();
            Game.Pause();
            ResetPointerInput();
            View.HidePlanCursor();
            Hud.ShowStageSelection();
        }

        public void ShowWorkshop()
        {
            RecordStageWin();
            Game.Pause();
            ResetPointerInput();
            View.HidePlanCursor();
            Hud.ShowWorkshop();
        }

        public bool UpgradeAnimal(int animal)
        {
            if (!Hud.WorkshopOpen || !Workshop.Upgrade(animal)) return false;
            WorkshopSave.Save(Workshop);
            return true;
        }

        public bool EquipAnimal(int animal, int item)
        {
            if (!Hud.WorkshopOpen || !Workshop.Equip(animal, item)) return false;
            WorkshopSave.Save(Workshop);
            return true;
        }

        public bool RemoveAnimalBag(int animal)
        {
            if (!Hud.WorkshopOpen || !Workshop.RemoveBag(animal)) return false;
            WorkshopSave.Save(Workshop);
            return true;
        }

        public bool ClaimAnimalGift(int animal)
        {
            if (!Hud.WorkshopOpen || !Workshop.Claim(animal, System.DateTime.Now)) return false;
            WorkshopSave.Save(Workshop);
            return true;
        }

        public void EnterStage(int stage)
        {
            // Use the same access limit as the stage map, including test access.
            if (stage < 1 || stage > HighestUnlockedStage) return;
            if (stage != StageNumber || Game.Finished || (!HasEnteredStage && WorkshopChangesPending)) LoadStage(stage);
            HasEnteredStage = true;
            Hud.ShowGameplay();
            if (Game.Config.IsTutorial && Game.Phase == GamePhase.Ready)
                Hud.BeginSelectedTutorial();
        }

        public void StartFreshStage(int stage)
        {
            if (stage < 1 || stage > HighestUnlockedStage) return;
            LoadStage(stage);
            EnterStage(stage);
        }

        void LoadStage(int stage)
        {
            StageNumber = Mathf.Clamp(stage, 1, HighestUnlockedStage);
            CreateStage();
            // Restart and NextStage also enter gameplay without going through EnterStage.
            HasEnteredStage = true;
            accumulator = 0; Selected.Clear(); Planning = false;
            ResetPointerInput();
            PlayerPrefs.SetInt(CurrentStageKey, StageNumber);
            PlayerPrefs.Save();
            View.Initialize(Game); Hud.ResetView();
        }

        void OnDestroy() { if (stageConfig != null) Destroy(stageConfig); }

        public void TogglePause() { Game.StartOrTogglePause(); }
        public void FocusTutorialTarget()
        {
            if (!Game.Config.IsTutorial || Game.Finished) return;
            var target = TutorialGuide.Target(Game);
            View.FocusPoint(target);
            View.Feedback(target, true);
        }
        public void ToggleTrainSpeed()
        {
            if (!Game.ToggleTrainSpeed()) return;
            Hud.ShowToast(Game.FastTrainEnabled ? $"기차 {Game.CompletedRouteSpeedMultiplier:0.#}배속 선택 · 목적지로 빠르게 이동합니다" : "기차를 기본 속도로 전환했습니다");
        }
        public void SelectOne(int id)
        {
            if (Game.Finished || id < 0 || id >= Game.Animals.Count) return;
            Selected.Clear(); Selected.Add(id);
            Hud.ShowToast(Game.Animals[id].Definition.displayName + " 선택");
        }
        public void SelectAll()
        {
            if (Game.Finished) return;
            Selected.Clear(); foreach (var animal in Game.Animals) Selected.Add(animal.Id);
            Hud.ShowToast("동물 전체 선택");
        }
        public void ClearSelection() { Selected.Clear(); }
        public void TogglePlanning()
        {
            if (Game.Finished || Game.RouteComplete) return;
            Planning = !Planning; pointerActive = false;
            Hud.ShowToast(Planning ? "금색 경로 끝의 상하좌우 칸을 눌러 청사진을 추가하세요" : "동물을 선택하고 청사진을 누르면 자동 시공합니다");
        }
        public void CancelPlan(bool all)
        {
            Game.CancelPlan(all);
            Hud.ShowToast(all ? "미완성 계획 취소 · 운반 레일은 보존됩니다" : "마지막 미완성 청사진 취소");
        }

        void HandleKeyboard()
        {
            if (Game.Finished) return;
            if (Input.GetKeyDown(KeyCode.Space)) TogglePause();
            if (Input.GetKeyDown(KeyCode.P)) TogglePlanning();
            if (Input.GetKeyDown(KeyCode.F)) View.FocusTrain();
            if (Input.GetKeyDown(KeyCode.A)) SelectAll();
            if (Input.GetKeyDown(KeyCode.Escape)) { if (Planning) Planning = false; else ClearSelection(); }
            if (Planning && Input.GetKeyDown(KeyCode.Backspace)) CancelPlan(false);
            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectOne(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectOne(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectOne(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SelectOne(3);
        }

        bool OverUI(Vector2 screen)
        {
            if (EventSystem.current == null) return false;
            uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, uiHits);
            return uiHits.Count > 0;
        }

        bool OverWorld(Vector2 point) => View.ContainsScreenPoint(point) && !OverUI(point);

        void ResetPointerInput()
        {
            pointerActive = pointerDragged = pointerOnUI = false;
            trackedFinger = pinchFingerA = pinchFingerB = -1;
            pinchActive = pinchBlocked = suppressTouchUntilRelease = false;
            pinchDistance = 0;
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            if (Game != null) Game.Pause();
            ResetPointerInput();
            if (View != null) View.HidePlanCursor();
        }

        bool HandleCameraGesture()
        {
            if (Input.touchCount >= 2)
            {
                if (pointerActive && pointerOnUI) pinchBlocked = true;
                pointerActive = false; trackedFinger = -1;
                suppressTouchUntilRelease = true;
                View.HidePlanCursor();
                // Wait for a fresh two-finger gesture after extra fingers or UI.
                if (Input.touchCount != 2) pinchBlocked = true;
                if (pinchBlocked) { pinchActive = false; return true; }
                Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
                if (a.fingerId > b.fingerId) { Touch swap = a; a = b; b = swap; }
                if (a.phase == TouchPhase.Ended || a.phase == TouchPhase.Canceled ||
                    b.phase == TouchPhase.Ended || b.phase == TouchPhase.Canceled)
                { pinchActive = false; return true; }
                if (!OverWorld(a.position) || !OverWorld(b.position))
                { pinchBlocked = true; pinchActive = false; return true; }
                float distance = Vector2.Distance(a.position, b.position);
                Vector2 midpoint = (a.position + b.position) * 0.5f;
                if (distance < 10f) { pinchActive = false; return true; }
                if (pinchActive && pinchFingerA == a.fingerId && pinchFingerB == b.fingerId)
                    View.ZoomAt(pinchDistance / distance, pinchMidpoint, midpoint);
                pinchActive = true; pinchFingerA = a.fingerId; pinchFingerB = b.fingerId;
                pinchDistance = distance; pinchMidpoint = midpoint;
                return true;
            }
            // A leftover finger must not turn the pinch into a world tap or drag.
            if (suppressTouchUntilRelease)
            {
                pinchActive = false;
                if (Input.touchCount == 0) ResetPointerInput();
                return true;
            }
            if (Input.touchCount == 0)
            {
                float wheel = Input.mouseScrollDelta.y;
                Vector2 mouse = Input.mousePosition;
                if (Mathf.Abs(wheel) > 0.001f && OverWorld(mouse))
                {
                    pointerActive = false;
                    View.HidePlanCursor();
                    View.ZoomAt(Mathf.Exp(-Mathf.Clamp(wheel, -20f, 20f) * 0.15f), mouse, mouse);
                    return true;
                }
            }
            return false;
        }

        void HandlePointer()
        {
            if (Game.Finished) return;
            if (HandleCameraGesture()) return;
            if (Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began) { trackedFinger = t.fingerId; BeginPointer(t.position); }
                if (trackedFinger != t.fingerId) return;
                if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) MovePointer(t.position);
                if (t.phase == TouchPhase.Ended) { EndPointer(t.position); trackedFinger = -1; }
                if (t.phase == TouchPhase.Canceled) { pointerActive = false; trackedFinger = -1; }
                return;
            }
            if (Input.GetMouseButtonDown(0)) BeginPointer(Input.mousePosition);
            if (Input.GetMouseButton(0)) MovePointer(Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) EndPointer(Input.mousePosition);
            if (Planning && OverWorld(Input.mousePosition)) View.ShowPlanCursor(WorldMap.Cell(View.ScreenToWorld(Input.mousePosition)));
            else View.HidePlanCursor();
        }

        void BeginPointer(Vector2 point)
        { pointerActive = true; pointerDragged = false; pointerOnUI = !OverWorld(point); pointerStart = pointerLast = point; }
        void MovePointer(Vector2 point)
        {
            if (!pointerActive || pointerOnUI) return;
            float density = Screen.dpi > 0 ? Mathf.Max(1, Screen.dpi / 160f) : 1;
            if ((point - pointerStart).magnitude > config.dragThreshold * density) pointerDragged = true;
            if (pointerDragged) View.Pan(point - pointerLast);
            if (Planning) View.ShowPlanCursor(WorldMap.Cell(View.ScreenToWorld(point)));
            pointerLast = point;
        }
        void EndPointer(Vector2 point)
        {
            if (!pointerActive) return;
            pointerActive = false;
            if (pointerOnUI || pointerDragged || !OverWorld(point)) return;
            TapWorld(View.ScreenToWorld(point));
        }

        void TapWorld(Vector2 point)
        {
            Vector2Int cell = WorldMap.Cell(point);
            if (Planning)
            {
                bool accepted = Game.Append(cell, out string reason);
                View.Feedback(cell, accepted); Hud.ShowToast(reason); return;
            }
            AnimalAgent closest = null; float nearest = 0.62f;
            foreach (var animal in Game.Animals)
            {
                float distance = Vector2.Distance(animal.Position, point);
                if (distance < nearest) { nearest = distance; closest = animal; }
            }
            if (closest != null) { SelectOne(closest.Id); View.Feedback(closest.Position, true); return; }
            if (Selected.Count == 0) { Hud.ShowToast("동물을 먼저 선택해 주세요"); return; }
            OrderKind command = OrderKind.Move;
            int region = -1; Item kind = Item.None;
            if (Vector2.Distance(Game.TrainPosition, point) < 0.95f) command = OrderKind.Deposit;
            else
            {
                ResourceNode node = Game.Map.NodeAt(cell);
                RailCell rail = Game.RailAt(cell);
                if (node != null) { command = OrderKind.Gather; region = node.region; kind = node.kind; }
                else if (rail != null && !rail.complete) command = OrderKind.Build;
            }
            var ordered = new List<int>(Selected); ordered.Sort();
            var assigned = new HashSet<Vector2Int>();
            int acceptedCount = 0; string failure = "";
            foreach (int id in ordered)
            {
                var animal = Game.Animals[id]; Vector2Int target = cell;
                if (command == OrderKind.Move)
                {
                    if (!Game.Map.Walkable(cell)) { failure = "장애물이 있는 칸으로 이동할 수 없습니다"; continue; }
                    if (!ChooseMoveTarget(animal, cell, assigned, out target)) { failure = "주변에 도달 가능한 이동 자리가 없습니다"; continue; }
                }
                if (Game.GiveOrder(animal, command, target, region, kind, out string reason)) { acceptedCount++; if (command == OrderKind.Move) assigned.Add(target); }
                else failure = reason;
            }
            string label = command == OrderKind.Move ? "이동" : command == OrderKind.Gather ? Labels.ItemName(kind) + " 자동 채집" : command == OrderKind.Build ? "경로 자동 시공" : "소지품 반납 후 대기";
            Hud.ShowToast(acceptedCount > 0 ? $"{acceptedCount}마리 · {label}" + (acceptedCount < ordered.Count ? " / " + failure : "") : failure);
            View.Feedback(point, acceptedCount > 0);
        }

        bool ChooseMoveTarget(AnimalAgent animal, Vector2Int center, HashSet<Vector2Int> assigned, out Vector2Int target)
        {
            for (int radius = 0; radius <= 3; radius++)
                for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (Mathf.Abs(x) + Mathf.Abs(y) != radius) continue;
                        var candidate = center + new Vector2Int(x, y);
                        if (assigned.Contains(candidate) || !Game.Map.Walkable(candidate) || !Game.Map.AccessFree(candidate, animal.Id)) continue;
                        if (GridPathfinder.Find(Game.Map, WorldMap.Cell(animal.Position), candidate) == null) continue;
                        target = candidate; return true;
                    }
            target = default; return false;
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            OnApplicationFocus(false);
        }
    }
}
