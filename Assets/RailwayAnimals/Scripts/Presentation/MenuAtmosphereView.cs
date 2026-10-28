using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    public enum MenuAtmosphere { Workshop, StageMap, Frame, Pause, Victory, Retry }

    // A bounded UI particle mesh. It neither reads input nor advances the game,
    // uses no global random state, and lives inside its screen's safe-area layout.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuAtmosphereView : MaskableGraphic
    {
        const float Tau = Mathf.PI * 2;
        const float FrameInterval = 1f / 30f;
        const float BurstLifetime = 1.05f;
        const int BurstCapacity = 6;
        static readonly Color Gold = new Color(1f, 0.76f, 0.32f);
        static readonly Color Mint = new Color(0.61f, 1f, 0.80f);
        static readonly Color Sky = new Color(0.65f, 0.84f, 1f);
        // Coordinates match the existing 720 x 1280 paintings, measured from top left.
        static readonly Vector3[] WorkshopLamps = {
            new Vector3(0.048f, 0.165f, 0.075f), new Vector3(0.952f, 0.165f, 0.075f),
            new Vector3(0.191f, 0.301f, 0.040f), new Vector3(0.349f, 0.302f, 0.036f),
            new Vector3(0.743f, 0.402f, 0.045f), new Vector3(0.956f, 0.431f, 0.050f),
            new Vector3(0.335f, 0.613f, 0.065f), new Vector3(0.692f, 0.489f, 0.065f)
        };
        static readonly Vector3[] MapLamps = {
            new Vector3(0.136f, 0.246f, 0.038f), new Vector3(0.242f, 0.296f, 0.035f),
            new Vector3(0.366f, 0.421f, 0.040f), new Vector3(0.731f, 0.470f, 0.045f),
            new Vector3(0.527f, 0.597f, 0.042f), new Vector3(0.412f, 0.650f, 0.040f),
            new Vector3(0.756f, 0.304f, 0.036f), new Vector3(0.623f, 0.225f, 0.032f),
            new Vector3(0.789f, 0.186f, 0.034f), new Vector3(0.867f, 0.135f, 0.030f),
            new Vector3(0.963f, 0.134f, 0.030f)
        };
        struct Burst
        {
            public bool Active, OnIcon;
            public float Started, Radius;
            public Vector2 Center;
            public Color Tint;
        }
        readonly Burst[] bursts = new Burst[BurstCapacity];
        RectTransform clipRoot;
        MenuAtmosphere style;
        Color accent = Gold;
        Vector2 selectedStation;
        float elapsed, lastMeshTime = -1;
        int nextBurst;
        bool hasStation, applicationPaused, applicationFocused;

        public static MenuAtmosphereView Create(Transform parent, MenuAtmosphere appearance, Color? tint = null)
        {
            // Clip only this decoration, leaving existing button and badge layout alone.
            var clip = new GameObject(appearance + " effect bounds", typeof(RectTransform), typeof(RectMask2D));
            clip.SetActive(false);
            var clipRect = (RectTransform)clip.transform;
            clipRect.SetParent(parent, false);
            Stretch(clipRect);
            var obj = new GameObject(appearance + " atmosphere", typeof(RectTransform), typeof(CanvasRenderer));
            obj.transform.SetParent(clipRect, false);
            var view = obj.AddComponent<MenuAtmosphereView>();
            view.clipRoot = clipRect;
            view.style = appearance;
            view.accent = tint ?? Gold;
            view.raycastTarget = false;
            Stretch(view.rectTransform);
            clip.SetActive(true);
            return view;
        }

        public void SetAppearance(MenuAtmosphere appearance, Color tint)
        {
            if (style == appearance && accent == tint) return;
            style = appearance;
            accent = tint;
            SetVerticesDirty();
        }

        public void SelectStation(Vector2 pointFromTopLeft, bool animate)
        {
            selectedStation = new Vector2(pointFromTopLeft.x / 720f, 1f - pointFromTopLeft.y / 1280f);
            hasStation = true;
            if (animate) AddBurst(selectedStation, Mint, 46f);
            SetVerticesDirty();
        }

        // Call only after the host confirms a gift, equipment change or upgrade.
        // The presentation never grants resources or infers success from a click.
        public void Celebrate(RectTransform target, Color tint)
        {
            if (target == null || !isActiveAndEnabled) return;
            Rect bounds = rectTransform.rect;
            if (bounds.width <= 0 || bounds.height <= 0) return;
            Vector2 local = rectTransform.InverseTransformPoint(target.TransformPoint(target.rect.center));
            Vector2 normalized = new Vector2((local.x - bounds.xMin) / bounds.width,
                (local.y - bounds.yMin) / bounds.height);
            float radius = Mathf.Clamp(Mathf.Min(target.rect.width, target.rect.height) * 0.46f, 18f, 56f);
            AddBurst(normalized, tint, radius, true);
            // A brief icon sparkle can sit above the icon. All text and touch
            // targets remain intact; the mesh is never a raycast target.
            clipRoot.SetAsLastSibling();
        }

        void AddBurst(Vector2 center, Color tint, float radius, bool onIcon = false)
        {
            bursts[nextBurst] = new Burst { Active = true, Started = elapsed,
                Center = center, Tint = tint, Radius = radius, OnIcon = onIcon };
            nextBurst = (nextBurst + 1) % BurstCapacity;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            applicationFocused = Application.isFocused;
            elapsed = 0;
            lastMeshTime = -1;
            nextBurst = 0;
            for (int i = 0; i < bursts.Length; i++) bursts[i].Active = false;
        }

        void Update()
        {
            if (applicationPaused || !applicationFocused) return;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (elapsed - lastMeshTime < FrameInterval) return;
            lastMeshTime = elapsed;
            SetVerticesDirty();
        }

        void OnApplicationPause(bool paused) { applicationPaused = paused; }
        void OnApplicationFocus(bool focused) { applicationFocused = focused; }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect bounds = rectTransform.rect;
            if (bounds.width <= 0 || bounds.height <= 0) return;
            switch (style)
            {
                case MenuAtmosphere.Workshop: DrawWorkshop(mesh, bounds); break;
                case MenuAtmosphere.StageMap: DrawMap(mesh, bounds); break;
                case MenuAtmosphere.Frame: DrawFrame(mesh, bounds); break;
                case MenuAtmosphere.Pause: DrawQuietMenu(mesh, bounds, false); break;
                case MenuAtmosphere.Victory:
                    DrawQuietMenu(mesh, bounds, true);
                    DrawConfetti(mesh, bounds);
                    break;
                case MenuAtmosphere.Retry: DrawQuietMenu(mesh, bounds, false); break;
            }
            DrawBursts(mesh, bounds);
        }

        void DrawWorkshop(VertexHelper mesh, Rect bounds)
        {
            DrawLamps(mesh, bounds, WorkshopLamps);
            DrawSteam(mesh, bounds, new Vector2(0.618f, 0.386f), 0.15f, 0.09f, true);
            DrawMotes(mesh, bounds, 24, 0.22f, 0.78f, Gold, false);
            // Occasional workshop embers drift up beside the engine, away from faces.
            for (int i = 0; i < 9; i++)
            {
                float phase = Mathf.Repeat(elapsed + i * 0.14f, 5.4f);
                if (phase > 1.35f) continue;
                float p = phase / 1.35f;
                Vector2 uv = new Vector2(0.49f + (Hash(i, 8) - 0.5f) * p * 0.12f,
                    0.637f - p * 0.075f + p * p * 0.035f);
                float alpha = Mathf.Sin(p * Mathf.PI) * 0.85f;
                Vector2 center = FromTop(bounds, uv);
                Glow(mesh, center, bounds.width * 0.009f, Alpha(Gold, alpha * 0.24f));
                Sparkle(mesh, center, bounds.width * 0.003f, Alpha(Gold, alpha));
            }
            DrawGlint(mesh, FromTop(bounds, new Vector2(0.679f, 0.441f)), 5f, elapsed / 4.8f);
            DrawGlint(mesh, FromTop(bounds, new Vector2(0.595f, 0.571f)), 4f, elapsed / 5.6f + 0.4f);
        }

        void DrawMap(VertexHelper mesh, Rect bounds)
        {
            DrawLamps(mesh, bounds, MapLamps);
            DrawSteam(mesh, bounds, new Vector2(0.28f, 0.515f), 0.11f, 0.07f, false);
            DrawMotes(mesh, bounds, 26, 0.28f, 0.73f, Mint, false);
            for (int i = 0; i < 13; i++)
            {
                Vector2 uv = new Vector2(0.09f + Hash(i, 1) * 0.82f, 0.012f + Hash(i, 4) * 0.13f);
                float pulse = Mathf.Pow(Wave(elapsed / (3f + Hash(i, 5) * 3f) + Hash(i, 2)), 5);
                Vector2 center = FromTop(bounds, uv);
                Glow(mesh, center, 13f, Alpha(Sky, pulse * 0.21f));
                Sparkle(mesh, center, 2f + pulse * 3.5f, Alpha(NightHudTheme.Cream, pulse * 0.8f));
            }
            // A few glints travel down the painted waterfall, with no map motion.
            for (int i = 0; i < 8; i++)
            {
                float p = Mathf.Repeat(elapsed / 3.8f + i / 8f, 1f);
                Vector2 center = FromTop(bounds, new Vector2(0.932f + Mathf.Sin(i * 2f) * 0.028f, 0.30f + p * 0.38f));
                Glow(mesh, center, 12f, Alpha(Sky, Mathf.Sin(p * Mathf.PI) * 0.16f));
                Diamond(mesh, center, 2f, 8f, 0, Alpha(Sky, Mathf.Sin(p * Mathf.PI) * 0.4f));
            }
            if (!hasStation) return;
            Vector2 station = FromNormalized(bounds, selectedStation);
            float size = bounds.width / 720f;
            float breath = Wave(elapsed / 2.8f);
            Glow(mesh, station, 78f * size, Alpha(Mint, 0.10f + breath * 0.12f));
            Ring(mesh, station, (54f + breath * 3f) * size, 1.6f * size, Alpha(Mint, 0.48f + breath * 0.30f));
            for (int i = 0; i < 3; i++)
            {
                float angle = elapsed * 0.7f + i * Tau / 3f;
                Vector2 point = station + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (55f * size);
                Glow(mesh, point, 9f * size, Alpha(Mint, 0.4f));
                Sparkle(mesh, point, 4f * size, Alpha(NightHudTheme.Cream, 0.9f));
            }
        }

        void DrawLamps(VertexHelper mesh, Rect bounds, Vector3[] lamps)
        {
            for (int i = 0; i < lamps.Length; i++)
            {
                Vector3 lamp = lamps[i];
                Vector2 center = FromTop(bounds, new Vector2(lamp.x, lamp.y));
                float pulse = Wave(elapsed / (3.4f + i * 0.17f) + i * 0.27f);
                float radius = bounds.width * lamp.z;
                Glow(mesh, center, radius * (0.88f + pulse * 0.22f), Alpha(Gold, 0.12f + pulse * 0.17f));
                Glow(mesh, center, radius * 0.30f, Alpha(NightHudTheme.Cream, 0.08f + pulse * 0.13f));
            }
        }

        void DrawSteam(VertexHelper mesh, Rect bounds, Vector2 chimney, float rise, float drift, bool warm)
        {
            Color tint = warm ? new Color(1f, 0.88f, 0.70f) : new Color(0.82f, 0.92f, 1f);
            for (int i = 0; i < 7; i++)
            {
                float p = Mathf.Repeat(elapsed / 4.8f + i / 7f, 1f);
                Vector2 uv = chimney + new Vector2(-drift * p + Mathf.Sin(elapsed * 0.8f + i) * p * 0.012f, -rise * p);
                Vector2 center = FromTop(bounds, uv);
                float radius = bounds.width * Mathf.Lerp(0.012f, 0.042f, p);
                float alpha = Mathf.Sin(p * Mathf.PI) * (warm ? 0.22f : 0.18f);
                Glow(mesh, center, radius, Alpha(tint, alpha));
                Glow(mesh, center + new Vector2(-radius * 0.45f, radius * 0.24f), radius * 0.7f, Alpha(tint, alpha * 0.7f));
            }
        }

        void DrawMotes(VertexHelper mesh, Rect bounds, int count, float top, float bottom, Color tint, bool edgesOnly)
        {
            for (int i = 0; i < count; i++)
            {
                float seed = Hash(i, 3);
                float p = Mathf.Repeat(elapsed / (7f + Hash(i, 4) * 7f) + seed, 1f);
                float x = edgesOnly ? (i % 2 == 0 ? 0.025f : 0.94f) + Hash(i, 1) * 0.035f :
                    0.045f + Hash(i, 1) * 0.91f;
                x += Mathf.Sin(elapsed * 0.65f + seed * Tau) * (edgesOnly ? 0.008f : 0.02f);
                float y = Mathf.Lerp(bottom, top, p);
                float alpha = Mathf.Sin(p * Mathf.PI) * (0.36f + Wave(elapsed / 2.2f + seed) * 0.5f);
                Vector2 center = FromTop(bounds, new Vector2(x, y));
                float radius = 1.5f + Hash(i, 7) * 1.5f;
                Glow(mesh, center, radius * 4.5f, Alpha(tint, alpha * 0.26f));
                Glow(mesh, center, radius, Alpha(NightHudTheme.Cream, alpha));
            }
        }

        void DrawFrame(VertexHelper mesh, Rect bounds)
        {
            // Keep highlights on the outer rim, clear of captions and controls.
            float pulse = Wave(elapsed / 3.6f);
            float left = bounds.xMin + 10f, right = bounds.xMax - 10f;
            float top = bounds.yMax - 10f, bottom = bounds.yMin + 10f;
            Line(mesh, new Vector2(left + 14f, top), new Vector2(right - 14f, top), 1.4f, Alpha(accent, 0.24f + pulse * 0.2f));
            Line(mesh, new Vector2(left + 14f, bottom), new Vector2(right - 14f, bottom), 1f, Alpha(accent, 0.13f + pulse * 0.12f));
            for (int i = 0; i < 4; i++)
            {
                Vector2 corner = new Vector2(i % 2 == 0 ? left : right, i < 2 ? top : bottom);
                float signX = i % 2 == 0 ? 1f : -1f;
                float signY = i < 2 ? -1f : 1f;
                Line(mesh, corner, corner + new Vector2(signX * 18f, 0), 2f, Alpha(accent, 0.65f));
                Line(mesh, corner, corner + new Vector2(0, signY * 18f), 2f, Alpha(accent, 0.65f));
                Glow(mesh, corner, 11f, Alpha(accent, 0.10f + pulse * 0.12f));
            }
            float sweep = Mathf.Repeat(elapsed + 0.2f, 5.4f);
            if (sweep < 1.8f)
            {
                float p = sweep / 1.8f;
                Vector2 center = new Vector2(Mathf.Lerp(left + 20f, right - 20f, p), top);
                float alpha = Mathf.Sin(p * Mathf.PI);
                Glow(mesh, center, 17f, Alpha(accent, alpha * 0.28f));
                Sparkle(mesh, center, 5f, Alpha(NightHudTheme.Cream, alpha * 0.95f));
            }
            for (int i = 0; i < 6; i++)
            {
                float p = Mathf.Repeat(elapsed / 5.5f + i / 6f, 1f);
                Vector2 center = new Vector2(i % 2 == 0 ? left : right, Mathf.Lerp(bottom + 28f, top - 28f, p));
                Glow(mesh, center, 3f, Alpha(accent, Mathf.Sin(p * Mathf.PI) * 0.7f));
            }
        }

        void DrawQuietMenu(VertexHelper mesh, Rect bounds, bool celebrating)
        {
            Color tint = celebrating ? Gold : Mint;
            DrawMotes(mesh, bounds, celebrating ? 24 : 14, 0.06f, 0.94f, tint, true);
            float pulse = Wave(elapsed / 5f);
            Glow(mesh, FromTop(bounds, new Vector2(0.22f, 0.12f)), bounds.width * 0.25f, Alpha(tint, 0.05f + pulse * 0.04f));
            Glow(mesh, FromTop(bounds, new Vector2(0.82f, 0.86f)), bounds.width * 0.24f, Alpha(tint, 0.09f - pulse * 0.04f));
            for (int i = 0; i < 8; i++)
            {
                Vector2 uv = new Vector2(0.12f + Hash(i, 2) * 0.76f,
                    i % 2 == 0 ? 0.06f + Hash(i, 6) * 0.12f : 0.84f + Hash(i, 6) * 0.10f);
                float glow = Mathf.Pow(Wave(elapsed / (3.6f + Hash(i, 5) * 2f) + Hash(i, 7)), 5);
                Sparkle(mesh, FromTop(bounds, uv), 2f + glow * 4f, Alpha(tint, glow * 0.72f));
            }
        }

        void DrawConfetti(VertexHelper mesh, Rect bounds)
        {
            // One finite shower on screen entry, never a repeating reward event.
            if (elapsed > 3.8f) return;
            for (int i = 0; i < 48; i++)
            {
                float age = elapsed - Hash(i, 1) * 0.65f;
                float life = 2.4f + Hash(i, 4) * 0.7f;
                if (age < 0 || age > life) continue;
                float p = age / life;
                float x = 0.06f + Hash(i, 2) * 0.88f + Mathf.Sin(age * 2.8f + i) * 0.035f;
                float y = 0.025f + p * 0.93f;
                float alpha = Mathf.Clamp01(age * 7f) * Mathf.Clamp01((1f - p) * 4f) * 0.9f;
                Vector2 center = FromTop(bounds, new Vector2(x, y));
                Color tint = i % 3 == 0 ? Mint : i % 3 == 1 ? Gold : NightHudTheme.Cream;
                float width = 2f + Mathf.Abs(Mathf.Sin(age * 6f + i)) * 2.5f;
                Diamond(mesh, center, width, 5.5f, age * 2f + i, Alpha(tint, alpha));
            }
        }

        void DrawBursts(VertexHelper mesh, Rect bounds)
        {
            for (int b = 0; b < bursts.Length; b++)
            {
                Burst burst = bursts[b];
                if (!burst.Active) continue;
                float age = elapsed - burst.Started;
                if (age > BurstLifetime) { bursts[b].Active = false; continue; }
                float p = Mathf.Clamp01(age / BurstLifetime);
                float spread = 1f - Mathf.Pow(1f - p, 3);
                float alpha = Mathf.Sin(Mathf.Min(1f, p * 3f) * Mathf.PI * 0.5f) * (1f - p);
                Vector2 origin = FromNormalized(bounds, burst.Center);
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Tau / 16f + b * 0.37f;
                    float radius = burst.OnIcon ? Mathf.Lerp(burst.Radius * 0.55f, burst.Radius + 2f, spread) :
                        burst.Radius + spread * (18f + Hash(i, 2) * 28f);
                    Vector2 point = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    if (!burst.OnIcon) point.y += p * 13f;
                    // Keep transient particles inside their panel or map.
                    if (point.x < bounds.xMin + 9f || point.x > bounds.xMax - 9f ||
                        point.y < bounds.yMin + 9f || point.y > bounds.yMax - 9f) continue;
                    Glow(mesh, point, 8f, Alpha(burst.Tint, alpha * 0.22f));
                    Sparkle(mesh, point, (3f + Hash(i, 5) * 2.5f) * (1f - p * 0.5f), Alpha(burst.Tint, alpha));
                }
            }
        }

        static void DrawGlint(VertexHelper mesh, Vector2 center, float radius, float phase)
        {
            float pulse = Mathf.Pow(Wave(phase), 7);
            Glow(mesh, center, radius * 4f, Alpha(Gold, pulse * 0.26f));
            Sparkle(mesh, center, radius * (0.6f + pulse), Alpha(NightHudTheme.Cream, pulse * 0.9f));
        }

        static Vector2 FromTop(Rect rect, Vector2 uv) =>
            new Vector2(rect.xMin + uv.x * rect.width, rect.yMax - uv.y * rect.height);
        static Vector2 FromNormalized(Rect rect, Vector2 uv) =>
            new Vector2(rect.xMin + uv.x * rect.width, rect.yMin + uv.y * rect.height);
        static float Hash(int index, int seed) => ((index * 37 + seed * 17) % 101) / 100f;
        static float Wave(float cycle) => 0.5f + 0.5f * Mathf.Sin(cycle * Tau);
        static Color Alpha(Color tint, float alpha) { tint.a = alpha; return tint; }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static void Glow(VertexHelper mesh, Vector2 center, float radius, Color tint)
        {
            if (tint.a < 0.005f) return;
            const int segments = 16;
            int first = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            Color clear = Alpha(tint, 0);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Tau / segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, clear, Vector2.zero);
            }
            for (int i = 0; i < segments; i++)
                mesh.AddTriangle(first, first + i + 1, first + (i + 1) % segments + 1);
        }

        static void Ring(VertexHelper mesh, Vector2 center, float radius, float width, Color tint)
        {
            const int segments = 48;
            int first = mesh.currentVertCount;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Tau / segments;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + direction * (radius - width * 0.5f), tint, Vector2.zero);
                mesh.AddVert(center + direction * (radius + width * 0.5f), tint, Vector2.zero);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % segments * 2;
                mesh.AddTriangle(a, a + 1, b + 1);
                mesh.AddTriangle(a, b + 1, b);
            }
        }

        static void Sparkle(VertexHelper mesh, Vector2 center, float size, Color tint)
        {
            if (tint.a < 0.005f) return;
            Diamond(mesh, center, size * 0.22f, size, 0, tint);
            Diamond(mesh, center, size * 0.78f, size * 0.18f, 0, tint);
        }

        static void Diamond(VertexHelper mesh, Vector2 center, float width, float height, float angle, Color tint)
        {
            Vector2 horizontal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * width;
            Vector2 vertical = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * height;
            int first = mesh.currentVertCount;
            mesh.AddVert(center - horizontal, tint, Vector2.zero);
            mesh.AddVert(center - vertical, tint, Vector2.zero);
            mesh.AddVert(center + horizontal, tint, Vector2.zero);
            mesh.AddVert(center + vertical, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint)
        {
            Vector2 direction = (b - a).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x) * width * 0.5f;
            int first = mesh.currentVertCount;
            mesh.AddVert(a - normal, tint, Vector2.zero);
            mesh.AddVert(a + normal, tint, Vector2.zero);
            mesh.AddVert(b + normal, tint, Vector2.zero);
            mesh.AddVert(b - normal, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
