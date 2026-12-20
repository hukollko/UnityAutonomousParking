using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public sealed class SensorReadings
    {
        public float[] Rays = new float[12];
        public float Front => Mathf.Min(Rays[0], Mathf.Min(Rays[1], Rays[11]));
        public float Rear => Mathf.Min(Rays[6], Mathf.Min(Rays[5], Rays[7]));
        public float Left => Mathf.Min(Rays[3], Mathf.Min(Rays[2], Rays[4]));
        public float Right => Mathf.Min(Rays[9], Mathf.Min(Rays[8], Rays[10]));

        // Углы лучей в градусах (относительно курса машины)
        static readonly float[] Angles = { 0, 30, 60, 90, 120, 150, 180, -150, -120, -90, -60, -30 };
        const float MaxRange = 8f;

        // ===== НАСТОЯЩИЙ ЛИДАР: векторное поле =====
        // Возвращает желаемый курс (в мировых координатах), который
        // притягивает к цели и отталкивается от всех видимых препятствий.
        public float ComputeBestHeading(Vector2 carCenter, float carHeading, Vector2 target, float carLength)
        {
            // 1. Притяжение к цели
            Vector2 toTarget = target - carCenter;
            float targetDist = toTarget.magnitude;
            Vector2 attraction = (targetDist > 0.01f) ? toTarget.normalized : Vector2.zero;
            attraction *= 2.5f; // вес притяжения

            // 2. Отталкивание от каждого луча
            Vector2 repulsionSum = Vector2.zero;
            float influenceRadius = 3.5f; // метры

            for (int i = 0; i < 12; i++)
            {
                float clearance = Rays[i] * carLength; // реальное расстояние в метрах
                if (clearance >= influenceRadius) continue; // далеко — не мешает

                float a = carHeading + Angles[i] * Mathf.Deg2Rad;
                Vector2 rayDir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

                // Сила отталкивания растёт при приближении (1/d^2)
                float d = Mathf.Max(clearance, 0.1f);
                float strength = Mathf.InverseLerp(influenceRadius, 0f, clearance) * 4.0f;

                // Отталкиваемся ПРОТИВ направления луча
                repulsionSum -= rayDir * strength;
            }

            // 3. Результирующий вектор
            Vector2 resultant = attraction + repulsionSum;

            if (resultant.sqrMagnitude < 0.001f)
                return carHeading; // тупик — держим текущий курс

            return Mathf.Atan2(resultant.y, resultant.x);
        }

        // Проверяет, есть ли свободный коридор в направлении (для решения "ехать/отъехать")
        public bool IsDirectionClear(Vector2 carCenter, float carHeading, float desiredHeading, float carLength)
        {
            // Смотрим лучи, близкие к desiredHeading
            float bestClearance = 0f;
            for (int i = 0; i < 12; i++)
            {
                float rayWorld = carHeading + Angles[i] * Mathf.Deg2Rad;
                float diff = Mathf.Abs(Mathf.DeltaAngle(rayWorld, desiredHeading));
                if (diff < 25f * Mathf.Deg2Rad)
                {
                    float clearance = Rays[i] * carLength;
                    if (clearance > bestClearance) bestClearance = clearance;
                }
            }
            return bestClearance > 0.6f;
        }
    }

    public sealed class RangeSensors
    {
        public const float MaxRange = 8f;
        static readonly float[] Angles = { 0, 30, 60, 90, 120, 150, 180, -150, -120, -90, -60, -30 };

        public SensorReadings Measure(VehicleState car, MapData map, List<MovingObstacle> obstacles)
        {
            SensorReadings result = new SensorReadings();
            for (int i = 0; i < 12; i++)
            {
                float a = car.Heading + Angles[i] * Mathf.Deg2Rad;
                Vector2 p = car.Center;
                Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * MaxRange;
                float best = MaxRange;
                foreach (RectData wall in map.walls)
                    if (Geometry2D.SegmentRect(p, q, wall.ToRect(), out float t))
                        best = Mathf.Min(best, t * MaxRange);
                foreach (MovingObstacle o in obstacles)
                {
                    if (!o.IsAlive) continue;
                    float radius = Mathf.Sqrt(o.Vehicle.Length * o.Vehicle.Length + o.Vehicle.Width * o.Vehicle.Width) * 0.5f;
                    if (Geometry2D.SegmentCircle(p, q, o.Vehicle.Center, radius, out float t))
                        best = Mathf.Min(best, t * MaxRange);
                }
                result.Rays[i] = best / car.Length;
                result.Rays[i] = Mathf.Max(0f, result.Rays[i] - 0.5f);
            }
            return result;
        }
    }
}