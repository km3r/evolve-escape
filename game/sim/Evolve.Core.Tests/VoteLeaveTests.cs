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
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(1, true)] // P1 was ready already: the run goes on by itself once P2 is gone
    public void AVoteForTheExchange_WhenOnePlayerIsLeft_FallsBackToTheDefault(ulong seed, bool readyFirst)
    {
        RunSession s = AtExchangeChoice(2, seed);
        Assert.True(s.Act(new BreakCommand(0, "action/vote", Index: 2)).Ok);
        if (readyFirst) Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        Assert.True(s.Console("leave 2").Ok);
        Assert.DoesNotContain(2, s.World.ValidBranches(5));
        if (!readyFirst) Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 20 * SimConstants.TickRate && s.World.InBreak; t++) s.Step(Idle); // the last call for a vote, at most
        Assert.False(s.World.InBreak);
        Assert.Contains(s.World.ChosenBranch(5), s.World.ValidBranches(5));
    }

    /// <summary>TP-02-37: whoever leaves during a team purchase gets nobody stuck, and what the others put in comes back.</summary>
    [Theory]
    [InlineData(1)] // the one who started it
    [InlineData(2)] // one who hasn't answered
    public void LeavingDuringAChargeBuy_CancelsIt_AndTheMoneyComesBack(int leaver)
    {
        RunSession s = AtExchangeChoice(3);
        World w = s.World;
        for (int p = 0; p < 3; p++) Assert.True(s.Act(new BreakCommand(p, "action/vote", Index: 1)).Ok); // the Special shop
        for (int p = 0; p < 3; p++) Assert.True(s.Act(new BreakCommand(p, "action/ready")).Ok);
        for (int t = 0; t < 10 && w.InBreak; t++) s.Step(Idle);
        Assert.True(s.Console("wave win").Ok);
        for (int p = 1; p <= 3; p++) s.Console($"give currency 500 {p}");
        int[] before = [.. Enumerable.Range(0, 3).Select(w.Currency)];
        int charges = w.ReviveCharges;
        Assert.True(s.Act(new BreakCommand(0, "action/charge-buy")).Ok);
        Assert.NotNull(w.PendingChargeBuy);
        Assert.True(s.Console($"leave {leaver}").Ok);
        Assert.Null(w.PendingChargeBuy);
        Assert.Equal(charges, w.ReviveCharges);
        for (int p = 0; p < 3; p++) if (p != leaver - 1) Assert.Equal(before[p], w.Currency(p));
    }
}
