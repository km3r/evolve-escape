using System;

namespace Evolve.Sim
{
    /// <summary>
    /// Grid-bucketed index of entity positions, rebuilt from scratch each time with a counting sort (O(cells + n), no allocations).
    /// Items for cell c are Items[CellStart[c] .. CellStart[c + 1] - 1], in ascending entity index order (deterministic).
    /// </summary>
    public sealed class SpatialHash
    {
        private readonly ArenaGrid _grid;
        private readonly int[] _cellOfItem;
        private readonly int[] _cursor;

        public readonly int[] CellStart;
        public readonly int[] Items;
        public int Count { get; private set; }

        public SpatialHash(ArenaGrid grid, int capacity)
        {
            _grid = grid;
            CellStart = new int[grid.CellCount + 1];
            _cursor = new int[grid.CellCount];
            Items = new int[capacity];
            _cellOfItem = new int[capacity];
        }

        public void Build(float[] xs, float[] ys, int count)
        {
            int cells = _grid.CellCount;
            Array.Clear(CellStart, 0, CellStart.Length);

            for (int i = 0; i < count; i++)
            {
                int c = _grid.CellOf(xs[i], ys[i]);
                _cellOfItem[i] = c;
                CellStart[c + 1]++;
            }

            for (int c = 0; c < cells; c++) CellStart[c + 1] += CellStart[c];

            Array.Copy(CellStart, _cursor, cells);
            for (int i = 0; i < count; i++) Items[_cursor[_cellOfItem[i]]++] = i;

            Count = count;
        }
    }
}
