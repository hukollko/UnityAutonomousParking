using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public sealed class MovingObstacle
    {
        public VehicleState Vehicle;
        public Vector2 Velocity;
        public bool IsAlive { get; private set; } = true;
        private float yieldTimer = 0f;

        public MovingObstacle(VehicleState vehicle, Vector2 direction, float speed)
        {
            Vehicle = vehicle;
            Velocity = direction.sqrMagnitude < 0.001f ? Vector2.right * speed : direction.normalized * speed;
            Vehicle.Heading = Mathf.Atan2(Velocity.y, Velocity.x);
        }

        public void Step(float dt, MapData map, VehicleState player, List<MovingObstacle> allObstacles)
        {
            if (!IsAlive) return;

            if (yieldTimer > 0f)
            {
                yieldTimer -= dt;
                return;
            }

            Vector2 old = Vehicle.RearAxle;
            Vehicle.RearAxle += Velocity * dt;

            bool hitPlayer = HitsPlayer(player);
            bool hitWorld = Blocked(map);
            bool hitOther = HitsOtherObstacle(allObstacles);

            if (hitPlayer || hitOther)
            {
                // Уступаем: стоим, потом едем дальше (без отскока)
                Vehicle.RearAxle = old;
                yieldTimer = 0.8f;
            }
            else if (hitWorld)
            {
                // Упёрлось в стену/гараж/границу -> уехало, НЕ возвращается
                Vehicle.RearAxle = old;
                IsAlive = false;
                return;
            }

            if (Velocity.sqrMagnitude > 0.001f)
                Vehicle.Heading = Mathf.Atan2(Velocity.y, Velocity.x);

            float margin = Mathf.Max(Vehicle.Length, Vehicle.Width) + 0.5f;
            if (Vehicle.RearAxle.x < -margin || Vehicle.RearAxle.x > map.worldWidth + margin ||
                Vehicle.RearAxle.y < -margin || Vehicle.RearAxle.y > map.worldHeight + margin)
            {
                IsAlive = false;
            }
        }

        private bool Blocked(MapData map)
        {
            Vector2[] corners = Vehicle.Corners;
            foreach (RectData wall in map.walls)
                if (Geometry2D.IntersectsAabbObb(wall.ToRect(), corners)) return true;
            if (Geometry2D.IntersectsAabbObb(map.garage.ToRect(), corners)) return true;
            return false;
        }

        private bool HitsPlayer(VehicleState player)
        {
            if (player == null) return false;
            return Geometry2D.IntersectsObb(Vehicle.Corners, player.Corners);
        }

        private bool HitsOtherObstacle(List<MovingObstacle> allObstacles)
        {
            if (allObstacles == null) return false;
            foreach (var other in allObstacles)
            {
                if (other == this || !other.IsAlive) continue;
                if (Geometry2D.IntersectsObb(Vehicle.Corners, other.Vehicle.Corners)) return true;
            }
            return false;
        }

        public Vector2 Predict(float t) => Vehicle.RearAxle + Velocity * t;
    }
}