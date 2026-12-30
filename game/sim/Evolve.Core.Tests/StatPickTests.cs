using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 4: odd-level stat offers, picking, and rerolls at a rising price (economy-m2.md §5, §8).</summary>
public class StatPickTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A base-content run at the first break, with P1 one level up (a stat pick waiting).</summary>
    private static RunSession AtBreak(ulong seed = 1, string? character = null)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3", Seed = seed,
            PlayerCharacters = character != null ? [character] : [],
        });
        s.Console("level");
        s.Console("wave win");
        Assert.True(s.World.InBreak);
        return s;
    }

    [Fact]
    public void OddLevel_OffersThreeDistinctStatCards()
    {
        RunSession s = AtBreak();
        PickOffer offer = s.World.CurrentOffer(0)!;
        Assert.Equal(PickKind.Stat, offer.Kind);
        Assert.Equal(1, offer.Level);
        Assert.Equal(3, offer.Cards.Count);
        Assert.Equal(3, offer.Cards.Select(c => c.Id).Distinct().Count());
        Assert.All(offer.Cards, c => Assert.True(c.Tier is 1 or 2)); // level 1: tiers I/II only
    }

    [Fact]
    public void Picking_AppliesTheStat_AndClearsThePick()
    {
        RunSession s = AtBreak();
        PickCard card = s.World.CurrentOffer(0)!.Cards[0];
        StatDef stat = TestContent.Base.Stats.Get(card.Id);
        float before = s.World.PlayerStat(0, stat).Value;
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
        Assert.True(s.World.PlayerStat(0, stat).Value > before);
        Assert.Null(s.World.CurrentOffer(0));
        Assert.Empty(s.World.PendingPicks(0));
        Assert.False(s.Act(new BreakCommand(0, "action/pick", Index: 0)).Ok);
    }

    [Fact]
    public void Reroll_CostsMoreEachTime_AndFailsWithoutCurrency()
    {
        RunSession s = AtBreak();
        int first = s.World.RerollCost(0, PickKind.Stat);
        Assert.False(s.Act(new BreakCommand(0, "action/reroll-pick")).Ok); // no currency yet
        s.Console("give currency 100");
        Assert.True(s.Act(new BreakCommand(0, "action/reroll-pick")).Ok);
        Assert.Equal(100 - first, s.World.Currency(0));
        Assert.True(s.World.RerollCost(0, PickKind.Stat) >= first);
        Assert.True(s.Act(new BreakCommand(0, "action/reroll-pick")).Ok);
        Assert.True(s.World.RerollCost(0, PickKind.Stat) > first); // ×(1 + 0.5k), rounded: 2, 2, 3 … at wave 1
        Assert.NotNull(s.World.CurrentOffer(0));
    }

    [Fact]
    public void RerollCost_FollowsTheFormula()
    {
        RunSession s = AtBreak();
        RerollRulesDef r = TestContent.Base.Progression.Rerolls;
        Assert.Equal(1, s.World.PriceWave);
        Assert.Equal(Math.Max(r.Min, (int)MathF.Round(r.StatPickFactor * r.Base)), s.World.RerollCost(0, PickKind.Stat));
        Assert.Equal(Math.Max(r.Min, (int)MathF.Round(r.MutationPickFactor * r.Base)), s.World.RerollCost(0, PickKind.Mutation));
    }

    [Fact]
    public void Offers_AreDeterministicPerSeed()
    {
        string Cards(RunSession s) => string.Join(",", s.World.CurrentOffer(0)!.Cards.Select(c => $"{c.Id}:{c.Tier}"));
        Assert.Equal(Cards(AtBreak(5)), Cards(AtBreak(5)));
        var differ = Enumerable.Range(1, 8).Select(seed => Cards(AtBreak((ulong)seed))).Distinct().Count();
        Assert.True(differ > 1);
    }

    [Fact]
    public void UnfinishedPick_CarriesOver_ToTheNextBreak()
    {
        RunSession s = AtBreak();
        PickOffer offer = s.World.CurrentOffer(0)!;
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        Assert.False(s.World.InBreak);
        Assert.Single(s.World.PendingPicks(0));
        s.Console("wave win");
        Assert.Equal(offer.Level, s.World.CurrentOffer(0)!.Level); // same level, freshly rolled
    }

    [Fact]
    public void Lean_FavoursTheCharactersCards()
    {
        int hits = 0, baseline = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            hits += AtBreak(seed, "character/bulwark").World.CurrentOffer(0)!.Cards.Count(c => c.Id is "stat/max-hp" or "stat/armor" or "stat/threat");
            baseline += AtBreak(seed).World.CurrentOffer(0)!.Cards.Count(c => c.Id is "stat/max-hp" or "stat/armor" or "stat/threat");
        }
        Assert.True(hits > baseline, $"bulwark {hits} vs none {baseline}");
    }

    [Fact]
    public void PicksAndRerolls_Replay()
    {
        RunSession s = AtBreak();
        s.Console("give currency 50");
        Assert.True(s.Act(new BreakCommand(0, "action/reroll-pick")).Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/pick", Index: 2)).Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 120; t++) s.Step(Idle);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }
}

/// <summary>M2 Issue 14: offer previews equal the real stats after taking the offer.</summary>
public class StatPreviewTests
{
    [Fact]
    public void Preview_MatchesTheRealStats_ForStatAndMutationCards()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3", Seed = seed });
            s.Console("give mutation adrenal-serum"); // one Myo held, so a second Myo card turns the 2-set on
            s.Console("level");
            s.Console("level");
            s.Console("wave win");
            for (int pick = 0; pick < 2; pick++)
            {
                int card = (int)(seed % 3);
                (List<Content.ModifierDef> added, List<Content.ModifierDef> removed) = s.World.OfferModifiers(0, card);
                var preview = s.World.PreviewStats(0, added, removed);
                PickOffer offer = s.World.CurrentOffer(0)!;
                string? target = offer.Kind == PickKind.Mutation && s.World.ReplacedBy(0, offer.Cards[card].Id) != null ? "replace" : null;
                Assert.True(s.Act(new BreakCommand(0, "action/pick", target, card)).Ok);
                foreach (StatChange c in preview)
                    Assert.True(MathF.Abs(c.After - s.World.PlayerStat(0, c.Stat).Value) < 1e-4f, $"seed {seed} pick {pick} card {offer.Cards[card].Id} stat {c.Stat.Id} preview {c.After} real {s.World.PlayerStat(0, c.Stat).Value}");
            }
        }
    }

    [Fact]
    public void Preview_ShowsADamageBonus_ThoughTheStatStartsAtZero()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Wave = "wave/cellblock-survive" });
        StatChange damage = w.PreviewStats(0, TestContent.Base.Item("item/cracked-ampoule").Modifiers).Single(c => c.Stat.Role == StatRole.Damage);
        Assert.Equal((0f, 0.2f), (damage.Before, MathF.Round(damage.After, 4)));
    }
}
