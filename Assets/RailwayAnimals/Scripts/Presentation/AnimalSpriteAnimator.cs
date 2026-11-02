using UnityEngine;

namespace RailwayAnimals
{
    // Reads simulation state only. Foot pivots, cargo reactions and particles
    // belong to the view; they never move an agent, grant items or finish work.
    public sealed class AnimalSpriteAnimator
    {
        const float TurnSeconds = 0.14f;
        readonly SpriteRenderer body, shadow, cargoRenderer;
        readonly Transform cargo;
        readonly AnimalMotionEffects effects;
        readonly MotionStyle style;
        readonly Vector3 bodyOrigin, bodyScale, shadowScale;
        readonly Color shadowColor;
        readonly float idleOffset;
        Vector2 previousDisplayPosition, workTarget, velocity;
        float previousElapsed, previousDisplayTime, walkDistance, sampledProgress, workRate;
        float turnAt = float.NegativeInfinity, stopAt = float.NegativeInfinity;
        float cargoAt = float.NegativeInfinity, stunAt = float.NegativeInfinity;
        float cargoSide = 1, cargoChange;
        int facing = 1, turnFrom = 1, facingTarget = 1;
        int workCycles = 1, lastImpact = -1, previousCargo, previousCommand;
        Item previousCargoKind;
        bool stunned;
        object workSource;
        AnimalMotion motion;
        Pose pose = Pose.Rest;

        readonly struct MotionStyle
        {
            public readonly float stride, bounce, sway, lean, breathSeconds, impact;
            MotionStyle(float stride, float bounce, float sway, float lean, float breathSeconds, float impact)
            {
                this.stride = stride; this.bounce = bounce; this.sway = sway;
                this.lean = lean; this.breathSeconds = breathSeconds; this.impact = impact;
            }

            // A firm beaver step, a broad/heavy bear step, a light raccoon step.
            // These affect only pose and cadence, never speed or carrying capacity.
            public static MotionStyle For(int id) => id == 1 ?
                new MotionStyle(1.36f, 0.025f, 2.0f, 3.2f, 3.4f, 1.15f) : id == 2 ?
                new MotionStyle(1.04f, 0.050f, 1.6f, 4.0f, 2.6f, 0.85f) :
                new MotionStyle(1.16f, 0.037f, 1.4f, 3.5f, 3.0f, 1.0f);
        }

        struct Pose
        {
            public Vector2 offset, scale;
            public float angle;
            public static Pose Rest => new Pose { scale = Vector2.one };
            public static Pose Blend(Pose from, Pose to, float t) => new Pose
            {
                offset = Vector2.Lerp(from.offset, to.offset, t),
                scale = Vector2.Lerp(from.scale, to.scale, t),
                angle = Mathf.Lerp(from.angle, to.angle, t)
            };
        }

        public AnimalSpriteAnimator(SpriteRenderer renderer, SpriteRenderer groundShadow,
            SpriteRenderer carriedItem, AnimalMotionEffects motionEffects, AnimalAgent animal, RailwaySimulation game)
        {
            body = renderer; shadow = groundShadow; cargoRenderer = carriedItem;
            cargo = carriedItem.transform; effects = motionEffects;
            style = MotionStyle.For(animal.Id);
            idleOffset = animal.Id * 1.91f;
            bodyOrigin = body.transform.localPosition; bodyScale = body.transform.localScale;
            shadowScale = shadow.transform.localScale; shadowColor = shadow.color;
            previousDisplayPosition = animal.Position;
            previousElapsed = previousDisplayTime = game.Elapsed;
            previousCargo = animal.CargoCount; previousCargoKind = animal.CargoKind;
            previousCommand = animal.CommandVersion;
            Show(animal.Id, AnimalMotion.Idle, 0);
        }

