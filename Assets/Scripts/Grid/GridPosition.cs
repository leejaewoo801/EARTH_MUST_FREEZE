using System;

// 포트의 로컬 좌표도 기존 X/Z 좌표계로 직렬화한다.
[Serializable]
public struct GridPosition : IEquatable<GridPosition>
{
    public int x;
    public int z;

    // 그리드 좌표 생성자
    public GridPosition(int x, int z)
    {
        this.x = x;
        this.z = z;
    }

    // 직전 구간을 거슬러 가는 성분만 제거하고, 꺾을 수 있는 축은 그대로 둔다.
    public GridPosition ClampToWaypoint(GridPosition previous, GridPosition waypoint)
    {
        var result = this;
        if (previous.x < waypoint.x) result.x = Math.Max(x, waypoint.x);
        if (previous.x > waypoint.x) result.x = Math.Min(x, waypoint.x);
        if (previous.z < waypoint.z) result.z = Math.Max(z, waypoint.z);
        if (previous.z > waypoint.z) result.z = Math.Min(z, waypoint.z);
        return result;
    }

    // 두 그리드 좌표가 같은지 비교 후 bool값 반환
    public bool Equals(GridPosition other)
    {
        return x == other.x && z == other.z;
    }

    public override bool Equals(object obj)
    {
        return obj is GridPosition other && Equals(other);
    }

    // 그리드 좌표를 Dictionary의 Key로 사용하기 위해 필요
    public override int GetHashCode()
    {
        return HashCode.Combine(x, z);
    }

    public static bool operator ==(GridPosition a, GridPosition b)
    {
        return a.Equals(b);
    }

    public static bool operator !=(GridPosition a, GridPosition b)
    {
        return !a.Equals(b);
    }

    public override string ToString()
    {
        return $"({x}, {z})";
    }
}
