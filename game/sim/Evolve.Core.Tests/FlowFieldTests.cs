using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>The fast search gives exactly the distances of a plain priority-queue search, as walls and targets change.</summary>
public class FlowFieldTests
{
    [Fact]
    public void Distances_MatchAPlainSearch_InEveryArena()
    {
        var rng = new Random(7);
        foreach (var def in TestContent.Base.ArenaList)
        {
            var arena = ArenaLayout.From(def);
            var flow = new FlowField(arena);
            var second = new FlowField(flow); // shares the walls
            var doors = new List<Rect>();
            for (int round = 0; round < 25; round++)
            {
                if (round % 3 == 1)
                {
                    float x = (rng.NextSingle() - 0.5f) * arena.Width, y = (rng.NextSingle() - 0.5f) * arena.Depth;
                    doors.Add(new Rect(x - 1.5f, y - 1f, x + 1.5f, y + 1f, false));
                    flow.SetDynamic(doors[^1], true);
                }
                else if (round % 7 == 6)
                {
                    flow.SetDynamic(doors[0], false);
                    doors.RemoveAt(0);
                }
                var targets = new (float X, float Y)[round % 5]; // 0 to 4, inside walls too
                for (int i = 0; i < targets.Length; i++) targets[i] = ((rng.NextSingle() - 0.5f) * arena.Width, (rng.NextSingle() - 0.5f) * arena.Depth);
                FlowField f = round % 2 == 0 ? flow : second;
                f.Build(targets);
                int[] want = Plain(f, targets);
                for (int i = 0; i < want.Length; i++)
                    Assert.True(want[i] == f.Distance(i % f.Columns, i / f.Columns), $"{def.Id} round {round} cell {i}");
                f.Build(targets); // unchanged: skipped, and still right
                Assert.Equal(want[^1], f.Distance(f.Columns - 1, f.Rows - 1));
            }
        }
    }

    private static int[] Plain(FlowField f, (float X, float Y)[] targets)
    {
        (int Dx, int Dy, int Cost)[] moves = [(1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14)];
        var distance = new int[f.Columns * f.Rows];
        Array.Fill(distance, FlowField.Unreachable);
        var open = new PriorityQueue<int, int>();
        foreach ((float x, float y) in targets)
        {
            (int c, int r) = f.CellOf(x, y);
            distance[r * f.Columns + c] = 0;
            open.Enqueue(r * f.Columns + c, 0);
        }
        while (open.TryDequeue(out int i, out int d))
        {
            if (d > distance[i]) continue;
            int c = i % f.Columns, r = i / f.Columns;
            foreach ((int dx, int dy, int cost) in moves)
            {
                int nc = c + dx, nr = r + dy;
                if (nc < 0 || nr < 0 || nc >= f.Columns || nr >= f.Rows || f.IsBlocked(nc, nr)) continue;
                if (dx != 0 && dy != 0 && (f.IsBlocked(nc, r) || f.IsBlocked(c, nr))) continue;
                int n = nr * f.Columns + nc;
                if (d + cost >= distance[n]) continue;
                distance[n] = d + cost;
                open.Enqueue(n, d + cost);
            }
        }
        return distance;
    }
}
