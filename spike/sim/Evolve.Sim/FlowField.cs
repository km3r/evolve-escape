namespace Evolve.Sim
{
    /// <summary>
    /// Flow field toward a set of goal cells (the players). A breadth-first search gives each cell its step distance
    /// to the nearest goal; each cell then points at its lowest-distance neighbor (8 directions, no corner cutting).
    /// One field steers every enemy, so cost does not grow with enemy count.
    /// </summary>
    public sealed class FlowField
    {
        public const int Unreachable = int.MaxValue;
        private const float Diagonal = 0.70710677f;

        private readonly ArenaGrid _grid;
        private readonly int[] _queue;

        public readonly int[] Dist;
        public readonly float[] DirX;
        public readonly float[] DirY;

        public FlowField(ArenaGrid grid)
        {
            _grid = grid;
            int n = grid.CellCount;
            _queue = new int[n];
            Dist = new int[n];
            DirX = new float[n];
            DirY = new float[n];
        }

        public void Build(int[] goalCells, int goalCount)
        {
            int w = _grid.Width, h = _grid.Height, n = _grid.CellCount;
            bool[] blocked = _grid.Blocked;

            for (int i = 0; i < n; i++) Dist[i] = Unreachable;

            int head = 0, tail = 0;
            for (int g = 0; g < goalCount; g++)
            {
                int c = goalCells[g];
                if (blocked[c] || Dist[c] != Unreachable) continue;
                Dist[c] = 0;
                _queue[tail++] = c;
            }

            while (head < tail)
            {
                int c = _queue[head++];
                int cx = c % w, cy = c / w;
                int d = Dist[c] + 1;
                if (cx > 0) Visit(c - 1, d, ref tail);
                if (cx < w - 1) Visit(c + 1, d, ref tail);
                if (cy > 0) Visit(c - w, d, ref tail);
                if (cy < h - 1) Visit(c + w, d, ref tail);
            }

            for (int c = 0; c < n; c++)
            {
                DirX[c] = 0f;
                DirY[c] = 0f;
                int dc = Dist[c];
                if (blocked[c] || dc == Unreachable || dc == 0) continue;

                int cx = c % w, cy = c / w;
                int best = dc, bx = 0, by = 0;
                for (int oy = -1; oy <= 1; oy++)
                {
                    int ny = cy + oy;
                    if (ny < 0 || ny >= h) continue;
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        if (ox == 0 && oy == 0) continue;
                        int nx = cx + ox;
                        if (nx < 0 || nx >= w) continue;
                        int nc = ny * w + nx;
                        if (blocked[nc]) continue;
                        // Diagonal moves only when both side cells are open, so enemies don't cut obstacle corners.
                        if (ox != 0 && oy != 0 && (blocked[cy * w + nx] || blocked[ny * w + cx])) continue;
                        if (Dist[nc] < best)
                        {
                            best = Dist[nc];
                            bx = ox;
                            by = oy;
                        }
                    }
                }

                if (bx != 0 && by != 0)
                {
                    DirX[c] = bx * Diagonal;
                    DirY[c] = by * Diagonal;
                }
                else
                {
                    DirX[c] = bx;
                    DirY[c] = by;
                }
            }
        }

        private void Visit(int c, int d, ref int tail)
        {
            if (_grid.Blocked[c] || Dist[c] != Unreachable) return;
            Dist[c] = d;
            _queue[tail++] = c;
        }
    }
}
