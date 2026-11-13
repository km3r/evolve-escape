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

    [Theory] // Q-109 / Q-111 (a): points T1 1 · T2 2 · T3 4 · T4 8; E1/E2/E3 at 4/8/16; no refund
    [InlineData(2, 2, 1, 4)]
    [InlineData(3, 2, 1, 6)]
    [InlineData(3, 3, 2, 8)]
    [InlineData(4, 2, 2, 10)]
    [InlineData(4, 4, 3, 16)]
    public void TheParentsTiers_SetTheEvolvedLevel(int railTier, int teslaTier, int level, int points)
    {
        RunSession s = AtBreak(railTier, teslaTier);
        int fee = s.World.FusionFee(0);
        Assert.True(s.Act(Fuse(1, 2)).Ok);
        WeaponSlot e = s.World.WeaponAt(0, 1);
        Assert.Equal(level, e.Tier);
        Assert.Equal(points, e.EvolvedPoints);
        Assert.Equal(500 - fee, s.World.Currency(0));
    }

    [Fact]
    public void FeedingAParentCopy_RaisesTheLevel_AndTheDamage()
    {
        RunSession s = AtBreak(2, 2);
        Assert.True(s.Act(Fuse(1, 2)).Ok); // E1, 4 points
        float e1 = s.World.TierDamage(0, 1);
        Assert.True(s.Console("give weapon railgun 1 3").Ok); // 4 more points
        Assert.True(s.Act(new BreakCommand(0, "action/combine", Index: 1)).Ok); // the Evolved weapon takes its parent
        Assert.Equal(2, s.World.WeaponAt(0, 1).Tier);
        Assert.Equal(8, s.World.WeaponAt(0, 1).EvolvedPoints);
        Assert.Equal(2, s.World.WeaponCount(0));
        Assert.True(s.World.TierDamage(0, 1) > e1);
        Assert.Contains(s.World.Events.ToArray(), ev => ev.Type == SimEventType.Fed);
    }

    [Fact]
    public void AShopCard_FusesIntoAHeldPartner_WithAFullLoadout()
    {
        RunSession s = AtBreak(2, 1);
        s.Console("give weapon security-smg");
        Assert.Equal(4, s.World.WeaponCount(0)); // full
        s.World.StockWeaponForTest(0, 0, "weapon/tesla-coil", 2);
        int price = s.World.ShopOffers(0)[0]!.Value.Price, fee = s.World.FusionFee(0);
        Assert.False(s.Act(new BreakCommand(0, "action/buy-fuse", "2", 0)).Ok); // the held Tesla Coil isn't a railgun partner of itself
        Assert.True(s.Act(new BreakCommand(0, "action/buy-fuse", "1", 0)).Ok); // railgun T2 + card Tesla Coil T2
        Assert.Equal("weapon/coilgun", s.World.Content.WeaponList[s.World.WeaponAt(0, 1).Weapon].Id);
        Assert.Equal(1, s.World.WeaponAt(0, 1).Tier);
        Assert.Equal(500 - price - fee, s.World.Currency(0));
        Assert.Null(s.World.ShopOffers(0)[0]);
    }

    [Fact]
    public void BuyingAParent_WithAFullLoadout_FeedsTheEvolvedWeapon()
    {
        RunSession s = AtBreak(2, 2);
        Assert.True(s.Act(Fuse(1, 2)).Ok); // [SMG, Coilgun E1]
        s.Console("give weapon security-smg");
        s.Console("give weapon flare-pistol");
        Assert.Equal(4, s.World.WeaponCount(0)); // full: [SMG, Coilgun, SMG, Flare]
        s.World.StockWeaponForTest(0, 0, "weapon/railgun", 2);
        Assert.True(s.Act(new BreakCommand(0, "action/buy", Index: 0)).Ok);
        Assert.Equal(6, s.World.WeaponAt(0, 1).EvolvedPoints);
    }

    [Fact]
    public void AnEvolvedWeapon_SellsByItsLevel()
    {
        RunSession s = AtBreak(4, 4);
        Assert.True(s.Act(Fuse(1, 2)).Ok); // E3
        Assert.Equal((int)System.MathF.Round(s.World.Content.Shop.SellFraction * s.World.WeaponPrice(4)), s.World.SellValue(0, 1));
    }

    [Fact]
    public void EvolvedWeapons_NeverFuseOrCombine_AndAreNotStocked()
    {
        RunSession s = AtBreak(2, 2);
        Assert.True(s.Act(Fuse(1, 2)).Ok);
        s.World.AddWeapon(0, "weapon/coilgun");
        Assert.Contains("parents", s.Act(new BreakCommand(0, "action/combine", Index: 1)).Reason); // Q-109: it takes parent copies only
        Assert.Contains("never", s.Act(Fuse(1, 0)).Reason);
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
