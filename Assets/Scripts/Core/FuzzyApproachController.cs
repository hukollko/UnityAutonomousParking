using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public static class FuzzyApproachController
    {
        static float F_Close(float x) => FuzzyEngine.Trap(x, -0.1f, 0f, 0.12f, 0.22f);
        static float F_Medium(float x) => FuzzyEngine.Trap(x, 0.12f, 0.25f, 0.50f, 0.75f);
        static float F_Far(float x) => FuzzyEngine.Trap(x, 0.55f, 0.85f, 1.35f, 1.80f);
        static float F_VeryFar(float x) => FuzzyEngine.Trap(x, 1.50f, 2.10f, 4.00f, 5.00f);

        static float A_Left(float a) => FuzzyEngine.Trap(a, -90f, -35f, -12f, -2f);
        static float A_Straight(float a) => FuzzyEngine.Trap(a, -8f, -2f, 2f, 8f);
        static float A_Right(float a) => FuzzyEngine.Trap(a, 2f, 12f, 35f, 90f);

        static float D_Near(float d) => FuzzyEngine.Trap(d, -0.1f, 0f, 0.2f, 0.4f);
        static float D_Medium(float d) => FuzzyEngine.Trap(d, 0.3f, 0.5f, 1.0f, 1.5f);
        static float D_Far(float d) => FuzzyEngine.Trap(d, 1.2f, 2.0f, 3.5f, 5.0f);

        static float V_Stop(float v) => FuzzyEngine.Trap(v, -0.1f, 0f, 0f, 0.1f);
        static float V_Slow(float v) => FuzzyEngine.Trap(v, 0.2f, 0.35f, 0.50f, 0.65f);
        static float V_Fast(float v) => FuzzyEngine.Trap(v, 0.60f, 0.75f, 0.90f, 1.0f);

        static float S_Left(float s) => FuzzyEngine.Trap(s, -1.0f, -0.7f, -0.4f, -0.1f);
        static float S_Straight(float s) => FuzzyEngine.Trap(s, -0.2f, 0f, 0f, 0.2f);
        static float S_Right(float s) => FuzzyEngine.Trap(s, 0.1f, 0.4f, 0.7f, 1.0f);

        private static readonly List<(string fTerm, string aTerm, string dTerm, string vOut, string sOut)> Rules = new List<(string, string, string, string, string)>
        {
            ("F_VeryFar", "A_Straight", "D_Far", "V_Fast", "S_Straight"),
            ("F_VeryFar", "A_Left", "D_Far", "V_Slow", "S_Left"),
            ("F_VeryFar", "A_Right", "D_Far", "V_Slow", "S_Right"),
            ("F_Far", "A_Straight", "D_Medium", "V_Slow", "S_Straight"),
            ("F_Far", "A_Left", "D_Medium", "V_Slow", "S_Left"),
            ("F_Far", "A_Right", "D_Medium", "V_Slow", "S_Right"),
            ("F_Medium", "A_Straight", "D_Near", "V_Stop", "S_Straight"),
            ("F_Close", "A_Straight", "D_Near", "V_Stop", "S_Straight"),
        };

        public static FuzzyResult Infer(float frontDist, float targetAngle, float distToPoint)
        {
            var result = new FuzzyResult();

            float fNorm = Mathf.Clamp(frontDist, 0f, 5f);
            float aNorm = Mathf.Clamp(targetAngle, -90f, 90f);
            float dNorm = Mathf.Clamp(distToPoint, 0f, 5f);

            var fValues = new Dictionary<string, float> {
                { "F_Close", F_Close(fNorm) },
                { "F_Medium", F_Medium(fNorm) },
                { "F_Far", F_Far(fNorm) },
                { "F_VeryFar", F_VeryFar(fNorm) }
            };

            var aValues = new Dictionary<string, float> {
                { "A_Left", A_Left(aNorm) },
                { "A_Straight", A_Straight(aNorm) },
                { "A_Right", A_Right(aNorm) }
            };

            var dValues = new Dictionary<string, float> {
                { "D_Near", D_Near(dNorm) },
                { "D_Medium", D_Medium(dNorm) },
                { "D_Far", D_Far(dNorm) }
            };

            var activeRules = new List<(float strength, string vOut, string sOut)>();

            foreach (var rule in Rules)
            {
                float fMu = fValues.ContainsKey(rule.fTerm) ? fValues[rule.fTerm] : 0f;
                float aMu = aValues.ContainsKey(rule.aTerm) ? aValues[rule.aTerm] : 0f;
                float dMu = dValues.ContainsKey(rule.dTerm) ? dValues[rule.dTerm] : 0f;

                float strength = Mathf.Min(fMu, Mathf.Min(aMu, dMu));

                if (strength > 0.01f)
                {
                    activeRules.Add((strength, rule.vOut, rule.sOut));
                }
            }

            float speedNum = 0f, speedDen = 0f;
            float steerNum = 0f, steerDen = 0f;

            const int steps = 100;

            for (int i = 0; i <= steps; i++)
            {
                float v = -1f + 2f * i / steps;
                float s = -1f + 2f * i / steps;

                float speedAgg = 0f;
                float steerAgg = 0f;

                foreach (var (strength, vOut, sOut) in activeRules)
                {
                    float speedMu = 0f;
                    if (vOut == "V_Stop") speedMu = V_Stop(v);
                    else if (vOut == "V_Slow") speedMu = V_Slow(v);
                    else if (vOut == "V_Fast") speedMu = V_Fast(v);

                    float steerMu = 0f;
                    if (sOut == "S_Left") steerMu = S_Left(s);
                    else if (sOut == "S_Straight") steerMu = S_Straight(s);
                    else if (sOut == "S_Right") steerMu = S_Right(s);

                    float speedClipped = Mathf.Min(strength, speedMu);
                    float steerClipped = Mathf.Min(strength, steerMu);

                    if (speedClipped > speedAgg) speedAgg = speedClipped;
                    if (steerClipped > steerAgg) steerAgg = steerClipped;
                }

                speedNum += v * speedAgg;
                speedDen += speedAgg;
                steerNum += s * steerAgg;
                steerDen += steerAgg;
            }

            result.Speed = speedDen > 0.001f ? speedNum / speedDen : 0f;
            result.Steering = steerDen > 0.001f ? steerNum / steerDen : 0f;
            result.DominantRule = "Approach fuzzy: F=" + fNorm.ToString("F2") + ", A=" + aNorm.ToString("F1") + ", D=" + dNorm.ToString("F2");

            return result;
        }
    }
}