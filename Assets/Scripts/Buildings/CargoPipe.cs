using System.Collections.Generic;
using UnityEngine;

// 방향 비트는 GridDirection 순서다. 끝단은 직선으로 보이지만 열린 쪽에는 연결이 없다.
[RequireComponent(typeof(BuildingInstance))]
public sealed class CargoPipe : MonoBehaviour
{
    public const int Length = 9;
    public const int Width = 5;
    private static readonly int EastWest = Bit(GridDirection.East) | Bit(GridDirection.West);
    private static readonly int NorthSouth = Bit(GridDirection.North) | Bit(GridDirection.South);
    [SerializeField] private GameObject[] arms;

    public GridPosition Center { get; private set; }
    public int Connections { get; private set; }
    public int Shape { get; private set; }

    public static int Bit(GridDirection direction) => 1 << (int)direction;

    public static int ShapeFor(int links)
    {
        if (links == Bit(GridDirection.East) || links == Bit(GridDirection.West)) return EastWest;
        if (links == Bit(GridDirection.North) || links == Bit(GridDirection.South)) return NorthSouth;
        return links;
    }

    public static GridPosition Step(GridPosition from, GridDirection direction, int distance = Length)
    {
        var offset = GridDirectionUtility.ToOffset(direction);
        return new GridPosition(from.x + distance * offset.x, from.z + distance * offset.z);
    }

    public static CargoPipe At(GridSystem grid, GridPosition center)
    {
        return grid.TryGetBuildingAt(center, out var target) && target != null &&
            target.TryGetComponent(out CargoPipe pipe) && pipe.Center == center ? pipe : null;
    }

    // 5×5 중심과 연결 방향별 5×2 연장부. 코너의 빈 칸은 다른 건물이 사용할 수 있다.
    public static void GetCells(GridPosition center, int shape, List<GridPosition> cells)
    {
        cells.Clear();
        for (int x = -Width / 2; x <= Width / 2; x++)
            for (int z = -Width / 2; z <= Width / 2; z++)
                cells.Add(new GridPosition(center.x + x, center.z + z));
        for (int i = 0; i < 4; i++)
        {
            if ((shape & (1 << i)) == 0) continue;
            for (int depth = Width / 2 + 1; depth <= Length / 2; depth++)
            {
                var row = Step(center, (GridDirection)i, depth);
                for (int side = -Width / 2; side <= Width / 2; side++)
                    cells.Add(Step(row, GridDirectionUtility.FromRotationSteps(i + 1), side));
            }
        }
    }

    public void ShowShape(int shape, float cellSize)
    {
        Shape = shape;
        transform.localScale = new Vector3(cellSize, 1f, cellSize);
        for (int i = 0; i < arms.Length; i++) arms[i].SetActive((shape & (1 << i)) != 0);
    }

    internal void Install(GridSystem grid, BuildingDefinition definition, GridPosition center, int links, int shape)
    {
        var cells = new List<GridPosition>(65);
        GetCells(center, shape, cells);
        var bounds = grid.SetFootprint(gameObject, cells);
        Center = center;
        Connections = links;
        transform.position = grid.GetCellCenterWorldPosition(center);
        ShowShape(shape, grid.CellSize);
        GetComponent<BuildingInstance>().Initialize(grid, definition, new GridPosition(bounds.xMin, bounds.yMin),
            bounds.size, shape == EastWest ? 1 : 0, null);
    }

    internal void Restore(GridSystem grid, BuildingState state)
    {
        Center = state.PipeCenter;
        Connections = state.PipeLinks;
        grid.SetFootprint(gameObject, state.Cells);
        transform.position = grid.GetCellCenterWorldPosition(Center);
        ShowShape(state.PipeShape, grid.CellSize);
    }

    internal void Disconnect(GridSystem grid)
    {
        for (int i = 0; i < 4; i++)
        {
            if ((Connections & (1 << i)) == 0) continue;
            var direction = (GridDirection)i;
            var other = At(grid, Step(Center, direction));
            if (other == null) continue;
            int links = other.Connections & ~Bit(GridDirectionUtility.Opposite(direction));
            int shape = ShapeFor(links);
            if (links == 0) shape = other.Shape;
            // 꺾인 끝을 직선으로 펼 공간이 없으면 기존 건물을 침범하지 않도록 끝을 막는다.
            var cells = new List<GridPosition>(65);
            GetCells(other.Center, shape, cells);
            if (!grid.CanSetFootprint(other.gameObject, cells)) shape = links;
            other.Install(grid, other.GetComponent<BuildingInstance>().Definition, other.Center, links, shape);
        }
    }
}
