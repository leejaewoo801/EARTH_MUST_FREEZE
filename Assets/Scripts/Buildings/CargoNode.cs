using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
public sealed class CargoNode : ItemReceiver
{
    private BuildingInstance building;
    private BuildingInstance support;
    private BuildingInstance neighbour;
    private Conveyor belt;
    private int revision = -1;

    public bool IsOutput => building.Definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoOutput };
    public ItemDefinition OutputItem => building.State?.CargoItem;
    public bool Paused => building.State?.CargoPaused ?? false;
    public WarehouseInventory Warehouse => building.GridSystem.Warehouse;

    private void Awake() => building = GetComponent<BuildingInstance>();

    public void SelectItem(ItemDefinition item) => building.State.CargoItem = item;
    public void SetPaused(bool paused) => building.State.CargoPaused = paused;

    public bool IsConnected => isActiveAndEnabled && HasCargoSupport;

    // 씬 표시 여부와 관계없이 그리드의 실제 배치로만 연결을 판정한다.
    internal bool HasCargoSupport
    {
        get
        {
            if (!building.IsInitialized || building.GridSystem == null) return false;
            var grid = building.GridSystem;
            if (revision != grid.OccupancyVersion)
            {
                revision = grid.OccupancyVersion;
                support = neighbour = null;
                belt = null;
                if (!grid.HasBuilding(gameObject)) return false;
                var port = IsOutput ? building.GetOutputPort(0) : building.GetInputPort(0);
                grid.TryGetCargoSupport(CargoPipe.Step(port.Cell, port.Direction, -1), out support);
                if (grid.TryGetBuildingAt(port.AdjacentCell, out var target) && target != null &&
                    target.TryGetComponent(out belt)) neighbour = target.GetComponent<BuildingInstance>();
            }
            return support != null && grid.CargoNetwork.IsConnected(support);
        }
    }

    public Conveyor ConnectedBelt
    {
        get
        {
            if (!IsConnected || belt == null || !belt.isActiveAndEnabled || !neighbour.IsInitialized) return null;
            if (IsOutput) return neighbour.AcceptsFrom(building.Origin) ? belt : null;
            for (int i = 0; i < neighbour.OutputPortCount; i++)
                if (neighbour.GetOutputPort(i).AdjacentCell == building.Origin) return belt;
            return null;
        }
    }

    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (Time.timeScale == 0f || amount <= 0 || IsOutput || !building.AcceptsFrom(sourceCell) ||
            ConnectedBelt == null) return 0;
        // 거절하면 컨베이어가 아이템을 그대로 보유하고 다음 프레임에 재시도한다.
        return Warehouse.Add(item, 1);
    }

}
