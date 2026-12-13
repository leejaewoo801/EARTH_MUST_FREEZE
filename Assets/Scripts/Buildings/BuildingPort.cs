using System;
using UnityEngine;

// 회전 전 점유 영역의 왼쪽 아래가 (0, 0)이다. 입력도 건물 밖을 향한 면을 기록한다.
[Serializable]
public struct BuildingPort
{
    [SerializeField, Tooltip("회전 전 건물 내부의 X, Z 칸 (0부터 시작)")]
    private GridPosition localCell;
    [SerializeField, Tooltip("이 칸에서 건물 바깥을 바라보는 방향")]
    private GridDirection direction;

    public GridPosition LocalCell => localCell;
    public GridDirection Direction => direction;

    public BuildingPort(int x, int z, GridDirection direction)
    {
        localCell = new GridPosition(x, z);
        this.direction = direction;
    }

    public bool IsValid(Vector2Int size)
    {
        if (localCell.x < 0 || localCell.x >= size.x || localCell.z < 0 || localCell.z >= size.y)
            return false;
        return direction switch
        {
            GridDirection.East => localCell.x == size.x - 1,
            GridDirection.West => localCell.x == 0,
            GridDirection.North => localCell.z == size.y - 1,
            GridDirection.South => localCell.z == 0,
            _ => false
        };
    }

    // 중심 피벗으로 시계 방향 회전 후, 회전된 점유 영역의 최소 X/Z를 원점으로 맞춘다.
    public PlacedBuildingPort Resolve(GridPosition origin, Vector2Int size, int steps)
    {
        int x = localCell.x, z = localCell.z;
        GridPosition offset = GridDirectionUtility.FromRotationSteps(steps) switch
        {
            GridDirection.South => new GridPosition(z, size.x - 1 - x),
            GridDirection.West => new GridPosition(size.x - 1 - x, size.y - 1 - z),
            GridDirection.North => new GridPosition(size.y - 1 - z, x),
            _ => localCell
        };
        return new PlacedBuildingPort(new GridPosition(origin.x + offset.x, origin.z + offset.z),
            GridDirectionUtility.Rotate(direction, steps));
    }
}

// 설치된 포트와 미리보기가 같은 계산 결과를 사용한다.
public readonly struct PlacedBuildingPort
{
    public readonly GridPosition Cell;
    public readonly GridPosition AdjacentCell;
    public readonly GridDirection Direction;

    public PlacedBuildingPort(GridPosition cell, GridDirection direction)
    {
        Cell = cell;
        Direction = direction;
        GridPosition offset = GridDirectionUtility.ToOffset(direction);
        AdjacentCell = new GridPosition(cell.x + offset.x, cell.z + offset.z);
    }
}
