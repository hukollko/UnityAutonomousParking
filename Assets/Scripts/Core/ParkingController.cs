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
        private int turnStep;
        private float approachTime;

        private int avoidSide = 0;     // -1 влево, +1 вправо, 0 не выбрано
        private float waitTimer = 0f;  // ожидание движущегося/тупика
        private const float Deadband = 4f; // градусы: ниже -> руль 0 (нет дрожания)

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
            approachTime = 0f; avoidSide = 0; waitTimer = 0f;

            Trail.Clear(); Trail.Add(car.RearAxle);
            DirectionChanges = 0; StopCount = 0;

            float gx = map.garage.x;
            float gy = map.garage.y + map.garage.height * 0.5f;
            if (map.preGaragePoint != null) PreGaragePoint = map.preGaragePoint.ToVector();
            else PreGaragePoint = new Vector2(gx - car.Length * 2.2f, gy);
            GarageTarget = new Vector2(gx + map.garage.width * 0.6f, gy);

            Status = "Движение вперёд к точке перед гаражом";
            LastRule = "—"; LastFuzzy = null;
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
                    Status = "Точка перед гаражом достигнута. Разворот.";
                }
                else if (approachTime > 90f)
                {
                    Phase = ParkingPhase.Turn; phaseTime = 0f; stableTime = 0f;
                    turnForwardTime = 0f; turnBackTime = 0f; turnStep = 0;
                    Status = "Таймаут подъезда — разворот с текущей позиции.";
                }
            }

            if (Phase == ParkingPhase.Turn)
            {
                float headingErr = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                if (Mathf.Abs(headingErr) < 12f) stableTime += dt; else stableTime = 0f;
                if (stableTime > 0.4f)
                {
                    Phase = ParkingPhase.ReverseIn; phaseTime = 0f;
                    Status = "Разворот завершён. Заезд задним ходом."; stableTime = 0f;
                }
                else if (phaseTime > 45f)
                {
                    Phase = ParkingPhase.ReverseIn; phaseTime = 0f; Status = "Таймаут разворота.";
                }
            }

            if (Phase == ParkingPhase.ReverseIn)
            {
                bool inside =
                    car.RearAxle.x > map.garage.x + 0.2f &&
                    car.RearAxle.x < map.garage.x + map.garage.width - 0.2f &&
                    car.RearAxle.y > map.garage.y + car.Width * 0.5f + 0.1f &&
                    car.RearAxle.y < map.garage.y + map.garage.height - car.Width * 0.5f - 0.1f;
                if (inside && Mathf.Abs(car.Speed) < 0.15f)
                {
                    Phase = ParkingPhase.Done; Status = "Парковка завершена";
                    car.Step(dt, 0f, 0f); return;
                }
                if (phaseTime > 70f)
                {
                    Phase = ParkingPhase.Done; Status = "Таймаут заезда";
                    car.Step(dt, 0f, 0f); return;
                }
            }

            if (Phase == ParkingPhase.Done) { car.Step(dt, 0f, 0f); return; }

            float command = 0f; float steer = 0f; string ruleName = "";

            if (Phase == ParkingPhase.Approach)
            {
                Vector2 fwd = new Vector2(Mathf.Cos(car.Heading), Mathf.Sin(car.Heading));
                Vector2 toTarget = PreGaragePoint - car.Center;
                float targetDist = toTarget.magnitude;
                Vector2 toTargetDir = targetDist > 0.01f ? toTarget / targetDist : fwd;
                Vector2 sideVec = new Vector2(-toTargetDir.y, toTargetDir.x);

                // Ближайшее препятствие в секторе движения (заранее, до 5 длин)
                MovingObstacle blocker = null; float blockerDist = float.MaxValue;
                foreach (var o in obstacles)
                {
                    if (o == null || !o.IsAlive) continue;
                    Vector2 rel = o.Vehicle.Center - car.Center;
                    float dist = rel.magnitude;
                    if (dist > car.Length * 5f || dist < 0.01f) continue;
                    float ang = Vector2.Angle(fwd, rel);
                    if (ang < 75f && dist < blockerDist) { blocker = o; blockerDist = dist; }
                }

                if (blocker != null && blockerDist < car.Length * 4f)
                {
                    Vector2 rel = blocker.Vehicle.Center - car.Center;
                    float along = Vector2.Dot(rel, toTargetDir);
                    float lateral = Vector2.Dot(rel, sideVec);
                    float halfGap = car.Width * 0.5f + blocker.Vehicle.Width * 0.5f + 0.5f;
                    bool onPath = along > 0f && Mathf.Abs(lateral) < halfGap;
                    bool moving = blocker.Velocity.sqrMagnitude > 0.05f;

                    // Есть ли свободный карман для объезда (боковой луч + диагональ)
                    float leftClear = Mathf.Min(sr.Rays[2], sr.Rays[3]);
                    float rightClear = Mathf.Min(sr.Rays[9], sr.Rays[10]);
                    bool leftPocket = leftClear * car.Length > 2.5f;
                    bool rightPocket = rightClear * car.Length > 2.5f;

                    if (moving && onPath && waitTimer < 6f)
                    {
                        // ДВИЖУЩЕЕСЯ на пути -> встаём и ждём (руль 0, нет дрожания)
                        waitTimer += dt;
                        command = 0f; steer = 0f;
                        ruleName = "A: WAIT moving";
                    }
                    else if (onPath && !leftPocket && !rightPocket && waitTimer < 6f)
                    {
                        // Нет кармана (узкий проход) -> ждём
                        waitTimer += dt;
                        command = 0f; steer = 0f;
                        ruleName = "A: WAIT no pocket";
                    }
                    else
                    {
                        // ОБЪЕЗД с фиксацией стороны (детерминированно)
                        waitTimer = 0f;
                        if (avoidSide == 0)
                        {
                            if (leftPocket && rightPocket) avoidSide = (lateral >= 0f) ? -1 : 1;
                            else if (leftPocket) avoidSide = -1;
                            else if (rightPocket) avoidSide = 1;
                            else avoidSide = (lateral >= 0f) ? -1 : 1; // крайний случай
                        }
                        Vector2 desired = (toTargetDir + sideVec * avoidSide * 0.9f).normalized;
                        float desiredHeading = Mathf.Atan2(desired.y, desired.x);
                        float err = Geometry2D.NormalizeAngle(desiredHeading - car.Heading) * Mathf.Rad2Deg;
                        steer = Mathf.Abs(err) < Deadband ? 0f : Mathf.Clamp(err / 28f, -1f, 1f);
                        command = car.MaxForwardSpeed * 0.4f;
                        ruleName = "A: AVOID side " + (avoidSide > 0 ? "R" : "L");

                        // Завершили объезд: препятствие позади по диагонали -> сброс стороны
                        float behindLeft = sr.Rays[4]; float behindRight = sr.Rays[8];
                        bool passed = (avoidSide < 0 && behindLeft * car.Length > 1.2f) ||
                                      (avoidSide > 0 && behindRight * car.Length > 1.2f);
                        if (passed) avoidSide = 0;
                    }
                }
                else
                {
                    // Чисто -> к цели (deadband против дрожания)
                    avoidSide = 0; waitTimer = 0f;
                    float desiredHeading = Mathf.Atan2(toTargetDir.y, toTargetDir.x);
                    float err = Geometry2D.NormalizeAngle(desiredHeading - car.Heading) * Mathf.Rad2Deg;
                    steer = Mathf.Abs(err) < Deadband ? 0f : Mathf.Clamp(err / 35f, -1f, 1f);
                    command = car.MaxForwardSpeed * 0.5f;
                    ruleName = "A: clear";
                }

                float dPre2 = Vector2.Distance(car.RearAxle, PreGaragePoint) / car.Length;
                if (dPre2 < 0.35f && blocker == null) { command = 0f; steer = 0f; ruleName = "A: at pre-garage"; }
            }
            else if (Phase == ParkingPhase.Turn)
            {
                float headingErr = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                float steerDir = headingErr > 0 ? -1f : 1f;
                bool frontFree = sr.Front > 0.45f; bool rearFree = sr.Rear > 0.45f;
                if (turnStep == 0)
                {
                    if (frontFree) { command = car.MaxForwardSpeed * 0.35f; steer = steerDir * 0.9f;
                        ruleName = "Turn-FWD err=" + headingErr.ToString("F1"); turnForwardTime += dt; }
                    else { turnStep = 1; turnBackTime = 0f; }
                }
                else
                {
                    if (rearFree) { command = -car.MaxReverseSpeed * 0.3f; steer = -steerDir * 0.9f;
                        ruleName = "Turn-BACK err=" + headingErr.ToString("F1"); turnBackTime += dt; }
                    else { turnStep = 0; turnForwardTime = 0f; }
                    if (turnBackTime > 1.2f) { turnStep = 0; turnForwardTime = 0f; }
                }
                if (turnForwardTime > 2.0f) { turnStep = 1; turnBackTime = 0f; }
            }
            else if (Phase == ParkingPhase.ReverseIn)
            {
                float maxLateral = 5.0f;
                float lateral = car.RearAxle.y - garageCenterY;
                float xNorm = Mathf.Clamp(50f + (lateral / maxLateral) * 50f, 0f, 100f);
                float headingErrDeg = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                float phi = 90f - headingErrDeg;
                float theta = FuzzyEngine.InferReverseSteering(xNorm, phi);
                steer = Mathf.Clamp(theta / 30f, -1f, 1f);
                float speedFactor = Mathf.Lerp(0.35f, 0.65f, Mathf.Clamp01(1f - Mathf.Abs(theta) / 30f));
                if (sr.Rear < 0.35f) speedFactor = 0f;
                command = -car.MaxReverseSpeed * speedFactor;
                ruleName = "Reverse x=" + xNorm.ToString("F1") + " phi=" + phi.ToString("F1") + " theta=" + theta.ToString("F1");
            }

            var fuzzy = new FuzzyResult
            {
                Speed = command >= 0 ? Mathf.Abs(command) / car.MaxForwardSpeed : -Mathf.Abs(command) / car.MaxReverseSpeed,
                Steering = steer, DominantRule = ruleName
            };
            fuzzy.ActiveRules.Add(ruleName);
            LastFuzzy = fuzzy; LastRule = ruleName;

            int direction = Mathf.Abs(command) < 0.05f ? 0 : (command > 0 ? 1 : -1);
            if (direction != 0 && Mathf.Abs(car.Speed) < 0.05f) StopCount++;

            bool moved = car.TryStep(dt, command, steer, map, obstacles);
            if (!moved && Phase == ParkingPhase.Turn)
            { turnStep = (turnStep == 0) ? 1 : 0; turnForwardTime = 0f; turnBackTime = 0f; }

            if (Trail.Count == 0 || Vector2.Distance(Trail[Trail.Count - 1], car.RearAxle) > 0.12f)
                Trail.Add(car.RearAxle);

            if (Phase == ParkingPhase.Turn) Status = "Выполняется разворот перед гаражом";
            else if (Phase == ParkingPhase.ReverseIn) Status = "Заезд задним ходом в гараж";
            else Status = "Подъезд к точке перед гаражом";
        }
    }
}