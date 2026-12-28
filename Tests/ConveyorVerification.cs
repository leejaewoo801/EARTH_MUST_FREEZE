// Run in Editor Play Mode using Unity Pipeline:
// unity command script run --file Tests/ConveyorVerification.cs --entry ConveyorVerification.Run
// Temporary objects and virtual input devices are cleaned up even if an assertion fails.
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

public static class ConveyorVerification
{
    private static int checks;
    private static readonly List<string> failures = new();
    private static GameObject root;
    private static GridSystem grid;
    private static BuildingDefinition conveyor;
    private static BuildingDefinition storage;
    private static ItemDefinition trasher;
    private static BuildingPlacementManager manager;
    private static Mouse mouse;
    private static Keyboard keyboard;
    private static readonly List<string> inputTrace = new();

    public static async Task<object> Run()
    {
        if (!Application.isPlaying) return new { error = "Run this verification in Play Mode." };
        checks = 0;
        failures.Clear();
        inputTrace.Clear();
        BuildingPlacementManager original = Object.FindAnyObjectByType<BuildingPlacementManager>();
        bool wasEnabled = original != null && original.enabled;
        Mouse originalMouse = Mouse.current;
        Keyboard originalKeyboard = Keyboard.current;
        EventSystem eventSystem = EventSystem.current;
        bool eventSystemEnabled = eventSystem != null && eventSystem.enabled;
        try
        {
            if (original != null) original.enabled = false;
            if (eventSystem != null) eventSystem.enabled = false;
            root = new GameObject("Conveyor Verification (temporary)");
            // 그리드의 X/Z 원점은 월드 (0, 0)이므로 테스트 지면은 높이로 분리한다.
            root.transform.position = Vector3.up * 1000f;
            grid = root.AddComponent<GridSystem>();
            conveyor = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_ConveyorBelt.asset");
            storage = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_Container.asset");
            trasher = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/ScriptableObjects/Items/ID_Trasher.asset");
            mouse = InputSystem.AddDevice<Mouse>("ConveyorTestMouse");
            keyboard = InputSystem.AddDevice<Keyboard>("ConveyorTestKeyboard");
            manager = root.AddComponent<BuildingPlacementManager>();
            manager.enabled = false;
            Set(manager, "gridSystem", grid);
            Set(manager, "mouseSelector", Object.FindAnyObjectByType<GridMouseSelector>());
            Set(manager, "validMaterial", Get<Material>(original, "validMaterial"));
            Set(manager, "invalidMaterial", Get<Material>(original, "invalidMaterial"));
            CheckPaths();
            CheckBuffersAndGrid();
            CheckPlacementInputs();
            CheckBuildingIndicators();
            for (int rotation = 0; rotation < 4; rotation++) await CheckTransport(rotation);
            await CheckProductionChain();
        }
        catch (Exception error)
        {
            failures.Add(error.ToString());
        }
        finally
        {
            if (manager != null) manager.ExitCurrentMode();
            if (grid != null) ResetBuildings();
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (originalMouse != null && originalMouse.added) originalMouse.MakeCurrent();
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            if (root != null) Object.DestroyImmediate(root);
            if (original != null) original.enabled = wasEnabled;
            if (eventSystem != null) eventSystem.enabled = eventSystemEnabled;
        }
        return new { passed = failures.Count == 0, checks, failures = failures.ToArray(), inputTrace = failures.Count == 0 ? null : inputTrace.ToArray() };
    }

