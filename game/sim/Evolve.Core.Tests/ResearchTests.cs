using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M4 Issue 5: research data per run (meta-unlocks.md §1): the formula, fixed-point rounding, floor, abandoned, 0 for scenario/debug.</summary>
public class ResearchTests
{
    private static MetaRulesDef Meta => TestContent.Base.Meta;
    private static DifficultyDef Diff(string name) => TestContent.Base.Difficulties.First(d => d.Display == name);
    private static DifficultyDef Mult(float m) => new() { Id = "difficulty/fixture", Display = "Fixture", ResearchMultiplier = m };

    /// <summary>The slice's 7 slots (W1, W2, choice 1, Warden, W4, choice 2, Lockdown AI); the first <paramref name="cleared"/> cleared, then <paramref name="end"/>.</summary>
    private static RunResult Slice(int cleared, SlotResult end, RunOutcome outcome, bool abandoned = false)
    {
        string?[] roles = [null, null, null, "mini-boss", null, null, "boss"];
        var slots = new SlotRecord[7];
        for (int i = 0; i < 7; i++)
        {
            SlotResult r = i < cleared ? SlotResult.Cleared : i == cleared ? end : SlotResult.NotReached;
            slots[i] = new SlotRecord(r == SlotResult.NotReached ? "" : $"wave/w{i}", roles[i], r, -1, 100, [], Boss: roles[i] != null);
        }
        return new RunResult
        {
            Run = "run/biome-1", Seed = 1, PlayerCount = 1, Outcome = outcome, Ticks = 1000, Characters = ["character/baseline"],
            Slots = slots, Abandoned = abandoned,
        };
    }

    private static (int Research, IReadOnlyList<ResearchLine> Lines) R(RunResult r, DifficultyDef? d = null) =>
        ProfileRules.Research(r, Meta.Research, d ?? Diff("Normal"));

    [Fact]
    public void MetaJson_LoadsTheSpecNumbers()
    {
        ResearchRulesDef r = Meta.Research;
        Assert.Equal((0, 5, 2, 8, 10, 1), (r.Base, r.PerSlotCleared, r.PerSlotFailed, r.PerBossKill, r.LostFloor, r.FloorMinSlotsEnded));
        Assert.Equal((10, 4, 0), (r.OutcomeBonus["cleared"], r.OutcomeBonus["survived"], r.OutcomeBonus["lost"]));
        Assert.Equal(20, Meta.RunHistoryMax);
    }

    // The spec's examples table (Normal; slice of 7 slots).
    [Theory]
    [InlineData(0, SlotResult.Lost, RunOutcome.Lost, 0)]      // wipe in W1: no slot ended, nothing (Q-134)
    [InlineData(1, SlotResult.Lost, RunOutcome.Lost, 10)]     // wipe in W2: 5 → floor 10
    [InlineData(3, SlotResult.Lost, RunOutcome.Lost, 15)]     // wipe at the Warden
    [InlineData(6, SlotResult.Lost, RunOutcome.Lost, 38)]     // wipe at the Lockdown AI (Warden killed)
    [InlineData(6, SlotResult.Failed, RunOutcome.Survived, 44)] // the AI withdrew
    [InlineData(7, SlotResult.Cleared, RunOutcome.Cleared, 61)]
    public void TheSpecExamples_OnNormal(int cleared, SlotResult end, RunOutcome outcome, int expected)
    {
        (int research, IReadOnlyList<ResearchLine> lines) = R(Slice(cleared, end, outcome));
        Assert.Equal(expected, research);
        Assert.Equal(research, lines.Sum(l => l.Amount)); // the breakdown sums to the award (TP-m4-25)
        Assert.DoesNotContain(lines, l => l.Key == "base"); // base is 0 (Q-134): no line
        Assert.DoesNotContain(lines, l => l.Key == "multiplier"); // ×1 has no multiplier line
    }

    [Fact]
    public void AClear_OnHardAndEasy()
    {
        RunResult clear = Slice(7, SlotResult.Cleared, RunOutcome.Cleared);
        Assert.Equal(85, R(clear, Diff("Hard")).Research);  // 61 × 1.4 = 85.4
        Assert.Equal(46, R(clear, Diff("Easy")).Research);  // 61 × 0.75 = 45.75 → 46
        ResearchLine m = R(clear, Diff("Hard")).Lines.Single(l => l.Key == "multiplier");
        Assert.Equal((24, "Hard ×1.4"), (m.Amount, m.Label));
        Assert.Equal(-15, R(clear, Diff("Easy")).Lines.Single(l => l.Key == "multiplier").Amount);
    }

