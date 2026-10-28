using UnityEngine;

namespace RailwayAnimals
{
    // Reads simulation state only. Animation never grants items or completes work.
    public sealed class AnimalSpriteAnimator
    {
        readonly SpriteRenderer body;
        Vector2 previousPosition;
        float previousElapsed, walkDistance;
        AnimalMotion motion;

        public AnimalSpriteAnimator(SpriteRenderer renderer, AnimalAgent animal, RailwaySimulation game)
        {
            body = renderer;
            previousPosition = animal.Position;
            previousElapsed = game.Elapsed;
            Show(animal.Id, AnimalMotion.Idle, 0);
        }

        public void Render(AnimalAgent animal, RailwaySimulation game)
        {
            bool advanced = game.Elapsed > previousElapsed;
            // Fixed simulation runs at 30 Hz. Repeated display frames retain their
            // pose instead of alternating walk/idle at 60+ Hz. Pause freezes it too.
            // A new order alone must not interrupt a continuing stride before
            // the simulation has moved or stopped the animal.
            if (!advanced) return;

            Vector2 movement = animal.Position - previousPosition;
            previousPosition = animal.Position;
            previousElapsed = game.Elapsed;

            if (animal.IsStunned)
            {
                motion = AnimalMotion.Idle;
                Show(animal.Id, motion, 0);
                return;
            }

            AnimalMotion next = AnimalMotion.Idle;
            Vector2 facing = Vector2.zero;
            int frame = 0;
            if (advanced && movement.sqrMagnitude > 0.0000001f)
            {
                next = AnimalMotion.Walk;
                if (motion != AnimalMotion.Walk) walkDistance = 0;
                // Covers ordinary moves, trips to gather/build, and supply trips.
                walkDistance = Mathf.Repeat(walkDistance + movement.magnitude, 1.2f);
                frame = Mathf.FloorToInt(walkDistance / 1.2f * AnimalAnimationArt.WalkFrameCount);
                facing = movement;
            }
            else if (advanced)
            {
                if (animal.State == WorkState.Gathering)
                {
                    foreach (var node in game.Map.Nodes)
                    {
                        if (node.owner != animal.Id || node.amount <= 0) continue;
                        next = node.kind == Item.Wood ? AnimalMotion.Chop : AnimalMotion.Mine;
                        facing = (Vector2)node.cell - animal.Position;
                        break;
                    }
                }
                else if (animal.State == WorkState.Building && game.Frontier != null && game.Frontier.owner == animal.Id)
                {
                    next = AnimalMotion.Build;
                    facing = (Vector2)game.Frontier.cell - animal.Position;
                }
                else if (animal.State == WorkState.Responding && game.Incidents.Current != null)
                {
                    next = game.Incidents.Current.IsRockfall ? AnimalMotion.Mine : AnimalMotion.Build;
                    facing = game.Incidents.Current.Target(game) - animal.Position;
                }
                // Five poses use the selected GIF's timing proportions, scaled
                // to actual work progress rather than a separate playback clock.
                // Pauses, speed multipliers and interrupted orders cannot drift.
                frame = WorkFrame(animal.Progress);
            }
            if (Mathf.Abs(facing.x) > 0.001f) body.flipX = facing.x < 0;
            motion = next;
            Show(animal.Id, next, frame);
        }

        static int WorkFrame(float progress)
        {
            // Ready 18%, wind-up 22%, downswing 10%, impact 20%, recovery 30%.
            if (progress < 0.18f) return 0;
            if (progress < 0.40f) return 1;
            if (progress < 0.50f) return 2;
            if (progress < 0.70f) return 3;
            return AnimalAnimationArt.WorkFrameCount - 1;
        }

        void Show(int animalId, AnimalMotion next, int frame)
        {
            Sprite sprite = AnimalAnimationArt.Get(animalId, next, frame);
            if (sprite != null) body.sprite = sprite;
        }
    }
}
