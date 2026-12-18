using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Fixes from the M3 code review (docs/reviews/2026-11-07-m3-code-review-digest.md, batch 1).</summary>
public class ReviewFixTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static RunSession Biome1(int players = 1)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = 4,
                                                              PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        return s.SkipPrep();
    }

    [Fact]
    public void S1_SoloEscape_GoingDownOnAnOpenPad_DoesNotWinTheWave()
    {
        RunSession s = Biome1();
        Assert.True(s.Console("run goto 5").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.Console("branch force 1").Ok); // Escape
        Assert.True(s.Console("run goto 6").Ok);
        Assert.Equal("wave-type/escape", s.World.Wave!.Value.Type);
        Assert.True(s.Console("wave time 40").Ok); // the pad is open after step 3 (36 s)
        s.Step(Idle);
        s.World.DamagePlayer(0, 100000f); // down, with the second wind charge
        Assert.True(s.World.IsOut(0));
        s.Step(Idle);
        s.Step(Idle);
        Assert.Equal(ObjectiveStatus.Running, s.World.Wave!.Value.Status);
        Assert.Equal(1, s.World.ReviveCharges); // not spent yet, and not kept by a hollow win
    }

    [Fact]
    public void S2_CurveBudgets_DontJumpAtTheSoftLimit()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 2, Wave = "wave/lockdown-ai", Seed = 3, PlayerWeapons = ["weapon/railgun", "weapon/railgun"] });
        w.SetGodMode(0, true);
        w.SetGodMode(1, true);
        Assert.True(Debug.DebugConsole.Execute(w, "wave time 179.9").Ok); // soft limit 180 s
        w.Step(Idle);
        float before = w.WaveThreatTarget;
        for (int t = 0; t < 20; t++) w.Step(Idle);
        float jump = w.WaveThreatTarget - before;
        Assert.True(jump < 5f, $"the target grew {jump} in 20 ticks across the soft limit");
    }

    [Fact]
    public void S3_ABossBreather_TakesNoStatuses_AndBringsNoAdds()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/warden-unit", Seed = 3, PlayerWeapons = ["weapon/railgun"] });
        w.SetGodMode(0, true);
        for (int t = 0; t < 120; t++) w.Step(Idle);
        int boss = w.BossBar!.Value.EnemyId;
        w.DamageEnemyForTest(boss, 1e6f); // to the first threshold: the breather starts
        w.Step(Idle);
        Assert.True(w.BossBar!.Value.Breather);
        Assert.False(w.ApplyStatus(boss, TestContent.Base.Statuses[0].Id, 0));
        float spent = w.WaveThreatSpent;
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(spent, w.WaveThreatSpent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // N1 Issue 8: the pattern Warden's interrupt
    public void S4_APhaseThreshold_ClearsTheBossesAttackDecals(bool pattern)
    {
        var w = new World(TestContent.Warden(pattern), new WorldSetup { PlayerCount = 1, Wave = "wave/warden-unit", Seed = 3, PlayerWeapons = ["weapon/railgun"] });
        w.SetGodMode(0, true);
        int boss = -1;
        for (int t = 0; t < Seconds(20f); t++)
        {
            w.Step(Idle);
            boss = w.BossBar?.EnemyId ?? -1;
            if (boss >= 0 && w.Telegraphs.ToArray().Any(x => x.EnemyId == boss)) break;
        }
        Assert.Contains(w.Telegraphs.ToArray(), x => x.EnemyId == boss); // an attack is winding up
        w.DamageEnemyForTest(boss, 1e6f);
        w.Step(Idle);
        Assert.DoesNotContain(w.Telegraphs.ToArray(), x => x.EnemyId == boss);
    }

    [Fact]
    public void S11_ADashInFlight_StopsAtTheWaveEnd()
    {
        RunSession s = Biome1();
        s.Console("god all on");
        var dash = new PlayerCommand[SimConstants.MaxPlayers];
        dash[0] = new PlayerCommand(1f, 0f, 0f, 0f, (uint)Input.CommandButtons.Dash);
        s.Step(dash);
        Assert.True(s.World.IsDashing(0));
        Assert.True(s.Console("wave win").Ok);
        Assert.False(s.World.IsDashing(0));
    }

    [Fact]
    public void S5_BotRuns_PlayEachWavesOwnArena()
    {
        Assert.Null(new BotRunOptions().Arena);
    }

    [Fact]
    public void S8_AChoiceWithNoValidBranch_AndNoFallback_IsRejected()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["registries/branch-rewards.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "branch-rewards.json")),
            ["waves/w.json"] = "{\"id\":\"wave/w\",\"display\":\"w\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":1},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"budget\":{\"threat\":1,\"seconds\":1,\"curve\":[0,1]}}}",
            ["biomes/b.json"] = "{\"id\":\"biome/b\",\"display\":\"b\",\"slots\":[{\"wave\":\"wave/w\"},{\"branches\":[{\"wave\":\"wave/w\",\"reward\":\"branch-reward/exchange\"}]}]}",
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"biomes\":[\"biome/b\"]}",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Contains("no branch is valid at 1 player", r.Report.ToString());
    }

    [Fact]
    public void HitExplanations_DontChangeTheSim()
    {
        ulong Run(bool explain)
        {
            RunSession s = Biome1(2);
            s.World.ExplainHits = explain;
            s.Console("god all on");
            var cmds = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < Seconds(30f); t++) { Bots.BotInput.Fill(s.World, cmds); s.Step(cmds); }
            return s.World.ComputeHash();
        }
        Assert.Equal(Run(true), Run(false));
    }

    [Fact]
    public void ReviewFixes_ReplayBitForBit()
    {
        RunSession s = Biome1(2);
        s.Console("god all on");
        Assert.True(s.Console("run goto 4").Ok);
        for (int t = 0; t < Seconds(20f); t++) s.Step(Idle);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
