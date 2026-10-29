using UnityEngine;

namespace RailwayAnimals
{
    // Reads incidents and simulation time only. Effects never block a rail,
    // complete a repair, move the train, or consume simulation randomness.
    public sealed class JourneyIncidentEffects
    {
        const float DustSeconds = 0.9f;
        const int SmokeCount = 24;
        static readonly Vector2[] LandingOffsets =
        {
            new Vector2(0.04f, 0.03f), new Vector2(-0.24f, -0.12f), new Vector2(0.27f, -0.10f)
        };

        readonly Transform root, train;
        readonly SpriteRenderer rubble;
        readonly SpriteRenderer[] falling = new SpriteRenderer[3];
        readonly SpriteRenderer[] shadows = new SpriteRenderer[3];
        readonly SpriteRenderer[] dust = new SpriteRenderer[9];
        readonly SpriteRenderer[] chips = new SpriteRenderer[5];
        readonly SmokePuff[] smoke = new SmokePuff[SmokeCount];
        readonly Vector2 rubbleScale;
        readonly Vector2 stoneScale;
        int incidentId = -1, smokeCursor, smokeSerial;
        float landingAt, nextSmokeAt, impactAt = float.NegativeInfinity;
        Vector2 impactCell;
        bool sawImpact, wasSmoking;
        public Vector2 MachinePosition => train.TransformPoint(new Vector3(-0.18f, 0.16f, 0));

        struct SmokePuff
        {
            public SpriteRenderer renderer;
            public Vector2 origin;
            public float born, lifetime, drift, rise, size, spin, strength;
            public bool breakdown;
        }

        public JourneyIncidentEffects(Transform world, Transform locomotive, Sprite circle, Sprite fallbackRock)
        {
            train = locomotive;
            root = new GameObject("Journey incident effects").transform;
            root.SetParent(world, false);
            Sprite stone = GameArt.Get(GameSprite.Boulder) ?? fallbackRock;
            Sprite pile = JourneyIncidentArt.RockfallRubble ?? stone;
            rubbleScale = GameArt.Fit(pile, new Vector2(0.94f, 0.65f));
            stoneScale = GameArt.Fit(stone, Vector2.one);
            rubble = Create("Landed rockfall rubble", pile, 19);
            for (int i = 0; i < falling.Length; i++)
            {
                falling[i] = Create("Falling stone " + i, stone, 34 + i);
                shadows[i] = Create("Falling stone shadow " + i, circle, 18);
            }
            for (int i = 0; i < dust.Length; i++)
                dust[i] = Create("Landing dust " + i, JourneyIncidentArt.Cloud, 37);
            for (int i = 0; i < chips.Length; i++)
                chips[i] = Create("Bouncing fragment " + i, stone, 38);
            for (int i = 0; i < smoke.Length; i++)
                smoke[i].renderer = Create("Machine smoke " + i, JourneyIncidentArt.Cloud, 32);
        }