        public void Render(AnimalAgent animal, RailwaySimulation game, float displayTime, float interpolationLag)
        {
            // The caller supplies the same interpolated simulation clock used
            // by the feet. No wall clock runs while paused or in the background.
            if (game.Phase == GamePhase.Paused) return;
            bool advanced = game.Elapsed > previousElapsed;
            float dt = Mathf.Max(0, displayTime - previousDisplayTime);
            if (!advanced && dt <= 0) return;
            Vector2 displayed = body.transform.parent.position;
            Vector2 travel = displayed - previousDisplayPosition;
            previousDisplayPosition = displayed;
            previousDisplayTime = displayTime;
            if (advanced)
            {
                Observe(animal, game, displayTime, interpolationLag);
                previousElapsed = game.Elapsed;
            }

            float blend = 1 - Mathf.Exp(-dt / 0.055f);
            Vector2 targetVelocity = motion == AnimalMotion.Walk && dt > 0 ? travel / dt : Vector2.zero;
            targetVelocity = Vector2.ClampMagnitude(targetVelocity, Mathf.Max(0.1f, animal.Definition.speed));
            velocity = Vector2.Lerp(velocity, targetVelocity, blend);
            float oldDistance = walkDistance;
            if (motion == AnimalMotion.Walk) walkDistance += travel.magnitude;
            float stride = Mathf.Repeat(walkDistance / style.stride, 1);
            float turn = Mathf.Clamp01((displayTime - turnAt) / TurnSeconds);
            facing = turn < 0.5f ? turnFrom : facingTarget;
            body.flipX = facing < 0;

            int capacity = animal.CargoKind == Item.Rail ? animal.Definition.railCapacity : animal.Definition.resourceCapacity;
            float load = Mathf.Clamp01((float)animal.CargoCount / Mathf.Max(1, capacity));
            float work = Mathf.Max(0, sampledProgress - interpolationLag * workRate) * workCycles;
            float phase = Mathf.Repeat(work, 1);
            int frame = motion == AnimalMotion.Walk ? Mathf.FloorToInt(stride * AnimalAnimationArt.WalkFrameCount) :
                IsWork(motion) ? WorkFrame(phase) : 0;
            Show(animal.Id, motion, frame);

            Pose target = stunned ? StunPose(displayTime) : motion == AnimalMotion.Walk ?
                WalkPose(stride, load, animal.Definition.speed) : IsWork(motion) ? WorkPose(phase) : IdlePose(displayTime);
            if (!stunned)
            {
                float settle = Pulse(displayTime - stopAt, 0.24f);
                target.scale += new Vector2(0.025f, -0.035f) * settle * style.impact;
                target.offset.y -= settle * 0.012f;
                float pickup = Pulse(displayTime - cargoAt, 0.28f);
                target.angle -= facing * pickup * cargoChange * 1.8f;
                target.offset.y -= pickup * 0.012f;
            }
            target.scale.x *= 1 - Mathf.Sin(turn * Mathf.PI) * 0.10f;
            pose = Pose.Blend(pose, target, blend);
            body.transform.localPosition = bodyOrigin + (Vector3)pose.offset;
            body.transform.localScale = Vector3.Scale(bodyScale, new Vector3(pose.scale.x, pose.scale.y, 1));
            body.transform.localRotation = Quaternion.Euler(0, 0, pose.angle);
            RenderCargo(stride, load, displayTime, dt);
            RenderShadow();

            if (!stunned && motion == AnimalMotion.Walk &&
                Mathf.FloorToInt(walkDistance / style.stride * 2) > Mathf.FloorToInt(oldDistance / style.stride * 2))
            {
                int foot = Mathf.FloorToInt(walkDistance / style.stride * 2) % 2 == 0 ? 1 : -1;
                effects.Step(displayed + new Vector2(foot * 0.12f, bodyOrigin.y + 0.02f), displayTime, style.impact);
            }
            if (!stunned && IsWork(motion))
            {
                int impact = Mathf.FloorToInt(work - 0.5f);
                if (impact > lastImpact)
                {
                    lastImpact = impact;
                    // One burst at the current contact, even after a slow display frame.
                    Vector2 contact = Vector2.Lerp(workTarget, displayed, 0.24f) + Vector2.down * 0.10f;
                    effects.Strike(motion, contact, displayTime, style.impact);
                }
            }
            effects.Render(displayTime);
        }