    private static void CheckPaths()
    {
        for (int x = -4; x <= 4; x++)
        for (int z = -4; z <= 4; z++)
        foreach (bool horizontal in new[] { true, false })
        {
            ConveyorPath path = new ConveyorPath();
            path.Begin(new GridPosition(5, 5));
            path.BuildPreview(new GridPosition(5 + x, 5 + z), horizontal);
            Check(path.Cells.Count == Math.Abs(x) + Math.Abs(z) + 1, "Manhattan route length");
            Check(path.IsSimple, "No duplicate cells in a new route");
            for (int i = 1; i < path.Cells.Count; i++)
            {
                Check(Math.Abs(path.Cells[i].x - path.Cells[i - 1].x) + Math.Abs(path.Cells[i].z - path.Cells[i - 1].z) == 1, "Every step is adjacent");
                Check(path.InputSide(i, GridDirection.East) == GridDirectionUtility.Opposite(path.OutputDirection(i - 1, GridDirection.East)), "Neighbour ports align");
            }
        }
        ConveyorPath pinned = new ConveyorPath();
        pinned.Begin(new GridPosition(2, 2));
        pinned.BuildPreview(new GridPosition(5, 2), true);
        pinned.PinWaypoint();
        pinned.BuildPreview(new GridPosition(5, 5), false);
        Check(pinned.Cells.Count == 7 && pinned.Cells[3] == new GridPosition(5, 2), "Waypoint prefix stays fixed");
        Check(pinned.InputSide(3, GridDirection.East) == GridDirection.West && pinned.OutputDirection(3, GridDirection.East) == GridDirection.North, "Corner has distinct input and output");
        pinned.BuildPreview(new GridPosition(3, 2), true);
        Check(pinned.Cells.Count == 4 && pinned.IsSimple && pinned.PinWaypoint(), "Straight retreat keeps the pin valid");

        for (int rotation = 0; rotation < 4; rotation++)
        foreach (bool reverse in new[] { false, true })
        foreach (int side in new[] { -1, 1 })
        {
            var path = new ConveyorPath();
            var forward = (GridDirection)rotation;
            var along = GridDirectionUtility.ToOffset(forward);
            var across = GridDirectionUtility.ToOffset(GridDirectionUtility.Rotate(forward, side));
            GridPosition At(int a, int b) => new(a * along.x + b * across.x, a * along.z + b * across.z);
            GridPosition Tip() => path.Cells[reverse ? 0 : path.Cells.Count - 1];
            path.Begin(default, initialDirection: reverse ? GridDirectionUtility.Opposite(forward) : forward);
            path.BuildPreview(At(10, 0), true);
            Check(path.PinWaypoint(), "Pin first leg");
            path.BuildPreview(At(-3, 0), false);
            Check(path.IsSimple && path.IsReversed == reverse && path.Cells.Count == 11 && Tip() == At(10, 0),
                $"Straight retreat past origin, {forward}, reverse {reverse}");
            foreach (bool horizontal in new[] { true, false })
            {
                path.BuildPreview(At(-3, 4), horizontal);
                Check(path.IsSimple && path.IsReversed == reverse && path.Cells.Count == 15 && Tip() == At(10, 4),
                    $"Clamp behind {forward}, side {side}, reverse {reverse}");
            }
            path.BuildPreview(At(13, 0), true);
            Check(Tip() == At(13, 0), "Forward extension remains free");
            path.BuildPreview(At(6, 4), false);
            Check(path.PinWaypoint(), "Pin projected turn");
            path.BuildPreview(At(7, -2), true);
            Check(path.IsSimple && Tip() == At(7, 4), "Only the most recent pinned leg constrains the cursor");
            path.PinWaypoint();
            path.BuildPreview(At(7, -1), false);
            Check(!path.IsSimple, "Crossing a previous leg is still invalid");
        }
    }

    private static void CheckBuffersAndGrid()
    {
        ItemBuffer buffer = new ItemBuffer();
        buffer.Add(trasher, 3);
        Check(buffer.Remove(20) == 3 && buffer.IsEmpty && buffer.Item == null, "Remove reports actual quantity and clears type");
        buffer.Add(trasher, 1);
        Check(!buffer.CanAdd(trasher, int.MaxValue), "Buffer arithmetic cannot overflow");
        Check(BuildingInstance.GetEdgeCell(new GridPosition(2, 3), new Vector2Int(1, 2), GridDirection.South) == new GridPosition(2, 3), "South port of a rotated building");
        GameObject block = new GameObject("Grid footprint test");
        block.transform.SetParent(root.transform);
        Check(grid.TryOccupy(new GridPosition(1, 1), new Vector2Int(2, 3), block), "Occupy rectangular footprint");
        Check(!grid.CanPlace(new GridPosition(2, 3), Vector2Int.one), "All footprint cells block placement");
        Check(!grid.CanPlace(new GridPosition(-1, 0), Vector2Int.one), "Out-of-bounds placement rejected");
        int revision = grid.OccupancyVersion;
        Check(grid.TryRemoveBuilding(new GridPosition(2, 3), out GameObject removed) && removed == block, "Demolish through any occupied cell");
        Check(grid.CanPlace(new GridPosition(1, 1), new Vector2Int(2, 3)) && grid.OccupancyVersion > revision, "Demolition releases entire footprint and invalidates neighbours");
        Object.DestroyImmediate(block);
    }

