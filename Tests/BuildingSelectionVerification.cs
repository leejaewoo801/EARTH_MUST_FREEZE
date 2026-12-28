using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Unity Pipeline / GameCore / Play Mode
public static class BuildingSelectionVerification
{
    public static object Run()
    {
        var manager = Object.FindAnyObjectByType<BuildingPlacementManager>();
        var ui = Object.FindAnyObjectByType<BuildingDetailsUI>();
        var camera = Object.FindAnyObjectByType<FactoryCameraController>();
        if (!Application.isPlaying || manager.IsPlacementMode || manager.UIBlocksInput || ui.HasSelection)
            throw new InvalidOperationException("Run from a fresh GameCore play session.");
        var grid = Object.FindAnyObjectByType<GridMouseSelector>().Grid;
        var delete = Object.FindAnyObjectByType<BuildingCatalogUI>().transform.Find("ConfirmDemolition").GetComponent<Button>();
        var menu = (RectTransform)ui.transform.Find("BuildingContextMenu");
        var events = EventSystem.current;
        var oldMouse = Mouse.current;
        var oldKeyboard = Keyboard.current;
        var mouse = InputSystem.AddDevice<Mouse>("SelectionMouse");
        var keys = InputSystem.AddDevice<Keyboard>("SelectionKeyboard");
        var fixtures = new List<BuildingInstance>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var yaw = camera.GetType().GetField("yaw", flags);
        var previousYaw = yaw.GetValue(camera);
        var originalPosition = camera.transform.position;
        var input = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic, null,
            new[] { typeof(InputUpdateType) }, null);
        int checks = 0;
        void Check(bool ok, string step)
        {
            if (!ok) throw new Exception(step);
            checks++;
        }