        SpriteRenderer Create(string name, Sprite sprite, int order)
        {
            var item = new GameObject(name);
            item.transform.SetParent(root, false);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        static void Pose(SpriteRenderer renderer, Vector2 position, Vector2 scale, float rotation, Color color)
        {
            renderer.transform.position = new Vector3(position.x, position.y, 0);
            renderer.transform.localScale = new Vector3(scale.x, scale.y, 1);
            renderer.transform.localRotation = Quaternion.Euler(0, 0, rotation);
            renderer.color = color;
        }

        public void Render(RailwaySimulation game)
        {
            root.gameObject.SetActive(!game.Finished);
            if (game.Finished) return;
            var incident = game.Incidents.Current;
            if (incident != null && incident.Id != incidentId)
            {
                incidentId = incident.Id;
                landingAt = game.Elapsed + incident.FallRemaining;
                sawImpact = false;
            }
            // Retain the landing deadline across the activation boundary,
            // including frames that contain several fixed simulation ticks.
            if (incident != null && incident.IsFalling)
                landingAt = game.Elapsed + incident.FallRemaining;
            RenderRockfall(incident, game.Elapsed);
            RenderImpact(game.Elapsed);
            RenderMachine(incident, game.Elapsed);
        }

        void RenderRockfall(JourneyIncident incident, float now)
        {
            bool rockfall = incident != null && incident.IsRockfall;
            bool landed = rockfall && incident.Active;
            rubble.enabled = landed;
            if (landed)
            {
                if (!sawImpact)
                {
                    sawImpact = true;
                    impactAt = Mathf.Min(now, landingAt);
                    impactCell = incident.Cell;
                }
                float settle = Mathf.Sin(Mathf.Clamp01((now - impactAt) / 0.22f) * Mathf.PI);
                Pose(rubble, incident.Cell, Vector2.Scale(rubbleScale,
                    new Vector2(1 + settle * 0.14f, 1 - settle * 0.10f)), 0, Color.white);
            }
            for (int i = 0; i < falling.Length; i++)
            {
                float duration = JourneyIncident.RockfallFallSeconds - i * 0.10f;
                bool visible = rockfall && incident.IsFalling && incident.FallRemaining <= duration;
                falling[i].enabled = shadows[i].enabled = visible;
                if (!visible) continue;
                // Falling begins as soon as the event starts. All stones land
                // together when the simulation begins blocking the target cell.
                float t = Mathf.Clamp01(1 - incident.FallRemaining / duration);
                Vector2 ground = Vector2.Lerp(incident.SourceRock, (Vector2)incident.Cell + LandingOffsets[i], t * t);
                float height = (1.12f + i * 0.16f) * (1 - t * t) + Mathf.Sin(t * Mathf.PI) * 0.16f;
                float size = i == 0 ? 0.76f : 0.32f - i * 0.035f;
                float fade = Mathf.Clamp01(t / 0.10f);
                float spin = (i % 2 == 0 ? 1 : -1) * (28 + t * 160);
                Pose(falling[i], ground + Vector2.up * height, stoneScale * size, spin,
                    new Color(1, 1, 1, fade));
                float shadowSize = size * Mathf.Lerp(0.38f, 0.95f, t);
                Pose(shadows[i], ground + Vector2.down * 0.10f, new Vector2(shadowSize, shadowSize * 0.42f), 0,
                    new Color(0.08f, 0.07f, 0.05f, fade * Mathf.Lerp(0.08f, 0.28f, t)));
            }
        }

        void RenderImpact(float now)
        {
            float age = now - impactAt;
            for (int i = 0; i < dust.Length; i++)
            {
                float t = (age - (i % 3) * 0.035f) / DustSeconds;
                dust[i].enabled = t >= 0 && t < 1;
                if (!dust[i].enabled) continue;
                float angle = i * Mathf.PI * 2 / dust.Length;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.42f);
                float travel = 1 - (1 - t) * (1 - t);
                Vector2 position = impactCell + direction * (0.12f + travel * 0.65f) + Vector2.up * (t * 0.20f);
                float size = Mathf.Lerp(0.24f, 0.76f, t);
                float alpha = Mathf.Clamp01(t / 0.09f) * (1 - t) * 0.62f;
                Pose(dust[i], position, new Vector2(size, size * 0.76f), i * 53 + t * 32,
                    new Color(0.70f, 0.63f, 0.48f, alpha));
            }
            for (int i = 0; i < chips.Length; i++)
            {
                float t = age / (0.46f + (i % 2) * 0.08f);
                chips[i].enabled = t >= 0 && t < 1;
                if (!chips[i].enabled) continue;
                float angle = i * 2.39996f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.38f);
                Vector2 position = impactCell + direction * (0.20f + t * 0.48f) +
                    Vector2.up * (Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2)) * (1 - t) * 0.38f);
                Pose(chips[i], position, stoneScale * (0.10f + (i % 3) * 0.025f), i * 71 + t * 290,
                    new Color(1, 1, 1, Mathf.Clamp01((1 - t) / 0.25f)));
            }
        }

        void RenderMachine(JourneyIncident incident, float now)
        {
            bool machine = incident != null && !incident.IsRockfall;
            bool breakdown = machine && incident.Active;
            // A body-side leak, away from the normal chimney. Transform only
            // the emission point with the train; emitted smoke rises in world space.
            Vector2 origin = MachinePosition;
            if (machine)
            {
                // Smoke begins with the fault and darkens when crafting stops;
                // no warning badge or flashing light accompanies it.
                float strength = Mathf.Lerp(breakdown ? 1f : 0.78f, breakdown ? 0.50f : 0.40f, incident.Progress);
                float interval = breakdown ? Mathf.Lerp(0.10f, 0.17f, incident.Progress) :
                    Mathf.Lerp(0.18f, 0.26f, incident.Progress);
                if (!wasSmoking)
                {
                    // Seed two visible puffs so the first displayed fault frame
                    // already contains smoke, even if the player pauses next.
                    EmitSmoke(origin, now - 0.22f, strength, breakdown);
                    EmitSmoke(origin, now - 0.10f, strength, breakdown);
                    nextSmokeAt = now;
                }
                // Bounded catch-up after a hidden view: never allocate or emit
                // a backlog proportional to the time spent offscreen.
                nextSmokeAt = Mathf.Max(nextSmokeAt, now - 0.3f);
                int emitted = 0;
                while (nextSmokeAt <= now && emitted++ < SmokeCount)
                {
                    EmitSmoke(origin, nextSmokeAt, strength, breakdown);
                    nextSmokeAt += interval;
                }
            }
            wasSmoking = machine;
            for (int i = 0; i < smoke.Length; i++)
            {
                var puff = smoke[i];
                if (puff.lifetime <= 0) continue;
                float t = (now - puff.born) / puff.lifetime;
                puff.renderer.enabled = t >= 0 && t < 1;
                if (!puff.renderer.enabled) continue;
                Vector2 position = puff.origin + new Vector2(puff.drift * t + Mathf.Sin(t * 5 + puff.spin) * t * 0.09f,
                    puff.rise * t);
                float size = puff.size * Mathf.Lerp(0.38f, 1.18f, t);
                float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.40f, 1, t));
                float alpha = Mathf.Clamp01(t / 0.06f) * fade * puff.strength;
                Color near = puff.breakdown ? new Color(0.055f, 0.060f, 0.065f) : new Color(0.18f, 0.19f, 0.20f);
                Color far = puff.breakdown ? new Color(0.32f, 0.34f, 0.36f) : new Color(0.40f, 0.42f, 0.44f);
                Color color = Color.Lerp(near, far, t);
                color.a = alpha;
                Pose(puff.renderer, position, new Vector2(size, size * 1.12f), puff.spin + t * 34, color);
            }
        }

        void EmitSmoke(Vector2 origin, float born, float strength, bool breakdown)
        {
            // Fixed variation affects appearance only, without touching Unity's
            // or the simulation's random state. All slots are created up front.
            float variation = Mathf.Repeat(++smokeSerial * 0.618034f, 1);
            ref SmokePuff puff = ref smoke[smokeCursor];
            smokeCursor = (smokeCursor + 1) % smoke.Length;
            puff.origin = origin + new Vector2((variation - 0.5f) * 0.12f, 0.03f);
            puff.born = born;
            puff.lifetime = 1.7f + variation * 0.45f;
            // Drift slightly to the side so the train remains readable
            // beneath the larger plume.
            puff.drift = -0.48f + variation * 0.34f;
            puff.rise = 1.65f + variation * 0.50f;
            puff.size = (breakdown ? 1.05f : 0.90f) + variation * 0.20f;
            puff.spin = variation * 360;
            puff.strength = strength;
            puff.breakdown = breakdown;
        }
    }
}
