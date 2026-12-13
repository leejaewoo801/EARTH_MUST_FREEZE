using System.Collections.Generic;
using UnityEngine;

public class GridSystem : MonoBehaviour
{
    [Header("Grid Settings")]
    [SerializeField] private int width = 20;
    [SerializeField] private int height = 20;
    [SerializeField] private float cellSize = 1f;
    private readonly Dictionary<GridPosition, GameObject> occupiedCells = new();
    private readonly Dictionary<GameObject, RectInt> footprints = new();
    private readonly Dictionary<GridPosition, ResourceNode> resourceCells = new();
    private readonly List<GridPosition> resourceRemovalBuffer = new();
    public int Width => width;
    public int Height => height;
    public float CellSize => cellSize;
    public int OccupancyVersion { get; private set; }

    public GridPosition GetGridPosition(Vector3 worldPosition)
    {
        Vector3 local = worldPosition - transform.position;
        return new GridPosition(Mathf.FloorToInt(local.x / cellSize), Mathf.FloorToInt(local.z / cellSize));
    }
    public Vector3 GetWorldPosition(GridPosition position) => transform.position + new Vector3(position.x * cellSize, 0f, position.z * cellSize);
    public Vector3 GetCellCenterWorldPosition(GridPosition position) => GetWorldPosition(position) + new Vector3(cellSize * 0.5f, 0f, cellSize * 0.5f);
    public Vector3 GetBuildingCenterWorldPosition(GridPosition origin, Vector2Int size) => GetWorldPosition(origin) + new Vector3(size.x * cellSize * 0.5f, 0f, size.y * cellSize * 0.5f);

    public GridPosition GetCenteredPlacementOrigin(Vector3 worldPosition, Vector2Int size)
    {
        Vector3 local = worldPosition - transform.position;
        return new GridPosition(Mathf.FloorToInt(local.x / cellSize - size.x * 0.5f + 0.5f),
            Mathf.FloorToInt(local.z / cellSize - size.y * 0.5f + 0.5f));
    }

    public bool IsValidGridPosition(GridPosition position) => position.x >= 0 && position.x < width && position.z >= 0 && position.z < height;

    public bool CanPlace(GridPosition origin, Vector2Int size)
    {
        if (size.x <= 0 || size.y <= 0 || origin.x < 0 || origin.z < 0 ||
            origin.x > width - size.x || origin.z > height - size.y)
            return false;
        for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.y; z++)
                if (occupiedCells.ContainsKey(new GridPosition(origin.x + x, origin.z + z)))
                    return false;
        return true;
    }

    public bool TryOccupy(GridPosition origin, Vector2Int size, GameObject building)
    {
        if (building == null || footprints.ContainsKey(building) || !CanPlace(origin, size))
            return false;
        for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.y; z++)
                occupiedCells.Add(new GridPosition(origin.x + x, origin.z + z), building);
        footprints.Add(building, new RectInt(origin.x, origin.z, size.x, size.y));
        OccupancyVersion++;
        return true;
    }

    public bool TryGetBuildingAt(GridPosition position, out GameObject building) => occupiedCells.TryGetValue(position, out building);

    public bool ReleaseBuilding(GameObject building)
    {
        if (!footprints.TryGetValue(building, out RectInt footprint))
            return false;
        for (int x = footprint.xMin; x < footprint.xMax; x++)
            for (int z = footprint.yMin; z < footprint.yMax; z++)
                occupiedCells.Remove(new GridPosition(x, z));
        footprints.Remove(building);
        OccupancyVersion++;
        return true;
    }

    public bool TryRemoveBuilding(GridPosition position, out GameObject building)
    {
        if (!occupiedCells.TryGetValue(position, out building))
            return false;
        return ReleaseBuilding(building);
    }

    public bool TryRegisterResourceNode(ResourceNode node, GridPosition position)
    {
        if (node == null || !IsValidGridPosition(position) || resourceCells.ContainsKey(position))
            return false;
        resourceCells.Add(position, node);
        return true;
    }

    public void UnregisterResourceNode(ResourceNode node)
    {
        resourceRemovalBuffer.Clear();
        foreach (KeyValuePair<GridPosition, ResourceNode> pair in resourceCells)
            if (pair.Value == node)
                resourceRemovalBuffer.Add(pair.Key);
        foreach (GridPosition cell in resourceRemovalBuffer)
            resourceCells.Remove(cell);
    }

    public bool TryGetResourceNode(GridPosition position, out ResourceNode node) => resourceCells.TryGetValue(position, out node);

    public bool CanPlaceBuilding(GridPosition origin, Vector2Int size, BuildingDefinition definition, out ResourceNode resourceNode)
    {
        resourceNode = null;
        if (definition == null || !CanPlace(origin, size))
            return false;
        // 자원 조건은 생산 건물만 가지며, 기존처럼 모든 점유 칸을 검사한다.
        if (definition is not ProductionBuildingDefinition production || !production.RequiresResourceNode)
            return true;
        for (int x = 0; x < size.x; x++)
        {
            for (int z = 0; z < size.y; z++)
            {
                if (!TryGetResourceNode(new GridPosition(origin.x + x, origin.z + z), out ResourceNode node) ||
                    node == null || !node.HasResources ||
                    (production.RequiredResource != null && node.Definition != production.RequiredResource))
                    return false;
                if (resourceNode == null) resourceNode = node;
            }
        }
        return resourceNode != null;
    }

    private void OnValidate()
    {
        width = Mathf.Max(1, width);
        height = Mathf.Max(1, height);
        cellSize = Mathf.Max(0.01f, cellSize);
    }
}
