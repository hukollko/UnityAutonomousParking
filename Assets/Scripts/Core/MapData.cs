using System;
using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    [Serializable]
    public class RectData
    {
        public float x, y, width, height;
        public Rect ToRect() { return new Rect(x, y, width, height); }
    }

    [Serializable]
    public class PointData
    {
        public float x, y;
        public Vector2 ToVector() { return new Vector2(x, y); }
    }

    [Serializable]
    public class CarStartData
    {
        public float x = 5f, y = 8f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 3.6f;
    }

    [Serializable]
    public class MapData
    {
        public string name = "Открытая площадка";
        public float worldWidth = 30f, worldHeight = 18f;
        public RectData garage = new RectData { x = 23f, y = 6.5f, width = 5f, height = 4f };
        public List<RectData> walls = new List<RectData>();
        public CarStartData playerStart = new CarStartData();
        public PointData preGaragePoint = null;

        public static MapData Open()
        {
            MapData m = new MapData();
            m.name = "Открытая площадка";
            m.walls.Add(new RectData { x = 22.4f, y = 6.0f, width = 0.6f, height = 0.5f });
            m.walls.Add(new RectData { x = 22.4f, y = 10.5f, width = 0.6f, height = 0.5f });
            m.walls.Add(new RectData { x = 28f, y = 6f, width = 0.6f, height = 5f });
            m.playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f };

            m.preGaragePoint = new PointData
            {
                x = m.garage.x - 3.5f,
                y = m.garage.y + m.garage.height * 0.5f
            };
            return m;
        }

        public static MapData Corridor()
        {
            MapData m = Open();
            m.name = "Коридор";
            m.garage = new RectData { x = 23f, y = 6.5f, width = 5f, height = 4f };
            m.walls.Clear();
            m.walls.Add(new RectData { x = 9f, y = 0f, width = 0.8f, height = 6.4f });
            m.walls.Add(new RectData { x = 9f, y = 11.6f, width = 0.8f, height = 6.4f });
            m.walls.Add(new RectData { x = 22.4f, y = 6f, width = 0.6f, height = 0.5f });
            m.walls.Add(new RectData { x = 22.4f, y = 10.5f, width = 0.6f, height = 0.5f });
            m.walls.Add(new RectData { x = 28f, y = 6f, width = 0.6f, height = 5f });
            m.playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f };

            m.preGaragePoint = new PointData
            {
                x = m.garage.x - 3.5f,
                y = m.garage.y + m.garage.height * 0.5f
            };
            return m;
        }

        public static MapData Snake()
        {
            MapData m = new MapData();
            m.name = "Змейка";
            m.garage = new RectData { x = 23f, y = 6.5f, width = 5f, height = 4f };
            m.walls.Clear();
            m.walls.Add(new RectData { x = 7f, y = 12f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 11f, y = 0f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 15f, y = 12f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 19f, y = 0f, width = 0.8f, height = 6f });
            m.walls.Add(new RectData { x = 22.4f, y = 6f, width = 0.6f, height = 0.5f });
            m.walls.Add(new RectData { x = 22.4f, y = 10.5f, width = 0.6f, height = 0.5f });
            m.walls.Add(new RectData { x = 28f, y = 6f, width = 0.6f, height = 5f });
            m.playerStart = new CarStartData { x = 4f, y = 9f, heading = 0f };
            m.preGaragePoint = new PointData { x = 19.5f, y = 8.5f };
            return m;
        }
        public void Validate()
        {
            if (walls == null) walls = new List<RectData>();
            if (garage == null || garage.width < 3.5f || garage.height < 2.8f)
                throw new Exception("Размер гаража должен быть не менее 3.5 x 2.8.");
            if (playerStart == null || playerStart.length < 1f || playerStart.width < 0.5f)
                throw new Exception("Некорректные размеры автомобиля.");
            foreach (RectData w in walls)
                if (w.width <= 0f || w.height <= 0f)
                    throw new Exception("Размер препятствия должен быть положительным.");
        }
    }
}