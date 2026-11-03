namespace Evolve.Sim.Tests;

public class GridTests
{
    private static SimConfig OpenArena(float w = 20f, float h = 10f)
    {
        return new SimConfig { ArenaWidth = w, ArenaHeight = h };
    }

    [Fact]
    public void SpatialHash_FindsSameNeighborsAsBruteForce()
    {
        var grid = new ArenaGrid(OpenArena(64f, 40f));
        var rng = new Pcg32(9, 9);
        const int n = 1500;
        var xs = new float[n];
        var ys = new float[n];
        for (int i = 0; i < n; i++)
        {
            xs[i] = rng.Range(grid.MinX, grid.MaxX);
            ys[i] = rng.Range(grid.MinY, grid.MaxY);
        }

        var hash = new SpatialHash(grid, n);
        hash.Build(xs, ys, n);

        const float reach = 1f; // equal to CellSize: the largest radius a 3x3 query supports
        for (int q = 0; q < 200; q++)
        {
            float qx = rng.Range(grid.MinX, grid.MaxX), qy = rng.Range(grid.MinY, grid.MaxY);

            var expected = new HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                float dx = xs[i] - qx, dy = ys[i] - qy;
                if (dx * dx + dy * dy < reach * reach) expected.Add(i);
            }

            var actual = new HashSet<int>();
            int cx = grid.CellX(qx), cy = grid.CellY(qy);
            for (int yy = Math.Max(0, cy - 1); yy <= Math.Min(grid.Height - 1, cy + 1); yy++)
            for (int xx = Math.Max(0, cx - 1); xx <= Math.Min(grid.Width - 1, cx + 1); xx++)
            {
                int c = yy * grid.Width + xx;
                for (int k = hash.CellStart[c]; k < hash.CellStart[c + 1]; k++)
                {
                    int i = hash.Items[k];
                    float dx = xs[i] - qx, dy = ys[i] - qy;
                    if (dx * dx + dy * dy < reach * reach) actual.Add(i);
                }
            }

            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void Obstacles_BlockTheCellsTheyCover()
    {
        var c = OpenArena();
        c.Obstacles.Add(new RectObstacle(-1f, -1f, 1f, 1f));
        var grid = new ArenaGrid(c);
        Assert.True(grid.IsBlocked(0.5f, 0.5f));
        Assert.True(grid.IsBlocked(-0.5f, -0.5f));
        Assert.False(grid.IsBlocked(3f, 3f));
    }

    [Fact]
    public void FlowField_PointsTowardGoalInOpenSpace()
    {
        var grid = new ArenaGrid(OpenArena());
        var flow = new FlowField(grid);
        int goal = grid.CellOf(0f, 0f);
        flow.Build(new[] { goal }, 1);

        int east = grid.CellOf(5f, 0f);
        Assert.True(flow.DirX[east] < 0f, "a cell east of the goal should point west");

        int north = grid.CellOf(0f, 4f);
        Assert.True(flow.DirY[north] < 0f, "a cell north of the goal should point south");

        Assert.Equal(0, flow.Dist[goal]);
    }

    [Fact]
    public void FlowField_RoutesAroundWalls()
    {
        // A vertical wall between the start and the goal, with a gap at the top.
        var c = OpenArena(20f, 10f);
        c.Obstacles.Add(new RectObstacle(-0.5f, -5f, 0.5f, 3f));
        var grid = new ArenaGrid(c);
        var flow = new FlowField(grid);
        flow.Build(new[] { grid.CellOf(-5f, -3f) }, 1);

        int start = grid.CellOf(5f, -3f);
        Assert.NotEqual(FlowField.Unreachable, flow.Dist[start]);
        // Straight-line distance is 10 cells; the path has to go up and around the wall.
        Assert.True(flow.Dist[start] > 10);

        // No open cell may point into a blocked cell.
        for (int cell = 0; cell < grid.CellCount; cell++)
        {
            if (grid.Blocked[cell] || flow.Dist[cell] == FlowField.Unreachable || flow.Dist[cell] == 0) continue;
            float cx = grid.CellCenterX(cell % grid.Width) + flow.DirX[cell];
            float cy = grid.CellCenterY(cell / grid.Width) + flow.DirY[cell];
            Assert.False(grid.IsBlocked(cx, cy), $"cell {cell} points into a wall");
        }
    }

    [Fact]
    public void FlowField_SealedAreaIsUnreachable()
    {
        var c = OpenArena(20f, 10f);
        c.Obstacles.Add(new RectObstacle(-0.5f, -5f, 0.5f, 5f)); // wall across the whole arena
        var grid = new ArenaGrid(c);
        var flow = new FlowField(grid);
        flow.Build(new[] { grid.CellOf(-5f, 0f) }, 1);

        int other = grid.CellOf(5f, 0f);
        Assert.Equal(FlowField.Unreachable, flow.Dist[other]);
        Assert.Equal(0f, flow.DirX[other]);
        Assert.Equal(0f, flow.DirY[other]);
    }
}
