public enum GridDirection
{
    East,   // 회전 0단계, +X
    South,  // 회전 1단계, -Z
    West,   // 회전 2단계, -X
    North   // 회전 3단계, +Z
}

public static class GridDirectionUtility
{
    // 건물 회전 단계(0 ~ 3)를 방향으로 변환
    public static GridDirection FromRotationSteps(int rotationSteps)
    {
        int normalized = ((rotationSteps % 4) + 4) % 4;

        return (GridDirection)normalized;
    }
    
    // 반대 방향 변환
    public static GridDirection Opposite(GridDirection direction)
    {
        return (GridDirection)(((int)direction + 2) % 4);
    }

    // 방향을 시계방향으로 회전
    public static GridDirection Rotate(GridDirection direction, int rotationSteps)
    {
        int normalized = ((rotationSteps % 4) + 4) % 4;

        return (GridDirection)(((int)(direction + normalized) % 4));
    }

    // 방향을 그리드 좌표 이동량으로 변환
    public static GridPosition ToOffset(GridDirection direction)
    {
        switch (direction)
        {
            case GridDirection.East:
                return new GridPosition(1, 0);
            case GridDirection.South:
                return new GridPosition(0, -1);
            case GridDirection.West:
                return new GridPosition(-1, 0);
            case GridDirection.North:
                return new GridPosition(0, 1);
            default:
                return new GridPosition(0, 0);
        }
    }
}
