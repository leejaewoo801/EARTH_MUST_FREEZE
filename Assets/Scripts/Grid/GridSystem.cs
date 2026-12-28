using System.Collections.Generic;
using UnityEngine;

public class GridSystem : MonoBehaviour
{
    [SerializeField] private ProgressionCatalog progressionCatalog;
    private MilestoneProgress progress;
    public MilestoneProgress Progress => region?.World != null ? region.Progress :
        progressionCatalog == null ? null : progress ??= new MilestoneProgress(progressionCatalog);
    public bool IsUnlocked(UnlockableDefinition entry) => Progress == null || Progress.IsUnlocked(entry);

    [Header("Grid Settings (inclusive cell coordinates)")]
    [SerializeField] private int minX;
    [SerializeField] private int maxX = 19;
    [SerializeField] private int minZ;
    [SerializeField] private int maxZ = 19;
    [SerializeField] private float cellSize = 1f;
    private readonly Dictionary<GridPosition, GameObject> occupiedCells = new();
    private readonly Dictionary<GameObject, RectInt> footprints = new();
    private readonly Dictionary<GridPosition, ResourceNode> resourceCells = new();
    private readonly List<GridPosition> resourceRemovalBuffer = new();
    public int MinX => minX;
    public int MaxX => maxX;
    public int MinZ => minZ;
    public int MaxZ => maxZ;
    public int Width => maxX - minX + 1;
    public int Height => maxZ - minZ + 1;
    public float CellSize => cellSize;
    public int OccupancyVersion { get; private set; }
    internal CargoNetwork CargoNetwork { get; } = new();
    public WarehouseInventory Warehouse => CargoNetwork.Warehouse;

    private RegionState region;
    private int syncedRevision = -1;
    internal RegionState Region => region ??= new RegionState(Progress, Warehouse);
    internal RegionScene SceneView { get; private set; }

    // View의 셀 인덱스는 현재 씬에서만 사용한다. 영구 점유 정보는 RegionState에 있다.
    internal void Bind(RegionScene view, RegionState state)
    {
        SceneView = view;
        region = state;
        CargoNetwork.Bind(state);
        var definition = state.Definition;
        minX = definition.gridOrigin.x;
        minZ = definition.gridOrigin.y;
        maxX = minX + definition.gridSize.x - 1;
        maxZ = minZ + definition.gridSize.y - 1;
        cellSize = definition.cellSize;
    }

    internal void Track(BuildingInstance view)
    {
        var state = view.State;
        if (!footprints.TryGetValue(view.gameObject, out var bounds)) return;
        state.Cells.Clear();
        foreach (var p in bounds.allPositionsWithin)
        {
            var cell = new GridPosition(p.x, p.y);
            if (occupiedCells.TryGetValue(cell, out var owner) && owner == view.gameObject)
                state.Cells.Add(cell);
        }
        Region.Add(state);
    }

    // 배치 변경 때만 기존 화물망 탐색을 실행하고 씬이 없어도 쓸 수 있는 연결 결과를 남긴다.
    internal void SyncCargo()
    {
        if (syncedRevision == OccupancyVersion) return;
        CargoNetwork.Refresh();
        foreach (var owner in footprints.Keys)
        {
            if (!owner.TryGetComponent(out BuildingInstance view) || view.State == null) continue;
            if (owner.TryGetComponent(out CargoNode node))
                view.State.CargoConnected = node.HasCargoSupport;
            else if (view.Definition is ResearchBuildingDefinition { SendSurplusToCargoNetwork: true })
                view.State.CargoConnected = CargoNetwork.IsConnected(view);
        }
        syncedRevision = OccupancyVersion;
    }

    private void Update()
    {
        if (region?.World != null) return;
        SyncCargo();
        if (Time.deltaTime > 0) Region.Tick(Time.deltaTime);
    }

    public GridPosition GetGridPosition(Vector3 worldPosition)
    {
        return new GridPosition(Mathf.FloorToInt(worldPosition.x / cellSize), Mathf.FloorToInt(worldPosition.z / cellSize));
    }
    public Vector3 GetWorldPosition(GridPosition position) => new(position.x * cellSize, transform.position.y, position.z * cellSize);
    public Vector3 GetCellCenterWorldPosition(GridPosition position) => GetWorldPosition(position) + new Vector3(cellSize * 0.5f, 0f, cellSize * 0.5f);
    public Vector3 GetBuildingCenterWorldPosition(GridPosition origin, Vector2Int size) => GetWorldPosition(origin) + new Vector3(size.x * cellSize * 0.5f, 0f, size.y * cellSize * 0.5f);

