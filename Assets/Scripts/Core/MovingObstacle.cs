using UnityEngine;

namespace AutonomousParking
{
    public sealed class MovingObstacle
    {
        public VehicleState Vehicle;
        public Vector2 Velocity;

        public MovingObstacle(VehicleState vehicle, Vector2 direction, float speed)
        {
            Vehicle = vehicle;
            Velocity = direction.sqrMagnitude < 0.001f ? Vector2.right * speed : direction.normalized * speed;
            Vehicle.Heading = Mathf.Atan2(Velocity.y, Velocity.x);
        }

        public void Step(float dt, float width, float height)
        {
            Vehicle.RearAxle += Velocity * dt;
            if (Vehicle.RearAxle.x < 0.5f || Vehicle.RearAxle.x > width - 0.5f) Velocity.x *= -1f;
            if (Vehicle.RearAxle.y < 0.5f || Vehicle.RearAxle.y > height - 0.5f) Velocity.y *= -1f;
            Vehicle.RearAxle.x = Mathf.Clamp(Vehicle.RearAxle.x, 0.5f, width - 0.5f);
            Vehicle.RearAxle.y = Mathf.Clamp(Vehicle.RearAxle.y, 0.5f, height - 0.5f);
            if (Velocity.sqrMagnitude > 0.001f) Vehicle.Heading = Mathf.Atan2(Velocity.y, Velocity.x);
        }

        public Vector2 Predict(float t) => Vehicle.RearAxle + Velocity * t;
    }
}