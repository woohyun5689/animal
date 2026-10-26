using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    public enum HudSurface { Panel, Primary, Selected, Card }

    // One material and type system for every screen. Artwork contains no labels;
    // live values, selection state and button input stay in the presentation layer.
    public sealed class NightHudTheme
    {
        public static readonly Color Backdrop = new Color32(13, 29, 32, 255);
        public static readonly Color Panel = new Color32(24, 53, 56, 255);
        public static readonly Color Brass = new Color32(184, 149, 91, 255);
        public static readonly Color Cream = new Color32(246, 234, 207, 255);
        public static readonly Color Muted = new Color32(176, 195, 186, 255);
        public static readonly Color Mint = new Color32(168, 216, 184, 255);
        public static readonly Color Teal = new Color32(54, 88, 78, 255);
        public static readonly Color Blue = new Color32(32, 63, 67, 255);
        public static readonly Color Amber = new Color32(231, 190, 119, 255);
        public static readonly Color Danger = new Color32(237, 155, 133, 255);
        public static readonly Color Ink = new Color32(39, 43, 33, 255);
        public static readonly Color Veil = new Color(0.025f, 0.06f, 0.065f, 0.88f);

        readonly Texture2D fillTexture, frameTexture, railTexture;
        readonly Sprite[] surfaces = new Sprite[4];
        public readonly Sprite Fill, Frame, Rail;

        public NightHudTheme()
        {
            fillTexture = RoundedTexture(false);
            frameTexture = RoundedTexture(true);
            Fill = Slice(fillTexture, "Night HUD fill");
            Frame = Slice(frameTexture, "Night HUD frame");
            Rail = GameplayArt.Get(GameplaySprite.RailBundle);
            if (Rail == null)
            {
                railTexture = RailTexture();
                Rail = Sprite.Create(railTexture, new Rect(0, 0, 64, 64), Vector2.one * 0.5f,
                    100, 0, SpriteMeshType.FullRect);
                Rail.name = "HUD rail icon";
            }
            var atlas = Resources.Load<Texture2D>("Art/ForestWorkshop-UI-v3");
            if (atlas != null)
            {
                // Bounds measured from the original 1254px PNG's alpha channel.
                // The rows are not equal halves; retain a 4px gutter around each rim.
                Rect[] regions = {
                    new Rect(42, 35, 574, 552), new Rect(638, 35, 576, 552),
                    new Rect(42, 609, 574, 554), new Rect(638, 609, 576, 554)
                };
                float sx = atlas.width / 1254f, sy = atlas.height / 1254f;
                for (int i = 0; i < surfaces.Length; i++)
                {
                    Rect cell = regions[i];
                    surfaces[i] = Sprite.Create(atlas,
                        new Rect(cell.x * sx, (1254 - cell.yMax) * sy, cell.width * sx, cell.height * sy),
                        Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect,
                        new Vector4(108 * sx, 108 * sy, 108 * sx, 108 * sy));
                    surfaces[i].name = "Forest workshop " + (HudSurface)i;
                }
            }
        }

        // Plain fills are retained for progress bars; painted panels are never
        // multiplied by a dark tint, which would hide the shared artwork.
        public void Surface(Image image)
        {
            image.sprite = Fill;
            image.type = Image.Type.Sliced;
        }

        public void PaintSurface(Image image, HudSurface role = HudSurface.Panel)
        {
            Sprite sprite = surfaces[(int)role];
            image.sprite = sprite != null ? sprite : Fill;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = sprite != null ? 8f : 1f;
            image.color = sprite != null ? Color.white : role == HudSurface.Primary ? Amber :
                role == HudSurface.Selected ? Teal : role == HudSurface.Card ? Blue : Panel;
        }

        public void ButtonFace(Image image, Text caption, HudSurface role)
        {
            PaintSurface(image, role);
            caption.color = role == HudSurface.Primary ? Ink : Cream;
            var shadow = caption.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = role != HudSurface.Primary;
        }

        public static void StyleButton(Button button)
        {
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Color.white;
            colors.highlightedColor = new Color(1, 0.98f, 0.92f);
            colors.pressedColor = new Color(0.76f, 0.82f, 0.78f);
            colors.disabledColor = new Color(0.55f, 0.60f, 0.57f, 0.82f);
            colors.fadeDuration = 0.1f;
            button.colors = colors;
        }

        public static void StyleText(Text label, Font font, int size,
            TextAnchor alignment = TextAnchor.MiddleCenter, bool emphasis = false)
        {
            label.font = font;
            label.fontSize = size;
            label.fontStyle = emphasis ? FontStyle.Bold : FontStyle.Normal;
            label.color = Cream;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(14, size - 4);
            label.resizeTextMaxSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            var shadow = label.GetComponent<Shadow>();
            if (shadow == null) shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.015f, 0.035f, 0.03f, 0.55f);
            shadow.effectDistance = new Vector2(0, -1);
        }

        public Image Border(Image surface, Color color, float outset = 0)
        {
            var obj = new GameObject("Trim", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(surface.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * -outset;
            rect.offsetMax = Vector2.one * outset;
            var image = obj.GetComponent<Image>();
            image.sprite = Frame;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Sprite Slice(Texture2D texture, string name)
        {
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one * 0.5f,
                100, 0, SpriteMeshType.FullRect, new Vector4(18, 18, 18, 18));
            sprite.name = name;
            return sprite;
        }

        static float RoundedDistance(float x, float y)
        {
            var q = new Vector2(Mathf.Abs(x - 32) - 15, Mathf.Abs(y - 32) - 15);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude
                + Mathf.Min(Mathf.Max(q.x, q.y), 0) - 16;
        }

        static Texture2D RoundedTexture(bool border)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.name = border ? "Night HUD brass trim" : "Night HUD rounded surface";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float distance = RoundedDistance(x + 0.5f, y + 0.5f);
                    float alpha = Mathf.Clamp01(0.5f - distance);
                    if (border) alpha *= Mathf.Clamp01(distance + 2.5f);
                    float light = border ? Mathf.Lerp(0.65f, 1, y / 63f) : Mathf.Lerp(0.76f, 1, y / 63f);
                    pixels[y * 64 + x] = new Color(light, light, light, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D RailTexture()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.name = "Night HUD rail icon";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    Color color = Color.clear;
                    if (x >= 8 && x <= 55 && ((y >= 12 && y <= 19) || (y >= 28 && y <= 35) || (y >= 44 && y <= 51)))
                        color = new Color32(175, 118, 65, 255);
                    if (y >= 5 && y <= 58 && ((x >= 17 && x <= 23) || (x >= 40 && x <= 46)))
                        color = new Color32(187, 205, 205, 255);
                    if (y >= 5 && y <= 58 && (x == 18 || x == 41)) color = Cream;
                    pixels[y * 64 + x] = color;
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        public void Dispose()
        {
            foreach (var surface in surfaces) if (surface != null) Object.Destroy(surface);
            Object.Destroy(Fill); Object.Destroy(Frame);
            Object.Destroy(fillTexture); Object.Destroy(frameTexture);
            // The atlas sprite belongs to GameplayArt and is also used in-world.
            if (railTexture != null) { Object.Destroy(Rail); Object.Destroy(railTexture); }
        }
    }
}
