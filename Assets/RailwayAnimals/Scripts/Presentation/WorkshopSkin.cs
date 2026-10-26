using UnityEngine;

namespace RailwayAnimals
{
    // Workshop illustrations only. All interactive surfaces use NightHudTheme.
    public sealed class WorkshopSkin
    {
        public readonly Sprite[] Gifts = new Sprite[3];
        public readonly Sprite TrainMenu;
        public readonly Sprite[] TrainEquipment = new Sprite[TrainUpgradeRules.Count];

        public WorkshopSkin()
        {
            var cells = new[] { new Rect(24, 40, 724, 670), new Rect(752, 40, 682, 670), new Rect(1438, 40, 724, 670) };
            for (int i = 0; i < Gifts.Length; i++)
                Gifts[i] = Load("Workshop-Gifts-v2", new Vector2(2172, 724), cells[i], Vector4.zero);

            // Revised candidate 4, kept as its original PNG. The irregular gaps
            // need clipped corners so adjacent artwork cannot enter a UI icon.
            const string trainArt = "Train-Upgrades-v1";
            var trainSize = new Vector2(1254, 1254);
            TrainMenu = Load(trainArt, trainSize, new Rect(34, 73, 628, 595), Vector4.zero, new[] {
                new Vector2(34, 73), new Vector2(578, 73), new Vector2(662, 570),
                new Vector2(662, 640), new Vector2(410, 668), new Vector2(384, 668), new Vector2(34, 604)
            });
            TrainEquipment[(int)TrainUpgrade.Production] = Load(trainArt, trainSize,
                new Rect(641, 142, 576, 498), Vector4.zero, new[] {
                    new Vector2(641, 142), new Vector2(1217, 142), new Vector2(1217, 640),
                    new Vector2(820, 640), new Vector2(641, 398)
                });
            TrainEquipment[(int)TrainUpgrade.Recycling] = Load(trainArt, trainSize,
                new Rect(27, 654, 600, 544), Vector4.zero, new[] {
                    new Vector2(27, 654), new Vector2(309, 654), new Vector2(627, 734),
                    new Vector2(627, 1198), new Vector2(27, 1198)
                });
            TrainEquipment[(int)TrainUpgrade.Logistics] = Load(trainArt, trainSize,
                new Rect(642, 683, 596, 498), Vector4.zero);
        }

        static Sprite Load(string name, Vector2 sourceSize, Rect region, Vector4 border, Vector2[] outline = null)
        {
            var texture = Resources.Load<Texture2D>("Art/" + name);
            if (texture == null) return null;
            float sx = texture.width / sourceSize.x, sy = texture.height / sourceSize.y;
            var rect = new Rect(region.x * sx, (sourceSize.y - region.yMax) * sy, region.width * sx, region.height * sy);
            var sprite = Sprite.Create(texture, rect, Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect,
                new Vector4(border.x * sx, border.y * sy, border.z * sx, border.w * sy));
            if (outline != null)
            {
                // Convex outlines use the same top-left source coordinates as
                // region. Sprite geometry is centered and expressed in units.
                var vertices = new Vector2[outline.Length];
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = new Vector2((outline[i].x - region.center.x) * sx,
                        (region.center.y - outline[i].y) * sy) / 100f;
                var triangles = new ushort[(outline.Length - 2) * 3];
                for (int i = 0; i < outline.Length - 2; i++)
                {
                    triangles[i * 3] = 0;
                    triangles[i * 3 + 1] = (ushort)(i + 1);
                    triangles[i * 3 + 2] = (ushort)(i + 2);
                }
                sprite.OverrideGeometry(vertices, triangles);
            }
            sprite.name = name;
            return sprite;
        }

        public void Dispose()
        {
            foreach (var sprite in Gifts) if (sprite != null) Object.Destroy(sprite);
            if (TrainMenu != null) Object.Destroy(TrainMenu);
            foreach (var sprite in TrainEquipment) if (sprite != null) Object.Destroy(sprite);
        }
    }
}
