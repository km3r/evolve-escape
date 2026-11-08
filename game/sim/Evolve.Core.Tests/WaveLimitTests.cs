using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issue 4: soft and hard limits on untimed waves (core-loop.md, m3-wave-types.md).</summary>
public class WaveLimitTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A run whose first wave is a Purge with a 2 s soft limit and a 6 s hard limit, and enemies too far away to matter.</summary>
    private static RunSession Session(int players = 1)
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 0.01f),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", extra: ",\"threatCost\":1,\"currency\":10"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["waves/p.json"] = "{\"id\":\"wave/p\",\"display\":\"p\",\"type\":\"wave-type/purge\",\"params\":{\"quota\":[1000]},\"softLimitSeconds\":2,\"hardLimitSeconds\":6,"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"startDelaySeconds\":0,\"minPlayerDistance\":2,\"budget\":{\"threat\":1,\"seconds\":1,\"curve\":[0,1],\"eliteChance\":0,\"sustain\":true}}}",
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/p\",\"wave/p\"]}",
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        _content = r.Content!;
        return new RunSession(_content, new WorldSetup { PlayerCount = players, Run = "run/r", PlayerWeapons = Enumerable.Repeat("weapon/w", players).ToArray() });
    }

    private static ContentSet _content = null!;

    [Fact]
    public void PastTheSoftLimit_RewardsDontShrink_ButSpawnsRamp()
    {
        // Q-091 (user): "Xp/ money shouldn't shrink". The soft limit only ramps spawns.
        RunSession s = Session();
        World w = s.World;
        s.Console("god on");
        int Drop()
        {
            int before = w.Pickups.ToArray().Sum(k => k.Amount);
            w.KillEnemy(w.SpawnEnemy("enemy/dummy", 30f, 0f));
            return w.Pickups.ToArray().Sum(k => k.Amount) - before;
        }
        int full = Drop() + Drop() + Drop() + Drop();
        float targetBefore = w.WaveThreatTarget;
        TestSteps.Until(s, () => w.WaveSoftLimitTicksLeft <= 0, 120 * SimConstants.TickRate, "the soft limit");
        s.Step(Idle);
        Assert.Equal(1f, w.WaveRewardScale, 3);
        Assert.Equal(full, Drop() + Drop() + Drop() + Drop());
        Assert.True(w.WaveThreatTarget > targetBefore * 1.05f, "spawns ramp past the soft limit");
    }

    [Fact]
    public void TheShrinkKnob_StillWorks_ForModesThatWantIt()
    {
        var r = new SoftLimitRulesDef { CurrencyStep = 0.1f, CurrencyFloor = 0.5f };
        Assert.Equal(0.5f, MathF.Max(r.CurrencyFloor, 1f - r.CurrencyStep * 9), 3);
        Assert.Equal(0f, TestContent.Base.Progression.SoftLimit.CurrencyStep, 3); // the base game doesn't shrink
    }

    [Fact]
    public void HardLimit_FailsTheWave_ButTheRunGoesOn()
    {
        RunSession s = Session();
        World w = s.World;
        s.Console("god on");
        for (int t = 0; t < 8 * SimConstants.TickRate && !w.InBreak; t++) s.Step(Idle);
        Assert.True(w.InBreak, "the run goes on to the break");
        Assert.True(w.WaveTimedOut);
        Assert.Equal(RunPhase.Break, w.Run!.Value.Phase);
        Assert.Empty(w.Enemies.ToArray()); // cleaned up like a won wave
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        Assert.False(w.WaveTimedOut); // the next wave starts clean
        Assert.Equal(1, w.Run!.Value.WaveIndex);
    }

    [Fact]
    public void AWipe_StillEndsTheRun()
    {
        RunSession s = Session(players: 2);
        s.World.DamagePlayer(0, 10000f);
        s.World.DamagePlayer(1, 10000f);
        s.Step(Idle);
        Assert.Equal(RunPhase.Lost, s.World.Run!.Value.Phase);
    }
}

/// <summary>Q-099: the fast-clear time bonus (m3-wave-types.md §3.1).</summary>
public class TimeBonusTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>The Purge wave (W2 of Biome 1), won at <paramref name="seconds"/> by unarmed players (no kills, no drops):
    /// each player's currency before and after the wave end.</summary>
    private static (int Before, int After) WinPurgeAt(float seconds, int players = 1)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = 5,
                                                              PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        s.Console("god all on");
        s.Console("wave win");
        for (int p = 0; p < players; p++) s.Act(new BreakCommand(p, "action/ready"));
        s.Step(Idle);
        Assert.Equal("wave-type/purge", s.World.Wave!.Value.Type);
        for (int p = 1; p <= players; p++) Assert.True(s.Console($"drop weapon 1 {p}").Ok);
        while (s.World.Wave!.Value.ElapsedTicks < seconds * SimConstants.TickRate)
        {
            Assert.True(s.World.Wave!.Value.Status == Encounters.ObjectiveStatus.Running, $"the wave ended early: {s.World.Wave!.Value.Text} at {s.World.Wave!.Value.ElapsedTicks} kills {s.World.Wave!.Value.Kills} spawned {s.World.Wave!.Value.Spawned}");
            s.Step(Idle);
        }
        int before = s.World.Currency(players - 1);
        Assert.True(s.Console("wave win").Ok);
        return (before, s.World.Currency(players - 1));
    }

    [Fact]
    public void ClearedByTheTarget_PaysTheFullBonus_ToEachPlayer()
    {
        (int before, int after) = WinPurgeAt(20f, players: 2);
        Assert.Equal(5, after - before); // wave 2's amount, flat per player, not player-scaled
    }

    [Fact]
    public void AfterTheSoftLimit_NoBonus()
    {
        (int before, int after) = WinPurgeAt(71f);
        Assert.Equal(0, after - before);
    }

    [Fact]
    public void TheBonus_FadesBy25PercentPerFull5Seconds_AndIsGoneAtTheSoftLimit()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-purge", PlayerWeapons = ["weapon/security-smg"] });
        w.SetGodMode(0, true);
        Assert.True(Debug.DebugConsole.Execute(w, "drop weapon 1").Ok); // unarmed: the quota can't finish the wave first
        int At(float seconds)
        {
            while (w.Wave!.Value.ElapsedTicks < seconds * SimConstants.TickRate)
            {
                Assert.True(w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running, $"the wave ended early: {w.Wave!.Value.Text}");
                w.Step(Idle);
            }
            return w.WaveTimeBonusNow;
        }
        int full = At(10f);
        Assert.True(full > 0);
        Assert.Equal(full, At(54.9f)); // inside the first 5 s past the target (50 s)
        Assert.Equal((int)MathF.Round(full * 0.75f), At(55.5f));
        Assert.Equal((int)MathF.Round(full * 0.25f), At(65.5f));
        Assert.Equal(0, At(70.5f)); // the soft limit
    }
}
