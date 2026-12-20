using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public sealed class VehicleState
    {
        public Vector2 RearAxle;
        public float Heading;
        public float Speed;
        public readonly float Length, Width, WheelBase, MaxForwardSpeed, MaxReverseSpeed, MaxAcceleration, MaxDeceleration, MaxSteer;
        public Color Color;

        public VehicleState(float x, float y, float heading, float length, float width, float minRadius, Color color)
        {
            RearAxle = new Vector2(x, y);
            Heading = heading;
            Length = length;
            Width = width;
            WheelBase = length * 0.64f;
            MaxForwardSpeed = 5.0f;
            MaxReverseSpeed = 2.3f;
            MaxAcceleration = 3.0f;
            MaxDeceleration = 6.0f;
            MaxSteer = Mathf.Atan(WheelBase / Mathf.Max(minRadius, 0.1f));
            Color = color;
        }

        public Vector2 Center => RearAxle + Forward * (Length * 0.5f);
        public Vector2 Forward => new Vector2(Mathf.Cos(Heading), Mathf.Sin(Heading));
        public Vector2[] Corners => Geometry2D.Corners(RearAxle, Heading, Length, Width);

        public VehicleState Clone()
        {
            VehicleState c = new VehicleState(RearAxle.x, RearAxle.y, Heading, Length, Width,
                WheelBase / Mathf.Max(Mathf.Tan(MaxSteer), 0.001f), Color);
            c.Speed = Speed;
            return c;
        }

        public void Step(float dt, float targetSpeed, float normalizedSteer)
        {
            targetSpeed = Mathf.Clamp(targetSpeed, -MaxReverseSpeed, MaxForwardSpeed);
            float dv = targetSpeed - Speed;
            bool braking = Speed * targetSpeed < 0f || Mathf.Abs(targetSpeed) < Mathf.Abs(Speed) - 0.0001f;
            float rate = braking ? MaxDeceleration : MaxAcceleration;
            Speed += Mathf.Clamp(dv, -rate * dt, rate * dt);

            float delta = Mathf.Clamp(normalizedSteer, -1f, 1f) * MaxSteer;
            float omega = Speed / Mathf.Max(WheelBase, 0.01f) * Mathf.Tan(delta);
            float midHeading = Heading + omega * dt * 0.5f;
            RearAxle += new Vector2(Mathf.Cos(midHeading), Mathf.Sin(midHeading)) * (Speed * dt);
            Heading = Geometry2D.NormalizeAngle(Heading + omega * dt);
        }

        /// <summary>
        /// Безопасный шаг: пробует сдвинуться и проверить пересечение корпуса с препятствиями.
        /// Если столкновение — откатывает позицию и обнуляет скорость.
        /// </summary>
        public bool TryStep(float dt, float targetSpeed, float normalizedSteer,
            MapData map, List<MovingObstacle> obstacles)
        {
            Vector2 oldRear = RearAxle;
            float oldHeading = Heading;
            float oldSpeed = Speed;

            Step(dt, targetSpeed, normalizedSteer);

            if (IsColliding(map, obstacles))
            {
                RearAxle = oldRear;
                Heading = oldHeading;
                Speed = 0f;
                return false;
            }
            return true;
        }

        public bool IsColliding(MapData map, List<MovingObstacle> obstacles)
        {
            Vector2[] corners = Corners;
            // запас: проверяем чуть увеличенный OBB (на 0.02)
            Vector2[] expanded = ExpandCorners(corners, 0.02f);

            foreach (RectData wall in map.walls)
                if (Geometry2D.IntersectsAabbObb(wall.ToRect(), expanded))
                    return true;

            foreach (MovingObstacle o in obstacles)
                if (Geometry2D.IntersectsObb(expanded, o.Vehicle.Corners))
                    return true;

            return false;
        }

        private static Vector2[] ExpandCorners(Vector2[] corners, float margin)
        {
            Vector2 center = (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f;
            Vector2[] res = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                Vector2 dir = (corners[i] - center);
                float len = dir.magnitude;
                res[i] = len > 1e-5f ? center + dir / len * (len + margin) : corners[i];
            }
            return res;
        }
    }
}