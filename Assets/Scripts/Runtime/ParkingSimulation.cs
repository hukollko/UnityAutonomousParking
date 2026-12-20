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

        // ===== Редактор карты =====
        private bool editMode = false;
        private int editTool = 1; // 1=walls, 2=garage, 3=preGaragePoint, 4=playerStart, 5=garage size
        private int selectedWall = -1;
        private bool draggingWall = false;
        private Vector2 dragOffset;
        private bool creatingWall = false;
        private Vector2 createStart;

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
            // Маркер носа
            GameObject nose = MakeRect("PlayerNose", new Color(1f, 0.85f, 0.1f), 6);
            nose.transform.SetParent(playerView.transform, false);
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

            RebuildPreGarageMarker();
        }

        private void RebuildPreGarageMarker()
        {
            if (preGarageMarker != null) Destroy(preGarageMarker);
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
            if (editMode)
            {
                HandleEditInput();
                UpdateVisuals();
                return;
            }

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
                        if (i < obstacleViews.Count && obstacleViews[i] != null)
                        {
                            if (obstacleViews[i].gameObject != null) Destroy(obstacleViews[i].gameObject);
                            obstacleViews.RemoveAt(i);
                        }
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

        // ============ РЕДАКТОР КАРТЫ ============
        private void HandleEditInput()
        {
            if (cam == null) return;

            // Инструменты
            if (Input.GetKeyDown(KeyCode.Alpha1)) { editTool = 1; statusMessage = "Редактор: стены"; }
            if (Input.GetKeyDown(KeyCode.Alpha2)) { editTool = 2; statusMessage = "Редактор: гараж"; }
            if (Input.GetKeyDown(KeyCode.Alpha3)) { editTool = 3; statusMessage = "Редактор: точка перед гаражом"; }
            if (Input.GetKeyDown(KeyCode.Alpha4)) { editTool = 4; statusMessage = "Редактор: старт машины"; }
            if (Input.GetKeyDown(KeyCode.Alpha5)) { editTool = 5; statusMessage = "Редактор: размер гаража"; }

            Vector3 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
            Vector2 mp = new Vector2(mouseWorld.x, mouseWorld.y);

            if (editTool == 1) // стены
            {
                if (Input.GetMouseButtonDown(0))
                {
                    int hit = FindWallAt(mp);
                    if (hit >= 0)
                    {
                        selectedWall = hit;
                        draggingWall = true;
                        RectData w = map.walls[hit];
                        dragOffset = mp - new Vector2(w.x, w.y);
                        statusMessage = "Стена выбрана — тяните мышкой";
                    }
                    else
                    {
                        selectedWall = -1;
                        creatingWall = true;
                        createStart = mp;
                    }
                }

                if (draggingWall && selectedWall >= 0 && Input.GetMouseButton(0))
                {
                    RectData w = map.walls[selectedWall];
                    Vector2 newPos = mp - dragOffset;
                    w.x = newPos.x;
                    w.y = newPos.y;
                    UpdateWallVisual(selectedWall);
                }

                if (draggingWall && Input.GetMouseButtonUp(0))
                {
                    draggingWall = false;
                    statusMessage = "Стена перемещена";
                }

                if (creatingWall && Input.GetMouseButton(0))
                {
                    // предпросмотр не рисуем, просто ждём отпускания
                }

                if (creatingWall && Input.GetMouseButtonUp(0))
                {
                    Vector2 end = mp;
                    float x = Mathf.Min(createStart.x, end.x);
                    float y = Mathf.Min(createStart.y, end.y);
                    float w = Mathf.Abs(end.x - createStart.x);
                    float h = Mathf.Abs(end.y - createStart.y);
                    if (w > 0.3f && h > 0.3f)
                    {
                        map.walls.Add(new RectData { x = x, y = y, width = w, height = h });
                        BuildScene();
                        statusMessage = "Новая стена добавлена";
                    }
                    creatingWall = false;
                }

                if (Input.GetMouseButtonDown(1))
                {
                    int hit = FindWallAt(mp);
                    if (hit >= 0)
                    {
                        map.walls.RemoveAt(hit);
                        selectedWall = -1;
                        BuildScene();
                        statusMessage = "Стена удалена";
                    }
                }
            }
            else if (editTool == 2) // гараж
            {
                if (Input.GetMouseButtonDown(0))
                {
                    Rect g = map.garage.ToRect();
                    if (g.Contains(mp))
                    {
                        dragOffset = mp - new Vector2(map.garage.x, map.garage.y);
                        draggingWall = true;
                    }
                }
                if (draggingWall && Input.GetMouseButton(0))
                {
                    Vector2 newPos = mp - dragOffset;
                    map.garage.x = newPos.x;
                    map.garage.y = newPos.y;
                    RebuildGarageVisual();
                }
                if (Input.GetMouseButtonUp(0)) draggingWall = false;
            }
            else if (editTool == 3) // точка перед гаражом
            {
                if (Input.GetMouseButtonDown(0))
                {
                    if (map.preGaragePoint == null) map.preGaragePoint = new PointData();
                    map.preGaragePoint.x = mp.x;
                    map.preGaragePoint.y = mp.y;
                    RebuildPreGarageMarker();
                    statusMessage = "Точка перед гаражом обновлена";
                }
            }
            else if (editTool == 4) // старт машины
            {
                if (Input.GetMouseButtonDown(0))
                {
                    map.playerStart.x = mp.x;
                    map.playerStart.y = mp.y;
                    statusMessage = "Старт машины обновлён";
                    ResetSimulation();
                }
            }
            else if (editTool == 5) // размер гаража
            {
                if (Input.GetMouseButtonDown(0))
                {
                    Rect g = map.garage.ToRect();
                    // если клик рядом с правым нижним углом — начинаем менять размер
                    Vector2 br = new Vector2(g.xMax, g.yMin);
                    if (Vector2.Distance(mp, br) < 0.6f)
                    {
                        draggingWall = true;
                        dragOffset = br;
                    }
                }
                if (draggingWall && Input.GetMouseButton(0))
                {
                    map.garage.width = Mathf.Max(3.5f, mp.x - map.garage.x);
                    map.garage.height = Mathf.Max(2.8f, mp.y - map.garage.y);
                    RebuildGarageVisual();
                }
                if (Input.GetMouseButtonUp(0)) draggingWall = false;
            }
        }

        private void UpdateWallVisual(int index)
        {
            if (index < 0 || index >= wallViews.Count) return;
            RectData w = map.walls[index];
            Rect r = w.ToRect();
            wallViews[index].transform.position = new Vector3(r.center.x, r.center.y, 0);
            wallViews[index].transform.localScale = new Vector3(r.width, r.height, 1);
        }

        private void RebuildGarageVisual()
        {
            if (garageView == null) return;
            Rect g = map.garage.ToRect();
            garageView.transform.position = new Vector3(g.center.x, g.center.y, 0);
            garageView.transform.localScale = new Vector3(g.width, g.height, 1);
        }

        private int FindWallAt(Vector2 p)
        {
            for (int i = map.walls.Count - 1; i >= 0; i--)
            {
                Rect r = map.walls[i].ToRect();
                if (r.Contains(p)) return i;
            }
            return -1;
        }

        // ============ ИГРОВОЙ ВВОД (препятствия) ============
        private void HandleWorldInput()
        {
            if (!Input.GetMouseButtonDown(0) || cam == null) return;
            Vector3 mouse = Input.mousePosition;
            if (mouse.y > Screen.height - 170f) return;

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
                        // нос препятствия
                        GameObject nose = MakeRect("ObsNose", new Color(1f, 1f, 0.4f), 7);
                        nose.transform.SetParent(view.transform, false);
                        nose.transform.localPosition = new Vector3(0.35f, 0f, 0f);
                        nose.transform.localScale = new Vector3(0.25f, 0.5f, 1f);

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
                lr.enabled = showSensors && !editMode;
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
            GUI.Box(new Rect(8, 8, Screen.width - 16, 152), "АВТОНОМНАЯ ПАРКОВКА — FUZZY LOGIC");
            GUILayout.BeginArea(new Rect(18, 30, Screen.width - 36, 125));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Открытая карта", GUILayout.Width(115))) LoadMap(MapData.Open());
            if (GUILayout.Button("Коридор", GUILayout.Width(85))) LoadMap(MapData.Corridor());
            if (GUILayout.Button("Змейка", GUILayout.Width(80))) LoadMap(MapData.Snake());
            if (GUILayout.Button(paused ? "Продолжить" : "Пауза", GUILayout.Width(90))) paused = !paused;
            if (GUILayout.Button("Сброс", GUILayout.Width(70))) ResetSimulation();
            if (GUILayout.Button("Датчики", GUILayout.Width(80))) showSensors = !showSensors;
            if (GUILayout.Button("Траектория", GUILayout.Width(90))) showTrail = !showTrail;
            if (GUILayout.Button(editMode ? "Выйти из редактора" : "Редактор карты", GUILayout.Width(170)))
            {
                editMode = !editMode;
                if (editMode) { paused = true; statusMessage = "Редактор: 1-стены, 2-гараж, 3-точка, 4-старт, 5-размер"; }
                else { paused = false; ResetSimulation(); }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("JSON:", GUILayout.Width(40));
            mapPath = GUILayout.TextField(mapPath, GUILayout.Width(160));
            if (GUILayout.Button("Загрузить JSON", GUILayout.Width(110))) LoadJson();
            if (GUILayout.Button("Сохранить JSON", GUILayout.Width(110))) SaveJson();
            GUILayout.Label("Файл: " + Application.persistentDataPath, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();

            GUILayout.Label("Состояние: " + (controller == null ? "—" : controller.Phase.ToString()) +
                " | Скорость: " + (player == null ? 0 : player.Speed).ToString("0.00") + " м/с" +
                " | Курс: " + (player == null ? 0 : (player.Heading * Mathf.Rad2Deg)).ToString("0.0") + "°");
            GUILayout.Label("Статус: " + statusMessage);
            GUILayout.Label("Правило: " + (controller == null ? "—" : controller.LastRule));
            GUILayout.EndArea();

            if (editMode)
            {
                GUI.Box(new Rect(8, 168, 520, 88), "Редактор карты");
                GUILayout.BeginArea(new Rect(18, 190, 500, 70));
                GUILayout.Label("1: стены (ЛКМ — создать/выбрать, тянуть, ПКМ — удалить)");
                GUILayout.Label("2: гараж (ЛКМ — перетащить) | 3: точка перед гаражом (ЛКМ)");
                GUILayout.Label("4: старт машины (ЛКМ) | 5: размер гаража (тянуть правый нижний угол)");
                GUILayout.EndArea();
            }
        }

            DrawInputPanel();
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

        private void DrawInputPanel()
        {
            if (controller == null || player == null || map == null) return;

            float panelX = 10f;
            float panelY = Screen.height - 220f;
            float panelW = 320f;
            float panelH = 210f;

            GUI.Box(new Rect(panelX, panelY, panelW, panelH), "ВХОДНЫЕ ДАННЫЕ (Вариант 3)");

            float y = panelY + 20f;
            float lineHeight = 18f;

            // 1. Карта
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight), "1. Карта: " + map.name);
            y += lineHeight;

            // 2. Радиус разворота (отн. габаритов)
            float turnRadiusRatio = player.MinRadius / player.Length;
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight),
                "2. Радиус разворота: " + player.MinRadius.ToString("F1") + "м (" + turnRadiusRatio.ToString("F2") + "L)");
            y += lineHeight;

            // 3. Координаты начального положения
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight),
                "3. Координаты: (" + player.RearAxle.x.ToString("F1") + ", " + player.RearAxle.y.ToString("F1") + ")");
            y += lineHeight;

            // 4. Ориентация по сторонам света
            string cardinal = GetCardinal(player.Heading);
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight),
                "4. Ориентация: " + (player.Heading * Mathf.Rad2Deg).ToString("F0") + "° [" + cardinal + "]");
            y += lineHeight;

            // 5. Дальность сенсора
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight),
                "5. Дальность сенсора: " + RangeSensors.MaxRange.ToString("F1") + "м");
            y += lineHeight;

            // 6. Максимальная скорость
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight),
                "6. Макс. скорость: " + player.MaxForwardSpeed.ToString("F1") + " м/с (вперёд), " +
                player.MaxReverseSpeed.ToString("F1") + " м/с (назад)");
            y += lineHeight;

            // 7. Направление движения
            string direction = player.Speed > 0.05f ? "вперёд" : (player.Speed < -0.05f ? "назад" : "стоит");
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight),
                "7. Направление: " + direction + " (" + player.Speed.ToString("F2") + " м/с)");
            y += lineHeight + 5f;

            // Решение системы
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight), "— РЕШЕНИЕ СИСТЕМЫ —");
            y += lineHeight;

            string cmd = controller.LastFuzzy != null ? controller.LastFuzzy.Speed.ToString("F2") : "—";
            string steer = controller.LastFuzzy != null ? controller.LastFuzzy.Steering.ToString("F2") : "—";
            string rule = controller.LastRule != null ? controller.LastRule : "—";

            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight),
                "Скорость: " + cmd + ", Поворот: " + steer);
            y += lineHeight;
            GUI.Label(new Rect(panelX + 5f, y, panelW - 10f, lineHeight), "Правило: " + rule);
        }

        private string GetCardinal(float headingRad)
        {
            float deg = headingRad * Mathf.Rad2Deg;
            deg = ((deg % 360f) + 360f) % 360f;
            if (deg < 45f || deg >= 315f) return "Восток (E)";
            if (deg < 135f) return "Север (N)";
            if (deg < 225f) return "Запад (W)";
            return "Юг (S)";
        }}
