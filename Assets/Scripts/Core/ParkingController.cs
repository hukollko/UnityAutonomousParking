using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public sealed class ParkingController
    {
        private readonly RangeSensors sensors = new RangeSensors();

        private float phaseTime;
        private float stableTime;
        private float turnForwardTime;
        private float turnBackTime;
        private int turnStep; // 0 = вперёд с рулём, 1 = назад с противоположным

        public ParkingPhase Phase { get; private set; }
        public string Status { get; private set; }
        public string LastRule { get; private set; }
        public FuzzyResult LastFuzzy { get; private set; }

        public Vector2 PreGaragePoint { get; private set; }
        public Vector2 GarageTarget { get; private set; }
        public readonly List<Vector2> Trail = new List<Vector2>();
        public int DirectionChanges { get; private set; }
        public int StopCount { get; private set; }

        public void Reset(VehicleState car, MapData map)
        {
            Phase = ParkingPhase.Approach;
            phaseTime = 0f;
            stableTime = 0f;
            turnForwardTime = 0f;
            turnBackTime = 0f;
            turnStep = 0;
            Trail.Clear();
            Trail.Add(car.RearAxle);
            DirectionChanges = 0;
            StopCount = 0;

            float gx = map.garage.x;
            float gy = map.garage.y + map.garage.height * 0.5f;

            if (map.preGaragePoint != null)
                PreGaragePoint = map.preGaragePoint.ToVector();
            else
                PreGaragePoint = new Vector2(gx - car.Length * 2.2f, gy);

            GarageTarget = new Vector2(gx + map.garage.width * 0.6f, gy);

            Status = "Движение вперёд к точке перед гаражом";
            LastRule = "—";
            LastFuzzy = null;
        }

        public void Step(VehicleState car, MapData map, List<MovingObstacle> obstacles, float dt)
        {
            phaseTime += dt;
            SensorReadings sr = sensors.Measure(car, map, obstacles);

            float garageCenterY = map.garage.y + map.garage.height * 0.5f;

            // 1. Approach -> Turn
            if (Phase == ParkingPhase.Approach)
            {
                float dPre = Vector2.Distance(car.RearAxle, PreGaragePoint) / car.Length;
                if (dPre < 0.45f)
                {
                    Phase = ParkingPhase.Turn;
                    phaseTime = 0f;
                    stableTime = 0f;
                    turnForwardTime = 0f;
                    turnBackTime = 0f;
                    turnStep = 0;
                    Status = "Точка перед гаражом достигнута. Разворот.";
                }
            }

            // 2. Turn: трёхточечный разворот (вперёд/назад с полным рулём), пока нос не от гаража (Heading ≈ PI)
            if (Phase == ParkingPhase.Turn)
            {
                float headingErr = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                if (Mathf.Abs(headingErr) < 12f) stableTime += dt;
                else stableTime = 0f;

                if (stableTime > 0.4f)
                {
                    Phase = ParkingPhase.ReverseIn;
                    phaseTime = 0f;
                    Status = "Разворот завершён. Заезд задним ходом.";
                    stableTime = 0f;
                }
                else if (phaseTime > 45f)
                {
                    Phase = ParkingPhase.ReverseIn;
                    phaseTime = 0f;
                    Status = "Таймаут разворота — переходим к заднему ходу.";
                }
            }

            // 3. ReverseIn -> Done
            if (Phase == ParkingPhase.ReverseIn)
            {
                bool inside =
                    car.RearAxle.x > map.garage.x + 0.2f &&
                    car.RearAxle.x < map.garage.x + map.garage.width - 0.2f &&
                    car.RearAxle.y > map.garage.y + car.Width * 0.5f + 0.1f &&
                    car.RearAxle.y < map.garage.y + map.garage.height - car.Width * 0.5f - 0.1f;

                if (inside && Mathf.Abs(car.Speed) < 0.15f)
                {
                    Phase = ParkingPhase.Done;
                    Status = "Парковка завершена";
                    car.Step(dt, 0f, 0f);
                    return;
                }

                if (phaseTime > 70f)
                {
                    Phase = ParkingPhase.Done;
                    Status = "Таймаут заезда";
                    car.Step(dt, 0f, 0f);
                    return;
                }
            }

            if (Phase == ParkingPhase.Done)
            {
                car.Step(dt, 0f, 0f);
                return;
            }

            // ---------- Управление по фазам ----------
            float command = 0f;
            float steer = 0f;
            string ruleName = "";

            if (Phase == ParkingPhase.Approach)
            {
                Vector2 target = PreGaragePoint;
                float dx = target.x - car.RearAxle.x;
                float dy = target.y - car.RearAxle.y;
                float distNorm = Mathf.Sqrt(dx * dx + dy * dy) / car.Length;

                float desiredAngle = Mathf.Atan2(dy, dx);
                float targetAngle = Geometry2D.NormalizeAngle(desiredAngle - car.Heading) * Mathf.Rad2Deg;

                steer = Mathf.Clamp(targetAngle / 35f, -1f, 1f);
                command = car.MaxForwardSpeed * 0.5f;

                if (sr.Front < 0.35f) { command = 0f; steer = sr.Left > sr.Right ? 0.7f : -0.7f; ruleName = "A: obstacle"; }
                else if (distNorm < 0.35f) { command = 0f; ruleName = "A: at pre-garage"; }
                else ruleName = "A: forward to pre-garage";
            }
            else if (Phase == ParkingPhase.Turn)
            {
                float headingErr = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                float steerDir = headingErr > 0 ? -1f : 1f; // если нос правее PI — крутим влево

                // Определяем, куда можно двигаться: вперёд свободно?
                bool frontFree = sr.Front > 0.45f;
                bool rearFree = sr.Rear > 0.45f;

                if (turnStep == 0)
                {
                    // Едем вперёд с полным рулём, пока есть место
                    if (frontFree)
                    {
                        command = car.MaxForwardSpeed * 0.35f;
                        steer = steerDir * 0.9f;
                        ruleName = $"Turn-FWD: err={headingErr:F1}";
                        turnForwardTime += dt;
                    }
                    else
                    {
                        // Спереди стена — переходим к откату назад с противоположным рулём
                        turnStep = 1;
                        turnBackTime = 0f;
                    }
                }
                else
                {
                    // Откат назад с противоположным рулём, чтобы довернуть нос
                    if (rearFree)
                    {
                        command = -car.MaxReverseSpeed * 0.3f;
                        steer = -steerDir * 0.9f;
                        ruleName = $"Turn-BACK: err={headingErr:F1}";
                        turnBackTime += dt;
                    }
                    else
                    {
                        // Сзади стена — снова вперёд
                        turnStep = 0;
                        turnForwardTime = 0f;
                    }

                    if (turnBackTime > 1.2f)
                    {
                        turnStep = 0;
                        turnForwardTime = 0f;
                    }
                }

                if (turnForwardTime > 2.0f)
                {
                    turnStep = 1;
                    turnBackTime = 0f;
                }
            }
            else if (Phase == ParkingPhase.ReverseIn)
            {
                float maxLateral = 5.0f;
                float lateral = car.RearAxle.y - garageCenterY;
                float xNorm = Mathf.Clamp(50f + (lateral / maxLateral) * 50f, 0f, 100f);

                // phi = 90° при Heading = PI (нос от гаража)
                float headingErrDeg = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                float phi = 90f - headingErrDeg;

                float theta = FuzzyEngine.InferReverseSteering(xNorm, phi);
                steer = Mathf.Clamp(theta / 30f, -1f, 1f);

                float speedFactor = Mathf.Lerp(0.35f, 0.65f, Mathf.Clamp01(1f - Mathf.Abs(theta) / 30f));
                if (sr.Rear < 0.35f) speedFactor = 0f;

                command = -car.MaxReverseSpeed * speedFactor;
                ruleName = $"Reverse: x={xNorm:F1}, phi={phi:F1}, theta={theta:F1}";
            }

            var fuzzy = new FuzzyResult
            {
                Speed = command >= 0 ? Mathf.Abs(command) / car.MaxForwardSpeed : -Mathf.Abs(command) / car.MaxReverseSpeed,
                Steering = steer,
                DominantRule = ruleName
            };
            fuzzy.ActiveRules.Add(ruleName);
            LastFuzzy = fuzzy;
            LastRule = ruleName;

            int direction = Mathf.Abs(command) < 0.05f ? 0 : (command > 0 ? 1 : -1);
            if (direction != 0 && Mathf.Abs(car.Speed) < 0.05f) StopCount++;

            bool moved = car.TryStep(dt, command, steer, map, obstacles);
            if (!moved)
            {
                // Если упёрлись — принудительно меняем направление в Turn (трёхточечный)
                if (Phase == ParkingPhase.Turn)
                {
                    turnStep = (turnStep == 0) ? 1 : 0;
                    turnForwardTime = 0f;
                    turnBackTime = 0f;
                }
            }

            if (Trail.Count == 0 || Vector2.Distance(Trail[Trail.Count - 1], car.RearAxle) > 0.12f)
                Trail.Add(car.RearAxle);

            if (Phase == ParkingPhase.Turn)
                Status = "Выполняется разворот перед гаражом";
            else if (Phase == ParkingPhase.ReverseIn)
                Status = "Заезд задним ходом в гараж";
            else
                Status = "Подъезд к точке перед гаражом";
        }
    }
}