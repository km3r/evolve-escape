using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 11: recipes, the tier-2 gate, the fee and refund, and Evolved weapons that never fuse again.</summary>
public class FusionTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession AtBreak(int railTier, int teslaTier, int currency = 500)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3" });
        s.Console($"give currency {currency}");
        s.Console("wave win");
        Assert.True(s.Console($"give weapon railgun 1 {railTier}").Ok);
        Assert.True(s.Console($"give weapon tesla-coil 1 {teslaTier}").Ok);
        return s;
    }

    private static BreakCommand Fuse(int a, int b) => new(0, "action/fuse", b.ToString(System.Globalization.CultureInfo.InvariantCulture), a);

    [Fact]
    public void Fusing_TwoTierTwoParents_GivesTheEvolvedWeapon_AndFreesASlot()
    {
        RunSession s = AtBreak(2, 2);
        Assert.Equal("recipe/coilgun", s.World.RecipeFor(0, 1, 2)!.Id);
        int fee = s.World.FusionFee(0);
        Assert.True(s.Act(Fuse(1, 2)).Ok);
        Assert.Equal(2, s.World.WeaponCount(0));
        Assert.Equal("weapon/coilgun", s.World.WeaponId(0, 1));
        Assert.Equal(500 - fee, s.World.Currency(0));
    }

    [Fact]
    public void Fusion_Fails_BelowTierTwo_WithoutTheFee_OrForAnUnrelatedPair()
    {
        Assert.Contains("tier 2+", AtBreak(1, 2).Act(Fuse(1, 2)).Reason);
        Assert.Contains("afford", AtBreak(2, 2, currency: 0).Act(Fuse(1, 2)).Reason);
        Assert.Contains("don't fuse", AtBreak(2, 2).Act(Fuse(0, 1)).Reason); // SMG + Railgun
    }

    [Fact]
    public void HighTierParents_RefundPartOfTheirExtraTiers()
    {
        RunSession s = AtBreak(4, 2);
        int refund = s.World.FusionRefund(0, 1, 2), fee = s.World.FusionFee(0);
        Assert.True(refund > 0);
        Assert.True(s.Act(Fuse(1, 2)).Ok);
        Assert.Equal(500 - fee + refund, s.World.Currency(0));
    }

    [Fact]
    public void EvolvedWeapons_NeverFuseOrCombine_AndAreNotStocked()
    {
        RunSession s = AtBreak(2, 2);
        Assert.True(s.Act(Fuse(1, 2)).Ok);
        s.World.AddWeapon(0, "weapon/coilgun");
        Assert.Contains("never", s.Act(new BreakCommand(0, "action/combine", Index: 1)).Reason);
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var r = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3", Seed = seed });
            r.Console("wave win");
            foreach (ShopOffer? o in r.World.ShopOffers(0)) Assert.NotEqual("weapon/coilgun", o?.Id);
        }
    }

    [Fact]
    public void RecipeLint_CatchesBadGraphs()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/a.json"] = TempContent.Weapon("a"),
            ["weapons/b.json"] = TempContent.Weapon("b"),
            ["recipes/r1.json"] = "{\"id\":\"recipe/r1\",\"parents\":[\"weapon/a\",\"weapon/b\"],\"result\":\"weapon/a\"}",
            ["recipes/r2.json"] = "{\"id\":\"recipe/r2\",\"parents\":[\"weapon/b\",\"weapon/a\"],\"result\":\"weapon/missing\"}",
            ["recipes/r3.json"] = "{\"id\":\"recipe/r3\",\"parents\":[\"weapon/a\",\"weapon/a\"],\"result\":\"weapon/b\"}",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        string report = r.Report.ToString();
        Assert.Contains("must be tagged tier:evolved", report);
        Assert.Contains("unknown weapon 'weapon/missing'", report);
        Assert.Contains("already fuses", report);
        Assert.Contains("two different weapons", report);
    }

    [Fact]
    public void Fusion_Replays()
    {
        RunSession s = AtBreak(2, 2);
        Assert.True(s.Act(Fuse(1, 2)).Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 120; t++) s.Step(Idle);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }
}

/// <summary>M2 Issue 12: every recipe fuses, and its Evolved weapon fires and hits in play.</summary>
public class EvolvedWeaponTests
{
    public static TheoryData<string> Recipes()
    {
        var d = new TheoryData<string>();
        foreach (RecipeDef r in TestContent.Base.RecipeList) d.Add(r.Id);
        return d;
    }

    [Theory]
    [MemberData(nameof(Recipes))]
    public void Recipe_Fuses_AndTheEvolvedWeaponHits(string recipeId)
    {
        RecipeDef r = TestContent.Base.RecipeList.First(x => x.Id == recipeId);
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3" });
        s.Console("give currency 500");
        s.Console("wave win");
        Assert.True(s.Console($"give weapon {r.Parents[0]} 1 2").Ok);
        Assert.True(s.Console($"give weapon {r.Parents[1]} 1 2").Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/fuse", "2", 1)).Ok);
        Assert.Equal(r.Result, s.World.WeaponId(0, 1));
        s.Console("drop weapon 1"); // only the Evolved weapon fires
        s.Console("god on");
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        (float x, float y) = s.World.Position(0);
        s.Console(FormattableString.Invariant($"spawn brute 3 {x + 2.5f} {y}"));
        int result = TestContent.Base.WeaponIndex(r.Result), hits = 0;
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        aim[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0); // aim at them, for the aimed ones
        for (int t = 0; t < 300 && hits == 0; t++)
        {
            s.Step(aim);
            foreach (SimEvent e in s.World.Events)
                if (e.Type == SimEventType.Hit && e.Weapon == result) hits++;
        }
        Assert.True(hits > 0, $"{r.Result} never hit");
    }
}
