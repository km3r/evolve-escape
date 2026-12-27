using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Rooms that aren't boxes (docs/art/warehouse-look.md): corners filled or cut away with obstacles.</summary>
public class RoomShapeTests
{
    public static TheoryData<string> Arenas => [.. TestContent.Base.ArenaList.Select(a => a.Id)];

    /// <summary>A body that ends up inside a block (knocked in, or a spawn's jitter) comes out onto the floor, also from a corner block.</summary>
    [Theory]
    [MemberData(nameof(Arenas))]
    public void NothingStaysInsideABlock(string id)
    {
        ArenaLayout a = ArenaLayout.From(TestContent.Base.Arena(id));
        const float radius = 0.8f;
        foreach (Rect r in a.Obstacles)
            for (float x = r.MinX - 1.4f; x < r.MaxX + 1.5f; x += 0.45f) // and from just outside the arena
                for (float y = r.MinY - 1.4f; y < r.MaxY + 1.5f; y += 0.45f)
                {
                    (float px, float py) = a.Resolve(x, y, radius);
                    Assert.False(a.BlockedStatic(px, py, -0.01f), $"{id}: ({x:0.0}, {y:0.0}) ends at ({px:0.0}, {py:0.0}), still inside");
                }
    }

    /// <summary>In a room with cut corners, every named point is open floor and a Brute can walk to it from where players start.</summary>
    [Theory]
    [MemberData(nameof(Arenas))]
    public void EveryPointCanBeReached(string id)
    {
        ArenaDef def = TestContent.Base.Arena(id);
        if (!def.Obstacles.Any(o => o.Look == "gap")) return;
        ArenaLayout a = ArenaLayout.From(def);
        const float step = 0.5f, body = 0.8f;
        bool Open(float x, float y) => a.InBounds(x, y, 0.4f) && !a.Blocked(x, y, body);
        var seen = new HashSet<(int, int)>();
        var todo = new Queue<(int, int)>();
        var start = ((int)MathF.Round(def.PlayerSpawns[0].X / step), (int)MathF.Round(def.PlayerSpawns[0].Y / step));
        seen.Add(start);
        todo.Enqueue(start);
        while (todo.Count > 0)
        {
            (int x, int y) = todo.Dequeue();
            foreach ((int nx, int ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                if (Open(nx * step, ny * step) && seen.Add((nx, ny))) todo.Enqueue((nx, ny));
        }
        foreach ((string name, ArenaLayoutDef layout) in def.Layouts)
            foreach (float[] p in layout.Points ?? [])
            {
                bool near = seen.Any(c => MathF.Abs(c.Item1 * step - p[0]) <= 1f && MathF.Abs(c.Item2 * step - p[1]) <= 1f);
                Assert.True(near && !a.Blocked(p[0], p[1]), $"{id} {name}: ({p[0]}, {p[1]}) can't be reached");
            }
    }

    /// <summary>Nothing is announced or stands inside a block while the rooms are played: spawns, their jitter, knockback.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void NothingSpawnsWhereThereIsNoFloor(int slot)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 2, Run = "run/warehouse-look", Seed = seed, PlayerWeapons = ["weapon/security-smg", "weapon/security-smg"] });
            s.Console("god all on");
            s.SkipPrep();
            if (slot > 1) Assert.True(s.Console($"run goto {slot}").Ok);
            var idle = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < 25 * SimConstants.TickRate && !s.World.InBreak; t++)
            {
                s.Step(idle);
                foreach (SpawnMarker m in s.World.SpawnMarkers)
                    Assert.False(s.World.Arena.BlockedStatic(m.X, m.Y, -0.01f), $"{s.World.ArenaId} seed {seed} tick {t}: marker at ({m.X:0.0}, {m.Y:0.0})");
                foreach (EnemyState e in s.World.Enemies)
                    Assert.False(!e.Dead && s.World.Arena.BlockedStatic(e.X, e.Y, -0.01f), $"{s.World.ArenaId} seed {seed} tick {t}: enemy at ({e.X:0.0}, {e.Y:0.0})");
            }
        }
    }
}
