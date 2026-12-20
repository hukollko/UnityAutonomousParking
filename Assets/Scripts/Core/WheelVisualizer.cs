using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public sealed class WheelVisualizer
    {
        public GameObject[] Wheels = new GameObject[4];
        public LineRenderer[] WheelTrails = new LineRenderer[4];
        private readonly List<Vector2>[] trailPoints = new List<Vector2>[4];
        private readonly Color[] trailColors = {
            new Color(1.0f, 0.1f, 0.1f, 0.95f),   // FL - ЯРКИЙ КРАСНЫЙ
            new Color(0.1f, 0.4f, 1.0f, 0.95f),   // FR - СИНИЙ
            new Color(0.1f, 0.9f, 0.2f, 0.95f),   // RL - ЯРКИЙ ЗЕЛЁНЫЙ
            new Color(1.0f, 0.75f, 0.0f, 0.95f)   // RR - ОРАНЖЕВЫЙ/ЖЁЛТЫЙ
        };

        public WheelVisualizer()
        {
            for (int i = 0; i < 4; i++) trailPoints[i] = new List<Vector2>();
        }

        public void CreateWheels()
        {
            for (int i = 0; i < 4; i++)
            {
                Wheels[i] = new GameObject("Wheel_" + i);
                SpriteRenderer sr = Wheels[i].AddComponent<SpriteRenderer>();
                sr.sprite = CreateTireSprite();
                sr.color = new Color(0.12f, 0.12f, 0.14f, 1f);
                sr.sortingOrder = 6;

                // маленький хаб-маркер направления (ребёнок колеса, масштаб=1 -> без искажений)
                GameObject hub = new GameObject("Hub_" + i);
                hub.transform.SetParent(Wheels[i].transform, false);
                hub.transform.localPosition = new Vector3(0.12f, 0f, 0.01f);
                hub.transform.localScale = new Vector3(0.16f, 0.16f, 1f);
                SpriteRenderer hubSr = hub.AddComponent<SpriteRenderer>();
                hubSr.sprite = CreateDotSprite();
                hubSr.color = (i < 2) ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0.7f, 0.7f, 0.7f, 1f);
                hubSr.sortingOrder = 7;

                GameObject trailObj = new GameObject("WheelTrail_" + i);
                WheelTrails[i] = trailObj.AddComponent<LineRenderer>();
                WheelTrails[i].positionCount = 0;
                WheelTrails[i].startWidth = 0.03f;
                WheelTrails[i].endWidth = 0.03f;
                WheelTrails[i].material = new Material(Shader.Find("Sprites/Default"));
                WheelTrails[i].startColor = trailColors[i];
                WheelTrails[i].endColor = trailColors[i];
                WheelTrails[i].sortingOrder = 1;
                WheelTrails[i].useWorldSpace = true;
            }
        }

        public void UpdateWheels(VehicleState car, float normalizedSteer)
        {
            float halfL = car.Length * 0.34f;
            float halfW = car.Width * 0.46f;
            Vector2 fwd = car.Forward;
            Vector2 side = new Vector2(-fwd.y, fwd.x);
            Vector2 c = car.Center;

            Vector2[] off = {
                fwd * halfL + side * halfW,
                fwd * halfL - side * halfW,
                -fwd * halfL + side * halfW,
                -fwd * halfL - side * halfW
            };

            float baseRot = car.Heading * Mathf.Rad2Deg;
            float steerDeg = normalizedSteer * 34f;

            for (int i = 0; i < 4; i++)
            {
                if (Wheels[i] == null) continue;
                Vector2 wp = c + off[i];
                Wheels[i].transform.position = new Vector3(wp.x, wp.y, -0.1f);
                float rot = baseRot + (i < 2 ? steerDeg : 0f);
                Wheels[i].transform.rotation = Quaternion.Euler(0, 0, rot);

                trailPoints[i].Add(wp);
                if (trailPoints[i].Count > 600) trailPoints[i].RemoveRange(0, trailPoints[i].Count - 600);
                WheelTrails[i].positionCount = trailPoints[i].Count;
                for (int j = 0; j < trailPoints[i].Count; j++)
                    WheelTrails[i].SetPosition(j, new Vector3(trailPoints[i][j].x, trailPoints[i][j].y, -0.18f));
            }
        }

        public void ClearTrails()
        {
            for (int i = 0; i < 4; i++)
            {
                trailPoints[i].Clear();
                if (WheelTrails[i] != null) WheelTrails[i].positionCount = 0;
            }
        }

        public void Destroy()
        {
            for (int i = 0; i < 4; i++)
            {
                if (Wheels[i] != null) Object.Destroy(Wheels[i]);
                if (WheelTrails[i] != null) Object.Destroy(WheelTrails[i].gameObject);
            }
        }

        private Sprite CreateTireSprite()
        {
            int w = 32, h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float rx = (x - (w - 1) / 2f) / (w / 2f);
                    float ry = (y - (h - 1) / 2f) / (h / 2f);
                    float d = Mathf.Sqrt(rx * rx + ry * ry);
                    if (d <= 1f)
                    {
                        if (d > 0.7f) tex.SetPixel(x, y, new Color(0.1f, 0.1f, 0.12f, 1f));
                        else tex.SetPixel(x, y, new Color(0.22f, 0.22f, 0.25f, 1f));
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply();
            // 32px / 64 ppu = 0.5 м длина, 16px / 64 = 0.25 м ширина
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
        }

        private Sprite CreateDotSprite()
        {
            int s = 16;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - (s - 1) / 2f) / (s / 2f);
                    float dy = (y - (s - 1) / 2f) / (s / 2f);
                    if (Mathf.Sqrt(dx * dx + dy * dy) <= 1f) tex.SetPixel(x, y, Color.white);
                    else tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 64f);
        }
    }
}
