using System.Collections.Generic;
using UnityEngine;

// 한 번 클릭할 때마다 현재 직선을 고정하고 다음 직선의 기준점을 옮긴다.
public sealed class CargoPipePath
{
    public readonly struct Piece
    {
        public readonly GridPosition Center;
        public readonly int Links;
        public readonly CargoPipe Existing;
        public int Shape => CargoPipe.ShapeFor(Links);

        public Piece(GridPosition center, int links, CargoPipe existing)
        {
            Center = center;
            Links = links;
            Existing = existing;
        }
    }

    private readonly List<GridPosition> centers = new();
    private readonly List<Piece> pieces = new();
    private readonly List<GridPosition> cells = new();
    private readonly HashSet<GridPosition> occupied = new();
    private readonly GridSystem grid;
    private readonly BuildingInstance source;
    private readonly GridDirection startDirection;
    private readonly int firstDistance;
    private int pinned = 1;
    public IReadOnlyList<Piece> Pieces => pieces;
    public GridPosition End => centers[centers.Count - 1];
    public bool Valid { get; private set; }

    public static bool IsSource(BuildingInstance building) => building != null &&
        building.Definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoElevator or LogisticsType.CargoPipe };

    // 7칸 엘리베이터에서 첫 구간까지는 중심 간 8칸, 두 파이프 사이는 9칸이다.
    internal static int CenterSpacing(BuildingInstance source) =>
        source.TryGetComponent<CargoPipe>(out _) ? CargoPipe.Length : source.Size.x / 2 + 1 + CargoPipe.Length / 2;

    public static bool Connected(BuildingInstance building, GridDirection direction)
    {
        if (building.TryGetComponent(out CargoPipe pipe))
            return (pipe.Connections & CargoPipe.Bit(direction)) != 0;
        var grid = building.GridSystem;
        var center = grid.GetGridPosition(building.transform.position);
        var next = CargoPipe.At(grid, CargoPipe.Step(center, direction, CenterSpacing(building)));
        return next != null && (next.Connections & CargoPipe.Bit(GridDirectionUtility.Opposite(direction))) != 0;
    }

    public CargoPipePath(BuildingInstance source, GridDirection direction)
    {
        this.source = source;
        grid = source.GridSystem;
        startDirection = direction;
        centers.Add(grid.GetGridPosition(source.transform.position));
        firstDistance = CenterSpacing(source);
    }

    public void Preview(GridPosition cursor)
    {
        centers.RemoveRange(pinned, centers.Count - pinned);
        var anchor = End;
        // 주축을 고르기 전에 후진 거리를 제거해야 멀리 되짚어도 옆으로 꺾인다.
        var target = pinned > 1 ? cursor.ClampToWaypoint(centers[pinned - 2], anchor) : cursor;
        int dx = target.x - anchor.x, dz = target.z - anchor.z;
        var direction = startDirection;
        if (pinned > 1)
            direction = Mathf.Abs(dx) > Mathf.Abs(dz) ? (dx > 0 ? GridDirection.East : GridDirection.West)
                : (dz > 0 ? GridDirection.North : GridDirection.South);
        var axis = GridDirectionUtility.ToOffset(direction);
        int distance = dx * axis.x + dz * axis.z;
        if (pinned == 1)
        {
            centers.Add(CargoPipe.Step(anchor, direction, firstDistance));
            distance -= firstDistance;
        }
        while (distance > CargoPipe.Length / 2)
        {
            centers.Add(CargoPipe.Step(End, direction));
            distance -= CargoPipe.Length;
        }
        Validate();
        if (target == anchor && cursor != anchor) Valid = false;
    }

    private static GridDirection Toward(GridPosition from, GridPosition to) =>
        from.x != to.x ? (to.x > from.x ? GridDirection.East : GridDirection.West) :
        (to.z > from.z ? GridDirection.North : GridDirection.South);

    private void Validate()
    {
        pieces.Clear();
        occupied.Clear();
        Valid = IsSource(source) && grid.HasBuilding(source.gameObject) && !Connected(source, startDirection);
        for (int i = 0; i < centers.Count; i++)
        {
            var center = centers[i];
            var existing = CargoPipe.At(grid, center);
            if (i == 0 && existing == null) continue; // 엘리베이터 자체는 변경하지 않는다.
            int links = 0;
            if (i > 0) links |= CargoPipe.Bit(Toward(center, centers[i - 1]));
            if (i + 1 < centers.Count) links |= CargoPipe.Bit(Toward(center, centers[i + 1]));
            if (existing != null)
            {
                // 기존 파이프로 끝을 연결할 수 있지만 통과하거나 같은 방향을 덮지는 않는다.
                if ((i != 0 && i != centers.Count - 1) || (existing.Connections & links) != 0) Valid = false;
                links |= existing.Connections;
            }
            var piece = new Piece(center, links, existing);
            pieces.Add(piece);
            CargoPipe.GetCells(center, piece.Shape, cells);
            if (!grid.CanSetFootprint(existing != null ? existing.gameObject : null, cells)) Valid = false;
            foreach (var cell in cells)
                if (!occupied.Add(cell)) Valid = false;
        }
    }

    public void Pin()
    {
        if (Valid && pieces[pieces.Count - 1].Existing == null) pinned = centers.Count;
    }

    public bool Complete(LogisticsBuildingDefinition definition)
    {
        if (!Valid || centers.Count < 2 || definition == null || definition.Type != LogisticsType.CargoPipe || definition.BuildingPrefab == null ||
            !definition.BuildingPrefab.TryGetComponent(out CargoPipe prefab)) return false;
        Validate();
        if (!Valid) return false;
        foreach (var piece in pieces)
        {
            var pipe = piece.Existing != null ? piece.Existing : Object.Instantiate(prefab);
            pipe.Install(grid, definition, piece.Center, piece.Links, piece.Shape);
        }
        return true;
    }
}
