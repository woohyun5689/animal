using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayAnimals
{
    // Display only. No route generation, blocked cells, inventory or simulation
    // randomness is changed by this component.
    public sealed class LandscapeArtView : MonoBehaviour
    {
        public bool Ready { get; private set; }
        readonly List<Mesh> meshes = new List<Mesh>();
        Material material;
        Mesh railMesh;

        // Opaque interiors exclude the rounded/transparent edges of the samples.
        static readonly Rect GrassSample = new Rect(66, 68, 212, 208);
        static readonly Rect SparseSample = new Rect(370, 69, 210, 207);
        static readonly Rect EarthSample = new Rect(676, 73, 204, 202);
        static readonly Rect GravelSample = new Rect(982, 74, 204, 199);

        public bool Initialize(RailwaySimulation game)
        {
            var atlas = GameplayArt.Texture;
            var shader = Shader.Find("Sprites/Default");
            if (atlas == null || shader == null) return false;
            material = new Material(shader) { name = "Mobile woodland landscape", mainTexture = atlas };
            Ready = true;
            DrawGround(game);
            DrawDecorations(game);
            railMesh = CreateMesh("Illustrated completed rails", new MeshData(), -2);
            railMesh.MarkDynamic();
            return true;
        }

        void DrawGround(RailwaySimulation game)
        {
            var data = new MeshData();
            const float tileSize = 3f;
            int columns = Mathf.CeilToInt(game.Map.Width / tileSize);
            int rows = Mathf.CeilToInt(game.Map.Height / tileSize);
            var tint = new Color(0.82f, 0.88f, 0.80f);
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    float width = Mathf.Min(tileSize, game.Map.Width - x * tileSize);
                    float height = Mathf.Min(tileSize, game.Map.Height - y * tileSize);
                    float left = x * tileSize - 0.5f, bottom = y * tileSize - 0.5f;
                    // Reflect alternate tiles: the two sides of every seam sample
                    // the same pixels, without repainting the selected artwork.
                    float u0 = (x & 1) == 0 ? 0 : 1;
                    float u1 = u0 + ((x & 1) == 0 ? 1 : -1) * width / tileSize;
                    float v0 = (y & 1) == 0 ? 0 : 1;
                    float v1 = v0 + ((y & 1) == 0 ? 1 : -1) * height / tileSize;
                    data.Quad(new Vector2(left, bottom), new Vector2(left + width, bottom),
                        new Vector2(left + width, bottom + height), new Vector2(left, bottom + height),
                        Sample(GrassSample, u0, v0), Sample(GrassSample, u1, v0),
                        Sample(GrassSample, u1, v1), Sample(GrassSample, u0, v1), tint);
                }
            CreateMesh("Continuous grass ground", data, -20);

            // Small soft patches add variation across the open field. Their seed
            // depends only on the stage, never on a suggested or player rail route.
            data = new MeshData();
            var random = new System.Random(7001 + game.Config.campaignStage * 37);
            int count = game.Map.Width * game.Map.Height / 55;
            for (int i = 0; i < count; i++)
            {
                Vector2 center = new Vector2(Range(random, 1.5f, game.Map.Width - 2.5f),
                    Range(random, 1.5f, game.Map.Height - 2.5f));
                Rect sample = i % 6 == 0 ? GravelSample : i % 3 == 0 ? EarthSample : SparseSample;
                AddPatch(data, center, new Vector2(Range(random, 0.75f, 1.35f),
                    Range(random, 0.55f, 1.15f)), sample, 0.48f);
            }
            foreach (var node in game.Map.Nodes)
                AddPatch(data, node.cell, new Vector2(0.68f, 0.48f),
                    node.kind == Item.Wood ? EarthSample : GravelSample, 0.42f);
            CreateMesh("Soft earth and gravel patches", data, -19);
        }

        static float Range(System.Random random, float minimum, float maximum) =>
            Mathf.Lerp(minimum, maximum, (float)random.NextDouble());

        static Vector2 Sample(Rect rect, float u, float v) =>
            GameplayArt.UV(rect.x + rect.width * u, rect.yMax - rect.height * v);

        static void AddPatch(MeshData data, Vector2 center, Vector2 radius, Rect sample, float opacity)
        {
            const int segments = 16;
            int start = data.vertices.Count;
            var solid = new Color(0.86f, 0.90f, 0.82f, opacity);
            data.Vertex(center, Sample(sample, 0.5f, 0.5f), solid);
            // A fully transparent outer ring blends soil into the grass; it has
            // no rectangular edge that could be mistaken for a buildable tile.
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2 / segments;
                    Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring == 0 ? 0.55f : 1);
                    var color = solid;
                    if (ring == 1) color.a = 0;
                    data.Vertex(center + Vector2.Scale(offset, radius),
                        Sample(sample, 0.5f + offset.x * 0.5f, 0.5f + offset.y * 0.5f), color);
                }
            for (int i = 0; i < segments; i++)
            {
                int inner = start + 1 + i, outer = inner + segments + 1;
                data.Triangle(start, inner, inner + 1);
                data.Triangle(inner, outer, outer + 1);
                data.Triangle(inner, outer + 1, inner + 1);
            }
        }

        void DrawDecorations(RailwaySimulation game)
        {
            var random = new System.Random(9817 + game.Config.campaignStage * 53);
            for (int y = 1; y < game.Map.Height - 1; y++)
                for (int x = 1; x < game.Map.Width - 1; x++)
                {
                    if (random.NextDouble() > 0.035) continue;
                    var cell = new Vector2Int(x, y);
                    if (!game.Map.Walkable(cell) || game.Config.IsStationPlatform(cell) ||
                        game.Config.IsStationApproach(cell) ||
                        (y >= game.Config.start.y - 3 && y <= game.Config.start.y + 1 &&
                         x >= game.Config.start.x - 1 && x <= game.Config.start.x + game.Config.initialTrackCells)) continue;
                    bool nearResource = false;
                    foreach (var direction in WorldMap.Directions)
                        if (game.Map.NodeAt(cell + direction) != null) { nearResource = true; break; }
                    if (nearResource) continue;
                    GameplaySprite kind = (x + y) % 7 == 0 ? GameplaySprite.Flowers :
                        (x + y) % 3 == 0 ? GameplaySprite.Leaves : GameplaySprite.GrassTuft;
                    var sprite = GameplayArt.Get(kind);
                    if (sprite == null) continue;
                    var decoration = new GameObject("Small woodland " + kind, typeof(SpriteRenderer));
                    decoration.transform.SetParent(transform, false);
                    decoration.transform.localPosition = (Vector2)cell +
                        new Vector2(Range(random, -0.22f, 0.22f), Range(random, -0.22f, 0.22f));
                    float size = Range(random, 0.22f, 0.36f);
                    Vector2 scale = GameArt.Fit(sprite, Vector2.one * size);
                    decoration.transform.localScale = new Vector3(scale.x, scale.y, 1);
                    var renderer = decoration.GetComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    renderer.color = new Color(0.90f, 0.94f, 0.86f, 0.90f);
                    renderer.sortingOrder = -12;
                    // No collider or input handler. Player-built rails cover it.
                }
        }

        public void RebuildRails(List<RailCell> rails)
        {
            if (!Ready) return;
            var data = new MeshData();
            for (int i = 0; i < rails.Count; i++)
            {
                if (!rails[i].complete) continue;
                Vector2 previous = i > 0 ? (Vector2)(rails[i - 1].cell - rails[i].cell) : Vector2.left;
                Vector2 next = i + 1 < rails.Count ? (Vector2)(rails[i + 1].cell - rails[i].cell) : -previous;
                AddRail(data, rails[i].cell, previous, next);
            }
            data.Apply(railMesh);
        }

        // The generated corner samples have a narrower gauge than the straight
        // samples. Bend the selected horizontal artwork instead: all endpoints
        // have the same two rail centers (+/-0.22) and meet at cell-edge centers.
        static readonly float[] RailSourceY = { 363, 422, 519, 588 };
        static readonly float[] RailCross = { 0.46f, 0.22f, -0.22f, -0.46f };

        static void AddRail(MeshData data, Vector2 cell, Vector2 previous, Vector2 next)
        {
            bool straight = Vector2.Dot(previous, next) < -0.5f;
            int steps = straight ? 1 : 16;
            int start = data.vertices.Count;
            Vector2 corner = cell + (previous + next) * 0.5f;
            float firstAngle = Mathf.Atan2(-next.y, -next.x) * Mathf.Rad2Deg;
            float lastAngle = Mathf.Atan2(-previous.y, -previous.x) * Mathf.Rad2Deg;
            float turn = Mathf.DeltaAngle(firstAngle, lastAngle);
            Vector2 direction = Mathf.Abs(next.x) > 0.5f ? Vector2.right : Vector2.up;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                for (int j = 0; j < RailCross.Length; j++)
                {
                    Vector2 position;
                    if (straight)
                        position = cell + direction * (t - 0.5f) +
                            new Vector2(-direction.y, direction.x) * RailCross[j];
                    else
                    {
                        float angle = (firstAngle + turn * t) * Mathf.Deg2Rad;
                        var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        position = corner + radial * (0.5f - Mathf.Sign(turn) * RailCross[j]);
                    }
                    // Trim the end gutters only; retain painted sleepers, rails
                    // and the natural transparent edges of the gravel bed.
                    data.Vertex(position, GameplayArt.UV(Mathf.Lerp(45, 298, t), RailSourceY[j]), Color.white);
                }
            }
            for (int i = 0; i < steps; i++)
                for (int j = 0; j < RailCross.Length - 1; j++)
                {
                    int a = start + i * RailCross.Length + j, b = a + RailCross.Length;
                    data.Triangle(a, b, b + 1);
                    data.Triangle(a, b + 1, a + 1);
                }
        }

        Mesh CreateMesh(string name, MeshData data, int order)
        {
            var mesh = new Mesh { name = name };
            data.Apply(mesh);
            meshes.Add(mesh);
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        sealed class MeshData
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> triangles = new List<int>();
            readonly bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

            public void Vertex(Vector2 position, Vector2 textureUV, Color color)
            {
                vertices.Add(position); uv.Add(textureUV);
                colors.Add(linear ? color.linear : color);
            }

            public void Triangle(int a, int b, int c)
            { triangles.Add(a); triangles.Add(b); triangles.Add(c); }

            public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d,
                Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color color)
            {
                int start = vertices.Count;
                Vertex(a, ua, color); Vertex(b, ub, color); Vertex(c, uc, color); Vertex(d, ud, color);
                Triangle(start, start + 1, start + 2); Triangle(start, start + 2, start + 3);
            }

            public void Apply(Mesh mesh)
            {
                mesh.Clear();
                mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            }
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
