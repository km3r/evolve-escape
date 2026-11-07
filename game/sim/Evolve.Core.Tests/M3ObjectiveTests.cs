using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 wave objectives (Issues 3–8): the objective line, progress and each new wave type.</summary>
public class M3ObjectiveTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Theory]
    [InlineData(1, 45)]
    [InlineData(2, 72)]
    [InlineData(4, 117)]
    public void Purge_QuotaScalesWithTheRunsPlayerCount(int players, int quota)
    {
        var p = new PurgeParams { Quota = [45, 72, 95, 117] };
        Assert.Equal(quota, PurgeObjective.QuotaFor(p, players));
        IObjectiveType o = new PurgeObjective();
        ObjectiveResult running = o.Evaluate(p, new ObjectiveContext(600, quota - 1, quota + 5, 10, players, players));
        Assert.Equal(ObjectiveStatus.Running, running.Status);
        Assert.Equal($"PURGE  {quota - 1} / {quota}", running.Text);
        Assert.InRange(running.Progress, 0.9f, 1f);
        Assert.Equal(ObjectiveStatus.Success, o.Evaluate(p, new ObjectiveContext(600, quota, quota, 0, players, players)).Status);
    }

    [Fact]
    public void Purge_OneQuotaValue_AppliesToEveryPlayerCount()
    {
        var p = new PurgeParams { Quota = [30] };
        Assert.Equal(30, PurgeObjective.QuotaFor(p, 1));
        Assert.Equal(30, PurgeObjective.QuotaFor(p, 4));
    }

    [Fact]
    public void PurgeWave_EndsAtTheQuota_AndItsBudgetNeverRunsOut()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 4, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god on");
        s.Console("wave win"); // W1 → break
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        Assert.Equal("wave-type/purge", s.World.Wave!.Value.Type);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        float lastProgress = 0f;
        for (int t = 0; t < 400 * SimConstants.TickRate && !s.World.InBreak; t++)
        {
            Bots.BotInput.Fill(s.World, commands);
            s.Step(commands);
            if (s.World.Wave is WaveView wv && wv.Status == ObjectiveStatus.Running)
            {
                Assert.True(wv.Progress >= lastProgress - 1e-4f, "progress never goes back");
                lastProgress = wv.Progress;
            }
        }
        Assert.True(s.World.InBreak, "the Purge wave reached its quota");
        Assert.True(s.World.Wave!.Value.Kills >= 45);
    }

    [Fact]
    public void Survive_ReportsProgress()
    {
        IObjectiveType o = new SurviveObjective();
        ObjectiveResult r = o.Evaluate(new SurviveParams { Seconds = 40 }, new ObjectiveContext(20 * SimConstants.TickRate, 0, 0, 0, 1, 1));
        Assert.Equal(0.5f, r.Progress, 3);
    }
}
