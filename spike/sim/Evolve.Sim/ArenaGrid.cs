using System;

namespace Evolve.Sim
{
    /// <summary>
    /// Uniform grid over the arena. Used for obstacles, the spatial hash and the flow field.
    /// The arena is centered on (0, 0); cell (0, 0) is the bottom-left corner.
    /// </summary>
    public sealed class ArenaGrid
    {
        public readonly int Width;
        public readonly int Height;
        public readonly float CellSize;
        public readonly float MinX, MinY, MaxX, MaxY;

        /// <summary>True for cells covered by an obstacle. Index = y * Width + x.</summary>
        public readonly bool[] Blocked;

        public ArenaGrid(SimConfig config)
        {
            CellSize = config.CellSize;
            Width = (int)Math.Ceiling(config.ArenaWidth / CellSize);
            Height = (int)Math.Ceiling(config.ArenaHeight / CellSize);
            MinX = -config.ArenaWidth * 0.5f;
            MinY = -config.ArenaHeight * 0.5f;
            MaxX = -MinX;
            MaxY = -MinY;
            Blocked = new bool[Width * Height];

            foreach (RectObstacle o in config.Obstacles)
            {
                for (int cy = 0; cy < Height; cy++)
                {
                    float y = CellCenterY(cy);
                    if (y < o.MinY || y > o.MaxY) continue;
                    for (int cx = 0; cx < Width; cx++)
                    {
                        float x = CellCenterX(cx);
                        if (x >= o.MinX && x <= o.MaxX) Blocked[cy * Width + cx] = true;
                    }
                }
            }
        }

        public int CellCount => Width * Height;

        public int CellX(float x)
        {
            int cx = (int)((x - MinX) / CellSize);
            return cx < 0 ? 0 : (cx >= Width ? Width - 1 : cx);
        }

        public int CellY(float y)
        {
            int cy = (int)((y - MinY) / CellSize);
            return cy < 0 ? 0 : (cy >= Height ? Height - 1 : cy);
        }

        public int CellOf(float x, float y)
        {
            return CellY(y) * Width + CellX(x);
        }

        public bool IsBlocked(float x, float y)
        {
            return Blocked[CellOf(x, y)];
        }

        public float CellCenterX(int cx)
        {
            return MinX + (cx + 0.5f) * CellSize;
        }

        public float CellCenterY(int cy)
        {
            return MinY + (cy + 0.5f) * CellSize;
        }
    }
}
