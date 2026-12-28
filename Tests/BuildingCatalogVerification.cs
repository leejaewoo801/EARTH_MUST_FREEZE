using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BuildingCatalogVerification
{
    private static int checks;
    private static readonly List<string> failures = new();
    private static Mouse mouse;
    private static Keyboard keyboard;
    public static async Task<object> Run()
    {
        if (!Application.isPlaying) return new { error = "Play Mode required" };
        checks = 0; failures.Clear();
        var ui = Object.FindAnyObjectByType<BuildingCatalogUI>();
        var bar = Object.FindAnyObjectByType<HotbarUI>();
        var manager = Object.FindAnyObjectByType<BuildingPlacementManager>();
        var details = Object.FindAnyObjectByType<BuildingDetailsUI>();
        var camera = Object.FindAnyObjectByType<FactoryCameraController>();
        var events = EventSystem.current;
        bool uiEnabled = ui.enabled, managerEnabled = manager.enabled, detailsEnabled = details.enabled, cameraEnabled = camera.enabled, eventsEnabled = events.enabled;
        var originalMouse = Mouse.current; var originalKeyboard = Keyboard.current;
        var bindings = manager.Hotbar.Select(s => s.building).ToArray();
        var originalCatalog = ui.Catalog;
        BuildingCatalog expanded = null;
        GameObject fixture = null;
        try
        {
            ui.Close(); ui.enabled = false; manager.enabled = false; details.enabled = false; camera.enabled = false; events.enabled = false;
            mouse = InputSystem.AddDevice<Mouse>("CatalogTestMouse"); keyboard = InputSystem.AddDevice<Keyboard>("CatalogTestKeyboard");
            var buildings = originalCatalog.Entries.Select(e => e.building)
                .Where(b => b.PlayerBuildable && manager.IsUnlocked(b)).OrderBy(b => b.Kind).ThenBy(b => b.ID).ToArray();
            Check(manager.Hotbar.Length == 10 && bar.Slots.Count == 10, "Ten quickslots exist in both model and HUD");
            for (int i = 0; i < 10; i++)
            {
                Check(manager.Hotbar[i].key == BuildingPlacementManager.HotbarKey(i), "Quickslot key mapping " + i);
                Check(Get<TMPro.TMP_Text>(bar.Slots[i], "keyText").text == (i == 9 ? "0" : (i + 1).ToString()), "Quickslot number label " + i);
            }
            Check(ui.Entries.Select(e => e.Building).SequenceEqual(buildings) && buildings.All(b => originalCatalog.Preview(b) != null),
                "Only unlocked buildings appear in category order with thumbnails");
            Input(Key.B); Invoke(ui, "Update");
            Check(ui.IsOpen && manager.UIBlocksInput, "B opens catalog and blocks world controls");
            Input(); Input(Key.Digit1); Invoke(manager, "Update"); Check(!manager.IsBuildMode, "Catalog prevents number keys from starting unintended construction");
            Input(); Input(Key.B); Invoke(ui, "Update"); Check(!ui.IsOpen && !manager.UIBlocksInput, "B closes catalog");
            Get<UnityEngine.UI.Button>(ui, "toggleButton").onClick.Invoke(); Check(ui.IsOpen, "Bottom-right button opens catalog");
            await Task.Delay(30); Canvas.ForceUpdateCanvases();
            var window = Get<RectTransform>(ui, "window");
            var header = Get<DraggableUIPanel>(ui, "titleBar");
            var start = window.anchoredPosition;
            var drag = new PointerEventData(events) { pointerId = -1, button = PointerEventData.InputButton.Left, position = Center(header.transform) };
            var headerHits = new List<RaycastResult>();
            events.RaycastAll(drag, headerHits);
            Check(headerHits.Count > 0 && ExecuteEvents.GetEventHandler<IDragHandler>(headerHits[0].gameObject) == header.gameObject, "Title bar receives drag events");
            ExecuteEvents.Execute(header.gameObject, drag, ExecuteEvents.beginDragHandler);
            drag.position += new Vector2(44, -30);
            ExecuteEvents.Execute(header.gameObject, drag, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(header.gameObject, drag, ExecuteEvents.endDragHandler);
            Check(window.anchoredPosition != start && !header.IsDragging, "Dragging the title bar moves the window and releases it");
            Get<UnityEngine.UI.Button>(ui, "closeButton").onClick.Invoke();
            Check(!ui.IsOpen, "Catalog close button works independently of the drag handle");
            ui.Open();
            Check(Vector2.Distance(start, window.anchoredPosition) < 0.01f, "Reopening restores the initial catalog position");

            var list = Get<ScrollRect>(ui, "scroll");
            Check(list.content.Cast<Transform>().Count(t => t.gameObject.activeSelf && t.name.EndsWith("Group")) ==
                buildings.Select(b => b.Kind).Distinct().Count(), "Only groups with unlocked entries are visible");
            var group = list.content.Find("ProcessingGroup").GetComponent<UnityEngine.UI.Button>();
            var processing = ui.Entries.First(e => e.Building.Kind == BuildingKind.Processing);
            var arrow = group.transform.Find("Arrow");
            var arrowCenter = Center(arrow);
            var height = list.content.rect.height;
            group.onClick.Invoke();
            Check(!processing.gameObject.activeSelf && ui.Entries[0].gameObject.activeSelf && list.content.rect.height < height, "Collapsing a category shortens the list");
            Check(Vector2.Distance(arrowCenter, Center(arrow)) < 0.1f && arrow.up.y < 0, "Collapsed arrow points down in place");
            group.onClick.Invoke();
            Check(Vector2.Distance(arrowCenter, Center(arrow)) < 0.1f && arrow.up.y > 0, "Expanded arrow points up in place");
            Check(processing.gameObject.activeSelf && Mathf.Approximately(list.content.rect.height, height), "Expanding restores category rows");
            drag.position = Center(processing.transform);
            ExecuteEvents.Execute(processing.gameObject, drag, ExecuteEvents.pointerClickHandler);
            Check(Get<TMPro.TMP_Text>(ui, "buildingName").text == originalCatalog.DisplayName(processing.Building)
                && Get<UnityEngine.UI.Image>(ui, "modelImage").sprite == originalCatalog.Preview(processing.Building)
                && !string.IsNullOrEmpty(Get<TMPro.TMP_Text>(ui, "description").text), "Left click updates the building name, image and description");
            var pointer = new PointerEventData(events) { pointerId = -1, button = PointerEventData.InputButton.Right, position = Center(ui.Entries[0].transform) };
            ExecuteEvents.Execute(ui.Entries[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Check(ui.IsContextOpen, "Right click opens building actions");
            var title = Get<RectTransform>(ui, "contextMenu").GetChild(0).GetComponent<TMPro.TMP_Text>();
            Check(title != null && title.text == originalCatalog.DisplayName(ui.Entries[0].Building) &&
                !title.raycastTarget && title.GetComponentInParent<Button>() == null, "Read-only catalog action title");
            var hits = new List<RaycastResult>(); pointer.position = Center(bar.Slots[9].transform); pointer.button = PointerEventData.InputButton.Left;
            await Task.Delay(30); Canvas.ForceUpdateCanvases(); events.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && hits[0].gameObject.GetComponent<CatalogContextDismiss>() != null, "Outside-click shield covers even the quickbar");
            if (hits.Count > 0) ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
            Check(!ui.IsContextOpen && ui.IsOpen, "Click outside dismisses only context menu");
            ui.ShowContext(buildings[1], Center(ui.Entries[1].transform));
            Get<UnityEngine.UI.Button>(ui, "buildButton").onClick.Invoke();
            Check(!ui.IsOpen && manager.SelectedBuilding == buildings[1] && manager.IsBuildMode, "Build action closes catalog and selects construction");
            manager.ExitCurrentMode(); ui.Open();
            ui.ShowContext(buildings[2], Center(ui.Entries[2].transform)); Get<UnityEngine.UI.Button>(ui, "assignButton").onClick.Invoke();
            Check(ui.PendingAssignment == buildings[2] && !ui.IsContextOpen, "Quickslot action enters slot selection");
            bar.Slots[4].OnPointerClick(new PointerEventData(events) { button = PointerEventData.InputButton.Left });
            Check(manager.Hotbar[4].building == buildings[2] && bar.Slots[4].Building == buildings[2] && ui.PendingAssignment == null && ui.IsOpen, "Click assigns a slot without constructing");
            ui.ShowContext(buildings[3], Vector2.one * 300); ui.BeginAssignment();
            Input(); Input(Key.Digit0); Invoke(ui, "Update"); Invoke(manager, "Update");
            Check(manager.Hotbar[9].building == buildings[3] && !manager.IsBuildMode && ui.PendingAssignment == null, "0 assigns the tenth slot while world keys stay blocked");
            var direct = buildings.Where(b => b is not LogisticsBuildingDefinition { Type: LogisticsType.CargoPipe }).ToArray();
            for (int i = 0; i < 10; i++)
            {
                ui.Close(); manager.AssignHotbar(i, direct[i % direct.Length]);
                Input(); Input(BuildingPlacementManager.HotbarKey(i)); Invoke(manager, "Update");
                Check(manager.IsBuildMode && manager.SelectedBuilding == direct[i % direct.Length], "Assigned hotkey activates correct building " + i);
                manager.ExitCurrentMode();
            }
            ui.Open(); Input();
            var entry = ui.Entries[0];
            pointer = new PointerEventData(events) { pointerId = -1, button = PointerEventData.InputButton.Left, position = Center(entry.transform), pointerDrag = entry.gameObject };
            ExecuteEvents.Execute(entry.gameObject, pointer, ExecuteEvents.beginDragHandler);
            Check(Get<RectTransform>(ui, "dragGhost").gameObject.activeSelf, "Dragging a card displays a building ghost");
            pointer.position = Center(bar.Slots[6].transform); ExecuteEvents.Execute(entry.gameObject, pointer, ExecuteEvents.dragHandler);
            hits.Clear(); events.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && ExecuteEvents.GetEventHandler<IDropHandler>(hits[0].gameObject) == bar.Slots[6].gameObject, "Hotbar is reachable above the open window backdrop");
            ExecuteEvents.Execute(bar.Slots[6].gameObject, pointer, ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(entry.gameObject, pointer, ExecuteEvents.endDragHandler);
            Check(manager.Hotbar[6].building == entry.Building && !Get<RectTransform>(ui, "dragGhost").gameObject.activeSelf, "Drag/drop updates binding and hides ghost");
            var beforeCancel = manager.Hotbar.Select(s => s.building).ToArray();
            ExecuteEvents.Execute(entry.gameObject, pointer, ExecuteEvents.beginDragHandler); ExecuteEvents.Execute(entry.gameObject, pointer, ExecuteEvents.endDragHandler);
            Check(beforeCancel.SequenceEqual(manager.Hotbar.Select(s => s.building)), "Cancelled drag changes no quickslot");
            float distance = Get<float>(camera, "distance"); Input(Key.None, new Vector2(0, 120)); Invoke(camera, "Update");
            Check(Mathf.Approximately(distance, Get<float>(camera, "distance")), "Scrolling catalog does not zoom game camera");

            expanded = Object.Instantiate(originalCatalog);
            Set(expanded, "entries", Enumerable.Range(0, 15).Select(i => new BuildingCatalog.Entry { building = buildings[i % buildings.Length], displayName = "확장 건물 " + i, preview = originalCatalog.Preview(buildings[i % buildings.Length]) }).ToArray());
            Set(ui, "catalog", expanded); ui.RebuildEntries();
            await Task.Delay(50); Canvas.ForceUpdateCanvases();
            var scroll = Get<ScrollRect>(ui, "scroll");
            Check(ui.Entries.Count == 15 && scroll.content.rect.height > scroll.viewport.rect.height, "Building rows grow the scrollable list");
            scroll.verticalNormalizedPosition = 1;
            var wheel = new PointerEventData(events) { position = Center(scroll.viewport), scrollDelta = new Vector2(0, -5) };
            ExecuteEvents.Execute(scroll.gameObject, wheel, ExecuteEvents.scrollHandler);
            await Task.Delay(30);
            Check(scroll.verticalNormalizedPosition < 0.99f, "Mouse wheel scrolls expanded building list");
            Check(scroll.viewport.GetComponent<RectMask2D>() != null, "Viewport clips off-screen cards");
            Set(ui, "catalog", originalCatalog); ui.RebuildEntries(); ui.Close();

            fixture = new GameObject("Catalog details reset test (temporary)"); fixture.transform.position = new Vector3(1000, 0, 1000);
            var grid = fixture.AddComponent<GridSystem>(); var definition = buildings[2]; var origin = new GridPosition(3, 3);
            var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, definition.Size), Quaternion.identity, fixture.transform);
            var building = go.GetComponent<BuildingInstance>(); grid.TryOccupy(origin, definition.Size, go); building.Initialize(grid, definition, origin, definition.Size, 0, null);
            details.SelectBuilding(building);
            var panel = (RectTransform)details.GetComponentInChildren<FacilityDetailsUI>().transform;
            var initial = Get<Vector2>(details, "initialPanelPosition");
            panel.anchoredPosition += new Vector2(240, 100); details.ClearSelection(); details.SelectBuilding(building);
            Check(Vector2.Distance(panel.anchoredPosition, initial) < 0.01f, "Closing and reopening details restores authored initial position");
            panel.Find("Close").GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); details.SelectBuilding(building);
            Check(Vector2.Distance(panel.anchoredPosition, initial) < 0.01f, "Close button also resets position on next open");
            details.ClearSelection();
        }
        catch (Exception e) { failures.Add(e.ToString()); }
        finally
        {
            Set(ui, "catalog", originalCatalog); ui.RebuildEntries(); ui.Close(); manager.ExitCurrentMode(); details.ClearSelection();
            for (int i = 0; i < bindings.Length; i++) manager.AssignHotbar(i, bindings[i]);
            if (expanded != null) Object.DestroyImmediate(expanded); if (fixture != null) Object.DestroyImmediate(fixture);
            if (mouse != null) InputSystem.RemoveDevice(mouse); if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (originalMouse != null && originalMouse.added) originalMouse.MakeCurrent(); if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            ui.enabled = uiEnabled; manager.enabled = managerEnabled; details.enabled = detailsEnabled; camera.enabled = cameraEnabled; events.enabled = eventsEnabled;
        }
        return new { passed = failures.Count == 0, checks, failures = failures.ToArray() };
    }
    private static Vector2 Center(Transform t) { var r = (RectTransform)t; return RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(r.rect.center)); }
    private static void Input(Key key = Key.None, Vector2 scroll = default)
    {
        mouse.MakeCurrent(); keyboard.MakeCurrent();
        typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(InputUpdateType) }, null).Invoke(null, new object[] { InputUpdateType.Dynamic });
        InputState.Change(mouse, new MouseState { position = new Vector2(800, 500), scroll = scroll }, InputUpdateType.Dynamic);
        InputState.Change(keyboard, key == Key.None ? new KeyboardState() : new KeyboardState(key), InputUpdateType.Dynamic);
    }
    private static void Invoke(object target, string field) => target.GetType().GetMethod(field, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Check(bool pass, string message) { checks++; if (!pass) failures.Add(message); }
}
