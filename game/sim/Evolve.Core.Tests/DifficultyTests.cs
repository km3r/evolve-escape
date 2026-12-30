using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// The difficulties, steps of the ladder since Q-230 (M4 Issue 4; QA plan TP-m4-12 to TP-m4-21, E17). The registry, the
/// one <see cref="RunScaling"/> object, the knobs where they apply, telegraph floors, replays, add-ons and the lint. Expected
/// values come from the data: the numbers are tuned there. What a step opens and closes: <see cref="LadderTests"/>.
/// </summary>
public class DifficultyTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static ContentSet C => TestContent.Base;

    private static string Id(string name) => C.Difficulties.First(d => d.Display == name).Id;
    private static RunScaling Scaling(string name, int players = 1) => RunScaling.Resolve(C, players, Id(name));
    private static DifficultyDef Row(string name) => C.Difficulty(Id(name))!;

    // ---------------------------------------------------------------- registry

    [Fact]
    public void Registry_SortsByOrder_WithNormalAsTheDefault()
    {
        Assert.Equal(["Easy", "Normal", "Hard", "Ascension 1", "Ascension 2", "Ascension 3", "Ascension 4", "Ascension 5"], C.Difficulties.Select(d => d.Display));
        Assert.Equal("Normal", C.DefaultDifficulty!.Display);
        Assert.Same(C.DefaultDifficulty, C.Difficulty(C.DefaultDifficulty.Id));
        Assert.Null(C.Difficulty("difficulty/missing"));
        Assert.All(C.Difficulties, d => Assert.False(string.IsNullOrEmpty(d.Description)));
    }

    [Fact]
    public void NoDifficulty_IsNeutral_AndAnUnknownOneThrows()
    {
        var w = new World(C, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        Assert.Null(w.DifficultyId);
        foreach ((string field, Func<DifficultyDef, double> value, double neutral, _) in Knobs) Assert.True(value(w.Scaling.Difficulty) == neutral, field);
        Assert.Throws<ArgumentException>(() => new World(C, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Difficulty = "difficulty/missing" }));
    }

    // ---------------------------------------------------------------- each difficulty changes its knobs and nothing else

    /// <summary>Each knob's field on <see cref="DifficultyDef"/>, its neutral value, and a probe of what the sim resolves.</summary>
    private static readonly (string Field, Func<DifficultyDef, double> Value, double Neutral, Func<RunScaling, double> Probe)[] Knobs =
    [
        ("budgetMultiplier", d => d.BudgetMultiplier, 1, s => s.Budget([1f, 1.6f, 2.1f, 2.6f]) + s.BudgetCount(20)),
        ("enemyHpMultiplier", d => d.EnemyHpMultiplier, 1, s => s.EnemyHp(1.1f)),
        ("enemyDamageMultiplier", d => d.EnemyDamageMultiplier, 1, s => s.EnemyDamage(10f)),
        ("eliteChanceMultiplier", d => d.EliteChanceMultiplier, 1, s => s.EliteChance(0.04f, [1f, 1.15f, 1.3f, 1.45f])),
        ("eliteSpeedMultiplier", d => d.EliteSpeedMultiplier, 1, s => s.EliteSpeed(3f, 5.4f)),
        ("telegraphMultiplier", d => d.TelegraphMultiplier, 1, s => s.AttackTelegraph(36) + s.SpawnMarker(30) + s.Warning(90)),
        ("reviveChargesBonus", d => d.ReviveChargesBonus, 0, s => s.ReviveCharges([1, 2, 3, 4])),
        ("healDropMultiplier", d => d.HealDropMultiplier, 1, s => s.HealChance(0.012f) + s.HealMaxPerWave(3)),
        ("bossHpMultiplier", d => d.BossHpMultiplier, 1, s => s.BossHp([1f, 1.8f, 2.6f, 3.3f])),
        ("objectiveHpMultiplier", d => d.ObjectiveHpMultiplier, 1, s => s.ObjectiveHp(400f)),
        ("xpPerKillMultiplier", d => d.XpPerKillMultiplier, 1, s => s.XpPerKill([1f, 0.63f, 0.48f, 0.38f])),
        ("currencyPerKillMultiplier", d => d.CurrencyPerKillMultiplier, 1, s => s.CurrencyPerKill([1f, 1.25f, 1.43f, 1.54f])),
    ];

    [Fact]
    public void EachDifficulty_ChangesExactlyItsKnobs()
    {
        RunScaling plain = RunScaling.Resolve(C, 1, null);
        foreach (DifficultyDef row in C.Difficulties)
        {
            DifficultyDef d = row with { BudgetByPlayers = [1f, 1f, 1f, 1f], EnemyDamageByPlayers = [1f, 1f, 1f, 1f] }; // team sizes are in LadderTests
            RunScaling s = plain.With(d);
            foreach ((string field, Func<DifficultyDef, double> value, double neutral, Func<RunScaling, double> probe) in Knobs)
            {
                bool set = value(d) != neutral;
                bool changed = probe(s) != probe(plain);
                Assert.True(set == changed, $"{d.Id}.{field}: set {set}, but the resolved value {(changed ? "changed" : "did not change")}");
            }
        }
    }

    [Fact]
    public void Easy_And_Hard_ResolveTheSpecValues()
    {
        DifficultyDef e = Row("Easy"), h = Row("Hard");
        RunScaling easy = Scaling("Easy"), hard = Scaling("Hard"), normal = Scaling("Normal");
        float easyBudget = e.BudgetMultiplier * e.BudgetByPlayers[0];
        Assert.Equal(easyBudget, easy.Budget([1f, 1.6f, 2.1f, 2.6f]), 4);
        Assert.Equal(1.6f * h.BudgetMultiplier * h.BudgetByPlayers[1], Scaling("Hard", 2).Budget([1f, 1.6f, 2.1f, 2.6f]), 4); // wave × step × team size
        Assert.Equal((int)MathF.Round(20 * easyBudget, MidpointRounding.AwayFromZero), easy.BudgetCount(20)); // Purge quota and minAlive: rounded, min 1
        Assert.Equal(1, easy.BudgetCount(1));
        Assert.Equal(0, easy.BudgetCount(0)); // no escorts stays none
        Assert.Equal(10f * e.EnemyDamageMultiplier * e.EnemyDamageByPlayers[0], easy.EnemyDamage(10f), 4);
        Assert.Equal(10f * h.EnemyDamageMultiplier * h.EnemyDamageByPlayers[0], hard.EnemyDamage(10f), 4);
        Assert.Equal(1f, hard.EnemyHp(1f), 4); // Hard enemyHpMultiplier 1.0 since the 2026-11-14 balance pass
        Assert.Equal(0.06f, hard.EliteChance(0.04f, [1f, 1f, 1f, 1f]), 4);
        Assert.Equal(0.03f, easy.EliteChance(0.04f, [1f, 1f, 1f, 1f]), 4);
        Assert.Equal(0.25f, hard.EliteChance(0.2f, [1f, 1f, 1f, 1f]), 4); // clamps at 0.25
        Assert.Equal(0.5f, hard.EliteChance(0.5f, [1f, 1f, 1f, 1f]), 4); // a chance already above the clamp isn't lowered
        Assert.Equal(3.45f, hard.EliteSpeed(3f, 5.4f), 4);
        Assert.Equal(5.4f, hard.EliteSpeed(5f, 5.4f), 4); // clamps at enemySpeedCap
        Assert.Equal(3f, normal.EliteSpeed(3f, 5.4f));
        Assert.Equal([2, 3, 4, 5], Enumerable.Range(1, 4).Select(n => Scaling("Easy", n).ReviveCharges([1, 2, 3, 4])));
        Assert.Equal([1, 2, 3, 4], Enumerable.Range(1, 4).Select(n => Scaling("Hard", n).ReviveCharges([1, 2, 3, 4])));
        Assert.Equal([3, 5, 5, 6], new[] { 2, 3, 3, 4 }.Select(easy.HealMaxPerWave)); // rounded up
        Assert.Equal(0.018f, easy.HealChance(0.012f), 5);
        Assert.Equal(1.8f * e.BossHpMultiplier, Scaling("Easy", 2).BossHp([1f, 1.8f, 2.6f, 3.3f]), 4);
        Assert.Equal(3.3f * h.BossHpMultiplier, Scaling("Hard", 4).BossHp([1f, 1.8f, 2.6f, 3.3f]), 4);
        Assert.Equal(400f * e.ObjectiveHpMultiplier, easy.ObjectiveHp(400f), 3);
        Assert.Equal(e.XpPerKillMultiplier / e.BudgetByPlayers[0], easy.XpPerKill([1f, 0.63f, 0.48f, 0.38f]), 4);
        Assert.Equal(1.54f * h.CurrencyPerKillMultiplier / h.BudgetByPlayers[3], Scaling("Hard", 4).CurrencyPerKill([1f, 1.25f, 1.43f, 1.54f]), 4);
    }

    [Fact]
    public void Telegraphs_Easy_MatchTheSpecTable()
    {
        RunScaling easy = Scaling("Easy");
        // Guard and Sentry 30 → 36, Lunger 36 → 44, Brute 42 → 51, AI sweep 40 → 48, purge ring 36 → 44, Escape warning 90 → 108.
        Assert.Equal([36, 44, 51, 48, 44], new[] { 30, 36, 42, 40, 36 }.Select(easy.AttackTelegraph));
        Assert.Equal(108, easy.Warning(90));
        Assert.Equal(36, easy.SpawnMarker(30));
        Assert.Equal(36, Scaling("Hard").AttackTelegraph(36)); // Normal and Hard ×1.0
    }

    // ---------------------------------------------------------------- the knobs in a live world

    private static World Scene(string difficulty, int players = 1, string? wave = null, EnemySpawn[]? enemies = null)
    {
        var w = new World(C, new WorldSetup
        {
            PlayerCount = players, Seed = 5, Wave = wave, Difficulty = Id(difficulty), Enemies = enemies ?? [],
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        });
        return w;
    }

    [Theory]
    [InlineData("Easy", 44)]
    [InlineData("Normal", 36)]
    [InlineData("Hard", 36)]
    public void ALungersWindup_ScalesWithTheDifficulty(string difficulty, int expected)
    {
        World w = Scene(difficulty, enemies: [new EnemySpawn("enemy/lunger", 3f, 0f)]);
        w.SetGodMode(0, true);
        TestSteps.Until(w, () => w.Telegraphs.Length > 0, 600, "the lunger telegraphs");
        TelegraphState t = w.Telegraphs[0];
        Assert.Equal(expected, t.ImpactTick - t.StartTick);
    }

    [Theory]
    [InlineData("Easy")]
    [InlineData("Hard")]
    public void ContactDamage_ScalesWithTheDifficulty(string difficulty)
    {
        float Lost(string d)
        {
            World w = Scene(d, enemies: [new EnemySpawn("enemy/crawler", 0.5f, 0f)]);
            float before = w.Hp(0);
            TestSteps.Until(w, () => w.Hp(0) < before, 300, "a crawler touches the player");
            return before - w.Hp(0);
        }
        Assert.Equal(Lost("Normal") * Scaling(difficulty).EnemyDamage(1f) / Scaling("Normal").EnemyDamage(1f), Lost(difficulty), 2);
    }

    [Theory]
    [InlineData("Easy")]
    [InlineData("Hard")]
    public void BossHp_ScalesWithTheDifficulty_OnTopOfThePlayerCount(string difficulty)
    {
        float BossMax(string d, int players)
        {
            World w = Scene(d, players, "wave/warden-unit");
            w.Step(Idle);
            return w.BossBar!.Value.MaxHp;
        }
        float mult = Row(difficulty).BossHpMultiplier / Row("Normal").BossHpMultiplier;
        Assert.Equal(BossMax("Normal", 1) * mult, BossMax(difficulty, 1), 0);
        Assert.Equal(BossMax("Normal", 4) * mult, BossMax(difficulty, 4), 0);
    }

    [Theory]
    [InlineData("Easy")]
    [InlineData("Hard")]
    public void VentHp_ScalesWithObjectiveHp(string difficulty)
    {
        float VentMax(string d)
        {
            World w = Scene(d, 2, "wave/cellblock-lockdown");
            TestSteps.Until(w, () => w.MarkedTargets.Count > 0, 600, "the vents spawn");
            int id = w.MarkedTargets[0];
            return w.Enemies.ToArray().First(e => e.Id == id).MaxHp;
        }
        Assert.Equal(VentMax("Normal") * Row(difficulty).ObjectiveHpMultiplier / Row("Normal").ObjectiveHpMultiplier, VentMax(difficulty), 1);
    }

    [Fact]
    public void PurgeQuota_FollowsTheBudget()
    {
        string Text(string d)
        {
            World w = Scene(d, 1, "wave/cellblock-purge");
            w.Step(Idle);
            return w.Wave!.Value.Text;
        }
        var wave = (PurgeParams)C.Wave("wave/cellblock-purge").ObjectiveParams;
        int q = PurgeObjective.QuotaFor(wave, 1);
        Assert.Contains($"/ {Scaling("Normal").BudgetCount(q)}", Text("Normal"));
        Assert.Contains($"/ {Scaling("Easy").BudgetCount(q)}", Text("Easy"));
        Assert.Contains($"/ {Scaling("Hard").BudgetCount(q)}", Text("Hard"));
    }

    [Fact]
    public void SpawnedEnemies_GetTheEnemyHpMultiplier()
    {
        // Hard has enemyHpMultiplier 1.0 since the 2026-11-14 balance pass, so an add-on mode carries a non-neutral value.
        using var temp = WithAddon(Difficulty("difficulty/spongy", "Spongy", 40, "\"enemyHpMultiplier\": 1.1"));
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 1, Seed = 5, Wave = "wave/cellblock-survive", Difficulty = "difficulty/spongy", PlayerWeapons = ["weapon/security-smg"] });
        w.SetGodMode(0, true);
        TestSteps.Until(w, () => w.Enemies.Length > 0, 1200, "the wave spawns");
        WaveBudgetDef b = C.Wave("wave/cellblock-survive").Def.Spawns.Budget!;
        foreach (EnemyState e in w.Enemies)
        {
            float expected = C.EnemyList[e.Def].Stats.Hp * b.EnemyHpMultiplier[0] * 1.1f * (e.Elite >= 0 ? C.Combat.EliteHpMultiplier : 1f);
            Assert.Equal(expected, e.MaxHp, 2);
        }
    }

    [Theory]
    [InlineData("Easy", 1, 2)]
    [InlineData("Easy", 4, 5)]
    [InlineData("Normal", 1, 1)]
    [InlineData("Hard", 4, 4)]
    public void RevivePool_AddsTheBonus(string difficulty, int players, int expected) =>
        Assert.Equal(expected, Scene(difficulty, players).ReviveCharges);

    // ---------------------------------------------------------------- telegraph floors at every difficulty (E17)

    [Fact]
    public void NoTelegraph_DropsBelowItsFloor_AtAnyDifficulty()
    {
        using var temp = WithAddon(Difficulty("difficulty/frantic", "Frantic", 40, "\"telegraphMultiplier\": 0.5"));
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Contains(r.Report.Warnings, i => i.Field.Contains("telegraphMultiplier") && i.Message.Contains("clamped"));
        foreach (ContentSet content in new[] { C, r.Content! })
            foreach (DifficultyDef d in content.Difficulties)
            {
                RunScaling s = RunScaling.Resolve(content, 1, d.Id);
                for (int e = 0; e < content.EnemyList.Count; e++)
                    foreach (Enemies.CompiledBehaviour cb in content.EnemyBehaviours(e))
                        foreach (int windup in cb.Behaviour.WindupTicks(cb.Params))
                        {
                            Assert.True(s.AttackTelegraph(windup) >= content.Combat.TelegraphFloorTicks, $"{d.Id}: {content.EnemyList[e].Id} wind-up {windup}");
                            if (d.TelegraphMultiplier >= 1f) Assert.True(s.AttackTelegraph(windup) >= windup);
                        }
                foreach (CompiledWave wave in content.WaveList)
                {
                    int marker = wave.Def.Spawns.SpawnMarkerTicks;
                    if (marker >= content.Combat.TelegraphFloorTicks) Assert.True(s.SpawnMarker(marker) >= content.Combat.TelegraphFloorTicks, $"{d.Id}: {wave.Def.Id} marker");
                    if (wave.ObjectiveParams is EscapeParams ep) Assert.True(s.Warning(ep.WarningTicks) >= RunScaling.WarningFloorTicks, $"{d.Id}: {wave.Def.Id} warning");
                }
            }
        Assert.Equal(24, RunScaling.Resolve(r.Content!, 1, "difficulty/frantic").AttackTelegraph(30)); // 15 → the floor
    }

    [Fact]
    public void AnEarlierEscapeWarning_NeverMovesTheSeal()
    {
        int SealTick(string d)
        {
            World w = Scene(d, 1, "wave/cellblock-escape");
            w.SetGodMode(0, true);
            TestSteps.Until(w, () => w.FeatureAreas(EngineFeatures.Gas, warned: false).Count > 0, 60 * 60, "the first seal");
            return w.Tick;
        }
        int WarnTick(string d)
        {
            World w = Scene(d, 1, "wave/cellblock-escape");
            w.SetGodMode(0, true);
            TestSteps.Until(w, () => w.FeatureAreas(EngineFeatures.Gas, warned: true).Count > 0, 60 * 60, "the first warning");
            return w.Tick;
        }
        Assert.Equal(SealTick("Normal"), SealTick("Easy"));
        Assert.Equal(WarnTick("Normal") - 18, WarnTick("Easy")); // 90 → 108 f: starts 18 f earlier
    }

    // ---------------------------------------------------------------- replays and run results

    [Fact]
    public void AReplay_RecordsAndReplaysItsDifficulty()
    {
        var setup = new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 9, Difficulty = Id("Hard"), PlayerWeapons = ["weapon/security-smg"] };
        RunSession session = new RunSession(C, setup).SkipPrep();
        session.Console("god all on");
        for (int t = 0; t < 900; t++) session.Step(Idle);
        string path = Path.Combine(Path.GetTempPath(), "evolve-tests", $"difficulty-{Guid.NewGuid():N}.replay.json");
        ReplayFile.Save(path, session.BuildReplay());
        try
        {
            ReplayData loaded = ReplayFile.Load(path);
            Assert.Equal(Id("Hard"), loaded.Setup.Difficulty);
            ReplayVerifyResult result = ReplayVerifier.Verify(C, loaded);
            Assert.True(result.Ok, result.ToString());
            Assert.Equal(Id("Hard"), session.World.BuildRunResult().Difficulty);
            // The same seed without a difficulty plays differently.
            RunSession normal = new RunSession(C, setup with { Difficulty = null }).SkipPrep();
            normal.Console("god all on");
            for (int t = 0; t < 900; t++) normal.Step(Idle);
            Assert.NotEqual(session.World.ComputeHash(), normal.World.ComputeHash());
            Assert.Null(normal.World.BuildRunResult().Difficulty);
        }
        finally { File.Delete(path); }
    }

    // ---------------------------------------------------------------- add-on packs

    private static string Difficulty(string id, string display, int order, string extra = "", bool isDefault = false) =>
        $"{{\"id\":\"{id}\",\"display\":\"{display}\",\"description\":\"An add-on mode.\",\"order\":{order}" +
        (isDefault ? ",\"default\":true" : "") + (extra.Length > 0 ? "," + extra : "") + "}";

    /// <summary>The real base content plus a pack with only <c>registries/difficulties.json</c>.</summary>
    private static TempContent WithAddon(params string[] rows)
    {
        var temp = new TempContent();
        CopyDir(Path.Combine(TestContent.ContentRoot, "base"), Path.Combine(temp.Root, "base"));
        string pack = Path.Combine(temp.Root, "addon-modes");
        Directory.CreateDirectory(Path.Combine(pack, "registries"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), "{\"id\":\"addon-modes\",\"version\":\"0.0.1\",\"contentFormat\":1,\"dependsOn\":[\"base\"]}");
        File.WriteAllText(Path.Combine(pack, "registries", "difficulties.json"), $"{{\"difficulties\":[{string.Join(",", rows)}]}}");
        File.WriteAllText(Path.Combine(temp.Root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"addon-modes\"]}");
        return temp;
    }

    private static void CopyDir(string from, string to)
    {
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest);
        }
    }

    [Fact]
    public void AnAddonDifficulty_LoadsAndIsPickable_WithNoCodeChanges()
    {
        using var temp = WithAddon(Difficulty("difficulty/nightmare", "Nightmare", 90, "\"budgetMultiplier\": 1.6, \"enemyDamageMultiplier\": 1.5"));
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        ContentSet c = r.Content!;
        Assert.Equal([.. C.Difficulties.Select(d => d.Display), "Nightmare"], c.Difficulties.Select(d => d.Display));
        // Select steps to it (sorted by order, no wrap) and the run plays it.
        var select = new SelectState(c);
        Assert.Equal("NORMAL", select.Difficulty);
        while (select.CanStepDifficulty(+1)) Assert.True(select.StepDifficulty(+1, 0));
        Assert.Equal("NIGHTMARE", select.Difficulty);
        Assert.False(select.StepDifficulty(+1, 0)); // the end: no wrap
        var w = new World(c, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-survive", Seed = 3, Difficulty = select.DifficultyId, PlayerWeapons = ["weapon/security-smg"] });
        for (int t = 0; t < 600; t++) w.Step(Idle);
        Assert.Equal(1.6f, w.Scaling.Budget([1f, 1f, 1f, 1f]), 4);
    }

    [Fact]
    public void AnAddon_ReplacesARowByItsId()
    {
        using var temp = WithAddon(Difficulty("difficulty/easy", "Easy+", 10, "\"budgetMultiplier\": 0.5"));
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Equal(C.Difficulties.Count, r.Content!.Difficulties.Count);
        DifficultyDef easy = r.Content.Difficulty("difficulty/easy")!;
        Assert.Equal("Easy+", easy.Display);
        Assert.Equal(1f, easy.EnemyDamageMultiplier); // the whole row is replaced: unlisted knobs are neutral
    }

    // ---------------------------------------------------------------- loader validation (TP-m4-21)

    [Theory]
    [InlineData("{\"id\":\"difficulty/two\",\"display\":\"Two\",\"order\":40,\"default\":true}", "exactly one")]
    [InlineData("{\"id\":\"difficulty/zero\",\"display\":\"Zero\",\"order\":40,\"budgetMultiplier\":0}", "budgetMultiplier")]
    [InlineData("{\"id\":\"difficulty/neg\",\"display\":\"Neg\",\"order\":40,\"bossHpMultiplier\":-1}", "bossHpMultiplier")]
    [InlineData("{\"id\":\"difficulty/long\",\"display\":\"Much Too Long Name\",\"order\":40}", "display")]
    [InlineData("{\"id\":\"difficulty/x\",\"display\":\"X\",\"order\":40,\"spicy\":true}", "spicy")]
    [InlineData("{\"id\":\"difficulty/dead\",\"display\":\"Dead\",\"order\":40,\"reviveChargesBonus\":-2}", "reviveChargesBonus")]
    [InlineData("{\"id\":\"mode/wrong\",\"display\":\"Wrong\",\"order\":40}", "id")]
    [InlineData("{\"id\":\"difficulty/half\",\"display\":\"Half\",\"order\":40,\"reviveChargesBonus\":0.5}", "reviveChargesBonus")]
    public void BrokenDifficulties_AreLoadErrors(string row, string field)
    {
        using var temp = WithAddon(row);
        LoadResult r = temp.Load();
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, i => (i.Field + " " + i.Message).Contains(field));
    }

    [Fact]
    public void Lint_Warns_OnOrderTies_OutOfRangeValues_AndClamps()
    {
        using var temp = WithAddon(
            Difficulty("difficulty/tie", "Tie", 30, "\"eliteChanceMultiplier\": 10, \"eliteSpeedMultiplier\": 2, \"researchMultiplier\": 0"));
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString()); // warnings only; a ×0 research practice mode is allowed
        string warnings = string.Join("\n", r.Report.Warnings.Select(i => i.Field + " " + i.Message));
        Assert.Contains("order 30", warnings);
        Assert.Contains("outside 0.25-4", warnings);
        Assert.Contains("elite chance clamps", warnings);
        Assert.Contains("enemySpeedCap", warnings);
    }

    // ---------------------------------------------------------------- bot sweep

    [Theory]
    [InlineData("Easy", 1)]
    [InlineData("Normal", 2)]
    [InlineData("Hard", 4)]
    public void ABotSweep_PlaysBiome1_WithNoCrash(string difficulty, int players)
    {
        BotRunSummary s = BotRunner.Run(C, new BotRunOptions
        {
            Seeds = 2, Players = players, Run = "run/biome-1", Difficulty = Id(difficulty), BudgetMsPerTick = TestBudget.Ms, Weapons = null,
            Character = C.CharacterList.First(ch => C.StartsUnlocked(ch.Id)).Id,
        });
        Assert.All(s.Runs, r => Assert.False(r.Crashed, r.Error));
    }
}
