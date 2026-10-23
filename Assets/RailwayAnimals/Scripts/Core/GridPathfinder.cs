using System.Collections.Generic;
using UnityEngine;

namespace RailwayAnimals
{
    // A* over fixed terrain. Animals never become permanent path blockers.
    public static class GridPathfinder
    {
        public static List<Vector2Int> Find(WorldMap map, Vector2Int start, Vector2Int goal,
            System.Func<Vector2Int, int> extraCost = null,
            System.Func<Vector2, Vector2, bool> canTraverse = null, Vector2? fromPosition = null)
        {
            if (!map.Walkable(start) || !map.Walkable(goal)) return null;
            if (canTraverse != null && !canTraverse(goal, goal)) return null;
            if (start == goal && !TryConnect(map, fromPosition ?? (Vector2)start, goal, canTraverse, out _)) return null;
            var open = new List<Vector2Int> { start };
            var closed = new HashSet<Vector2Int>();
            var cost = new Dictionary<Vector2Int, int> { [start] = 0 };
            var previous = new Dictionary<Vector2Int, Vector2Int>();
            while (open.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < open.Count; i++)
                    if (cost[open[i]] + WorldMap.Distance(open[i], goal) < cost[open[best]] + WorldMap.Distance(open[best], goal)) best = i;
                var current = open[best];
                open.RemoveAt(best);
                if (current == goal)
                {
                    var result = new List<Vector2Int>();
                    while (current != start) { result.Add(current); current = previous[current]; }
                    result.Reverse();
                    return result;
                }
                closed.Add(current);
                foreach (var d in WorldMap.Directions)
                {
                    var next = current + d;
                    if (!map.Walkable(next) || closed.Contains(next)) continue;
                    if (canTraverse != null || (current == start && fromPosition.HasValue))
                    {
                        Vector2 from = current == start ? fromPosition ?? (Vector2)start : (Vector2)current;
                        if (!TryConnect(map, from, next, canTraverse, out _)) continue;
                    }
                    int nextCost = cost[current] + 1 + Mathf.Max(0, extraCost?.Invoke(next) ?? 0);
                    if (cost.TryGetValue(next, out int known) && nextCost >= known) continue;
                    cost[next] = nextCost;
                    previous[next] = current;
                    if (!open.Contains(next)) open.Add(next);
                }
            }
            return null;
        }

        public static bool Approach(WorldMap map, Vector2 from, Vector2 target, float radius, int owner, out Vector2Int access, out List<Vector2Int> route,
            System.Func<Vector2Int, int> extraCost = null,
            System.Func<Vector2, Vector2, bool> canTraverse = null,
            System.Func<Vector2Int, bool> canAccess = null,
            System.Func<Vector2Int, int> accessCost = null)
        {
            access = default;
            route = null;
            var center = WorldMap.Cell(target);
            int extent = Mathf.CeilToInt(radius);
            var candidates = new List<Vector2Int>();
            for (int y = -extent; y <= extent; y++)
                for (int x = -extent; x <= extent; x++)
                {
                    var p = center + new Vector2Int(x, y);
                    if (Vector2.Distance(p, target) > radius || Vector2.Distance(p, target) < 0.55f) continue;
                    if (canAccess != null && !canAccess(p)) continue;
                    if (map.Walkable(p) && map.AccessFree(p, owner)) candidates.Add(p);
                }
            candidates.Sort((a, b) => (a - from).sqrMagnitude.CompareTo((b - from).sqrMagnitude));
            int bestCost = int.MaxValue;
            foreach (var p in candidates)
            {
                var path = Find(map, WorldMap.Cell(from), p, extraCost, canTraverse, from);
                if (path == null) continue;
                int cost = path.Count + Mathf.Max(0, accessCost?.Invoke(p) ?? 0);
                if (extraCost != null)
                    foreach (var cell in path) cost += Mathf.Max(0, extraCost(cell));
                if (cost >= bestCost) continue;
                access = p; route = path; bestCost = cost;
            }
            return route != null;
        }

        // The search and the walker use this same connection. At a fractional
        // position, try the other right-angle corner if returning to the cell
        // centre is unsafe: leave sideways first, then rejoin the grid.
        public static bool TryConnect(WorldMap map, Vector2 from, Vector2 to,
            System.Func<Vector2, Vector2, bool> canTraverse, out Vector2 corner)
        {
            Vector2 direction = to - (Vector2)WorldMap.Cell(from);
            bool verticalFirst = Mathf.Abs(direction.x) > Mathf.Abs(direction.y);
            corner = verticalFirst
                ? new Vector2(from.x, to.y) : new Vector2(to.x, from.y);
            if (CanWalkSegment(map, from, corner, canTraverse) && CanWalkSegment(map, corner, to, canTraverse)) return true;
            corner = verticalFirst ? new Vector2(to.x, from.y) : new Vector2(from.x, to.y);
            return CanWalkSegment(map, from, corner, canTraverse) && CanWalkSegment(map, corner, to, canTraverse);
        }

        public static bool CanWalkSegment(WorldMap map, Vector2 from, Vector2 to,
            System.Func<Vector2, Vector2, bool> canTraverse)
        {
            // Only axis-aligned legs are allowed. Check every touched terrain
            // cell so a fractional corner cannot cut through rocks/resources.
            if (Mathf.Abs(from.x - to.x) > 0.0001f && Mathf.Abs(from.y - to.y) > 0.0001f) return false;
            if ((to - from).sqrMagnitude < 0.00000001f) return map.Walkable(WorldMap.Cell(from));
            int minX = Mathf.CeilToInt(Mathf.Min(from.x, to.x) - 0.5f);
            int maxX = Mathf.FloorToInt(Mathf.Max(from.x, to.x) + 0.5f);
            int minY = Mathf.CeilToInt(Mathf.Min(from.y, to.y) - 0.5f);
            int maxY = Mathf.FloorToInt(Mathf.Max(from.y, to.y) + 0.5f);
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                    if (!map.Walkable(new Vector2Int(x, y))) return false;
            return canTraverse == null || canTraverse(from, to);
        }
    }
}
