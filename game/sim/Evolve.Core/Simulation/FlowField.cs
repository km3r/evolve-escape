using System;
using System.Collections.Generic;

namespace Evolve.Core.Simulation;

/// <summary>
/// A flow field toward the nearest target (players), over a grid covering the arena (levels-and-bosses.md "pathing").
/// Cells inside obstacles (grown by the enemy clearance) are walls. Dynamic obstacles (doors, deployables) mark cells
/// blocked at runtime. Distances come from a multi-source breadth-first search with 8-way moves (orthogonal 10,
/// diagonal 14, no corner cutting), so the result is deterministic and integer-only.
/// </summary>
public sealed class FlowField
{
    public const int Unreachable = int.MaxValue;
    private static readonly (int Dx, int Dy, int Cost)[] Moves =
        [(1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14)];

    private readonly ArenaLayout _arena;
    private readonly bool[] _static;
    private readonly int[] _dynamic;
    private readonly int[] _distance;
    private readonly PriorityQueue<int, int> _open = new();

    public FlowField(ArenaLayout arena, float cellSize = 0.5f, float clearance = 0.35f)
    {
        _arena = arena;
        CellSize = cellSize;
        Columns = Math.Max(1, (int)MathF.Ceiling(arena.Width / cellSize));
        Rows = Math.Max(1, (int)MathF.Ceiling(arena.Depth / cellSize));
        _static = new bool[Columns * Rows];
        _dynamic = new int[Columns * Rows];
        _distance = new int[Columns * Rows];
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                (float x, float y) = CellCentre(c, r);
                _static[r * Columns + c] = arena.BlockedStatic(x, y, clearance);
            }
        Array.Fill(_distance, Unreachable);
        _clearance = clearance;
        for (int i = 0; i < arena.BreakableCount; i++)
            if (arena.BreakableUp(i)) SetDynamic(Grow(arena.Breakable(i)), true); // up cover blocks; a break unblocks it
    }

    /// <summary>A second field over the same floor: it shares <paramref name="floor"/>'s walls and doors and has its own targets.</summary>
    public FlowField(FlowField floor)
    {
        (_arena, _static, _dynamic, _clearance) = (floor._arena, floor._static, floor._dynamic, floor._clearance);
        (CellSize, Columns, Rows) = (floor.CellSize, floor.Columns, floor.Rows);
        _distance = new int[Columns * Rows];
        Array.Fill(_distance, Unreachable);
    }

    private readonly float _clearance;

    /// <summary>A rectangle grown by this field's clearance (dynamic cells match the fixed ones).</summary>
    public Rect Grow(Rect r) => r with { MinX = r.MinX - _clearance, MinY = r.MinY - _clearance, MaxX = r.MaxX + _clearance, MaxY = r.MaxY + _clearance };

    public float CellSize { get; }
    public int Columns { get; }
    public int Rows { get; }

    public (float X, float Y) CellCentre(int column, int row) =>
        (-_arena.HalfWidth + (column + 0.5f) * CellSize, -_arena.HalfDepth + (row + 0.5f) * CellSize);

    public (int Column, int Row) CellOf(float x, float y) =>
        (Math.Clamp((int)MathF.Floor((x + _arena.HalfWidth) / CellSize), 0, Columns - 1),
         Math.Clamp((int)MathF.Floor((y + _arena.HalfDepth) / CellSize), 0, Rows - 1));

    public bool IsBlocked(int column, int row) => _static[row * Columns + column] || _dynamic[row * Columns + column] > 0;

    /// <summary>Block (or unblock) every cell whose centre is inside a rectangle. Calls nest: block twice, unblock twice.</summary>
    public void SetDynamic(Rect area, bool blocked)
    {
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                (float x, float y) = CellCentre(c, r);
                if (area.Contains(x, y)) _dynamic[r * Columns + c] += blocked ? 1 : -1;
            }
    }

    /// <summary>Distance (×10 per cell) from a cell to the nearest target, or <see cref="Unreachable"/>.</summary>
    public int Distance(int column, int row) => _distance[row * Columns + column];

    /// <summary>Recompute distances from the given target points.</summary>
    public void Build(ReadOnlySpan<(float X, float Y)> targets)
    {
        Array.Fill(_distance, Unreachable);
        _open.Clear();
        foreach ((float x, float y) in targets)
        {
            (int c, int r) = CellOf(x, y);
            int i = r * Columns + c;
            if (_distance[i] == 0) continue;
            _distance[i] = 0;
            _open.Enqueue(i, 0);
        }
        while (_open.TryDequeue(out int i, out int d))
        {
            if (d > _distance[i]) continue;
            int c = i % Columns, r = i / Columns;
            foreach ((int dx, int dy, int cost) in Moves)
            {
                int nc = c + dx, nr = r + dy;
                if (nc < 0 || nr < 0 || nc >= Columns || nr >= Rows || IsBlocked(nc, nr)) continue;
                if (dx != 0 && dy != 0 && (IsBlocked(c + dx, r) || IsBlocked(c, r + dy))) continue; // no corner cutting
                int n = nr * Columns + nc, nd = d + cost;
                if (nd >= _distance[n]) continue;
                _distance[n] = nd;
                _open.Enqueue(n, nd);
            }
        }
    }

    /// <summary>
    /// The unit direction to walk from a point: toward the neighbouring cell closest to a target. Returns (0, 0) at a
    /// target cell, in a cell nothing can reach, or when no neighbour is closer.
    /// </summary>
    public (float X, float Y) Direction(float x, float y)
    {
        (int c, int r) = CellOf(x, y);
        int here = _distance[r * Columns + c];
        if (here == 0) return (0f, 0f);
        // From an unreachable cell (e.g. pushed against a wall), any reachable neighbour is better.
        int best = here, bc = -1, br = -1;
        foreach ((int dx, int dy, _) in Moves)
        {
            int nc = c + dx, nr = r + dy;
            if (nc < 0 || nr < 0 || nc >= Columns || nr >= Rows || IsBlocked(nc, nr)) continue;
            if (dx != 0 && dy != 0 && (IsBlocked(c + dx, r) || IsBlocked(c, r + dy))) continue;
            int d = _distance[nr * Columns + nc];
            if (d < best)
            {
                best = d;
                bc = nc;
                br = nr;
            }
        }
        if (bc < 0) return (0f, 0f);
        (float tx, float ty) = CellCentre(bc, br);
        float vx = tx - x, vy = ty - y, len = SimMath.Sqrt(vx * vx + vy * vy);
        return len < 1e-5f ? (0f, 0f) : (vx / len, vy / len);
    }

    internal void MixInto(ref ulong h)
    {
        foreach (int d in _dynamic) StateHash.Mix(ref h, d);
    }
}
