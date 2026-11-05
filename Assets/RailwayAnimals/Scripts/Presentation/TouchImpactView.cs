using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // A small, reusable mesh pool. Cosmetic only: no raycaster, no input consumption.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TouchImpactView : MaskableGraphic
    {
        const float Lifetime = 0.42f;
        struct Burst { public Vector2 point; public float born; public bool active; }
        readonly Burst[] bursts = new Burst[8];
        GameBootstrap host;
        RectTransform safeArea;
        int nextBurst;
        bool paused;
        bool effectsEnabled;
        bool acceptsNewTouches;

        public static TouchImpactView Create(Transform parent, GameBootstrap owner)
        {
            var layer = new GameObject("Touch effects safe area", typeof(RectTransform), typeof(Canvas), typeof(RectMask2D));
            layer.transform.SetParent(parent, false);
            var canvas = layer.GetComponent<Canvas>();
            canvas.overrideSorting = true; canvas.sortingOrder = 200;
            // Custom MaskableGraphic subclasses must provide their own renderer.
            // Create it before the graphic can run OnEnable or enter mask clipping.
            var graphic = new GameObject("Touch ripples", typeof(RectTransform), typeof(CanvasRenderer));
            graphic.SetActive(false);
            graphic.transform.SetParent(layer.transform, false);
            var view = graphic.AddComponent<TouchImpactView>();
            view.host = owner;
            view.safeArea = layer.GetComponent<RectTransform>();
            view.rectTransform.anchorMin = Vector2.zero; view.rectTransform.anchorMax = Vector2.one;
            view.rectTransform.offsetMin = view.rectTransform.offsetMax = Vector2.zero;
            view.raycastTarget = false;
            view.RefreshSafeArea();
            graphic.SetActive(true);
            return view;
        }

        public void SetEffectsEnabled(bool value)
        {
            effectsEnabled = acceptsNewTouches = value;
            // A menu tap must not leave a ripple over the newly opened game.
            if (!value) ClearBursts();
        }

        // Let the accepted title/menu tap finish under the fading loading layer,
        // while ignoring all further touches until the destination is ready.
        public void FinishCurrentEffects() => acceptsNewTouches = false;

        void Update()
        {
            if (!effectsEnabled || safeArea == null) return;
            RefreshSafeArea();
            if (paused || !Application.isFocused || host.AdvertisingOverlayOpen) return;
            bool dirty = false;
            for (int i = 0; i < bursts.Length; i++)
            {
                if (!bursts[i].active) continue;
                dirty = true;
                if (Time.unscaledTime - bursts[i].born >= Lifetime) bursts[i].active = false;
            }
            // Touch events take precedence over mouse emulation. A drag or held
            // finger makes just one burst; two-finger camera gestures remain intact.
            if (acceptsNewTouches && Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began) dirty |= Emit(touch.position);
                }
            }
            else if (acceptsNewTouches && Input.GetMouseButtonDown(0)) dirty |= Emit(Input.mousePosition);
            if (dirty) SetVerticesDirty();
        }

        void RefreshSafeArea()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = host.ContentSafeArea;
            safeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }

        bool Emit(Vector2 screenPoint)
        {
            if (!host.ContentSafeArea.Contains(screenPoint)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, null, out var local)) return false;
            bursts[nextBurst] = new Burst { point = local, born = Time.unscaledTime, active = true };
            nextBurst = (nextBurst + 1) % bursts.Length;
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!effectsEnabled) return;
            foreach (var burst in bursts)
            {
                if (!burst.active) continue;
                float t = Mathf.Clamp01((Time.unscaledTime - burst.born) / Lifetime);
                float ease = 1 - (1 - t) * (1 - t);
                float alpha = (1 - t) * 0.85f;
                var gold = NightHudTheme.Amber; gold.a = alpha;
                var mint = NightHudTheme.Mint; mint.a = alpha * 0.65f;
                var cream = NightHudTheme.Cream; cream.a = alpha;
                Ring(mesh, burst.point, Mathf.Lerp(9, 46, ease), Mathf.Lerp(3.2f, 1, t), gold);
                Ring(mesh, burst.point, Mathf.Lerp(3, 28, ease), 1.5f, mint);
                for (int i = 0; i < 6; i++)
                {
                    float angle = (i * 60 + 15) * Mathf.Deg2Rad;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 center = burst.point + direction * Mathf.Lerp(12, 55, ease);
                    float size = Mathf.Lerp(5, 0.8f, t);
                    Diamond(mesh, center, size, cream);
                }
            }
        }

        static void Ring(VertexHelper mesh, Vector2 center, float radius, float thickness, Color tint)
        {
            const int segments = 40;
            for (int i = 0; i < segments; i++)
            {
                float a = i * 2 * Mathf.PI / segments, b = (i + 1) * 2 * Mathf.PI / segments;
                var first = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var second = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                Quad(mesh, center + first * radius, center + first * (radius - thickness),
                    center + second * (radius - thickness), center + second * radius, tint);
            }
        }

        static void Diamond(VertexHelper mesh, Vector2 center, float size, Color tint)
        {
            Quad(mesh, center + Vector2.left * size * 0.55f, center + Vector2.down * size,
                center + Vector2.right * size * 0.55f, center + Vector2.up * size, tint);
        }

        static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero); mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero); mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2); mesh.AddTriangle(start, start + 2, start + 3);
        }

        void ClearBursts()
        {
            for (int i = 0; i < bursts.Length; i++) bursts[i].active = false;
            SetVerticesDirty();
        }
        void OnApplicationFocus(bool focused) { if (!focused) ClearBursts(); }
        void OnApplicationPause(bool value) { paused = value; if (value) ClearBursts(); }
    }
}
