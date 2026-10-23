using UnityEngine;

namespace RailwayAnimals
{
    public enum GameSprite { Beaver, Bear, Raccoon, Tree, Ore, Boulder, Locomotive, Station, Logs }

    // Presentation-only artwork. Rectangles use the source PNG's top-left origin.
    public static class GameArt
    {
        const float SourceSize = 1254f;
        static Texture2D atlas;
        static readonly Sprite[] sprites = new Sprite[9];
        static readonly Rect[] regions = {
            new Rect(50, 115, 333, 311),
            new Rect(501, 63, 261, 363),
            new Rect(891, 100, 324, 329),
            new Rect(47, 482, 361, 360),
            new Rect(481, 525, 321, 305),
            new Rect(900, 550, 298, 281),
            new Rect(26, 953, 435, 179),
            new Rect(476, 865, 367, 312),
            new Rect(911, 909, 315, 274)
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null) Object.Destroy(sprites[i]);
                sprites[i] = null;
            }
            atlas = null;
        }

        public static Sprite Animal(int index)
        {
            return index >= 0 && index < 3 ? Get((GameSprite)index) : null;
        }

        public static Sprite Get(GameSprite kind)
        {
            int index = (int)kind;
            if (sprites[index] != null) return sprites[index];
            if (atlas == null) atlas = Resources.Load<Texture2D>("Art/WoodlandSprites-v1");
            if (atlas == null) return null;
            Rect source = regions[index];
            float sx = atlas.width / SourceSize, sy = atlas.height / SourceSize;
            Rect rect = new Rect(source.x * sx, (SourceSize - source.yMax) * sy, source.width * sx, source.height * sy);
            sprites[index] = Sprite.Create(atlas, rect, Vector2.one * 0.5f,
                Mathf.Max(rect.width, rect.height), 0, SpriteMeshType.FullRect);
            sprites[index].name = kind.ToString();
            return sprites[index];
        }

        public static Vector2 Fit(Sprite sprite, Vector2 bounds)
        {
            Vector2 size = sprite.bounds.size;
            return Vector2.one * Mathf.Min(bounds.x / size.x, bounds.y / size.y);
        }
    }
}
