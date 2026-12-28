using System.Collections.Generic;

// 용량과 입출고가 같은 연결 판정을 사용한다. 그리드가 바뀌면 한 번만 탐색한다.
internal sealed class CargoNetwork
{
    private BuildingInstance elevator;
    private RegionState region;
    public WarehouseInventory Warehouse { get; private set; } = new();

    internal void Bind(RegionState state)
    {
        region = state;
        Warehouse = state.Warehouse;
    }
    private readonly Queue<BuildingInstance> pending = new();
    private readonly HashSet<BuildingInstance> visited = new();
    private readonly List<GridPosition> cells = new(65);
    private int revision = -1;

    public void RegisterElevator(BuildingInstance source)
    {
        elevator = source;
        revision = -1;
        if (region == null) Refresh();
    }

    public bool IsConnected(BuildingInstance source)
    {
        Refresh();
        return visited.Contains(source) && (CargoPipePath.IsSource(source) ||
            source.Definition is ResearchBuildingDefinition { SendSurplusToCargoNetwork: true });
    }

    public void Refresh()
    {
        if (elevator == null || !elevator.IsInitialized)
        {
            visited.Clear();
            if (region == null) Warehouse.SetCapacity(0);
            return;
        }
        var grid = elevator.GridSystem;
        if (revision == grid.OccupancyVersion) return;
        revision = grid.OccupancyVersion;
        visited.Clear();
        if (!grid.HasBuilding(elevator.gameObject))
        {
            if (region == null) Warehouse.SetCapacity(0);
            return;
        }
        visited.Add(elevator);
        pending.Enqueue(elevator);
        int total = 0;
        while (pending.Count > 0)
        {
            var building = pending.Dequeue();
            var definition = (LogisticsBuildingDefinition)building.Definition;
            total += definition.AddedInventoryCapacity;
            // 저장소끼리는 이어지지만 저장소를 거쳐 다른 파이프에 연결되지는 않는다.
            if (CargoPipePath.IsSource(building))
            {
                var center = grid.GetGridPosition(building.transform.position);
                for (int i = 0; i < 4; i++)
                {
                    var direction = (GridDirection)i;
                    if (!CargoPipePath.Connected(building, direction)) continue;
                    var next = CargoPipe.At(grid, CargoPipe.Step(center, direction, CargoPipePath.CenterSpacing(building)));
                    if (next == null || (next.Connections & CargoPipe.Bit(GridDirectionUtility.Opposite(direction))) == 0) continue;
                    var neighbour = next.GetComponent<BuildingInstance>();
                    if (visited.Add(neighbour)) pending.Enqueue(neighbour);
                }
            }

            if (building.TryGetComponent(out CargoPipe pipe))
            {
                // 꺾인 파이프의 빈 모서리는 실제 점유 칸에 포함되지 않는다.
                CargoPipe.GetCells(pipe.Center, pipe.Shape, cells);
                foreach (var cell in cells)
                    for (int i = 0; i < 4; i++)
                        VisitStorage(grid, CargoPipe.Step(cell, (GridDirection)i, 1), pipe.gameObject);
            }
            else
            {
                var origin = building.Origin;
                var size = building.Size;
                for (int x = origin.x; x < origin.x + size.x; x++)
                {
                    VisitStorage(grid, new GridPosition(x, origin.z - 1));
                    VisitStorage(grid, new GridPosition(x, origin.z + size.y));
                }
                for (int z = origin.z; z < origin.z + size.y; z++)
                {
                    VisitStorage(grid, new GridPosition(origin.x - 1, z));
                    VisitStorage(grid, new GridPosition(origin.x + size.x, z));
                }
            }
        }
        if (region == null) Warehouse.SetCapacity(total);
        else region.SetCapacity(total);
    }

    private void VisitStorage(GridSystem grid, GridPosition cell, UnityEngine.GameObject self = null)
    {
        if (!grid.TryGetBuildingAt(cell, out var owner) || owner == self ||
            !owner.TryGetComponent(out BuildingInstance building)) return;
        // 연구 시설은 입고만 가능하다. 저장 용량이나 다음 연결 지점을 제공하지 않는다.
        if (building.Definition is ResearchBuildingDefinition { SendSurplusToCargoNetwork: true })
            visited.Add(building);
        else if (building.Definition is StorageBuildingDefinition { IsContainer: false } && visited.Add(building))
            pending.Enqueue(building);
    }
}
