using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// Q-140 (a), playtest F3 (balance 2026-11-16-shop-odds.md R5 + pity): shop affinity toward on-build weapons, one
/// exploration card per break, shop and mutation pity; and the F14 pairing marks (ui-ux §21.4).
/// </summary>
public class ShopOddsTests
{
    private static RunSession AtBreak(ulong seed = 1, params string[] loadout)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, Run = "run/test-3", Seed = seed,
            PlayerLoadouts = [loadout.Length > 0 ? loadout : ["weapon/security-smg"]],
        });
        s.Console("give currency 100000");
        s.Console("wave win");
        Assert.True(s.World.InBreak);
        return s;
    }

    [Fact]
    public void ShippedRules_UseTheDecidedShape()
    {
        ShopRulesDef r = TestContent.Base.Shop;
        Assert.NotNull(r.Affinity);
        Assert.NotNull(r.Explore);
        Assert.NotNull(r.Pity);
        Assert.All(r.Affinity!.Match, id => Assert.True(OfferAffinity.Matchers.ContainsKey(id), id));
        Assert.True(TestContent.Base.Progression.MutationOffers.PityOffers > 0);
    }

    [Fact]
    public void Multiplier_HitsTheTargetShare_AndClamps()
    {
        var a = new ShopAffinityDef { TargetShare = 0.33f, MinMultiplier = 1f, MaxMultiplier = 4f };
        float k = OfferAffinity.Multiplier(a, 2, 13);
        Assert.InRange(2 * k / (2 * k + 11), 0.32f, 0.34f);
        Assert.Equal(1f, OfferAffinity.Multiplier(a, 6, 13)); // already above the share: never pushed below ×1
        Assert.Equal(4f, OfferAffinity.Multiplier(a, 1, 40)); // big pool: clamped
        Assert.Equal(1f, OfferAffinity.Multiplier(a, 0, 13));
    }

    [Fact]
    public void Affinity_LiftsOnBuildCards_TowardTheTargetShare()
    {
        // SMG held: on-build = an SMG copy and its recipe partner (Attack Drone): 2 of the 13 shop weapons (15% uniform).
        int onBuild = 0, weapons = 0;
        for (ulong seed = 1; seed <= 150; seed++)
        {
            World w = AtBreak(seed).World;
            HashSet<string> ob = w.OnBuildWeapons(0);
            foreach (ShopOffer? o in w.ShopOffers(0))
                if (o is ShopOffer { Kind: ShopOfferKind.Weapon } so)
                {
                    weapons++;
                    if (ob.Contains(so.Id)) onBuild++;
                }
        }
        float share = onBuild / (float)weapons;
        Assert.InRange(share, 0.2f, 0.45f);
    }

    [Fact]
    public void EveryShop_ShowsAFamilyThePlayerDoesNotHold()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            World w = AtBreak(seed).World;
            bool fresh = false;
            foreach (ShopOffer? o in w.ShopOffers(0))
                if (o is ShopOffer { Kind: ShopOfferKind.Weapon } so && !TestContent.Base.Weapon(so.Id).Tags.Contains("family:firearm")) fresh = true;
            Assert.True(fresh, $"seed {seed}: no weapon card outside the held family");
        }
    }

    [Fact]
    public void MutationPity_NeverLetsThreeOffersInARowMissAnOpenStrain()
    {
        RunSession s = AtBreak(7);
        World w = s.World;
        s.Console("give mutation mutation/focus-serum"); // neural: 1 of the 2-set
        s.Console("give xp 5000");
        // Take stat picks until a mutation offer is up.
        for (int guard = 0; guard < 20 && w.CurrentOffer(0) is { Kind: not PickKind.Mutation }; guard++)
            Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        Assert.Equal(PickKind.Mutation, w.CurrentOffer(0)?.Kind);
        int dry = 0, worst = 0;
        for (int i = 0; i < 40; i++)
        {
            bool open = w.CurrentOffer(0)!.Cards.Any(c => TestContent.Base.Mutation(c.Id).Strain == "strain:neural");
            dry = open ? 0 : dry + 1;
            worst = Math.Max(worst, dry);
            Assert.True(s.Act(new BreakCommand(0, "action/reroll-pick")).Ok);
        }
        Assert.True(worst < TestContent.Base.Progression.MutationOffers.PityOffers, $"{worst} offers in a row without a neural card");
    }

    [Fact]
    public void Pairings_NameFusionTwinReactionAndBoosts()
    {
        RunSession s = AtBreak(3, "weapon/security-smg", "weapon/cryo-grenade");
        World w = s.World;
        s.Console("give item item/ricochet-rounds");
        w.StockWeaponForTest(0, 0, "weapon/attack-drone", 1); // the SMG's recipe partner
        w.StockWeaponForTest(0, 1, "weapon/security-smg", 1);  // a twin
        w.StockWeaponForTest(0, 2, "weapon/tesla-coil", 1);    // shock + the held cryo → Shatter

        Assert.Contains(w.ShopPairings(0, 0), p => p.Kind == PairingKind.Fuse && p.Name.Contains("SMG"));
        IReadOnlyList<Pairing> twin = w.ShopPairings(0, 1);
        Assert.Contains(twin, p => p.Kind == PairingKind.Twin);
        Assert.Contains(twin, p => p.Kind == PairingKind.BoostedBy && p.Icon == "item"); // Ricochet Rounds: projectile weapons
        Assert.Contains(w.ShopPairings(0, 2), p => p.Kind == PairingKind.Reaction && p.Icon == "reaction/shatter" && p.Detail == "Cryo Grenade");
    }

    [Fact]
    public void Fits_CountsMatchingWeapons_AndWarnsWhenNoneMatch()
    {
        MutationDef focus = TestContent.Base.Mutation("mutation/focus-serum"); // aimed weapons only
        World auto = AtBreak(1, "weapon/security-smg").World;
        Pairing none = Assert.Single(auto.Fits(0, focus.Modifiers, focus.Effects, null));
        Assert.Equal(PairingKind.FitsNone, none.Kind);
        Assert.Contains("aimed", none.Name);

        World mixed = AtBreak(1, "weapon/security-smg", "weapon/cryo-grenade").World;
        Pairing fits = Assert.Single(mixed.Fits(0, focus.Modifiers, focus.Effects, null));
        Assert.Equal((PairingKind.Fits, 1, 2), (fits.Kind, fits.Count, fits.Of));

        // An unfiltered card fits everything: no mark.
        Assert.Empty(mixed.Fits(0, [new ModifierDef { Stat = "stat/max-hp", Op = ModifierOp.Flat, Value = 5 }], [], null));
    }
}
