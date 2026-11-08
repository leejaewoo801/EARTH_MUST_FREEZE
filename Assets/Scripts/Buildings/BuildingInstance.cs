using System.Collections.Generic;
using UnityEngine;

public class BuildingInstance : MonoBehaviour
{
    // 현재 존재하는 모든 건물
    private static readonly HashSet<BuildingInstance> activeInstance = new();

    public static IEnumerable<BuildingInstance> ActiveInstance => activeInstance;

    public GridSystem GridSystem { get; private set; }

    public BuildingDefinition Definition { get; private set; }

    public GridPosition Origin { get; private set; }

    public Vector2Int Size { get; private set; }

    public int RotationSteps { get; private set; }

    public ResourceNode ResourceNode { get; private set; }

    public bool IsInitialized => Definition != null;

    // 기본 건물의 출력 방향
    public GridDirection OutputDirection => GridDirectionUtility.FromRotationSteps(RotationSteps);

    // 기본 건물의 입력 방향
    public GridDirection InputDirection => GridDirectionUtility.Opposite(OutputDirection);

    private void OnEnable()
    {
        activeInstance.Add(this);
    }

    private void OnDisable()
    {
        activeInstance.Remove(this);
    }

    // 설치 직후 BuildingPlacementManager에서 호출
    public void Initialize(GridSystem gridSystem, BuildingDefinition definition, GridPosition origin, Vector2Int size, int rotationSteps, ResourceNode resourceNode)
    {
        GridSystem = gridSystem;
        Definition = definition;
        Origin = origin;
        Size = size;

        RotationSteps = ((rotationSteps % 4) + 4) % 4;

        ResourceNode = resourceNode;
    }

    // 특정 방향에 있는 건물 가장자리 셀
    public GridPosition GetEdgeCell(GridDirection direction)
    {
        switch (direction)
        {
            case GridDirection.East:
                return new GridPosition(Origin.x + Size.x - 1, Origin.z + (Size.y - 1) / 2);

            case GridDirection.West:
                return new GridPosition(Origin.x, Origin.z + (Size.y - 1) / 2);

            case GridDirection.North:
                return new GridPosition(Origin.x + (Size.x - 1) / 2, Origin.z + Size.y - 1);

            case GridDirection.South:
                return new GridPosition(Origin.x + (Size.y - 1) / 2, Origin.z);

            default:
                return Origin;
        }
    }

    // 건물 바로 바깥쪽 셀
    public GridPosition GetAdjacentCell(GridDirection direction)
    {
        GridPosition edge = GetEdgeCell(direction);

        GridPosition offset = GridDirectionUtility.ToOffset(direction);

        return new GridPosition(edge.x + offset.x, edge.z + offset.z);
    }

    // 기본 OutputDirection으로 전달
    public bool TryPushOne(ItemBuffer outputBuffer)
    {
        return TryPushOne(outputBuffer, OutputDirection);
    }

    // 지정된 방향으로 아이템 하나 전달
    public bool TryPushOne(ItemBuffer outputBuffer, GridDirection outputDirection)
    {
        if (GridSystem == null || outputBuffer == null || outputBuffer.IsEmpty)
            return false;

        GridPosition targetCell = GetAdjacentCell(outputDirection);

        if (!GridSystem.TryGetBuildingAt(targetCell, out GameObject targetBuilding))
            return false;

        ItemReceiver receiver = targetBuilding.GetComponent<ItemReceiver>();

        if (receiver == null)
            return false;

        GridPosition sourceCell = GetEdgeCell(outputDirection);

        int accepted = receiver.TryReceive(outputBuffer.Item, 1, sourceCell);

        if (accepted <= 0)
            return false;

        outputBuffer.Remove(accepted);

        return true;
    }
}
