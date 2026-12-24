using System.Collections.Generic;
using UnityEngine;

public class BuildingInstance : MonoBehaviour
{
    private static readonly HashSet<BuildingInstance> activeInstances = new();
    public static IEnumerable<BuildingInstance> ActiveInstances => activeInstances;
    public GridSystem GridSystem { get; private set; }
    public BuildingDefinition Definition { get; private set; }
    public GridPosition Origin { get; private set; }
    public Vector2Int Size { get; private set; }
    public int RotationSteps { get; private set; }
    public ResourceNode ResourceNode { get; private set; }
    public bool IsInitialized => Definition != null;
    public bool CanSelect => isActiveAndEnabled && IsInitialized &&
        !CargoPipePath.IsSource(this) && GridSystem != null && GridSystem.HasBuilding(gameObject);
    // 일반 건물은 설치 시 변환한 좌표를 보관한다. 벨트의 양 끝은 경로 확정 후에도 바뀔 수 있다.
    private PlacedBuildingPort[] inputs = System.Array.Empty<PlacedBuildingPort>();
    private PlacedBuildingPort[] outputs = System.Array.Empty<PlacedBuildingPort>();
    private Conveyor conveyor;
    private List<Renderer> hiddenDuringMove;
    private int receiverRevision = -1;
    private ItemReceiver[] receivers;
    private int nextOutput;
    private GridDirection cachedBeltDirection;
    public int InputPortCount => inputs.Length;
    public int OutputPortCount => outputs.Length;
    public bool HasInput => InputPortCount > 0;
    public bool HasOutput => OutputPortCount > 0;

    // 이전 단일 포트 조회 API는 첫 포트를 반환한다. 연결 판정에는 아래 전체 포트 조회를 사용한다.
    public GridDirection OutputDirection => HasOutput ? GetOutputPort(0).Direction : GridDirectionUtility.FromRotationSteps(RotationSteps);
    public GridDirection InputDirection => HasInput ? GetInputPort(0).Direction : GridDirectionUtility.Opposite(OutputDirection);
    public GridDirection TransportInputDirection => InputDirection;
    public GridDirection TransportOutputDirection => OutputDirection;

    public PlacedBuildingPort GetInputPort(int index) => conveyor != null && index == 0
        ? new PlacedBuildingPort(Origin, conveyor.InputSide) : inputs[index];
    public PlacedBuildingPort GetOutputPort(int index) => conveyor != null && index == 0
        ? new PlacedBuildingPort(Origin, conveyor.OutputDirection) : outputs[index];

    public bool HasInputAt(GridPosition cell, GridDirection side)
    {
        for (int i = 0; i < InputPortCount; i++)
        {
            var port = GetInputPort(i);
            if (port.Cell == cell && port.Direction == side) return true;
        }
        return false;
    }

    public bool HasOutputAt(GridPosition cell, GridDirection side)
    {
        for (int i = 0; i < OutputPortCount; i++)
        {
            var port = GetOutputPort(i);
            if (port.Cell == cell && port.Direction == side) return true;
        }
        return false;
    }

    public bool AcceptsFrom(GridPosition source)
    {
        for (int i = 0; i < InputPortCount; i++)
            if (GetInputPort(i).AdjacentCell == source) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => activeInstances.Clear();
    private void OnEnable() => activeInstances.Add(this);
    private void OnDisable() => activeInstances.Remove(this);

    public void Initialize(GridSystem gridSystem, BuildingDefinition definition, GridPosition origin,
        Vector2Int size, int rotationSteps, ResourceNode resourceNode)
    {
        GridSystem = gridSystem;
        Definition = definition;
        Origin = origin;
        Size = size;
        RotationSteps = ((rotationSteps % 4) + 4) % 4;
        ResourceNode = resourceNode;
        TryGetComponent(out Conveyor transport);
        conveyor = definition.UsesConveyorPath ? transport : null;
        inputs = ResolvePorts(definition.InputPorts);
        outputs = ResolvePorts(definition.OutputPorts);
        receivers = new ItemReceiver[outputs.Length];
        receiverRevision = -1;

        // 프리팹을 공유해도 각 인스턴스는 자신에게 지정된 정의의 설정을 사용한다.
        if (definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoElevator })
            gridSystem.CargoNetwork.RegisterElevator(this);
        // 다른 연구 시설도 같은 프리팹을 사용하므로 실제 설치한 중앙 센터에만 추가한다.
        if (definition is ResearchBuildingDefinition { IsMilestoneFacility: true } &&
            gridSystem.Progress != null && !TryGetComponent<CentralTechnologyCenter>(out _))
            gameObject.AddComponent<CentralTechnologyCenter>();
        if (definition is StorageBuildingDefinition { IsContainer: true } container && TryGetComponent(out ItemContainer inventory))
            inventory.InitializeInventory(this, container);
        if (definition is ProcessingBuildingDefinition processing && TryGetComponent(out RecipeProcessor processor))
            processor.InitializeRecipe(this, processing);
        if (definition is ProductionBuildingDefinition production && TryGetComponent(out Miner miner))
            miner.InitializeProduction(this, production);
        if (definition is LogisticsBuildingDefinition { UsesTransportRate: true } logistics && transport != null)
            transport.InitializeRate(logistics.BaseTransportPerMinute);
    }

