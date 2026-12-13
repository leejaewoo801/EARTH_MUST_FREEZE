using System.Collections.Generic;
using UnityEngine;

/// <summary>A fixed prefix plus a live, orthogonal extension to the pointer.</summary>
public sealed class ConveyorPath
{
    private readonly List<GridPosition> fixedCells = new();
    private readonly List<GridPosition> cells = new();
    private readonly HashSet<GridPosition> visited = new();
    private GridDirection? fixedInputSide;

    public IReadOnlyList<GridPosition> Cells => cells;
    public bool IsDrawing => fixedCells.Count > 0;
    public bool IsSimple { get; private set; } = true;

    public void Begin(GridPosition start, GridDirection? inputSide = null)
    {
        Clear();
        fixedInputSide = inputSide;
        fixedCells.Add(start);
        cells.Add(start);
    }

    public void BuildPreview(GridPosition target, bool horizontalFirst)
    {
        cells.Clear();
        cells.AddRange(fixedCells);
        if (!IsDrawing)
        {
            cells.Add(target);
        }
        else
        {
            GridPosition cursor = fixedCells[fixedCells.Count - 1];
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
        IsSimple = true;
        foreach (GridPosition cell in cells)
            if (!visited.Add(cell))
                IsSimple = false;
        if (fixedInputSide.HasValue && cells.Count > 1 && Direction(cells[0], cells[1]) == fixedInputSide.Value)
            IsSimple = false;
    }

    public bool PinWaypoint()
    {
        if (!IsDrawing || !IsSimple)
            return false;
        fixedCells.Clear();
        fixedCells.AddRange(cells);
        return true;
    }

    public GridDirection InputSide(int index, GridDirection fallback)
    {
        if (index == 0 && fixedInputSide.HasValue) return fixedInputSide.Value;
        if (cells.Count < 2)
            return GridDirectionUtility.Opposite(fallback);
        return index == 0
            ? GridDirectionUtility.Opposite(Direction(cells[0], cells[1]))
            : Direction(cells[index], cells[index - 1]);
    }

    public GridDirection OutputDirection(int index, GridDirection fallback)
    {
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
        fixedInputSide = null;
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
