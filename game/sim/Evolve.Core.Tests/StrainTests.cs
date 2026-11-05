using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 7: strain counts and set bonuses at 2 and 3 (progression.md §3.5).</summary>
public class StrainTests
{
    private static World Solo() => new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"] });

    [Fact]
    public void MyoTwoSet_TurnsOnAtTwo_AndOffWhenAnImplantGoes()
    {
        World w = Solo();
        StatDef armor = TestContent.Base.Stats.Get("stat/armor");
        w.GiveMutation(0, "mutation/adrenal-serum");
        Assert.Equal(1, w.StrainCount(0, "strain:myo"));
        Assert.Empty(w.ActiveSetBonuses(0));
        Assert.Equal(0f, w.PlayerStat(0, armor).Value, 3);

        w.GiveMutation(0, "mutation/spring-tendons");
        Assert.Contains("strain/myo#2", w.ActiveSetBonuses(0));
        Assert.Equal(4f, w.PlayerStat(0, armor).Value, 3);
        Assert.Contains(w.SetBonusesLostBy(0, "mutation/spring-tendons"), l => l.StartsWith("Myo 2"));

        Assert.True(w.RemoveMutation(0, "mutation/spring-tendons"));
        Assert.DoesNotContain("strain/myo#2", w.ActiveSetBonuses(0));
        Assert.Equal(0f, w.PlayerStat(0, armor).Value, 3);
    }

    [Fact]
    public void ThreeSet_AddsToTheTwoSet()
    {
        World w = Solo();
        for (int i = 0; i < 3; i++) w.GiveMutation(0, "mutation/hypothermic-serum");
        Assert.Equal(new[] { "strain/cryo#2", "strain/cryo#3" }, w.ActiveSetBonuses(0));
        StatDef freeze = TestContent.Base.Stats.Get("stat/freeze-duration");
        Assert.Equal(0.30f, w.PlayerStat(0, freeze).Value, 3);
    }

    [Fact]
    public void EveryStrainTag_HasAStrain_WithTwoAndThreeSets()
    {
        var used = TestContent.Base.MutationList.Select(m => m.Strain).Distinct();
        foreach (string tag in used)
        {
            StrainDef? s = TestContent.Base.StrainForTag(tag);
            Assert.NotNull(s);
            Assert.Equal(new[] { 2, 3 }, s!.Sets.Select(x => x.Count).OrderBy(c => c));
        }
    }
}
