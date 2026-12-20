using UnityEngine;

namespace AutonomousParking
{
    public sealed class MovingObstacle
    {
        public VehicleState Vehicle;
        public Vector2 Velocity;
        public bool IsAlive { get; private set; } = true;

        public MovingObstacle(VehicleState vehicle, Vector2 direction, float speed)
        {
            Vehicle = vehicle;
            Velocity = direction.sqrMagnitude < 0.001f ? Vector2.right * speed : direction.normalized * speed;
            Vehicle.Heading = Mathf.Atan2(Velocity.y, Velocity.x);
        }

        public void Step(float dt, float width, float height)
        {
            if (!IsAlive) return;

            Vehicle.RearAxle += Velocity * dt;

            // Машина исчезает, когда полностью вышла за границы карты
            float margin = Mathf.Max(Vehicle.Length, Vehicle.Width) + 0.5f;
            if (Vehicle.RearAxle.x < -margin ||
                Vehicle.RearAxle.x > width + margin ||
                Vehicle.RearAxle.y < -margin ||
                Vehicle.RearAxle.y > height + margin)
            {
                IsAlive = false;
                return;
            }

            // НЕ отражаем от границ: пусть едет за край и исчезает
            if (Velocity.sqrMagnitude > 0.001f)
                Vehicle.Heading = Mathf.Atan2(Velocity.y, Velocity.x);
        }

        public Vector2 Predict(float t) => Vehicle.RearAxle + Velocity * t;
    }
}