    [Fact]
    public void Rounding_IsExactHalfUp_InFixedPoint() // QA G02, E07
    {
        RunResult nine = Slice(1, SlotResult.NotReached, RunOutcome.Running, abandoned: true); // raw 5, no bonus, no floor
        Assert.Equal(5, R(nine).Research);
        var rules = new ResearchRulesDef { Base = 45 };
        RunResult bare = Slice(1, SlotResult.NotReached, RunOutcome.Running, abandoned: true); // one slot ended; these rules pay only base
        Assert.Equal(32, ProfileRules.Research(bare, rules, Mult(0.70f)).Research); // 31.5 → 32 (double math gives 31)
        Assert.Equal(7, ProfileRules.Research(bare, rules with { Base = 9 }, Mult(0.75f)).Research); // 6.75 → 7
        Assert.Equal(91, ProfileRules.Research(bare, rules with { Base = 65 }, Mult(1.4f)).Research);
        // Property: every multiplier step from 0 to 2 (‰) × raw 0–300 against exact decimal half-up.
        for (int k = 0; k <= 2000; k += 5)
        {
            float m = (float)(k / 1000m);
            Assert.Equal(k, ProfileRules.Permille(m));
            for (int raw = 0; raw <= 300; raw += 7)
            {
                int expected = (int)Math.Round(raw * (k / 1000m), MidpointRounding.AwayFromZero);
                Assert.Equal(expected, ProfileRules.Research(bare, new ResearchRulesDef { Base = raw }, Mult(m)).Research);
            }
        }
    }

    [Fact]
    public void TheFloor_IsFlat_AfterTheMultiplier() // TP-m4-23
    {
        RunResult w2 = Slice(1, SlotResult.Lost, RunOutcome.Lost); // raw 5
        (int easy, IReadOnlyList<ResearchLine> lines) = R(w2, Diff("Easy"));
        Assert.Equal(10, easy); // 5 × 0.75 = 3.75 → 4 → floor 10
        Assert.Equal("floor", lines[^1].Key);
        Assert.Equal(10, lines.Sum(l => l.Amount));
        Assert.Equal(10, R(w2, Mult(0f)).Research); // a practice mode (×0) still gets the floor on a loss (G03 is Issue 10's call)
        Assert.Equal(0, R(Slice(7, SlotResult.Cleared, RunOutcome.Cleared), Mult(0f)).Research);
        Assert.Equal(0, R(Slice(0, SlotResult.Lost, RunOutcome.Lost), Diff("Hard")).Research); // W1 wipe: nothing, never the floor (Q-134)
    }

