using Evolve.Core.Content;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 2: arenas as data, the enemy flow field, walls and line of fire, and the collision grid.</summary>
public class ArenaTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static string Arena(string obstacles, string spawns = "[{\"x\":5,\"y\":0}]", float width = 30, float depth = 20) =>
        $"{{\"id\":\"arena/t\",\"display\":\"t\",\"width\":{width},\"depth\":{depth},\"obstacles\":[{obstacles}],\"playerSpawns\":{spawns}}}";

    private const string WallBetween = "{\"x\":0,\"y\":0,\"width\":1,\"depth\":12}";

    /// <summary>A pack with a test arena, a tanky enemy (moving or not) and a test weapon.</summary>
    private static ContentSet Load(string arena, float enemySpeed = 3f)
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["arenas/t.json"] = arena,
            ["enemies/tank.json"] = TempContent.Enemy("tank", hp: 100000, extra: $",\"notes\":\"speed\"").Replace("\"radius\":0.4", $"\"radius\":0.4,\"moveSpeed\":{enemySpeed}"),
            ["weapons/w.json"] = TempContent.Weapon("w", range: 30),
        });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static World MakeWorld(ContentSet c, float ex, float ey) =>
        new(c, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/w"], Arena = "arena/t", Enemies = [new EnemySpawn("enemy/tank", ex, ey)] });

    [Fact]
    public void BaseArena_LoadsAndPlayersSpawnOnItsPoints()
    {
        ContentSet c = TestContent.Base;
        Assert.True(c.HasArena("arena/cellblock-a"));
        var w = new World(c, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/security-smg", "weapon/security-smg"], Arena = "arena/cellblock-a" });
        Assert.Equal(41f, w.Arena.Width);
        Assert.Equal((-1.5f, 0f), w.Position(0));
        Assert.Equal((1.5f, 0f), w.Position(1));
    }

    [Theory]
    [InlineData("{\"x\":20,\"y\":0,\"width\":4,\"depth\":2}", "[{\"x\":0,\"y\":0}]", "inside the arena")]
    [InlineData(WallBetween, "[{\"x\":0,\"y\":0}]", "obstacle")]
    [InlineData("", "[]", "at least one spawn")]
    [InlineData("", "[{\"x\":40,\"y\":0}]", "inside the arena")]
    public void BadArenas_AreReported(string obstacles, string spawns, string expected)
    {
        using var temp = new TempContent();
        temp.Pack("base", new() { ["arenas/t.json"] = Arena(obstacles, spawns) });
        LoadResult r = temp.Load();
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.File == "base/arenas/t.json" && e.Message.Contains(expected));
    }

    [Fact]
    public void ArenaBiggerThanTheFrame_IsAWarning()
    {
        using var temp = new TempContent();
        temp.Pack("base", new() { ["arenas/t.json"] = Arena("", "[{\"x\":0,\"y\":0}]", width: 60, depth: 40) });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Contains(r.Report.Warnings, w => w.Message.Contains("bigger than the playable part"));
    }

    [Fact]
    public void Enemy_WalksAroundAWall_AndNeverEntersIt()
    {
        ContentSet c = Load(Arena(WallBetween));
        World w = MakeWorld(c, -5f, 0f);
        Rect wall = w.Arena.Obstacles[0];
        float closest = float.MaxValue;
        for (int t = 0; t < 12 * SimConstants.TickRate; t++)
        {
            w.Step(Idle);
            EnemyState e = w.Enemies[0];
            float cx = Math.Clamp(e.X, wall.MinX, wall.MaxX), cy = Math.Clamp(e.Y, wall.MinY, wall.MaxY);
            Assert.True((e.X - cx) * (e.X - cx) + (e.Y - cy) * (e.Y - cy) >= 0.4f * 0.4f - 1e-3f, $"enemy inside the wall at tick {t}");
            (float px, float py) = w.Position(0);
            closest = MathF.Min(closest, MathF.Sqrt((e.X - px) * (e.X - px) + (e.Y - py) * (e.Y - py)));
        }
        Assert.True(closest < 1.2f, $"enemy never reached the player (closest {closest:0.00} u)");
    }

    [Fact]
    public void Walls_BlockShots_AndTargeting()
    {
        World w = MakeWorld(Load(Arena(WallBetween), enemySpeed: 0f), -5f, 0f);
        int shots = 0;
        for (int t = 0; t < 120; t++)
        {
            w.Step(Idle);
            shots += w.Events.Count(e => e.Type == SimEventType.Shot);
        }
        Assert.Equal(0, shots); // no clear line, no valid target
    }

    [Fact]
    public void LowCover_BlocksMovementButNotShots()
    {
        string lowCover = "{\"x\":0,\"y\":0,\"width\":1,\"depth\":12,\"blocksShots\":false}";
        World w = MakeWorld(Load(Arena(lowCover), enemySpeed: 0f), -5f, 0f);
        int hits = 0;
        for (int t = 0; t < 120; t++)
        {
            w.Step(Idle);
            hits += w.Events.Count(e => e.Type == SimEventType.Hit);
        }
        Assert.True(hits > 0);
        Assert.True(w.Arena.Blocked(0f, 0f)); // still an obstacle for walking
    }

    [Fact]
    public void ProjectilesStopAtWalls()
    {
        World w = MakeWorld(Load(Arena(WallBetween), enemySpeed: 0f), -5f, 0f);
        w.SpawnProjectile(0, "weapon/w", 4f, 0f, -20f, 0f, 60);
        for (int t = 0; t < 30; t++) w.Step(Idle);
        Assert.Equal(0, w.Projectiles.Length);
        Assert.Equal(100000f, w.Enemies[0].Hp);
    }

    [Fact]
    public void DynamicObstacles_RerouteTheFlowField()
    {
        World w = MakeWorld(Load(Arena("")), -5f, 0f);
        FlowField f = w.Flow;
        f.Build([(5f, 0f)]);
        Assert.True(f.Direction(-5f, 0f).X > 0.9f); // straight across the open floor

        var door = new Rect(-0.5f, -6f, 0.5f, 6f, true);
        f.SetDynamic(door, blocked: true);
        f.Build([(5f, 0f)]);
        (int c, int r) = f.CellOf(0f, 0f);
        Assert.True(f.IsBlocked(c, r));
        Assert.True(MathF.Abs(f.Direction(-1.0f, 0f).Y) > 0.5f); // has to go around now

        f.SetDynamic(door, blocked: false);
        f.Build([(5f, 0f)]);
        Assert.False(f.IsBlocked(c, r));
    }

    [Fact]
    public void Grid_FindsTheSameHitsAsBruteForce()
    {
        ulong Run(bool brute)
        {
            var w = new World(TestContent.Base, CrowdScene.Setup(TestContent.Base, seed: 11)) { BruteForceCollisions = brute };
            for (int t = 0; t < 240; t++)
            {
                CrowdScene.TopUp(w, enemies: 200, projectiles: 1500);
                w.Step(Idle);
            }
            return w.ComputeHash();
        }
        Assert.Equal(Run(brute: true), Run(brute: false));
    }

    [Fact]
    public void EnemiesPushApart_InsteadOfStacking()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        w.SetPlayerOut(0, false);
        for (int i = 0; i < 6; i++) w.SpawnEnemy("enemy/crawler", 15f, 10f); // all on one spot, out of range
        for (int t = 0; t < 30; t++) w.Step(Idle);
        EnemyState[] e = w.Enemies.ToArray();
        for (int a = 0; a < e.Length; a++)
            for (int b = a + 1; b < e.Length; b++)
                Assert.True(MathF.Abs(e[a].X - e[b].X) + MathF.Abs(e[a].Y - e[b].Y) > 0.05f, "two crawlers still stacked");
    }
}
