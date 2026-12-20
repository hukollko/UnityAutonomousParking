# instruction.md - AutonomousParking (Fuzzy Logic)
Последнее обновление: 2026-12-20 (v60)

## Где что лежит
- Assets/Scripts/Core/RangeSensors.cs - лидар 12 лучей + ComputeBestHeading (vector field)
- Assets/Scripts/Core/ParkingController.cs - FSM: Approach -> Turn -> ReverseIn -> Done
- Assets/Scripts/Core/MapData.cs - карты (Open/Corridor/Parallel/Perpendicular/Narrow/RandomMap) + AddGarageWalls
- Assets/Scripts/Core/VehicleState.cs - физика велосипеда, Corners, TryStep/IsColliding
- Assets/Scripts/Core/MovingObstacle.cs - препятствия: уступают игроку, коллизии стена/гараж/друг-друг
- Assets/Scripts/Core/WheelVisualizer.cs - 4 колеса в мировом пространстве + 4 цветные траектории
- Assets/Scripts/Core/GarageVisual.cs - ворота/разметка гаража
- Assets/Scripts/Core/FuzzyEngine.cs - Мамдани (ReverseIn)
- Assets/Scripts/Core/FuzzyApproachController.cs - Мамдани (Approach)
- Assets/Scripts/Runtime/ParkingSimulation.cs - камера, UI, редактор, визуал

## Что уже работает
- Парковка в гараж (курс ~179)
- Траектории колёс расходятся на повороте (Аккерман)
- Препятствия уступают и не пересекаются между собой
- Гараж закрыт для посторонних (AddGarageWalls)

## TODO (по требованиям Ника)
1. Границы карты для машины (периметр-стены) - AddBorderWalls + вызов
2. Карты: Maze (лабиринт), Snake (змейка), Rooms (комнаты с выходом для препятствий)
3. Редактор: ставить СТЕНЫ (не только препятствия)
4. Лидар: реально использовать Front+Rear в принятии решений
5. Визуал: презентабельная машина (фары/стёкла) и препятствия
6. Оптимизация: меньше пересчётов лидара (early-out, squared dist)

## Состояние сборки
- v59: компиляция чистая (ошибок CS нет по последнему прогону)
- Подтверждено: лидар есть, FSM есть, препятствия уступают
- Не проверено: редактор стен, границы карты, текущий визуал машины
- [v64] Препятствия НЕ возвращаются: при упоре в стену/гараж/границу исчезают (убран отскок Velocity=-Velocity).
- [v65] Карты Maze/Rooms/Narrow переделаны (настоящий лабиринт, комнаты с дверями, извилистый проезд)
- [v65] Маневренность увеличена: minRadius 3.6 -> 2.5м (более крутой поворот)
- [v65] Разворот на месте после 6с ожидания в тупике
- [v66] Лидар теперь используется для обнаружения стен (не только MovingObstacle)
- [v66] minRadius исправлен на 2.5м в конструкторе VehicleState
- [v66] obstacleAhead проверяет sr.Front < 3.0м (стены + машины)
- [v67] A* pathfinding: глобальное планирование пути по сетке
- [v67] Машина следует по waypoints, не застревает
- [v67] Движущиеся препятствия: локальное ожидание (wait)
- [v73] PathPlanner: margin 0.75 (half-width car), LOS проверяет расширенные стены (не режет углы)
- [v73] ParkingController: лидар влияет на steer в Approach (sideBias по Left/Right лучам)
- [v73] Rooms: две двери у каждой комнаты, без тупиков
- [v74] GitHub push: https://github.com/hukollko/UnityAutonomousParking
- [v74] Turn deadlock fix: если front+rear оба заблокированы -> ждём 2.5с, потом отъезд назад-в-сторону (уступка препятствию)