        void Observe(AnimalAgent animal, RailwaySimulation game, float now, float lag)
        {
            AnimalMotion next = Resolve(animal, game, out var source, out var target, out float rate, out int cycles);
            Vector2 direction = next == AnimalMotion.Walk ? animal.Position - animal.PreviousPosition :
                IsWork(next) ? target - animal.Position : Vector2.zero;
            // Vertical movement keeps the last side; tiny x corrections must
            // not flip the character back and forth while approaching a job.
            if (Mathf.Abs(direction.x) > Mathf.Max(0.001f, direction.magnitude * 0.18f))
            {
                int side = direction.x < 0 ? -1 : 1;
                if (side != facingTarget) { turnFrom = facing; facingTarget = side; turnAt = now; }
            }
            if (motion == AnimalMotion.Walk && next != AnimalMotion.Walk && !animal.IsStunned) stopAt = now;
            if (animal.IsStunned && !stunned) stunAt = now;
            stunned = animal.IsStunned;
            if (animal.CargoCount != previousCargo || animal.CargoKind != previousCargoKind)
            {
                cargoAt = now;
                cargoChange = animal.CargoCount > previousCargo ? 1 : -1;
                previousCargo = animal.CargoCount; previousCargoKind = animal.CargoKind;
            }
            bool newWork = !object.ReferenceEquals(workSource, source) || motion != next || previousCommand != animal.CommandVersion;
            bool newCycle = animal.Progress + 0.0001f < sampledProgress;
            if (newWork || newCycle)
            {
                // Resuming a partially completed repair does not replay its
                // earlier strikes. A new gathering cycle starts at progress zero.
                lastImpact = newWork ? Mathf.FloorToInt(Mathf.Max(0, animal.Progress - lag * rate) * cycles - 0.5f) : -1;
            }
            previousCommand = animal.CommandVersion;
            sampledProgress = animal.Progress; workRate = rate; workCycles = cycles;
            workSource = source; workTarget = target; motion = next;
        }

        static AnimalMotion Resolve(AnimalAgent animal, RailwaySimulation game, out object source,
            out Vector2 target, out float rate, out int cycles)
        {
            source = null; target = animal.Position; rate = 0; cycles = 1;
            if (animal.IsStunned || game.Phase == GamePhase.Won) return AnimalMotion.Idle;
            if ((animal.Position - animal.PreviousPosition).sqrMagnitude > 0.0000001f) return AnimalMotion.Walk;
            if (animal.State == WorkState.Gathering)
            {
                foreach (var node in game.Map.Nodes)
                {
                    if (node.owner != animal.Id || node.amount <= 0) continue;
                    source = node; target = node.cell;
                    float duration = node.kind == Item.Wood ? game.Config.woodGatherSeconds : game.Config.oreGatherSeconds;
                    rate = Mathf.Max(0.1f, animal.Definition.GatherMultiplier(node.kind)) / Mathf.Max(0.05f, duration);
                    return node.kind == Item.Wood ? AnimalMotion.Chop : AnimalMotion.Mine;
                }
            }
            else if (animal.State == WorkState.Building && game.Frontier != null && game.Frontier.owner == animal.Id)
            {
                source = game.Frontier; target = game.Frontier.cell;
                rate = Mathf.Max(0.1f, animal.Definition.BuildMultiplier) / Mathf.Max(0.05f, game.Config.buildSeconds);
                return AnimalMotion.Build;
            }
            else if (animal.State == WorkState.Responding && game.Incidents.Current != null &&
                game.Incidents.Current.CanRespond && game.Incidents.Current.ResponderId == animal.Id)
            {
                var incident = game.Incidents.Current;
                source = incident; target = incident.Target(game);
                rate = Mathf.Max(0.1f, animal.Definition.RepairMultiplier) / Mathf.Max(0.5f, game.Config.incidentWorkSeconds);
                // A long repair uses several swings while its real progress bar
                // still represents one task. Pausing/moving cannot advance it.
                cycles = Mathf.Clamp(Mathf.RoundToInt(1 / rate / 1.15f), 1, 8);
                return incident.IsRockfall ? AnimalMotion.Mine : AnimalMotion.Build;
            }
            return AnimalMotion.Idle;
        }

        Pose IdlePose(float now)
        {
            float breath = Mathf.Sin(now * Mathf.PI * 2 / style.breathSeconds + idleOffset);
            Pose result = Pose.Rest;
            result.scale = new Vector2(1 - breath * 0.004f, 1 + breath * 0.012f);
            result.angle = Mathf.Sin(now * 1.15f + idleOffset) * 0.45f;
            return result;
        }

