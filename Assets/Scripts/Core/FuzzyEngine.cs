using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public enum ParkingPhase
    {
        Approach,
        ReverseIn,
        Done,
        Turn
    }

    public sealed class FuzzyInput
    {
        public float Front, Rear, Left, Right;
        public float TargetAngle;
        public float ReverseError;
        public float TargetDistance;
        public ParkingPhase Phase;
    }

    public sealed class FuzzyResult
    {
        public float Speed, Steering;
        public string DominantRule;
        public List<string> ActiveRules = new List<string>();
    }

    public static class FuzzyEngine
    {
        public static float Trap(float x, float a, float b, float c, float d)
        {
            if (x <= a || x >= d) return 0f;
            if (x >= b && x <= c) return 1f;
            if (x < b) return (x - a) / (b - a);
            return (d - x) / (d - c);
        }

        public static float Tri(float x, float a, float b, float c) => Trap(x, a, b, b, c);

        // --- Функции принадлежности из garage.py ---
        static float X_LE(float x) => Trap(x, -1f, 0f, 10f, 35f);
        static float X_LC(float x) => Tri(x, 30f, 40f, 50f);
        static float X_CE(float x) => Tri(x, 45f, 50f, 55f);
        static float X_RC(float x) => Tri(x, 50f, 60f, 70f);
        static float X_RI(float x) => Trap(x, 65f, 90f, 100f, 101f);

        static float PHI_RB(float p) => Tri(p, -100f, -45f, 10f);
        static float PHI_RU(float p) => Tri(p, -10f, 25f, 60f);
        static float PHI_RV(float p) => Tri(p, 50f, 70f, 90f);
        static float PHI_VE(float p) => Tri(p, 80f, 90f, 100f);
        static float PHI_LV(float p) => Tri(p, 90f, 110f, 130f);
        static float PHI_LU(float p) => Tri(p, 120f, 155f, 190f);
        static float PHI_LB(float p) => Tri(p, 170f, 225f, 280f);

        static float TH_NB(float t) => Tri(t, -35f, -30f, -15f);
        static float TH_NM(float t) => Tri(t, -25f, -15f, -5f);
        static float TH_NS(float t) => Tri(t, -12f, -6f, 0f);
        static float TH_ZE(float t) => Tri(t, -5f, 0f, 5f);
        static float TH_PS(float t) => Tri(t, 0f, 6f, 12f);
        static float TH_PM(float t) => Tri(t, 5f, 15f, 25f);
        static float TH_PB(float t) => Tri(t, 15f, 30f, 35f);

        // 35 правил: (phi_term, x_term) -> theta_term
        private static readonly Dictionary<(string, string), string> RulesTable = new()
        {
            { ("RB", "LE"), "PS" }, { ("RB", "LC"), "PM" }, { ("RB", "CE"), "PM" }, { ("RB", "RC"), "PB" }, { ("RB", "RI"), "PB" },
            { ("RU", "LE"), "NS" }, { ("RU", "LC"), "PS" }, { ("RU", "CE"), "PM" }, { ("RU", "RC"), "PB" }, { ("RU", "RI"), "PB" },
            { ("RV", "LE"), "NM" }, { ("RV", "LC"), "NS" }, { ("RV", "CE"), "PS" }, { ("RV", "RC"), "PM" }, { ("RV", "RI"), "PB" },
            { ("VE", "LE"), "NM" }, { ("VE", "LC"), "NM" }, { ("VE", "CE"), "ZE" }, { ("VE", "RC"), "PM" }, { ("VE", "RI"), "PM" },
            { ("LV", "LE"), "NB" }, { ("LV", "LC"), "NM" }, { ("LV", "CE"), "NS" }, { ("LV", "RC"), "PS" }, { ("LV", "RI"), "PM" },
            { ("LU", "LE"), "NB" }, { ("LU", "LC"), "NB" }, { ("LU", "CE"), "NM" }, { ("LU", "RC"), "NS" }, { ("LU", "RI"), "PS" },
            { ("LB", "LE"), "NB" }, { ("LB", "LC"), "NB" }, { ("LB", "CE"), "NM" }, { ("LB", "RC"), "NM" }, { ("LB", "RI"), "NS" },
        };

        private static float ThetaTerm(string term, float t)
        {
            return term switch
            {
                "NB" => TH_NB(t),
                "NM" => TH_NM(t),
                "NS" => TH_NS(t),
                "ZE" => TH_ZE(t),
                "PS" => TH_PS(t),
                "PM" => TH_PM(t),
                "PB" => TH_PB(t),
                _ => 0f
            };
        }

        // Нечёткий вывод для заднего хода: x в 0..100, phi в градусах
        public static float InferReverseSteering(float x, float phi)
        {
            float xc = Mathf.Clamp(x, 0f, 100f);
            var muX = new Dictionary<string, float>
            {
                { "LE", X_LE(xc) }, { "LC", X_LC(xc) }, { "CE", X_CE(xc) }, { "RC", X_RC(xc) }, { "RI", X_RI(xc) }
            };
            var muPhi = new Dictionary<string, float>
            {
                { "RB", PHI_RB(phi) }, { "RU", PHI_RU(phi) }, { "RV", PHI_RV(phi) },
                { "VE", PHI_VE(phi) }, { "LV", PHI_LV(phi) }, { "LU", PHI_LU(phi) }, { "LB", PHI_LB(phi) }
            };

            var active = new List<(float strength, string outTerm)>();
            foreach (var kv in RulesTable)
            {
                float s = Mathf.Min(muPhi[kv.Key.Item1], muX[kv.Key.Item2]);
                if (s > 0f) active.Add((s, kv.Value));
            }

            if (active.Count == 0) return 0f;

            float num = 0f, den = 0f;
            const int steps = 120;
            for (int i = 0; i <= steps; i++)
            {
                float t = -30f + 60f * i / steps;
                float agg = 0f;
                foreach (var (strength, outTerm) in active)
                {
                    float clipped = Mathf.Min(strength, ThetaTerm(outTerm, t));
                    if (clipped > agg) agg = clipped;
                }
                num += t * agg;
                den += agg;
            }
            return den > 0f ? num / den : 0f;
        }

        public static FuzzyResult Infer(FuzzyInput i)
        {
            var res = new FuzzyResult();

            if (i.Phase == ParkingPhase.Done)
            {
                res.Speed = 0f;
                res.Steering = 0f;
                res.DominantRule = "Done";
                return res;
            }

            if (i.Phase == ParkingPhase.ReverseIn)
            {
                float theta = InferReverseSteering(i.TargetDistance, i.ReverseError);
                res.Speed = -0.5f;
                res.Steering = Mathf.Clamp(theta / 30f, -1f, 1f);
                res.DominantRule = $"Reverse fuzzy: x={i.TargetDistance:F1}, phi={i.ReverseError:F1}, theta={theta:F1}";
                res.ActiveRules.Add(res.DominantRule);
                return res;
            }

            // Простой подъезд вперёд к точке перед гаражом
            float speed = 0.5f;
            float steer = Mathf.Clamp(i.TargetAngle / 35f, -1f, 1f);

            if (i.Front < 0.35f) { speed = 0f; steer = i.Left > i.Right ? 0.7f : -0.7f; res.DominantRule = "A: obstacle front"; }
            else if (i.TargetDistance < 0.35f) { speed = 0f; res.DominantRule = "A: reached pre-garage"; }
            else res.DominantRule = "A: driving forward to pre-garage";

            res.Speed = speed;
            res.Steering = steer;
            res.ActiveRules.Add(res.DominantRule);
            return res;
        }
    }
}