using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 6: implants in body slots, the replace confirm, and the on-hurt / on-dash effects they use.</summary>
public class ImplantTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Solo() => new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Arena = "arena/cellblock-a" });

    [Fact]
    public void Implant_FillsItsSlot_AndASecondForTheSlotReplacesIt()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/spring-tendons");
        Assert.Equal("mutation/spring-tendons", w.ImplantIn(0, "slot:legs"));
        Assert.Null(w.ImplantIn(0, "slot:torso"));
        Assert.Equal("mutation/spring-tendons", w.ReplacedBy(0, "mutation/spring-tendons"));
        Assert.Null(w.ReplacedBy(0, "mutation/reactive-plating"));
        w.GiveMutation(0, "mutation/spring-tendons");
        Assert.Single(w.Mutations(0)); // replaced, not stacked
        Assert.Contains(w.ReplaceLosses(0, "mutation/spring-tendons"), l => l.Contains("Myo strain 1 → 0"));
    }

    [Fact]
    public void ReactivePlating_StacksArmorOnHurt_ThenExpires_AndEndsWhenRemoved()
    {
        World w = Solo();
        StatDef armor = TestContent.Base.Stats.Get("stat/armor");
        w.GiveMutation(0, "mutation/reactive-plating");
        for (int i = 0; i < 4; i++)
        {
            w.DamagePlayer(0, 5f);
            w.Step(Idle);
        }
        Assert.Equal(9f, w.PlayerStat(0, armor).Value, 3); // 3 stacks max
        for (int t = 0; t < 200; t++) w.Step(Idle);
        Assert.Equal(0f, w.PlayerStat(0, armor).Value, 3);

        w.DamagePlayer(0, 5f);
        w.Step(Idle);
        Assert.Equal(3f, w.PlayerStat(0, armor).Value, 3);
        Assert.True(w.RemoveMutation(0, "mutation/reactive-plating"));
        Assert.Equal(0f, w.PlayerStat(0, armor).Value, 3); // ends at once
    }

    [Fact]
    public void SpringTendons_DashShockwave_HitsNearbyEnemies()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/spring-tendons");
        (float x, float y) = w.Position(0);
        int near = w.SpawnEnemy("enemy/brute", x + 1.5f, y), far = w.SpawnEnemy("enemy/brute", x + 9f, y);
        float nearHp = w.Enemies.ToArray().First(e => e.Id == near).Hp, farHp = w.Enemies.ToArray().First(e => e.Id == far).Hp;
        var dash = new PlayerCommand[SimConstants.MaxPlayers];
        dash[0] = new PlayerCommand(0f, -1f, 0f, 0f, (uint)Input.CommandButtons.Dash); // dash away, so the gun doesn't explain the damage
        w.Step(dash);
        w.Step(Idle);
        Assert.True(w.Enemies.ToArray().First(e => e.Id == near).Hp < nearHp);
        Assert.Equal(farHp, w.Enemies.ToArray().First(e => e.Id == far).Hp);
    }

    /// <summary>A run at a mutation pick whose implant card is for the legs slot P1 already fills.</summary>
    private static RunSession AtLegsConflict()
    {
        for (ulong seed = 1; seed < 200; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Run = "run/test-3", Seed = seed });
            s.Console("give mutation spring-tendons");
            s.Console("level");
            s.Console("level");
            s.Console("wave win");
            s.Act(new BreakCommand(0, "action/pick", Index: 0)); // the stat pick
            PickOffer? o = s.World.CurrentOffer(0);
            if (o != null && o.Cards.Any(c => c.Id == "mutation/spring-tendons")) return s;
        }
        throw new Xunit.Sdk.XunitException("no seed offered Spring Tendons");
    }

    [Fact]
    public void PickingAnImplantForAFullSlot_NeedsTheConfirm()
    {
        RunSession s = AtLegsConflict();
        int i = s.World.CurrentOffer(0)!.Cards.ToList().FindIndex(c => c.Id == "mutation/spring-tendons");
        ActionResult r = s.Act(new BreakCommand(0, "action/pick", Index: i));
        Assert.False(r.Ok);
        Assert.Contains("needs confirm", r.Reason);
        Assert.True(s.Act(new BreakCommand(0, "action/pick", "replace", i)).Ok);
        Assert.Single(s.World.Mutations(0), "mutation/spring-tendons");
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 60; t++) s.Step(Idle);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }

    [Fact]
    public void MutationOffers_IncludeAnImplant()
    {
        int implants = 0;
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Run = "run/test-3", Seed = seed });
            s.Console("level");
            s.Console("level");
            s.Console("wave win");
            s.Act(new BreakCommand(0, "action/pick", Index: 0));
            implants += s.World.CurrentOffer(0)!.Cards.Count(c => TestContent.Base.Mutation(c.Id).Kind == MutationKind.Implant);
        }
        Assert.Equal(10, implants); // 2 serums + 1 implant each time
    }
}
