using UnityEngine;

namespace RailwayAnimals
{
    public enum GameplaySprite
    {
        Grass, SparseGrass, Earth, Gravel, HorizontalRail, VerticalRail,
        LeftUpRail, UpRightRail, LeftDownRail, DownRightRail,
        Platform, RailBundle, GrassTuft, Flowers, Leaves, Coin
    }

    // User-selected candidate 4. The PNG stays unchanged; all coordinates use
    // its original top-left pixel origin. Shared sprites are owned by this cache.
    public static class GameplayArt
    {
        const float SourceSize = 1254f;
        static Texture2D texture;
        static bool loaded;
        static readonly Sprite[] sprites = new Sprite[16];
        static readonly Rect[] regions = {
            new Rect(40, 42, 263, 261), new Rect(347, 44, 257, 258),
            new Rect(649, 45, 261, 258), new Rect(955, 46, 260, 255),
            new Rect(36, 363, 271, 225), new Rect(363, 338, 223, 266),
            new Rect(645, 338, 264, 263), new Rect(956, 338, 258, 263),
            new Rect(39, 635, 261, 266), new Rect(349, 635, 256, 266),
            new Rect(638, 673, 284, 228), new Rect(962, 672, 251, 216),
            new Rect(37, 975, 267, 201), new Rect(350, 956, 257, 237),
            new Rect(662, 965, 242, 220), new Rect(970, 949, 239, 245)
        };

        public static Texture2D Texture
        {
            get
            {
                if (!loaded)
                {
                    texture = Resources.Load<Texture2D>("Art/Gameplay-Mobile-v1");
                    loaded = true;
                }
                return texture;
            }
        }

        public static Vector2 UV(float x, float y) => new Vector2(x / SourceSize, 1 - y / SourceSize);

        public static Sprite Get(GameplaySprite kind)
        {
            int index = (int)kind;
            if (sprites[index] != null) return sprites[index];
            var atlas = Texture;
            if (atlas == null) return null;
            Rect source = regions[index];
            float sx = atlas.width / SourceSize, sy = atlas.height / SourceSize;
            var rect = new Rect(source.x * sx, (SourceSize - source.yMax) * sy,
                source.width * sx, source.height * sy);
            // Preserve the platform rim while stretching its central paving to
            // the real assembly area. Other assets retain their natural aspect.
            bool platform = kind == GameplaySprite.Platform;
            var border = platform ? new Vector4(50 * sx, 42 * sy, 50 * sx, 34 * sy) : Vector4.zero;
            float pixelsPerUnit = platform ? 200 * sx : Mathf.Max(rect.width, rect.height);
            sprites[index] = Sprite.Create(atlas, rect, Vector2.one * 0.5f,
                pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            sprites[index].name = "Mobile woodland " + kind;
            return sprites[index];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null) Object.Destroy(sprites[i]);
                sprites[i] = null;
            }
            texture = null;
            loaded = false;
        }
    }
}
