using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BuildingDetailsVisualReview
{
    public static async Task<object> Setup()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode only");
        var grid = Object.FindFirstObjectByType<GridSystem>();
        var parent = new GameObject("UI visual review (temporary)");
        var source = Asset<BuildingDefinition>("Buildings/BD_Storage");
        var storage = Place(source, new GridPosition(14, 9), grid, parent).GetComponent<Storage>();
        var furnace = Place(Asset<BuildingDefinition>("Buildings/BD_Smelter"), new GridPosition(9, 9), grid, parent).GetComponent<Smelter>();
        for (int x = 11; x <= 13; x++)
        {
            var belt = Place(Asset<BuildingDefinition>("Buildings/BD_Conveyor"), new GridPosition(x, 9), grid, parent).GetComponent<Conveyor>();
            belt.Configure(GridDirection.West, GridDirection.East);
        }
        var ore = Asset<ItemDefinition>("Items/ID_IronOre");
        var ingot = Asset<ItemDefinition>("Items/ID_IronIngot");
        storage.TryReceive(ore, 1247, new GridPosition(13, 9));
        storage.TryReceive(ingot, 782, new GridPosition(13, 9));
        furnace.TryReceive(ore, 65, new GridPosition(8, 9));
        var extractorDefinition = Asset<BuildingDefinition>("Buildings/BD_Extractor");
        var node = Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None).First();
        var nodeCell = grid.GetGridPosition(node.transform.position);
        var extractor = Place(extractorDefinition, nodeCell, grid, parent, node).GetComponent<Extractor>();
        await Task.Delay(80);
        var buffer = (ItemBuffer)typeof(Extractor).GetField("outputBuffer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(extractor);
        buffer.Add(ore, 17);
        Object.FindFirstObjectByType<BuildingDetailsUI>().SelectBuilding(storage.GetComponent<BuildingInstance>());
        return new { kind = "Storage", items = storage.StoredAmount, slots = storage.UsedSlotCount };
    }
    public static object Smelter()
    {
        var furnace = GameObject.Find("UI visual review (temporary)").GetComponentInChildren<Smelter>();
        Object.FindFirstObjectByType<BuildingDetailsUI>().SelectBuilding(furnace.GetComponent<BuildingInstance>());
        return "Smelter selected";
    }
    public static object Extractor()
    {
        var source = GameObject.Find("UI visual review (temporary)").GetComponentInChildren<Extractor>();
        Object.FindFirstObjectByType<BuildingDetailsUI>().SelectBuilding(source.GetComponent<BuildingInstance>());
        return "Extractor selected";
    }
    private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/ScriptableObjects/" + path + ".asset");
    private static BuildingInstance Place(BuildingDefinition definition, GridPosition origin, GridSystem grid, GameObject parent, ResourceNode node = null)
    {
        var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, definition.Size), Quaternion.identity, parent.transform);
        if (!grid.TryOccupy(origin, definition.Size, go)) throw new InvalidOperationException("Visual fixture cell occupied");
        var instance = go.GetComponent<BuildingInstance>(); instance.Initialize(grid, definition, origin, definition.Size, 0, node); return instance;
    }
}
