using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

public static class ConveyorInputDragVisualReview
{
    public static object SetupPreview()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required");
        var root = new GameObject("Input snap visual review (temporary)");
        var grid = Object.FindFirstObjectByType<GridSystem>();
        var definition = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_Container.asset");
        var origin = new GridPosition(14, 9);
        var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, definition.Size), Quaternion.identity, root.transform);
        if (!grid.TryOccupy(origin, definition.Size, go)) throw new InvalidOperationException("Fixture area occupied");
        go.GetComponent<BuildingInstance>().Initialize(grid, definition, origin, definition.Size, 0, null);
        var manager = Object.FindFirstObjectByType<BuildingPlacementManager>();
        manager.enabled = false;
        manager.EnterBuildMode(AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_ConveyorBelt.asset"));
        Set(manager, "routeRotationSteps", 3);
        var path = Get<ConveyorPath>(manager, "conveyorPath");
        path.Begin(new GridPosition(13, 5), GridDirection.South);
        typeof(BuildingPlacementManager).GetMethod("UpdateConveyorPlacement", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, new object[] { new GridPosition(13, 9) });
        return new { snapped = manager.IsConveyorEndSnapped, cells = path.Cells.Count };
    }
    public static object CommitAndDrag()
    {
        var manager = Object.FindFirstObjectByType<BuildingPlacementManager>();
        if (!manager.TryCompleteConveyor()) throw new InvalidOperationException("Preview commit failed");
        manager.ExitCurrentMode(); manager.enabled = true;
        var storage = GameObject.Find("Input snap visual review (temporary)").GetComponentInChildren<ItemContainer>();
        var building = storage.GetComponent<BuildingInstance>();
        var trasher = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/ScriptableObjects/Items/ID_Trasher.asset");
        var ingot = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/ScriptableObjects/Items/ID_IronIngot.asset");
        storage.TryReceive(trasher, 285, building.GetAdjacentCell(GridDirection.West));
        storage.TryReceive(ingot, 42, building.GetAdjacentCell(GridDirection.West));
        var ui = Object.FindFirstObjectByType<BuildingDetailsUI>(); ui.SelectBuilding(building);
        Canvas.ForceUpdateCanvases();
        var panel = Get<RectTransform>(Get<ContainerDetailsUI>(ui, "containerPanel"), "panel");
        var header = panel.Find("DragHeader").gameObject;
        var title = (RectTransform)panel.Find("TitleRow/Title");
        Vector2 start = RectTransformUtility.WorldToScreenPoint(null, title.TransformPoint(title.rect.center));
        var pointer = new PointerEventData(EventSystem.current) { pointerId = -1, button = PointerEventData.InputButton.Left, position = start };
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.beginDragHandler);
        pointer.position += new Vector2(200, 160) * ui.GetComponentInParent<Canvas>().scaleFactor;
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(header, pointer, ExecuteEvents.endDragHandler);
        return new { panelX = panel.anchoredPosition.x, panelY = panel.anchoredPosition.y, items = storage.StoredAmount };
    }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
}