    public GridPosition GetCenteredPlacementOrigin(Vector3 worldPosition, Vector2Int size)
    {
        return new GridPosition(Mathf.FloorToInt(worldPosition.x / cellSize - size.x * 0.5f + 0.5f),
            Mathf.FloorToInt(worldPosition.z / cellSize - size.y * 0.5f + 0.5f));
    }

    public bool IsValidGridPosition(GridPosition position) =>
        position.x >= minX && position.x <= maxX && position.z >= minZ && position.z <= maxZ;

    public bool CanPlace(GridPosition origin, Vector2Int size) => CanPlace(origin, size, null);

    private bool CanPlace(GridPosition origin, Vector2Int size, HashSet<GameObject> moving)
    {
        if (size.x <= 0 || size.y <= 0 || !IsValidGridPosition(origin) ||
            size.x > maxX - origin.x + 1 || size.y > maxZ - origin.z + 1)
            return false;
        for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.y; z++)
                if (occupiedCells.TryGetValue(new GridPosition(origin.x + x, origin.z + z), out var owner) &&
                    (moving == null || !moving.Contains(owner)))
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
    public bool HasBuilding(GameObject building) => footprints.ContainsKey(building);

    internal bool CanSetFootprint(GameObject owner, IReadOnlyList<GridPosition> cells)
    {
        foreach (var cell in cells)
            if (!IsValidGridPosition(cell) || (occupiedCells.TryGetValue(cell, out var current) && current != owner))
                return false;
        return cells.Count > 0;
    }

    // 비직사각형 건물의 실제 점유 칸만 바꾼다. 외접 사각형은 철거 시 탐색 범위로만 사용한다.
    internal RectInt SetFootprint(GameObject owner, IReadOnlyList<GridPosition> cells)
    {
        if (owner == null || !CanSetFootprint(owner, cells))
            throw new System.InvalidOperationException("점유할 수 없는 건물 영역입니다.");
        ReleaseBuilding(owner);
        int left = cells[0].x, right = left, bottom = cells[0].z, top = bottom;
        foreach (var cell in cells)
        {
            occupiedCells[cell] = owner;
            left = Mathf.Min(left, cell.x);
            right = Mathf.Max(right, cell.x);
            bottom = Mathf.Min(bottom, cell.z);
            top = Mathf.Max(top, cell.z);
        }
        var bounds = new RectInt(left, bottom, right - left + 1, top - bottom + 1);
        footprints.Add(owner, bounds);
        OccupancyVersion++;
        return bounds;
    }

