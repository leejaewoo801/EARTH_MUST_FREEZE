using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class DemolitionVerification
{
    public static object Run()
    {
        var manager = Object.FindFirstObjectByType<BuildingPlacementManager>();
        if (!Application.isPlaying || manager.IsPlacementMode || manager.UIBlocksInput)
            throw new InvalidOperationException("Run in a fresh MainScene play session.");
        var grid = Object.FindFirstObjectByType<GridSystem>();
        var ui = Object.FindFirstObjectByType<BuildingCatalogUI>();
        var catalog = (RectTransform)ui.transform.Find("OpenCatalog");
        var button = ui.transform.Find("ConfirmDemolition").GetComponent<Button>();
        var events = EventSystem.current;
        var originalMouse = Mouse.current;
        var originalKeyboard = Keyboard.current;
        var mouse = InputSystem.AddDevice<Mouse>("DemolitionMouse");
        var keys = InputSystem.AddDevice<Keyboard>("DemolitionKeyboard");
        var temporary = new List<GameObject>();
        var update = typeof(BuildingPlacementManager).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        int checks = 0;
        void Check(bool ok, string step)
        {
            if (!ok) throw new Exception(step);
            checks++;
        }

        BuildingInstance Place(int x, int slot)
        {
            var definition = manager.Hotbar[slot].building;
            var origin = new GridPosition(x, 10);
            var obj = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, definition.Size), Quaternion.identity);
            temporary.Add(obj);
            Check(grid.TryOccupy(origin, definition.Size, obj), "Test site must be free");
            var instance = obj.GetComponent<BuildingInstance>();
            instance.Initialize(grid, definition, origin, definition.Size, 0, null);
            return instance;
        }

        void Tick(Key key = Key.None, BuildingInstance target = null, Vector2? dragPoint = null)
        {
            mouse.MakeCurrent();
            keys.MakeCurrent();
            typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(InputUpdateType) }, null)
                .Invoke(null, new object[] { InputUpdateType.Dynamic });
            var state = new MouseState();
            if (target != null || dragPoint.HasValue)
            {
                state.position = dragPoint ?? (Vector2)Camera.main.WorldToScreenPoint(grid.GetBuildingCenterWorldPosition(target.Origin, target.Size));
                state = state.WithButton(MouseButton.Left);
            }
            InputState.Change(mouse, state, InputUpdateType.Dynamic);
            InputState.Change(keys, key == Key.None ? new KeyboardState() : new KeyboardState(key), InputUpdateType.Dynamic);
            update.Invoke(manager, null);
        }

        void Click(BuildingInstance target) { Tick(); Tick(target: target); }
        bool Occupied(BuildingInstance b) => grid.TryGetBuildingAt(b.Origin, out var obj) && obj == b.gameObject;
        try
        {
            events.enabled = false;
            var first = Place(4, 1);
            var second = Place(9, 3);
            var third = Place(14, 4);
            Physics.SyncTransforms();
            var original = first.GetComponentsInChildren<Renderer>().Select(r => (r, r.sharedMaterials, r.shadowCastingMode)).ToArray();
            bool Restored() => original.All(o => o.r.sharedMaterials.SequenceEqual(o.sharedMaterials) && o.r.shadowCastingMode == o.shadowCastingMode);
            var confirm = (RectTransform)button.transform;
            Check(!button.gameObject.activeSelf && catalog.anchorMin == Vector2.right && catalog.anchorMax == Vector2.right &&
                catalog.pivot == Vector2.right && catalog.anchoredPosition == new Vector2(-24, 24), "Bottom-right catalog");
            Check(confirm.anchorMin == Vector2.right && confirm.anchorMax == Vector2.right && confirm.pivot == Vector2.right &&
                confirm.anchoredPosition == catalog.anchoredPosition + Vector2.up * (catalog.rect.height + 12),
                "Delete button above bottom-right catalog");
            Tick(Key.X);
            Check(manager.IsDemolitionMode && button.gameObject.activeInHierarchy && !button.interactable,
                $"Empty selection (mode={manager.IsDemolitionMode}, visible={button.gameObject.activeInHierarchy}, enabled={button.interactable})");
            var lines = Object.FindFirstObjectByType<RuntimeGridRenderer>().GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            lines.GetPropertyBlock(block);
            Check(block.GetColor("_BaseColor") == Color.red, "Red grid");
            Click(first);
            Check(manager.DemolitionCount == 1 && button.interactable && Occupied(first) && first.isActiveAndEnabled, "Select without removal");
            Check(original.Length > 0 && original.All(o => o.r.sharedMaterials.All(m => m.color.r > .9f && m.color.g < .1f && m.color.a < 1)), "Red transparent preview");
            Click(first);
            Check(Restored() && Occupied(first) && !button.interactable, "Reselect to cancel");
            Tick(target: first);
            Check(manager.DemolitionCount == 0, "Holding the same click does not select again");
            Tick();
            Tick(dragPoint: Camera.main.WorldToScreenPoint(grid.GetCellCenterWorldPosition(new GridPosition(3, 10))));
            Check(manager.DemolitionCount == 0, "Start dragging on empty ground");
            Tick(target: first);
            Check(manager.DemolitionCount == 1, "Drag onto first building");
            Tick(target: third);
            Check(manager.DemolitionCount == 3 && Occupied(first) && Occupied(second) && Occupied(third),
                "Fast drag includes the building between frames without removing it");
            Tick(target: first);
            Tick(target: first);
            Check(manager.DemolitionCount == 3, "Revisiting buildings keeps them selected");
            Click(first);
            Check(manager.DemolitionCount == 2 && Restored() && button.interactable, "Begin deselection on selected building");
            Tick(target: third);
            Check(manager.DemolitionCount == 0 && !button.interactable && Occupied(first) && Occupied(second) && Occupied(third),
                "Fast drag deselects intermediate buildings without removing them");
            Tick(target: first);
            Check(manager.DemolitionCount == 0 && Restored(), "Backtracking does not reselect buildings");
            Click(first);
            Click(third);
            Check(manager.DemolitionCount == 2, "Select only the two endpoints");
            Click(third);
            Tick(target: first);
            Check(manager.DemolitionCount == 0 && Restored(), "Deselect across unselected building without selecting it");
            Click(first);
            Tick(target: third);
            Check(manager.DemolitionCount == 3 && button.interactable, "New press on unselected building selects again");
            Tick(Key.Escape);
            Check(manager.DemolitionCount == 0 && Restored(), "Cancel drag selection");
            Tick(Key.X);
            Click(first);
            Tick(Key.Escape);
            Check(Restored() && !button.gameObject.activeSelf && Occupied(first), "Escape cancels");
            Tick(Key.X);
            Click(first);
            manager.EnterBuildMode(manager.Hotbar[1].building);
            Check(manager.IsBuildMode && !lines.HasPropertyBlock() && Restored() && !button.gameObject.activeSelf, "Return to normal build grid");
            Tick(Key.X);
            Click(first);
            Click(second);
            Click(third);
            Click(second);
            Check(manager.DemolitionCount == 2 && Occupied(first) && Occupied(second) && Occupied(third), "Independent selection");
            button.OnPointerClick(new PointerEventData(events) { button = PointerEventData.InputButton.Left });
            Check(!Occupied(first) && !Occupied(third) && Occupied(second) && !first.gameObject.activeSelf && !third.gameObject.activeSelf, "Only selected buildings removed");
            Check(manager.IsDemolitionMode && !button.interactable && manager.DemolitionCount == 0, "Ready for next selection");
            Click(second);
            catalog.GetComponent<Button>().onClick.Invoke();
            Check(ui.IsOpen && !manager.IsPlacementMode && Occupied(second) && !button.gameObject.activeSelf, "Catalog cancels selection");
            return new { passed = true, checks };
        }
        finally
        {
            manager.ExitCurrentMode();
            ui.Close();
            foreach (var obj in temporary)
                if (obj != null) { grid.ReleaseBuilding(obj); obj.SetActive(false); Object.Destroy(obj); }
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keys);
            if (originalMouse != null && originalMouse.added) originalMouse.MakeCurrent();
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            events.enabled = true;
        }
    }
}
