using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    [System.Serializable]
    public class RectData
    {
        public float x; public float y; public float width; public float height;
        public Rect ToRect() => new Rect(x, y, width, height);
    }
    [System.Serializable]
    public class PointData
    {
        public float x; public float y;
        public Vector2 ToVector() => new Vector2(x, y);
    }
    [System.Serializable]
    public class CarStartData
    {
        public float x; public float y; public float heading; public float length; public float width; public float minRadius;
    }
    [System.Serializable]
    public class MapData
    {
        public string name = "Custom";
        public float worldWidth = 30f; public float worldHeight = 18f;
        public RectData garage = new RectData { x = 20f, y = 7f, width = 4f, height = 3f };
        public PointData preGaragePoint = null;
        public CarStartData playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
        public List<RectData> walls = new List<RectData>();

        public void Validate()
        {
            if (walls == null) walls = new List<RectData>();
            if (garage.width < 3.5f || garage.height < 2.8f)
                throw new System.Exception("Garage too small.");
            if (playerStart == null || playerStart.length < 1f || playerStart.width < 0.5f)
                throw new System.Exception("Bad car size.");
            foreach (RectData w in walls)
                if (w.width <= 0f || w.height <= 0f)
                    throw new System.Exception("Bad wall size.");
        }
        public void AddGarageWalls()
        {
            float t = 0.3f; float m = 0.5f;
            walls.Add(new RectData { x = garage.x - m, y = garage.y + garage.height - t / 2f, width = garage.width + m * 2f, height = t });
            walls.Add(new RectData { x = garage.x - m, y = garage.y - t / 2f, width = garage.width + m * 2f, height = t });
            walls.Add(new RectData { x = garage.x + garage.width + t / 2f, y = garage.y - m, width = t, height = garage.height + m * 2f });
        }
        public void AddBorderWalls()
        {
            float t = 0.4f;
            walls.Add(new RectData { x = 0f, y = 0f, width = worldWidth, height = t });
            walls.Add(new RectData { x = 0f, y = worldHeight - t, width = worldWidth, height = t });
            walls.Add(new RectData { x = 0f, y = 0f, width = t, height = worldHeight });
            walls.Add(new RectData { x = worldWidth - t, y = 0f, width = t, height = worldHeight });
        }
        public static MapData Open()
        {
            MapData m = new MapData(); m.name = "Open"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 22f, y = 7f, width = 4f, height = 3f };
            m.playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 18f, y = 8.5f };
            return m;
        }
        public static MapData Corridor()
        {
            MapData m = new MapData(); m.name = "Corridor"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 23f, y = 7f, width = 4f, height = 3f };
            m.walls.Add(new RectData { x = 10f, y = 0f, width = 0.8f, height = 7f });
            m.walls.Add(new RectData { x = 10f, y = 11f, width = 0.8f, height = 7f });
            m.playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 19f, y = 8.5f };
            return m;
        }
        public static MapData Parallel()
        {
            MapData m = new MapData(); m.name = "Parallel"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 20f, y = 7f, width = 4.5f, height = 2.5f };
            m.walls.Add(new RectData { x = 15f, y = 6.5f, width = 5f, height = 0.5f });
            m.walls.Add(new RectData { x = 24.5f, y = 6.5f, width = 5f, height = 0.5f });
            m.walls.Add(new RectData { x = 15f, y = 10f, width = 5f, height = 0.5f });
            m.walls.Add(new RectData { x = 24.5f, y = 10f, width = 5f, height = 0.5f });
            m.playerStart = new CarStartData { x = 5f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 17f, y = 8.5f };
            return m;
        }
        public static MapData Perpendicular()
        {
            MapData m = new MapData(); m.name = "Perp"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 22f, y = 6f, width = 3f, height = 5f };
            m.walls.Add(new RectData { x = 21.5f, y = 5.5f, width = 0.5f, height = 0.5f });
            m.walls.Add(new RectData { x = 21.5f, y = 11f, width = 0.5f, height = 0.5f });
            m.walls.Add(new RectData { x = 25f, y = 5.5f, width = 0.5f, height = 6f });
            m.playerStart = new CarStartData { x = 5f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 18f, y = 8.5f };
            return m;
        }
        public static MapData Narrow()
        {
            MapData m = new MapData(); m.name = "Narrow"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 24f, y = 7.5f, width = 4f, height = 3f };
            // Извилистый узкий проезд (ширина ~3м)
            m.walls.Add(new RectData { x = 8f, y = 0f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 8f, y = 12f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 12f, y = 0f, width = 0.8f, height = 9f });
            m.walls.Add(new RectData { x = 12f, y = 15f, width = 0.8f, height = 3f });
            m.walls.Add(new RectData { x = 16f, y = 3f, width = 0.8f, height = 15f });
            m.walls.Add(new RectData { x = 20f, y = 0f, width = 0.8f, height = 12f });
            m.walls.Add(new RectData { x = 20f, y = 15f, width = 0.8f, height = 3f });
            m.playerStart = new CarStartData { x = 4f, y = 9f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 21f, y = 9f };
            return m;
        }
        public static MapData RandomMap(int seed = 42)
        {
            UnityEngine.Random.InitState(seed);
            MapData m = new MapData(); m.name = "Random"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 20f + UnityEngine.Random.Range(0f, 5f), y = 6f + UnityEngine.Random.Range(0f, 3f), width = 4f, height = 3f };
            int wallCount = UnityEngine.Random.Range(3, 8);
            for (int i = 0; i < wallCount; i++)
                m.walls.Add(new RectData { x = UnityEngine.Random.Range(5f, 18f), y = UnityEngine.Random.Range(2f, 14f), width = 0.5f + UnityEngine.Random.Range(0f, 1f), height = 0.5f + UnityEngine.Random.Range(0f, 2f) });
            m.playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = m.garage.x - 3f - UnityEngine.Random.Range(0f, 2f), y = m.garage.y + m.garage.height * 0.5f };
            return m;
        }
        public static MapData Maze()
        {
            MapData m = new MapData(); m.name = "Maze"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 25f, y = 7.5f, width = 4f, height = 3f };
            // Настоящий лабиринт: горизонтальные и вертикальные стены
            m.walls.Add(new RectData { x = 6f, y = 0f, width = 0.8f, height = 10f });
            m.walls.Add(new RectData { x = 6f, y = 14f, width = 0.8f, height = 4f });
            m.walls.Add(new RectData { x = 10f, y = 4f, width = 0.8f, height = 14f });
            m.walls.Add(new RectData { x = 14f, y = 0f, width = 0.8f, height = 8f });
            m.walls.Add(new RectData { x = 14f, y = 12f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 18f, y = 2f, width = 0.8f, height = 16f });
            m.walls.Add(new RectData { x = 22f, y = 0f, width = 0.8f, height = 10f });
            m.walls.Add(new RectData { x = 22f, y = 14f, width = 0.8f, height = 4f });
            // Горизонтальные перемычки
            m.walls.Add(new RectData { x = 6f, y = 10f, width = 4f, height = 0.8f });
            m.walls.Add(new RectData { x = 14f, y = 8f, width = 4f, height = 0.8f });
            m.walls.Add(new RectData { x = 18f, y = 2f, width = 4f, height = 0.8f });
            m.walls.Add(new RectData { x = 22f, y = 10f, width = 3f, height = 0.8f });
            m.playerStart = new CarStartData { x = 3f, y = 9f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 22f, y = 9f };
            return m;
        }
        public static MapData Snake()
        {
            MapData m = new MapData(); m.name = "Snake"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 25f, y = 7.5f, width = 4f, height = 3f };
            // Змейка: чередующиеся выступы сверху/снизу, ширина коридора ~4м
            m.walls.Add(new RectData { x = 7f, y = 12f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 11f, y = 0f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 15f, y = 12f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 19f, y = 0f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 23f, y = 12f, width = 0.8f, height = 6f });
            m.playerStart = new CarStartData { x = 3f, y = 9f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 22f, y = 9f };
            return m;
        }
        public static MapData Rooms()
        {
            MapData m = new MapData(); m.name = "Rooms"; m.worldWidth = 30f; m.worldHeight = 18f;
            m.garage = new RectData { x = 25f, y = 7.5f, width = 4f, height = 3f };
            // Комната 1: вход слева (проём), выход справа (проём)
            m.walls.Add(new RectData { x = 8f, y = 0f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 8f, y = 12f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 8f, y = 6f, width = 0.8f, height = 6f });
            // правая стена комнаты 1 с проёмом по центру (дверь в комнату 2)
            m.walls.Add(new RectData { x = 13f, y = 0f, width = 0.8f, height = 7f });
            m.walls.Add(new RectData { x = 13f, y = 11f, width = 0.8f, height = 7f });
            // Комната 2: вход слева (тот же проём), выход справа (проём к гаражу)
            m.walls.Add(new RectData { x = 18f, y = 0f, width = 0.8f, height = 7f });
            m.walls.Add(new RectData { x = 18f, y = 11f, width = 0.8f, height = 7f });
            m.walls.Add(new RectData { x = 23f, y = 0f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 23f, y = 12f, width = 0.8f, height = 6f });
            m.playerStart = new CarStartData { x = 4f, y = 9f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 2.5f };
            m.preGaragePoint = new PointData { x = 22f, y = 9f };
            return m;
        }
    }
}