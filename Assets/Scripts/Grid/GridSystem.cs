using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public class GridSystem : MonoBehaviour
{
    [Header("Grid Settings")]
    [SerializeField] private int width = 20;
    [SerializeField] private int height = 20;
    [SerializeField] private float cellSize = 1f;

    // 건물이 점유하고 있는 셀
    private readonly Dictionary<GridPosition, GameObject> occupiedCells = new();

    // 자원 광맥이 존재하는 셀
    private readonly Dictionary<GridPosition, ResourceNode> resourceCells = new();

    public int Width => width;
    public int Height => height;
    public float CellSize => cellSize;

    // 월드 좌표를 그리드 좌표로 변환
    public GridPosition GetGridPosition(Vector3 worldPosition)
    {
        Vector3 localPosition = worldPosition - transform.position;

        int x = Mathf.FloorToInt(localPosition.x /  cellSize);
        int z = Mathf.FloorToInt(localPosition.z /  cellSize);

        return new GridPosition(x, z);
    }

    // Grid 좌표를 셀의 왼쪽 아래 월드 좌표로 변환
    public Vector3 GetWorldPosition(GridPosition gridPosition)
    {
        return transform.position + new Vector3(gridPosition.x * cellSize, 0f, gridPosition.z * cellSize);
    }

    // 셀 중앙의 월드 좌표
    public Vector3 GetCellCenterWorldPosition(GridPosition gridPosition)
    {
        return GetWorldPosition(gridPosition) + new Vector3(cellSize * 0.5f, 0f, cellSize * 0.5f);
    }

    // 여러 셀을 차지하는 건물의 중앙 위치 계산
    public Vector3 GetBuildingCenterWorldPosition(GridPosition origin, Vector2Int size)
    {
        return GetWorldPosition(origin) + new Vector3(size.x * cellSize * 0.5f, 0f, size.y * cellSize * 0.5f);
    }

    // 마우스 위치에 가장 가까운 건물 중심을 기준으로 설치 시작 그리드 좌표 계산
    public GridPosition GetCenteredPlacementOrigin(Vector3 worldPosition, Vector2Int size)
    {
        Vector3 localPosition = worldPosition - transform.position;

        float gridX = localPosition.x / cellSize;
        float gridZ = localPosition.z / cellSize;

        int originX = Mathf.FloorToInt(gridX - size.x * 0.5f + 0.5f);
        int originZ = Mathf.FloorToInt(gridZ - size.y * 0.5f + 0.5f);

        return new GridPosition(originX, originZ);
    }

    // 그리드 범위 안인지 검사
    public bool IsValidGridPosition(GridPosition position)
    {
        return
            position.x >= 0 &&
            position.x < width &&
            position.z >= 0 &&
            position.z < height;
    }

    // 해당 영역에 건물 설치 가능 여부 검사
    public bool CanPlace(GridPosition origin, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
        {
            for (int z = 0; z < size.y; z++)
            {
                GridPosition cell = new GridPosition(origin.x + x, origin.z + z);

                if (!IsValidGridPosition(cell))
                    return false;
                if (occupiedCells.ContainsKey(cell))
                    return false;
            }
        }
        return true;
    }

    // 건물이 차지한 셀 등록
    public bool TryOccupy(GridPosition origin, Vector2Int size, GameObject building)
    {
        if (!CanPlace(origin, size))
            return false;

        for (int x = 0; x < size.x; x++)
        {
            for (int z = 0; z <= size.y; z++)
            {
                GridPosition cell = new GridPosition(origin.x + x, origin.z + z);

                occupiedCells.Add(cell, building);
            }
        }
        return true;
    }

    // 특정 셀의 건물 검색
    public bool TryGetBuildingAt(GridPosition position, out GameObject building)
    {
        return occupiedCells.TryGetValue(position, out building);
    }

    // 특정 건물을 점유 정보에서 제거
    public bool TryRemoveBuilding(GridPosition position, out GameObject building)
    {
        building = null;

        if (!occupiedCells.TryGetValue(position, out GameObject target))
            return false;

        List<GridPosition> cellsToRemove = new();

        foreach (KeyValuePair<GridPosition, GameObject> pair in occupiedCells)
        {
            if (pair.Value == target)
            {
                cellsToRemove.Add(pair.Key);
            }
        }

        foreach (GridPosition cell in cellsToRemove)
        {
            occupiedCells.Remove(cell);
        }

        building = target;

        return true;
    }

    // 1x1 ResourceNode 등록
    public bool TryRegisterResourceNode(ResourceNode node, GridPosition position)
    {
        if (node == null || !IsValidGridPosition(position) || resourceCells.ContainsKey(position))
            return false;

        resourceCells.Add(position, node);

        return true;
    }

    // ResourceNode 등록 해제
    public void UnregisterResourceNode(ResourceNode node)
    {
        List<GridPosition> cellsToRemove = new();

        foreach (KeyValuePair<GridPosition, ResourceNode> pair in resourceCells)
        {
            if (pair.Value == node)
                cellsToRemove.Add(pair.Key);
        }

        foreach (GridPosition cell in cellsToRemove)
            resourceCells.Remove(cell);
    }

    // 특정 셀의 ResourceNode 검색
    public bool TryGetResourceNode(GridPosition position, out ResourceNode node)
    {
        return resourceCells.TryGetValue(position, out node);
    }

    // BuildingDefinition의 설치 조건까지 포함해서 검사
    public bool CanPlaceBuilding(GridPosition origin, Vector2Int size, BuildingDefinition definition, out ResourceNode resourceNode)
    {
        // 기본값: 연결된 ResourceNode 없음
        resourceNode = null;

        // BuildingDefinition이 없거나 기본 Grid 점유 검사에 실패하면 설치 불가
        if (definition == null || !CanPlace(origin, size)) 
            return false;

        // 자원 광맥 위에 설치할 필요가 없는 건물은 기본 점유 검사만 통과하면 설치 가능
        if (!definition.RequiresResourceNode)
            return true;

        // 건물이 차지하는 모든 Cell 검사
        for (int x = 0; x < size.x; x++)
        {
            for (int z = 0; z < size.y; z++)
            {
                GridPosition cell = new GridPosition(origin.x + x, origin.z + z);

                // 해당 Cell에 자원 노드가 없으면 설치 불가
                if (!TryGetResourceNode(cell, out ResourceNode foundNode))
                    return false;

                // 자원이 고갈된 광맥이면 설치 불가
                if (!foundNode.HasResources)
                    return false;

                // 특정 종류의 광맥을 요구하는 경우
                if (definition.RequiredResource != null && foundNode.Definition != definition.RequiredResource)
                    return false;

                // 설치 성공 시 BuildingInstance에 넘겨줄 ResourceNode 저장
                if (resourceNode == null)
                    resourceNode = foundNode;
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
