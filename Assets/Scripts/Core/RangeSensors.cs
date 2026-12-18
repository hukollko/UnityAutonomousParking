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
                    float radius = Mathf.Sqrt(o.Vehicle.Length * o.Vehicle.Length + o.Vehicle.Width * o.Vehicle.Width) * 0.5f;
                    if (Geometry2D.SegmentCircle(p, q, o.Vehicle.Center, radius, out float t))
                        best = Mathf.Min(best, t * MaxRange);
                }
                result.Rays[i] = best / car.Length;
                // корректируем на полудлину/полуширину, чтобы дистанция отражала зазор от бампера, а не от центра
                result.Rays[i] = Mathf.Max(0f, result.Rays[i] - 0.5f);
            }
            return result;
        }
    }
}