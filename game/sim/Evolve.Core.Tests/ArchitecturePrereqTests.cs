using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M4 Issue 2: the replay sim version and the runner's god and forced-branch sweeps (the R2 move is covered by the hashes).</summary>
public class ArchitecturePrereqTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static ReplayData Recorded()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-survive", Seed = 5, PlayerWeapons = ["weapon/security-smg"] });
        for (int t = 0; t < 300; t++) s.Step(Idle);
        return s.BuildReplay();
    }

    [Fact]
    public void Replays_RecordTheSimVersion()
    {
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, Recorded());
        Assert.True(v.Ok);
        Assert.True(v.SimMatches);
        Assert.DoesNotContain("sim version", v.ToString());
    }

    [Fact]
    public void AReplayFromAnotherSimVersion_SaysSo()
    {
        ReplayData old = Recorded() with { SimVersion = 0 };
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, old);
        Assert.False(v.SimMatches);
        Assert.Contains("before versioning", v.ToString());

        ReplayData changed = old with { SimVersion = SimConstants.SimVersion + 1, Checkpoints = [new Checkpoint(old.Checkpoints[0].Tick, "0000000000000000")] };
        ReplayVerifyResult m = ReplayVerifier.Verify(TestContent.Base, changed);
        Assert.False(m.Ok);
        Assert.Contains("the sim changed", m.ToString()); // a mismatch names the likely cause
    }

    [Fact]
    public void AGodSweep_HasNoDeaths()
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 2, Players = 1, Wave = "wave/lockdown-ai", God = true, MaxSeconds = 60, BudgetMsPerTick = TestBudget.Ms,
        });
        Assert.All(s.Runs, r => Assert.Equal(0, r.Deaths));
    }

    [Fact]
    public void AForcedBranch_PlaysAtEveryChoicePoint()
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 1, Players = 2, Run = "run/biome-1", God = true, ForceBranch = 2, BudgetMsPerTick = TestBudget.Ms,
        });
        BotRunResult r = Assert.Single(s.Runs);
        Assert.Equal([2, 2], r.Branches);
        Assert.DoesNotContain(r.Choices.Keys, k => k.StartsWith("force-branch", StringComparison.Ordinal));
    }
}