    private static void CheckPlacementInputs()
    {
        manager.EnterBuildMode(conveyor);
        Tick(new GridPosition(2, 2));
        Tick(new GridPosition(2, 2), true);
        Tick(new GridPosition(5, 2));
        Check(manager.IsDrawingConveyor && manager.ConveyorPreviewCells.Count == 4, "First click starts continuous preview without holding");
        Check(!grid.TryGetBuildingAt(new GridPosition(2, 2), out _), "Preview does not reserve cells");
        Tick(new GridPosition(5, 2), true);
        Tick(new GridPosition(3, 5));
        Check(manager.ConveyorPreviewCells.Count == 7 && manager.ConveyorPreviewCells[6] == new GridPosition(5, 5),
            "Preview bends at the pin despite pointer overshoot");
        Transform previewRoot = Get<GameObject>(manager, "previewRoot").transform;
        PlacementDirectionIndicators ports = previewRoot.GetComponentInChildren<PlacementDirectionIndicators>();
        Check(ports.GetComponentsInChildren<MeshRenderer>().Length == 2, "Only start input and end output markers are active");
        Check(previewRoot.GetComponentsInChildren<Transform>().All(t => t.name != "Arrow"), "Legacy per-belt preview arrows are hidden");
        Check(previewRoot.GetComponentsInChildren<Collider>().All(c => !c.enabled), "Ghosts cannot intercept pointer rays");
        Mesh surface = previewRoot.GetComponentsInChildren<MeshFilter>().First(f => f.gameObject.name == "ConveyorSurface").sharedMesh;
        Check(surface.normals[0].y > 0f, "Belt top surface faces upward");
        Tick(new GridPosition(3, 5), true);
        Tick(new GridPosition(3, 5));
        Tick(new GridPosition(3, 5), true);
        Check(!manager.IsDrawingConveyor && grid.TryGetBuildingAt(new GridPosition(5, 5), out _) &&
            !grid.TryGetBuildingAt(new GridPosition(4, 5), out _), "Double-click commits the projected tip without an extra turn");
        Check(grid.TryGetBuildingAt(new GridPosition(5, 2), out GameObject corner) && corner.GetComponent<Conveyor>().FlowType == Conveyor.ConveyorFlowType.TurnLeft, "Placed bend uses corner geometry and flow");
        ResetBuildings();

        manager.EnterBuildMode(conveyor);
        Tick(new GridPosition(8, 8)); Tick(new GridPosition(8, 8), true);
        Tick(new GridPosition(10, 10)); Tick(new GridPosition(10, 10), false, Key.Space);
        Check(!manager.IsDrawingConveyor && grid.TryGetBuildingAt(new GridPosition(10, 10), out _), "Space commits the live endpoint without another click");
        ResetBuildings();

        BuildingInstance obstacle = Place(storage, new GridPosition(12, 12), 0);
        manager.EnterBuildMode(conveyor);
        Tick(new GridPosition(10, 12)); Tick(new GridPosition(10, 12), true);
        Tick(new GridPosition(14, 12)); Tick(new GridPosition(14, 12), false, Key.Space);
        Check(manager.IsDrawingConveyor && !grid.TryGetBuildingAt(new GridPosition(10, 12), out _), "Blocked route rejects whole transaction");
        Object.DestroyImmediate(obstacle.gameObject);
        Tick(new GridPosition(14, 12)); Tick(new GridPosition(14, 12), false, Key.Space);
        Check(!manager.IsDrawingConveyor && grid.TryGetBuildingAt(new GridPosition(14, 12), out _), "Removing obstacle revalidates preview and permits commit");
        ResetBuildings();

        manager.EnterBuildMode(conveyor);
        Tick(new GridPosition(2, 2)); Tick(new GridPosition(2, 2), true);
        Tick(new GridPosition(5, 2)); Tick(new GridPosition(5, 2), true);
        Tick(new GridPosition(3, 2)); Tick(new GridPosition(3, 2), false, Key.Space);
        Check(!manager.IsDrawingConveyor && grid.TryGetBuildingAt(new GridPosition(5, 2), out _) &&
            !grid.TryGetBuildingAt(new GridPosition(6, 2), out _), "Space commits through the pin after straight retreat");
        ResetBuildings();

        manager.EnterBuildMode(conveyor);
        foreach (var point in new[] { new GridPosition(2, 2), new GridPosition(5, 2), new GridPosition(5, 5), new GridPosition(3, 5) })
        {
            Tick(point); Tick(point, true);
        }
        Tick(new GridPosition(3, 1)); Tick(new GridPosition(3, 1), false, Key.Space);
        Check(manager.IsDrawingConveyor && !grid.TryGetBuildingAt(new GridPosition(2, 2), out _), "Self-intersecting route never partially builds");
        manager.ExitCurrentMode();
        Check(!manager.IsDrawingConveyor && manager.ConveyorPreviewCells.Count == 0, "Cancel discards all planned cells");
        manager.EnterBuildMode(conveyor);
        Tick(new GridPosition(4, 4)); Tick(new GridPosition(4, 4), true); Tick(new GridPosition(6, 4));
        manager.EnterBuildMode(storage);
        Check(!manager.IsDrawingConveyor && !grid.TryGetBuildingAt(new GridPosition(4, 4), out _), "Changing hotbar selection discards unfinished route");
        manager.ExitCurrentMode();
    }

