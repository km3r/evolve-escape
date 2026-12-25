using System;

namespace Evolve.Core.Simulation;

/// <summary>
/// A uniform grid of enemy indices, rebuilt each tick (counting sort, no allocation after warm-up). Queries return
/// candidates in ascending enemy index, so "first overlapping enemy" picks the same one brute force would.
/// </summary>
public sealed class SpatialGrid
{
    private readonly float _minX, _minY;
    private int[] _cellStart = [];
    private int[] _cellCount = [];
    private int[] _items = [];
    private int[] _cellOfItem = [];

    public SpatialGrid(float minX, float minY, float width, float depth, float cellSize)
    {
        _minX = minX;
        _minY = minY;
        CellSize = cellSize;
        Columns = Math.Max(1, (int)MathF.Ceiling(width / cellSize) + 2);
        Rows = Math.Max(1, (int)MathF.Ceiling(depth / cellSize) + 2);
        _cellStart = new int[Columns * Rows + 1];
        _cellCount = new int[Columns * Rows];
    }

    public float CellSize { get; }
    public int Columns { get; }
    public int Rows { get; }

    public (int Column, int Row) CellOf(float x, float y) =>
        (Math.Clamp((int)MathF.Floor((x - _minX) / CellSize) + 1, 0, Columns - 1),
         Math.Clamp((int)MathF.Floor((y - _minY) / CellSize) + 1, 0, Rows - 1));

    /// <summary>Rebuild from enemy positions (index = enemy index; dead enemies pass <c>alive = false</c>).</summary>
    public void Build(ReadOnlySpan<EnemyState> enemies)
    {
        if (_items.Length < enemies.Length)
        {
            _items = new int[Math.Max(16, enemies.Length * 2)];
            _cellOfItem = new int[_items.Length];
        }
        Array.Clear(_cellCount);
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i].Away)
            {
                _cellOfItem[i] = -1;
                continue;
            }
            (int c, int r) = CellOf(enemies[i].X, enemies[i].Y);
            int cell = r * Columns + c;
            _cellOfItem[i] = cell;
            _cellCount[cell]++;
        }
        int sum = 0;
        for (int cell = 0; cell < _cellCount.Length; cell++)
        {
            _cellStart[cell] = sum;
            sum += _cellCount[cell];
        }
        _cellStart[^1] = sum;
        Array.Clear(_cellCount);
        for (int i = 0; i < enemies.Length; i++) // ascending index, so each cell's list is sorted
        {
            int cell = _cellOfItem[i];
            if (cell < 0) continue;
            _items[_cellStart[cell] + _cellCount[cell]++] = i;
        }
    }

    /// <summary>Enemy indices in one cell, ascending.</summary>
    public ReadOnlySpan<int> Cell(int column, int row)
    {
        int cell = row * Columns + column;
        return _items.AsSpan(_cellStart[cell], _cellCount[cell]);
    }
}
