using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M5 Issue 8: "continue without Pn" (Q-064, coop.md "Continue without Pn").</summary>
public class LeaveTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession Run(int players, ulong seed = 2) =>
        new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = seed,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        }).SkipPrep();

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ALeftPlayer_StaysOut_HasNoMarker_AndTheirWalletFreezes(int players)
    {
        RunSession s = Run(players);
        World w = s.World;
        int last = players - 1, charges = w.ReviveCharges, wallet = w.Currency(last);
        Assert.True(s.Console($"leave {players}").Ok);
        Assert.True(w.HasLeft(last) && w.IsOut(last));
        Assert.False(w.HasReviveMarker(last));
        w.AddCurrency(last, 50);
        w.GiveXp(last, 1000f);
        Assert.Equal(wallet, w.Currency(last));
        Assert.Equal(0, w.Level(last));
        Assert.Equal(charges, w.ReviveCharges); // the pool doesn't shrink
        Assert.True(s.Console("wave win").Ok);
        Assert.True(w.InBreak);
        Assert.True(w.IsOut(last)); // back at wave end: everyone but them
        Assert.False(w.IsOut(0));
        Assert.False(s.Act(new BreakCommand(last, "action/ready")).Ok);
        Assert.False(s.Console($"revive {players}").Ok);
    }

    [Fact]
    public void TheBreak_NeverWaitsOnThem_AndOnlyRemainingPlayersVote()
    {
        RunSession s = Run(3);
        World w = s.World;
        s.Console("leave 3");
        s.Console("run goto 2"); // wins W1: the break before the first choice point
        s.Console("wave win");
        Assert.True(w.InBreak);
        Assert.True(w.VoteSlot >= 0);
        Assert.Equal(-1, w.VoteOf(2));
        Assert.False(s.Act(new BreakCommand(2, "action/vote", Index: 0)).Ok);
        s.Act(new BreakCommand(0, "action/vote", Index: 1));
        s.Act(new BreakCommand(1, "action/vote", Index: 1));
        s.Act(new BreakCommand(0, "action/ready"));
        s.Act(new BreakCommand(1, "action/ready"));
        s.Step(Idle);
        Assert.False(w.InBreak); // P3 counts as ready, so the break ends
    }

    [Fact]
    public void Wipe_CountsPlayersStillIn()
    {
        RunSession s = Run(3);
        World w = s.World;
        s.Console("leave 3");
        w.DamagePlayer(0, 100000f);
        w.DamagePlayer(1, 100000f);
        s.Step(Idle);
        Assert.Equal(RunPhase.Lost, w.Run!.Value.Phase);
    }

    [Fact]
    public void CantLeaveSolo_OrTheLastPlayerIn()
    {
        Assert.False(Run(1).Console("leave 1").Ok);
        RunSession s = Run(2);
        Assert.True(s.Console("leave 2").Ok);
        Assert.False(s.Console("leave 1").Ok); // the last one in
        Assert.False(s.Console("leave 2").Ok); // already gone
    }

    [Fact]
    public void ALeaveAtTheExchange_CancelsTheirRequests_AndClosesTradingBelowTwo()
    {
        RunSession s = Run(2, 3);
        World w = s.World;
        s.Console("run goto 5");
        s.Console("wave win");
        s.Console("branch force 3");
        s.Console("run goto 6");
        s.Console("wave win");
        Assert.True(w.ExchangeOpen);
        w.AddCurrency(0, 100);
        int before = w.Currency(0);
        Assert.True(s.Act(new BreakCommand(0, "action/gift", "40", 1)).Ok);
        Assert.True(s.Console("leave 2").Ok);
        Assert.Empty(w.Trades);
        Assert.Equal(before, w.Currency(0)); // the held gift came back
        Assert.False(w.ExchangeOpen);
    }

    [Fact]
    public void AFrozenWallet_GetsNothingFromAWave_ThePullInIncluded()
    {
        RunSession s = Run(3);
        World w = s.World;
        s.Console("leave 3");
        int frozen = w.Currency(2), others = w.Currency(0) + w.Currency(1);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 900; t++)
        {
            Evolve.Core.Bots.BotInput.Fill(w, commands);
            s.Step(commands);
        }
        s.Console("wave win"); // uncollected currency is pulled in and split among players still in
        Assert.Equal(frozen, w.Currency(2));
        Assert.True(w.Currency(0) + w.Currency(1) > others);
    }

    [Fact]
    public void ARunWithALeave_Replays()
    {
        RunSession s = Run(3, 7);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 600; t++)
        {
            if (t == 120) Assert.True(s.Console("leave 2").Ok);
            Evolve.Core.Bots.BotInput.Fill(s.World, commands);
            s.Step(commands);
        }
        Assert.True(s.World.HasLeft(1));
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
