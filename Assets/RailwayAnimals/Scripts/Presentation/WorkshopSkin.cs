using UnityEngine;

namespace RailwayAnimals
{
    // Workshop illustrations only. All interactive surfaces use NightHudTheme.
    public sealed class WorkshopSkin
    {
        public readonly Sprite[] Gifts = new Sprite[3];

        public WorkshopSkin()
        {
            var cells = new[] { new Rect(24, 40, 724, 670), new Rect(752, 40, 682, 670), new Rect(1438, 40, 724, 670) };
            for (int i = 0; i < Gifts.Length; i++)
                Gifts[i] = Load("Workshop-Gifts-v2", new Vector2(2172, 724), cells[i], Vector4.zero);
        }

        static Sprite Load(string name, Vector2 sourceSize, Rect region, Vector4 border)
        {
            var texture = Resources.Load<Texture2D>("Art/" + name);
            if (texture == null) return null;
            float sx = texture.width / sourceSize.x, sy = texture.height / sourceSize.y;
            var rect = new Rect(region.x * sx, (sourceSize.y - region.yMax) * sy, region.width * sx, region.height * sy);
            var sprite = Sprite.Create(texture, rect, Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect,
                new Vector4(border.x * sx, border.y * sy, border.z * sx, border.w * sy));
            sprite.name = name;
            return sprite;
        }

        public void Dispose()
        {
            foreach (var sprite in Gifts) if (sprite != null) Object.Destroy(sprite);
        }
    }
}
