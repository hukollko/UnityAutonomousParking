using UnityEngine;

namespace AutonomousParking
{
    /// <summary>
    /// Фильтр плавности для скорости и руля (инерция, низкие частоты)
    /// </summary>
    public sealed class SmoothMovement
    {
        private float currentSpeed;
        private float currentSteer;
        private float targetSpeed;
        private float targetSteer;
        
        private const float SpeedSmoothing = 3.0f;  // чем больше, тем плавнее
        private const float SteerSmoothing = 5.0f;

        public void Update(float dt, float newTargetSpeed, float newTargetSteer)
        {
            targetSpeed = newTargetSpeed;
            targetSteer = newTargetSteer;

            // Плавное изменение скорости (инерция)
            float speedDiff = targetSpeed - currentSpeed;
            currentSpeed += speedDiff * Mathf.Clamp01(dt * SpeedSmoothing);

            // Плавное изменение руля
            float steerDiff = targetSteer - currentSteer;
            currentSteer += steerDiff * Mathf.Clamp01(dt * SteerSmoothing);
        }

        public float GetSpeed() => currentSpeed;
        public float GetSteer() => currentSteer;

        public void Reset(float speed, float steer)
        {
            currentSpeed = speed;
            currentSteer = steer;
            targetSpeed = speed;
            targetSteer = steer;
        }
    }
}