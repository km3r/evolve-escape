using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>BUG-0016 (0.2 QA plan): a player leaves in the break after someone voted for a branch that needs two players.</summary>
public class VoteLeaveTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>The break before Biome 1's second choice, where the Exchange (2+ players) is branch 2.</summary>
    private static RunSession AtExchangeChoice(int players, ulong seed = 3)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = seed,
                                                              PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        s.Console("god all on");
        Assert.True(s.Console("run goto 5").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.Equal(5, s.World.VoteSlot);
        Assert.Contains(2, s.World.ValidBranches(5));
        return s;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AVoteForTheExchange_WhenOnePlayerIsLeft_FallsBackToTheDefault(ulong seed)
    {
        RunSession s = AtExchangeChoice(2, seed);
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 2)).Ok);
        Assert.True(s.Console("leave 2").Ok);
        Assert.DoesNotContain(2, s.World.ValidBranches(5));
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 10; t++) s.Step(Idle);
        Assert.False(s.World.InBreak);
        Assert.Contains(s.World.ChosenBranch(5), s.World.ValidBranches(5));
    }
}
