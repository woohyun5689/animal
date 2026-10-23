using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayAnimals
{
    // One continuous illustrated surface per connected obstacle.
    // The footprint comes exclusively from blocked cells; there are no filler sprites.
    public sealed class RockMassView : MonoBehaviour
    {
        readonly List<Mesh> meshes = new List<Mesh>();
        Material material;
        bool fallback;
        struct Edge
        {
            public Vector2 a, b;
            public Edge(Vector2 a, Vector2 b) { this.a = a; this.b = b; }
        }
        sealed class Corner
        {
            public Vector2 vertex, back, forward;
            public float backDistance, forwardDistance;
            public readonly List<Vector2> points = new List<Vector2>();
            public bool Affects(Vector2 centre)
            {
                Vector2 delta = centre - vertex;
                float s = Vector2.Dot(delta, back), t = Vector2.Dot(delta, forward);
                return s >= 0 && t >= 0 && s < backDistance + 0.5f && t < forwardDistance + 0.5f;
            }
        }

        public HashSet<Vector2Int> Initialize(HashSet<Vector2Int> rocks)
        {
            var drawn = new HashSet<Vector2Int>();
            var shader = Shader.Find("Sprites/Default");
            if (shader == null || rocks.Count == 0) return drawn;
            var artwork = Resources.Load<Texture2D>("Art/LargeBoulder-v2");
            fallback = artwork == null;
            material = new Material(shader) {
                name = "Continuous illustrated rock", mainTexture = artwork != null ? artwork : Texture2D.whiteTexture
            };
            var seeds = new List<Vector2Int>(rocks);
            seeds.Sort(CompareCells);
            var queue = new Queue<Vector2Int>();
            var data = new MeshData();
            foreach (var seed in seeds)
            {
                if (!drawn.Add(seed)) continue;
                var cluster = new List<Vector2Int>();
                queue.Enqueue(seed);
                while (queue.Count > 0)
                {
                    var cell = queue.Dequeue();
                    cluster.Add(cell);
                    foreach (var direction in WorldMap.Directions)
                    {
                        var next = cell + direction;
                        if (rocks.Contains(next) && drawn.Add(next)) queue.Enqueue(next);
                    }
                }
                cluster.Sort(CompareCells);
                DrawCluster(cluster, data);
            }
            AddMesh(data);
            return drawn;
        }

        static int CompareCells(Vector2Int a, Vector2Int b)
        {
            int row = a.y.CompareTo(b.y);
            return row != 0 ? row : a.x.CompareTo(b.x);
        }

        static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        static void BuildContours(List<Vector2Int> cells, List<Edge> edges, List<Corner> corners)
        {
            var occupied = new HashSet<Vector2Int>(cells);
            var raw = new List<Edge>();
            foreach (var cell in cells)
            {
                float l = cell.x - 0.5f, r = cell.x + 0.5f, b = cell.y - 0.5f, t = cell.y + 0.5f;
                if (!occupied.Contains(cell + Vector2Int.down)) raw.Add(new Edge(new Vector2(l, b), new Vector2(r, b)));
                if (!occupied.Contains(cell + Vector2Int.right)) raw.Add(new Edge(new Vector2(r, b), new Vector2(r, t)));
                if (!occupied.Contains(cell + Vector2Int.up)) raw.Add(new Edge(new Vector2(r, t), new Vector2(l, t)));
                if (!occupied.Contains(cell + Vector2Int.left)) raw.Add(new Edge(new Vector2(l, t), new Vector2(l, b)));
            }
            var starts = new Dictionary<Vector2, List<int>>();
            for (int i = 0; i < raw.Count; i++)
            {
                if (!starts.TryGetValue(raw[i].a, out var indices))
                {
                    indices = new List<int>();
                    starts.Add(raw[i].a, indices);
                }
                indices.Add(i);
            }
            var visited = new HashSet<int>();
            for (int first = 0; first < raw.Count; first++)
            {
                if (visited.Contains(first)) continue;
                int index = first;
                var loop = new List<Vector2>();
                while (visited.Add(index))
                {
                    Edge edge = raw[index];
                    loop.Add(edge.a);
                    int next = -1;
                    float bestTurn = float.NegativeInfinity;
                    foreach (int candidate in starts[edge.b])
                    {
                        if (visited.Contains(candidate)) continue;
                        float turn = Cross(edge.b - edge.a, raw[candidate].b - edge.b);
                        if (turn > bestTurn) { bestTurn = turn; next = candidate; }
                    }
                    if (next < 0) break;
                    index = next;
                }
                var simple = new List<Vector2>();
                for (int i = 0; i < loop.Count; i++)
                    if (Mathf.Abs(Cross(loop[i] - loop[(i + loop.Count - 1) % loop.Count],
                        loop[(i + 1) % loop.Count] - loop[i])) > 0.001f) simple.Add(loop[i]);
                if (simple.Count < 3) continue;
                var convex = new bool[simple.Count];
                for (int i = 0; i < simple.Count; i++)
                    convex[i] = Cross(simple[i] - simple[(i + simple.Count - 1) % simple.Count],
                        simple[(i + 1) % simple.Count] - simple[i]) > 0;
                var rounded = new List<Vector2>();
                for (int i = 0; i < simple.Count; i++)
                {
                    Vector2 v = simple[i];
                    if (!convex[i]) { rounded.Add(v); continue; }
                    int previous = (i + simple.Count - 1) % simple.Count, next = (i + 1) % simple.Count;
                    Vector2 back = simple[previous] - v, forward = simple[next] - v;
                    float lp = back.magnitude, ln = forward.magnitude;
                    var corner = new Corner {
                        vertex = v, back = back / lp, forward = forward / ln,
                        backDistance = Mathf.Min(1.6f, lp * (convex[previous] ? 0.45f : 0.88f)),
                        forwardDistance = Mathf.Min(1.6f, ln * (convex[next] ? 0.45f : 0.88f))
                    };
                    Vector2 before = v + corner.back * corner.backDistance;
                    Vector2 after = v + corner.forward * corner.forwardDistance;
                    // Stair steps become long facets. Broad end caps are rounded.
                    int steps = lp <= 1.01f && ln <= 1.01f ? 1 : 4;
                    for (int k = 0; k <= steps; k++)
                    {
                        float t = k / (float)steps;
                        corner.points.Add(steps == 1 ? (k == 0 ? before : after) :
                            before * ((1 - t) * (1 - t)) + v * (2 * t * (1 - t)) + after * (t * t));
                    }
                    rounded.AddRange(corner.points);
                    corners.Add(corner);
                }
                for (int i = 0; i < rounded.Count; i++)
                {
                    Vector2 a = rounded[i], b = rounded[(i + 1) % rounded.Count];
                    if ((b - a).sqrMagnitude > 0.00000001f) edges.Add(new Edge(a, b));
                }
            }
        }

        void DrawCluster(List<Vector2Int> cells, MeshData data)
        {
            var edges = new List<Edge>();
            var corners = new List<Corner>();
            BuildContours(cells, edges, corners);
            float minX = cells[0].x - 0.5f, maxX = minX + 1;
            float minY = cells[0].y - 0.5f, maxY = minY + 1;
            foreach (var cell in cells)
            {
                minX = Mathf.Min(minX, cell.x - 0.5f); maxX = Mathf.Max(maxX, cell.x + 0.5f);
                minY = Mathf.Min(minY, cell.y - 0.5f); maxY = Mathf.Max(maxY, cell.y + 0.5f);
            }
            var bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
            float shoulder = Mathf.Clamp(Mathf.Sqrt(cells.Count) * 0.16f, 0.65f, 2.4f);
            var shades = new Dictionary<Vector2, Color>();
            var polygon = new List<Vector2>(12);
            var scratch = new List<Vector2>(12);
            var localCorners = new List<Corner>();
            foreach (var cell in cells)
            {
                localCorners.Clear();
                foreach (var corner in corners) if (corner.Affects(cell)) localCorners.Add(corner);
                for (int sy = 0; sy < 3; sy++)
                    for (int sx = 0; sx < 3; sx++)
                    {
                        float l = cell.x - 0.5f + sx / 3f, b = cell.y - 0.5f + sy / 3f;
                        polygon.Clear();
                        polygon.Add(new Vector2(l, b)); polygon.Add(new Vector2(l + 1 / 3f, b));
                        polygon.Add(new Vector2(l + 1 / 3f, b + 1 / 3f)); polygon.Add(new Vector2(l, b + 1 / 3f));
                        foreach (var corner in localCorners)
                            for (int i = 0; i < corner.points.Count - 1 && polygon.Count > 0; i++)
                            {
                                Clip(polygon, scratch, corner.points[i], corner.points[i + 1]);
                                var swap = polygon; polygon = scratch; scratch = swap;
                            }
                        for (int i = 1; i < polygon.Count - 1; i++)
                        {
                            AddVertex(polygon[0]); AddVertex(polygon[i]); AddVertex(polygon[i + 1]);
                        }
                    }
            }
            // A single thin outline follows the whole contour, never cell edges.
            foreach (var edge in edges)
            {
                Vector2 delta = edge.b - edge.a;
                Vector2 inset = new Vector2(-delta.y, delta.x).normalized * 0.035f;
                Color ink = new Color(0.30f, 0.31f, 0.28f);
                data.Triangle(edge.a, edge.b, edge.b + inset, bounds, ink);
                data.Triangle(edge.a, edge.b + inset, edge.a + inset, bounds, ink);
            }
            void AddVertex(Vector2 p)
            {
                if (!shades.TryGetValue(p, out var color))
                {
                    color = Shade(p, edges, shoulder);
                    if (fallback) color *= new Color(0.66f, 0.64f, 0.53f);
                    shades.Add(p, color);
                }
                data.Vertex(p, bounds, color);
            }
        }

        static void Clip(List<Vector2> input, List<Vector2> output, Vector2 a, Vector2 b)
        {
            output.Clear();
            for (int i = 0; i < input.Count; i++)
            {
                Vector2 p = input[i], q = input[(i + 1) % input.Count];
                float dp = Cross(b - a, p - a), dq = Cross(b - a, q - a);
                bool insideP = dp >= -0.00001f, insideQ = dq >= -0.00001f;
                if (insideP) output.Add(p);
                if (insideP != insideQ) output.Add(Vector2.LerpUnclamped(p, q, dp / (dp - dq)));
            }
        }

        static Color Shade(Vector2 p, List<Edge> edges, float shoulder)
        {
            float best = float.PositiveInfinity;
            Vector2 gradient = Vector2.zero;
            foreach (var edge in edges)
            {
                Vector2 delta = edge.b - edge.a;
                float t = Mathf.Clamp01(Vector2.Dot(p - edge.a, delta) / delta.sqrMagnitude);
                Vector2 offset = p - edge.a - delta * t;
                float distanceSquared = offset.sqrMagnitude;
                if (distanceSquared >= best) continue;
                best = distanceSquared;
                gradient = distanceSquared > 0.0000000001f ? offset.normalized :
                    new Vector2(-delta.y, delta.x).normalized;
            }
            float slope = 2.2f * Mathf.Exp(-Mathf.Sqrt(best) / shoulder);
            float normalZ = 1 / Mathf.Sqrt(slope * slope + 1);
            float light = (-slope * gradient.x * -0.42f - slope * gradient.y * 0.58f + 0.70f) * normalZ;
            float shade = 0.42f + 0.74f * Mathf.Max(0, light);
            return new Color(shade, shade * 0.99f, shade * 0.95f);
        }

        void AddMesh(MeshData data)
        {
            var mesh = new Mesh {
                name = "Continuous obstacle silhouettes",
                indexFormat = data.vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(data.vertices); mesh.SetUVs(0, data.uv);
            mesh.SetColors(data.colors); mesh.SetTriangles(data.triangles, 0); mesh.RecalculateBounds();
            meshes.Add(mesh);
            var part = new GameObject("Shaped rock masses", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material; renderer.sortingOrder = 4;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }

        sealed class MeshData
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> triangles = new List<int>();
            readonly bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            public void Vertex(Vector2 p, Rect bounds, Color color)
            {
                triangles.Add(vertices.Count);
                vertices.Add(p);
                // Sample opaque painted planes inside the existing boulder artwork.
                // Shared UVs span each obstacle once. No repeated boulder silhouettes.
                uv.Add(new Vector2(0.27f + 0.46f * (p.x - bounds.xMin) / bounds.width,
                    0.28f + 0.38f * (p.y - bounds.yMin) / bounds.height));
                colors.Add(linear ? color.linear : color);
            }
            public void Triangle(Vector2 a, Vector2 b, Vector2 c, Rect bounds, Color color)
            {
                Vertex(a, bounds, color); Vertex(b, bounds, color); Vertex(c, bounds, color);
            }
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}