        BuildingInstance Place(int x, int slot, int rotation = 0)
        {
            var definition = manager.Hotbar[slot].building;
            var origin = new GridPosition(x, 10);
            var size = definition.GetRotatedSize(rotation);
            Check(grid.CanPlace(origin, size), "Free test site");
            var obj = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, size),
                Quaternion.Euler(0, rotation * 90, 0));
            var b = obj.GetComponent<BuildingInstance>();
            fixtures.Add(b);
            grid.TryOccupy(origin, size, obj);
            b.Initialize(grid, definition, origin, size, rotation, null);
            return b;
        }

        void Frame(Vector2 point, MouseButton? button = null, Key key = Key.None)
        {
            mouse.MakeCurrent();
            keys.MakeCurrent();
            input.Invoke(null, new object[] { InputUpdateType.Dynamic });
            var state = new MouseState { position = point };
            if (button.HasValue) state = state.WithButton(button.Value);
            InputState.Change(mouse, state, InputUpdateType.Dynamic);
            InputState.Change(keys, key == Key.None ? new KeyboardState() : new KeyboardState(key), InputUpdateType.Dynamic);
            foreach (var obj in new MonoBehaviour[] { camera, manager, ui })
                obj.GetType().GetMethod("Update", flags).Invoke(obj, null);
        }
        Vector2 ScreenPoint(BuildingInstance b) => Camera.main.WorldToScreenPoint(b.transform.position);
        void Click(BuildingInstance b, MouseButton button = MouseButton.Left, Key key = Key.None)
        {
            Frame(ScreenPoint(b), button, key);
            Frame(ScreenPoint(b), null, key);
        }
        void PressX()
        {
            Frame(Vector2.zero, null, Key.X);
            Frame(Vector2.zero);
        }
        void Area(Vector2 a, Vector2 b)
        {
            Frame(a, MouseButton.Left, Key.RightCtrl);
            Frame(b, MouseButton.Left, Key.RightCtrl);
            var area = ui.transform.Find("SelectionArea").GetComponent<Image>();
            Check(area.gameObject.activeSelf && !area.raycastTarget && area.color.a < .3f &&
                area.transform.childCount == 4 && !area.TryGetComponent<Outline>(out _), "Transparent marquee with separate edges");
            Frame(b, null, Key.RightCtrl);
            Check(!ui.transform.Find("SelectionArea").gameObject.activeSelf, "Hide marquee");
        }
        Button Action(string name) => menu.Find(name).GetComponent<Button>();
        void CheckMenuTitle(BuildingInstance target)
        {
            var title = menu.GetChild(0).GetComponent<TMP_Text>();
            var catalog = Object.FindAnyObjectByType<BuildingCatalogUI>().Catalog;
            Check(title != null && title.text == catalog.DisplayName(target.Definition) &&
                !title.raycastTarget && title.GetComponentInParent<Button>() == null, "Read-only target name above actions");
        }
        void CheckMovePorts(int dx, params BuildingInstance[] buildings)
        {
            var arrows = manager.GetComponentInChildren<PlacementDirectionIndicators>();
            Check(arrows != null && arrows.transform.childCount == buildings.Sum(b => b.InputPortCount + b.OutputPortCount),
                "One indicator per port");
            int index = 0;
            void CheckPort(PlacedBuildingPort port, bool inputPort)
            {
                var marker = arrows.transform.GetChild(index++);
                var outward = ConveyorGeometry.ToVector(port.Direction);
                var expected = grid.GetCellCenterWorldPosition(new GridPosition(port.Cell.x + dx, port.Cell.z))
                    + outward * (grid.CellSize * 0.73f) + Vector3.up * 0.065f;
                Check(marker.gameObject.activeInHierarchy && Vector3.Distance(marker.position, expected) < .001f &&
                    Vector3.Dot(marker.right, inputPort ? -outward : outward) > .999f, "Translated port and direction");
            }
            foreach (var building in buildings)
            {
                for (int i = 0; i < building.InputPortCount; i++) CheckPort(building.GetInputPort(i), true);
                for (int i = 0; i < building.OutputPortCount; i++) CheckPort(building.GetOutputPort(i), false);
            }
        }
        bool Marked(BuildingInstance b) => b.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "Selection Outline");
        bool Hidden(BuildingInstance b) => b.GetComponentsInChildren<Renderer>().All(r => r.forceRenderingOff);
        bool HasGhost() => manager.GetComponentsInChildren<Renderer>().Any(r => r.enabled && !r.forceRenderingOff);
        try
        {
            events.enabled = false;
            var a = Place(4, 1);
            var b = Place(9, 3, 1);
            var c = Place(14, 4);
            var belt = Place(12, 2, 1);
            var transport = belt.GetComponent<Conveyor>();
            transport.Configure(GridDirection.West, GridDirection.East);
            Physics.SyncTransforms();
            Frame(ScreenPoint(a));
            Click(a);
            Check(Marked(a) && !ui.IsOpen && ui.SelectedBuilding == a, "Single selection");
            Click(a);
            Check(ui.IsOpen && ui.SelectedBuilding == a, "Double click opens details");
            ui.ClearSelection();
            Click(a, MouseButton.Right);
            Check(menu.gameObject.activeSelf && !ui.IsOpen && Action("Details").interactable, "Right click");
            CheckMenuTitle(a);
            Check(menu.GetComponent<Image>().color == new Color(0, 0, 0, .7f) &&
                Action("Demolish").GetComponentInChildren<TMP_Text>().color.g < .4f, "Menu colors");
            Action("Details").onClick.Invoke();
            Check(ui.IsOpen && !menu.gameObject.activeSelf, "Menu opens details");
            ui.ClearSelection();
            Click(belt);
            Check(Marked(belt) && ui.SelectedBuilding == belt && !ui.IsOpen, "Select straight belt");
            Click(belt);
            Check(ui.IsOpen && ui.SelectedBuilding == belt, "Double click belt");
            ui.ClearSelection();
            transport.Configure(GridDirection.West, GridDirection.North);
            Click(belt, MouseButton.Right);
            Check(menu.gameObject.activeSelf && Marked(belt) && Action("Details").interactable, "Curved belt menu");
            Action("Details").onClick.Invoke();
            Check(ui.IsOpen && ui.SelectedBuilding == belt, "Belt details");
            ui.ClearSelection();
            var beltPoint = ScreenPoint(belt);
            Area(beltPoint - Vector2.one * 36, beltPoint + Vector2.one * 36);
            Check(Marked(belt) && ui.SelectedBuilding == belt, "Include belt in rightward selection");
            ui.ClearSelection();
            Area(beltPoint + Vector2.one * 12, beltPoint - Vector2.one * 2);
            Check(Marked(belt), "Cross belt in leftward selection");
            ui.ClearSelection();
            var elevator = BuildingInstance.ActiveInstances.Single(x => x.GridSystem == grid &&
                x.Definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoElevator });
            Check(!elevator.CanSelect, "Ignore elevator");
            var path = new CargoPipePath(elevator, GridDirection.East);
            path.Preview(new GridPosition(17, 0));
            path.Pin();
            path.Preview(new GridPosition(17, -9));
            Check(path.Complete(UnityEditor.AssetDatabase.LoadAssetAtPath<LogisticsBuildingDefinition>(
                "Assets/ScriptableObjects/Buildings/BD_LargeCargoPipe.asset")), "Place pipe bend");
            var pipes = path.Pieces.Select(piece => CargoPipe.At(grid, piece.Center).GetComponent<BuildingInstance>()).ToArray();
            fixtures.AddRange(pipes);
            Physics.SyncTransforms();
            var first = pipes[0];
            var bend = pipes[1];
            var end = pipes[2];
            Click(first);
            Check(ui.SelectedBuilding == first && Marked(first) && !first.CanMove &&
                manager.transform.Find("Cargo Pipe Directions").gameObject.activeInHierarchy, "Select pipe and retain directions");
            Click(a, MouseButton.Left, Key.LeftCtrl);
            Click(a, MouseButton.Right);
            Check(Marked(first) && Marked(a) && menu.gameObject.activeSelf && !Action("Move").interactable &&
                !Action("Details").interactable && Action("Demolish").interactable, "Mixed pipe menu");
            manager.BeginMove(new[] { a, first }, a);
            Check(!manager.IsPlacementMode, "Reject mixed move at manager");
            PressX();
            Check(manager.DemolitionCount == 2, "Stage mixed pipe selection");
            PressX();
            Check(first.CanSelect && a.CanMove, "Cancel mixed demolition");
            Vector2 empty = Camera.main.WorldToScreenPoint(grid.GetCellCenterWorldPosition(new GridPosition(13, -4)));
            Area(empty + Vector2.one * 3, empty - Vector2.one * 3);
            Check(!ui.HasSelection, "Skip empty corner of pipe bend");
            Area(ScreenPoint(bend) + Vector2.one * 5, ScreenPoint(bend) - Vector2.one * 5);
            Check(ui.SelectedBuilding == bend, "Cross occupied pipe cell");
            ui.ClearSelection();
            Click(end);
            Click(end);
            Check(ui.IsOpen && ui.SelectedBuilding == end, "Double click pipe details");
            Frame(ScreenPoint(end), null, Key.Escape);
            Click(end);
            Click(end, MouseButton.Right);
            Check(ui.SelectedBuilding == end && menu.gameObject.activeSelf && !Action("Move").interactable &&
                Action("Details").interactable && Action("Demolish").interactable, "Single pipe menu");
            Action("Demolish").onClick.Invoke();
            Check(!end.CanSelect && !manager.IsPlacementMode && !CargoPipePath.Connected(bend, GridDirection.South)
                && CargoPipePath.Connected(bend, GridDirection.West), "Immediate demolition updates remaining pipe");
            Click(bend);
            PressX();
            Check(manager.DemolitionCount == 1 && delete.interactable, "Stage pipe from direction buttons");
            manager.ConfirmDemolition();
            Check(!bend.CanSelect && !CargoPipePath.Connected(first, GridDirection.East), "Confirm pipe demolition");
            PressX();
            Click(first, MouseButton.Right);
            Action("Demolish").onClick.Invoke();
            Check(!CargoPipePath.Connected(elevator, GridDirection.East), "Release elevator connection");
            Check(a.CanMove && !ui.HasSelection, "Normal selection restored");
            Click(a);
            Click(b, MouseButton.Left, Key.LeftCtrl);
            Check(Marked(a) && Marked(b) && !ui.IsOpen, "Ctrl add");
            Click(a, MouseButton.Left, Key.LeftCtrl);
            Check(!Marked(a) && Marked(b), "Ctrl remove");
            ui.ClearSelection();
            var p = ScreenPoint(a);
            var q = ScreenPoint(b);
            Area(p - new Vector2(100, 130), p + new Vector2(1, 130));
            Check(!Marked(a), "Rightward partial");
            Area(p + new Vector2(1, 130), p - new Vector2(100, 130));
            Check(Marked(a), "Leftward partial");
            ui.ClearSelection();
            yaw.SetValue(camera, 45f);
            Frame(p);
            var corners = new[] { a.Origin, new GridPosition(a.Origin.x + a.Size.x, a.Origin.z),
                new GridPosition(a.Origin.x, a.Origin.z + a.Size.y), new GridPosition(a.Origin.x + a.Size.x, a.Origin.z + a.Size.y) }
                .Select(cell => (Vector2)Camera.main.WorldToScreenPoint(grid.GetWorldPosition(cell))).ToArray();
            var min = corners.Aggregate(Vector2.Min);
            var max = corners.Aggregate(Vector2.Max);
            Area(min + Vector2.one * 9, min + Vector2.one);
            Check(!Marked(a), "Empty corner of projected bounds is not a hit");
            Area(min - Vector2.one * 2, max + Vector2.one * 2);
            Check(Marked(a), "Rotated view includes whole footprint");
            ui.ClearSelection();
            yaw.SetValue(camera, previousYaw);
            Frame(p);
            Frame(p, MouseButton.Right);
            Frame(p + Vector2.right * 20, MouseButton.Right);
            Frame(p + Vector2.right * 20);
            Check(!menu.gameObject.activeSelf, "Camera pan is not a right click");
            camera.transform.position = originalPosition;
            Area(p - new Vector2(160, 150), new Vector2((q.x + beltPoint.x) / 2, q.y + 150));
            Check(Marked(a) && Marked(b) && !Marked(c) && !Marked(belt), "Rightward full");
            Click(b, MouseButton.Right);
            Check(menu.gameObject.activeSelf && Action("Move").interactable && !Action("Details").interactable &&
                Action("Details").GetComponentInChildren<TMP_Text>().color == Color.gray, "Disable details");
            CheckMenuTitle(b);
            Action("Details").onClick.Invoke();
            Check(!ui.IsOpen && Marked(a) && Marked(b), "Ignore multi details");
            Click(c, MouseButton.Right);
            Check(!Marked(a) && !Marked(b) && Marked(c) && Action("Details").interactable, "Right click outside group");
            Frame(ScreenPoint(c), null, Key.Escape);
            Check(!ui.HasSelection, "Escape");
            PressX();
            Check(manager.IsDemolitionMode && !delete.interactable && manager.DemolitionCount == 0, "X with no selection");
            PressX();
            Check(!manager.IsPlacementMode && !delete.gameObject.activeSelf, "X exits empty demolition");
            Click(a);
            var renderer = a.GetComponentsInChildren<MeshRenderer>().First(r => r.name != "Selection Outline");
            var original = renderer.sharedMaterial;
            PressX();
            Check(manager.DemolitionCount == 1 && delete.interactable && !ui.HasSelection &&
                renderer.sharedMaterial != original && grid.HasBuilding(a.gameObject), "X stages single selection");
            PressX();
            Check(!manager.IsPlacementMode && manager.DemolitionCount == 0 && renderer.sharedMaterial == original &&
                grid.HasBuilding(a.gameObject) && !delete.gameObject.activeSelf, "Second X restores without deleting");
            Click(b);
            Click(b);
            Check(ui.IsOpen, "Open details before X");
            PressX();
            Check(!ui.IsOpen && manager.DemolitionCount == 1 && grid.HasBuilding(b.gameObject), "X stages details target");
            PressX();
            Click(a);
            Click(b, MouseButton.Left, Key.RightCtrl);
            Click(belt, MouseButton.Left, Key.RightCtrl);
            Click(belt, MouseButton.Right);
            Check(Marked(a) && Marked(belt) && !Action("Details").interactable, "Mixed selection on belt");
            PressX();
            Check(manager.IsDemolitionMode && manager.DemolitionCount == 3 && grid.HasBuilding(belt.gameObject) && grid.HasBuilding(a.gameObject) &&
                grid.HasBuilding(b.gameObject) && !ui.HasSelection && delete.interactable, "X stages mixed selection");
            Click(belt);
            Check(manager.DemolitionCount == 2, "Can deselect a staged belt");
            PressX();
            Check(!manager.IsPlacementMode && manager.DemolitionCount == 0 && grid.HasBuilding(a.gameObject) &&
                grid.HasBuilding(b.gameObject) && grid.HasBuilding(belt.gameObject), "Cancel staged group with X");

            // Keep the click ray clear of the elevator in the initial camera view.
            var single = Place(-10, 3);
            var group = Place(17, 3);
            var groupBelt = Place(19, 2);
            Physics.SyncTransforms();
            int modeChanges = 0;
            void OnModeChanged() => modeChanges++;
            manager.DemolitionChanged += OnModeChanged;
            try
            {
                Click(single, MouseButton.Right);
                Check(ui.SelectedBuilding == single && menu.gameObject.activeSelf, "Target single for immediate demolition");
                Action("Demolish").onClick.Invoke();
                Check(!grid.HasBuilding(single.gameObject) && !single.gameObject.activeSelf && !ui.HasSelection &&
                    !manager.IsPlacementMode && !delete.gameObject.activeSelf, "Immediate single demolition");
                Click(group);
                Click(groupBelt, MouseButton.Left, Key.LeftCtrl);
                Click(groupBelt, MouseButton.Right);
                Check(Marked(group) && Marked(groupBelt) && menu.gameObject.activeSelf, "Target group for immediate demolition");
                Action("Demolish").onClick.Invoke();
                Check(!grid.HasBuilding(group.gameObject) && !grid.HasBuilding(groupBelt.gameObject) &&
                    grid.HasBuilding(c.gameObject) && grid.HasBuilding(belt.gameObject), "Only selected group removed");
                Check(modeChanges == 0 && !manager.IsPlacementMode && !ui.HasSelection &&
                    !delete.gameObject.activeSelf, "Context demolition never enters demolition mode");
            }
            finally { manager.DemolitionChanged -= OnModeChanged; }
            var oldPort = b.GetInputPort(0).Cell;
            var inventory = b.GetComponent<ItemContainer>();
            var item = ((ProcessingBuildingDefinition)a.Definition).SupportedRecipes.First().OutputItem;
            inventory.Slots[0].Add(item, 3);
            Click(a);
            Click(b, MouseButton.Left, Key.LeftCtrl);
            Click(a, MouseButton.Right);
            Action("Move").onClick.Invoke();
            Check(manager.IsPlacementMode && !ui.HasSelection, "Enter move mode");
            CheckMovePorts(0, a, b);
            Check(Hidden(a) && Hidden(b) && !Hidden(c) && !Hidden(belt) && HasGhost(), "Only moving originals hidden");
            Frame(ScreenPoint(c), MouseButton.Left);
            Check(manager.IsPlacementMode && a.Origin.x == 4 && b.Origin.x == 9, "Reject collision");
            Check(Hidden(a) && Hidden(b) && HasGhost(), "Blocked site still shows holograms");
            Check(manager.GetComponentInChildren<PlacementDirectionIndicators>().GetComponentsInChildren<MeshRenderer>()
                .All(r => r.sharedMaterial.color.r > .9f && r.sharedMaterial.color.g < .3f), "Blocked ports turn red");
            Frame(p);
            Frame(p, MouseButton.Right);
            Frame(p);
            Check(!manager.IsPlacementMode && !menu.gameObject.activeSelf && grid.HasBuilding(a.gameObject), "Cancel move");
            Check(!Hidden(a) && !Hidden(b) && !HasGhost(), "Restore both on cancellation");
            Click(belt, MouseButton.Right);
            Action("Move").onClick.Invoke();
            Check(transport.TryReceive(item, 1, belt.GetInputPort(0).AdjacentCell) == 1, "Load moving belt");
            Check(Hidden(belt) && HasGhost(), "New cargo stays hidden while moving");
            CheckMovePorts(0, belt);
            Frame(p, null, Key.Escape);
            Check(belt.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff) && !HasGhost(), "Restore cargo on Escape");
            Click(a);
            Click(b, MouseButton.Left, Key.LeftCtrl);
            Click(belt, MouseButton.Left, Key.LeftCtrl);
            Click(a, MouseButton.Right);
            Action("Move").onClick.Invoke();
            var dest = grid.GetBuildingCenterWorldPosition(new GridPosition(5, 10), a.Size);
            Frame(Camera.main.WorldToScreenPoint(dest));
            var ghost = manager.GetComponentInChildren<ConveyorGeometry>();
            Check(Hidden(a) && Hidden(b) && Hidden(belt) && !Hidden(c), "Hide group and existing cargo");
            CheckMovePorts(1, a, b, belt);
            Check(ghost != null && ghost.transform.Find("ConveyorSurface").GetComponent<MeshFilter>().sharedMesh.vertices
                .SequenceEqual(belt.transform.Find("ConveyorSurface").GetComponent<MeshFilter>().sharedMesh.vertices), "Preview curved belt");
            Frame(Camera.main.WorldToScreenPoint(dest), MouseButton.Left);
            Check(!Hidden(a) && !Hidden(b) && !Hidden(belt) && !HasGhost(), "Restore group after confirmation");
            Check(belt.Origin.x == 13 && transport.InputSide == GridDirection.West &&
                transport.OutputDirection == GridDirection.North && transport.CurrentItem == item &&
                transport.StoredAmount == 1, "Move belt with cargo and port directions");
            Check(!manager.IsPlacementMode && a.Origin.x == 5 && b.Origin.x == 10 && b.RotationSteps == 1, "Translate group");
            Check(inventory.StoredAmount == 3 && b.GetInputPort(0).Cell.x == oldPort.x + 1 &&
                grid.TryGetBuildingAt(b.Origin, out var occupant) && occupant == b.gameObject &&
                !grid.TryGetBuildingAt(new GridPosition(4, 10), out _), "Keep inventory, update ports and cells");
            return new { passed = true, checks };
        }
        finally
        {
            yaw.SetValue(camera, previousYaw);
            camera.transform.position = originalPosition;
            camera.GetType().GetMethod("ApplyCameraTransform", flags).Invoke(camera, null);
            manager.ExitCurrentMode();
            ui.ClearSelection();
            foreach (var b in fixtures)
            {
                grid.ReleaseBuilding(b.gameObject);
                b.gameObject.SetActive(false);
                Object.Destroy(b.gameObject);
            }
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keys);
            if (oldMouse != null && oldMouse.added) oldMouse.MakeCurrent();
            if (oldKeyboard != null && oldKeyboard.added) oldKeyboard.MakeCurrent();
            events.enabled = true;
        }
    }
}
