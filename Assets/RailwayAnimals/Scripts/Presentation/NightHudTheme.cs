using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // Runtime, presentation-only nine-slice artwork. No generated concept-sheet text
    // is baked into the controls, so Korean labels and live values remain editable.
    public sealed class NightHudTheme
    {
        public static readonly Color Backdrop = new Color32(12, 28, 37, 255);
        public static readonly Color Panel = new Color32(21, 43, 54, 255);
        public static readonly Color Brass = new Color32(174, 133, 76, 255);
        public static readonly Color Cream = new Color32(255, 232, 189, 255);
        public static readonly Color Muted = new Color32(174, 193, 193, 255);
        public static readonly Color Mint = new Color32(119, 239, 185, 255);
        public static readonly Color Teal = new Color32(26, 100, 87, 255);
        public static readonly Color Blue = new Color32(26, 72, 94, 255);
        public static readonly Color Amber = new Color32(255, 191, 91, 255);
        public static readonly Color Danger = new Color32(245, 137, 111, 255);

        readonly Texture2D fillTexture, frameTexture, railTexture;
        public readonly Sprite Fill, Frame, Rail;

        public NightHudTheme()
        {
            fillTexture = RoundedTexture(false);
            frameTexture = RoundedTexture(true);
            Fill = Slice(fillTexture, "Night HUD fill");
            Frame = Slice(frameTexture, "Night HUD frame");
            railTexture = RailTexture();
            Rail = Sprite.Create(railTexture, new Rect(0, 0, 64, 64), Vector2.one * 0.5f,
                100, 0, SpriteMeshType.FullRect);
            Rail.name = "HUD rail icon";
        }

        public void Surface(Image image)
        {
            image.sprite = Fill;
            image.type = Image.Type.Sliced;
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
            Object.Destroy(Fill); Object.Destroy(Frame); Object.Destroy(Rail);
            Object.Destroy(fillTexture); Object.Destroy(frameTexture); Object.Destroy(railTexture);
        }
    }
}
