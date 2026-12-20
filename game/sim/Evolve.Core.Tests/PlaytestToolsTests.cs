using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Menus;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Core.Telemetry;

namespace Evolve.Core.Tests;

/// <summary>Playtest tools (docs/tech/playtest-tools.md): content patches, live tuning, telemetry, session folders and the shipped data.</summary>
public class PlaytestToolsTests
{
    private static string Presentation(string file) => Path.Combine(TestContent.ContentRoot, "base", "presentation", file);

    private static ContentSet Tuned(params ContentPatch[] patches)
    {
        LoadResult r = ContentLoader.Load(TestContent.ContentRoot, null, patches);
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static LoadResult TryTuned(params ContentPatch[] patches) => ContentLoader.Load(TestContent.ContentRoot, null, patches);

    // ---------------------------------------------------------------- content patches

    [Fact]
    public void Patches_ChangeNumbersInMemory_AndTheFingerprint()
    {
        float before = TestContent.Base.Weapon("weapon/flare-pistol").Stats.Damage;
        ContentSet c = Tuned(new ContentPatch { Files = "weapons/flare-pistol.json", Path = "stats.damage", Value = 2 });
        Assert.Equal(before * 2, c.Weapon("weapon/flare-pistol").Stats.Damage, 3);
        Assert.Equal(TestContent.Base.Weapon("weapon/security-smg").Stats.Damage, c.Weapon("weapon/security-smg").Stats.Damage); // only that file
        Assert.NotEqual(TestContent.Base.Fingerprint, c.Fingerprint);
        Assert.Equal(TestContent.Base.Fingerprint, ContentLoader.Load(TestContent.ContentRoot, null, []).Content!.Fingerprint); // no patches = untuned
        Assert.Equal(before, TestContent.Base.Weapon("weapon/flare-pistol").Stats.Damage); // the files never change
    }

    [Fact]
    public void Patches_Glob_Filter_Add_Set_AndRound()
    {
        ContentSet c = Tuned(
            new ContentPatch { Files = "enemies/*.json", Path = "stats.hp", Op = "add", Value = 3 },
            new ContentPatch { Files = "registries/difficulties.json", Path = "difficulties.[id=difficulty/hard].bossHpMultiplier", Op = "set", Value = 2 },
            new ContentPatch { Files = "registries/stats.json", Path = "stats.[id=stat/max-hp].default", Value = 1.234, Round = true });
        Assert.All(TestContent.Base.EnemyList, e => Assert.Equal(e.Stats.Hp + 3, c.Enemy(e.Id).Stats.Hp, 3));
        Assert.Equal(2f, c.Difficulty("difficulty/hard")!.BossHpMultiplier);
        Assert.Equal(TestContent.Base.Difficulty("difficulty/easy")!.BossHpMultiplier, c.Difficulty("difficulty/easy")!.BossHpMultiplier);
        Assert.Equal(123f, c.Stats.ByRole(StatRole.MaxHp)!.Default);
    }

    [Fact]
    public void APatchThatChangesNothing_OrHitsANonNumber_IsAnError()
    {
        LoadResult typo = TryTuned(new ContentPatch { Files = "weapons/*.json", Path = "stats.damag", Value = 2 });
        Assert.False(typo.Ok);
        Assert.Contains("matched no number", typo.Report.ToString());
        LoadResult text = TryTuned(new ContentPatch { Files = "weapons/flare-pistol.json", Path = "display", Value = 2 });
        Assert.False(text.Ok);
        Assert.Contains("not a number", text.Report.ToString());
        Assert.False(TryTuned(new ContentPatch { Files = "weapons/*.json", Path = "stats.damage", Op = "pow", Value = 2 }).Ok);
    }

    [Fact]
    public void CompactPatchSpecs_Parse()
    {
        ContentPatch mul = ContentPatch.Parse("weapons/*.json:stats.damage=1.2", out _)!;
        Assert.Equal(("weapons/*.json", "stats.damage", "mul", 1.2, false), (mul.Files, mul.Path, mul.Op, mul.Value, mul.Round));
        Assert.Equal("add", ContentPatch.Parse("registries/combat.json:dashDistance+=0.5", out _)!.Op);
        ContentPatch set = ContentPatch.Parse("registries/shop.json:weaponPrice.0:=10~", out _)!;
        Assert.Equal(("set", 10.0, true), (set.Op, set.Value, set.Round));
        Assert.Null(ContentPatch.Parse("nope", out string? err));
        Assert.NotNull(err);
    }

    [Fact]
    public void ATunedRun_ReplaysOnlyWithItsPatches()
    {
        var patch = new ContentPatch { Files = "enemies/*.json", Path = "stats.hp", Value = 1.5 };
        ContentSet tuned = Tuned(patch);
        var o = new BotRunOptions { Players = 1, Wave = "wave/cellblock-survive" };
        var session = new RunSession(tuned, BotRunner.SetupFor(tuned, o, 7), new RunSessionOptions { Tuning = [patch] });
        var cmds = new PlayerCommand[SimConstants.MaxPlayers];
        for (int i = 0; i < 600; i++) { BotInput.Fill(session.World, cmds); session.Step(cmds); }
        ReplayData replay = session.BuildReplay();
        Assert.Equal(patch, Assert.Single(replay.Tuning));
        Assert.True(ReplayVerifier.Verify(Tuned([.. replay.Tuning]), replay).Ok);
        Assert.False(ReplayVerifier.Verify(TestContent.Base, replay).ContentMatches);
    }

    // ---------------------------------------------------------------- live tuning

    [Fact]
    public void Tune_ScalesTheRunsDifficultyKnobs_AndReplays()
    {
        var session = new RunSession(TestContent.Base, BotRunner.SetupFor(TestContent.Base, new BotRunOptions { Players = 2, Run = "run/biome-1" }, 3));
        float baseDamage = session.World.Scaling.Difficulty.EnemyDamageMultiplier;
        ulong untuned = session.World.ComputeHash();
        Assert.True(session.Console("tune enemyDamage 0.5").Ok);
        Assert.Equal(baseDamage * 0.5f, session.World.Scaling.Difficulty.EnemyDamageMultiplier);
        Assert.NotEqual(untuned, session.World.ComputeHash()); // tuning is state
        Assert.True(session.Console("tune reviveCharges 2").Ok);
        Assert.Equal(2, session.World.Scaling.Difficulty.ReviveChargesBonus - (TestContent.Base.DefaultDifficulty?.ReviveChargesBonus ?? 0));
        Assert.True(session.Console("tune budgetMultiplier x1.3").Ok); // the JSON field name and an "x" work too
        Assert.Equal(1.3f, session.World.Tuning["budget"], 3);
        Assert.False(session.Console("tune nope 2").Ok);
        Assert.False(session.Console("tune enemyHp -1").Ok);
        Assert.Contains("enemyHp", session.Console("tune").Output);
        var cmds = new PlayerCommand[SimConstants.MaxPlayers];
        for (int i = 0; i < 300; i++) { BotInput.Fill(session.World, cmds); session.Step(cmds); }
        Assert.True(session.Console("tune enemyDamage 1").Ok); // back to neutral removes it
        Assert.False(session.World.Tuning.ContainsKey("enemyDamage"));
        for (int i = 0; i < 120; i++) { BotInput.Fill(session.World, cmds); session.Step(cmds); }
        Assert.True(ReplayVerifier.Verify(TestContent.Base, session.BuildReplay()).Ok);
        Assert.True(session.Console("tune reset").Ok);
        Assert.Empty(session.World.Tuning);
        Assert.Equal(baseDamage, session.World.Scaling.Difficulty.EnemyDamageMultiplier);
    }

    [Fact]
    public void EveryDifficultyNumber_IsALiveKnob()
    {
        int numeric = typeof(DifficultyDef).GetProperties().Count(p => (p.PropertyType == typeof(float) || p.PropertyType == typeof(int)) && p.Name != "Order");
        Assert.Equal(numeric, World.TuneKnobs.Count);
        Assert.NotNull(World.FindKnob("enemyHp"));
        Assert.True(World.FindKnob("reviveCharges")!.Additive);
    }

    // ---------------------------------------------------------------- telemetry

    private static (TelemetryReport Report, string Hash) BotRun(bool watch, int players = 2)
    {
        var o = new BotRunOptions { Players = players, Run = "run/biome-1", Profile = BotProfile.HumanNormal };
        var session = new RunSession(TestContent.Base, BotRunner.SetupFor(TestContent.Base, o, 11));
        RunTelemetry? t = watch ? new RunTelemetry(session.World) : null;
        var cmds = new PlayerCommand[SimConstants.MaxPlayers];
        while (session.World.Tick < 150 * SimConstants.TickRate && session.World.RunOutcome == RunOutcome.Running)
        {
            BotBreak.Act(session);
            BotInput.Fill(session.World, cmds, profile: o.Profile);
            session.Step(cmds);
            t?.Observe();
        }
        return (t?.Build() ?? new TelemetryReport(), session.World.ComputeHash().ToString("X16"));
    }

    [Fact]
    public void Telemetry_NeverChangesTheRun_AndCountsWhatHappened()
    {
        var (report, hash) = BotRun(watch: true);
        Assert.Equal(BotRun(watch: false).Hash, hash);
        Assert.True(report.Waves.Count >= 2, "two waves in 150 s");
        Assert.All(report.Waves.Where(w => w.Result != "ongoing"), w => Assert.True(w.Seconds > 0 && w.Kills > 0));
        Assert.Equal(2, report.PlayerStats.Count);
        foreach (PlayerStats p in report.PlayerStats)
        {
            Assert.True(p.DamageDealt > 0 && p.Kills > 0 && p.Weapons.Count > 0);
            Assert.InRange(p.Weapons.Sum(w => w.Damage) - p.DamageDealt, -p.Weapons.Count, p.Weapons.Count); // every point of damage has a weapon row (rounding aside)
            Assert.InRange(p.AimShare.Values.Sum(), 0.97f, 1.03f);
            Assert.True(p.AvgTeammateDistance >= 0); // 2P: someone to measure to
        }
        Assert.Contains(report.Timeline, e => e.Kind == "wave-start");
        Assert.Contains(report.Timeline, e => e.Kind == "wave-end");
        Assert.NotEmpty(report.Enemies);
        TelemetryReport back = TelemetryReport.FromJson(report.ToJson())!;
        Assert.Equal(report.Waves.Count, back.Waves.Count);
        Assert.Equal(report.PlayerStats[0].Weapons[0].Id, back.PlayerStats[0].Weapons[0].Id);
    }

    // ---------------------------------------------------------------- session folders and reports

    [Fact]
    public void ASession_KeepsEveryRun_AndWritesReports()
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-playtest-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            PlaytestSession s = PlaytestSession.Start(root, "test", TestContent.Base.Fingerprint);
            for (int run = 0; run < 2; run++)
            {
                var o = new BotRunOptions { Players = 1, Wave = "wave/cellblock-survive" };
                var session = new RunSession(TestContent.Base, BotRunner.SetupFor(TestContent.Base, o, (ulong)run + 1));
                var t = new RunTelemetry(session.World);
                s.BeginRun(new PlaytestRunInfo { ScenarioTitle = $"test {run}", Players = 1, Seed = (ulong)run + 1, Variant = run == 0 ? "A" : "B" });
                var cmds = new PlayerCommand[SimConstants.MaxPlayers];
                for (int i = 0; i < 400; i++) { BotInput.Fill(session.World, cmds); session.Step(cmds); t.Observe(); }
                s.Log(new PlaytestEntry { Kind = "note", Run = s.RunIndex, Tick = session.World.Tick, Wave = 0, Phase = "wave", WaveSeconds = 6.6f, Slot = 0,
                                          Tags = ["Too hard"], Rating = -1, Text = $"<swarmed> at the gate {run}", Context = new() { ["HP"] = "40/100" } });
                s.Log(new PlaytestEntry { Kind = "pulse", Run = s.RunIndex, Wave = 0, Slot = 0, Answers = new() { ["difficulty"] = "Hard", ["fun"] = "4" } });
                s.EndRun(t.Build(), session.BuildReplay());
            }
            File.AppendAllText(Path.Combine(s.Dir, "log.jsonl"), "{\"kind\":\"no"); // a torn last line (crash mid-write)
            File.WriteAllText(Path.Combine(s.Dir, "run-01.telemetry.json"), "{\"format\":1,\"wav"); // a torn telemetry file: that run reads as "no telemetry"
            Assert.True(File.Exists(Path.Combine(s.Dir, "run-01.replay.json")) && File.Exists(Path.Combine(s.Dir, "run-02.replay.json")));
            Assert.True(File.Exists(Path.Combine(s.Dir, "run-02.telemetry.json")));
            Assert.Null(TelemetryReport.Load(Path.Combine(s.Dir, "run-01.telemetry.json")));
            PlaytestReport.Session read = PlaytestReport.Read(s.Dir);
            Assert.Equal(2, read.Info.Runs.Count);
            Assert.Equal(2, read.Feedback.Count());
            Assert.Equal("B", read.Info.Runs[1].Variant);
            string html = PlaytestReport.Html(read);
            Assert.Contains("&lt;swarmed&gt; at the gate 1", html); // escaped
            Assert.Contains("<svg class=\"bars\"", html);
            string md = PlaytestReport.Markdown(read);
            Assert.Contains("Too hard", md);
            Assert.Contains("**difficulty**: Hard ×2", md);
            Assert.Contains("blind variant B", md);
            Assert.Contains("at the gate 0", PlaytestReport.Digest(root));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    // ---------------------------------------------------------------- the shipped data

    [Fact]
    public void ShippedTuningKnobs_AreValid_AndEveryOneLoadsAtAStep()
    {
        TuningDoc doc = TuningDoc.Load(Presentation("tuning.json"));
        Assert.Empty(doc.Check());
        IReadOnlyList<TuningKnobDef> knobs = doc.Expand(TestContent.Base);
        Assert.Contains(knobs, k => k.Id == "weapon:weapon/flare-pistol"); // "each" expands over the content
        Assert.Contains(knobs, k => k.Id == "enemy:enemy/crawler");
        // Every knob at a non-default step: one load with all of them at once (a patch that matches nothing fails it).
        var patches = knobs.SelectMany(k => k.PatchesFor(k.Steps.First(v => v != k.Default))).ToList();
        LoadResult r = ContentLoader.Load(TestContent.ContentRoot, null, patches);
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Empty(knobs[0].PatchesFor(knobs[0].Default)); // the default changes nothing
    }

    [Fact]
    public void ShippedPlaytest_TuningVariantsAndSurveys_Resolve()
    {
        PlaytestDoc doc = PlaytestDoc.Load(Presentation("playtest.json"));
        TuningDoc knobs = TuningDoc.Load(Presentation("tuning.json"));
        Assert.NotEmpty(doc.Pulse);
        Assert.NotEmpty(doc.NoteTags);
        Assert.All(doc.Pulse.Concat(doc.Scenarios.SelectMany(s => s.Questions)), q => Assert.InRange(q.Options.Length, 2, 7));
        Assert.Contains(doc.Scenarios, s => s.Launch.Variants.Length >= 2); // at least one blind A/B
        foreach (PlaytestScenarioDef s in doc.Scenarios)
        {
            var variants = s.Launch.Variants.Length > 0 ? s.Launch.Variants : [new PlaytestVariantDef { Id = "-" }];
            foreach (PlaytestVariantDef v in variants)
            {
                var patches = s.Launch.Tuning.Concat(v.Tuning).SelectMany(t => t.Resolve(knobs, TestContent.Base)).ToList();
                ContentSet c = patches.Count > 0 ? Tuned([.. patches]) : TestContent.Base;
                foreach (int players in new[] { 1, 2 })
                {
                    if (players == 1 && s.Players.StartsWith('2')) continue;
                    var session = new RunSession(c, s.Setup(c, players, []) with { Seed = s.Launch.Seed ?? 1 });
                    foreach (string line in s.Launch.Console.Concat(v.Console))
                        Assert.True(session.Console(line).Ok, $"{s.Id}/{v.Id} ({players}P): '{line}' failed");
                    session.Step(new PlayerCommand[SimConstants.MaxPlayers]);
                }
            }
        }
    }
}
