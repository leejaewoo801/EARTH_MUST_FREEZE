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
        Definition is not LogisticsBuildingDefinition { Type: LogisticsType.CargoElevator } &&
        GridSystem != null && GridSystem.HasBuilding(gameObject);
    public bool CanMove => CanSelect && Definition is not LogisticsBuildingDefinition { Type: LogisticsType.CargoPipe };
    // 일반 건물은 설치 시 변환한 좌표를 보관한다. 벨트의 양 끝은 경로 확정 후에도 바뀔 수 있다.
    private PlacedBuildingPort[] inputs = System.Array.Empty<PlacedBuildingPort>();
    private PlacedBuildingPort[] outputs = System.Array.Empty<PlacedBuildingPort>();
    private Conveyor conveyor;
    private List<Renderer> hiddenDuringMove;
    public BuildingState State { get; private set; }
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
        Bind(gridSystem, new BuildingState(gridSystem.Region, definition, origin, size, ((rotationSteps % 4) + 4) % 4),
            resourceNode, false);
    }

    // 복원 시에는 점유와 생산 상태가 이미 있으므로 View만 연결한다.
    internal void Bind(GridSystem gridSystem, BuildingState state, ResourceNode resourceNode, bool restoring)
    {
        State = state;
        GridSystem = gridSystem;
        var definition = Definition = state.Definition;
        Origin = state.Origin;
        Size = state.Size;
        RotationSteps = state.RotationSteps;
        ResourceNode = resourceNode;
        TryGetComponent(out Conveyor transport);
        conveyor = definition.UsesConveyorPath ? transport : null;
        inputs = state.Inputs ??= ResolvePorts(definition.InputPorts);
        outputs = state.Outputs ??= ResolvePorts(definition.OutputPorts);
        if (gridSystem.SceneView != null)
            transform.SetParent(gridSystem.SceneView.ParentFor(definition), true);
        if (!restoring)
        {
            if (TryGetComponent(out CargoPipe pipe))
            {
                state.PipeCenter = pipe.Center;
                state.PipeLinks = pipe.Connections;
                state.PipeShape = pipe.Shape;
            }
            gridSystem.Track(this);
        }

        // 프리팹을 공유해도 각 인스턴스는 자신에게 지정된 정의의 설정을 사용한다.
        if (definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoElevator })
            gridSystem.CargoNetwork.RegisterElevator(this);
        // 다른 연구 시설도 같은 프리팹을 사용하므로 실제 설치한 중앙 센터에만 추가한다.
        if (definition is ResearchBuildingDefinition { IsMilestoneFacility: true } &&
            gridSystem.Progress != null && !TryGetComponent<CentralTechnologyCenter>(out _))
            gameObject.AddComponent<CentralTechnologyCenter>();
        if (definition is StorageBuildingDefinition { IsContainer: true } container && TryGetComponent(out ItemContainer inventory))
            inventory.Bind(state, container);
        if (definition is ProcessingBuildingDefinition processing && TryGetComponent(out RecipeProcessor processor))
        {
            if (!restoring)
            {
                state.Processor = new ProcessorState();
                state.Processor.InitializeRecipe(state, processing);
            }
            processor.Bind(state.Processor);
        }
        if (definition is ProductionBuildingDefinition && TryGetComponent(out Miner miner))
        {
            if (resourceNode != null) resourceNode.EnsureRegistered();
            miner.Bind(State, resourceNode?.State, restoring);
        }
        if (definition is LogisticsBuildingDefinition { UsesTransportRate: true } logistics && transport != null)
        {
            transport.Bind(state, logistics.BaseTransportPerMinute);
            if (conveyor != null)
            {
                if (restoring) conveyor.Configure(inputs[0].Direction, outputs[0].Direction);
                else
                {
                    inputs[0] = GetInputPort(0);
                    outputs[0] = GetOutputPort(0);
                }
            }
        }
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
        State.Origin = origin;
        State.Inputs = inputs;
        State.Outputs = outputs;
        if (conveyor != null)
        {
            inputs[0] = GetInputPort(0);
            outputs[0] = GetOutputPort(0);
        }
        GridSystem.Track(this);
        if (Definition is ProductionBuildingDefinition && TryGetComponent(out Miner miner))
            miner.Bind(State, ResourceNode?.State);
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

    public bool TryPushOne(ItemBuffer buffer, bool conveyorOnly = false, int outputIndex = -1) =>
        State != null && State.TryPushOne(buffer, conveyorOnly, outputIndex);

    private void OnDestroy()
    {
        activeInstances.Remove(this);
        // 다중 월드에서는 명시적인 철거·이동만 점유를 해제한다.
        if (GridSystem != null && State?.Region.World == null)
            GridSystem.ReleaseBuilding(gameObject);
    }
}