        Pose WalkPose(float stride, float load, float speed)
        {
            float step = stride * Mathf.PI * 2;
            float lift = Mathf.Sin(step);
            float contact = Mathf.Cos(step * 2);
            Pose result = Pose.Rest;
            result.offset = new Vector2(Mathf.Sin(step) * 0.008f, lift * lift * style.bounce * (1 - load * 0.32f));
            result.scale = new Vector2(1 + contact * 0.012f, 1 - contact * 0.018f - load * 0.008f);
            result.angle = Mathf.Sin(step) * style.sway - velocity.x / Mathf.Max(0.1f, speed) * style.lean - facing * load * 1.1f;
            return result;
        }

        Pose WorkPose(float phase)
        {
            Pose raised = Pose.Rest;
            raised.offset = new Vector2(-facing * 0.020f, 0.007f);
            raised.scale = new Vector2(0.987f, 1.020f);
            raised.angle = facing * 3.0f * style.impact;
            Pose contact = Pose.Rest;
            contact.offset = new Vector2(facing * 0.035f, -0.018f) * style.impact;
            contact.scale = new Vector2(1 + 0.026f * style.impact, 1 - 0.038f * style.impact);
            contact.angle = -facing * 3.8f * style.impact;
            if (phase < 0.18f) return Pose.Rest;
            if (phase < 0.40f) return Pose.Blend(Pose.Rest, raised, Smooth((phase - 0.18f) / 0.22f));
            if (phase < 0.50f)
            {
                float swing = (phase - 0.40f) / 0.10f;
                return Pose.Blend(raised, contact, swing * swing);
            }
            // Firm impact, short recoil, then a longer relaxed recovery.
            return Pose.Blend(contact, Pose.Rest, Smooth((phase - 0.50f) / 0.50f));
        }

        Pose StunPose(float now)
        {
            float age = Mathf.Max(0, now - stunAt);
            float recoil = Mathf.Exp(-age * 9);
            Pose result = Pose.Rest;
            result.offset = new Vector2(-facing * recoil * 0.045f, -0.018f);
            result.scale = new Vector2(1 + recoil * 0.05f, 0.985f - recoil * 0.065f);
            result.angle = facing * (recoil * 9 + Mathf.Sin(age * 4.8f) * 2.0f);
            return result;
        }

        void RenderCargo(float stride, float load, float now, float dt)
        {
            cargoSide = Mathf.Lerp(cargoSide, facing, 1 - Mathf.Exp(-dt / 0.065f));
            float sway = motion == AnimalMotion.Walk && !stunned ? Mathf.Sin((stride - 0.12f) * Mathf.PI * 2) : 0;
            float pickup = Pulse(now - cargoAt, 0.28f);
            cargo.localPosition = new Vector3(cargoSide * 0.40f - sway * 0.014f,
                -0.03f + pose.offset.y * 0.8f + sway * 0.012f + pickup * 0.035f, 0);
            cargo.localRotation = Quaternion.Euler(0, 0, pose.angle * 0.55f + sway * (2 + load * 2));
            Vector2 scale = GameArt.Fit(cargoRenderer.sprite, new Vector2(0.34f, 0.30f)) * (1 + pickup * 0.12f);
            cargo.localScale = new Vector3(scale.x, scale.y, 1);
        }

        void RenderShadow()
        {
            float lift = Mathf.Max(0, pose.offset.y);
            float compression = Mathf.Max(0, 1 - pose.scale.y);
            shadow.transform.localScale = Vector3.Scale(shadowScale,
                new Vector3(1 - lift * 1.6f + compression * 0.45f, 1 - lift, 1));
            Color color = shadowColor;
            color.a *= 1 - lift * 2;
            shadow.color = color;
        }

        static bool IsWork(AnimalMotion value) => value == AnimalMotion.Chop || value == AnimalMotion.Mine || value == AnimalMotion.Build;
        static float Smooth(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));
        static float Pulse(float age, float duration) => age < 0 || age >= duration ? 0 : Mathf.Sin(age / duration * Mathf.PI);

        static int WorkFrame(float progress)
        {
            // Preserve the approved five-pose timing proportions.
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
