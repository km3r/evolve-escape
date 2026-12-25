using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Luck (BUG-0015): better stat cards, shop weapons, items and heal drops for the player who has it.</summary>
public class LuckTests
{
    [Fact]
    public void Luck_moves_odds_up_from_the_lowest_tier()
    {
        Assert.Equal([60_000, 30_000, 10_000], World.LuckyOdds([80, 15, 5], 0.2f)); // split by their own weights
        Assert.Equal([0, 100_000, 0], World.LuckyOdds([80, 20, 0], 5f)); // can't move more than there is, and tier III stays shut
        Assert.Equal([0, 0, 40_000, 60_000], World.LuckyOdds([0, 0, 60, 40], 0.2f)); // the lowest tier the wave rolls, not tier 1
        Assert.Equal([90_000, 10_000, 0], World.LuckyOdds([80, 20, 0], -0.1f)); // bad luck
        Assert.Equal([100_000, 0, 0], World.LuckyOdds([80, 20, 0], -5f));
    }

    [Fact]
    public void Without_luck_or_a_choice_the_odds_are_the_same_array()
    {
        int[] odds = [80, 20, 0], one = [100, 0, 0, 0];
        Assert.Same(odds, World.LuckyOdds(odds, 0f));
        Assert.Same(one, World.LuckyOdds(one, 0.3f)); // early shops: only tier 1, and Luck never adds a tier they can't pay for
    }

    private static ContentSet With(int luck)
    {
        LoadResult r = ContentLoader.Load(TestContent.ContentRoot, patches: luck == 0 ? [] :
            [new ContentPatch { Files = "registries/stats.json", Path = "stats.[id=stat/luck].default", Op = "set", Value = luck }]);
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static World Break(ContentSet c, ulong seed) => BreakAt(c, seed, 1);

    [Fact]
    public void Rarer_items_are_likelier_with_luck()
    {
        World w = Break(With(20), 1);
        float step = w.Content.Shop.Luck!.RarityPerPoint;
        Assert.Equal(20f, w.Luck(0));
        Assert.Equal(1f, w.RarityLuck(0, w.Content.Item("item/riot-vest")), 3);
        Assert.Equal(1f + 20 * step, w.RarityLuck(0, w.Content.Item("item/scar-tissue")), 3);
        Assert.Equal(1f + 40 * step, w.RarityLuck(0, w.Content.Item("item/blood-pump")), 3);
        Assert.Equal(1f, Break(With(0), 1).RarityLuck(0, w.Content.Item("item/blood-pump")), 3);
    }

    /// <summary>The break after a wave, one level up.</summary>
    private static World BreakAt(ContentSet c, ulong seed, int wave)
    {
        var s = new RunSession(c, new WorldSetup { PlayerCount = 1, Seed = seed, Run = "run/biome-1", PlayerCharacters = ["character/baseline"] });
        if (wave > 1) Assert.True(s.Console($"run goto {wave}").Ok);
        Assert.True(s.Console("level").Ok);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.World.InBreak);
        return s.World;
    }

    private static IEnumerable<int> FirstStatCards(ContentSet c, ulong seed)
    {
        var s = new RunSession(c, new WorldSetup { PlayerCount = 1, Seed = seed, Run = "run/test-3", PlayerWeapons = ["weapon/security-smg"] }); // no starting mutation pick
        Assert.True(s.Console("level").Ok);
        Assert.True(s.Console("wave win").Ok);
        PickOffer o = s.World.CurrentOffer(0)!;
        Assert.Equal(PickKind.Stat, o.Kind);
        return o.Cards.Select(x => x.Tier);
    }

    [Fact]
    public void Luck_shows_up_in_real_cards()
    {
        ContentSet plain = With(0), lucky = With(20);
        (double Weapon, double Stat) Tiers(ContentSet c)
        {
            List<int> weapons = [], stats = [];
            for (ulong seed = 1; seed <= 40; seed++)
            {
                foreach (ShopOffer? x in BreakAt(c, seed, 5).ShopOffers(0).ToArray()) // wave 5: tier 2 weapons are on sale
                    if (x is { Kind: ShopOfferKind.Weapon } g) weapons.Add(g.Tier);
                stats.AddRange(FirstStatCards(c, seed)); // level 1
            }
            Assert.NotEmpty(weapons);
            Assert.NotEmpty(stats);
            return (weapons.Average(), stats.Average());
        }
        var a = Tiers(plain);
        var b = Tiers(lucky);
        Assert.True(b.Weapon > a.Weapon + 0.1, $"weapon tiers {a.Weapon:0.00} -> {b.Weapon:0.00}");
        Assert.True(b.Stat > a.Stat + 0.1, $"stat card tiers {a.Stat:0.00} -> {b.Stat:0.00}");
    }

    [Fact]
    public void Kills_drop_heals_more_often_with_luck()
    {
        World plain = Break(With(0), 1), lucky = Break(With(20), 1);
        HealPickupRulesDef r = plain.HealRules!;
        Assert.Equal(plain.HealDropChance(r, false, 0) * (1f + 20 * r.LuckPerPoint), lucky.HealDropChance(r, false, 0), 4);
    }
}
