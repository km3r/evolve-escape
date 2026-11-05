using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 8: per-player shop stock, buy, sell, reroll and lock (economy-m2.md §2–3).</summary>
public class ShopTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static ShopRulesDef Rules => TestContent.Base.Shop;

    private static RunSession AtBreak(int currency = 500, ulong seed = 1, string? character = null)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, Run = "run/test-3", Seed = seed,
            PlayerCharacters = character != null ? [character] : [],
            PlayerWeapons = character == null ? ["weapon/security-smg"] : [],
        });
        s.Console($"give currency {currency}");
        s.Console("wave win");
        Assert.True(s.World.InBreak);
        return s;
    }

    private static int FirstWeaponOffer(World w)
    {
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(0);
        for (int i = 0; i < offers.Length; i++)
            if (offers[i] is ShopOffer { Kind: ShopOfferKind.Weapon }) return i;
        return -1;
    }

    [Fact]
    public void Break_StocksTheShop_WithTierOneWeaponsInWaveOne()
    {
        World w = AtBreak().World;
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(0);
        Assert.Equal(Rules.OffersPerBreak, offers.Length);
        foreach (ShopOffer? o in offers)
        {
            Assert.NotNull(o);
            if (o!.Value.Kind == ShopOfferKind.Weapon)
            {
                Assert.Equal(1, o.Value.Tier);
                Assert.Equal((int)Rules.WeaponPrice[0], o.Value.Price); // wave 1: no inflation
            }
        }
    }

    [Fact]
    public void Buy_PaysAndAddsTheWeapon_ThenTheCardIsSold()
    {
        RunSession s = AtBreak(seed: 3);
        int i = FirstWeaponOffer(s.World);
        Assert.True(i >= 0);
        ShopOffer o = s.World.ShopOffers(0)[i]!.Value;
        Assert.True(s.Act(new BreakCommand(0, "action/buy", Index: i)).Ok);
        Assert.Equal(500 - o.Price, s.World.Currency(0));
        Assert.Equal(2, s.World.WeaponCount(0));
        Assert.Equal(o.Id, s.World.WeaponId(0, 1));
        Assert.Null(s.World.ShopOffers(0)[i]);
        Assert.False(s.Act(new BreakCommand(0, "action/buy", Index: i)).Ok);
    }

    [Fact]
    public void Buy_FailsWithAReason_WhenBrokeOrFull()
    {
        RunSession s = AtBreak(currency: 0, seed: 3);
        int i = FirstWeaponOffer(s.World);
        ActionResult broke = s.Act(new BreakCommand(0, "action/buy", Index: i));
        Assert.False(broke.Ok);
        Assert.Contains("afford", broke.Reason);

        RunSession full = AtBreak(seed: 3);
        for (int k = 0; k < 3; k++) full.Console("give weapon railgun");
        ActionResult r = full.Act(new BreakCommand(0, "action/buy", Index: FirstWeaponOffer(full.World)));
        Assert.False(r.Ok);
        Assert.Contains("no free weapon slot", r.Reason);
    }

    [Fact]
    public void Sell_PaysAShareOfThePrice_ButNeverTheLastWeapon()
    {
        RunSession s = AtBreak();
        Assert.False(s.Act(new BreakCommand(0, "action/sell", Index: 0)).Ok); // only one weapon
        s.Console("give weapon railgun");
        int value = s.World.SellValue(0, 1);
        Assert.Equal((int)MathF.Round(Rules.SellFraction * Rules.WeaponPrice[0]), value);
        Assert.True(s.Act(new BreakCommand(0, "action/sell", Index: 1)).Ok);
        Assert.Equal(500 + value, s.World.Currency(0));
        Assert.Equal(1, s.World.WeaponCount(0));
    }

    [Fact]
    public void Lock_SurvivesRerolls_AndTheNextBreak()
    {
        RunSession s = AtBreak();
        ShopOffer locked = s.World.ShopOffers(0)[2]!.Value;
        Assert.True(s.Act(new BreakCommand(0, "action/lock", Index: 2)).Ok);
        int first = s.World.ShopRerollCost(0);
        Assert.True(s.Act(new BreakCommand(0, "action/reroll-shop")).Ok);
        Assert.True(s.World.ShopRerollCost(0) > first);
        Assert.Equal(locked with { Locked = true }, s.World.ShopOffers(0)[2]!.Value);

        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        s.Console("wave win");
        Assert.Equal(locked with { Locked = true }, s.World.ShopOffers(0)[2]!.Value); // same card, same price
        RerollRulesDef r = TestContent.Base.Progression.Rerolls;
        int fresh = Math.Max(r.Min, (int)MathF.Round(r.ShopFactor * (r.Base + r.PerWave * (s.World.PriceWave - 1))));
        Assert.Equal(fresh, s.World.ShopRerollCost(0)); // the counter reset (the base grew with the wave)
    }

    [Fact]
    public void BannedFamilies_AreNotStocked()
    {
        CharacterDef? banned = TestContent.Base.CharacterList.FirstOrDefault(c => c.CannotUse.Length > 0);
        if (banned == null) return; // no slice character bans a family yet
        for (ulong seed = 1; seed <= 20; seed++)
        {
            World w = AtBreak(seed: seed, character: banned.Id).World;
            foreach (ShopOffer? o in w.ShopOffers(0))
                if (o is ShopOffer { Kind: ShopOfferKind.Weapon } so) Assert.Null(w.WhyCannotHold(0, so.Id));
        }
    }

    [Fact]
    public void Stock_IsAboutAThirdItems_WithNoDuplicateCards()
    {
        int items = 0, total = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            World w = AtBreak(seed: seed).World;
            var ids = new List<string>();
            foreach (ShopOffer? o in w.ShopOffers(0))
            {
                total++;
                if (o!.Value.Kind == ShopOfferKind.Item) items++;
                ids.Add(o.Value.Id + o.Value.Tier);
            }
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
        Assert.InRange(items / (float)total, Rules.ItemChance - 0.12f, Rules.ItemChance + 0.12f);
    }

    [Fact]
    public void ShopActions_Replay()
    {
        RunSession s = AtBreak(seed: 4);
        Assert.True(s.Act(new BreakCommand(0, "action/lock", Index: 0)).Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/reroll-shop")).Ok);
        int i = FirstWeaponOffer(s.World);
        if (i >= 0) Assert.True(s.Act(new BreakCommand(0, "action/buy", Index: i)).Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 120; t++) s.Step(Idle);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }
}

/// <summary>M1 playtest C10 (user direction): early shops always stock a weapon.</summary>
public class EarlyShopTests
{
    [Fact]
    public void EarlyShops_AlwaysOfferAWeapon()
    {
        for (ulong seed = 1; seed <= 80; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3", Seed = seed });
            s.Console("wave win");
            bool weapon = false;
            foreach (ShopOffer? o in s.World.ShopOffers(0)) weapon |= o is ShopOffer { Kind: ShopOfferKind.Weapon };
            Assert.True(weapon, $"seed {seed}: no weapon in the first shop");
        }
    }
}
