// Unity Pipeline Play Mode, fresh MainScene. Only temporary, in-memory construction.
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class CargoPipeVerification
{
    public static object Run()
    {
        var manager = Object.FindAnyObjectByType<BuildingPlacementManager>();
        var grid = Object.FindAnyObjectByType<GridSystem>();
        var definition = AssetDatabase.LoadAssetAtPath<LogisticsBuildingDefinition>(
            "Assets/ScriptableObjects/Buildings/BD_LargeCargoPipe.asset");
        if (!Application.isPlaying || manager.IsPlacementMode || manager.UIBlocksInput ||
            Object.FindAnyObjectByType<CargoPipe>() != null || !grid.TryGetBuildingAt(default, out var elevator))
            throw new InvalidOperationException("Use a fresh MainScene play session.");
        var events = EventSystem.current;
        var camera = Camera.main;
        var position = camera.transform.position;
        var rotation = camera.transform.rotation;
        var oldMouse = Mouse.current;
        var oldKeyboard = Keyboard.current;
        var mouse = InputSystem.AddDevice<Mouse>("PipeMouse");
        var keys = InputSystem.AddDevice<Keyboard>("PipeKeyboard");
        var tick = typeof(BuildingPlacementManager).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        var advance = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
            null, new[] { typeof(InputUpdateType) }, null);
        int checks = 0;
        GameObject obstacle = null;
        var nodes = new System.Collections.Generic.List<GameObject>();

        void Check(bool result, string message)
        {
            if (!result) throw new Exception(message);
            checks++;
        }
        Vector3 Cell(int x, int z) => grid.GetCellCenterWorldPosition(new GridPosition(x, z));
        CargoPipe Pipe(int x, int z) => CargoPipe.At(grid, new GridPosition(x, z));
        void Tick(Vector3 point, bool click = false, Key key = Key.None)
        {
            mouse.MakeCurrent();
            keys.MakeCurrent();
            advance.Invoke(null, new object[] { InputUpdateType.Dynamic });
            var state = new MouseState { position = camera.WorldToScreenPoint(point) };
            InputState.Change(mouse, click ? state.WithButton(MouseButton.Left) : state, InputUpdateType.Dynamic);
            InputState.Change(keys, key == Key.None ? new KeyboardState() : new KeyboardState(key), InputUpdateType.Dynamic);
            Physics.SyncTransforms();
            tick.Invoke(manager, null);
        }
        void Click(Vector3 point) { Tick(point); Tick(point, true); }
        void Press(Key key, Vector3 point) { Tick(point); Tick(point, key: key); }
        Transform Buttons() => manager.transform.Find("Cargo Pipe Directions");
        int Visible() => Buttons().Cast<Transform>().Count(t => t.gameObject.activeInHierarchy);
        void Extend(string side)
        {
            var button = Buttons().Find(side);
            Check(button.gameObject.activeInHierarchy && Mathf.Abs(button.up.y - 1) < 0.001f, side + " direction");
            Click(button.position);
            Check(manager.IsBuildMode && manager.SelectedBuilding == definition && Visible() == 0, "Enter route");
        }
        int Count(GameObject building)
        {
            int count = 0;
            for (int x = grid.MinX; x <= grid.MaxX; x++)
                for (int z = grid.MinZ; z <= grid.MaxZ; z++)
                    if (grid.TryGetBuildingAt(new GridPosition(x,z), out var owner) && owner == building) count++;
            return count;
        }

        void PlaceNode(Vector3 pointer, GridPosition expected, GridDirection outward, bool input)
        {
            Tick(pointer);
            var preview = manager.GetComponentsInChildren<BuildingInstance>(true)
                .Single(b => b.gameObject.activeInHierarchy && !b.IsInitialized);
            var center = grid.GetCellCenterWorldPosition(expected);
            Check(Vector3.Distance(preview.transform.position, center) < 0.01f &&
                Vector3.Dot(-preview.transform.right, ConveyorGeometry.ToVector(outward)) > 0.99f,
                "Node preview at " + expected + " facing " + outward);
            Click(pointer);
            Check(grid.TryGetBuildingAt(expected, out var placed), "Snapped placement " + expected);
            nodes.Add(placed);
            var instance = placed.GetComponent<BuildingInstance>();
            var port = input ? instance.GetInputPort(0) : instance.GetOutputPort(0);
            Check(port.Direction == outward && instance.Definition == manager.SelectedBuilding &&
                grid.TryGetBuildingAt(CargoPipe.Step(expected, outward, -1), out var support) &&
                support.GetComponent<CargoPipe>() != null, "Conveyor port faces away from pipe");
        }

        try
        {
            events.enabled = false;
            camera.transform.position = new Vector3(8, 48, -20);
            camera.transform.LookAt(Cell(8,0));
            Check(definition.Size == new Vector2Int(5,9) &&
                !grid.CanPlaceBuilding(new GridPosition(20,20), definition.Size, definition, out _), "No free placement");
            manager.EnterBuildMode(definition);
            Check(Visible() == 4 && !manager.IsBuildMode, "Catalog starts at elevator");
            Extend("North");
            Press(Key.Escape, Cell(0,17));
            Check(!manager.IsPlacementMode && !Pipe(0,8), "Cancel preview");
            Click(elevator.transform.position + Vector3.up * 10);
            Check(Visible() == 4, "Select elevator");
            Extend("East");
            int Ghosts() => manager.GetComponentsInChildren<CargoPipe>().Length;
            Tick(Cell(26,0)); Check(Ghosts() == 3, "Three segments");
            Tick(Cell(8,0)); Check(Ghosts() == 1, "Shrink to one segment");
            Click(Cell(17,0));
            Tick(Cell(2,-9));
            Check(Ghosts() == 3 && manager.GetComponentsInChildren<CargoPipe>().Any(p =>
                grid.GetGridPosition(p.transform.position) == new GridPosition(17,-9)), "Pipe turns south at the pinned X");
            Press(Key.Space, Cell(2,9));
            Check(!manager.IsPlacementMode && Pipe(8,0) && Pipe(17,0) && Pipe(17,9), "Pinned bend + space");
            var corner = Pipe(17,0);
            Check(corner.Connections == 12 && corner.Shape == 12 && Count(corner.gameObject) == 45, "West-north corner");
            Check(Pipe(8,0).Shape == 5 && Count(Pipe(8,0).gameObject) == 45 && Pipe(17,9).Shape == 10, "Straight footprints");
            Check(grid.CanPlace(new GridPosition(21,-4), Vector2Int.one), "Free inside bounding box");
            Click(elevator.transform.position + Vector3.up * 10);
            Check(Visible() == 3 && !Buttons().Find("East").gameObject.activeSelf, "East blocked");
            Click(Cell(17,0) + Vector3.up * 3);
            Check(Visible() == 2 && !Buttons().Find("West").gameObject.activeSelf &&
                !Buttons().Find("North").gameObject.activeSelf, "Only unconnected directions");
            Extend("East");
            Click(Cell(26,0)); Click(Cell(26,0));
            Check(Pipe(26,0) && corner.Shape == 13 && Count(corner.gameObject) == 55, "Double-click tee");
            Click(Cell(17,0) + Vector3.up * 3);
            Check(Visible() == 1, "One branch left");
            Extend("South");
            obstacle = new GameObject("Branch obstacle");
            Check(grid.TryOccupy(new GridPosition(17,-4), Vector2Int.one, obstacle), "Place blocker");
            Press(Key.Space, Cell(17,-9));
            Check(manager.IsBuildMode && !Pipe(17,-9) && corner.Shape == 13, "Blocked branch remains atomic");
            grid.ReleaseBuilding(obstacle);
            Press(Key.Space, Cell(17,-9));
            Check(corner.Shape == 15 && Count(corner.gameObject) == 65 &&
                corner.GetComponentsInChildren<BoxCollider>().Length == 5, "Cross model and grid");
            Click(Cell(17,0) + Vector3.up * 3);
            Check(Visible() == 0, "Cross has no free direction");
            Press(Key.X, Cell(17,-9));
            Click(Cell(17,-9) + Vector3.up * 3);
            manager.ConfirmDemolition();
            Check(!Pipe(17,-9) && corner.Shape == 13 && Count(corner.gameObject) == 55, "Demolition restores tee");
            manager.ExitCurrentMode();
            Click(Cell(17,0) + Vector3.up * 3);
            Check(Visible() == 1 && Buttons().Find("South").gameObject.activeSelf, "Removed side reopens");
            Extend("South");
            Press(Key.Space, Cell(17,-9));
            Check(corner.Shape == 15 && Pipe(17,-9), "Rebuild branch");
            Click(Cell(17,9) + Vector3.up * 3);
            Extend("East");
            Click(Cell(26,9));
            var target = Pipe(26,0);
            Press(Key.Space, Cell(26,0));
            Check(Pipe(26,0) == target && Pipe(17,9).Shape == 3 && Pipe(26,9).Shape == 6 &&
                target.Shape == 12, "Join existing ends without duplicating either building");
            Check(Count(target.gameObject) == 45 && grid.CanPlace(new GridPosition(30,0), Vector2Int.one),
                "Turning an end frees its old straight cap");
            var path = new CargoPipePath(elevator.GetComponent<BuildingInstance>(), GridDirection.West);
            path.Preview(new GridPosition(-50,0));
            Check(!path.Valid && !path.Complete(definition) && !Pipe(-8,0), "Boundary rejects whole route");
            path.Preview(new GridPosition(-17,0)); path.Pin(); path.Preview(new GridPosition(-8,0));
            Check(path.End == new GridPosition(-17,0) && !path.Valid && !path.Complete(definition), "Stop at the westward pin");
            path.Preview(new GridPosition(4,9));
            Check(path.Valid && path.End == new GridPosition(-17,9), "Westward clamp before axis selection");
            path.Pin();
            path.Preview(new GridPosition(-26,-8));
            Check(path.Valid && path.End == new GridPosition(-26,9), "Northward clamp after second pin");

            var bar = Object.FindAnyObjectByType<HotbarUI>();
            bar.ClickSlot(6);
            Check(manager.SelectedBuilding is LogisticsBuildingDefinition { Type: LogisticsType.CargoInput },
                "Click input quickslot");
            var input = (LogisticsBuildingDefinition)manager.SelectedBuilding;
            Click(Cell(-8,0));
            Check(!grid.TryGetBuildingAt(new GridPosition(-8,0), out _), "No free-standing input");
            Check(grid.CanPlaceBuilding(new GridPosition(-4,0), Vector2Int.one, input, out _, 0) &&
                !grid.CanPlaceBuilding(new GridPosition(-4,0), Vector2Int.one, input, out _, 2),
                "Direct elevator attachment faces away from the elevator");
            Check(!grid.CanPlaceBuilding(new GridPosition(8,3), Vector2Int.one, input, out _, 3),
                "Reject conveyor port facing into pipe");
            PlaceNode(Cell(8,2) + Vector3.up * 3, new GridPosition(8,3), GridDirection.North, true);
            Check(!grid.CanPlaceBuilding(new GridPosition(8,4), Vector2Int.one, input, out _),
                "A node cannot support another node");
            Check(grid.TrySnapCargoNode(Cell(8,3), input, 0, out var alternate, out _) &&
                alternate != new GridPosition(8,3) && grid.CanPlace(alternate, Vector2Int.one),
                "Skip occupied attachment");
            PlaceNode(Cell(13,-9), new GridPosition(14,-9), GridDirection.West, true);
            Press(Key.Digit8, Cell(8,-4));
            Check(manager.SelectedBuilding is LogisticsBuildingDefinition { Type: LogisticsType.CargoOutput },
                "Output quickslot hotkey");
            PlaceNode(Cell(8,-4), new GridPosition(8,-3), GridDirection.South, false);
            PlaceNode(Cell(21,-9), new GridPosition(20,-9), GridDirection.East, false);
            Check(!grid.CanPlaceBuilding(new GridPosition(29,-3), Vector2Int.one, manager.SelectedBuilding, out _),
                "Empty diagonal cannot support output");
            Check(grid.CanPlaceBuilding(new GridPosition(20,3), Vector2Int.one, manager.SelectedBuilding, out _, 1) &&
                grid.CanPlaceBuilding(new GridPosition(20,3), Vector2Int.one, manager.SelectedBuilding, out _, 2) &&
                !grid.CanPlaceBuilding(new GridPosition(20,3), Vector2Int.one, manager.SelectedBuilding, out _, 0),
                "Inside corner allows only outward-facing connections");
            Click(Cell(-12,4));
            Check(!grid.TryGetBuildingAt(new GridPosition(-12,4), out _), "Moving away clears snap");
            return new { passed = true, checks };
        }
        finally
        {
            manager.ExitCurrentMode();
            foreach (var node in nodes)
            {
                grid.ReleaseBuilding(node);
                node.SetActive(false);
                Object.Destroy(node);
            }
            if (obstacle != null) { grid.ReleaseBuilding(obstacle); Object.Destroy(obstacle); }
            foreach (var pipe in Object.FindObjectsByType<CargoPipe>())
            {
                grid.ReleaseBuilding(pipe.gameObject);
                pipe.gameObject.SetActive(false);
                Object.Destroy(pipe.gameObject);
            }
            camera.transform.SetPositionAndRotation(position, rotation);
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keys);
            if (oldMouse != null && oldMouse.added) oldMouse.MakeCurrent();
            if (oldKeyboard != null && oldKeyboard.added) oldKeyboard.MakeCurrent();
            events.enabled = true;
        }
    }
}