    public bool ReleaseBuilding(GameObject building)
    {
        if (!footprints.TryGetValue(building, out RectInt footprint))
            return false;
        for (int x = footprint.xMin; x < footprint.xMax; x++)
            for (int z = footprint.yMin; z < footprint.yMax; z++)
            {
                var cell = new GridPosition(x, z);
                if (occupiedCells.TryGetValue(cell, out var owner) && owner == building)
                    occupiedCells.Remove(cell);
            }
        if (building.TryGetComponent(out BuildingInstance view)) Region.Remove(view.State);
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

    internal bool TryGetCargoSupport(GridPosition cell, out BuildingInstance source)
    {
        source = null;
        return occupiedCells.TryGetValue(cell, out var owner) && owner != null &&
            owner.TryGetComponent(out source) && CargoPipePath.IsSource(source);
    }

    // 입고·출고 모두 컨베이어 포트의 반대 면이 연결된 화물망에 닿아야 한다.
    private bool TryGetNodeRotation(GridPosition cell, LogisticsBuildingDefinition node, int preferred,
        bool exact, out int rotation)
    {
        rotation = 0;
        var ports = node.Type == LogisticsType.CargoInput ? node.InputPorts : node.OutputPorts;
        if (node.Size != Vector2Int.one || ports.Count != 1) return false;
        for (int i = 0; i < (exact ? 1 : 4); i++)
        {
            int steps = (preferred + i) % 4;
            var outward = GridDirectionUtility.Rotate(ports[0].Direction, steps);
            if (!TryGetCargoSupport(CargoPipe.Step(cell, outward, -1), out var source) ||
                !CargoNetwork.IsConnected(source) || TryGetCargoSupport(CargoPipe.Step(cell, outward, 1), out _))
                continue;
            rotation = steps;
            return true;
        }
        return false;
    }

    public bool TrySnapCargoNode(Vector3 pointer, LogisticsBuildingDefinition node, int preferredRotation,
        out GridPosition origin, out int rotation)
    {
        var cursor = GetGridPosition(pointer);
        origin = cursor;
        rotation = preferredRotation;
        if (node == null || node.Type is not (LogisticsType.CargoInput or LogisticsType.CargoOutput)) return false;
        // 파이프 위에서는 십자 중심에서도 가장 가까운 외곽까지 찾는다.
        float radius = TryGetCargoSupport(cursor, out _) ? 4.5f : 1.75f;
        int range = Mathf.CeilToInt(radius);
        float nearest = radius * radius;
        bool found = false;
        var point = new Vector2(pointer.x / cellSize, pointer.z / cellSize);
        for (int x = cursor.x - range; x <= cursor.x + range; x++)
        for (int z = cursor.z - range; z <= cursor.z + range; z++)
        {
            var candidate = new GridPosition(x, z);
            float distance = (new Vector2(x + 0.5f, z + 0.5f) - point).sqrMagnitude;
            if (distance > nearest || !CanPlace(candidate, Vector2Int.one) ||
                !TryGetNodeRotation(candidate, node, preferredRotation, false, out int steps)) continue;
            if (found && distance == nearest && (rotation == preferredRotation || steps != preferredRotation)) continue;
            origin = candidate;
            rotation = steps;
            nearest = distance;
            found = true;
        }
        return found;
    }

    public bool CanPlaceBuilding(GridPosition origin, Vector2Int size, BuildingDefinition definition,
        out ResourceNode resourceNode, int? rotationSteps = null)
    {
        resourceNode = null;
        if (definition == null || !IsUnlocked(definition) || definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoPipe } ||
            !CanPlace(origin, size))
            return false;
        if (definition.LimitWorldCount && region?.World != null)
        {
            if (region.World.Count(definition) >= definition.MaxWorldCount) return false;
        }
        else if (definition.LimitWorldCount)
        {
            int count = 0;
            foreach (var placed in BuildingInstance.ActiveInstances)
                if (placed.Definition == definition && placed.GridSystem != null &&
                    placed.GridSystem.HasBuilding(placed.gameObject) && ++count >= definition.MaxWorldCount)
                    return false;
        }
        return CheckSite(origin, size, definition, out resourceNode, rotationSteps);
    }

    internal bool CanRelocate(BuildingInstance building, GridPosition origin, HashSet<GameObject> moving,
        out ResourceNode node)
    {
        node = null;
        if (building == null || !building.CanMove || building.GridSystem != this ||
            !CanPlace(origin, building.Size, moving) ||
            !CheckSite(origin, building.Size, building.Definition, out node, building.RotationSteps)) return false;
        // 다른 광종으로 옮길 때 기존 출력과 새 생산품이 섞이지 않도록 한다.
        return node == null || !building.TryGetComponent(out Miner miner) || miner.StoredAmount == 0 ||
            miner.OutputItem == node.Definition.ExtractedItem;
    }

    private bool CheckSite(GridPosition origin, Vector2Int size, BuildingDefinition definition,
        out ResourceNode resourceNode, int? rotationSteps)
    {
        resourceNode = null;
        if (definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoInput or LogisticsType.CargoOutput } cargoNode)
            return size == Vector2Int.one &&
                TryGetNodeRotation(origin, cargoNode, rotationSteps ?? 0, rotationSteps.HasValue, out _);
        // 자원 조건은 생산 건물만 가지며, 기존처럼 모든 점유 칸을 검사한다.
        if (definition is not ProductionBuildingDefinition production || !production.RequiresResourceNode)
            return true;
        for (int x = 0; x < size.x; x++)
        {
            for (int z = 0; z < size.y; z++)
            {
                if (!TryGetResourceNode(new GridPosition(origin.x + x, origin.z + z), out ResourceNode node) ||
                    node == null || !node.HasResources ||
                    !production.SupportsResource(node.Definition) ||
                    (Progress != null && !IsUnlocked(node.Definition.ExtractedItem)))
                    return false;
                if (resourceNode == null) resourceNode = node;
            }
        }
        return resourceNode != null;
    }

    private void OnValidate()
    {
        maxX = Mathf.Max(minX, maxX);
        maxZ = Mathf.Max(minZ, maxZ);
        cellSize = Mathf.Max(0.01f, cellSize);
    }
}
