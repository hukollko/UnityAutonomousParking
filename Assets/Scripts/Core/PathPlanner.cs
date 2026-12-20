using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public static class PathPlanner
    {
        private const float Resolution = 0.5f;
        private const float ObstacleMargin = 0.75f; // half-width car + safety

        public static List<Vector2> FindPath(Vector2 start, Vector2 goal, MapData map)
        {
            int gridW = Mathf.CeilToInt(map.worldWidth / Resolution);
            int gridH = Mathf.CeilToInt(map.worldHeight / Resolution);
            bool[,] grid = new bool[gridW, gridH];

            for (int x = 0; x < gridW; x++)
                for (int y = 0; y < gridH; y++)
                {
                    Vector2 wp = new Vector2(x * Resolution + Resolution / 2f, y * Resolution + Resolution / 2f);
                    grid[x, y] = IsPassable(wp, map);
                }

            Vector2Int startNode = WorldToGrid(start, Resolution);
            Vector2Int goalNode = WorldToGrid(goal, Resolution);
            startNode.x = Mathf.Clamp(startNode.x, 0, gridW - 1); startNode.y = Mathf.Clamp(startNode.y, 0, gridH - 1);
            goalNode.x = Mathf.Clamp(goalNode.x, 0, gridW - 1); goalNode.y = Mathf.Clamp(goalNode.y, 0, gridH - 1);

            if (!grid[startNode.x, startNode.y]) startNode = FindNearestPassable(grid, startNode, gridW, gridH);
            if (!grid[goalNode.x, goalNode.y]) goalNode = FindNearestPassable(grid, goalNode, gridW, gridH);
            if (startNode.x < 0 || goalNode.x < 0) return new List<Vector2>();

            var openSet = new List<Vector2Int> { startNode };
            var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
            var gScore = new Dictionary<Vector2Int, float> { { startNode, 0f } };
            var fScore = new Dictionary<Vector2Int, float> { { startNode, Heuristic(startNode, goalNode) * Resolution } };

            int maxIter = 30000, iter = 0;
            while (openSet.Count > 0 && iter < maxIter)
            {
                iter++;
                Vector2Int current = openSet[0];
                float minF = fScore[current];
                for (int i = 1; i < openSet.Count; i++)
                    if (fScore[openSet[i]] < minF) { minF = fScore[openSet[i]]; current = openSet[i]; }

                if (current == goalNode)
                {
                    var raw = ReconstructPath(cameFrom, current, Resolution);
                    return SmoothPath(raw, map);
                }
                openSet.Remove(current);

                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        Vector2Int nb = new Vector2Int(current.x + dx, current.y + dy);
                        if (nb.x < 0 || nb.x >= gridW || nb.y < 0 || nb.y >= gridH) continue;
                        if (!grid[nb.x, nb.y]) continue;
                        if (dx != 0 && dy != 0 && (!grid[current.x + dx, current.y] || !grid[current.x, current.y + dy])) continue;
                        float tG = gScore[current] + ((dx != 0 && dy != 0) ? 1.414f : 1f) * Resolution;
                        if (!gScore.ContainsKey(nb) || tG < gScore[nb])
                        {
                            cameFrom[nb] = current;
                            gScore[nb] = tG;
                            fScore[nb] = tG + Heuristic(nb, goalNode) * Resolution;
                            if (!openSet.Contains(nb)) openSet.Add(nb);
                        }
                    }
            }
            return new List<Vector2>();
        }

        public static List<Vector2> SmoothPath(List<Vector2> path, MapData map)
        {
            if (path.Count < 3) return path;
            var smoothed = new List<Vector2> { path[0] };
            int anchor = 0;
            while (anchor < path.Count - 1)
            {
                int farthest = anchor + 1;
                for (int i = anchor + 2; i < path.Count; i++)
                    if (HasLineOfSight(path[anchor], path[i], map)) farthest = i;
                smoothed.Add(path[farthest]);
                anchor = farthest;
            }
            return smoothed;
        }

        // LOS теперь проверяет РАСШИРЕННЫЕ стены (с margin), чтобы не резать углы сквозь стену
        private static bool HasLineOfSight(Vector2 a, Vector2 b, MapData map)
        {
            foreach (RectData wall in map.walls)
            {
                Rect w = wall.ToRect();
                Rect expanded = new Rect(w.x - ObstacleMargin, w.y - ObstacleMargin, w.width + 2f * ObstacleMargin, w.height + 2f * ObstacleMargin);
                if (Geometry2D.SegmentRect(a, b, expanded, out _)) return false;
            }
            return true;
        }

        private static Vector2Int FindNearestPassable(bool[,] grid, Vector2Int center, int gw, int gh)
        {
            for (int r = 1; r < 20; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        Vector2Int c = new Vector2Int(center.x + dx, center.y + dy);
                        if (c.x >= 0 && c.x < gw && c.y >= 0 && c.y < gh && grid[c.x, c.y]) return c;
                    }
            return new Vector2Int(-1, -1);
        }

        private static bool IsPassable(Vector2 pos, MapData map)
        {
            foreach (RectData wall in map.walls)
            {
                Rect w = wall.ToRect();
                if (pos.x > w.x - ObstacleMargin && pos.x < w.x + w.width + ObstacleMargin &&
                    pos.y > w.y - ObstacleMargin && pos.y < w.y + w.height + ObstacleMargin) return false;
            }
            Rect g = map.garage.ToRect();
            if (pos.x > g.x - ObstacleMargin && pos.x < g.x + g.width + ObstacleMargin &&
                pos.y > g.y - ObstacleMargin && pos.y < g.y + g.height + ObstacleMargin)
            {
                if (pos.x < g.x + 0.5f) return true;
                return false;
            }
            return true;
        }
        private static Vector2Int WorldToGrid(Vector2 wp, float res) => new Vector2Int(Mathf.FloorToInt(wp.x / res), Mathf.FloorToInt(wp.y / res));
        private static float Heuristic(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Mathf.Max(dx, dy) + 0.414f * Mathf.Min(dx, dy);
        }
        private static List<Vector2> ReconstructPath(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int cur, float res)
        {
            var path = new List<Vector2>();
            while (cameFrom.ContainsKey(cur)) { path.Add(new Vector2(cur.x * res + res / 2f, cur.y * res + res / 2f)); cur = cameFrom[cur]; }
            path.Reverse();
            return path;
        }
    }
}