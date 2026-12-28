// Run in Play Mode through Unity Pipeline. Uses isolated fixtures, never saves scene/assets.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class StackStorageUIVerification
{
    private static int checks;
    private static readonly List<string> failures = new();
    private static GameObject root;
    private static GridSystem grid;
    private static BuildingPlacementManager manager;
    private static BuildingDetailsUI ui;
    private static Mouse mouse;
    private static Keyboard keyboard;
    private static ItemDefinition trasher, ingot;
    private static BuildingDefinition storage, conveyor, processor;

    public static async Task<object> Run()
    {
        if (!Application.isPlaying) return new { error = "Play Mode required" };
        checks = 0; failures.Clear();
        var original = Object.FindAnyObjectByType<BuildingPlacementManager>();
        var originalMouse = Mouse.current; var originalKeyboard = Keyboard.current;
        var events = EventSystem.current;
        bool managerEnabled = original.enabled, eventsEnabled = events != null && events.enabled;
        ui = Object.FindAnyObjectByType<BuildingDetailsUI>();
        bool uiEnabled = ui.enabled;
        GridMouseSelector originalSelector = Get<GridMouseSelector>(ui, "mouseSelector");
        try
        {
            original.enabled = false; ui.enabled = false;
            if (events != null) events.enabled = false;
            // GridSystem uses absolute X/Z coordinates. Isolate the fixture above the main map.
            root = new GameObject("Stack storage UI verification (temporary)"); root.transform.position = Vector3.up * 100;
            grid = root.AddComponent<GridSystem>();
            storage = Asset<BuildingDefinition>("Buildings/BD_Container");
            conveyor = Asset<BuildingDefinition>("Buildings/BD_ConveyorBelt");
            processor = Asset<BuildingDefinition>("Buildings/BD_MetalSeparatorMk1");
            trasher = Object.Instantiate(Asset<ItemDefinition>("Items/ID_Trasher")); Set(trasher, "maxStack", 3);
            ingot = Object.Instantiate(Asset<ItemDefinition>("Items/ID_IronIngot")); Set(ingot, "maxStack", 7);
            mouse = InputSystem.AddDevice<Mouse>("StackTestMouse"); keyboard = InputSystem.AddDevice<Keyboard>("StackTestKeyboard");
            manager = root.AddComponent<BuildingPlacementManager>(); manager.enabled = false;
            Set(manager, "gridSystem", grid); Set(manager, "mouseSelector", originalSelector);
            Set(manager, "validMaterial", Get<Material>(original, "validMaterial"));
            Set(manager, "invalidMaterial", Get<Material>(original, "invalidMaterial"));
            CheckBufferLimits();
            CheckStorageStacksAndPorts();
            CheckSnapping();
            await CheckBuffersAndOutput();
            await CheckSelection(originalSelector);
        }
        catch (Exception error) { failures.Add(error.ToString()); }
        finally
        {
            ui.ClearSelection(); Set(Get<object>(ui, "selection"), "selector", originalSelector); ui.enabled = uiEnabled;
            if (manager != null) manager.ExitCurrentMode();
            if (root != null) Object.DestroyImmediate(root);
            if (trasher != null) Object.DestroyImmediate(trasher); if (ingot != null) Object.DestroyImmediate(ingot);
            if (mouse != null) InputSystem.RemoveDevice(mouse); if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (originalMouse != null && originalMouse.added) originalMouse.MakeCurrent();
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            original.enabled = managerEnabled; if (events != null) events.enabled = eventsEnabled;
        }
        return new { passed = failures.Count == 0, checks, failures = failures.ToArray() };
    }

    private static void CheckBufferLimits()
    {
        var buffer = new ItemBuffer();
        Check(buffer.Add(trasher, 100) == 3 && buffer.Amount == 3 && buffer.IsFull, "One buffer obeys item stack of 3");
        Check(buffer.Add(ingot, 1) == 0 && buffer.Add(trasher, 1) == 0, "Reject mixed and overflowing stack");
        Check(buffer.Remove(1) == 1 && buffer.CanAdd(trasher, 1) && !buffer.CanAdd(trasher, 2), "Exact remaining capacity");
        Check(buffer.Remove(100) == 2 && buffer.Item == null, "Empty slot releases its item type");
        Check(buffer.Add(ingot, 20) == 7 && buffer.Capacity == 7, "Reused slot adopts new item max stack");
        Check(buffer.Add(null, 1) == 0 && buffer.Add(ingot, -1) == 0, "Reject invalid amounts and null items");
    }

    private static void CheckStorageStacksAndPorts()
    {
        for (int rotation = 0; rotation < 4; rotation++)
        {
            var building = Place(storage, new GridPosition(5, 5), rotation);
            var warehouse = building.GetComponent<ItemContainer>();
            foreach (GridDirection side in Enum.GetValues(typeof(GridDirection)))
                if (side != building.InputDirection)
                    Check(warehouse.TryReceive(trasher, 1, building.GetAdjacentCell(side)) == 0, "Storage rejects non-input side " + rotation + "/" + side);
            GridPosition source = building.GetAdjacentCell(building.InputDirection);
            Check(warehouse.TryReceive(trasher, 5, source) == 5, "Fill two stacks");
            Check(warehouse.Slots[0].Amount == 3 && warehouse.Slots[1].Amount == 2, "Stack partition is 3 + 2");
            Check(warehouse.TryReceive(ingot, 8, source) == 8 && warehouse.Slots[2].Amount == 7 && warehouse.Slots[3].Amount == 1, "Mixed item types keep individual capacities");
            Check(warehouse.TryReceive(trasher, 2, source) == 2 && warehouse.Slots[1].Amount == 3 && warehouse.Slots[4].Amount == 1, "Top up existing stack before allocating another");
            Check(warehouse.TryReceive(trasher, int.MaxValue, source) == 17, "Accept only available capacity across remaining slots");
            Check(warehouse.UsedSlotCount == 10 && warehouse.SlotCount == 10, "Exactly 10 slots");
            Check(warehouse.TryReceive(trasher, 1, source) == 0 && warehouse.TryReceive(ingot, 6, source) == 6, "Full inventory still accepts matching partial stacks");
            Check(warehouse.StoredAmount == 38 && warehouse.Slots.All(s => s.Amount <= s.Item.MaxStack), "No item loss or stack overflow");
            warehouse.Slots[0].Remove(3);
            warehouse.Slots[3].Remove(1);
            Check(warehouse.TryReceive(ingot, 1, source) == 1 && warehouse.Slots[0].Item == ingot &&
                warehouse.Slots[3].Amount == 6, "Earlier empty slot precedes a later partial stack");
            Object.DestroyImmediate(building.gameObject);
        }
    }

    private static void CheckSnapping()
    {
        foreach (BuildingDefinition definition in new[] { storage, processor, conveyor, Asset<BuildingDefinition>("Buildings/BD_Miner") })
        for (int rotation = 0; rotation < 4; rotation++)
        {
            var source = Place(definition, new GridPosition(8, 8), rotation);
            GridDirection direction = (GridDirection)rotation;
            if (source.TryGetComponent(out Conveyor belt)) belt.Configure(GridDirectionUtility.Opposite(direction), direction);
            manager.EnterBuildMode(conveyor);
            int manual = (rotation + 1) % 4;
            Set(manager, "rotationSteps", manual);
            GridPosition cursor = source.GetAdjacentCell(direction);
            Tick(cursor);
            Check(manager.IsConveyorSnapped && manager.ConveyorPreviewDirection == direction, "Snap to rotated " + definition.name + " output " + rotation);
            Tick(new GridPosition(1, 1));
            Check(!manager.IsConveyorSnapped && manager.ConveyorPreviewDirection == (GridDirection)manual, "Moving away restores manual rotation");
            Tick(source.GetAdjacentCell(source.InputDirection));
            Check(!manager.IsConveyorSnapped, "Input face does not attract a belt");
            Tick(cursor); Tick(cursor, true); Tick(cursor);
            Set(manager, "routeRotationSteps", (int)GridDirectionUtility.Opposite(direction));
            Tick(cursor);
            Check(!manager.TryCompleteConveyor(), "A single snapped segment cannot reverse into its fixed input");
            Set(manager, "routeRotationSteps", rotation);
            var path = Get<ConveyorPath>(manager, "conveyorPath");
            GridPosition turn = GridDirectionUtility.ToOffset(GridDirectionUtility.Rotate(direction, 1));
            Tick(new GridPosition(cursor.x + turn.x, cursor.z + turn.z));
            Check(path.InputSide(0, direction) == GridDirectionUtility.Opposite(direction), "Snapped first input remains attached through a corner");
            Check(!manager.IsConveyorSnapped && manager.IsDrawingConveyor, "Drawing locks start rather than re-snapping pointer");
            manager.ExitCurrentMode();
            Object.DestroyImmediate(source.gameObject);
        }
        var locked = new ConveyorPath(); locked.Begin(new GridPosition(4, 4), GridDirection.West);
        locked.BuildPreview(new GridPosition(3, 4), true); Check(!locked.IsSimple, "Reject a route reversing into its own input");
        locked.Clear(); locked.Begin(new GridPosition(4, 4)); locked.BuildPreview(new GridPosition(3, 4), true);
        Check(locked.IsSimple, "Cancelled input lock does not leak into next route");
    }

    private static async Task CheckBuffersAndOutput()
    {
        var warehouse = Place(storage, new GridPosition(3, 5), 0).GetComponent<ItemContainer>();
        GridPosition input = warehouse.GetComponent<BuildingInstance>().GetAdjacentCell(GridDirection.West);
        var actualTrasher = Asset<ItemDefinition>("Items/ID_Trasher");
        var actualIngot = Asset<ItemDefinition>("Items/ID_IronIngot");
        warehouse.TryReceive(actualIngot, 10, input); warehouse.TryReceive(actualTrasher, 10, input);
        var separator = Place(processor, new GridPosition(5, 4), 0).GetComponent<RecipeProcessor>();
        Check(separator.TrySelectRecipe(0, separator.Definition.DefaultRecipe), "철 주괴 제작법 선택");
        await Task.Delay(250);
        // 컨테이너는 컨베이어 없이 바로 옆의 금속 분리기로 트래셔를 출고하지 않는다.
        Check(separator.Inputs[0].Amount == 0 && warehouse.Slots[0].Item == actualIngot && warehouse.StoredAmount == 20,
            "Container keeps both batches when there is no outgoing conveyor");
        var output = separator.GetOutput(0);
        output.Add(actualIngot, int.MaxValue);
        int accepted = separator.TryReceive(actualTrasher, int.MaxValue, new GridPosition(4, 5));
        Check(separator.Inputs[0].Amount == actualTrasher.MaxStack && output.Amount == actualIngot.MaxStack, "Both processor buffers use item limits");
        int before = separator.Inputs[0].Amount;
        Tick(separator, Time.deltaTime);
        Check(separator.GetProgress(0) == 0f && separator.Inputs[0].Amount == before && output.Amount == actualIngot.MaxStack, "Full output blocks processing without consuming input");
        Check(Mathf.Approximately(separator.ProcessingRate, separator.Recipe.OutputAmount / separator.Recipe.ProcessingTime), "UI rate uses output quantity per second");
        ui.SelectBuilding(separator.GetComponent<BuildingInstance>());
        var production = ui.GetComponentInChildren<ProductionDetailsUI>();
        Check(Get<TMP_Text>(production, "inputName").text == actualTrasher.ItemName && Get<TMP_Text>(production, "outputName").text == actualIngot.ItemName, "RecipeProcessor displays both recipe item types");
        Check(Get<TMP_Text>(production, "inputCount").text == "100 / 100" && Get<TMP_Text>(production, "outputCount").text == "100 / 100", "RecipeProcessor displays both real buffers");
        ui.ClearSelection();
        Object.DestroyImmediate(warehouse.gameObject); Object.DestroyImmediate(separator.gameObject);

        var node = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Resources/PF_TrasherVein.prefab"), root.transform).GetComponent<ResourceNode>();
        node.Initialize(grid, new GridPosition(3, 3)); Set(node, "infinite", false); Set(node, "remainingAmount", 1000);
        var miner = Place(Asset<BuildingDefinition>("Buildings/BD_Miner"), new GridPosition(3, 3), 0, node).GetComponent<Miner>();
        await Task.Delay(60);
        Tick(miner, 500f);
        Check(miner.StoredAmount == actualTrasher.MaxStack && miner.OutputCapacity == actualTrasher.MaxStack, "Miner holds exactly one item stack");
        Check(node.State.Remaining == 1000 - actualTrasher.MaxStack, "Full miner does not consume excess resource");
        ui.SelectBuilding(miner.GetComponent<BuildingInstance>()); ui.RefreshView();
        production = ui.GetComponentInChildren<ProductionDetailsUI>();
        Check(Get<TMP_Text>(production, "outputName").text == actualTrasher.ItemName && Get<TMP_Text>(production, "outputCount").text.Contains("100 / 100"), "Miner detail contains actual mineral and buffer count");
        ui.ClearSelection(); Object.DestroyImmediate(miner.gameObject); Object.DestroyImmediate(node.gameObject);
    }

    private static async Task CheckSelection(GridMouseSelector originalSelector)
    {
        var warehouse = Place(storage, new GridPosition(10, 10), 0);
        var contents = warehouse.GetComponent<ItemContainer>();
        contents.TryReceive(trasher, 8, warehouse.GetAdjacentCell(GridDirection.West));
        ui.SelectBuilding(warehouse);
        Check(ui.IsOpen && ui.SelectedBuilding == warehouse, "Selecting building opens details");
        Check(ui.StorageSlots.Count(s => s.gameObject.activeSelf) == 10 && ui.StorageSlots[0].Amount == 3 && ui.StorageSlots[2].Amount == 2, "UI binds all 10 real inventory slots");
        var container = Get<ContainerDetailsUI>(ui, "containerPanel");
        var layout = container.GetComponentInChildren<GridLayoutGroup>();
        Check(layout.constraintCount == 5 && layout.constraint == GridLayoutGroup.Constraint.FixedColumnCount &&
            layout.startCorner == GridLayoutGroup.Corner.UpperLeft && layout.startAxis == GridLayoutGroup.Axis.Horizontal,
            "Inventory fills 5 columns from the top left");
        // Graphic depth/raycast registration is assigned by the next Canvas render.
        await Task.Delay(30);
        Canvas.ForceUpdateCanvases();
        var cells = ui.StorageSlots.Select(s => (RectTransform)s.transform).ToArray();
        Check(cells.All(s => s.rect.size == new Vector2(70, 70)) &&
            cells[4].anchoredPosition - cells[0].anchoredPosition == new Vector2(358, 0) &&
            cells[5].anchoredPosition - cells[0].anchoredPosition == new Vector2(0, -90),
            "Empty slots keep the same size and row spacing");
        Check(cells[0].Find("Quantity").GetComponent<TMP_Text>().text == "3" &&
            !cells[3].Find("Quantity").gameObject.activeSelf && !cells[3].Find("ItemIcon").GetComponent<Image>().enabled,
            "Only occupied cells display icons and stack counts");
        Check(ui.GetComponent<BuildingSelectionOutline>().ShellCount > 0, "Green outline shells exist for selected building");
        var hits = new List<RaycastResult>();
        var panel = Get<RectTransform>(container, "panel");
        var pointOnPanel = RectTransformUtility.WorldToScreenPoint(null, panel.TransformPoint(panel.rect.center));
        var raycastEvents = Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
        raycastEvents.RaycastAll(new PointerEventData(raycastEvents) { position = pointOnPanel }, hits);
        Check(hits.Any(h => h.gameObject.transform.IsChildOf(panel)), "Details panel blocks clicks from reaching the world");
        var popup = (RectTransform)container.transform.Find("ItemTooltip");
        var pointer = new PointerEventData(raycastEvents) { position = RectTransformUtility.WorldToScreenPoint(null, cells[3].position) };
        hits.Clear();
        raycastEvents.RaycastAll(pointer, hits);
        Check(hits.Count > 0 && hits[0].gameObject == cells[3].gameObject, "Slot receives pointer events");
        ExecuteEvents.Execute(cells[3].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        Check(!popup.gameObject.activeSelf, "Empty slots have no tooltip");
        contents.TryReceive(ingot, 2, warehouse.GetAdjacentCell(GridDirection.West)); ui.RefreshView();
        Check(ui.StorageSlots[3].Item == ingot && ui.StorageSlots[3].Amount == 2, "Inventory refresh reflects new item type");
        Check(popup.gameObject.activeSelf && popup.GetComponentInChildren<TMP_Text>().text == ingot.ItemName,
            "Stationary pointer shows only the newly arrived item name");
        var initial = popup.position;
        pointer.position += Vector2.right * 5;
        ExecuteEvents.Execute(cells[3].gameObject, pointer, ExecuteEvents.pointerMoveHandler);
        Check(popup.position.x > initial.x && popup.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
            "Name follows pointer without intercepting it");
        contents.Slots[3].Remove(2); ui.RefreshView();
        Check(!popup.gameObject.activeSelf, "Tooltip closes when the last item leaves");
        ExecuteEvents.Execute(cells[3].gameObject, pointer, ExecuteEvents.pointerExitHandler);
        ExecuteEvents.Execute(cells[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        Check(popup.gameObject.activeSelf && popup.GetComponentInChildren<TMP_Text>().text == trasher.ItemName, "Hover displays item name");
        ExecuteEvents.Execute(cells[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Check(!popup.gameObject.activeSelf, "Pointer exit hides tooltip");
        Get<UnityEngine.UI.Button>(container, "close").onClick.Invoke();
        Check(!ui.IsOpen && ui.GetComponent<BuildingSelectionOutline>().ShellCount == 0, "Close button removes panel and outline");

        // Exercise world picking through the same virtual pointer input as the game.
        var cameraObject = new GameObject("Picking camera", typeof(Camera), typeof(GridMouseSelector));
        cameraObject.transform.SetParent(root.transform, false);
        var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.orthographic = true; camera.orthographicSize = 10;
        camera.transform.SetPositionAndRotation(root.transform.position + new Vector3(10, 20, 10), Quaternion.Euler(90, 0, 0));
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.transform.SetParent(root.transform, false);
        ground.transform.localPosition = new Vector3(10, -0.05f, 10); ground.transform.localScale = new Vector3(20, 0.1f, 20);
        var selector = cameraObject.GetComponent<GridMouseSelector>(); Set(selector, "mainCamera", camera); Set(selector, "gridSystem", grid); Set(selector, "groundLayerMask", (LayerMask)1);
        Set(selector, "maxRayDistance", 40f);
        Set(Get<object>(ui, "selection"), "selector", selector); Physics.SyncTransforms();
        Vector2 point = camera.WorldToScreenPoint(warehouse.transform.position);
        Input(new MouseState { position = point }); Input(new MouseState { position = point }.WithButton(MouseButton.Left)); Invoke(ui, "Update");
        Check(ui.SelectedBuilding == warehouse && !ui.IsOpen, "World left-click selects building");
        Input(new MouseState { position = point }); Input(new MouseState { position = point }.WithButton(MouseButton.Left)); Invoke(ui, "Update");
        Check(ui.SelectedBuilding == warehouse && ui.IsOpen, "Double-click opens container details");
        Input(new MouseState { position = camera.WorldToScreenPoint(grid.GetCellCenterWorldPosition(new GridPosition(1, 1))) });
        Check(selector.TryGetMouseGridPosition(out var empty) && empty.x == 1 && empty.z == 1 &&
            !selector.TryGetMouseBuilding(out _), "Pointer hits empty test ground");
        Input(new MouseState { position = camera.WorldToScreenPoint(grid.GetCellCenterWorldPosition(new GridPosition(1, 1))) }.WithButton(MouseButton.Left)); Invoke(ui, "Update");
        Check(!ui.IsOpen, "Empty ground click deselects building");
        ui.SelectBuilding(warehouse); Object.DestroyImmediate(warehouse.gameObject);
        Input(new MouseState()); Invoke(ui, "Update");
        Check(!ui.IsOpen && ui.GetComponent<BuildingSelectionOutline>().ShellCount == 0, "Demolished selection safely clears UI and meshes");
        await Task.Delay(50);
    }

    private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/ScriptableObjects/" + path + ".asset");
    private static BuildingInstance Place(BuildingDefinition definition, GridPosition origin, int rotation, ResourceNode node = null)
    {
        var size = rotation % 2 == 0 ? definition.Size : new Vector2Int(definition.Size.y, definition.Size.x);
        var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, size), Quaternion.Euler(0, rotation * 90, 0), root.transform);
        if (!grid.TryOccupy(origin, size, go)) throw new Exception("Fixture collision " + origin);
        var instance = go.GetComponent<BuildingInstance>(); instance.Initialize(grid, definition, origin, size, rotation, node); return instance;
    }
    private static void Tick(GridPosition cell, bool click = false)
    {
        var state = new MouseState { position = new Vector2(900, 500) }; if (click) state = state.WithButton(MouseButton.Left);
        Input(state); typeof(BuildingPlacementManager).GetMethod("UpdateConveyorPlacement", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, new object[] { cell });
    }
    private static void Input(MouseState state)
    {
        mouse.MakeCurrent(); keyboard.MakeCurrent();
        typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(InputUpdateType) }, null).Invoke(null, new object[] { InputUpdateType.Dynamic });
        InputState.Change(mouse, state, InputUpdateType.Dynamic); InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
    }
    private static void Tick(Component view, float seconds) =>
        typeof(BuildingState).GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(view.GetComponent<BuildingInstance>().State, new object[] { seconds });
    private static void Invoke(object target, string name) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, null);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
    private static void Check(bool passed, string message) { checks++; if (!passed) failures.Add(message); }
}
