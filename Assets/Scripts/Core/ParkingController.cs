using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    // Экспертная система постановки в гараж (Вариант 3):
    // входные данные = карта, радиус разворота, начальные координаты,
    // ориентация (стороны света), дальность сенсора, макс. скорость, направление.
    // выход = скорость, направление (вперёд/назад), поворот.
    public sealed class ParkingController
    {
        private readonly RangeSensors sensors = new RangeSensors();

        private float phaseTime, stableTime, turnForwardTime, turnBackTime, approachTime, turnWaitTimer;
        private int turnStep;
        private float smoothSteer = 0f;

        public List<Vector2> waypoints = new List<Vector2>(); // пусто: A* не используется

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
            phaseTime = 0f; stableTime = 0f; turnForwardTime = 0f; turnBackTime = 0f; turnStep = 0;
            approachTime = 0f; turnWaitTimer = 0f; smoothSteer = 0f;
            Trail.Clear(); Trail.Add(car.RearAxle);
            DirectionChanges = 0; StopCount = 0;

            float gx = map.garage.x;
            float gy = map.garage.y + map.garage.height * 0.5f;
            if (map.preGaragePoint != null) PreGaragePoint = map.preGaragePoint.ToVector();
            else PreGaragePoint = new Vector2(gx - car.Length * 2.2f, gy);
            GarageTarget = new Vector2(gx + map.garage.width * 0.6f, gy);
            waypoints.Clear();

            Status = "Подъезд [" + OrientationCardinal(car.Heading) + "]";
            LastRule = "—"; LastFuzzy = null;
        }

        // no-op: совместимость со старым вызовом из симуляции
        public void PlanRoute(VehicleState car, MapData map, List<MovingObstacle> obstacles) { }

        public static string OrientationCardinal(float headingRad)
        {
            float deg = headingRad * Mathf.Rad2Deg;
            deg = ((deg % 360f) + 360f) % 360f;
            if (deg < 45f || deg >= 315f) return "E";
            if (deg < 135f) return "N";
            if (deg < 225f) return "W";
            return "S";
        }

        public void Step(VehicleState car, MapData map, List<MovingObstacle> obstacles, float dt)
        {
            phaseTime += dt;
            SensorReadings sr = sensors.Measure(car, map, obstacles);
            float garageCenterY = map.garage.y + map.garage.height * 0.5f;

            if (Phase == ParkingPhase.Approach)
            {
                approachTime += dt;
                float dPre = Vector2.Distance(car.RearAxle, PreGaragePoint) / car.Length;
                if (dPre < 0.3f)
                {
                    Phase = ParkingPhase.Turn; phaseTime = 0f; stableTime = 0f;
                    turnForwardTime = 0f; turnBackTime = 0f; turnStep = 0;
                    Status = "Точка перед гаражом. Разворот.";
                }
                else if (approachTime > 90f)
                {
                    Phase = ParkingPhase.Turn; phaseTime = 0f; stableTime = 0f;
                    turnForwardTime = 0f; turnBackTime = 0f; turnStep = 0;
                    Status = "Таймаут подъезда.";
                }
            }

            if (Phase == ParkingPhase.Turn)
            {
                float headingErr = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                if (Mathf.Abs(headingErr) < 12f) stableTime += dt; else stableTime = 0f;
                if (stableTime > 0.4f) { Phase = ParkingPhase.ReverseIn; phaseTime = 0f; Status = "Разворот завершён."; stableTime = 0f; }
                else if (phaseTime > 45f) { Phase = ParkingPhase.ReverseIn; phaseTime = 0f; Status = "Таймаут разворота."; }
            }

            if (Phase == ParkingPhase.ReverseIn)
            {
                bool inside = car.RearAxle.x > map.garage.x + 0.2f && car.RearAxle.x < map.garage.x + map.garage.width - 0.2f &&
                    car.RearAxle.y > map.garage.y + car.Width * 0.5f + 0.1f && car.RearAxle.y < map.garage.y + map.garage.height - car.Width * 0.5f - 0.1f;
                if (inside && Mathf.Abs(car.Speed) < 0.15f) { Phase = ParkingPhase.Done; Status = "Парковка завершена"; car.Step(dt, 0f, 0f); return; }
                if (phaseTime > 70f) { Phase = ParkingPhase.Done; Status = "Таймаут заезда"; car.Step(dt, 0f, 0f); return; }
            }

            if (Phase == ParkingPhase.Done) { car.Step(dt, 0f, 0f); return; }

            float command = 0f; float steer = 0f; string ruleName = "";

            if (Phase == ParkingPhase.Approach)
            {
                // ===== ЭКСПЕРТНЫЕ ПРАВИЛА подъезда (вход: сенсор + ориентация + цель) =====
                Vector2 toT = PreGaragePoint - car.Center;
                float desiredHeading = Mathf.Atan2(toT.y, toT.x);
                float err = Geometry2D.NormalizeAngle(desiredHeading - car.Heading) * Mathf.Rad2Deg;
                float baseSteer = Mathf.Clamp(err / 35f, -1f, 1f);

                float front = sr.Front * car.Length;
                float left = sr.Left * car.Length;
                float right = sr.Right * car.Length;

                steer = baseSteer;
                command = car.MaxForwardSpeed * 0.5f;
                ruleName = "R1: approach to pre-garage";

                if (front < 1.6f)
                {
                    float side = (left >= right) ? 1f : -1f; // в свободную сторону
                    steer = Mathf.Clamp(baseSteer + side * 0.8f, -1f, 1f);
                    command = car.MaxForwardSpeed * 0.35f;
                    ruleName = "R2: sensor avoid obstacle";
                    if (front < 0.7f && left < 0.7f && right < 0.7f)
                    {
                        command = -car.MaxReverseSpeed * 0.35f;
                        steer = side * 0.9f;
                        ruleName = "R3: back off (no gap)";
                    }
                }

                smoothSteer = 0.7f * smoothSteer + 0.3f * steer;
                steer = smoothSteer;

                float dPre2 = Vector2.Distance(car.RearAxle, PreGaragePoint) / car.Length;
                if (dPre2 < 0.35f && front > 1.2f) { command = 0f; steer = 0f; ruleName = "R4: at pre-garage"; }
            }
            else if (Phase == ParkingPhase.Turn)
            {
                float headingErr = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                float steerDir = headingErr > 0 ? -1f : 1f;
                bool frontFree = sr.Front > 0.45f; bool rearFree = sr.Rear > 0.45f;

                if (!frontFree && !rearFree)
                {
                    turnWaitTimer += dt;
                    if (turnWaitTimer < 2.5f) { command = 0f; steer = 0f; ruleName = "Turn: WAIT"; }
                    else
                    {
                        float side = (sr.Left > sr.Right) ? 1f : -1f;
                        command = -car.MaxReverseSpeed * 0.4f;
                        steer = side * 0.85f;
                        ruleName = "Turn: YIELD";
                        turnWaitTimer = 0f; turnStep = 1; turnForwardTime = 0f; turnBackTime = 0f;
                    }
                }
                else
                {
                    turnWaitTimer = 0f;
                    if (turnStep == 0)
                    {
                        if (frontFree) { command = car.MaxForwardSpeed * 0.35f; steer = steerDir * 0.9f; ruleName = "Turn-FWD"; turnForwardTime += dt; }
                        else { turnStep = 1; turnBackTime = 0f; }
                    }
                    else
                    {
                        if (rearFree) { command = -car.MaxReverseSpeed * 0.3f; steer = -steerDir * 0.9f; ruleName = "Turn-BACK"; turnBackTime += dt; }
                        else { turnStep = 0; turnForwardTime = 0f; }
                        if (turnBackTime > 1.2f) { turnStep = 0; turnForwardTime = 0f; }
                    }
                    if (turnForwardTime > 2.0f) { turnStep = 1; turnBackTime = 0f; }
                }
            }
            else if (Phase == ParkingPhase.ReverseIn)
            {
                // ===== НЕЧЁТКАЯ ЭКСПЕРТНАЯ СИСТЕМА (Мамдани) заезда =====
                float maxLateral = 5.0f;
                float lateral = car.RearAxle.y - garageCenterY;
                float xNorm = Mathf.Clamp(50f + (lateral / maxLateral) * 50f, 0f, 100f);
                float headingErrDeg = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                float phi = 90f - headingErrDeg;
                float theta = FuzzyEngine.InferReverseSteering(xNorm, phi);
                steer = Mathf.Clamp(theta / 30f, -1f, 1f);
                float speedFactor = Mathf.Lerp(0.35f, 0.65f, Mathf.Clamp01(1f - Mathf.Abs(theta) / 30f));
                if (sr.Rear < 0.15f) speedFactor = 0f;
                command = -car.MaxReverseSpeed * speedFactor;
                ruleName = "Fuzzy: x=" + xNorm.ToString("F1") + " phi=" + phi.ToString("F1") + " theta=" + theta.ToString("F1");
            }

            var fuzzy = new FuzzyResult { Speed = command >= 0 ? Mathf.Abs(command) / car.MaxForwardSpeed : -Mathf.Abs(command) / car.MaxReverseSpeed, Steering = steer, DominantRule = ruleName };
            fuzzy.ActiveRules.Add(ruleName);
            LastFuzzy = fuzzy; LastRule = ruleName;

            int direction = Mathf.Abs(command) < 0.05f ? 0 : (command > 0 ? 1 : -1);
            if (direction != 0 && Mathf.Abs(car.Speed) < 0.05f) StopCount++;

            bool moved = car.TryStep(dt, command, steer, map, obstacles);
            if (!moved && Phase == ParkingPhase.Turn) { turnStep = (turnStep == 0) ? 1 : 0; turnForwardTime = 0f; turnBackTime = 0f; }

            if (Trail.Count == 0 || Vector2.Distance(Trail[Trail.Count - 1], car.RearAxle) > 0.12f)
                Trail.Add(car.RearAxle);

            if (Phase == ParkingPhase.Turn) Status = "Разворот [" + OrientationCardinal(car.Heading) + "]";
            else if (Phase == ParkingPhase.ReverseIn) Status = "Заезд задним ходом [" + OrientationCardinal(car.Heading) + "]";
            else Status = "Подъезд [" + OrientationCardinal(car.Heading) + "]";
        }
    }
}