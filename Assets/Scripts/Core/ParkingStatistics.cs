using System;
using UnityEngine;

namespace AutonomousParking
{
    /// <summary>
    /// Статистика парковки для отчёта
    /// </summary>
    public sealed class ParkingStatistics
    {
        public float TotalTime { get; private set; }
        public float ApproachTime { get; private set; }
        public float TurnTime { get; private set; }
        public float ReverseTime { get; private set; }
        public int DirectionChanges { get; private set; }
        public int StopCount { get; private set; }
        public float MaxSpeed { get; private set; }
        public float TotalDistance { get; private set; }
        public float FinalAccuracy { get; private set; }
        public bool IsCompleted { get; private set; }

        private Vector2 lastPosition;
        private ParkingPhase lastPhase;

        public void Reset()
        {
            TotalTime = 0f;
            ApproachTime = 0f;
            TurnTime = 0f;
            ReverseTime = 0f;
            DirectionChanges = 0;
            StopCount = 0;
            MaxSpeed = 0f;
            TotalDistance = 0f;
            FinalAccuracy = 0f;
            IsCompleted = false;
            lastPosition = Vector2.zero;
            lastPhase = ParkingPhase.Approach;
        }

        public void Update(float dt, VehicleState car, ParkingController controller)
        {
            TotalTime += dt;

            // Время по фазам
            if (controller != null)
            {
                switch (controller.Phase)
                {
                    case ParkingPhase.Approach:
                        ApproachTime += dt;
                        break;
                    case ParkingPhase.Turn:
                        TurnTime += dt;
                        break;
                    case ParkingPhase.ReverseIn:
                        ReverseTime += dt;
                        break;
                    case ParkingPhase.Done:
                        if (!IsCompleted)
                        {
                            IsCompleted = true;
                            CalculateAccuracy(car, controller);
                        }
                        break;
                }

                // Подсчёт смены направления
                if (controller.Phase != lastPhase)
                {
                    DirectionChanges++;
                    lastPhase = controller.Phase;
                }
            }

            // Максимальная скорость
            float absSpeed = Mathf.Abs(car.Speed);
            if (absSpeed > MaxSpeed) MaxSpeed = absSpeed;

            // Пройденное расстояние
            float dist = Vector2.Distance(car.RearAxle, lastPosition);
            TotalDistance += dist;
            lastPosition = car.RearAxle;

            // Остановки
            if (absSpeed < 0.05f && TotalTime > 1f)
            {
                StopCount++;
            }
        }

        private void CalculateAccuracy(VehicleState car, ParkingController controller)
        {
            // Точность = насколько близко к центру гаража
            Vector2 garageCenter = new Vector2(
                controller.GarageTarget.x,
                controller.GarageTarget.y
            );
            float error = Vector2.Distance(car.RearAxle, garageCenter);
            FinalAccuracy = Mathf.Max(0f, 1f - error / 2f); // 1.0 = идеально, 0.0 = далеко
        }

        public string GetSummary()
        {
            return $"Время: {TotalTime:F1}с | " +
                   $"Подъезд: {ApproachTime:F1}с | " +
                   $"Разворот: {TurnTime:F1}с | " +
                   $"Задний ход: {ReverseTime:F1}с\n" +
                   $"Смены направления: {DirectionChanges} | " +
                   $"Остановки: {StopCount} | " +
                   $"Макс. скорость: {MaxSpeed:F2} м/с\n" +
                   $"Дистанция: {TotalDistance:F1}м | " +
                   $"Точность: {FinalAccuracy * 100:F0}%";
        }
    }
}