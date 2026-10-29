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
        public const float MinimumIncidentLeadSeconds = 8f;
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
            if (RecoveryRemaining > 0 || game.TrainStopped || game.SafeSeconds < MinimumIncidentLeadSeconds ||
                game.StopRemaining < Mathf.Max(8f, game.Config.incidentWorkSeconds + 3f) || game.PendingCount == 0)
                return false;

            // Ask for a temporary reassignment while a working crew can respond.
            // Do not compound a collision or interrupt an idle/exhausted crew.
            int working = 0;
            foreach (var animal in game.Animals)
            {
                if (animal.IsStunned) return false;
                if (animal.State == WorkState.Blocked || animal.State == WorkState.Exhausted) continue;
                if (animal.Order == OrderKind.Build || animal.Order == OrderKind.Gather ||
                    (animal.Order == OrderKind.Deposit && animal.CargoCount > 0)) working++;
            }
            return working >= Mathf.Min(2, game.Animals.Count) && working > 0;
        }
    }
}
