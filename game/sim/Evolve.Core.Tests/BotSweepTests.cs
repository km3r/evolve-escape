using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;

namespace Evolve.Core.Tests;

/// <summary>Bot review 2027-01: up-close melee (A1), shopping skill (A2), one process per sweep (S1), early stopping (S2), kept stats (S3).</summary>
public class BotSweepTests
{
    private static readonly ContentSet C = TestContent.Base;
    private static readonly BotRunOptions Short = new() { Seeds = 12, FirstSeed = 501, Run = "run/biome-1", BudgetMsPerTick = 1e9, MaxSeconds = 120 };

    private static SweepCell Cell(string line, int seeds, double? target = null) =>
        SweepCell.Parse(C, line, Short with { Seeds = seeds }, target);

    // ---------------------------------------------------------------- A1

    [Theory]
    [InlineData("skilled")] [InlineData("human-normal")] [InlineData("novice")]
    public void Every_player_level_fights_up_close_with_a_melee_build(string id)
    {
        World Holding(params string[] weapons) => new(C, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [weapons] });
        World melee = Holding("weapon/bone-saw", "weapon/bone-saw", "weapon/security-smg"), guns = Holding("weapon/bone-saw", "weapon/security-smg", "weapon/security-smg");
        BotProfile now = BotProfile.ByName(id);
        Assert.Equal(C.Weapon("weapon/bone-saw").Stats.Range, now.BrawlReach(melee, 0));
        Assert.Equal(0f, now.BrawlReach(guns, 0));
        Assert.Equal(0f, BotProfile.ByName(id + "-v1").BrawlReach(melee, 0));
        Assert.Equal(0f, BotProfile.Perfect.BrawlReach(melee, 0));
    }

    // ---------------------------------------------------------------- A2

    [Fact]
    public void Better_players_shop_better_and_the_frozen_bots_never_slip()
    {
        Assert.True(BotProfile.Novice.ShopSlips > BotProfile.HumanNormal.ShopSlips && BotProfile.HumanNormal.ShopSlips > BotProfile.Skilled.ShopSlips && BotProfile.Skilled.ShopSlips > 0f);
        foreach (string id in new[] { "perfect", "skilled-v1", "human-normal-v1", "novice-v1" }) Assert.Equal(0f, BotProfile.ByName(id).ShopSlips);
    }

    [Fact]
    public void Slips_come_as_often_as_asked_and_draw_nothing_at_zero()
    {
        var s = new RunSession(C, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 77, PlayerLoadouts = [["weapon/security-smg"]] });
        IBotPolicy[] team = [.. Enumerable.Repeat(BotPolicies.Get("sensible"), SimConstants.MaxPlayers)];
        int Count(float share)
        {
            var t = new BotTurn(s, 0, team, null) { Slips = share };
            return Enumerable.Range(0, 4000).Count(_ => t.SlipsNow());
        }
        Assert.InRange(Count(0.15f), 500, 700);
        Assert.Equal(Count(0.15f), Count(0.15f)); // a hash, not a stream
        Assert.Equal(4000, Count(1f));
        var never = new BotTurn(s, 0, team, null);
        Assert.False(never.SlipsNow());
        Assert.Equal(new BotTurn(s, 0, team, null).Draw(1), never.Draw(1)); // the next draw didn't move
    }

    [Fact]
    public void Slips_change_what_is_bought_replay_the_same_and_never_sell_a_fusion()
    {
        BotRunSummary Play(float slips) => BotRunner.Run(C, new BotRunOptions
        {
            Seeds = 4, Players = 1, Run = "run/two-biomes", Difficulty = "difficulty/a3", God = true, Profile = BotProfile.Skilled with { ShopSlips = slips },
            Policies = ["sensible"], BudgetMsPerTick = 1e9, Jobs = 4,
        });
        BotRunSummary none = Play(0f), often = Play(0.6f);
        Assert.Equal(often.Runs.Select(r => r.FinalHash), Play(0.6f).Runs.Select(r => r.FinalHash));
        Assert.NotEqual(none.Runs.Select(r => r.FinalHash), often.Runs.Select(r => r.FinalHash));
        Assert.DoesNotContain(often.Runs.SelectMany(r => r.Choices.Keys), k => k.StartsWith("rejected", StringComparison.Ordinal));
        var fused = C.RecipeList.Select(r => "sell " + r.Result).ToHashSet();
        Assert.DoesNotContain(often.Runs.SelectMany(r => r.Choices.Keys), fused.Contains);
    }

    // ---------------------------------------------------------------- S1

    [Fact]
    public void A_sweep_plays_the_same_runs_as_single_cells_whatever_the_jobs()
    {
        SweepCell[] cells = [Cell("easy 1 novice sensible", 4), Cell("normal 2 novice,skilled sensible,greedy-dps", 3), Cell("easy 1 skilled default character=character/bulwark", 3)];
        static string[] Hashes(SweepResult r) => [.. r.Summary.Runs.Select(x => $"{x.Seed} {x.FinalHash}")];
        var finished = new List<string>();
        IReadOnlyList<SweepResult> one = BotSweep.Run(C, cells, 1), many = BotSweep.Run(C, cells, 6, r => finished.Add(r.Cell.Name));
        for (int i = 0; i < cells.Length; i++)
        {
            Assert.Equal(Hashes(one[i]), Hashes(many[i]));
            Assert.Equal(BotRunner.Run(C, cells[i].Options with { Jobs = 4 }).Runs.Select(x => $"{x.Seed} {x.FinalHash}"), Hashes(many[i]));
        }
        Assert.Equal(cells.Select(c => c.Name).Order(), finished.Order());
    }

    [Fact]
    public void A_cell_line_says_who_plays_what()
    {
        SweepCell c = Cell("a5 2 novice,skilled sensible target=35 seeds=40 first=9 knobs=Attention=0.5", 10);
        Assert.Equal("a5-2p-novice+skilled-sensible", c.Name);
        Assert.Equal((0.35, 40, 9UL, "difficulty/a5"), (c.Target!.Value, c.Options.Seeds, c.Options.FirstSeed, c.Options.Difficulty));
        Assert.Equal(["novice", "skilled"], c.Options.Profiles!.Select(p => p.Id));
        Assert.All(c.Options.Profiles!, p => Assert.Equal(0.5f, p.Attention));
        Assert.Equal(C.Difficulty("difficulty/a5")!.Run, c.Options.Run);
        foreach (string bad in new[] { "a5 1 skilled", "a9 1 skilled sensible", "a5 5 skilled sensible", "a5 3 skilled,novice sensible", "a5 1 nobody sensible", "a5 1 skilled nothing", "a5 1 skilled sensible what=1" })
            Assert.Throws<ArgumentException>(() => Cell(bad, 1));
    }

    [Fact]
    public void A_cell_can_narrow_what_the_run_has()
    {
        SweepCell melee = Cell("a5 1 skilled sensible weapons=family:melee without=item/riot-vest", 2);
        string[] has = melee.Options.Available!;
        Assert.All(has.Where(C.HasWeapon).Select(C.Weapon).Where(w => w.InShop), w => Assert.Contains("family:melee", w.Tags));
        Assert.Contains("weapon/bone-saw", has);
        Assert.Contains(C.RecipeList[0].Result, has); // fusions stay
        Assert.DoesNotContain("item/riot-vest", has);
        Assert.Throws<ArgumentException>(() => Cell("a5 1 skilled sensible weapons=family:nothing", 1));
        Assert.Throws<ArgumentException>(() => Cell("a5 1 skilled sensible without=item/nothing", 1));
        string[] bought = [.. BotSweep.Run(C, [Cell("hard 1 skilled sensible weapons=family:melee", 3)], 3)[0].Summary.Runs.SelectMany(r => r.Choices.Keys).Where(k => k.StartsWith("buy weapon/", StringComparison.Ordinal))];
        Assert.NotEmpty(bought);
        Assert.All(bought, b => Assert.Contains("family:melee", C.Weapon(b[4..]).Tags));
    }

    // ---------------------------------------------------------------- S2

    [Theory]
    [InlineData(0.1, 100)] [InlineData(0.45, 150)] [InlineData(0.8, 300)]
    public void Looking_often_still_raises_few_false_alarms(double target, int max)
    {
        var rule = new StopRule(target, max);
        Assert.InRange(rule.Chance(target), 0.01, 0.05); // all looks together, worked out exactly
        Assert.True(rule.PerLook < 0.025, "each look has a stricter bar than a single test at 5%");
        Assert.True(rule.Chance(target < 0.5 ? target + 0.25 : target - 0.25) > 0.95, "a cell 25 points off is found");
        // The same by playing it out: coin flips, looked at as a sweep would.
        var rng = new Random(5);
        int alarms = 0;
        for (int i = 0; i < 4000; i++)
        {
            int wins = 0, n = 0;
            while (n < max)
            {
                for (int look = rule.NextLook(n); n < look; n++) if (rng.NextDouble() < target) wins++;
                if (rule.Look(wins, n) != SweepVerdict.Undecided) { alarms++; break; }
            }
        }
        Assert.InRange(alarms / 4000.0, rule.Chance(target) - 0.012, rule.Chance(target) + 0.012);
    }

    [Fact]
    public void A_clear_cell_stops_early_says_so_and_does_not_depend_on_the_jobs()
    {
        // A good player on Easy wins nearly always: clearly above 30%.
        SweepCell cell = Cell("easy 1 skilled sensible", 60, 0.3);
        SweepResult one = BotSweep.Run(C, [cell], 1)[0], many = BotSweep.Run(C, [cell], 6)[0];
        Assert.Equal(SweepVerdict.Above, many.Verdict);
        Assert.Equal(20, many.Runs);
        Assert.Contains("20 of 60 runs, stopped: clearly above 30%", many.Describe());
        Assert.Equal(one.Summary.Runs.Select(r => r.FinalHash), many.Summary.Runs.Select(r => r.FinalHash));
        SweepResult all = BotSweep.Run(C, [cell with { Target = null }], 6)[0]; // off by default
        Assert.Equal((60, SweepVerdict.Undecided), (all.Runs, all.Verdict));
    }

    // ---------------------------------------------------------------- S3

    /// <summary>The kept value of every stat, weapon by weapon, is what working it out again gives: every tick of a run with
    /// conditional, counting and buff modifiers coming and going.</summary>
    [Theory]
    [InlineData("character/twin", 3)] [InlineData("character/overclocked", 5)] [InlineData("character/cryo-failure", 8)] [InlineData("character/the-gambler", 13)]
    public void Kept_stats_are_always_current(string character, int seed)
    {
        int checkedTicks = 0;
        BotRunSummary s = BotRunner.Run(C, new BotRunOptions
        {
            Seeds = 1, FirstSeed = (ulong)seed, Players = 2, Run = "run/biome-1", Difficulty = "difficulty/a5", Character = character, God = true,
            Profile = BotProfile.Skilled, Policies = ["sensible", "sensible"], BudgetMsPerTick = 1e9,
            Observer = session => () =>
            {
                World w = session.World;
                if (w.Tick % 7 != 0) return;
                checkedTicks++;
                for (int p = 0; p < 2; p++)
                    for (int i = 0; i < Math.Max(1, w.WeaponCount(p)); i++)
                        foreach (StatDef stat in C.Stats.All)
                            if (w.PlayerStat(p, stat, i) != w.PlayerStatNow(p, stat, i)) Assert.Fail($"tick {w.Tick} P{p + 1} weapon {i} {stat.Id}: {w.PlayerStat(p, stat, i)} kept, {w.PlayerStatNow(p, stat, i)} now");
            },
        });
        Assert.False(s.Runs[0].Crashed, s.Runs[0].Error);
        Assert.True(checkedTicks > 500);
    }

    [Fact]
    public void A_modifier_list_changes_its_version_only_when_it_changes()
    {
        var m = new ModifierDef { Stat = "stat/armor", Op = ModifierOp.Flat, Value = 2f };
        var list = new ModifierList();
        int v0 = list.Version;
        Assert.False(list.Remove(m));
        Assert.Equal(v0, list.Version);
        list.Add(m);
        int v1 = list.Version;
        Assert.True(list.Remove(m with { })); // equal, not the same
        Assert.True(v0 < v1 && v1 < list.Version);
        Assert.Empty(list);
    }
}
