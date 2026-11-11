using System;
using System.Collections;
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
        public AdMobBanner Ads { get; private set; }
        public AdMobInterstitial InterstitialAds { get; private set; }
        public AdMobRewarded RewardedAds { get; private set; }
        public Rect ContentSafeArea => Ads != null ? Ads.ContentSafeArea : Screen.safeArea;
        public bool AdvertisingOverlayOpen => (Ads != null && Ads.ExternalUiOpen) ||
            (InterstitialAds != null && InterstitialAds.IsShowing) ||
            (RewardedAds != null && RewardedAds.IsShowing);
        public WorkshopProgress Workshop { get; private set; }
        public AudioPreferences AudioSettings { get; private set; }
        public StageReward LastStageReward { get; private set; } = StageReward.None;
        StageAdBonus stageAdBonus;
        public bool StageAdBonusOffered => recordedResult && Game.Finished && stageAdBonus != null &&
            RewardedAds != null && RewardedAds.EnabledHere;
        public bool StageAdBonusClaimed => stageAdBonus != null && stageAdBonus.Claimed;
        public StageReward StageAdBonusAmount => stageAdBonus != null ? stageAdBonus.Preview(Workshop) : StageReward.None;
        public RunRecordUpdate LastRecordUpdate { get; private set; }
        public bool LastCompletedCampaign { get; private set; }
        public bool LastCompletedChapter { get; private set; }
        public StageRecord StageRecord(int stage) => campaign.Record(stage);
        public AnimalDefinition BaseAnimal(int animal) => config.animals[animal];
        public float BaseCraftSeconds { get; private set; }
        public int BaseRailStockTarget { get; private set; }
        public float BaseSupplyDistance { get; private set; }
        public float BaseAnimalSpeed(int animal) => animal >= 0 && animal < config.animals.Length ? config.animals[animal].speed : 0f;
        public bool WorkshopChangesPending => Workshop.revision != appliedWorkshopRevision;
        public bool HasEnteredStage { get; private set; }
        public float CountdownElapsed { get; private set; } = -1f;
        public bool CountingDown => CountdownElapsed >= 0;
        public bool CanUseGameplayControls => Game.CanAcceptPlayerCommands && !CountingDown && !ScreenTransitionActive &&
            !AdvertisingOverlayOpen;
        public bool ScreenTransitionActive => screenTransitionActive || Time.frameCount <= transitionFinishedFrame;
        bool screenTransitionActive;
        int transitionFinishedFrame = -1;
        bool stageEntryPending, countdownForTutorial;
        bool applicationFocused = true, applicationPaused;
        DepartureAudio departureAudio;
        GameAudio gameAudio;
        JourneySoundscape soundscape;
        public readonly HashSet<int> Selected = new HashSet<int>();
        public bool Planning { get; private set; }
        public bool RailPlanningBlocked => !Game.CanEditRailPlan || (View != null && View.IsWholeMapVisible);
        public const string ZoomToPlanMessage = "전체 지도 보기에서는 레일을 계획할 수 없습니다. 지도를 확대해 주세요.";
        public string RailPlanningBlockReason => Game.Phase == GamePhase.Paused ?
            "일시정지 중에는 레일 계획을 바꿀 수 없습니다. 재개 후 계획해 주세요." : Game.Finished ? "게임이 종료되었습니다" : ZoomToPlanMessage;
        public int StageNumber { get; private set; }
        CampaignProgress campaign;
        public int ClearedStages => campaign.ClearedCount;
        public bool CampaignComplete => ClearedStages == StageCatalog.Count;
        public bool IsStageCleared(int stage) => campaign.IsCleared(stage);
        public bool IsChapterComplete(int stage) => campaign.ChapterComplete(stage);
        public int GrowthReplayStage => Mathf.Max(1, campaign.HighestClearedStageWithin(HighestUnlockedStage));
        public bool SupportsGrowthReplay(int stage) => campaign.SupportsGrowthReplay(stage, HighestUnlockedStage);
        public StageReward PreviewStageReward(int stage) => Workshop.PreviewStageClear(stage, SupportsGrowthReplay(stage));
        public int GrowthClearsNeeded(int goal) => Workshop.ClearsForGrowthGoal(goal, GrowthReplayStage,
            SupportsGrowthReplay(GrowthReplayStage));
        public int HighestUnlockedStage => campaign.NextUnclearedStage;
        public bool HasNextStage => StageNumber < StageCatalog.Count;
        const string CurrentStageKey = "RailwayAnimals.Campaign.v1.Current";
        GameConfig stageConfig;
        int appliedWorkshopRevision;
        bool recordedResult;
        enum WorldTapKind { Ground, Animal, Resource, Blueprint, Train, Incident, Plan }
        struct WorldTapTarget
        {
            public WorldTapKind kind;
            public Vector2Int cell;
            public int animalId;
            public ResourceNode resource;
            public RailCell rail;
            public JourneyIncident incident;
        }
        bool pointerActive, pointerDragged, pointerOnUI, pointerIsTouch;
        Vector2 pointerStart, pointerLast;
        WorldTapTarget pressedTarget;
        float pointerDragThreshold;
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
            campaign = CampaignSave.Load();
            StageNumber = Mathf.Clamp(PlayerPrefs.GetInt(CurrentStageKey, campaign.NextUnclearedStage), 1, HighestUnlockedStage);
            Workshop = WorkshopSave.Load();
            AudioSettings = new AudioPreferences();
            CreateStage();
            View = new GameObject("World Presentation").AddComponent<WorldView>(); View.transform.SetParent(transform, false); View.Initialize(Game);
            departureAudio = new DepartureAudio(gameObject, View.WorldCamera);
            gameAudio = new GameAudio(gameObject);
            gameAudio.Reset(Game);
            soundscape = new JourneySoundscape(gameObject);
            ApplyAudioLevels();
            Hud = new GameObject("Game HUD", typeof(RectTransform)).AddComponent<GameHud>(); Hud.transform.SetParent(transform, false); Hud.Initialize(this);
            Ads = new GameObject("AdMob banner").AddComponent<AdMobBanner>();
            Ads.transform.SetParent(transform, false); Ads.Initialize(this);
            InterstitialAds = new GameObject("AdMob round-end interstitial").AddComponent<AdMobInterstitial>();
            InterstitialAds.transform.SetParent(transform, false); InterstitialAds.Initialize(this);
            RewardedAds = new GameObject("AdMob optional stage reward").AddComponent<AdMobRewarded>();
            RewardedAds.transform.SetParent(transform, false); RewardedAds.Initialize(this);
        }

        void Update()
        {
            Ads.Tick();
            InterstitialAds.Tick();
            RewardedAds.Tick();
            if (AdvertisingOverlayOpen) { Hud.Render(); return; }
            var musicScreen = Hud.TitleScreenOpen ? JourneyMusicScreen.Title :
                Hud.WorkshopOpen ? JourneyMusicScreen.Workshop :
                Hud.StageSelectionOpen ? JourneyMusicScreen.StageSelection :
                Game.Finished ? JourneyMusicScreen.Result : JourneyMusicScreen.Gameplay;
            soundscape.Update(AudioSettings, applicationFocused && !applicationPaused,
                musicScreen, Game.Phase != GamePhase.Running,
                Game.Phase == GamePhase.Running && !CountingDown && !Game.TrainStopped && !ScreenTransitionActive,
                ScreenTransitionActive, CountingDown ? 0 : Game.Pacing.Intensity);
            // No world ticks, countdown beats, Back shortcuts or gameplay input
            // can pass through a transition, including its final release frame.
            if (ScreenTransitionActive) { Hud.Render(); return; }
            if (!Game.CanEditRailPlan && Planning) ClosePlanning();
            if (Hud.MenuOpen)
            {
                // Route Back once before changing screens. Newly shown views must
                // not handle the same Escape/Android Back again in their Update.
                if (applicationFocused && !applicationPaused && Input.GetKeyDown(KeyCode.Escape))
                    Hud.HandleMenuBack();
                Hud.Render();
                return;
            }
            // A focus loss can pause the simulation while a loading overlay or
            // another screen prevents showing the menu. Reconcile it before any
            // gameplay/shortcut input on the first available gameplay frame.
            if (ShowPausedGameplayMenu()) return;
            if (!applicationFocused || applicationPaused) { Hud.Render(); return; }
            if (Hud.AudioSettingsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) Hud.CloseSoundSettings();
                Hud.Render(); return;
            }
            if (Hud.GameplayMenuOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) DismissGameplayMenu();
                else if (Input.GetKeyDown(KeyCode.Space)) ContinueGameplayFromMenu();
                Hud.Render();
                return;
            }
            if (CountingDown)
            {
                // Presentation time only: no simulation ticks or gameplay input
                // until 3, 2, 1 and the short START beat have finished.
                CountdownElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                if (CountdownElapsed < 3.6f) departureAudio.PlayBeat(Mathf.FloorToInt(CountdownElapsed));
                if (CountdownElapsed >= 3.6f)
                {
                    CountdownElapsed = -1f;
                    ResetPointerInput();
                    if (countdownForTutorial) Hud.BeginSelectedTutorial();
                    else if (Game.Phase == GamePhase.Ready) Game.StartOrTogglePause();
                }
                View.ClampCamera(); View.Render(Selected, Planning, Mathf.Clamp01(accumulator / Step), Step);
                Hud.Render();
                return;
            }
            HandleKeyboard();
            if (Hud.GameplayMenuOpen || CountingDown) { Hud.Render(); return; }
            HandlePointer();
            if (CountingDown) { Hud.Render(); return; }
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
            bool resultJustRecorded = RecordStageResult();
            gameAudio.Observe(Game);
            float interpolation = Game.Finished ? 1f : Mathf.Clamp01(accumulator / Step);
            View.ClampCamera(); View.Render(Selected, Planning, interpolation, Step); Hud.Render();
            // Count this run once after saving rewards/progress. The ad controller applies
            // its persisted 2-5 round interval; late loads never open an ad during play.
            if (resultJustRecorded) InterstitialAds.OnRoundCompleted();
        }

        public void Restart()
        {
            StartFreshStage(StageNumber);
        }

        void CreateStage()
        {
            departureAudio?.Stop();
            if (stageConfig != null) Destroy(stageConfig);
            stageConfig = StageCatalog.Create(config, StageNumber);
            BaseCraftSeconds = stageConfig.craftSeconds;
            BaseRailStockTarget = stageConfig.railStockTarget;
            BaseSupplyDistance = stageConfig.interactionDistance;
            Workshop.ApplyTo(stageConfig);
            appliedWorkshopRevision = Workshop.revision;
            Game = new RailwaySimulation(stageConfig);
            gameAudio?.Reset(Game);
            HasEnteredStage = false;
            CountdownElapsed = -1f;
            stageEntryPending = true;
            recordedResult = false;
            LastStageReward = StageReward.None;
            stageAdBonus = null;
            LastRecordUpdate = default;
            LastCompletedCampaign = LastCompletedChapter = false;
        }

        bool RecordStageResult()
        {
            if (recordedResult || Game == null || !Game.Finished) return false;
            recordedResult = true;
            bool won = Game.Phase == GamePhase.Won;
            LastStageReward = won ? Workshop.AwardStageClear(StageNumber, SupportsGrowthReplay(StageNumber)) :
                Workshop.AwardStageFailure(StageNumber, Game.NewRailsBuilt);
            WorkshopSave.Save(Workshop);
            stageAdBonus = new StageAdBonus(LastStageReward);
            if (!won) return true;
            bool wasComplete = CampaignComplete, chapterComplete = campaign.ChapterComplete(StageNumber);
            LastRecordUpdate = campaign.RecordRun(StageNumber, Game.StopRemaining, Game.Config.stopAllowance,
                Game.NewRailsBuilt, Game.CollisionCount);
            LastCompletedCampaign = !wasComplete && CampaignComplete;
            LastCompletedChapter = !chapterComplete && campaign.ChapterComplete(StageNumber);
            PlayerPrefs.SetInt(CurrentStageKey, Mathf.Min(StageNumber + 1, StageCatalog.Count));
            CampaignSave.Save(campaign);
            return true;
        }

        public void WatchStageBonusAd()
        {
            if (!StageAdBonusOffered || StageAdBonusClaimed || AdvertisingOverlayOpen || ScreenTransitionActive ||
                !applicationFocused || applicationPaused || Hud.MenuOpen || Hud.AudioSettingsOpen || Hud.GameplayMenuOpen) return;
            var quote = StageAdBonusAmount;
            if (quote.Coins + quote.Wood + quote.Ore == 0) return;
            if (!RewardedAds.Ready) { RewardedAds.RetryLoad(); return; }
            // Capture the original offer, not the mutable current-stage reward.
            var offer = stageAdBonus;
            RewardedAds.TryShow(() =>
            {
                if (this == null || !offer.TryClaim(Workshop)) return;
                WorkshopSave.Save(Workshop);
                if (stageAdBonus == offer) Hud.Render();
            });
        }

        public void NextStage()
        {
            if (ScreenTransitionActive || Game.Phase != GamePhase.Won || !HasNextStage) return;
            RecordStageResult();
            StartFreshStage(StageNumber + 1);
        }

        public void BrowseStage(int direction)
        {
            if (ScreenTransitionActive || Game.Phase != GamePhase.Ready) return;
            StartFreshStage(Mathf.Clamp(StageNumber + direction, 1, HighestUnlockedStage));
        }

        public void ShowStageSelection()
        {
            if (ScreenTransitionActive || Hud.StageSelectionOpen) return;
            BeginScreenTransition("여행 지도로 가는 중", new Action[] { Hud.ShowStageSelection });
        }

        public void PlanGrowthReplay(int goal)
        {
            if (ScreenTransitionActive || !Hud.WorkshopOpen) return;
            // Finish any outstanding payout before selecting a new reward goal.
            RecordStageResult();
            if (!Workshop.SelectGrowthGoal(goal)) return;
            WorkshopSave.Save(Workshop);
            int stage = GrowthReplayStage;
            BeginScreenTransition("재료를 모을 역으로 가는 중", new Action[] { () => Hud.ShowStageSelection(stage) });
        }

        public void ShowWorkshop()
        {
            if (ScreenTransitionActive || Hud.WorkshopOpen) return;
            BeginScreenTransition("정비소로 가는 중", new Action[] { Hud.ShowWorkshop });
        }

        public void ShowGameplayMenu()
        {
            if (ScreenTransitionActive || CountingDown || Game.Finished || Hud.MenuOpen) return;
            departureAudio.Stop();
            gameAudio.StopWorld();
            PauseSimulation();
            ResetPointerInput();
            View.HidePlanCursor();
            Hud.ShowGameplayMenu();
        }

        bool ShowPausedGameplayMenu()
        {
            if (Game == null || Hud == null || Game.Phase != GamePhase.Paused ||
                ScreenTransitionActive || CountingDown || Hud.MenuOpen || Hud.GameplayMenuOpen) return false;
            Hud.ShowGameplayMenu();
            return true;
        }

        public void ContinueGameplayFromMenu()
        {
            if (ScreenTransitionActive || !Hud.GameplayMenuOpen || Hud.MenuOpen || CountingDown || Game.Finished) return;
            Hud.CloseGameplayMenu();
            ResetPointerInput();
            if (Game.Phase == GamePhase.Ready) BeginCountdown(false);
            else if (Game.Phase == GamePhase.Paused) Game.StartOrTogglePause();
            Hud.Render();
        }

        public void DismissGameplayMenu()
        {
            if (ScreenTransitionActive || !Hud.GameplayMenuOpen) return;
            // Closing a paused menu resumes play. During tutorial preparation,
            // closing it returns to editing; only the explicit Start action departs.
            if (Game.Phase == GamePhase.Paused) ContinueGameplayFromMenu();
            else
            {
                Hud.CloseGameplayMenu();
                ResetPointerInput();
                Hud.Render();
            }
        }

        public bool UpgradeAnimal(int animal)
        {
            if (ScreenTransitionActive) return false;
            if (!Hud.WorkshopOpen || !Workshop.Upgrade(animal)) { gameAudio.Play(GameSound.Reject); return false; }
            WorkshopSave.Save(Workshop);
            gameAudio.Play(GameSound.Upgrade);
            return true;
        }

        public bool UpgradeTrain(TrainUpgrade upgrade)
        {
            if (ScreenTransitionActive) return false;
            if (!Hud.WorkshopOpen || !Workshop.UpgradeTrain(upgrade)) { gameAudio.Play(GameSound.Reject); return false; }
            WorkshopSave.Save(Workshop);
            gameAudio.Play(GameSound.Upgrade);
            return true;
        }

        public bool EquipAnimal(int animal, int item)
        {
            if (ScreenTransitionActive) return false;
            if (!Hud.WorkshopOpen || !Workshop.Equip(animal, item)) { gameAudio.Play(GameSound.Reject); return false; }
            WorkshopSave.Save(Workshop);
            gameAudio.Play(GameSound.Confirm);
            return true;
        }

        public bool RemoveAnimalBag(int animal) => RemoveAnimalEquipment(animal, EquipmentSlot.Bag);

        public bool RemoveAnimalEquipment(int animal, EquipmentSlot slot)
        {
            if (ScreenTransitionActive) return false;
            if (!Hud.WorkshopOpen || !Workshop.RemoveEquipment(animal, slot)) { gameAudio.Play(GameSound.Reject); return false; }
            WorkshopSave.Save(Workshop);
            gameAudio.Play(GameSound.Undo);
            return true;
        }

        public bool ClaimAnimalGift(int animal)
        {
            if (ScreenTransitionActive) return false;
            if (!Hud.WorkshopOpen || !Workshop.Claim(animal, System.DateTime.Now)) { gameAudio.Play(GameSound.Reject); return false; }
            WorkshopSave.Save(Workshop);
            gameAudio.Play(GameSound.Gift);
            return true;
        }

        public void EnterStage(int stage)
        {
            // The stage map and every entry point use the same saved progression.
            if (ScreenTransitionActive || stage < 1 || stage > HighestUnlockedStage) return;
            if (stage != StageNumber || Game.Finished || (!HasEnteredStage && WorkshopChangesPending))
            {
                StartFreshStage(stage);
                return;
            }
            BeginScreenTransition($"{stage}단계로 가는 중", new Action[] {
                () => { HasEnteredStage = true; Hud.ShowGameplay(); }
            }, true);
        }

        public void StartFreshStage(int stage)
        {
            if (ScreenTransitionActive || stage < 1 || stage > HighestUnlockedStage) return;
            // Yield between actual preparation stages so the overlay is visible
            // before the synchronous simulation/world construction starts.
            BeginScreenTransition($"{stage}단계로 가는 중", new Action[] {
                () => PrepareStage(stage),
                () => View.Initialize(Game),
                () => { Hud.ResetView(); Hud.ShowGameplay(); View.Render(Selected, Planning, 0, Step); }
            }, true);
        }

        void PrepareStage(int stage)
        {
            // Settle a finished run before changing its stage number or clearing it.
            // Restarting an unfinished run does not qualify as a failure reward.
            RecordStageResult();
            StageNumber = Mathf.Clamp(stage, 1, HighestUnlockedStage);
            CreateStage();
            HasEnteredStage = true;
            accumulator = 0; Selected.Clear(); Planning = false;
            ResetPointerInput();
            PlayerPrefs.SetInt(CurrentStageKey, StageNumber);
            PlayerPrefs.Save();
        }

        void BeginScreenTransition(string destination, Action[] preparation, bool enterStage = false)
        {
            if (ScreenTransitionActive) return;
            screenTransitionActive = true;
            departureAudio.Stop();
            gameAudio.StopWorld();
            RecordStageResult();
            PauseSimulation();
            ResetPointerInput();
            View.HidePlanCursor();
            Hud.BeginLoading(destination);
            StartCoroutine(PrepareScreen(preparation, enterStage));
        }

        IEnumerator PrepareScreen(Action[] preparation, bool enterStage)
        {
            bool prepared = false;
            try
            {
                // Keep the source screen visible throughout the fade-in. Wait
                // for a fully covered frame before hiding it or preparing data.
                while (!Hud.LoadingCoverComplete || !applicationFocused || applicationPaused || AdvertisingOverlayOpen) yield return null;
                yield return null;
                for (int i = 0; i < preparation.Length; i++)
                {
                    while (!applicationFocused || applicationPaused || AdvertisingOverlayOpen) yield return null;
                    preparation[i]();
                    Hud.SetLoadingProgress((i + 1f) / preparation.Length);
                    yield return null;
                }
                while (!Hud.LoadingReadyToReveal || !applicationFocused || applicationPaused || AdvertisingOverlayOpen) yield return null;
                Hud.RevealAfterLoading();
                while (!Hud.LoadingRevealComplete || AdvertisingOverlayOpen) yield return null;
                // Keep the now-transparent raycast blocker until every held input
                // has been released. The next screen only accepts a fresh action.
                while (!applicationFocused || applicationPaused || AdvertisingOverlayOpen || Input.touchCount > 0 || Input.anyKey)
                    yield return null;
                prepared = true;
            }
            finally
            {
                // Also release the input gate if a preparation callback throws.
                if (Hud != null) Hud.EndLoading();
                ResetPointerInput();
                transitionFinishedFrame = Time.frameCount;
                screenTransitionActive = false;
            }
            if (prepared && enterStage) BeginStageEntry();
        }

        void BeginStageEntry()
        {
            if (!stageEntryPending) return;
            stageEntryPending = false;
            BeginCountdown(Game.Config.IsTutorial);
        }

        void BeginCountdown(bool tutorialPreparation)
        {
            if (CountingDown || Game.Phase != GamePhase.Ready) return;
            countdownForTutorial = tutorialPreparation;
            gameAudio.Stop();
            CountdownElapsed = 0;
            ResetPointerInput();
            View.HidePlanCursor();
            Hud.Render();
            if (applicationFocused && !applicationPaused) departureAudio.Begin();
        }

        void OnDestroy()
        {
            soundscape?.Dispose();
            departureAudio?.Dispose();
            gameAudio?.Dispose();
            if (stageConfig != null) Destroy(stageConfig);
        }

        public void TogglePause()
        {
            if (ScreenTransitionActive || CountingDown || Game.Finished || Hud.MenuOpen) return;
            if (Hud.GameplayMenuOpen) { ContinueGameplayFromMenu(); return; }
            if (Game.Phase == GamePhase.Ready) BeginCountdown(false);
            else if (Game.Phase == GamePhase.Running) ShowGameplayMenu();
            else
            {
                Game.StartOrTogglePause();
                ResetPointerInput();
                Hud.Render();
            }
        }

        void ClosePlanning()
        {
            Planning = false;
            ResetPointerInput();
            if (View != null) View.HidePlanCursor();
        }

        void PauseSimulation()
        {
            Game.Pause();
            if (!Game.CanEditRailPlan) ClosePlanning();
        }
        public void PlayUiClick()
        {
            if (!AdvertisingOverlayOpen && (!CountingDown || Hud.MenuOpen)) gameAudio.Click();
        }

        public void SetAudioLevel(SoundChannel channel, float level)
        { AudioSettings.Set(channel, level); ApplyAudioLevels(); }

        public void ToggleAudioMute()
        { AudioSettings.ToggleMute(); ApplyAudioLevels(); }

        void ApplyAudioLevels()
        {
            float effects = AudioSettings.Audible(SoundChannel.Effects);
            gameAudio?.SetVolume(effects); departureAudio?.SetVolume(effects);
            soundscape?.ApplyMute(AudioSettings.Muted);
        }
        public void FocusTutorialTarget()
        {
            if (!CanUseGameplayControls || !Game.Config.IsTutorial) return;
            var target = TutorialGuide.Target(Game);
            View.FocusPoint(target);
        }
        public void FocusTrain()
        {
            if (!CanUseGameplayControls) return;
            View.FocusTrain();
        }
        public void FocusIncident()
        {
            if (!CanUseGameplayControls || Game.Incidents.Current == null) return;
            View.FocusPoint(Game.Incidents.Current.Target(Game));
        }
        public AnimalAgent SelectedIncidentResponder()
        {
            var incident = Game.Incidents.Current;
            if (incident == null) return null;
            AnimalAgent chosen = null;
            float nearest = float.PositiveInfinity;
            // Single-card selection is the normal touch flow. For a keyboard group,
            // send only its nearest available member, with stable crew-order ties.
            foreach (var animal in Game.Animals)
            {
                if (!Selected.Contains(animal.Id) || animal.IsStunned) continue;
                float distance = (animal.Position - incident.Target(Game)).sqrMagnitude;
                if (distance >= nearest) continue;
                chosen = animal; nearest = distance;
            }
            return chosen;
        }
        public void RespondToIncident()
        {
            if (!CanUseGameplayControls || Game.Incidents.Current == null) return;
            var animal = SelectedIncidentResponder();
            if (animal == null)
            {
                Hud.ShowToast("아래에서 회복 중이지 않은 동물을 선택한 뒤 보내 주세요");
                gameAudio.Play(GameSound.Reject);
                return;
            }
            bool accepted = Game.RespondToIncident(animal, out string reason);
            if (accepted) ClosePlanning();
            Hud.ShowToast(reason);
            gameAudio.Play(accepted ? GameSound.Confirm : GameSound.Reject);
        }
        public void ToggleTrainSpeed()
        {
            if (!CanUseGameplayControls || !Game.ToggleTrainSpeed()) return;
            Hud.ShowToast(Game.FastTrainEnabled ? $"기차 {Game.CompletedRouteSpeedMultiplier:0.#}배속 선택 · 목적지로 빠르게 이동합니다" : "기차를 기본 속도로 전환했습니다");
        }
        public void SelectOne(int id)
        {
            if (!CanUseGameplayControls || id < 0 || id >= Game.Animals.Count) return;
            Selected.Clear(); Selected.Add(id);
            gameAudio.Play(GameSound.Select);
            Hud.ShowToast(Game.Animals[id].Definition.displayName + " 선택");
        }
        public void SelectAll()
        {
            if (!CanUseGameplayControls) return;
            Selected.Clear(); foreach (var animal in Game.Animals) Selected.Add(animal.Id);
            gameAudio.Play(GameSound.Select);
            Hud.ShowToast("동물 전체 선택");
        }
        public void ClearSelection()
        {
            if (!CanUseGameplayControls) return;
            if (Selected.Count > 0) gameAudio.Play(GameSound.Undo);
            Selected.Clear();
        }
        public void TogglePlanning()
        {
            if (ScreenTransitionActive || CountingDown || Game.Finished || Game.RouteComplete) return;
            if (!Planning && RailPlanningBlocked) { Hud.ShowToast(RailPlanningBlockReason); gameAudio.Play(GameSound.Reject); return; }
            Planning = !Planning; pointerActive = false;
            View.HidePlanCursor();
            if (Planning && Game.Config.IsTutorial && TutorialGuide.Step(Game) == TutorialStep.Plan)
                FocusTutorialTarget();
            gameAudio.Play(GameSound.Confirm);
            Hud.ShowToast(Planning ? "금색 경로 끝의 상하좌우 칸을 눌러 청사진을 추가하세요" : "동물을 선택하고 청사진을 누르면 자동 시공합니다");
        }
        public void CancelPlan(bool all)
        {
            if (ScreenTransitionActive || CountingDown) return;
            if (!Game.CanEditRailPlan) { Hud.ShowToast(RailPlanningBlockReason); gameAudio.Play(GameSound.Reject); return; }
            int previous = Game.PendingCount;
            Game.CancelPlan(all);
            int canceled = previous - Game.PendingCount;
            if (canceled == 0)
            {
                gameAudio.Play(GameSound.Reject);
                Hud.ShowToast("취소할 미완성 청사진이 없습니다");
                return;
            }
            pointerActive = false;
            View.HidePlanCursor();
            gameAudio.Play(GameSound.Undo);
            Hud.ShowToast(all ? $"미완성 청사진 {canceled}칸 취소 · 운반 레일은 보존됩니다" : "마지막 미완성 청사진 1칸 취소");
        }

        void HandleKeyboard()
        {
            if (Game.Finished) return;
            if (Input.GetKeyDown(KeyCode.Space)) { TogglePause(); return; }
            if (!CanUseGameplayControls) return;
            if (Input.GetKeyDown(KeyCode.P)) TogglePlanning();
            if (Input.GetKeyDown(KeyCode.F)) FocusTrain();
            if (Input.GetKeyDown(KeyCode.A)) SelectAll();
            if (Input.GetKeyDown(KeyCode.Escape)) { if (Planning) TogglePlanning(); else ClearSelection(); }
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
            pointerActive = pointerDragged = pointerOnUI = pointerIsTouch = false;
            pressedTarget = default;
            trackedFinger = pinchFingerA = pinchFingerB = -1;
            pinchActive = pinchBlocked = suppressTouchUntilRelease = false;
            pinchDistance = 0;
        }

        void OnApplicationFocus(bool focused)
        {
            applicationFocused = focused;
            if (focused) return;
            SuspendGameplay();
        }

        public void SuspendForAdvertising()
        {
            // Some native ad/consent overlays don't send Unity a focus-loss event.
            // Reuse the background-pause path and leave resuming to the player.
            SuspendGameplay();
        }

        void SuspendGameplay()
        {
            soundscape?.Suspend();
            departureAudio?.Stop();
            gameAudio?.Stop();
            if (Game != null) PauseSimulation();
            if (CountingDown) CountdownElapsed = 0;
            ResetPointerInput();
            if (View != null) View.HidePlanCursor();
            // Pause state alone does not display the overlay. Both focus loss
            // and mobile backgrounding must expose the same resume/menu path.
            ShowPausedGameplayMenu();
        }

        // Match the portrait UI scale even on devices that report missing or
        // incorrect DPI. Mouse drag sensitivity retains its existing setting.
        float TouchScale => Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 360f);

        void HandleTouchPointer()
        {
            int activeCount = 0;
            bool allBegan = true;
            Touch a = default, b = default;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) continue;
                if (activeCount == 0) a = touch;
                else if (activeCount == 1) b = touch;
                activeCount++;
                allBegan &= touch.phase == TouchPhase.Began;
            }
            // Ended contacts remain in Input.touchCount for their release frame.
            // Fresh taps need no intervening frame with touchCount == 0.
            if (suppressTouchUntilRelease && (activeCount == 0 || allBegan)) ResetPointerInput();
            if (activeCount >= 2)
            {
                if (pointerActive && pointerOnUI) pinchBlocked = true;
                pointerActive = false; trackedFinger = -1;
                suppressTouchUntilRelease = true;
                View.HidePlanCursor();
                // Wait for a fresh two-finger gesture after extra fingers or UI.
                if (activeCount != 2) pinchBlocked = true;
                if (pinchBlocked) { pinchActive = false; return; }
                if (a.fingerId > b.fingerId) { Touch swap = a; a = b; b = swap; }
                if (!OverWorld(a.position) || !OverWorld(b.position))
                { pinchBlocked = true; pinchActive = false; return; }
                float distance = Vector2.Distance(a.position, b.position);
                Vector2 midpoint = (a.position + b.position) * 0.5f;
                if (distance < 10f) { pinchActive = false; return; }
                if (pinchActive && pinchFingerA == a.fingerId && pinchFingerB == b.fingerId)
                    View.ZoomAt(pinchDistance / distance, pinchMidpoint, midpoint);
                pinchActive = true; pinchFingerA = a.fingerId; pinchFingerB = b.fingerId;
                pinchDistance = distance; pinchMidpoint = midpoint;
                return;
            }
            // A leftover finger must not turn the pinch into a world tap or drag.
            if (suppressTouchUntilRelease) { pinchActive = false; return; }

            // Finish the tracked contact before accepting another Began in the
            // same frame, regardless of the order returned by GetTouch.
            bool trackedFound = false;
            for (int i = 0; i < Input.touchCount && trackedFinger >= 0; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId != trackedFinger || touch.phase == TouchPhase.Began) continue;
                trackedFound = true;
                if (touch.phase == TouchPhase.Ended) { EndPointer(touch.position); trackedFinger = -1; }
                else if (touch.phase == TouchPhase.Canceled)
                { pointerActive = false; trackedFinger = -1; View.HidePlanCursor(); }
                else MovePointer(touch.position);
                break;
            }
            if (!trackedFound) { pointerActive = false; trackedFinger = -1; }
            if (activeCount == 1 && a.phase == TouchPhase.Began)
            {
                trackedFinger = a.fingerId;
                BeginPointer(a.position, true);
            }
            if (activeCount == 0) { ResetPointerInput(); View.HidePlanCursor(); }
        }

        void HandlePointer()
        {
            if (!CanUseGameplayControls)
            {
                // Discard gestures while paused; resuming must not replay their
                // accumulated drag, pinch, or pending click as a new command.
                ResetPointerInput();
                View.HidePlanCursor();
                return;
            }
            if (Input.touchCount > 0 || trackedFinger >= 0 || suppressTouchUntilRelease)
            {
                HandleTouchPointer();
                return;
            }
            float wheel = Input.mouseScrollDelta.y;
            Vector2 mouse = Input.mousePosition;
            if (Mathf.Abs(wheel) > 0.001f && OverWorld(mouse))
            {
                pointerActive = false;
                View.HidePlanCursor();
                View.ZoomAt(Mathf.Exp(-Mathf.Clamp(wheel, -20f, 20f) * 0.15f), mouse, mouse);
                return;
            }
            if (Input.GetMouseButtonDown(0)) BeginPointer(Input.mousePosition, false);
            if (Input.GetMouseButton(0)) MovePointer(Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) EndPointer(Input.mousePosition);
            if (Planning && OverWorld(Input.mousePosition)) View.ShowPlanCursor(WorldMap.Cell(View.ScreenToWorld(Input.mousePosition)));
            else View.HidePlanCursor();
        }

        void BeginPointer(Vector2 point, bool touch)
        {
            pointerActive = true; pointerDragged = false; pointerOnUI = !OverWorld(point);
            pointerIsTouch = touch; pointerStart = pointerLast = point;
            float mouseDensity = Screen.dpi > 0 ? Mathf.Max(1, Screen.dpi / 160f) : 1f;
            pointerDragThreshold = touch ? Mathf.Max(18f, config.dragThreshold) * TouchScale : config.dragThreshold * mouseDensity;
            // Resolve against what was displayed at finger-down. Moving animals,
            // lifting jitter and viewport changes must not replace that target.
            pressedTarget = pointerOnUI ? default : ResolveWorldTap(point, touch);
        }
        void MovePointer(Vector2 point)
        {
            if (!pointerActive || pointerOnUI) return;
            if ((point - pointerStart).sqrMagnitude > pointerDragThreshold * pointerDragThreshold) pointerDragged = true;
            if (pointerDragged) View.Pan(point - pointerLast);
            if (Planning) View.ShowPlanCursor(pointerIsTouch && !pointerDragged ? pressedTarget.cell : WorldMap.Cell(View.ScreenToWorld(point)));
            pointerLast = point;
        }
        void EndPointer(Vector2 point)
        {
            if (!pointerActive) return;
            // A short swipe can report its final movement only on Ended.
            MovePointer(point);
            pointerActive = false;
            if (pointerOnUI || pointerDragged || !OverWorld(point)) return;
            TapWorld(pointerIsTouch ? pressedTarget : ResolveWorldTap(point, false));
        }

        WorldTapTarget ResolveWorldTap(Vector2 screen, bool touch)
        {
            Vector2 point = View.ScreenToWorld(screen);
            var target = new WorldTapTarget { cell = WorldMap.Cell(point) };
            if (Planning) { target.kind = WorldTapKind.Plan; return target; }
            float padding = touch ? Mathf.Min(0.25f, View.ScreenDistanceToWorld(8f * TouchScale)) : 0f;
            if (View.ContainsIncident(point, padding))
            { target.kind = WorldTapKind.Incident; target.incident = Game.Incidents.Current; return target; }
            int animalId = View.PickAnimal(point, 0f);
            if (animalId >= 0) { target.kind = WorldTapKind.Animal; target.animalId = animalId; return target; }
            target.resource = Game.Map.NodeAt(target.cell);
            target.rail = Game.RailAt(target.cell);
            if (target.resource != null) { target.kind = WorldTapKind.Resource; return target; }
            if (target.rail != null && !target.rail.complete) { target.kind = WorldTapKind.Blueprint; return target; }
            if (View.ContainsTrain(point, padding)) { target.kind = WorldTapKind.Train; return target; }
            // Exact work cells win over enlarged animal targets. Padding is only
            // a fallback, capped at a quarter-cell so it cannot reach far away.
            if (!touch) return target;
            animalId = View.PickAnimal(point, padding);
            if (animalId >= 0) { target.kind = WorldTapKind.Animal; target.animalId = animalId; return target; }
            if (!Game.Map.Walkable(target.cell) || target.rail != null) return target;
            float nearest = float.PositiveInfinity;
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    Vector2Int cell = WorldMap.Cell(point) + new Vector2Int(x, y);
                    ResourceNode node = Game.Map.NodeAt(cell);
                    RailCell rail = Game.RailAt(cell);
                    if (node == null && (rail == null || rail.complete)) continue;
                    Vector2 delta = point - (Vector2)cell;
                    Vector2 edge = new Vector2(Mathf.Max(0, Mathf.Abs(delta.x) - 0.5f), Mathf.Max(0, Mathf.Abs(delta.y) - 0.5f));
                    if (edge.sqrMagnitude > padding * padding || delta.sqrMagnitude >= nearest) continue;
                    nearest = delta.sqrMagnitude;
                    target.cell = cell; target.resource = node; target.rail = rail;
                    target.kind = node != null ? WorldTapKind.Resource : WorldTapKind.Blueprint;
                }
            return target;
        }

        void TapWorld(WorldTapTarget target)
        {
            if (!CanUseGameplayControls) return;
            if ((target.kind == WorldTapKind.Plan) != Planning) return;
            Vector2Int cell = target.cell;
            if (Planning)
            {
                // Keep the mode and existing blueprints, but never append rails
                // from a tap in the overview, including an already active plan.
                if (RailPlanningBlocked) { View.HidePlanCursor(); Hud.ShowToast(RailPlanningBlockReason); gameAudio.Play(GameSound.Reject); return; }
                bool accepted = Game.Append(cell, out string reason);
                gameAudio.Play(accepted ? GameSound.Plan : GameSound.Reject);
                Hud.ShowToast(reason); return;
            }
            if (target.kind == WorldTapKind.Incident)
            {
                if (target.incident == Game.Incidents.Current) RespondToIncident();
                return;
            }
            if (target.kind == WorldTapKind.Animal) { SelectOne(target.animalId); return; }
            if (Selected.Count == 0) { Hud.ShowToast("동물을 먼저 선택해 주세요"); gameAudio.Play(GameSound.Reject); return; }
            OrderKind command = OrderKind.Move;
            int region = -1; Item kind = Item.None;
            if (target.kind == WorldTapKind.Train) command = OrderKind.Deposit;
            else if (target.kind == WorldTapKind.Resource)
            {
                if (Game.Map.NodeAt(cell) != target.resource)
                { Hud.ShowToast("이 지점의 자원이 고갈되었습니다"); gameAudio.Play(GameSound.Reject); return; }
                command = OrderKind.Gather; region = target.resource.region; kind = target.resource.kind;
            }
            else if (target.kind == WorldTapKind.Blueprint)
            {
                if (Game.RailAt(cell) != target.rail || target.rail.complete)
                { Hud.ShowToast("해당 청사진이 이미 완성되었거나 취소되었습니다"); gameAudio.Play(GameSound.Reject); return; }
                command = OrderKind.Build;
            }
            var ordered = new List<int>(Selected); ordered.Sort();
            var assigned = new HashSet<Vector2Int>();
            int acceptedCount = 0; string failure = "";
            foreach (int id in ordered)
            {
                var animal = Game.Animals[id]; Vector2Int moveTarget = cell;
                if (command == OrderKind.Move)
                {
                    if (!Game.Map.Walkable(cell)) { failure = "장애물이 있는 칸으로 이동할 수 없습니다"; continue; }
                    if (!ChooseMoveTarget(animal, cell, assigned, out moveTarget)) { failure = "주변에 도달 가능한 이동 자리가 없습니다"; continue; }
                }
                if (Game.GiveOrder(animal, command, moveTarget, region, kind, out string reason)) { acceptedCount++; if (command == OrderKind.Move) assigned.Add(moveTarget); }
                else failure = reason;
            }
            string label = command == OrderKind.Move ? "이동" : command == OrderKind.Gather ? Labels.ItemName(kind) + " 자동 채집" : command == OrderKind.Build ? "경로 자동 시공" : "소지품 반납 후 대기";
            Hud.ShowToast(acceptedCount > 0 ? $"{acceptedCount}마리 · {label}" + (acceptedCount < ordered.Count ? " / " + failure : "") : failure);
            gameAudio.Play(acceptedCount > 0 ? GameSound.Confirm : GameSound.Reject);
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
            applicationPaused = paused;
            if (paused) SuspendGameplay();
        }
    }
}
