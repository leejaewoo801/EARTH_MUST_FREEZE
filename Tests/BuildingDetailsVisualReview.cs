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
        var source = Asset<BuildingDefinition>("Buildings/BD_Container");
        var storage = Place(source, new GridPosition(14, 9), grid, parent).GetComponent<ItemContainer>();
        var separator = Place(Asset<BuildingDefinition>("Buildings/BD_MetalSeparatorMk1"), new GridPosition(8, 8), grid, parent).GetComponent<RecipeProcessor>();
        for (int x = 11; x <= 13; x++)
        {
            var belt = Place(Asset<BuildingDefinition>("Buildings/BD_ConveyorBelt"), new GridPosition(x, 9), grid, parent).GetComponent<Conveyor>();
            belt.Configure(GridDirection.West, GridDirection.East);
        }
        var trasher = Asset<ItemDefinition>("Items/ID_Trasher");
        var ingot = Asset<ItemDefinition>("Items/ID_IronIngot");
        storage.TryReceive(trasher, 247, new GridPosition(13, 9));
        storage.TryReceive(ingot, 282, new GridPosition(13, 9));
        separator.TrySelectRecipe(1, separator.Definition.DefaultRecipe);
        separator.TryReceive(trasher, 65, new GridPosition(7, 9));
        var minerDefinition = Asset<BuildingDefinition>("Buildings/BD_Miner");
        var node = Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None).First();
        var nodeCell = grid.GetGridPosition(node.transform.position);
        var miner = Place(minerDefinition, nodeCell, grid, parent, node).GetComponent<Miner>();
        await Task.Delay(80);
        var buffer = (ItemBuffer)typeof(Miner).GetField("outputBuffer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(miner);
        buffer.Add(trasher, 17);
        Object.FindFirstObjectByType<BuildingDetailsUI>().SelectBuilding(storage.GetComponent<BuildingInstance>());
        return new { kind = "Container", items = storage.StoredAmount, slots = storage.UsedSlotCount };
    }
    public static object RecipeProcessor()
    {
        var separator = GameObject.Find("UI visual review (temporary)").GetComponentInChildren<RecipeProcessor>();
        Object.FindFirstObjectByType<BuildingDetailsUI>().SelectBuilding(separator.GetComponent<BuildingInstance>());
        return "RecipeProcessor selected";
    }
    public static object Miner()
    {
        var source = GameObject.Find("UI visual review (temporary)").GetComponentInChildren<Miner>();
        Object.FindFirstObjectByType<BuildingDetailsUI>().SelectBuilding(source.GetComponent<BuildingInstance>());
        return "Miner selected";
    }
    private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/ScriptableObjects/" + path + ".asset");
    private static BuildingInstance Place(BuildingDefinition definition, GridPosition origin, GridSystem grid, GameObject parent, ResourceNode node = null)
    {
        var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, definition.Size), Quaternion.identity, parent.transform);
        if (!grid.TryOccupy(origin, definition.Size, go)) throw new InvalidOperationException("Visual fixture cell occupied");
        var instance = go.GetComponent<BuildingInstance>(); instance.Initialize(grid, definition, origin, definition.Size, 0, node); return instance;
    }
}