    // 이동 중에도 점유와 생산은 유지하고, 직접 숨긴 렌더러만 복원한다.
    internal void SetMovePreview(bool active)
    {
        if (active)
        {
            hiddenDuringMove ??= new List<Renderer>();
            HideIfMoving(gameObject);
        }
        else if (hiddenDuringMove != null)
        {
            foreach (var renderer in hiddenDuringMove)
                if (renderer != null) renderer.forceRenderingOff = false;
            hiddenDuringMove = null;
        }
    }

    internal void HideIfMoving(GameObject visual)
    {
        if (hiddenDuringMove == null) return;
        foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            hiddenDuringMove.Add(renderer);
        }
    }

    // 위치와 연결만 갱신해 제작 진행도와 보관 중인 아이템을 유지한다.
    internal void Relocate(GridPosition origin, ResourceNode node)
    {
        Origin = origin;
        ResourceNode = node;
        transform.position = GridSystem.GetBuildingCenterWorldPosition(origin, Size);
        inputs = ResolvePorts(Definition.InputPorts);
        outputs = ResolvePorts(Definition.OutputPorts);
        receiverRevision = -1;
        if (Definition is ProductionBuildingDefinition production && TryGetComponent(out Miner miner))
            miner.InitializeProduction(this, production);
    }

    private PlacedBuildingPort[] ResolvePorts(IReadOnlyList<BuildingPort> ports)
    {
        if (ports.Count == 0) return System.Array.Empty<PlacedBuildingPort>();
        var result = new PlacedBuildingPort[ports.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = ports[i].Resolve(Origin, Definition.Size, RotationSteps);
        return result;
    }

    // 단일 방향으로 조회하는 기존 호출도 중앙이 아닌 실제 포트 칸을 우선 사용한다.
    public GridPosition GetEdgeCell(GridDirection direction)
    {
        for (int i = 0; i < OutputPortCount; i++)
        {
            var port = GetOutputPort(i);
            if (port.Direction == direction) return port.Cell;
        }
        for (int i = 0; i < InputPortCount; i++)
        {
            var port = GetInputPort(i);
            if (port.Direction == direction) return port.Cell;
        }
        return GetEdgeCell(Origin, Size, direction);
    }

    public static GridPosition GetEdgeCell(GridPosition origin, Vector2Int size, GridDirection direction)
    {
        switch (direction)
        {
            case GridDirection.East: return new GridPosition(origin.x + size.x - 1, origin.z + (size.y - 1) / 2);
            case GridDirection.West: return new GridPosition(origin.x, origin.z + (size.y - 1) / 2);
            case GridDirection.North: return new GridPosition(origin.x + (size.x - 1) / 2, origin.z + size.y - 1);
            case GridDirection.South: return new GridPosition(origin.x + (size.x - 1) / 2, origin.z);
            default: return origin;
        }
    }

    public GridPosition GetAdjacentCell(GridDirection direction)
    {
        GridPosition edge = GetEdgeCell(direction);
        GridPosition offset = GridDirectionUtility.ToOffset(direction);
        return new GridPosition(edge.x + offset.x, edge.z + offset.z);
    }

    public bool TryPushOne(ItemBuffer buffer, bool conveyorOnly = false, int outputIndex = -1)
    {
        if (Time.timeScale == 0f || !HasOutput || GridSystem == null || buffer == null || buffer.IsEmpty ||
            outputIndex < -1 || outputIndex >= OutputPortCount)
            return false;

        // 설치·철거 또는 벨트 방향 변경 시에만 포트별 수신 대상을 다시 탐색한다.
        if (receiverRevision != GridSystem.OccupancyVersion ||
            (conveyor != null && cachedBeltDirection != conveyor.OutputDirection))
        {
            receiverRevision = GridSystem.OccupancyVersion;
            if (conveyor != null) cachedBeltDirection = conveyor.OutputDirection;
            for (int i = 0; i < OutputPortCount; i++)
            {
                receivers[i] = null;
                if (GridSystem.TryGetBuildingAt(GetOutputPort(i).AdjacentCell, out GameObject target) && target != null)
                    target.TryGetComponent(out receivers[i]);
            }
        }

        // 포트 전용 생산품은 해당 포트가 막혀도 다른 경로로 우회하지 않는다.
        int count = outputIndex >= 0 ? 1 : receivers.Length;
        for (int offset = 0; offset < count; offset++)
        {
            int i = outputIndex >= 0 ? outputIndex : (nextOutput + offset) % receivers.Length;
            var receiver = receivers[i];
            if (receiver == null || !receiver.isActiveAndEnabled) continue;
            if (conveyorOnly && receiver is not Conveyor) continue;
            if (receiver.TryReceive(buffer.Item, 1, GetOutputPort(i).Cell) <= 0) continue;
            buffer.Remove(1);
            nextOutput = (i + 1) % receivers.Length;
            return true;
        }
        return false;
    }

    private void OnDestroy()
    {
        activeInstances.Remove(this);
        if (GridSystem != null)
            GridSystem.ReleaseBuilding(gameObject);
    }
}
