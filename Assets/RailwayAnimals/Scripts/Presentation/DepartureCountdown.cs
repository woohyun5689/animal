using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // Display only. The host owns timing and keeps simulation/input suspended.
    public sealed class DepartureCountdown : System.IDisposable
    {
        readonly GameObject root;
        readonly RectTransform bounds;
        readonly Image graphic;
        readonly Text heading, caption, fallback;
        readonly Sprite[] frames = new Sprite[4];
        static readonly string[] Labels = { "3", "2", "1", "스타트!" };

        public DepartureCountdown(Transform parent, Font font)
        {
            bounds = Rect("Departure countdown", parent);
            bounds.anchorMin = Vector2.zero; bounds.anchorMax = Vector2.one;
            bounds.offsetMin = bounds.offsetMax = Vector2.zero;
            root = bounds.gameObject;
            var veil = root.AddComponent<Image>();
            var veilColor = NightHudTheme.Veil; veilColor.a = 0.72f;
            veil.color = veilColor;
            // A full-safe-area raycast surface blocks buttons and world taps.
            veil.raycastTarget = true;

            heading = Label("Stage name", font, 30, 0.76f, 90);
            heading.color = NightHudTheme.Cream;
            graphic = Rect("Countdown sprite", bounds).gameObject.AddComponent<Image>();
            graphic.rectTransform.anchorMin = graphic.rectTransform.anchorMax = Vector2.one * 0.5f;
            graphic.preserveAspect = true;
            graphic.raycastTarget = false;
            fallback = Label("Countdown fallback", font, 120, 0.5f, 180);
            fallback.color = NightHudTheme.Amber;
            caption = Label("Countdown caption", font, 24, 0.25f, 90);
            caption.color = NightHudTheme.Cream;

            var atlas = Resources.Load<Texture2D>("Art/DepartureCountdown-v1");
            if (atlas != null)
            {
                float width = atlas.width * 0.5f, height = atlas.height * 0.5f;
                for (int i = 0; i < frames.Length; i++)
                {
                    var region = new Rect((i % 2) * width, (1 - i / 2) * height, width, height);
                    frames[i] = Sprite.Create(atlas, region, Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
                    frames[i].name = "Countdown " + Labels[i];
                }
            }
            root.SetActive(false);
        }

        public void Render(float elapsed, string title, bool tutorial)
        {
            bool visible = elapsed >= 0;
            root.SetActive(visible);
            if (!visible) return;
            root.transform.SetAsLastSibling();
            int index = Mathf.Min(3, Mathf.FloorToInt(elapsed));
            float beat = index == 3 ? elapsed - 3 : elapsed % 1;
            heading.text = title;
            caption.text = tutorial ? "친구들과 첫 철도를 만들어 봐요!" : "동물 친구들과 출발 준비!";
            graphic.sprite = frames[index];
            graphic.enabled = frames[index] != null;
            fallback.gameObject.SetActive(frames[index] == null);
            fallback.text = Labels[index];
            float side = Mathf.Min(bounds.rect.width * (index == 3 ? 0.88f : 0.60f), bounds.rect.height * 0.46f);
            graphic.rectTransform.sizeDelta = Vector2.one * side;
            float scale = Mathf.Lerp(1.10f, 1f, Mathf.SmoothStep(0, 1, beat / 0.22f));
            graphic.rectTransform.localScale = Vector3.one * scale;
            graphic.color = new Color(1, 1, 1, index == 3 ? 1 - Mathf.InverseLerp(0.38f, 0.6f, beat) : 1);
        }

        Text Label(string name, Font font, int size, float y, float height)
        {
            var rect = Rect(name, bounds);
            rect.anchorMin = new Vector2(0.06f, y); rect.anchorMax = new Vector2(0.94f, y);
            rect.sizeDelta = new Vector2(0, height);
            var label = rect.gameObject.AddComponent<Text>();
            NightHudTheme.StyleText(label, font, size, TextAnchor.MiddleCenter, size >= 28);
            label.resizeTextMinSize = size / 2; label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            return label;
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj.GetComponent<RectTransform>();
        }

        public void Dispose()
        {
            foreach (var frame in frames) if (frame != null) Object.Destroy(frame);
        }
    }
}
