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
    public ItemDefinition OutputItem { get; private set; }
    public bool Paused { get; private set; }
    public WarehouseInventory Warehouse => building.GridSystem.Warehouse;

    private void Awake() => building = GetComponent<BuildingInstance>();

    public void SelectItem(ItemDefinition item) => OutputItem = item;
    public void SetPaused(bool paused) => Paused = paused;

    public bool IsConnected
    {
        get
        {
            if (!isActiveAndEnabled || !building.IsInitialized || building.GridSystem == null) return false;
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

    private void LateUpdate()
    {
        if (Time.timeScale == 0f || OutputItem == null || Paused || !IsOutput) return;
        var destination = ConnectedBelt;
        if (destination == null || destination.StoredAmount != 0 || Warehouse.AvailableForOutput(OutputItem) == 0) return;
        // 벨트가 비는 주기가 출고 속도다. 수신 성공 시에만 재고를 차감한다.
        if (destination.TryReceive(OutputItem, 1, building.Origin) == 1)
            Warehouse.Remove(OutputItem, 1);
    }
}
