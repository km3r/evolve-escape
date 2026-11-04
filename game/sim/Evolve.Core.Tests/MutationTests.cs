using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 5: mutation offers on even levels, serums, and ranked element fills (progression.md §3, economy-m2.md §6).</summary>
public class MutationTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A run at the first break with P1's stat pick taken, so the level-2 mutation pick is on offer.</summary>
    private static RunSession AtMutationPick(ulong seed = 1, string? character = null, string[]? loadout = null)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, Run = "run/test-3", Seed = seed,
            PlayerCharacters = character != null ? [character] : [],
            PlayerLoadouts = loadout != null ? [loadout] : [],
            PlayerWeapons = loadout == null && character == null ? ["weapon/security-smg"] : [],
        });
        s.Console("level");
        s.Console("level");
        s.Console("wave win");
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok); // the level-1 stat pick
        Assert.Equal(PickKind.Mutation, s.World.CurrentOffer(0)!.Kind);
        return s;
    }

    [Fact]
    public void EvenLevel_OffersThreeDistinctMutations()
    {
        PickOffer offer = AtMutationPick().World.CurrentOffer(0)!;
        Assert.Equal(2, offer.Level);
        Assert.Equal(3, offer.Cards.Count);
        Assert.Equal(3, offer.Cards.Select(c => c.Id).Distinct().Count());
        Assert.All(offer.Cards, c => Assert.True(TestContent.Base.HasMutation(c.Id)));
    }

    [Fact]
    public void Serum_AppliesItsModifiers_AndStacks()
    {
        World w = new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        StatDef move = TestContent.Base.Stats.Get("stat/move-speed");
        float before = w.PlayerStat(0, move).Value;
        w.GiveMutation(0, "mutation/adrenal-serum");
        float once = w.PlayerStat(0, move).Value;
        w.GiveMutation(0, "mutation/adrenal-serum");
        Assert.True(once > before);
        Assert.True(w.PlayerStat(0, move).Value > once);
        Assert.Equal(2, w.Mutations(0).Count);
    }

    [Fact]
    public void Picking_AMutationCard_GivesIt()
    {
        RunSession s = AtMutationPick();
        string id = s.World.CurrentOffer(0)!.Cards[1].Id;
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 1)).Ok);
        Assert.Contains(id, s.World.Mutations(0));
        Assert.Empty(s.World.PendingPicks(0));
    }

    [Fact]
    public void Fill_ColoursOnlyElementlessMatchingWeapons_FirstFillWins()
    {
        World w = new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/security-smg", "weapon/bone-saw", "weapon/railgun"]] });
        int smg = TestContent.Base.WeaponIndex("weapon/security-smg"), saw = TestContent.Base.WeaponIndex("weapon/bone-saw"), rail = TestContent.Base.WeaponIndex("weapon/railgun");
        w.GiveMutation(0, "mutation/galvanic-serum"); // melee + tech → Shock: the saw
        w.GiveMutation(0, "mutation/coolant-serum");  // auto → Cryo: the SMG (and the saw, but Shock came first)
        Assert.Equal("element/shock", w.WeaponElement(0, saw)?.Id);
        Assert.Equal("element/cryo", w.WeaponElement(0, smg)?.Id);
        Assert.Null(w.WeaponElement(0, rail)); // aimed firearm: neither filter matches
    }

    [Fact]
    public void DeadOffers_AreNotRolled()
    {
        // Cryo Failure's rank-1 fill covers every element-less weapon, so Coolant and Galvanic would do nothing.
        for (ulong seed = 1; seed <= 30; seed++)
            Assert.DoesNotContain(AtMutationPick(seed, "character/cryo-failure").World.CurrentOffer(0)!.Cards,
                c => c.Id is "mutation/coolant-serum" or "mutation/galvanic-serum");
    }

    [Fact]
    public void Lean_FavoursTheCharactersStrains()
    {
        int myo = 0, none = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            myo += AtMutationPick(seed, "character/bulwark").World.CurrentOffer(0)!.Cards.Count(c => TestContent.Base.Mutation(c.Id).Strain == "strain:myo");
            none += AtMutationPick(seed).World.CurrentOffer(0)!.Cards.Count(c => TestContent.Base.Mutation(c.Id).Strain == "strain:myo");
        }
        Assert.True(myo > none, $"bulwark {myo} vs none {none}");
    }

    [Fact]
    public void MutationPicks_Replay_AndConsoleGives()
    {
        RunSession s = AtMutationPick();
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        Assert.True(s.Console("give mutation reflex-serum").Ok);
        Assert.False(s.Console("give mutation nope").Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 120; t++) s.Step(Idle);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }

    [Fact]
    public void Mutation_Validation()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["mutations/bad.json"] = "{\"id\":\"mutation/bad\",\"display\":\"Bad\",\"kind\":\"implant\",\"strain\":\"family:melee\",\"fill\":{\"element\":\"element:nope\"},\"exclusive\":\"character/nobody\"}",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        string report = r.Report.ToString();
        Assert.Contains("not a strain tag", report);
        Assert.Contains("needs a slot", report);
        Assert.Contains("not an element tag", report);
        Assert.Contains("unknown character", report);
    }
}
