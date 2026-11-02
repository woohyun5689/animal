using UnityEngine;

namespace RailwayAnimals
{
    // Small, bounded, presentation-only pools. Emission uses no simulation
    // randomness, physics, coroutines or per-frame GameObject allocations.
    public sealed class AnimalMotionEffects
    {
        const int ParticleCount = 18;
        readonly Particle[] particles = new Particle[ParticleCount];
        readonly Sprite dust, chip;
        int cursor, serial;

        struct Particle
        {
            public SpriteRenderer renderer;
            public Vector2 origin, velocity, scale;
            public Color color;
            public float born, life, gravity, angle, spin;
        }

        public AnimalMotionEffects(Transform world, Sprite softShape, Sprite fragmentShape, string animalName)
        {
            dust = softShape; chip = fragmentShape;
            var root = new GameObject(animalName + " movement effects").transform;
            root.SetParent(world, false);
            for (int i = 0; i < particles.Length; i++)
            {
                var item = new GameObject("Motion particle " + i);
                item.transform.SetParent(root, false);
                var renderer = item.AddComponent<SpriteRenderer>();
                renderer.enabled = false;
                particles[i].renderer = renderer;
            }
        }

        public void Step(Vector2 foot, float now, float weight)
        {
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                Emit(dust, foot, new Vector2(side * 0.12f, 0.07f),
                    new Vector2(0.09f, 0.045f) * weight,
                    new Color(0.76f, 0.72f, 0.57f, 0.20f), now, 0.28f, 0, 0, 0, 12);
            }
        }

        public void Strike(AnimalMotion motion, Vector2 contact, float now, float weight)
        {
            bool wood = motion == AnimalMotion.Chop;
            bool metal = motion == AnimalMotion.Build;
            Color tint = wood ? new Color(0.82f, 0.57f, 0.28f, 0.9f) : metal ?
                new Color(1f, 0.85f, 0.48f, 0.95f) : new Color(0.70f, 0.79f, 0.79f, 0.9f);
            for (int i = 0; i < 5; i++)
            {
                float angle = (i * 37 + serial * 19) * Mathf.Deg2Rad;
                Vector2 velocity = new Vector2(Mathf.Cos(angle) * 0.55f, 0.45f + (i % 3) * 0.18f) * weight;
                Vector2 size = wood ? new Vector2(0.035f, 0.085f) : metal ?
                    new Vector2(0.027f, 0.065f) : Vector2.one * 0.055f;
                Emit(chip, contact, velocity, size, tint, now, metal ? 0.23f : 0.36f,
                    2.6f, i * 43, i % 2 == 0 ? 180 : -180, 31);
            }
            if (!metal)
                Emit(dust, contact, new Vector2(0, 0.13f), new Vector2(0.16f, 0.09f),
                    new Color(tint.r, tint.g, tint.b, 0.22f), now, 0.30f, 0, 0, 0, 19);
            serial++;
        }

        void Emit(Sprite sprite, Vector2 origin, Vector2 velocity, Vector2 scale, Color color,
            float now, float life, float gravity, float angle, float spin, int order)
        {
            ref Particle particle = ref particles[cursor];
            cursor = (cursor + 1) % particles.Length;
            particle.renderer.sprite = sprite;
            particle.renderer.sortingOrder = order;
            particle.renderer.enabled = true;
            particle.origin = origin; particle.velocity = velocity; particle.scale = scale;
            particle.color = color; particle.born = now; particle.life = life;
            particle.gravity = gravity; particle.angle = angle; particle.spin = spin;
        }

        public void Render(float now)
        {
            for (int i = 0; i < particles.Length; i++)
            {
                ref Particle particle = ref particles[i];
                if (!particle.renderer.enabled) continue;
                float age = Mathf.Max(0, now - particle.born);
                float t = age / particle.life;
                if (t >= 1) { particle.renderer.enabled = false; continue; }
                Vector2 position = particle.origin + particle.velocity * age +
                    Vector2.down * (0.5f * particle.gravity * age * age);
                float growth = particle.gravity == 0 ? 1 + t * 1.3f : 1 - t * 0.30f;
                particle.renderer.transform.position = new Vector3(position.x, position.y, 0);
                particle.renderer.transform.localScale = new Vector3(particle.scale.x * growth, particle.scale.y * growth, 1);
                particle.renderer.transform.localRotation = Quaternion.Euler(0, 0, particle.angle + particle.spin * age);
                Color color = particle.color;
                color.a *= 1 - Mathf.SmoothStep(0, 1, t);
                particle.renderer.color = color;
            }
        }
    }
}
