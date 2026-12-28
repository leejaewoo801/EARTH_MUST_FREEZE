using System.Collections.Generic;

/// <summary>경유점은 그린 순서로 보관하고, Cells는 실제 운송 순서로 제공한다.</summary>
public sealed class ConveyorPath
{
    private readonly List<GridPosition> fixedCells = new();
    private readonly List<GridPosition> cells = new();
    private readonly HashSet<GridPosition> visited = new();
    private GridDirection? fixedInputSide;
    private GridDirection initialDirection;

    public IReadOnlyList<GridPosition> Cells => cells;
    public bool IsDrawing => fixedCells.Count > 0;
    public GridDirection? FixedOutput { get; private set; }
    public bool IsReversed { get; private set; }
    public bool IsSimple { get; private set; } = true;

    public void Begin(GridPosition start, GridDirection? inputSide = null,
        GridDirection initialDirection = GridDirection.East, GridDirection? fixedOutput = null)
    {
        Clear();
        fixedInputSide = inputSide;
        FixedOutput = fixedOutput;
        this.initialDirection = initialDirection;
        fixedCells.Add(start);
        cells.Add(start);
    }

    public void BuildPreview(GridPosition target, bool horizontalFirst)
    {
        IsSimple = true;
        cells.Clear();
        cells.AddRange(fixedCells);
        if (!IsDrawing)
        {
            cells.Add(target);
        }
        else
        {
            GridPosition cursor = fixedCells[fixedCells.Count - 1];
            if (fixedCells.Count > 1)
            {
                // 역설치도 운송 순서가 아닌 클릭 순서에서 마지막 구간을 찾는다.
                target = target.ClampToWaypoint(fixedCells[fixedCells.Count - 2], cursor);
            }
            if (horizontalFirst)
            {
                ExtendX(ref cursor, target.x);
                ExtendZ(ref cursor, target.z);
            }
            else
            {
                ExtendZ(ref cursor, target.z);
                ExtendX(ref cursor, target.x);
            }
        }

        visited.Clear();
        foreach (GridPosition cell in cells)
            if (!visited.Add(cell))
                IsSimple = false;
        IsReversed = false;
        if (cells.Count < 2) return;

        GridDirection firstStep = Direction(cells[0], cells[1]);
        // 건물 입력부에서 시작하면 어느 쪽으로 그려도 첫 칸이 종착점이다.
        if (FixedOutput.HasValue)
        {
            if (firstStep == FixedOutput.Value) IsSimple = false;
            IsReversed = true;
        }
        else if (fixedInputSide.HasValue)
        {
            // 이미 연결된 출발 포트로 되돌아가는 경로는 허용하지 않는다.
            if (firstStep == fixedInputSide.Value) IsSimple = false;
        }
        else IsReversed = firstStep == GridDirectionUtility.Opposite(initialDirection);
        if (IsReversed) cells.Reverse();
    }

    public bool PinWaypoint()
    {
        if (!IsDrawing || !IsSimple)
            return false;
        fixedCells.Clear();
        fixedCells.AddRange(cells);
        if (IsReversed) fixedCells.Reverse();
        return true;
    }

    public GridDirection InputSide(int index, GridDirection fallback)
    {
        if (index == 0 && !IsReversed && fixedInputSide.HasValue) return fixedInputSide.Value;
        if (cells.Count < 2)
            return GridDirectionUtility.Opposite(fallback);
        return index == 0
            ? GridDirectionUtility.Opposite(Direction(cells[0], cells[1]))
            : Direction(cells[index], cells[index - 1]);
    }

    public GridDirection OutputDirection(int index, GridDirection fallback)
    {
        if (index == cells.Count - 1 && FixedOutput.HasValue) return FixedOutput.Value;
        if (cells.Count < 2)
            return fallback;
        return index == cells.Count - 1
            ? Direction(cells[index - 1], cells[index])
            : Direction(cells[index], cells[index + 1]);
    }

    public void Clear()
    {
        fixedCells.Clear();
        cells.Clear();
        visited.Clear();
        IsSimple = true;
        IsReversed = false;
        fixedInputSide = null;
        FixedOutput = null;
    }

    private void ExtendX(ref GridPosition cursor, int x)
    {
        int step = x > cursor.x ? 1 : -1;
        while (cursor.x != x)
        {
            cursor.x += step;
            cells.Add(cursor);
        }
    }

    private void ExtendZ(ref GridPosition cursor, int z)
    {
        int step = z > cursor.z ? 1 : -1;
        while (cursor.z != z)
        {
            cursor.z += step;
            cells.Add(cursor);
        }
    }

    private static GridDirection Direction(GridPosition from, GridPosition to)
    {
        if (to.x != from.x)
            return to.x > from.x ? GridDirection.East : GridDirection.West;
        return to.z > from.z ? GridDirection.North : GridDirection.South;
    }
}
