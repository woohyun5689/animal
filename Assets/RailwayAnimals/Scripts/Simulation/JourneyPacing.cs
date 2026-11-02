using UnityEngine;

namespace RailwayAnimals
{
    // Simulation time only. Audio reads the intensity; presentation never schedules
    // incidents or changes train speed, stock, orders, terrain or resources.
    public sealed class JourneyPacing
    {
        public const float ComfortableTrackSeconds = 18f;
        public const float CriticalTrackSeconds = 5f;
        public const float RecoveredTrackSeconds = 12f;
        public const float MinimumRockfallLeadSeconds = 8f;
        public const float RecoverySeconds = 18f;
        public const float RockfallHorizonSeconds = 28f;

        public float Intensity { get; private set; }
        public float RecoveryRemaining { get; private set; }
        bool recoveringFromPressure;

        public void Tick(RailwaySimulation game, float dt)
        {
            if (game.Phase != GamePhase.Running || dt <= 0) return;
            if (game.Config.campaignStage < 2)
            {
                Intensity = RecoveryRemaining = 0;
                recoveringFromPressure = false;
                return;
            }

            RecoveryRemaining = Mathf.Max(0, RecoveryRemaining - dt);
            var incident = game.Incidents.Current;
            bool routeReady = game.RouteComplete && incident == null;
            bool pressed = !routeReady && (game.TrainStopped || game.SafeSeconds <= CriticalTrackSeconds);
            if (pressed || incident != null) recoveringFromPressure = true;
            if (recoveringFromPressure && incident == null &&
                (routeReady || game.SafeSeconds >= RecoveredTrackSeconds))
            {
                // The rest begins after enough usable rail has actually been built.
                RecoveryRemaining = Mathf.Max(RecoveryRemaining, RecoverySeconds);
                recoveringFromPressure = false;
            }

            float target = 0;
            if (!routeReady)
            {
                target = 0.7f * (1f - Mathf.InverseLerp(CriticalTrackSeconds,
                    ComfortableTrackSeconds, game.SafeSeconds));
                if (game.TrainStopped)
                    target = Mathf.Max(target, Mathf.Lerp(1f, 0.8f,
                        Mathf.Clamp01(game.StopRemaining / RecoveredTrackSeconds)));
                // Only an incident already visible in the world affects the score.
                // Future schedules and cooldowns never provide an advance cue.
                if (incident != null) target = Mathf.Max(target, incident.Active ? 0.65f : 0.4f);
            }
            Intensity = Mathf.MoveTowards(Intensity, target, dt * (target > Intensity ? 0.4f : 0.25f));
        }

        public bool CanStartIncident(RailwaySimulation game)
        {
            // Keep the actual recovery and emergency protections. Requiring
            // another eight seconds of completed track here suppressed both
            // incidents during ordinary, short batches of rail construction.
            // Each incident already has its own response lead: the machine's
            // grace period or the rockfall target's distance ahead of the train.
            if (RecoveryRemaining > 0 || game.TrainStopped ||
                game.StopRemaining < Mathf.Max(8f, game.Config.incidentWorkSeconds + 3f))
                return false;

            // No pending blueprint does not mean the destination is complete;
            // JourneyIncidents checks RouteComplete separately. An idle worker
            // or one whose resource ran out can still be reassigned to respond.
            // Candidate-specific reachability is checked before either incident
            // starts. Crew job counts must not silently disable the scheduler.
            foreach (var animal in game.Animals)
                if (animal.IsStunned) return false;
            return game.Animals.Count > 0;
        }
    }
}
