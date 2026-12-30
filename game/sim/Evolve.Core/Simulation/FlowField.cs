using System;
using System.Collections.Generic;

namespace Evolve.Core.Simulation;

/// <summary>
/// A flow field toward the nearest target (players), over a grid covering the arena (levels-and-bosses.md "pathing").
/// Cells inside obstacles (grown by the enemy clearance) are walls. Dynamic obstacles (doors, deployables) mark cells
/// blocked at runtime. Distances come from a multi-source shortest-path search with 8-way moves (orthogonal 10,
/// diagonal 14, no corner cutting), so the result is deterministic and integer-only. The search is most of a tick's
/// cost: it runs on buckets (a move costs at most 14, so 15 are enough) over the moves each cell allows, worked out once
/// per change to the walls, and is skipped when neither the targets' cells nor the walls changed.
/// </summary>
public sealed class FlowField
{
    public const int Unreachable = int.MaxValue;
    private static readonly (int Dx, int Dy, int Cost)[] Moves =
        [(1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14)];

    private readonly ArenaLayout _arena;
    private const int BucketCount = 15; // the dearest move + 1

    /// <summary>The walls, shared by every field over the same floor.</summary>
    private sealed class Floor(int cells)
    {
        public readonly bool[] Static = new bool[cells];
        public readonly int[] Dynamic = new int[cells];
        /// <summary>Per cell, bit k: <see cref="Moves"/>[k] is allowed from it. Current only while <see cref="MovesVersion"/> matches.</summary>
        public readonly byte[] Moves = new byte[cells];
        public int Version = 1, MovesVersion;
    }

    private readonly Floor _floor;
    private readonly bool[] _static;
    private readonly int[] _dynamic;
    private readonly int[] _distance;
    private readonly int[] _step = new int[Moves.Length]; // index change per move
    private readonly int[][] _buckets = new int[BucketCount][];
    private readonly int[] _bucketSize = new int[BucketCount];
    private readonly List<int> _targets = [], _builtTargets = [];
    private int _builtVersion; // 0: never built

    public FlowField(ArenaLayout arena, float cellSize = 0.5f, float clearance = 0.35f)
    {
        _arena = arena;
        CellSize = cellSize;
        Columns = Math.Max(1, (int)MathF.Ceiling(arena.Width / cellSize));
        Rows = Math.Max(1, (int)MathF.Ceiling(arena.Depth / cellSize));
        _floor = new Floor(Columns * Rows);
        (_static, _dynamic) = (_floor.Static, _floor.Dynamic);
        _distance = new int[Columns * Rows];
        InitSearch();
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
        (_arena, _floor, _static, _dynamic, _clearance) = (floor._arena, floor._floor, floor._static, floor._dynamic, floor._clearance);
        (CellSize, Columns, Rows) = (floor.CellSize, floor.Columns, floor.Rows);
        _distance = new int[Columns * Rows];
        Array.Fill(_distance, Unreachable);
        InitSearch();
    }

    private void InitSearch()
    {
        for (int k = 0; k < Moves.Length; k++) _step[k] = Moves[k].Dy * Columns + Moves[k].Dx;
        for (int b = 0; b < BucketCount; b++) _buckets[b] = new int[64];
    }

    private readonly float _clearance;

    /// <summary>Goes up when a wall, door or hole changes.</summary>
    public int WallVersion => _floor.Version;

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
        _floor.Version++;
    }

    private byte[] AllowedMoves()
    {
        if (_floor.MovesVersion == _floor.Version) return _floor.Moves;
        for (int r = 0, i = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++, i++)
            {
                int bits = 0;
                for (int k = 0; k < Moves.Length; k++)
                {
                    (int dx, int dy, _) = Moves[k];
                    int nc = c + dx, nr = r + dy;
                    if (nc < 0 || nr < 0 || nc >= Columns || nr >= Rows || IsBlocked(nc, nr)) continue;
                    if (dx != 0 && dy != 0 && (IsBlocked(nc, r) || IsBlocked(c, nr))) continue; // no corner cutting
                    bits |= 1 << k;
                }
                _floor.Moves[i] = (byte)bits;
            }
        _floor.MovesVersion = _floor.Version;
        return _floor.Moves;
    }

    /// <summary>Distance (×10 per cell) from a cell to the nearest target, or <see cref="Unreachable"/>.</summary>
    public int Distance(int column, int row) => _distance[row * Columns + column];

    /// <summary>Recompute distances from the given target points.</summary>
    public void Build(ReadOnlySpan<(float X, float Y)> targets)
    {
        _targets.Clear();
        foreach ((float x, float y) in targets)
        {
            (int c, int r) = CellOf(x, y);
            _targets.Add(r * Columns + c);
        }
        if (_builtVersion == _floor.Version && _targets.Count == _builtTargets.Count)
        {
            int same = 0;
            while (same < _targets.Count && _targets[same] == _builtTargets[same]) same++;
            if (same == _targets.Count) return; // the same cells and walls: the same distances
        }
        _builtVersion = _floor.Version;
        _builtTargets.Clear();
        _builtTargets.AddRange(_targets);

        byte[] allowed = AllowedMoves();
        int[] distance = _distance, step = _step;
        Array.Fill(distance, Unreachable);
        int open = 0;
        foreach (int i in _targets)
        {
            if (distance[i] == 0) continue;
            distance[i] = 0;
            Push(0, i);
            open++;
        }
        for (int d = 0; open > 0; d++)
        {
            int b = d % BucketCount;
            int[] bucket = _buckets[b]; // nothing joins it while it is read: a move costs 1 to 14
            int size = _bucketSize[b];
            _bucketSize[b] = 0;
            open -= size;
            for (int q = 0; q < size; q++)
            {
                int i = bucket[q];
                if (distance[i] != d) continue; // reached more cheaply since
                for (int bits = allowed[i]; bits != 0; bits &= bits - 1)
                {
                    int k = System.Numerics.BitOperations.TrailingZeroCount(bits);
                    int n = i + step[k], nd = d + Moves[k].Cost;
                    if (nd >= distance[n]) continue;
                    distance[n] = nd;
                    Push(nd % BucketCount, n);
                    open++;
                }
            }
        }
    }

    private void Push(int bucket, int cell)
    {
        int at = _bucketSize[bucket]++;
        if (at == _buckets[bucket].Length) Array.Resize(ref _buckets[bucket], at * 2);
        _buckets[bucket][at] = cell;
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
