using System.Collections.Generic;
using UnityEngine;

namespace AutonomousParking
{
    public static class MapExtensions
    {
        public static MapData ParallelParking()
        {
            MapData m = new MapData();
            m.name = "Параллельная парковка";
            m.worldWidth = 30f;
            m.worldHeight = 18f;
            m.garage = new RectData { x = 20f, y = 7f, width = 4.5f, height = 2.5f };
            
            m.walls.Add(new RectData { x = 15f, y = 6.5f, width = 5f, height = 0.5f });
            m.walls.Add(new RectData { x = 24.5f, y = 6.5f, width = 5f, height = 0.5f });
            m.walls.Add(new RectData { x = 15f, y = 10f, width = 5f, height = 0.5f });
            m.walls.Add(new RectData { x = 24.5f, y = 10f, width = 5f, height = 0.5f });
            
            m.playerStart = new CarStartData { x = 5f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 3.6f };
            m.preGaragePoint = new PointData { x = 17f, y = 8.5f };
            
            return m;
        }

        public static MapData PerpendicularParking()
        {
            MapData m = new MapData();
            m.name = "Перпендикулярная парковка";
            m.worldWidth = 30f;
            m.worldHeight = 18f;
            m.garage = new RectData { x = 22f, y = 6f, width = 3f, height = 5f };
            
            m.walls.Add(new RectData { x = 21.5f, y = 5.5f, width = 0.5f, height = 0.5f });
            m.walls.Add(new RectData { x = 21.5f, y = 11f, width = 0.5f, height = 0.5f });
            m.walls.Add(new RectData { x = 25f, y = 5.5f, width = 0.5f, height = 6f });
            
            m.playerStart = new CarStartData { x = 5f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 3.6f };
            m.preGaragePoint = new PointData { x = 18f, y = 8.5f };
            
            return m;
        }

        public static MapData NarrowCorridor()
        {
            MapData m = new MapData();
            m.name = "Узкий проезд";
            m.worldWidth = 30f;
            m.worldHeight = 18f;
            m.garage = new RectData { x = 23f, y = 7f, width = 4f, height = 3f };
            
            m.walls.Add(new RectData { x = 10f, y = 0f, width = 0.8f, height = 7f });
            m.walls.Add(new RectData { x = 10f, y = 11f, width = 0.8f, height = 7f });
            m.walls.Add(new RectData { x = 15f, y = 5f, width = 0.8f, height = 3f });
            m.walls.Add(new RectData { x = 15f, y = 10f, width = 0.8f, height = 3f });
            m.walls.Add(new RectData { x = 22.5f, y = 6.5f, width = 0.5f, height = 0.5f });
            m.walls.Add(new RectData { x = 22.5f, y = 10.5f, width = 0.5f, height = 0.5f });
            m.walls.Add(new RectData { x = 27f, y = 6.5f, width = 0.5f, height = 4f });
            
            m.playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 3.6f };
            m.preGaragePoint = new PointData { x = 19f, y = 8.5f };
            
            return m;
        }

        public static MapData RandomMap(int seed = 42)
        {
            UnityEngine.Random.InitState(seed);
            MapData m = new MapData();
            m.name = "Случайная карта";
            m.worldWidth = 30f;
            m.worldHeight = 18f;
            m.garage = new RectData { 
                x = 20f + UnityEngine.Random.Range(0f, 5f), 
                y = 6f + UnityEngine.Random.Range(0f, 3f), 
                width = 4f + UnityEngine.Random.Range(0f, 2f), 
                height = 3f + UnityEngine.Random.Range(0f, 2f) 
            };
            
            int wallCount = UnityEngine.Random.Range(3, 8);
            for (int i = 0; i < wallCount; i++)
            {
                m.walls.Add(new RectData {
                    x = UnityEngine.Random.Range(5f, 20f),
                    y = UnityEngine.Random.Range(2f, 14f),
                    width = 0.5f + UnityEngine.Random.Range(0f, 1f),
                    height = 0.5f + UnityEngine.Random.Range(0f, 2f)
                });
            }
            
            m.playerStart = new CarStartData { x = 4f, y = 8.5f, heading = 0f, length = 2.2f, width = 1.15f, minRadius = 3.6f };
            m.preGaragePoint = new PointData { 
                x = m.garage.x - 3f - UnityEngine.Random.Range(0f, 2f), 
                y = m.garage.y + m.garage.height * 0.5f 
            };
            
            return m;
        }
    }
}