    private static async Task CheckTransport(int rotation)
    {
        GridPosition[] shape = { new(2, 2), new(3, 2), new(4, 2), new(4, 3), new(5, 3), new(6, 3) };
        GridPosition[] cells = shape.Select(p => RotateCell(p, rotation)).ToArray();
        List<Conveyor> belts = new List<Conveyor>();
        for (int i = 0; i < cells.Length; i++)
        {
            GridDirection output = i == cells.Length - 1 ? Direction(cells[i - 1], cells[i]) : Direction(cells[i], cells[i + 1]);
            GridDirection input = i == 0 ? GridDirectionUtility.Opposite(output) : Direction(cells[i], cells[i - 1]);
            Conveyor belt = Place(conveyor, cells[i], (int)output).GetComponent<Conveyor>();
            belt.Configure(input, output);
            Set(Get<object>(belt, "state"), "interval", 0.025f);
            belts.Add(belt);
        }
        BuildingInstance first = belts[0].GetComponent<BuildingInstance>();
        GridPosition entry = first.GetAdjacentCell(belts[0].InputSide);
        Check(belts[0].TryReceive(trasher, 1, new GridPosition(-10, -10)) == 0, "Wrong input rejected (rotation " + rotation + ")");
        Check(belts[0].TryReceive(trasher, 10, entry) == 1 && belts[0].TryReceive(trasher, 1, entry) == 0, "One item per belt even with legacy capacity 10");
        GameObject reusableVisual = Get<GameObject>(belts[0], "itemVisual");
        int remaining = 7;
        await Until(() =>
        {
            if (remaining > 0) remaining -= belts[0].TryReceive(trasher, 1, entry);
            return belts.All(b => b.StoredAmount == 1);
        }, 4f, "Backpressure fills upstream belts");
        Check(remaining + belts.Sum(b => b.StoredAmount) == 8, "Blocked transport conserves all items");
        await Task.Delay(80);
        Check(belts.Last().TransferProgress >= 0.99f, "Blocked last item waits at output");
        GridPosition destination = belts.Last().GetComponent<BuildingInstance>().GetAdjacentCell(belts.Last().OutputDirection);
        GridDirection flow = belts.Last().OutputDirection;
        if (flow == GridDirection.West) destination.x--;
        if (flow == GridDirection.South) destination.z--;
        ItemContainer receiver = Place(storage, destination, (int)flow).GetComponent<ItemContainer>();
        await Until(() =>
        {
            if (remaining > 0) remaining -= belts[0].TryReceive(trasher, 1, entry);
            return receiver.StoredAmount == 8;
        }, 4f, "Flow resumes after destination is placed");
        Check(remaining == 0 && belts.All(b => b.StoredAmount == 0), "Straight and both corner types deliver without loss");
        Check(Get<GameObject>(belts[0], "itemVisual") == reusableVisual && !reusableVisual.activeSelf, "Item visuals are reused, then hidden");
        ResetBuildings();
    }

