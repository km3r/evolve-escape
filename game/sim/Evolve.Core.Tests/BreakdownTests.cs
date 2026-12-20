using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Build legibility round 3: the read-only queries behind BUILD › Breakdown (stat sources, fill sources).</summary>
public class BreakdownTests
{
    private static RunSession Session() => new(TestContent.Base, new WorldSetup
    {
        PlayerCount = 1, Run = "run/test-3", Seed = 3,
        PlayerWeapons = ["weapon/security-smg"],
    });

    private static int WeaponIndex(string id) => TestContent.Base.WeaponIndex(id);

    [Fact]
    public void StatPick_IsListed_WithItsLevel()
    {
        RunSession s = Session();
        s.Console("level");
        s.Console("wave win");
        PickOffer offer = s.World.CurrentOffer(0)!;
        Assert.Equal(PickKind.Stat, offer.Kind);
        string stat = offer.Cards[0].Id;
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);

        Assert.Single(s.World.StatPicks(0));
        StatSource src = Assert.Single(s.World.StatSources(0, stat), x => x.Kind == StatSourceKind.StatPick);
        Assert.Equal($"Stat pick · Lv {offer.Level}", src.Display);
        Assert.Equal(offer.Cards[0].Value, src.Modifier.Value);
    }

    [Fact]
    public void Mutation_Item_AndSetBonus_AreListed_RepeatsFolded()
    {
        RunSession s = Session();
        s.Console("give mutation adrenal-serum");
        s.Console("give mutation adrenal-serum");
        s.Console("give item riot-vest");
        s.Console("give item riot-vest");
        s.Console("give mutation reactive-plating"); // Myo 3 with the two serums: the 2-set (+4 armor) is on
        World w = s.World;

        StatSource serum = Assert.Single(w.StatSources(0, "stat/attack-speed"), x => x.Kind == StatSourceKind.Mutation);
        Assert.Equal("mutation/adrenal-serum", serum.Id);
        Assert.Equal(2, serum.Count);

        var armor = w.StatSources(0, "stat/armor");
        Assert.Equal(2, Assert.Single(armor, x => x.Kind == StatSourceKind.Item).Count);
        Assert.Contains(armor, x => x.Kind == StatSourceKind.SetBonus && x.Id == "strain/myo#2");
    }

    [Fact]
    public void FillSource_NamesTheMutation_NativeElementHasNone()
    {
        RunSession s = Session();
        s.Console("give mutation coolant-serum");
        World w = s.World;
        Assert.Equal("mutation/coolant-serum", w.FillSourceOf(0, WeaponIndex("weapon/security-smg")));
        Assert.Null(w.FillSourceOf(0, WeaponIndex("weapon/tesla-coil"))); // its own Shock
        Assert.Null(w.FillSourceOf(0, WeaponIndex("weapon/railgun"))); // aimed: Coolant fills auto weapons only
    }

    [Fact]
    public void BareStat_LeavesOutWeaponFilteredModifiers()
    {
        RunSession s = Session();
        s.Console("give mutation ionized-serum"); // Shock weapons +15% damage (a weapon-filtered modifier)
        World w = s.World;
        StatDef dmg = w.Content.Stats.Get("stat/damage");
        Assert.Equal(dmg.Default, w.PlayerStatBare(0, dmg).Value, 3);
    }
}
