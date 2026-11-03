using Evolve.Sim.Testing;

namespace Evolve.Sim.Tests;

public class WorldTests
{
    private static ulong RunWithBots(SimConfig config, int ticks, ulong botSeed = 7)
    {
        var world = new World(config);
        var bots = new BotInputs(botSeed);
        for (int t = 0; t < ticks; t++) world.Step(bots.Next(world));
        return world.ComputeHash();
    }

    /// <summary>A quiet one-player arena with no spawning, for focused rule tests.</summary>
    private static SimConfig Quiet(int players = 1)
    {
        return new SimConfig
        {
            PlayerCount = players,
            Mode = SpawnMode.Wave,
            WaveBaseSpawnPerSecond = 0f,
            WaveDurationTicks = 60 * 600,
        };
    }

    private static PlayerInput[] Idle() => new PlayerInput[World.MaxPlayers];

    // ---------------------------------------------------------------- determinism

    [Fact]
    public void SameSeedAndInputs_GiveSameState()
    {
        Assert.Equal(RunWithBots(Scenarios.Wave(123), 1200), RunWithBots(Scenarios.Wave(123), 1200));
        Assert.Equal(RunWithBots(Scenarios.Stress(300, 2000, 5), 600), RunWithBots(Scenarios.Stress(300, 2000, 5), 600));
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentState()
    {
        Assert.NotEqual(RunWithBots(Scenarios.Wave(1), 600), RunWithBots(Scenarios.Wave(2), 600));
    }

    [Fact]
    public void DifferentInputs_GiveDifferentState()
    {
        Assert.NotEqual(RunWithBots(Scenarios.Wave(1), 600, botSeed: 1), RunWithBots(Scenarios.Wave(1), 600, botSeed: 2));
    }

    // ---------------------------------------------------------------- aiming (Q-005)

    [Fact]
    public void AimedWeapon_FiresAtFullRateWhileAiming_AndReducedRateWhenIdle()
    {
        var c = Quiet();
        c.EnemyMaxHp = 1e9f;
        c.EnemySpeed = 0f;

        // Idle stick: aimed weapon falls back to auto-targeting at 60% rate.
        var idle = new World(c);
        idle.AddEnemy(6f, -2f);
        var none = Idle();
        for (int t = 0; t < 600; t++) idle.Step(none);
        // 600 ticks / (8 / 0.6) ticks per shot = 45 shots.
        Assert.InRange(idle.ShotsAimedFallback[0], 44, 46);
        Assert.Equal(0, idle.ShotsAimed[0]);
        // Auto weapon: 600 / 12 = 50 shots.
        Assert.InRange(idle.ShotsAuto[0], 49, 51);

        // Stick held: full rate along the stick.
        var aiming = new World(c);
        aiming.AddEnemy(6f, -2f);
        var aim = Idle();
        aim[0] = new PlayerInput(0f, 0f, 0f, 1f);
        for (int t = 0; t < 600; t++) aiming.Step(aim);
        Assert.InRange(aiming.ShotsAimed[0], 74, 76); // 600 / 8 = 75
        Assert.Equal(0, aiming.ShotsAimedFallback[0]);
    }

    [Fact]
    public void AimedShots_TravelAlongTheStick()
    {
        var c = Quiet();
        var w = new World(c);
        var aim = Idle();
        aim[0] = new PlayerInput(0f, 0f, 0f, 1f); // straight "up" (+Y)
        w.Step(aim);

        // No enemies, so the auto weapon can't fire: the only projectile is the aimed shot.
        Assert.Equal(1, w.ProjectileCount);
        Assert.Equal(0f, w.ProjVX[0], 4);
        Assert.True(w.ProjVY[0] > 0f);
    }

    [Fact]
    public void StickInsideDeadzone_CountsAsIdle()
    {
        var c = Quiet();
        var w = new World(c);
        var input = Idle();
        input[0] = new PlayerInput(0f, 0f, 0.1f, 0.1f); // length ≈ 0.14 < 0.3 deadzone
        w.Step(input);
        Assert.False(w.PlayerAiming[0]);
        Assert.Equal(0, w.ProjectileCount); // no enemies, so the fallback has no target either
    }

    // ---------------------------------------------------------------- combat & co-op rules

    [Fact]
    public void Kill_IsCreditedToTheShooter()
    {
        var c = Quiet(players: 2);
        c.EnemyMaxHp = 5f; // one auto shot (5 damage) kills
        c.EnemySpeed = 0f;
        var w = new World(c);
        w.AddEnemy(-2f, 4f); // 6 units above player 0 at (-2, -2); player 1 is at (2, -2)

        SimEvent? kill = null;
        var input = Idle();
        for (int t = 0; t < 120 && kill == null; t++)
        {
            w.Step(input);
            foreach (var e in w.Events) if (e.Type == SimEventType.Kill) kill = e;
        }

        Assert.NotNull(kill);
        Assert.Equal(0, w.EnemyCount);
        Assert.InRange(kill!.Value.A, 0, 1); // credited to whichever player's shot landed
        Assert.True(w.ShotsAuto[kill.Value.A] + w.ShotsAimedFallback[kill.Value.A] > 0);
    }

    [Fact]
    public void PlayerAtZeroHp_IsOutUntilWaveEnds_ThenReturnsAtFullHp()
    {
        var c = Quiet(players: 2);
        c.WaveDurationTicks = 120;
        c.EnemyMaxHp = 1e9f;
        c.EnemySpeed = 0f;
        var w = new World(c);
        w.SetPlayerHp(0, c.EnemyContactDamage); // one hit takes player 0 out
        w.AddEnemy(-2f, -2f); // on top of player 0

        var input = Idle();
        w.Step(input);
        Assert.True(w.PlayerOut[0]);
        Assert.False(w.PlayerOut[1]);
        Assert.False(w.RunOver);
        Assert.Contains(w.Events, e => e.Type == SimEventType.PlayerOut && e.A == 0);

        bool returned = false;
        for (int t = 1; t < 125; t++)
        {
            w.Step(input);
            if (w.Events.Any(e => e.Type == SimEventType.PlayerReturned && e.A == 0)) returned = true;
        }

        Assert.True(returned);
        Assert.False(w.PlayerOut[0]);
        Assert.Equal(c.PlayerMaxHp, w.PlayerHp[0]);
        Assert.Equal(1, w.WaveIndex);
        Assert.Equal(0, w.EnemyCount); // wave end clears the arena
    }

    [Fact]
    public void AllPlayersOut_EndsTheRun()
    {
        var c = Quiet(players: 1);
        c.EnemyMaxHp = 1e9f;
        c.EnemySpeed = 0f;
        var w = new World(c);
        w.SetPlayerHp(0, 1f);
        w.AddEnemy(-2f, -2f);

        w.Step(Idle());
        Assert.True(w.RunOver);
        Assert.Contains(w.Events, e => e.Type == SimEventType.Wipe);

        // After a wipe the world is frozen: only the tick counter advances.
        int tick = w.Tick, enemies = w.EnemyCount, projectiles = w.ProjectileCount;
        float ex = w.EnemyX[0], px = w.PlayerX[0];
        var moving = Idle();
        moving[0] = new PlayerInput(1f, 0f, 1f, 0f);
        for (int t = 0; t < 30; t++) w.Step(moving);
        Assert.Equal(tick + 30, w.Tick);
        Assert.Equal(enemies, w.EnemyCount);
        Assert.Equal(projectiles, w.ProjectileCount);
        Assert.Equal(ex, w.EnemyX[0]);
        Assert.Equal(px, w.PlayerX[0]);
    }

    [Fact]
    public void Invulnerable_PlayersTakeNoDamage()
    {
        var c = Scenarios.Stress(300, 0);
        var w = new World(c);
        var bots = new BotInputs(1);
        for (int t = 0; t < 1200; t++) w.Step(bots.Next(w));
        for (int p = 0; p < 4; p++) Assert.Equal(c.PlayerMaxHp, w.PlayerHp[p]);
    }

    [Fact]
    public void Players_StayInsideTheArena()
    {
        var c = Quiet();
        var w = new World(c);
        var input = Idle();
        input[0] = new PlayerInput(1f, 1f, 0f, 0f);
        for (int t = 0; t < 1000; t++) w.Step(input);
        Assert.InRange(w.PlayerX[0], w.Grid.MinX + c.PlayerRadius, w.Grid.MaxX - c.PlayerRadius);
        Assert.InRange(w.PlayerY[0], w.Grid.MinY + c.PlayerRadius, w.Grid.MaxY - c.PlayerRadius);
    }

    [Fact]
    public void Enemies_ChaseAPlayerAroundAWall()
    {
        var c = Quiet();
        c.ArenaWidth = 30f;
        c.ArenaHeight = 20f;
        c.PlayerSpeed = 0f;
        c.EnemyMaxHp = 1e9f;
        c.AutoRange = 0.01f; // keep the player from shooting
        c.Obstacles.Add(new RectObstacle(2f, -10f, 3f, 5f)); // wall right of the player, gap at the top
        var w = new World(c);
        w.AddEnemy(10f, -2f); // behind the wall, same height as the player at (-2, -2)

        var input = Idle();
        float startDist = Dist(w, 0);
        for (int t = 0; t < 60 * 15; t++) w.Step(input);

        Assert.True(Dist(w, 0) < 1.5f, $"enemy should reach the player; started {startDist:0.0} away, ended {Dist(w, 0):0.0}");

        static float Dist(World world, int e) =>
            MathF.Sqrt(MathF.Pow(world.EnemyX[e] - world.PlayerX[0], 2) + MathF.Pow(world.EnemyY[e] - world.PlayerY[0], 2));
    }

    [Fact]
    public void Enemies_DoNotStackOnTopOfEachOther()
    {
        var c = Quiet();
        c.EnemyMaxHp = 1e9f;
        c.AutoRange = 0.01f;
        c.PlayerSpeed = 0f;
        var w = new World(c);
        for (int i = 0; i < 40; i++) w.AddEnemy(10f + (i % 8) * 0.05f, 5f + (i / 8) * 0.05f);

        var input = Idle();
        for (int t = 0; t < 600; t++) w.Step(input);

        int overlapping = 0;
        for (int i = 0; i < w.EnemyCount; i++)
        for (int j = i + 1; j < w.EnemyCount; j++)
        {
            float dx = w.EnemyX[i] - w.EnemyX[j], dy = w.EnemyY[i] - w.EnemyY[j];
            if (dx * dx + dy * dy < 0.2f * 0.2f) overlapping++; // much closer than the 0.8 separation distance
        }
        Assert.True(overlapping < 5, $"{overlapping} enemy pairs are nearly on top of each other");
    }

    // ---------------------------------------------------------------- stress & performance hygiene

    [Fact]
    public void StressMode_HoldsTargetCounts()
    {
        var w = new World(Scenarios.Stress(300, 2000));
        var bots = new BotInputs(1);
        long enemySum = 0, projSum = 0;
        const int warmup = 120, measure = 600;
        for (int t = 0; t < warmup + measure; t++)
        {
            w.Step(bots.Next(w));
            if (t < warmup) continue;
            enemySum += w.EnemyCount;
            projSum += w.ProjectileCount;
        }
        Assert.InRange(enemySum / (double)measure, 285, 300);
        Assert.InRange(projSum / (double)measure, 1900, 2100);
    }

    [Fact]
    public void Step_DoesNotAllocateAfterWarmup()
    {
        var w = new World(Scenarios.Stress(1000, 3000));
        var bots = new BotInputs(1);
        for (int t = 0; t < 600; t++) w.Step(bots.Next(w));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 600; t++) w.Step(bots.Next(w));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    // ---------------------------------------------------------------- join / leave

    [Fact]
    public void PlayerCanJoinAndLeaveMidRun()
    {
        var c = Quiet(players: 1);
        var w = new World(c);
        var input = Idle();
        for (int t = 0; t < 60; t++) w.Step(input);

        w.JoinPlayer(2);
        Assert.True(w.PlayerActive[2]);
        Assert.Equal(c.PlayerMaxHp, w.PlayerHp[2]);

        input[2] = new PlayerInput(1f, 0f, 0f, 0f);
        float before = w.PlayerX[2];
        for (int t = 0; t < 30; t++) w.Step(input);
        Assert.True(w.PlayerX[2] > before, "joined player should respond to input");

        w.LeavePlayer(2);
        Assert.False(w.PlayerActive[2]);
        float frozen = w.PlayerX[2];
        for (int t = 0; t < 30; t++) w.Step(input);
        Assert.Equal(frozen, w.PlayerX[2]); // inactive slots ignore input
    }

    [Fact]
    public void LastPlayerLeaving_IsNotAWipe()
    {
        var c = Quiet(players: 1);
        var w = new World(c);
        w.LeavePlayer(0);
        for (int t = 0; t < 30; t++) w.Step(Idle());
        Assert.False(w.RunOver);
    }

    [Fact]
    public void JoinAndLeave_DoNotChangeGoldenHashes()
    {
        // Engines compare against hashes recorded in spike/results/sim.md; adding join/leave must not change them.
        Assert.Equal(0xAB7D8DECC379FE71UL, RunWithBots(Scenarios.Wave(12345), 3600, botSeed: 1));
        Assert.Equal(0xCA76981C96979F0EUL, RunWithBots(Scenarios.Stress(300, 2000, 12345), 3600, botSeed: 1));
    }

    [Fact]
    public void Config_RejectsCellsTooSmallForNeighborQueries()
    {
        var c = new SimConfig { CellSize = 0.5f }; // enemy separation reach is 0.8
        Assert.Throws<ArgumentException>(() => new World(c));
    }
}