    private static void CheckBuildingIndicators()
    {
        GameObject cameraObject = new GameObject("Test pointer camera", typeof(Camera));
        cameraObject.transform.SetParent(root.transform);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = 10f;
        camera.transform.SetPositionAndRotation(root.transform.position + new Vector3(10f, 20f, 10f), Quaternion.Euler(90f, 0f, 0f));
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.SetParent(root.transform);
        ground.transform.localPosition = new Vector3(10f, -0.05f, 10f);
        ground.transform.localScale = new Vector3(20f, 0.1f, 20f);
        GridMouseSelector selector = cameraObject.AddComponent<GridMouseSelector>();
        Set(selector, "mainCamera", camera);
        Set(selector, "gridSystem", grid);
        Set(selector, "groundLayerMask", (LayerMask)1);
        Set(manager, "mouseSelector", selector);
        Physics.SyncTransforms();
        foreach (string kind in new[] { "Miner", "MetalSeparatorMk1", "Container" })
        {
            BuildingDefinition definition = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_" + kind + ".asset");
            manager.EnterBuildMode(definition);
            for (int rotation = 0; rotation < 4; rotation++)
            {
                Vector3 screen = camera.WorldToScreenPoint(grid.GetCellCenterWorldPosition(new GridPosition(6, 6)));
                SetInput(new MouseState { position = screen }, rotation == 0 ? Key.None : Key.R);
                typeof(BuildingPlacementManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
                GameObject holograms = Get<GameObject>(manager, "previewRoot");
                PlacementDirectionIndicators indicators = holograms.GetComponentInChildren<PlacementDirectionIndicators>();
                MeshRenderer[] arrows = indicators.GetComponentsInChildren<MeshRenderer>();
                Check(arrows.Length == definition.InputPorts.Count + definition.OutputPorts.Count, kind + " has exactly its supported ports at rotation " + rotation);
                foreach (MeshRenderer arrow in arrows)
                    Check(Mathf.Abs(arrow.transform.position.y - (grid.transform.position.y + 0.065f)) < 0.001f, "Port triangle lies on the floor");
                if (kind == "Miner" || kind == "MetalSeparatorMk1" || kind == "Container")
                {
                    // 입력이 없는 생산 건물은 첫 삼각형부터 출력이다.
                    Transform output = indicators.transform.GetChild(definition.InputPorts.Count);
                    Check(Vector3.Dot(output.right, ConveyorGeometry.ToVector((GridDirection)rotation)) > 0.99f, "R rotates the output triangle with the building");
                    if (kind != "Miner")
                        Check(Vector3.Dot(indicators.transform.GetChild(0).right, output.right) > 0.99f, "Input triangle points inward; output points outward");
                }
                SetInput(new MouseState { position = screen });
            }
            SetInput(new MouseState(), Key.Escape);
            typeof(BuildingPlacementManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
            Check(!manager.IsBuildMode, "Escape leaves building placement");
        }
        Object.DestroyImmediate(cameraObject);
        Object.DestroyImmediate(ground);
    }

    private static async Task CheckProductionChain()
    {
        ResourceNode node = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Resources/PF_TrasherVein.prefab"), root.transform).GetComponent<ResourceNode>();
        node.Initialize(grid, new GridPosition(3, 10));
        await Task.Delay(30);
        BuildingDefinition minerDef = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_Miner.asset");
        BuildingDefinition processorDef = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_MetalSeparatorMk1.asset");
        Miner miner = Place(minerDef, new GridPosition(3, 10), 0, node).GetComponent<Miner>();

        for (int x = 4; x <= 7; x++)
        {
            GridDirection output = x == 7 ? GridDirection.North : GridDirection.East;
            Conveyor belt = Place(conveyor, new GridPosition(x, 10), (int)output).GetComponent<Conveyor>();
            belt.Configure(GridDirection.West, output);
            Set(Get<object>(belt, "state"), "interval", 0.025f);
        }
        Conveyor before = Place(conveyor, new GridPosition(7, 11), 3).GetComponent<Conveyor>();
        before.Configure(GridDirection.South, GridDirection.North);
        Set(Get<object>(before, "state"), "interval", 0.025f);
        RecipeProcessor processor = Place(processorDef, new GridPosition(6, 12), 3).GetComponent<RecipeProcessor>();
        Check(processor.TrySelectRecipe(1, processor.Definition.DefaultRecipe), "회전된 분리기의 중앙 출력 선택");
        float scale = Time.timeScale;
        try
        {
            Time.timeScale = 12f;
            Conveyor after = Place(conveyor, new GridPosition(7, 15), 3).GetComponent<Conveyor>();
            after.Configure(GridDirection.South, GridDirection.North);
            Set(Get<object>(after, "state"), "interval", 0.025f);
            ItemContainer receiver = Place(storage, new GridPosition(7, 16), 3).GetComponent<ItemContainer>();
            await Until(() => receiver.StoredAmount >= 2, 12f, "Miner -> corner belts -> rotated processor -> storage");
            Check(receiver.Slots[0].Item == processor.Recipe.OutputItem, "Production chain stores processed output");
        }
        finally
        {
            ResetBuildings();
            Time.timeScale = scale;
            Object.DestroyImmediate(node.gameObject);
        }
    }

    private static void Tick(GridPosition cell, bool click = false, Key key = Key.None)
    {
        mouse.MakeCurrent(); keyboard.MakeCurrent();
        MouseState state = new MouseState { position = new Vector2(300f, 300f) };
        if (click) state = state.WithButton(MouseButton.Left);
        SetInput(state, key);
        if (inputTrace.Count < 8) inputTrace.Add($"click={click}, enabled={mouse.enabled}, current={Mouse.current == mouse}, pressed={mouse.leftButton.isPressed}, edge={mouse.leftButton.wasPressedThisFrame}, update={InputState.currentUpdateType}, drawing={manager.IsDrawingConveyor}, cells={manager.ConveyorPreviewCells.Count}");
        typeof(BuildingPlacementManager).GetMethod("UpdateConveyorPlacement", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, new object[] { cell });
    }

    private static void SetInput(MouseState state, Key key = Key.None)
    {
        mouse.MakeCurrent(); keyboard.MakeCurrent();
        // Pipeline runs on the Editor update; explicitly pump the game's state buffer.
        typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
            null, new[] { typeof(InputUpdateType) }, null).Invoke(null, new object[] { InputUpdateType.Dynamic });
        // An unfocused Game view disables pointer devices. Feed only our virtual devices
        // through the public state API, without changing the project's focus policy.
        InputState.Change(mouse, state, InputUpdateType.Dynamic);
        InputState.Change(keyboard, key == Key.None ? new KeyboardState() : new KeyboardState(key), InputUpdateType.Dynamic);
    }

    private static BuildingInstance Place(BuildingDefinition definition, GridPosition origin, int rotation, ResourceNode resource = null)
    {
        Vector2Int size = rotation % 2 == 0 ? definition.Size : new Vector2Int(definition.Size.y, definition.Size.x);
        GameObject building = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, size), Quaternion.Euler(0f, rotation * 90f, 0f), root.transform);
        if (!grid.TryOccupy(origin, size, building)) throw new Exception("Test placement failed at " + origin);
        BuildingInstance instance = building.GetComponent<BuildingInstance>();
        instance.Initialize(grid, definition, origin, size, rotation, resource);
        return instance;
    }

    private static void ResetBuildings()
    {
        if (manager != null) manager.ExitCurrentMode();
        foreach (BuildingInstance building in BuildingInstance.ActiveInstances.ToArray())
            if (building != null && building.GridSystem == grid) Object.DestroyImmediate(building.gameObject);
    }

    private static GridPosition RotateCell(GridPosition cell, int rotation)
    {
        int x = cell.x, z = cell.z;
        for (int i = 0; i < rotation; i++) { int oldX = x; x = z; z = -oldX; }
        return new GridPosition(x + 8, z + 8);
    }
    private static GridDirection Direction(GridPosition a, GridPosition b) => a.x != b.x ? (b.x > a.x ? GridDirection.East : GridDirection.West) : (b.z > a.z ? GridDirection.North : GridDirection.South);
    private static async Task Until(Func<bool> condition, float seconds, string message)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < deadline) await Task.Delay(10);
        Check(condition(), message);
    }
    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) failures.Add(message);
    }
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
}
