using System.Text.Json;
using Evolve.Core.Balance;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>0.2 Issue 6: runs without fights, plans, and the build hunter.</summary>
public class BuildHuntTests
{
    private static readonly string Root = TestContent.ContentRoot;
    private static readonly string LabPack = Path.Combine(Root, "..", "fixtures", "item-lab", "pack");
    private static readonly Lazy<ContentSet> Lab = new(() => TestContent.Base);

    /// <summary>The lab's pack plus extra items, in a folder of its own.</summary>
    internal static ContentSet With(params object[] items)
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-hunt-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            foreach (string f in Directory.GetFiles(LabPack, "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(dir, Path.GetRelativePath(LabPack, f));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(f, to);
            }
            foreach (object item in items)
            {
                string json = JsonSerializer.Serialize(item);
                File.WriteAllText(Path.Combine(dir, "items", JsonDocument.Parse(json).RootElement.GetProperty("id").GetString()!.Split('/')[1] + ".json"), json);
            }
            LoadResult r = ItemLab.LoadWithPack(Root, dir);
            Assert.True(r.Ok, r.Report.ToString());
            return r.Content!;
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    internal static object Item(string id, string stat, double value, int price = 30) => new
    {
        id, display = id, glyph = "item-patch", description = "Planted by a test.", @short = "planted", tags = Array.Empty<string>(), price, rarity = 1, unique = true,
        modifiers = new[] { new { stat, op = "flat", value } },
    };

    private static readonly HuntOptions Small = new() { Step = "difficulty/hard", Jobs = 6, First = 16, Keep = 8, Rounds = 5, Seeds = 2, Ordinary = 13, FinalSeeds = 4, Top = 2, PartSeeds = 4, PartsTested = 24 };

    [Fact]
    public void A_planted_overpowered_pair_is_found()
    {
        // A lot of armor, and an item that turns armor into health: a wall together.
        ContentSet c = With(Item("item/planted-plate", "stat/armor", 60), new
        {
            id = "item/planted-heart", display = "Planted heart", glyph = "item-patch", description = "Planted by a test.", @short = "planted", tags = Array.Empty<string>(), price = 30, rarity = 1, unique = true,
            countModifiers = new[] { new { stat = "stat/max-hp", op = "flat", valuePer = 18, count = "count/armor", max = 200 } },
        });
        HuntResult r = new BuildHunt(c, Small with { Jobs = 10, First = 30, Ordinary = 26, Keep = 10, Rounds = 5, PartsTested = 12 }).Run();
        HuntFound best = r.Found[0];
        Assert.True(best.Parts.Take(5).Any(p => p.Id == "item/planted-plate") && best.Parts.Take(5).Any(p => p.Id == "item/planted-heart"),
            "the pair should top the list: " + string.Join(", ", best.Parts.Select(p => $"{p.Id} {p.Worth:0.00}")));
        Assert.True(best.Parts.First(p => p.Id.StartsWith("item/planted", StringComparison.Ordinal)).Worth > SimMath.Log(1.5), "without it the build should handle far less"); // not against the bar: ordinary shoppers buy the pair too
    }

    [Fact]
    public void The_same_seed_gives_the_same_builds_whatever_the_jobs()
    {
        HuntOptions tiny = Small with { First = 6, Keep = 4, Rounds = 1, Ordinary = 6, FinalSeeds = 2, Top = 1, PartSeeds = 1, PartsTested = 3 };
        string Text(HuntResult r) => JsonSerializer.Serialize(r);
        string one = Text(new BuildHunt(Lab.Value, tiny with { Jobs = 2 }).Run());
        Assert.Equal(one, Text(new BuildHunt(Lab.Value, tiny with { Jobs = 7 }).Run()));
        Assert.NotEqual(one, Text(new BuildHunt(Lab.Value, tiny with { Seed = 2 }).Run()));
    }

    /// <summary>Slots, unique limits, closed tools, exclusives and money hold for every build a plan gets, whatever it asks for.</summary>
    [Theory]
    [InlineData("difficulty/hard")] [InlineData("difficulty/a5")]
    public void Every_build_keeps_to_the_rules(string step)
    {
        ContentSet c = Lab.Value;
        var hunt = new BuildHunt(c, Small with { Step = step });
        string[]? open = UnlockRules.EverythingOn(c, step);
        string unique = c.ItemList.First(i => i.Unique && i.Price > 0).Id;
        foreach (CharacterDef who in c.CharacterList)
        {
            var plan = new BuildPlan(who.Id, StartRules.Options(c, who)[^1], [.. c.WeaponList.Where(w => StartRules.IsBase(w)).Take(3).Select(w => w.Id)], [unique, "item/riot-vest"], [.. c.MutationList.Take(6).Select(m => m.Id)], ["stat/damage"], 4);
            var log = new Dictionary<string, int>();
            HeldBuild b = hunt.Shop(new PlanPolicy(plan), plan.Character, plan.Start, 7, log: log);
            Assert.DoesNotContain(log.Keys, k => k.StartsWith("rejected", StringComparison.Ordinal));
            Assert.InRange(b.Weapons.Length, 1, 6);
            Assert.True(b.Count(unique) <= 1);
            Assert.All(b.Mutations, m => Assert.True(c.Mutation(m).Exclusive is null || c.Mutation(m).Exclusive == who.Id));
            Assert.All(b.Mutations.Where(m => c.Mutation(m).Kind == MutationKind.Implant).GroupBy(m => c.Mutation(m).Slot), g => Assert.Single(g));
            if (open != null) Assert.All(b.Items.Concat(b.Mutations).Concat(b.Weapons.Select(x => x.Split('@')[0])), id => Assert.Contains(id, open));
        }
    }

    /// <summary>A run without fights buys about what the same bot buys in real runs.</summary>
    [Fact]
    public void Runs_without_fights_match_real_ones()
    {
        ContentSet c = Lab.Value;
        var hunt = new BuildHunt(c, Small);
        var real = BotRunner.Run(c, new BotRunOptions
        {
            Seeds = 12, FirstSeed = 300, Players = 1, Run = c.Difficulty("difficulty/hard")!.Run, Difficulty = "difficulty/hard", Available = UnlockRules.EverythingOn(c, "difficulty/hard"), God = true,
            Character = "character/bulwark", Profile = BotProfile.Skilled with { ShopSlips = 0f }, Policies = ["sensible"], Jobs = 6, BudgetMsPerTick = 1e9,
        });
        double Bought(IEnumerable<KeyValuePair<string, int>> log) => log.Where(k => k.Key.StartsWith("buy item/", StringComparison.Ordinal)).Sum(k => k.Value);
        double inReal = real.Runs.Average(r => Bought(r.Choices));
        double fast = Enumerable.Range(0, 40).Average(i =>
        {
            var log = new Dictionary<string, int>();
            hunt.Shop(BotPolicies.Get("sensible"), "character/bulwark", null, 300 + (ulong)i, log: log);
            return Bought(log);
        });
        Assert.InRange(fast / inReal, 0.85, 1.15);
    }
}
