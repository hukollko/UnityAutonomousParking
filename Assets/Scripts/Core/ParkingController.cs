using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public sealed class ParkingController
    {
        private readonly RangeSensors sensors = new RangeSensors();

        private float phaseTime, stableTime, turnForwardTime, turnBackTime, approachTime, turnWaitTimer;
        private int turnStep;

        public List<Vector2> waypoints = new List<Vector2>();
        private int waypointIndex = 0;
        private float smoothSteer = 0f;

        public ParkingPhase Phase { get; private set; }
        public string Status { get; private set; }
        public string LastRule { get; private set; }
        public FuzzyResult LastFuzzy { get; private set; }
        public Vector2 PreGaragePoint { get; private set; }
        public Vector2 GarageTarget { get; private set; }
        public readonly List<Vector2> Trail = new List<Vector2>();
        public int DirectionChanges { get; private set; }
        public int StopCount { get; private set; }
        public string PathInfo { get; private set; } = "";

        public void Reset(VehicleState car, MapData map)
        {
            Phase = ParkingPhase.Approach;
            phaseTime = 0f; stableTime = 0f; turnForwardTime = 0f; turnBackTime = 0f; turnStep = 0;
            approachTime = 0f; waypointIndex = 0; smoothSteer = 0f; turnWaitTimer = 0f;
            Trail.Clear(); Trail.Add(car.RearAxle);
            DirectionChanges = 0; StopCount = 0;

            float gx = map.garage.x;
            float gy = map.garage.y + map.garage.height * 0.5f;
            if (map.preGaragePoint != null) PreGaragePoint = map.preGaragePoint.ToVector();
            else PreGaragePoint = new Vector2(gx - car.Length * 2.2f, gy);
            GarageTarget = new Vector2(gx + map.garage.width * 0.6f, gy);

            waypoints = PathPlanner.FindPath(car.RearAxle, PreGaragePoint, map);
            PathInfo = "waypoints=" + waypoints.Count;
            Status = waypoints.Count > 0 ? ("Путь: " + waypoints.Count + " точек") : "Путь не найден";
            LastRule = "—"; LastFuzzy = null;
        }

        private Vector2 FindLookahead(VehicleState car, float lookaheadDist)
        {
            if (waypoints.Count == 0) return PreGaragePoint;
            while (waypointIndex < waypoints.Count - 1 && Vector2.Distance(car.RearAxle, waypoints[waypointIndex]) < 0.6f)
                waypointIndex++;
            for (int i = waypointIndex; i < waypoints.Count; i++)
                if (Vector2.Distance(car.RearAxle, waypoints[i]) >= lookaheadDist)
                    return waypoints[i];
            return waypoints[waypoints.Count - 1];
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
                if (dPre < 0.3f || (waypoints.Count > 0 && waypointIndex >= waypoints.Count - 1))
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
                // ===== Pure Pursuit по глобальному A* пути =====
                float lookahead = Mathf.Max(1.8f, car.Speed * 0.5f + 1.2f);
                Vector2 target = FindLookahead(car, lookahead);
                Vector2 toTarget = target - car.Center;
                float cosH = Mathf.Cos(car.Heading), sinH = Mathf.Sin(car.Heading);
                float localX = toTarget.x * cosH + toTarget.y * sinH;
                float localY = -toTarget.x * sinH + toTarget.y * cosH;
                float alpha = Mathf.Atan2(localY, localX);
                float curvature = 2f * Mathf.Sin(alpha) / lookahead;
                float steerAngle = Mathf.Atan(curvature * car.WheelBase);
                float rawSteer = Mathf.Clamp(steerAngle / car.MaxSteer, -1f, 1f);

                // ===== ЛИДАРНАЯ КОРРЕКЦИЯ (объезд по датчикам) =====
                // Если впереди/в lookahead-секторе по лучам препятствие ближе порога —
                // смещаем руль в свободную сторону (Left/Right лучи).
                float frontClear = sr.Front * car.Length;
                float leftClear = sr.Left * car.Length;
                float rightClear = sr.Right * car.Length;
                float dangerDist = 1.6f;
                if (frontClear < dangerDist)
                {
                    float sideBias = (leftClear > rightClear) ? -1f : 1f; // крутим в свободную сторону
                    rawSteer = Mathf.Clamp(rawSteer + sideBias * 0.6f, -1f, 1f);
                    ruleName = "A: lidar avoid";
                }
                else
                {
                    ruleName = "A: pure pursuit";
                }

                // EMA фильтр
                smoothSteer = 0.7f * smoothSteer + 0.3f * rawSteer;
                steer = smoothSteer;

                float align = Mathf.Clamp01(1f - Mathf.Abs(steer) * 0.6f);
                command = car.MaxForwardSpeed * Mathf.Lerp(0.3f, 0.5f, align);

                // Движущееся на пути -> ждём
                MovingObstacle blocker = null; float blockerDist = float.MaxValue;
                Vector2 fwd = new Vector2(cosH, sinH);
                foreach (var o in obstacles)
                {
                    if (o == null || !o.IsAlive) continue;
                    Vector2 rel = o.Vehicle.Center - car.Center;
                    float dist = rel.magnitude;
                    if (dist > car.Length * 4f || dist < 0.01f) continue;
                    if (Vector2.Angle(fwd, rel) < 60f && dist < blockerDist) { blocker = o; blockerDist = dist; }
                }
                if (blocker != null && blocker.Velocity.sqrMagnitude > 0.05f && blockerDist < car.Length * 2.0f && frontClear < 1.2f)
                {
                    command = 0f; steer = smoothSteer;
                    ruleName = "A: WAIT moving";
                }
            }
            else if (Phase == ParkingPhase.Turn)
            {
                float headingErr = Geometry2D.NormalizeAngle(car.Heading - Mathf.PI) * Mathf.Rad2Deg;
                float steerDir = headingErr > 0 ? -1f : 1f;
                bool frontFree = sr.Front > 0.45f; bool rearFree = sr.Rear > 0.45f;

                // Взаимная блокировка: оба заблокированы -> ждём, потом уступаем (отъезд в сторону)
                if (!frontFree && !rearFree)
                {
                    turnWaitTimer += dt;
                    if (turnWaitTimer < 2.5f)
                    {
                        command = 0f; steer = 0f;
                        ruleName = "Turn: WAIT obstacle";
                    }
                    else
                    {
                        // Уступаем: отъезд назад + поворот в свободную сторону
                        float side = (sr.Left > sr.Right) ? 1f : -1f;
                        command = -car.MaxReverseSpeed * 0.4f;
                        steer = side * 0.85f;
                        ruleName = "Turn: YIELD back-side";
                        turnWaitTimer = 0f;
                        turnStep = 1; turnForwardTime = 0f; turnBackTime = 0f;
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
                ruleName = "Reverse x=" + xNorm.ToString("F1") + " phi=" + phi.ToString("F1");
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

            if (Phase == ParkingPhase.Turn) Status = "Разворот";
            else if (Phase == ParkingPhase.ReverseIn) Status = "Заезд задним ходом";
            else Status = "Pure Pursuit (wp " + waypointIndex + "/" + waypoints.Count + ") " + PathInfo;
        }
    }
}