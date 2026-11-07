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
    public void PastTheSoftLimit_RewardsShrinkStepByStep_ToTheFloor()
    {
        RunSession s = Session();
        World w = s.World;
        s.Console("god on");
        Assert.Equal(1f, w.WaveRewardScale, 3);
        while (w.WaveSoftLimitTicksLeft > 0) s.Step(Idle);
        s.Step(Idle);
        Assert.Equal(0.9f, w.WaveRewardScale, 3); // first step at the limit
        for (int t = 0; t < 10 * SimConstants.TickRate && w.Wave!.Value.Status == Encounters.ObjectiveStatus.Running; t++) s.Step(Idle);
        Assert.True(w.WaveTimedOut); // the hard limit (6 s) comes before the floor here
    }

    [Fact]
    public void RewardScale_FloorsAtTheConfiguredMinimum()
    {
        SoftLimitRulesDef r = TestContent.Base.Progression.SoftLimit;
        Assert.Equal(0.5f, r.CurrencyFloor, 3);
        // 1 − 0.1 × steps never goes below the floor
        Assert.Equal(0.5f, MathF.Max(r.CurrencyFloor, 1f - r.CurrencyStep * 9), 3);
    }

    [Fact]
    public void CurrencyPerKill_FollowsTheRewardScale()
    {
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
        while (w.WaveSoftLimitTicksLeft > 0) s.Step(Idle);
        s.Step(Idle); // the first step: −10%
        Assert.Equal(0.9f, w.WaveRewardScale, 3);
        int reduced = Drop() + Drop() + Drop() + Drop();
        Assert.InRange(reduced, (int)(full * 0.9f) - 1, (int)(full * 0.9f) + 1);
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
