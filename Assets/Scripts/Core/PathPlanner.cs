using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public static class PathPlanner
    {
        private const float Resolution = 0.5f; // размер ячейки сетки
        private const float GoalAttraction = 2.0f;
        private const float ObstacleRepulsion = 5.0f;
        private const float ObstacleInfluenceRadius = 3.0f;

        public static List<Vector2> PlanPath(Vector2 start, Vector2 goal, MapData map, List<MovingObstacle> obstacles)
        {
            var path = new List<Vector2>();
            var current = start;
            path.Add(current);

            int maxSteps = 200;
            for (int step = 0; step < maxSteps; step++)
            {
                Vector2 force = Vector2.zero;

                // Притяжение к цели
                Vector2 toGoal = goal - current;
                float distToGoal = toGoal.magnitude;
                if (distToGoal > 0.1f)
                {
                    force += toGoal.normalized * GoalAttraction;
                }

                // Отталкивание от препятствий
                foreach (var obs in obstacles)
                {
                    if (!obs.IsAlive) continue;
                    Vector2 toObs = current - obs.Vehicle.Center;
                    float distToObs = toObs.magnitude;
                    if (distToObs < ObstacleInfluenceRadius && distToObs > 0.01f)
                    {
                        float repulsion = ObstacleRepulsion / (distToObs * distToObs);
                        force += toObs.normalized * repulsion;
                    }
                }

                // Отталкивание от стен
                foreach (RectData wall in map.walls)
                {
                    Rect w = wall.ToRect();
                    Vector2 wallCenter = new Vector2(w.x + w.width / 2f, w.y + w.height / 2f);
                    Vector2 toWall = current - wallCenter;
                    float distToWall = toWall.magnitude;
                    if (distToWall < ObstacleInfluenceRadius && distToWall > 0.01f)
                    {
                        float repulsion = ObstacleRepulsion * 2f / (distToWall * distToWall);
                        force += toWall.normalized * repulsion;
                    }
                }

                // Двигаемся по градиенту
                if (force.magnitude > 0.01f)
                {
                    current += force.normalized * Resolution;
                    path.Add(current);

                    // Проверка достижения цели
                    if (Vector2.Distance(current, goal) < 0.5f)
                    {
                        path.Add(goal);
                        break;
                    }
                }
                else
                {
                    // Локальный минимум — добавляем небольшой случайный шум
                    current += new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.3f, 0.3f));
                }
            }

            return path;
        }
    }
}