    [Fact]
    public void AnAbandonedRun_GetsNoOutcomeBonus_AndNoFloor() // TP-m4-24
    {
        Assert.Equal(5, R(Slice(1, SlotResult.Lost, RunOutcome.Lost, abandoned: true)).Research); // no floor
        Assert.Equal(51, R(Slice(7, SlotResult.Cleared, RunOutcome.Cleared, abandoned: true)).Research); // no +10
        Assert.DoesNotContain(R(Slice(7, SlotResult.Cleared, RunOutcome.Cleared, abandoned: true)).Lines, l => l.Key.StartsWith("outcome.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true, false, "Scenario run · no research data")]
    [InlineData(false, true, "Debug run · no research data")]
    public void ScenarioAndDebugRuns_EarnNothing_AndSayWhy(bool scenario, bool tainted, string why) // TP-m4-10, Q-107 (a)
    {
        var p = new ProfileData { ResearchData = 5 };
        ApplyResult a = ProfileRules.Apply(p, Slice(7, SlotResult.Cleared, RunOutcome.Cleared) with { Scenario = scenario, Tainted = tainted }, "2026-11-14", TestContent.Base);
        Assert.Same(p, a.Profile);
        Assert.Equal(0, a.Research);
        Assert.Empty(a.Lines);
        Assert.Equal(why, a.NoResearch);
    }

    [Fact]
    public void Apply_BanksTheResearch_AndIsPure()
    {
        var p = new ProfileData { ResearchData = 5, ResearchEarnedTotal = 50 };
        RunResult hard = Slice(7, SlotResult.Cleared, RunOutcome.Cleared) with { Difficulty = Diff("Hard").Id };
        ApplyResult a = ProfileRules.Apply(p, hard, "2026-11-14", TestContent.Base);
        ApplyResult b = ProfileRules.Apply(p, hard, "2026-11-14", TestContent.Base);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(a.Profile), System.Text.Json.JsonSerializer.Serialize(b.Profile));
        Assert.Equal(a.Lines, b.Lines);
        Assert.Equal(5, p.ResearchData); // the input is untouched
        Assert.Equal((85, 90, 135), (a.Research, a.Profile.ResearchData, a.Profile.ResearchEarnedTotal));
        Assert.Equal(85, a.Profile.RunHistory[^1].Research);
        Assert.Null(a.NoResearch);
        // A null difficulty in the result = the registry's default (Normal, ×1).
        Assert.Equal(61, ProfileRules.Apply(p, hard with { Difficulty = null }, "2026-11-14", TestContent.Base).Research);
    }

    [Fact]
    public void TheBalance_NeverOverflows() // E09
    {
        var p = new ProfileData { ResearchData = int.MaxValue - 3, ResearchEarnedTotal = int.MaxValue };
        ApplyResult a = ProfileRules.Apply(p, Slice(7, SlotResult.Cleared, RunOutcome.Cleared), "2026-11-14", TestContent.Base);
        Assert.Equal((int.MaxValue, int.MaxValue), (a.Profile.ResearchData, a.Profile.ResearchEarnedTotal));
    }

    [Fact]
    public void BrokenMetaRules_AreErrors()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["registries/meta.json"] = """
                {"research":{"base":-1,"perSlotCleared":5,"outcomeBonus":{"cleared":10,"won":3},"labels":{"bogus":"x"}},"runHistoryMax":0}
                """,
        });
        ValidationReport report = c.Load().Report;
        Assert.Contains(report.Errors, e => e.Field == "research.base");
        Assert.Contains(report.Errors, e => e.Field == "research.outcomeBonus.won");
        Assert.Contains(report.Errors, e => e.Field == "runHistoryMax");
        Assert.Contains(report.Warnings, w => w.Field == "research.labels.bogus");
    }

    [Fact]
    public void ALaterPack_ReplacesMetaJson()
    {
        using var c = new TempContent()
            .Pack("a", new() { ["registries/meta.json"] = """{"research":{"base":4},"runHistoryMax":20}""" })
            .Pack("b", new() { ["registries/meta.json"] = """{"research":{"base":7},"runHistoryMax":30}""" }, withBaseTags: false, dependsOn: ["a"]);
        LoadResult r = c.Load();
        Assert.True(r.Ok, string.Join("\n", r.Report.Errors));
        Assert.Equal((7, 30), (r.Content!.Meta.Research.Base, r.Content.Meta.RunHistoryMax));
    }

    [Fact]
    public void ARealRun_EarnsByTheFormula()
    {
        var s = new Replay.RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/biome-1", Seed = 3 });
        Assert.True(s.Console("god all on").Ok);
        Assert.True(s.Console("wave win").Ok);
        s.Act(new Runs.BreakCommand(0, "action/ready"));
        s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        Assert.True(s.Console("wave lose").Ok);
        RunResult r = s.BuildRunResult();
        Assert.True(r.Tainted);
        ApplyResult a = ProfileRules.Apply(new ProfileData(), r with { Tainted = false }, "2026-11-14", TestContent.Base);
        Assert.Equal(10, a.Research); // W1 cleared, wiped in W2: 9 → the floor
    }

    [Fact]
    public void NoFightFinished_EarnsNothing_AndSaysWhy() // Q-134: a restart loop at the starting picks pays 0
    {
        RunResult abandonedAtPicks = Slice(0, SlotResult.NotReached, RunOutcome.Running, abandoned: true);
        Assert.Equal(0, ProfileRules.Research(abandonedAtPicks, Meta.Research with { Base = 9 }, Diff("Hard")).Research); // even with a base
        ApplyResult a = ProfileRules.Apply(new ProfileData(), abandonedAtPicks, "2026-11-17", TestContent.Base);
        Assert.Equal((0, "No fight finished · no research data", 1), (a.Research, a.NoResearch, a.Profile.RunsEnded)); // still a run in history
        Assert.Null(ProfileRules.Apply(new ProfileData(), Slice(1, SlotResult.Lost, RunOutcome.Lost), "2026-11-17", TestContent.Base).NoResearch);
    }
}
