using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // Workshop-specific painted UI. Sprite rectangles trim transparent padding;
    // nine-slice borders preserve the brass corners when controls change size.
    public sealed class WorkshopSkin
    {
        public readonly Sprite Panel, Plaque, Gold, Green;
        public readonly Sprite[] Gifts = new Sprite[3];

        public WorkshopSkin()
        {
            Panel = Load("Workshop-Panel-v2", new Vector2(1254, 1254), new Rect(12, 20, 1230, 1200), new Vector4(170, 170, 170, 170));
            Plaque = Load("Workshop-Plaque-v2", new Vector2(2172, 724), new Rect(12, 155, 2148, 394), new Vector4(220, 70, 220, 70));
            Gold = Load("Workshop-Button-v2", new Vector2(2172, 724), new Rect(0, 112, 2172, 492), new Vector4(220, 90, 220, 90));
            Green = Load("Workshop-Collect-v2", new Vector2(2172, 724), new Rect(38, 100, 2095, 496), new Vector4(280, 90, 280, 90));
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

        public void Surface(Image image, Sprite sprite, float borderScale = 10f)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = borderScale;
            image.color = Color.white;
        }

        public void Dispose()
        {
            Object.Destroy(Panel); Object.Destroy(Plaque); Object.Destroy(Gold); Object.Destroy(Green);
            foreach (var sprite in Gifts) if (sprite != null) Object.Destroy(sprite);
        }
    }
}
