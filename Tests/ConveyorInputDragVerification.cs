// Play Mode verification through Unity Pipeline. All game fixtures are transient.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class ConveyorInputDragVerification
{
    private static int checks;
    private static readonly List<string> failures = new();
    private static GameObject root;
    private static GridSystem grid;
    private static BuildingPlacementManager manager;
    private static BuildingDetailsUI ui;
    private static Camera camera;
    private static Mouse mouse;
    private static Keyboard keyboard;
    private static BuildingDefinition conveyor, storage;
    private static ItemDefinition trasher;

    public static async Task<object> Run()
    {
        if (!Application.isPlaying) return new { error = "Play Mode required" };
        checks = 0; failures.Clear();
        var original = Object.FindAnyObjectByType<BuildingPlacementManager>();
        var events = EventSystem.current;
        var originalMouse = Mouse.current; var originalKeyboard = Keyboard.current;
        ui = Object.FindAnyObjectByType<BuildingDetailsUI>();
        bool managerEnabled = original.enabled, uiEnabled = ui.enabled, eventsEnabled = events.enabled;
        try
        {
            original.enabled = false; ui.enabled = false; events.enabled = false;
            root = new GameObject("Conveyor input and UI drag tests (temporary)"); root.transform.position = Vector3.up * 1000f;
            grid = root.AddComponent<GridSystem>();
            conveyor = Asset<BuildingDefinition>("Buildings/BD_ConveyorBelt"); storage = Asset<BuildingDefinition>("Buildings/BD_Container");
            trasher = Asset<ItemDefinition>("Items/ID_Trasher");
            mouse = InputSystem.AddDevice<Mouse>("ConveyorInputMouse"); keyboard = InputSystem.AddDevice<Keyboard>("ConveyorInputKeyboard");
            var cameraObject = new GameObject("Pointer camera", typeof(Camera), typeof(GridMouseSelector));
            cameraObject.transform.SetParent(root.transform, false);
            camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.orthographic = true; camera.orthographicSize = 10;
            camera.transform.SetPositionAndRotation(root.transform.position + new Vector3(10, 20, 10), Quaternion.Euler(90, 0, 0));
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.transform.SetParent(root.transform, false);
            ground.transform.localPosition = new Vector3(10, -0.05f, 10); ground.transform.localScale = new Vector3(20, 0.1f, 20);
            var selector = cameraObject.GetComponent<GridMouseSelector>();
            Set(selector, "mainCamera", camera); Set(selector, "gridSystem", grid); Set(selector, "groundLayerMask", (LayerMask)1);
            manager = root.AddComponent<BuildingPlacementManager>(); manager.enabled = false;
            Set(manager, "gridSystem", grid); Set(manager, "mouseSelector", selector);
            Set(manager, "validMaterial", Get<Material>(original, "validMaterial"));
            Set(manager, "invalidMaterial", Get<Material>(original, "invalidMaterial"));
            Physics.SyncTransforms();
            CheckDragDirections();
            CheckFixedDestinations();
            await CheckReverseDelivery();
            foreach (string kind in new[] { "Container", "MetalSeparatorMk1", "ConveyorBelt" })
            for (int rotation = 0; rotation < 4; rotation++)
            foreach (int turn in new[] { -1, 1 }) await CheckEndConnection(kind, rotation, turn);
            CheckStraightOverrideAndInvalidFace();
            CheckItemHeading();
            await CheckDragAndPrefab(events);
        }
        catch (Exception error) { failures.Add(error.ToString()); }
        finally
        {
            ui.ClearSelection();
            if (manager != null) manager.ExitCurrentMode();
            if (root != null) Object.DestroyImmediate(root);
            if (mouse != null) InputSystem.RemoveDevice(mouse); if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (originalMouse != null && originalMouse.added) originalMouse.MakeCurrent();
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            original.enabled = managerEnabled; ui.enabled = uiEnabled; events.enabled = eventsEnabled;
        }
        return new { passed = failures.Count == 0, checks, failures = failures.ToArray() };
    }

    private static void CheckDragDirections()
    {
        var anchor = new GridPosition(9, 9);
        for (int rotation = 0; rotation < 4; rotation++)
        for (int turn = 0; turn < 4; turn++)
        {
            var forward = (GridDirection)rotation;
            var drag = GridDirectionUtility.Rotate(forward, turn);
            var step = GridDirectionUtility.ToOffset(drag);
            var pointer = new GridPosition(anchor.x + 2 * step.x, anchor.z + 2 * step.z);
            bool reverse = turn == 2;
            var flow = reverse ? forward : drag;
            manager.EnterBuildMode(conveyor);
            Set(manager, "rotationSteps", rotation);
            Tick(anchor); Tick(anchor, true); Tick(pointer, true);
            var cells = manager.ConveyorPreviewCells;
            Check(cells.Count == 3 && cells[0] == (reverse ? pointer : anchor) &&
                cells[2] == (reverse ? anchor : pointer) && Output() == flow, $"Preview {forward} / {drag}");
            Tick(pointer); Tick(pointer, true);
            var retreat = new GridPosition(anchor.x + step.x, anchor.z + step.z);
            Tick(retreat); Tick(retreat, true); Tick(retreat); Tick(retreat, true);
            Check(!manager.IsDrawingConveyor, $"Double-click after straight retreat {forward} / {drag}");
            for (int i = 0; i < 3; i++)
            {
                var cell = new GridPosition(anchor.x + i * step.x, anchor.z + i * step.z);
                Check(grid.TryGetBuildingAt(cell, out var go) && go.TryGetComponent(out Conveyor belt) &&
                    belt.InputSide == GridDirectionUtility.Opposite(flow) && belt.OutputDirection == flow,
                    $"Built {forward} / {drag} at {cell}");
            }
            ResetBuildings();
        }
    }

    private static void CheckFixedDestinations()
    {
        var end = new GridPosition(9, 9);
        for (int rotation = 0; rotation < 4; rotation++)
        foreach (int turn in new[] { -1, 0, 1 })
        {
            var output = (GridDirection)rotation;
            var incoming = GridDirectionUtility.Rotate(output, turn);
            var offset = GridDirectionUtility.ToOffset(incoming);
            var start = new GridPosition(end.x - 2 * offset.x, end.z - 2 * offset.z);
            PlaceReceiver(storage, end, output);
            manager.EnterBuildMode(conveyor);
            Tick(end); Tick(end, true); Tick(start, true);
            var cells = manager.ConveyorPreviewCells;
            Check(manager.IsConveyorEndSnapped && cells.Count == 3 && cells[0] == start &&
                cells[2] == end && Output() == output, $"Locked destination {output} from {incoming}");
            Tick(start, false, Key.R);
            Check(manager.IsConveyorEndSnapped && Output() == output, "R cannot detach a fixed destination");
            Tick(start, true);
            var retreat = new GridPosition(end.x - offset.x, end.z - offset.z);
            Tick(retreat); Tick(retreat, false, Key.Space);
            Check(grid.TryGetBuildingAt(start, out _), "Straight retreat preserves the pinned inlet");
            Check(grid.TryGetBuildingAt(end, out var go) && go.TryGetComponent(out Conveyor belt) &&
                belt.InputSide == GridDirectionUtility.Opposite(incoming) && belt.OutputDirection == output,
                $"Built destination {output} from {incoming}");
            ResetBuildings();
        }

        // 두 입력부가 한 칸을 공유하더라도 드래그 후 더 곧은 다른 포트로 바뀌면 안 된다.
        PlaceReceiver(storage, end, GridDirection.East);
        PlaceReceiver(storage, end, GridDirection.North);
        manager.EnterBuildMode(conveyor);
        Tick(end); Tick(end, true); Tick(new GridPosition(9, 7));
        Check(Output() == GridDirection.East, "Keep first target when another input becomes straight");
        Tick(end); Tick(end, false, Key.Space);
        Check(grid.TryGetBuildingAt(end, out var single) && single.GetComponent<Conveyor>().OutputDirection == GridDirection.East,
            "Returning to the first cell preserves the chosen destination");
        ResetBuildings();

        PlaceReceiver(storage, end, GridDirection.West);
        manager.EnterBuildMode(conveyor);
        Tick(end); Tick(end, true); Tick(end, false, Key.Space);
        Check(grid.TryGetBuildingAt(end, out var reversed) && reversed.GetComponent<Conveyor>().InputSide == GridDirection.East &&
            reversed.GetComponent<Conveyor>().OutputDirection == GridDirection.West, "Single belt can face opposite the manual rotation");
        ResetBuildings();
    }

    private static async Task CheckReverseDelivery()
    {
        GridPosition end = new(9, 9), bend = new(7, 9), start = new(7, 6);
        var receiver = PlaceReceiver(storage, end, GridDirection.North);
        var source = Place(conveyor, new GridPosition(6, 6), 0).GetComponent<Conveyor>();
        source.Configure(GridDirection.West, GridDirection.East);
        manager.EnterBuildMode(conveyor);
        Tick(end); Tick(end, true); Tick(bend);
        Check(manager.IsConveyorEndSnapped && Output() == GridDirection.North, "Reverse output snaps at first click");
        Tick(bend, false, Key.R); Tick(new GridPosition(6, 9));
        Check(manager.IsConveyorEndSnapped && Output() == GridDirection.North, "R preserves the locked receiver while extending backwards");
        Tick(new GridPosition(9, 7));
        Check(manager.ConveyorPreviewCells[2] == end && Output() == GridDirection.North, "Side drag preserves the locked receiver");
        Tick(bend); Tick(bend, true);
        Tick(new GridPosition(8, 9));
        Check(manager.ConveyorPreviewCells.Count == 3 && manager.ConveyorPreviewCells[0] == bend &&
            Output() == GridDirection.North, "Straight retreat preserves the pin and fixed receiver");
        var overshoot = new GridPosition(11, 6);
        Tick(overshoot);
        Check(manager.ConveyorPreviewCells.Count == 6 && manager.ConveyorPreviewCells[0] == start &&
            manager.ConveyorPreviewCells[3] == bend && manager.ConveyorPreviewCells[5] == end, "Reverse clamp keeps the receiver and bend");
        var ports = Get<GameObject>(manager, "previewRoot").GetComponentInChildren<PlacementDirectionIndicators>();
        Check(Vector3.Dot(ports.transform.GetChild(0).right, Vector3.right) > 0.99f &&
            Vector3.Dot(ports.transform.GetChild(1).right, Vector3.forward) > 0.99f, "Reverse port indicators follow both connections");
        Tick(overshoot, true); Tick(overshoot); Tick(overshoot, true);
        Check(!manager.IsDrawingConveyor, "Double click completes a reversed route");
        foreach (var building in BuildingInstance.ActiveInstances.Where(b => b.GridSystem == grid))
            if (building.TryGetComponent(out Conveyor belt)) Set(Get<object>(belt, "state"), "interval", 0.025f);
        Check(source.TryReceive(trasher, 1, new GridPosition(5, 6)) == 1, "Feed reversed route from pointer end");
        float deadline = Time.realtimeSinceStartup + 2f;
        while (Count(receiver) == 0 && Time.realtimeSinceStartup < deadline) await Task.Delay(10);
        Check(Count(receiver) == 1, "Reversed route delivers through first clicked cell");
        ResetBuildings();
    }

    private static async Task CheckEndConnection(string kind, int rotation, int turn)
    {
        GridPosition end = new(9, 9);
        GridDirection incoming = (GridDirection)rotation, output = GridDirectionUtility.Rotate(incoming, turn);
        GridPosition offset = GridDirectionUtility.ToOffset(incoming);
        GridPosition start = new(end.x - 2 * offset.x, end.z - 2 * offset.z);
        var receiver = PlaceReceiver(Asset<BuildingDefinition>("Buildings/BD_" + kind), end, output);
        if (receiver.TryGetComponent(out RecipeProcessor machine))
            Check(machine.TrySelectRecipe(0, machine.Definition.DefaultRecipe), "분리기 입고 전 제작법 선택");
        manager.EnterBuildMode(conveyor); Set(manager, "rotationSteps", rotation);
        Tick(start); Tick(start, true); Tick(end);
        Check(manager.IsConveyorEndSnapped, $"End snaps to {kind} input, rotation {rotation}, turn {turn}");
        Check(Output() == output && manager.ConveyorPreviewCells.Count == 3, "Only terminal output bends; route cells stay fixed");
        var ports = Get<GameObject>(manager, "previewRoot").GetComponentInChildren<PlacementDirectionIndicators>();
        Check(Vector3.Dot(ports.transform.GetChild(1).right, ConveyorGeometry.ToVector(output)) > 0.99f, "Output hologram triangle follows auto bend");
        Tick(end, false, Key.R);
        Check(!manager.IsConveyorEndSnapped && Output() == incoming, "Actual R key restores straight output");
        Tick(end);
        Check(!manager.IsConveyorEndSnapped && Output() == incoming, "R override persists while pointer stays on that cell");
        Tick(start); Tick(end);
        Check(manager.IsConveyorEndSnapped && Output() == output, "Moving away and returning re-enables auto connection");
        Tick(end, false, Key.Space);
        Check(!manager.IsDrawingConveyor && grid.TryGetBuildingAt(end, out _), "Space commits snapped route");
        grid.TryGetBuildingAt(end, out GameObject endObject);
        var tip = endObject.GetComponent<Conveyor>();
        Check(tip.InputSide == GridDirectionUtility.Opposite(incoming) && tip.OutputDirection == output, "Built corner matches preview ports");
        grid.TryGetBuildingAt(start, out GameObject startObject);
        var first = startObject.GetComponent<Conveyor>();
        foreach (var building in BuildingInstance.ActiveInstances.Where(b => b.GridSystem == grid))
            if (building.TryGetComponent(out Conveyor belt)) Set(Get<object>(belt, "state"), "interval", 0.025f);
        Check(first.TryReceive(trasher, 1, first.GetComponent<BuildingInstance>().GetAdjacentCell(first.InputSide)) == 1, "Route accepts item");
        float deadline = Time.realtimeSinceStartup + 2f;
        while (Count(receiver) == 0 && Time.realtimeSinceStartup < deadline) await Task.Delay(10);
        Check(Count(receiver) == 1, "Auto-bent route delivers into receiver without losing item");
        ResetBuildings();
    }

    private static void CheckStraightOverrideAndInvalidFace()
    {
        var end = new GridPosition(9, 9);
        PlaceReceiver(storage, end, GridDirection.North);
        manager.EnterBuildMode(conveyor);
        Tick(new GridPosition(7, 9)); Tick(new GridPosition(7, 9), true); Tick(end);
        Tick(end, false, Key.R); Tick(end, false, Key.Space);
        grid.TryGetBuildingAt(end, out GameObject straight);
        Check(straight.GetComponent<Conveyor>().FlowType == Conveyor.ConveyorFlowType.Straight, "R override is retained in built geometry");
        ResetBuildings();
        // Hover-only preview also turns, without allocating any occupied cell.
        PlaceReceiver(storage, end, GridDirection.North);
        manager.EnterBuildMode(conveyor); Tick(end);
        Check(manager.IsConveyorEndSnapped && !manager.IsDrawingConveyor && !grid.TryGetBuildingAt(end, out _), "Hover preview snaps before route starts");
        Tick(end, false, Key.R); Check(manager.IsConveyorEndSnapped && Output() == GridDirection.North, "Hover rotation retains the available input");
        ResetBuildings();
        Place(storage, new GridPosition(9, 10), 0);
        manager.EnterBuildMode(conveyor); Tick(end);
        Check(!manager.IsConveyorEndSnapped, "Neighbour side wall does not count as an input port");
        ResetBuildings();
        var receiver = Place(conveyor, new GridPosition(9, 10), 0).GetComponent<Conveyor>();
        receiver.Configure(GridDirection.South, GridDirection.East);
        manager.EnterBuildMode(conveyor); Tick(end);
        Check(manager.IsConveyorEndSnapped && Output() == GridDirection.North, "Uses existing corner conveyor's actual input rather than root rotation");
        ResetBuildings();
    }

    private static void CheckItemHeading()
    {
        for (int rotation = 0; rotation < 4; rotation++)
        foreach (GridDirection localInput in new[] { GridDirection.West, GridDirection.North, GridDirection.South })
        {
            var building = Place(conveyor, new GridPosition(8, 8), rotation);
            var belt = building.GetComponent<Conveyor>();
            GridDirection input = GridDirectionUtility.Rotate(localInput, rotation), output = (GridDirection)rotation;
            belt.Configure(input, output);
            belt.TryReceive(trasher, 1, building.GetAdjacentCell(input));
            var visual = Get<GameObject>(belt, "itemVisual");
            Quaternion initial = Quaternion.identity;
            foreach (float t in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            {
                var state = Get<object>(belt, "state");
                Set(state, "elapsed", t * Get<float>(state, "interval")); Invoke(belt, "UpdateItemVisualPosition");
                Vector3 before = ConveyorGeometry.Evaluate(input, output, Mathf.Max(0, t - 0.001f), 1, 0);
                Vector3 after = ConveyorGeometry.Evaluate(input, output, Mathf.Min(1, t + 0.001f), 1, 0);
                Check(Vector3.Dot(visual.transform.right, (after - before).normalized) > 0.999f, $"Item orientation follows path tangent at {t}, {rotation}/{localInput}");
                Vector3 expected = building.transform.position + ConveyorGeometry.Evaluate(input, output, t, 1, 0.45f);
                Check(Vector3.Distance(visual.transform.position, expected) < 0.001f, "Turning does not change item's centerline position");
                if (t == 0) initial = visual.transform.rotation;
            }
            float expectedTurn = localInput == GridDirection.West ? 0 : 90;
            Check(Mathf.Abs(Quaternion.Angle(initial, visual.transform.rotation) - expectedTurn) < 0.01f, "Straight keeps heading; corner rotates exactly 90 degrees");
            Object.DestroyImmediate(building.gameObject);
        }
    }

    private static async Task CheckDragAndPrefab(EventSystem events)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/PF_BuildingDetails.prefab");
        Check(prefab != null, "Reusable details prefab exists");
        var assetUI = prefab.GetComponent<BuildingDetailsUI>();
        Check(assetUI.StorageSlots.Length == 10 && assetUI.GetComponentInChildren<ContainerDetailsUI>(true).GetComponentInChildren<DraggableUIPanel>(true) != null, "Prefab includes slots and drag header");
        Check(Get<GridMouseSelector>(assetUI, "mouseSelector") == null && Get<GridMouseSelector>(ui, "mouseSelector") != null, "Scene references live in instance overrides");
        Check(Get<FacilityDetailsUI>(assetUI, "conveyorPrefab").gameObject.activeSelf, "Conveyor prefab has visible design preview");
        var building = Place(storage, new GridPosition(10, 10), 0);
        ui.SelectBuilding(building); await Task.Delay(30); Canvas.ForceUpdateCanvases();
        var container = Get<ContainerDetailsUI>(ui, "containerPanel");
        var panel = Get<RectTransform>(container, "panel");
        var header = panel.Find("DragHeader").gameObject;
        var handler = header.GetComponent<DraggableUIPanel>();
        var canvas = ui.GetComponentInParent<Canvas>();
        var title = (RectTransform)panel.Find("TitleRow/Title");
        Vector2 start = RectTransformUtility.WorldToScreenPoint(null, title.TransformPoint(title.rect.center));
        var pointer = new PointerEventData(events) { pointerId = -1, button = PointerEventData.InputButton.Left, position = start };
        var hits = new List<RaycastResult>(); events.RaycastAll(pointer, hits);
        Check(hits.Count > 0 && hits[0].gameObject == header, "Title bar receives pointer raycasts");
        Check(ExecuteEvents.GetEventHandler<IDragHandler>(header) == header, "uGUI resolves drag to title-bar component");
        var close = Get<UnityEngine.UI.Button>(container, "close");
        Check(ExecuteEvents.GetEventHandler<IDragHandler>(close.gameObject) == null, "Close button does not begin a panel drag");
        Vector2 initial = panel.anchoredPosition;
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.beginDragHandler);
        pointer.position = start + new Vector2(220, 100);
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.dragHandler);
        Vector2 expected = initial + new Vector2(220, 100) / canvas.scaleFactor;
        Check(handler.IsDragging && Vector2.Distance(panel.anchoredPosition, expected) < 0.01f, "Left drag moves panel using Canvas scale");
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.endDragHandler);
        pointer.position += Vector2.one * 50;
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.dragHandler);
        Check(!handler.IsDragging && Vector2.Distance(panel.anchoredPosition, expected) < 0.01f, "Releasing pointer ends movement");
        pointer.button = PointerEventData.InputButton.Right;
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.beginDragHandler);
        pointer.position += Vector2.one * 100; ExecuteEvents.Execute(header, pointer, ExecuteEvents.dragHandler);
        Check(!handler.IsDragging && Vector2.Distance(panel.anchoredPosition, expected) < 0.01f, "Right drag does not move UI");
        ui.ClearSelection(); ui.SelectBuilding(building);
        Check(Vector2.Distance(panel.anchoredPosition, initial) < 0.01f, "Closing and reopening restores initial panel position");
        pointer.button = PointerEventData.InputButton.Left;
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.beginDragHandler);
        pointer.position += Vector2.one * 100000; ExecuteEvents.Execute(header, pointer, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.endDragHandler);
        var corners = new Vector3[4]; panel.GetWorldCorners(corners);
        var parent = (RectTransform)panel.parent;
        Check(parent.rect.Contains(parent.InverseTransformPoint(corners[0])) && parent.rect.Contains(parent.InverseTransformPoint(corners[2])), "Screen edge clamp keeps title bar and panel reachable");
        close.onClick.Invoke(); Check(!ui.IsOpen, "Close button still works after drag");
        Object.DestroyImmediate(building.gameObject);
    }

    private static int Count(BuildingInstance b) => b.TryGetComponent(out ItemContainer s) ? s.StoredAmount : b.TryGetComponent(out RecipeProcessor f) ? f.Inputs[0].Amount + f.OutputAmount : b.GetComponent<Conveyor>().StoredAmount;
    public static object CheckEditorPrefab()
    {
        if (Application.isPlaying) return new { error = "Edit Mode required for prefab connection metadata" };
        var instance = Object.FindAnyObjectByType<BuildingDetailsUI>(FindObjectsInactive.Include);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/PF_BuildingDetails.prefab");
        var panel = Get<RectTransform>(Get<ContainerDetailsUI>(instance, "containerPanel"), "panel");
        return new { connected = PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject) == asset,
            sceneSaved = !instance.gameObject.scene.isDirty,
            sceneReferences = Get<GridMouseSelector>(instance, "mouseSelector") != null && Get<BuildingPlacementManager>(instance, "placementManager") != null,
            dragHeaderConnected = PrefabUtility.IsPartOfPrefabInstance(panel.Find("DragHeader")),
            prefab = AssetDatabase.GetAssetPath(asset) };
    }
    private static GridDirection Output() => (GridDirection)typeof(BuildingPlacementManager).GetMethod("GetConveyorOutput", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, new object[] { manager.ConveyorPreviewCells.Count - 1, manager.ConveyorPreviewDirection });
    private static BuildingInstance PlaceReceiver(BuildingDefinition definition, GridPosition from, GridDirection direction)
    {
        var offset = GridDirectionUtility.ToOffset(direction);
        var size = (int)direction % 2 == 0 ? definition.Size : new Vector2Int(definition.Size.y, definition.Size.x);
        var edge = BuildingInstance.GetEdgeCell(new GridPosition(0, 0), size, GridDirectionUtility.Opposite(direction));
        var origin = new GridPosition(from.x + offset.x - edge.x, from.z + offset.z - edge.z);
        var receiver = Place(definition, origin, (int)direction);
        if (receiver.TryGetComponent(out Conveyor belt)) belt.Configure(GridDirectionUtility.Opposite(direction), direction);
        return receiver;
    }
    private static BuildingInstance Place(BuildingDefinition definition, GridPosition origin, int rotation)
    {
        Vector2Int size = rotation % 2 == 0 ? definition.Size : new Vector2Int(definition.Size.y, definition.Size.x);
        var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, size), Quaternion.Euler(0, rotation * 90, 0), root.transform);
        if (!grid.TryOccupy(origin, size, go)) throw new Exception("Fixture collision at " + origin);
        var building = go.GetComponent<BuildingInstance>(); building.Initialize(grid, definition, origin, size, rotation, null); return building;
    }
    private static void Tick(GridPosition cell, bool click = false, Key key = Key.None)
    {
        mouse.MakeCurrent(); keyboard.MakeCurrent();
        typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(InputUpdateType) }, null).Invoke(null, new object[] { InputUpdateType.Dynamic });
        var state = new MouseState { position = camera.WorldToScreenPoint(grid.GetCellCenterWorldPosition(cell)) };
        if (click) state = state.WithButton(MouseButton.Left);
        InputState.Change(mouse, state, InputUpdateType.Dynamic);
        InputState.Change(keyboard, key == Key.None ? new KeyboardState() : new KeyboardState(key), InputUpdateType.Dynamic);
        Physics.SyncTransforms(); Invoke(manager, "Update");
    }
    private static void ResetBuildings()
    {
        manager.ExitCurrentMode();
        foreach (var b in BuildingInstance.ActiveInstances.Where(b => b != null && b.GridSystem == grid).ToArray()) Object.DestroyImmediate(b.gameObject);
    }
    private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/ScriptableObjects/" + path + ".asset");
    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Check(bool pass, string message) { checks++; if (!pass) failures.Add(message); }
}
