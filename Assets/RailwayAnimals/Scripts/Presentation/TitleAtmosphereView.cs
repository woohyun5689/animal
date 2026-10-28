using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // Decorative UI meshes for the painting and the logo, never raycast targets.
    // Background effects use the painting's UVs so light stays on its lantern
    // during camera drift. Logo highlights use the logo's own local bounds.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TitleAtmosphereView : MaskableGraphic
    {
        const float Tau = Mathf.PI * 2;
        const int FireflyCount = 28;
        const float FrameInterval = 1f / 30f;
        static readonly Vector2[] Stars = {
            new Vector2(0.08f, 0.95f), new Vector2(0.19f, 0.965f),
            new Vector2(0.36f, 0.982f), new Vector2(0.61f, 0.978f),
            new Vector2(0.93f, 0.94f), new Vector2(0.97f, 0.85f),
            new Vector2(0.94f, 0.75f), new Vector2(0.06f, 0.74f),
            new Vector2(0.15f, 0.67f), new Vector2(0.85f, 0.675f),
            new Vector2(0.40f, 0.65f), new Vector2(0.65f, 0.69f),
            new Vector2(0.23f, 0.80f), new Vector2(0.81f, 0.817f),
            new Vector2(0.30f, 0.937f), new Vector2(0.715f, 0.967f)
        };
        static readonly Vector3[] Lamps = {
            new Vector3(0.132f, 0.853f, 0.052f),
            new Vector3(0.660f, 0.542f, 0.065f),
            new Vector3(0.896f, 0.210f, 0.058f)
        };
        static readonly Vector2[] Reflections = {
            new Vector2(0.82f, 0.57f), new Vector2(0.91f, 0.59f),
            new Vector2(0.75f, 0.50f), new Vector2(0.34f, 0.60f)
        };
        static readonly Vector2[] LogoHighlights = {
            new Vector2(0.116f, 0.448f), new Vector2(0.346f, 0.636f),
            new Vector2(0.604f, 0.635f), new Vector2(0.866f, 0.451f),
            new Vector2(0.849f, 0.272f), new Vector2(0.490f, 0.110f),
            new Vector2(0.132f, 0.270f)
        };
        Rect artUv = new Rect(0, 0, 1, 1);
        float elapsed;
        bool hasFrame, logoOverlay;

        public static TitleAtmosphereView Create(Transform parent, bool forLogo = false)
        {
            var obj = new GameObject(forLogo ? "Title brass sparkles" : "Title atmosphere",
                typeof(RectTransform), typeof(CanvasRenderer));
            obj.SetActive(false);
            obj.transform.SetParent(parent, false);
            var view = obj.AddComponent<TitleAtmosphereView>();
            view.logoOverlay = forLogo;
            view.rectTransform.anchorMin = Vector2.zero;
            view.rectTransform.anchorMax = Vector2.one;
            view.rectTransform.offsetMin = view.rectTransform.offsetMax = Vector2.zero;
            view.raycastTarget = false;
            obj.SetActive(true);
            return view;
        }

        public void Render(float time, Rect visibleArtUv)
        {
            // Small camera drift can wait for the next mesh frame; a viewport
            // resize is applied immediately.
            bool cropChanged = Mathf.Abs(visibleArtUv.width - artUv.width) > 0.01f ||
                Mathf.Abs(visibleArtUv.height - artUv.height) > 0.01f;
            if (hasFrame && time >= elapsed && time - elapsed < FrameInterval && !cropChanged) return;
            elapsed = time;
            artUv = visibleArtUv;
            hasFrame = true;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect bounds = rectTransform.rect;
            if (!hasFrame || bounds.width <= 0 || bounds.height <= 0 || artUv.width <= 0 || artUv.height <= 0) return;
            if (logoOverlay)
            {
                DrawLogoHighlights(mesh, bounds);
                return;
            }
            float artWidth = bounds.width / artUv.width;
            DrawSteam(mesh, bounds, artWidth);
            DrawShootingStar(mesh, bounds, artWidth);

            for (int i = 0; i < Lamps.Length; i++)
            {
                Vector3 lamp = Lamps[i];
                Vector2 center = ToLocal(new Vector2(lamp.x, lamp.y), bounds);
                float breath = Wave(elapsed / (3.8f + i * 0.7f) + i * 0.31f);
                SoftGlow(mesh, center, artWidth * lamp.z * Mathf.Lerp(0.88f, 1.12f, breath),
                    Tint(1f, 0.67f, 0.22f, Mathf.Lerp(0.10f, 0.25f, breath)));
                SoftGlow(mesh, center, artWidth * lamp.z * 0.30f,
                    Tint(1f, 0.94f, 0.66f, Mathf.Lerp(0.08f, 0.19f, breath)));
            }
            for (int i = 0; i < Stars.Length; i++)
            {
                float pulse = Mathf.Pow(Wave(elapsed / (3.1f + Hash(i, 1) * 3f) + Hash(i, 2)), 5);
                Vector2 center = ToLocal(Stars[i], bounds);
                float size = artWidth * Mathf.Lerp(0.003f, 0.009f, pulse);
                SoftGlow(mesh, center, size * 3.2f, Tint(0.66f, 0.86f, 1f, pulse * 0.22f));
                Sparkle(mesh, center, size, Tint(1f, 0.95f, 0.76f, 0.12f + pulse * 0.76f));
            }
            for (int i = 0; i < Reflections.Length; i++)
            {
                float pulse = Mathf.Pow(Wave(elapsed / (4.1f + i * 0.4f) + i * 0.23f), 3);
                Vector2 center = ToLocal(Reflections[i], bounds);
                Diamond(mesh, center, artWidth * (0.008f + pulse * 0.009f), artWidth * 0.0018f,
                    Tint(1f, 0.83f, 0.46f, pulse * 0.42f));
            }
            for (int i = 0; i < FireflyCount; i++)
            {
                float phase = Hash(i, 3);
                float progress = Mathf.Repeat(elapsed / (7f + Hash(i, 4) * 6f) + phase, 1);
                float x = i % 3 == 0 ? 0.08f + Hash(i, 1) * 0.84f :
                    (i % 2 == 0 ? 0.07f : 0.85f) + Hash(i, 1) * 0.07f;
                x += Mathf.Sin(elapsed * 0.8f + phase * Tau) * 0.030f;
                float y = 0.04f + Hash(i, 5) * 0.30f + progress * 0.24f;
                float fade = Mathf.Pow(Mathf.Sin(progress * Mathf.PI), 2);
                float alpha = fade * (0.50f + Wave(elapsed / 2.4f + phase) * 0.45f);
                Vector2 center = ToLocal(new Vector2(x, y), bounds);
                float size = artWidth * (0.003f + Hash(i, 6) * 0.002f);
                SoftGlow(mesh, center, size * 5f, Tint(1f, 0.74f, 0.25f, alpha * 0.32f));
                SoftGlow(mesh, center, size, Tint(1f, 0.98f, 0.70f, alpha));
            }
        }

        void DrawSteam(VertexHelper mesh, Rect bounds, float artWidth)
        {
            // Rising groups of soft puffs follow the painted chimney. The
            // logo is above this layer, so the steam never hides the title.
            for (int i = 0; i < 7; i++)
            {
                float progress = Mathf.Repeat(elapsed / 4.4f + i / 7f, 1);
                float x = 0.600f - progress * 0.10f +
                    Mathf.Sin(elapsed * 0.55f + i) * progress * 0.012f;
                Vector2 center = ToLocal(new Vector2(x, 0.628f + progress * 0.14f), bounds);
                float radius = artWidth * Mathf.Lerp(0.014f, 0.052f, progress);
                float alpha = Mathf.Sin(progress * Mathf.PI) * 0.27f;
                SoftGlow(mesh, center, radius, Tint(1f, 0.95f, 0.84f, alpha));
                SoftGlow(mesh, center + new Vector2(-radius * 0.45f, radius * 0.25f),
                    radius * 0.72f, Tint(0.91f, 0.95f, 1f, alpha * 0.80f));
                SoftGlow(mesh, center + new Vector2(radius * 0.40f, -radius * 0.12f),
                    radius * 0.60f, Tint(1f, 0.92f, 0.77f, alpha * 0.65f));
            }
        }

        void DrawShootingStar(VertexHelper mesh, Rect bounds, float artWidth)
        {
            float phase = Mathf.Repeat(elapsed + 0.20f, 7.8f);
            if (phase > 1.25f) return;
            float progress = phase / 1.25f;
            float alpha = Mathf.Sin(progress * Mathf.PI) * 0.92f;
            Vector2 start = ToLocal(new Vector2(0.98f, 0.975f), bounds);
            Vector2 end = ToLocal(new Vector2(0.58f, 0.76f), bounds);
            Vector2 head = Vector2.Lerp(start, end, progress);
            Vector2 tail = head - (end - start).normalized * artWidth * 0.17f;
            Trail(mesh, head, tail, artWidth * 0.003f, Tint(0.72f, 0.88f, 1f, alpha));
            SoftGlow(mesh, head, artWidth * 0.016f, Tint(0.72f, 0.88f, 1f, alpha * 0.50f));
            Sparkle(mesh, head, artWidth * 0.005f, Tint(1f, 0.98f, 0.86f, alpha));
        }

        void DrawLogoHighlights(VertexHelper mesh, Rect bounds)
        {
            for (int i = 0; i < LogoHighlights.Length; i++)
            {
                float pulse = Mathf.Pow(Wave(elapsed / (2.6f + Hash(i, 2) * 1.6f) + Hash(i, 4)), 7);
                Vector2 uv = LogoHighlights[i];
                Vector2 center = new Vector2(bounds.xMin + uv.x * bounds.width, bounds.yMin + uv.y * bounds.height);
                float size = bounds.width * Mathf.Lerp(0.005f, 0.016f, pulse);
                SoftGlow(mesh, center, size * 3.2f, Tint(1f, 0.76f, 0.28f, pulse * 0.38f));
                Sparkle(mesh, center, size, Tint(1f, 0.98f, 0.80f, pulse * 0.96f));
            }
        }

        static void Trail(VertexHelper mesh, Vector2 head, Vector2 tail, float width, Color tint)
        {
            Vector2 direction = (head - tail).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x) * width;
            Color clear = tint; clear.a = 0;
            int first = mesh.currentVertCount;
            mesh.AddVert(head - normal, tint, Vector2.zero);
            mesh.AddVert(head + normal, tint, Vector2.zero);
            mesh.AddVert(tail + normal * 0.12f, clear, Vector2.zero);
            mesh.AddVert(tail - normal * 0.12f, clear, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        Vector2 ToLocal(Vector2 uv, Rect bounds)
        {
            return new Vector2(bounds.xMin + (uv.x - artUv.x) / artUv.width * bounds.width,
                bounds.yMin + (uv.y - artUv.y) / artUv.height * bounds.height);
        }

        static float Hash(int index, int seed) => ((index * 37 + seed * 17) % 101) / 100f;
        static float Wave(float cycle) => 0.5f + 0.5f * Mathf.Sin(cycle * Tau);
        static Color Tint(float r, float g, float b, float a) => new Color(r, g, b, a);

        static void SoftGlow(VertexHelper mesh, Vector2 center, float radius, Color tint)
        {
            if (tint.a < 0.005f) return;
            const int segments = 16;
            int first = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            Color edge = tint; edge.a = 0;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Tau / segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, edge, Vector2.zero);
            }
            for (int i = 0; i < segments; i++)
                mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % segments);
        }

        static void Sparkle(VertexHelper mesh, Vector2 center, float size, Color tint)
        {
            Diamond(mesh, center, size * 0.20f, size, tint);
            Diamond(mesh, center, size * 0.75f, size * 0.16f, tint);
        }

        static void Diamond(VertexHelper mesh, Vector2 center, float width, float height, Color tint)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(center + Vector2.left * width, tint, Vector2.zero);
            mesh.AddVert(center + Vector2.down * height, tint, Vector2.zero);
            mesh.AddVert(center + Vector2.right * width, tint, Vector2.zero);
            mesh.AddVert(center + Vector2.up * height, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}

