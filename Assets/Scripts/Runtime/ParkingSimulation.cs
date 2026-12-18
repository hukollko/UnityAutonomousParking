using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AutonomousParking
{
    public sealed class ParkingSimulation : MonoBehaviour
    {
        [Header("Simulation")]
        [SerializeField] private float fixedStep = 0.025f;
        [SerializeField] private bool showSensors = true;
        [SerializeField] private bool showTrail = true;

        private MapData map;
        private VehicleState player;
        private ParkingController controller;
        private readonly List<MovingObstacle> obstacles = new List<MovingObstacle>();
        private readonly List<SpriteRenderer> obstacleViews = new List<SpriteRenderer>();
        private readonly List<LineRenderer> sensorLines = new List<LineRenderer>();
        private readonly List<GameObject> wallViews = new List<GameObject>();
        private readonly List<GameObject> dynamicViews = new List<GameObject>();

        private GameObject playerView, garageView, trailObject, preGarageMarker;
        private LineRenderer trailLine;
        private Camera cam;
        private float accumulator;
        private bool paused;
        private bool placingObstacle;
        private Vector2 obstacleStart;
        private string mapPath = "custom-map.json";
        private string statusMessage = "Готово";
        private Texture2D whiteTexture;
        private Sprite whiteSprite;

        private void Start()
        {
            map = MapData.Open();
            SetupCamera();
            CreatePrimitiveSprite();
            BuildScene();
            ResetSimulation();
        }

        private void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                cam = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.orthographicSize = map.worldHeight * 0.56f;
            cam.transform.position = new Vector3(map.worldWidth * 0.5f, map.worldHeight * 0.5f, -10f);
            cam.backgroundColor = new Color(0.94f, 0.95f, 0.97f);
        }

        private void CreatePrimitiveSprite()
        {
            whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTexture.SetPixel(0, 0, Color.white);
            whiteTexture.Apply();
            whiteSprite = Sprite.Create(whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        private GameObject MakeRect(string objectName, Color color, int order)
        {
            GameObject go = new GameObject(objectName);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = whiteSprite;
            sr.color = color;
            sr.sortingOrder = order;
            return go;
        }

        private void BuildScene()
        {
            ClearViews();

            garageView = MakeRect("Garage", new Color(0.70f, 0.88f, 0.72f), 0);
            Rect g = map.garage.ToRect();
            garageView.transform.position = new Vector3(g.center.x, g.center.y, 0);
            garageView.transform.localScale = new Vector3(g.width, g.height, 1);

            foreach (RectData w in map.walls)
            {
                GameObject wall = MakeRect("Wall", new Color(0.22f, 0.25f, 0.29f), 2);
                Rect r = w.ToRect();
                wall.transform.position = new Vector3(r.center.x, r.center.y, 0);
                wall.transform.localScale = new Vector3(r.width, r.height, 1);
                wallViews.Add(wall);
            }

            playerView = MakeRect("PlayerCar", new Color(0.16f, 0.40f, 0.78f), 5);

            GameObject nose = MakeRect("PlayerNose", new Color(1f, 0.85f, 0.1f), 6);
            nose.transform.SetParent(playerView.transform, false);
            // Маркер ставим у переднего бампера: x = +0.5 - небольшой отступ
            nose.transform.localPosition = new Vector3(0.35f, 0f, 0f);
            nose.transform.localScale = new Vector3(0.25f, 0.5f, 1f);

            trailObject = new GameObject("Trail");
            trailLine = trailObject.AddComponent<LineRenderer>();
            ConfigureLine(trailLine, new Color(0.10f, 0.35f, 0.9f), 0.035f, 4);

            for (int i = 0; i < 12; i++)
            {
                GameObject ray = new GameObject("SensorRay_" + i);
                LineRenderer lr = ray.AddComponent<LineRenderer>();
                ConfigureLine(lr, new Color(0.1f, 0.55f, 0.9f, 0.38f), 0.018f, 3);
                sensorLines.Add(lr);
            }

            if (map.preGaragePoint != null)
            {
                preGarageMarker = MakeRect("PreGaragePoint", new Color(0.95f, 0.85f, 0.1f), 3);
                preGarageMarker.transform.localScale = new Vector3(0.4f, 0.4f, 1f);
                preGarageMarker.transform.position = new Vector3(map.preGaragePoint.x, map.preGaragePoint.y, -0.2f);
            }
        }

        private void ClearViews()
        {
            foreach (GameObject go in wallViews) if (go != null) Destroy(go);
            wallViews.Clear();
            foreach (GameObject go in dynamicViews) if (go != null) Destroy(go);
            dynamicViews.Clear();
            foreach (LineRenderer lr in sensorLines) if (lr != null) Destroy(lr.gameObject);
            sensorLines.Clear();
            if (playerView != null) Destroy(playerView);
            if (garageView != null) Destroy(garageView);
            if (trailObject != null) Destroy(trailObject);
            if (preGarageMarker != null) Destroy(preGarageMarker);
        }

        private void ConfigureLine(LineRenderer lr, Color color, float width, int order)
        {
            lr.positionCount = 2;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = color;
            lr.endColor = color;
            lr.sortingOrder = order;
            lr.useWorldSpace = true;
        }

        private void ResetSimulation()
        {
            map.Validate();
            CarStartData s = map.playerStart;
            player = new VehicleState(s.x, s.y, s.heading, s.length, s.width, s.minRadius, new Color(0.16f, 0.40f, 0.78f));
            controller = new ParkingController();
            controller.Reset(player, map);
            obstacles.Clear();
            foreach (GameObject go in dynamicViews) if (go != null) Destroy(go);
            dynamicViews.Clear();
            obstacleViews.Clear();
            accumulator = 0f;
            paused = false;
            placingObstacle = false;
            statusMessage = "Симуляция сброшена";
            UpdateVisuals();
        }

        private void Update()
        {
            HandleWorldInput();
            if (paused || controller == null) { UpdateVisuals(); return; }

            accumulator += Mathf.Min(Time.deltaTime, 0.1f);
            int steps = 0;
            while (accumulator >= fixedStep && steps < 8)
            {
                for (int i = obstacles.Count - 1; i >= 0; i--)
                {
                    obstacles[i].Step(fixedStep, map.worldWidth, map.worldHeight);
                    if (!obstacles[i].IsAlive)
                    {
                        // Удаляем визуальный объект
                        if (i < obstacleViews.Count && obstacleViews[i] != null)
                        {
                            if (obstacleViews[i].gameObject != null)
                                Destroy(obstacleViews[i].gameObject);
                            obstacleViews.RemoveAt(i);
                        }
                        // Удаляем из dynamicViews (по соответствию)
                        if (i < dynamicViews.Count)
                        {
                            if (dynamicViews[i] != null) Destroy(dynamicViews[i]);
                            dynamicViews.RemoveAt(i);
                        }
                        obstacles.RemoveAt(i);
                    }
                }
                controller.Step(player, map, obstacles, fixedStep);
                accumulator -= fixedStep;
                steps++;
            }
            if (steps >= 8) accumulator = 0f;
            UpdateVisuals();
        }

        private void HandleWorldInput()
        {
            if (!Input.GetMouseButtonDown(0) || cam == null) return;
            Vector3 mouse = Input.mousePosition;
            if (mouse.y > Screen.height - 150f) return;

            Vector3 w = cam.ScreenToWorldPoint(mouse);
            Vector2 point = new Vector2(w.x, w.y);

            if (!placingObstacle)
            {
                obstacleStart = point;
                placingObstacle = true;
                statusMessage = "Укажите направление движения новой машины (второй клик).";
            }
            else
            {
                Vector2 direction = point - obstacleStart;
                if (direction.magnitude > 0.25f)
                {
                    VehicleState car = new VehicleState(obstacleStart.x, obstacleStart.y,
                        Mathf.Atan2(direction.y, direction.x), 2.2f, 1.15f, 3.6f, new Color(0.82f, 0.22f, 0.18f));
                    if (!OverlapsMap(car) && !Geometry2D.IntersectsObb(car.Corners, player.Corners))
                    {
                        obstacles.Add(new MovingObstacle(car, direction, 1.8f));
                        GameObject view = MakeRect("MovingObstacle", new Color(0.82f, 0.22f, 0.18f), 6);
                        dynamicViews.Add(view);
                        obstacleViews.Add(view.GetComponent<SpriteRenderer>());
                        statusMessage = "Движущееся препятствие добавлено.";
                    }
                    else statusMessage = "Нельзя разместить машину внутри стены или автомобиля.";
                }
                placingObstacle = false;
            }
        }

        private bool OverlapsMap(VehicleState car)
        {
            foreach (RectData w in map.walls)
                if (Geometry2D.IntersectsAabbObb(w.ToRect(), car.Corners)) return true;
            return false;
        }

        private void UpdateVisuals()
        {
            if (player == null || playerView == null) return;

            SetCarTransform(playerView.transform, player);

            if (controller != null && showTrail)
            {
                trailLine.positionCount = controller.Trail.Count;
                for (int i = 0; i < controller.Trail.Count; i++)
                    trailLine.SetPosition(i, new Vector3(controller.Trail[i].x, controller.Trail[i].y, -0.1f));
            }
            else trailLine.positionCount = 0;

            SensorReadings readings = new RangeSensors().Measure(player, map, obstacles);
            float[] angles = { 0, 30, 60, 90, 120, 150, 180, -150, -120, -90, -60, -30 };
            for (int i = 0; i < sensorLines.Count; i++)
            {
                LineRenderer lr = sensorLines[i];
                lr.enabled = showSensors;
                float a = player.Heading + angles[i] * Mathf.Deg2Rad;
                Vector2 start = player.Center;
                Vector2 end = start + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * readings.Rays[i] * player.Length;
                lr.SetPosition(0, new Vector3(start.x, start.y, -0.2f));
                lr.SetPosition(1, new Vector3(end.x, end.y, -0.2f));
            }

            for (int i = 0; i < obstacles.Count && i < obstacleViews.Count; i++)
                SetCarTransform(obstacleViews[i].transform, obstacles[i].Vehicle);
        }

        private void SetCarTransform(Transform t, VehicleState car)
        {
            Vector2 center = car.Center;
            t.position = new Vector3(center.x, center.y, -0.3f);
            t.rotation = Quaternion.Euler(0, 0, car.Heading * Mathf.Rad2Deg);
            t.localScale = new Vector3(car.Length, car.Width, 1f);
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(8, 8, Screen.width - 16, 132), "АВТОНОМНАЯ ПАРКОВКА — FUZZY LOGIC");
            GUILayout.BeginArea(new Rect(18, 30, Screen.width - 36, 105));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Открытая карта", GUILayout.Width(125))) LoadMap(MapData.Open());
            if (GUILayout.Button("Коридор", GUILayout.Width(100))) LoadMap(MapData.Corridor());
            if (GUILayout.Button(paused ? "Продолжить" : "Пауза", GUILayout.Width(90))) paused = !paused;
            if (GUILayout.Button("Сброс", GUILayout.Width(80))) ResetSimulation();
            if (GUILayout.Button("Датчики", GUILayout.Width(85))) showSensors = !showSensors;
            if (GUILayout.Button("Траектория", GUILayout.Width(95))) showTrail = !showTrail;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("JSON в persistentDataPath:", GUILayout.Width(170));
            mapPath = GUILayout.TextField(mapPath, GUILayout.Width(180));
            if (GUILayout.Button("Загрузить JSON", GUILayout.Width(110))) LoadJson();
            if (GUILayout.Button("Сохранить JSON", GUILayout.Width(110))) SaveJson();
            GUILayout.Label("Файл: " + Application.persistentDataPath, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            GUILayout.Label("Состояние: " + (controller == null ? "—" : controller.Phase.ToString()) +
                " | Скорость: " + (player == null ? 0 : player.Speed).ToString("0.00") + " м/с" +
                " | Курс: " + (player == null ? 0 : (player.Heading * Mathf.Rad2Deg)).ToString("0.0") + "°" +
                " | Смен направления: " + (controller == null ? 0 : controller.DirectionChanges) +
                " | Остановок: " + (controller == null ? 0 : controller.StopCount));
            GUILayout.Label("Статус: " + statusMessage + "  " + (controller == null ? "" : controller.Status));
            GUILayout.Label("Правило: " + (controller == null ? "—" : controller.LastRule));
            GUILayout.EndArea();

            if (controller != null && controller.LastFuzzy != null)
            {
                GUI.Box(new Rect(8, Screen.height - 116, Mathf.Min(650, Screen.width - 16), 108), "Активные правила нечеткой логики");
                GUILayout.BeginArea(new Rect(18, Screen.height - 92, Mathf.Min(630, Screen.width - 36), 80));
                foreach (string rule in controller.LastFuzzy.ActiveRules) GUILayout.Label(rule);
                GUILayout.EndArea();
            }

            if (placingObstacle)
                GUI.Label(new Rect(12, Screen.height - 145, 600, 25), "Добавление препятствия: второй клик задаёт направление. Esc — отмена.");
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) placingObstacle = false;
        }

        private void LoadMap(MapData newMap)
        {
            try
            {
                newMap.Validate();
                map = newMap;
                cam.orthographicSize = map.worldHeight * 0.56f;
                cam.transform.position = new Vector3(map.worldWidth * 0.5f, map.worldHeight * 0.5f, -10f);
                BuildScene();
                ResetSimulation();
                statusMessage = "Карта загружена: " + map.name;
            }
            catch (Exception e) { statusMessage = "Ошибка карты: " + e.Message; }
        }

        private string FullMapPath => Path.Combine(Application.persistentDataPath, mapPath);

        private void SaveJson()
        {
            try { File.WriteAllText(FullMapPath, JsonUtility.ToJson(map, true)); statusMessage = "Сохранено: " + FullMapPath; }
            catch (Exception e) { statusMessage = "Ошибка сохранения: " + e.Message; }
        }

        private void LoadJson()
        {
            try
            {
                MapData loaded = JsonUtility.FromJson<MapData>(File.ReadAllText(FullMapPath));
                if (loaded == null) throw new Exception("Файл не содержит карту.");
                LoadMap(loaded);
            }
            catch (Exception e) { statusMessage = "Ошибка загрузки: " + e.Message; }
        }

        private void OnDestroy()
        {
            if (whiteSprite != null) Destroy(whiteSprite);
            if (whiteTexture != null) Destroy(whiteTexture);
        }
    }
}