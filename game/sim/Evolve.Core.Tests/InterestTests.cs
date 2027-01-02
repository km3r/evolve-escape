using System.Collections.Concurrent;
using Evolve.Core.Balance;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>0.2 Issue 5: is it interesting? Shop choice, builds that win, pairs, play styles, duplicates.</summary>
public class InterestTests
{
    private const string Step = "difficulty/hard";

    private static StageValues Given(ContentSet c, Func<string, double> value) => new(Step, "early", 3,
        [.. c.ItemList.Where(i => i.Price > 0).Select(i => new PieceValue(i.Id, value(i.Id), 0.01, 100, 1))], [], 0.1);

    private static InterestResult Score(ContentSet c, StageValues v)
    {
        var run = new BotRunOptions { Players = 1, Run = c.Difficulty(Step)!.Run, Difficulty = Step, Available = UnlockRules.EverythingOn(c, Step), Profile = BotProfile.Skilled };
        RunIncome income = new([.. Enumerable.Repeat(120.0, c.RunSlotCount(run.Run!))], [.. Enumerable.Repeat(250.0, c.RunSlotCount(run.Run!))]);
        return Interest.Measure(c, v, v, Interest.Shops(c, Step, income, v, v, 60, 4), [], Step);
    }

    /// <summary>The issue's check: a pack with one dominant item, with its value measured like every other, scores clearly lower than the shipped game.</summary>
    [Fact]
    public void A_dominant_item_scores_lower()
    {
        ContentSet shipped = TestContent.Base, spoiled = BuildHuntTests.With(new
        {
            id = "item/planted-crown", display = "Planted crown", glyph = "item-patch", description = "Planted by a test.", @short = "planted", tags = Array.Empty<string>(), price = 10, rarity = 1,
            modifiers = new object[] { new { stat = "stat/damage", op = "increased", value = 2 }, new { stat = "stat/max-hp", op = "flat", value = 200 }, new { stat = "stat/armor", op = "flat", value = 20 } },
        });
        InterestResult Of(ContentSet c)
        {
            RunIncome income = RunIncome.Measure(c, new BotRunOptions { Seeds = 2, Players = 1, Run = "run/biome-1", Difficulty = Step, Available = UnlockRules.EverythingOn(c, Step), Profile = BotProfile.Skilled, Policies = ["sensible"], Jobs = 6, FirstSeed = 5 });
            // Six waves are enough here: income for the rest of the run is never read before them.
            income = new RunIncome([.. income.Currency, .. Enumerable.Repeat(200.0, 14)], [.. income.Xp, .. Enumerable.Repeat(400.0, 14)]);
            string[] some = [.. new[] { "riot-vest", "lead-apron", "black-budget", "adrenaline-patch", "field-drip", "hollow-needles", "pain-loop", "trigger-grip", "planted-crown" }.Select(x => "item/" + x)];
            return Score(c, new PieceLab(c, Step, "early", 3, 0.6, income, 30, 1, 6, some.Contains).Measure(30));
        }
        InterestResult good = Of(shipped), bad = Of(spoiled);
        Assert.True(bad.WorthWanting < 0.7 * good.WorthWanting, $"items worth wanting: {bad.WorthWanting:0.0} with the crown, {good.WorthWanting:0.0} without");
        Assert.True(bad.Score < good.Score - 0.05, $"score {bad.Score:0.00} with the crown, {good.Score:0.00} without");
    }

    [Fact]
    public void Choice_counts_shops_with_two_cards_close_in_value()
    {
        ContentSet c = TestContent.Base;
        InterestResult equal = Score(c, Given(c, id => 0.002 * c.Item(id).Price)), none = Score(c, Given(c, _ => 0));
        Assert.True(equal.Choice > none.Choice + 0.1, $"{equal.Choice} against {none.Choice} when no item is worth anything");
        Assert.InRange(equal.ChoiceByWave.Length, 18, 20); // the last shop is before the final boss
    }

    [Fact]
    public void Shops_are_the_same_whatever_the_jobs()
    {
        ContentSet c = TestContent.Base;
        StageValues v = Given(c, id => 0.002 * c.Item(id).Price);
        RunIncome income = new([.. Enumerable.Repeat(120.0, 21)], [.. Enumerable.Repeat(250.0, 21)]);
        Assert.Equal(Interest.Shops(c, Step, income, v, v, 26, 1), Interest.Shops(c, Step, income, v, v, 26, 6));
    }

    [Fact]
    public void Duplicates_do_the_same_job_and_are_worth_the_same()
    {
        ContentSet c = BuildHuntTests.With(BuildHuntTests.Item("item/planted-a", "stat/attack-speed", 0.06, 24), BuildHuntTests.Item("item/planted-b", "stat/dodge", 0.05, 24));
        bool Twin(StageValues v, string a, string b) => Interest.Twins(c, v, v).Any(t => t.A == a && t.B == b);
        StageValues same = Given(c, _ => 0.05);
        Assert.True(Twin(same, "item/adrenaline-patch", "item/planted-a"));
        Assert.False(Twin(same, "item/adrenaline-patch", "item/planted-b")); // another job
        Assert.False(Twin(Given(c, id => id == "item/planted-a" ? 0.3 : 0.05), "item/adrenaline-patch", "item/planted-a")); // far better at it
    }

    [Fact]
    public void Two_builds_that_play_alike_differ_less_than_two_that_do_not()
    {
        PlayRow Row(ulong seed, double distance, double hand, string weapon) => new(seed, "character/baseline", true, weapon, distance, hand, new() { [weapon] = 1 });
        StageValues v = Given(TestContent.Base, _ => 0.05);
        InterestResult alike = Interest.Measure(TestContent.Base, v, v, [], [Row(1, 3, 0.1, "weapon/bone-saw"), Row(2, 3.1, 0.1, "weapon/bone-saw")], Step);
        InterestResult apart = Interest.Measure(TestContent.Base, v, v, [], [Row(1, 2, 0.1, "weapon/bone-saw"), Row(2, 7, 0.9, "weapon/railgun")], Step);
        Assert.True(alike.PlayDiffers < 0.1 && apart.PlayDiffers > 0.8);
        Assert.Equal((1.0, 2.0), (Math.Round(alike.MainWeapons, 3), Math.Round(apart.MainWeapons, 3)));
    }

    [Fact]
    public void A_bot_run_says_how_it_was_played()
    {
        var rows = new ConcurrentBag<PlayRow>();
        BotRunner.Run(TestContent.Base, new BotRunOptions { Seeds = 3, Players = 2, Run = "run/biome-1", Difficulty = "difficulty/easy", Character = "character/sightline,character/breaker", Profile = BotProfile.Skilled, Policies = ["sensible", "sensible"], Jobs = 3, BudgetMsPerTick = 1e9, Observer = Interest.PlayWatch(rows) });
        Assert.Equal(6, rows.Count);
        double Avg(string who, Func<PlayRow, double> f) => rows.Where(r => r.Character == who).Average(f);
        Assert.True(Avg("character/breaker", r => r.Distance) < Avg("character/sightline", r => r.Distance), "the brawler stands closer");
        Assert.True(Avg("character/sightline", r => r.ByHand) > 0.2);
        Assert.All(rows, r => Assert.Equal(1.0, r.Sources.Values.Sum(), 2));
    }
}
