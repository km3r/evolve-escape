using System.Collections.Concurrent;
using Evolve.Core.Balance;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>0.2 Issue 7: how easily do broken builds happen?</summary>
public class BrokenBuildsTests
{
    private const string Step = "difficulty/normal", Who = "character/bulwark";

    /// <summary>The issue's check: odds worked out without fights match a bot sample for three simple builds.</summary>
    [Fact]
    public void Odds_match_real_runs_for_three_simple_builds()
    {
        ContentSet c = TestContent.Base;
        var builds = new (string Name, Func<HeldBuild, bool> Has)[]
        {
            ("two Riot Vests", b => b.Count("item/riot-vest") >= 2),
            ("a Black Budget", b => b.Count("item/black-budget") >= 1),
            ("a tier 3 weapon and a Lead Apron", b => b.Weapons.Any(w => w[^1] >= '3') && b.Count("item/lead-apron") >= 1),
        };
        const int sample = 72, fast = 600;
        var real = new ConcurrentBag<HeldBuild>();
        string run = c.Difficulty(Step)!.Run!;
        int last = c.RunSlotCount(run) - 1;
        BotRunner.Run(c, new BotRunOptions
        {
            Seeds = sample, FirstSeed = 900, Players = 1, Run = run, Difficulty = Step, Available = UnlockRules.EverythingOn(c, Step), Character = Who, God = true, Profile = BotProfile.Skilled with { ShopSlips = 0f },
            Policies = ["sensible"], Jobs = 6, BudgetMsPerTick = 1e9,
            Observer = s => { bool seen = false; return () => { if (!seen && s.World.Run is { Phase: RunPhase.Wave } r && r.WaveIndex == last) { seen = true; real.Add(HeldBuild.Of(s.World, 0)); } }; },
        });
        Assert.Equal(sample, real.Count);
        var odds = new BrokenBuilds(c, Step, 6);
        foreach ((string name, Func<HeldBuild, bool> has) in builds)
        {
            double was = real.Count(has) / (double)sample, said = odds.Chance(Who, has, fast), p = (was * sample + said * fast) / (sample + fast);
            double error = Math.Sqrt(p * (1 - p) * (1.0 / sample + 1.0 / fast));
            Assert.True(Math.Abs(was - said) < 3 * error + 0.03, $"{name}: {was:0.00} in real runs, {said:0.00} worked out (error {error:0.00})");
        }
    }

    [Fact]
    public void Logistic_fit_finds_the_line()
    {
        var rows = new List<(double[], double)>();
        for (int i = 0; i < 6000; i++)
        {
            double a = BotProfile.Draw(1, 0, 1, i) * 2 - 1, b = BotProfile.Draw(1, 0, 2, i) * 2 - 1;
            rows.Add(([1, a, b], BotProfile.Draw(1, 0, 3, i) < 1 / (1 + Math.Exp(-(0.5 + 2 * a - 3 * b))) ? 1 : 0));
        }
        double[] c = BrokenBuilds.Logistic(rows);
        Assert.InRange(c[0], 0.3, 0.7);
        Assert.InRange(c[1], 1.7, 2.3);
        Assert.InRange(c[2], -3.3, -2.7);
    }

    /// <summary>An item that breaks a build by itself is reported as such: over the bar with its best piece alone.</summary>
    [Fact]
    public void One_piece_that_breaks_a_build_shows()
    {
        ContentSet c = BuildHuntTests.With(new
        {
            id = "item/planted-crown", display = "Planted crown", glyph = "item-patch", description = "Planted by a test.", @short = "planted", tags = Array.Empty<string>(), price = 400, rarity = 3, unique = true,
            modifiers = new object[] { new { stat = "stat/damage", op = "increased", value = 8 }, new { stat = "stat/max-hp", op = "flat", value = 900 }, new { stat = "stat/armor", op = "flat", value = 60 } },
        });
        var plan = new BuildPlan(Who, c.CharacterList.First(x => x.Id == Who).StartingWeapons[0], [], ["item/planted-crown"], [], [], 0);
        var lab = new BuildHunt(c, new HuntOptions { Step = Step, Jobs = 6 });
        ScoredBuild[] builds = [.. lab.Play(plan, 8, 50).Where(b => b.Build.Count("item/planted-crown") > 0).Take(3)];
        Assert.NotEmpty(builds);
        var found = new HuntFound(plan, builds.Average(b => b.Power), 0.1, 1, lab.Parts(plan, builds, 1), builds);
        BrokenReport r = new BrokenBuilds(c, Step, 6).Report(new HuntResult(Step, 1, 1, 1, 0, 0, [found], []), 13, 26, 60);
        BrokenPlan p = r.Plans.Single();
        string story = $"strength {p.Strength:0.0}, with it alone {p.WithOne:0.0}, scale {r.Scale.Scale:0.00}, parts {string.Join(", ", found.Parts.Select(x => $"{x.Id} {x.Worth:0.00}"))}";
        Assert.True(p.Needs is [{ Id: "item/planted-crown" }], story);
        Assert.Equal(1, p.Rare);
        Assert.True(p.WithOne > r.Bar, $"ordinary builds with the crown handle {p.WithOne:0.0} times an ordinary one");
        Assert.True(r.Scale.Scale > 0.1 && r.Scale.HalfAt > 1);
    }
}
