using Evolve.Core.Balance;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>The item lab (docs/balance/item-simulator-plan.md) and the item features its candidates use.</summary>
public class ItemLabTests
{
    private static readonly string Fixtures = Path.Combine(TestContent.ContentRoot, "..", "fixtures", "item-lab");
    private static readonly Lazy<ItemLab> Lab = new(() =>
    {
        LoadResult r = ItemLab.LoadWithPack(TestContent.ContentRoot, Path.Combine(Fixtures, "pack"));
        Assert.True(r.Ok, r.Report.ToString());
        return new ItemLab(r.Content!, ItemLab.ReadSetup(Path.Combine(Fixtures, "builds.json"))) { Jobs = 4 };
    });

    private static LabBuild Build(string id) => Lab.Value.Setup.Builds.First(b => b.Id == id);

    private static World Fresh(int players = 1) => new RunSession(Lab.Value.Content, new WorldSetup
    {
        PlayerCount = players, Wave = ItemLab.Wave, Arena = "arena/cellblock-a", PlayerCharacters = [.. Enumerable.Repeat("character/baseline", players)],
    }).World;

    private static float Stat(World w, int p, string id) => w.PlayerStat(p, w.Content.Stats.Get(id)).Value;

    [Fact]
    public void Candidates_never_reach_the_shipped_content()
    {
        ContentSet shipped = ContentLoader.Load(TestContent.ContentRoot).Content!;
        Assert.DoesNotContain(shipped.ItemList, i => i.Id == "item/black-budget");
        Assert.True(Lab.Value.Content.HasItem("item/black-budget"));
        Assert.True(Lab.Value.Content.HasItem("item/riot-vest"));
    }

    [Fact]
    public void Every_lab_build_loads_and_falls()
    {
        foreach (LabBuild b in Lab.Value.Setup.Builds)
        {
            LabScore s = Lab.Value.Run(b, [], [], 3);
            Assert.InRange(s.Seconds, 15f, 385f);
            Assert.True(s.DamagePerSecond > 0f);
        }
    }

    [Fact]
    public void Scores_are_the_same_for_any_number_of_jobs()
    {
        LabJob[] jobs = [.. Enumerable.Range(1, 6).Select(i => new LabJob(Build("auto-tech"), ["item/riot-vest"], [], (ulong)i))];
        Assert.Equal(Lab.Value.RunAll(jobs), new ItemLab(Lab.Value.Content, Lab.Value.Setup) { Jobs = 1 }.RunAll(jobs));
    }

    [Fact]
    public void Three_vests_carry_a_build_further()
    {
        var none = LabTrial.Mean(Lab.Value, Build("melee-tank"), [], [], 30, 1);
        var vests = LabTrial.Mean(Lab.Value, Build("melee-tank"), ["item/riot-vest", "item/riot-vest", "item/riot-vest"], [], 30, 1);
        Assert.True(vests.Mean > none.Mean + 0.03, $"{vests.Mean:0.000} vs {none.Mean:0.000}");
    }

    [Fact]
    public void The_regression_finds_single_effects_and_pairs()
    {
        var ridge = new Ridge(4); // base, A, B, A and B
        var rng = new Random(5);
        for (int i = 0; i < 4000; i++)
        {
            bool a = rng.NextDouble() < 0.4, b = rng.NextDouble() < 0.4;
            var on = new List<int> { 0 };
            if (a) on.Add(1);
            if (b) on.Add(2);
            if (a && b) on.Add(3);
            ridge.Add(on, 1.0 + (a ? 0.10 : 0) + (b ? 0.05 : 0) + (a && b ? 0.20 : 0) + (rng.NextDouble() - 0.5) * 0.2);
        }
        (double[] beta, double[] error, _) = ridge.Solve(_ => 1e-3);
        double[] want = [1.0, 0.10, 0.05, 0.20];
        for (int k = 0; k < 4; k++) Assert.InRange(beta[k], want[k] - 4 * error[k], want[k] + 4 * error[k]);
        Assert.True(error[3] < 0.02);
    }

    [Fact]
    public void Rejection_meds_count_implants()
    {
        World w = Fresh();
        w.GiveItem(0, "item/rejection-meds");
        float armor = Stat(w, 0, "stat/armor"), hp = Stat(w, 0, "stat/max-hp");
        w.GiveMutation(0, "mutation/spring-tendons");
        w.GiveMutation(0, "mutation/ionized-serum"); // a serum does not count (and is not Myo, whose set adds armor)
        Assert.Equal(armor + 1, Stat(w, 0, "stat/armor"), 3);
        Assert.Equal(hp + 5, Stat(w, 0, "stat/max-hp"), 3);
    }

    [Fact]
    public void Loose_change_follows_the_wallet_during_a_wave()
    {
        World w = Fresh();
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        w.GiveItem(0, "item/loose-change");
        float Damage() => w.EstimateDps(0, w.WeaponId(0, 0), 1);
        float none = Damage();
        w.AddCurrency(0, 90);
        w.Step(c);
        Assert.Equal(none * 1.06f, Damage(), 2);
        w.AddCurrency(0, 900);
        w.Step(c);
        Assert.Equal(none * 1.12f, Damage(), 2); // the cap
    }

    [Fact]
    public void Shared_battery_reaches_allies_in_range_and_copies_do_not_add_up()
    {
        World w = Fresh(2);
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        w.GiveItem(0, "item/shared-battery");
        w.Step(c);
        Assert.Equal(0.08f, Stat(w, 0, "stat/attack-speed"), 3);
        Assert.Equal(0.08f, Stat(w, 1, "stat/attack-speed"), 3);
        w.GiveItem(1, "item/shared-battery");
        w.Step(c);
        Assert.Equal(0.08f, Stat(w, 0, "stat/attack-speed"), 3);
    }

    [Fact]
    public void Black_budget_costs_half_more_per_copy()
    {
        World w = Fresh();
        ItemDef d = w.Content.Item("item/black-budget");
        int first = w.ItemPrice(0, d);
        w.GiveItem(0, d.Id);
        Assert.Equal(first * 1.5, w.ItemPrice(0, d), 0);
        w.GiveItem(0, d.Id);
        Assert.Equal(first * 2.25, w.ItemPrice(0, d), 0);
    }

    [Fact]
    public void Waves_cleared_never_passes_the_run_length()
    {
        BotRunSummary s = BotRunner.Run(Lab.Value.Content, new BotRunOptions { Seeds = 2, Players = 4, Run = "run/biome-1", Character = "character/baseline", God = true, Jobs = 2, BudgetMsPerTick = 1e9 });
        Assert.All(s.Runs, r => Assert.InRange(r.WavesCleared, 1, Lab.Value.Content.RunSlotCount("run/biome-1")));
    }
}
