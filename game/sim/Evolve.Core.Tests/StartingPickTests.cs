using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-110: a prep break before W1 with a starting implant pick, then a serum pick; the shop opens after wave 1.</summary>
public class StartingPickTests
{
    private static RunSession Biome1(int players = 1) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = 3,
                                               PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });

    private static MutationKind KindOf(PickCard c) => TestContent.Base.Mutation(c.Id).Kind;

    [Fact]
    public void TheRun_OpensInAPrepBreak_WithAnImplantOffer_ThenASerumOffer()
    {
        RunSession s = Biome1();
        World w = s.World;
        Assert.True(w.IsPrepBreak);
        Assert.True(w.InBreak);
        Assert.Equal(0, w.NextSlot);
        PickOffer first = w.CurrentOffer(0)!;
        Assert.Equal(PickKind.Mutation, first.Kind);
        Assert.NotEmpty(first.Cards);
        Assert.All(first.Cards, c => Assert.Equal(MutationKind.Implant, KindOf(c)));
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        PickOffer second = w.CurrentOffer(0)!;
        Assert.All(second.Cards, c => Assert.Equal(MutationKind.Serum, KindOf(c)));
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        Assert.Equal(2, w.Mutations(0).Count);
    }

    [Fact]
    public void TheShop_IsClosed_InThePrepBreak()
    {
        RunSession s = Biome1();
        ActionResult r = s.Act(new BreakCommand(0, "action/buy", Index: 0));
        Assert.False(r.Ok);
        Assert.Contains("after wave 1", r.Reason);
        Assert.False(s.Act(new BreakCommand(0, "action/sell", Index: 0)).Ok);
    }

    [Fact]
    public void Ready_StartsWave1_AndUntakenPicksCarryOver()
    {
        RunSession s = Biome1(2);
        s.Act(new BreakCommand(0, "action/ready"));
        s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        Assert.True(s.World.IsPrepBreak); // P2 isn't ready
        s.Act(new BreakCommand(1, "action/ready"));
        s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        Assert.False(s.World.IsPrepBreak);
        Assert.Equal(RunPhase.Wave, s.World.Run!.Value.Phase);
        Assert.Equal(0, s.World.Run!.Value.WaveIndex);
        Assert.Equal(2, s.World.PendingPicks(0).Count); // carried to the first real break
    }

    [Fact]
    public void ADebugSkip_StartsWave1_AndThePrepBreakReplays()
    {
        RunSession s = Biome1();
        Assert.True(s.Console("wave win").Ok); // skips the prep break, then wins wave 1
        Assert.True(s.World.InBreak);
        Assert.False(s.World.IsPrepBreak);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
