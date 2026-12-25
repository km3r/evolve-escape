using System.Text.Json;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Encounters.Patterns;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 8 (ADR-0004 §2–§4, §9; the Warden spike): the pattern runner, its pieces, targets, channels and encounter
/// verbs, the validator, and the pattern Warden against the legacy C# one.
/// </summary>
public class PatternTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    // ---------------------------------------------------------------- the Warden port (as coded, Q-176 (b))

    [Fact]
    public void TheWarden_IsPatterned_InBase()
    {
        ContentSet c = TestContent.Base;
        CompiledPattern p = c.EnemyPattern(c.EnemyIndex("enemy/warden-unit"))!;
        Assert.Equal(["charge", "sweep"], p.AttackNames);
        Assert.Equal(3, p.Phases.Length);
        Assert.Equal([45, 45, 30], p.Phases.Select(ph => ph.GapFrames));
        Assert.Empty(c.EnemyBehaviours(c.EnemyIndex("enemy/warden-unit")));
    }

    /// <summary>The bar's strongest form: the same seeds give the same clears, kills and kill time, tick for tick.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ThePatternWarden_PlaysTheSameFights_AsTheLegacyOne(int players)
    {
        var o = new BotRunOptions { Seeds = 3, Players = players, Wave = "wave/warden-unit", God = true, Jobs = 3, BudgetMsPerTick = TestBudget.Ms };
        BotRunSummary legacy = BotRunner.Run(TestContent.Base, o), pattern = BotRunner.Run(TestContent.WardenPattern, o);
        for (int i = 0; i < o.Seeds; i++)
        {
            Assert.Equal(legacy.Runs[i].Outcome, pattern.Runs[i].Outcome);
            Assert.Equal(legacy.Runs[i].GameSeconds, pattern.Runs[i].GameSeconds);
            Assert.Equal(legacy.Runs[i].Kills, pattern.Runs[i].Kills);
            Assert.Equal(legacy.Runs[i].BossPhaseSeconds, pattern.Runs[i].BossPhaseSeconds);
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(4, 3)]
    public void Pods_FollowThePlayersUpAtTheDeploy(int up, int pods)
    {
        foreach (bool pattern in new[] { false, true })
        {
            ContentSet c = TestContent.Warden(pattern);
            var w = new World(c, new WorldSetup { PlayerCount = 4, Wave = "wave/warden-unit", Seed = 12, PlayerWeapons = Enumerable.Repeat("weapon/security-smg", 4).ToArray() });
            for (int p = 0; p < 4; p++) w.SetGodMode(p, true);
            for (int p = up; p < 4; p++) w.SetPlayerOut(p, true);
            int sentry = c.EnemyIndex("enemy/sentry"), seen = 0;
            for (int t = 0; t < 120; t++)
            {
                w.Step(Idle);
                seen = Math.Max(seen, w.SpawnMarkers.ToArray().Count(m => m.Enemy == sentry) + w.Enemies.ToArray().Count(e => e.Def == sentry && !e.Dead));
            }
            Assert.True(pods == seen, $"{(pattern ? "pattern" : "legacy")}: A = {up} deployed {seen}");
        }
    }

    [Fact]
    public void Overheat_SetsTheVulnAndJammedChannels_AsCoded()
    {
        var w = new World(TestContent.WardenPattern, new WorldSetup { PlayerCount = 1, Wave = "wave/warden-unit", Seed = 12, PlayerWeapons = ["weapon/security-smg"] });
        w.SetGodMode(0, true);
        bool vuln = false, jammed = false, jammedWithOverheat = false;
        for (int t = 0; t < 40 * SimConstants.TickRate && !jammedWithOverheat; t++)
        {
            w.Step(Idle);
            if (w.BossBar is not BossBarView bar) continue;
            float v = w.BossChannel(bar.EnemyId, "channel/vuln"), j = w.BossChannel(bar.EnemyId, "channel/jammed");
            vuln |= v > 0f;
            jammed |= j > 0f;
            jammedWithOverheat |= j > 0f && MathF.Abs(v - 0.25f) < 1e-4f; // the Overheat window (+25%) also leans (Q-176 (b))
            Assert.Equal(bar.Phase, w.BossChannel(bar.EnemyId, "channel/phase"));
        }
        Assert.True(vuln && jammed && jammedWithOverheat, $"vuln {vuln}, jammed {jammed}, jammed during Overheat {jammedWithOverheat}");
    }

    [Fact]
    public void ThePatternWarden_ReplaysBitForBit()
    {
        var s = new Replay.RunSession(TestContent.WardenPattern, new WorldSetup { PlayerCount = 2, Wave = "wave/warden-unit", Seed = 8, PlayerWeapons = ["weapon/security-smg", "weapon/railgun"] });
        s.Console("god all on");
        var cmds = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 40 * SimConstants.TickRate; t++) { Bots.BotInput.Fill(s.World, cmds); s.Step(cmds); }
        Replay.ReplayVerifyResult v = Replay.ReplayVerifier.Verify(TestContent.WardenPattern, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }

    // ---------------------------------------------------------------- the runner: clocks, gaps, onEnter (§2 contract)

    private const string TestCue = "cue/test-attack";

    private static string Attack(int value, int frames) =>
        $$"""{ "steps": [ { "do": [ { "verb": "verb/play-cue", "cue": "{{TestCue}}", "value": {{value}} } ] }, { "wait": { "frames": {{frames}} } } ] }""";

    /// <summary>A content root: base + a pack with a test boss (its <c>boss</c> block given) and a wave that plays it.</summary>
    private static LoadResult LoadBoss(string bossBlock, string extraEnemy = "", PluginRegistry? plugins = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "pattern-" + Guid.NewGuid().ToString("N"));
        TestContent.CopyDir(Path.Combine(TestContent.ContentRoot, "base"), Path.Combine(root, "base"));
        string pack = Path.Combine(root, "t");
        Directory.CreateDirectory(Path.Combine(pack, "enemies"));
        Directory.CreateDirectory(Path.Combine(pack, "waves"));
        Directory.CreateDirectory(Path.Combine(pack, "registries"));
        File.WriteAllText(Path.Combine(pack, "pack.json"), """{"id":"t","version":"0.0.1","contentFormat":1,"dependsOn":["base"]}""");
        File.WriteAllText(Path.Combine(pack, "registries", "cues.json"), $$"""{"cues":[{"id":"{{TestCue}}","description":"test: an attack started; value = which"}]}""");
        File.WriteAllText(Path.Combine(pack, "enemies", "test-boss.json"), $$"""
            { "id": "enemy/test-boss", "display": "Test boss", "tags": ["enemy:boss"], "threatCost": 0,
              "stats": { "hp": 5000, "moveSpeed": 0, "radius": 1.2 }{{extraEnemy}}, "boss": {{bossBlock}} }
            """);
        File.WriteAllText(Path.Combine(pack, "waves", "test-boss.json"), """
            { "id": "wave/test-boss", "display": "Test boss", "type": "wave-type/boss", "params": { "boss": "enemy/test-boss", "at": [0, 4] },
              "spawns": { "pool": ["enemy/crawler"], "perSecond": 0.01, "maxAlive": 1, "startDelaySeconds": 500 }, "hardLimitSeconds": 300 }
            """);
        File.WriteAllText(Path.Combine(root, "manifest.json"), """{"format":1,"packs":["base","t"]}""");
        return ContentLoader.Load(root, plugins ?? PluginRegistry.CreateDefault());
    }

    private static ContentSet Boss(string bossBlock)
    {
        LoadResult r = LoadBoss(bossBlock);
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    /// <summary>The (tick, value) of every test cue in the first <paramref name="ticks"/> ticks (one god player far away).</summary>
    private static List<(int Tick, int Value)> Cues(ContentSet c, int ticks)
    {
        var w = new World(c, new WorldSetup { PlayerCount = 1, Wave = "wave/test-boss", Seed = 5, PlayerWeapons = ["weapon/security-smg"] });
        w.SetGodMode(0, true);
        int cue = c.CueIndex(TestCue);
        var seen = new List<(int, int)>();
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Cue && e.Flags == cue) seen.Add((w.Tick, (int)e.Amount));
        }
        return seen;
    }

    private static string OnePhase(string attacks, string phaseExtra = "") => $$"""
        { "breatherTicks": 60, "hpByPlayers": [1, 1, 1, 1],
          "attacks": { "a": {{Attack(1, 20)}}, "b": {{Attack(2, 20)}}, "c": {{Attack(3, 20)}}, "d": {{Attack(4, 20)}} },
          "phases": [ { "fromHp": 1.0, "idle": "hold", "gapFrames": 10, "pick": "priority", "usesAttackToken": false{{phaseExtra}}, "attacks": {{attacks}} } ] }
        """;

    [Fact]
    public void Clocks_DueOnTheSameTick_RunInListOrder_EachAfterThePreviousAttackAndItsGap()
    {
        ContentSet c = Boss(OnePhase("""
            [ { "attack": "a", "everySeconds": 2 }, { "attack": "b", "everySeconds": 2 }, { "attack": "c", "everySeconds": 2 } ]
            """));
        List<(int Tick, int Value)> cues = Cues(c, 240);
        Assert.Equal([1, 2, 3], cues.Take(3).Select(x => x.Value));
        Assert.True(cues[1].Tick - cues[0].Tick >= 20 + 10, $"b at {cues[1].Tick}, a at {cues[0].Tick}: after a's 20 f and the 10 f gap");
        Assert.True(cues[2].Tick - cues[1].Tick >= 30);
    }

    [Fact]
    public void AClockThatComesDueMidAttack_Waits_AndASharedClockResetsForBoth()
    {
        // a (no clock) holds 20 f; b's 0.25 s clock comes due during it and waits; c and d share clock "k": d never follows c at once.
        ContentSet c = Boss($$"""
            { "breatherTicks": 60, "hpByPlayers": [1, 1, 1, 1],
              "attacks": { "a": {{Attack(1, 40)}}, "b": {{Attack(2, 5)}}, "c": {{Attack(3, 5)}}, "d": {{Attack(4, 5)}} },
              "phases": [ { "fromHp": 1.0, "idle": "hold", "gapFrames": 0, "pick": "priority", "usesAttackToken": false,
                "attacks": [ { "attack": "b", "everySeconds": 0.25 }, { "attack": "c", "everySeconds": 2, "clock": "k" },
                             { "attack": "d", "everySeconds": 2, "clock": "k" }, { "attack": "a" } ] } ] }
            """);
        List<(int Tick, int Value)> cues = Cues(c, 600);
        Assert.Equal(1, cues[0].Value); // nothing due at first: a
        Assert.Equal(2, cues[1].Value); // b came due during a: right after it
        Assert.Equal(cues[0].Tick + 40 + 1, cues[1].Tick); // a's 40 f, a 0 f gap, the pick on the next tick
        for (int i = 1; i < cues.Count; i++) Assert.False(cues[i - 1].Value == 3 && cues[i].Value == 4, "d shares c's clock, so it was reset");
        Assert.Contains(cues, x => x.Value == 3);
        Assert.DoesNotContain(cues, x => x.Value == 4); // c is first in list order whenever "k" is due
    }

    [Fact]
    public void ResetAtEnd_CountsFromTheAttacksEnd_AndALockoutIsAWaitStep()
    {
        ContentSet c = Boss($$"""
            { "breatherTicks": 60, "hpByPlayers": [1, 1, 1, 1],
              "attacks": { "a": {{Attack(1, 120)}}, "b": {{Attack(2, 5)}} },
              "phases": [ { "fromHp": 1.0, "idle": "hold", "gapFrames": 0, "pick": "priority", "usesAttackToken": false,
                "attacks": [ { "attack": "a", "everySeconds": 1, "resetAt": "end" }, { "attack": "b" } ] } ] }
            """);
        List<(int Tick, int Value)> cues = Cues(c, 500);
        int[] aTicks = [.. cues.Where(x => x.Value == 1).Select(x => x.Tick)];
        Assert.True(aTicks.Length >= 2);
        Assert.True(aTicks[1] - aTicks[0] >= 120 + 60, $"a every 1 s from its end (a lasts 120 f, a lockout): {string.Join(",", aTicks)}");
        foreach ((int tick, int value) in cues.Where(x => x.Value == 2))
            Assert.False(aTicks.Any(a => tick > a && tick < a + 120), "nothing starts during a's 120 f lockout");
    }

    [Fact]
    public void OnEnter_RunsOnce_BeforeAnyPick_WithoutAToken()
    {
        ContentSet c = Boss($$"""
            { "breatherTicks": 60, "hpByPlayers": [1, 1, 1, 1],
              "attacks": { "a": {{Attack(1, 30)}} },
              "fragments": { "hello": [ { "do": [ { "verb": "verb/play-cue", "cue": "{{TestCue}}", "value": 9 } ] }, { "wait": { "frames": 15 } } ] },
              "phases": [ { "fromHp": 1.0, "idle": "hold", "gapFrames": 10, "pick": "priority", "onEnter": [ { "ref": "hello" } ], "usesAttackToken": false,
                            "attacks": [ { "attack": "a" } ] } ] }
            """);
        List<(int Tick, int Value)> cues = Cues(c, 200);
        Assert.Equal(9, cues[0].Value);
        Assert.Single(cues, x => x.Value == 9);
        Assert.Equal(cues[0].Tick + 15 + 10 + 1, cues[1].Tick); // its wait, then the gap, then the pick
    }

    [Fact]
    public void Weighted_DrawsFromTheEnemyAiStream_AndRepeatRunsItsSteps()
    {
        ContentSet c = Boss($$"""
            { "breatherTicks": 60, "hpByPlayers": [1, 1, 1, 1],
              "attacks": { "a": { "steps": [ { "repeat": { "times": 3, "steps": [ { "do": [ { "verb": "verb/play-cue", "cue": "{{TestCue}}", "value": 1 } ] }, { "wait": { "frames": 5 } } ] } } ] },
                           "b": {{Attack(2, 5)}} },
              "phases": [ { "fromHp": 1.0, "idle": "hold", "gapFrames": 5, "pick": "weighted", "usesAttackToken": false,
                            "attacks": [ { "attack": "a", "weight": 1 }, { "attack": "b", "weight": 1 } ] } ] }
            """);
        List<(int Tick, int Value)> one = Cues(c, 900), two = Cues(c, 900);
        Assert.Equal(one, two); // deterministic
        Assert.Contains(one, x => x.Value == 1);
        Assert.Contains(one, x => x.Value == 2);
        int first = one.FindIndex(x => x.Value == 1);
        Assert.True(first + 2 < one.Count);
        Assert.Equal([1, 1, 1], one.Skip(first).Take(3).Select(x => x.Value)); // a's repeat plays its cue 3 times per use
        Assert.Equal(5, one[first + 1].Tick - one[first].Tick); // do, wait 5, and the next pass starts on the tick the wait ends
    }

    // ---------------------------------------------------------------- validation (§9)

    private static string Warden(Func<string, string> edit) =>
        edit(File.ReadAllText(Path.Combine(TestContent.ContentRoot, "..", "sim", "Evolve.Core.Tests", "Fixtures", "warden-pattern", "enemies", "warden-unit.json")).Replace("\r\n", "\n"));

    private static LoadResult LoadWarden(string json)
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "pattern-bad-" + Guid.NewGuid().ToString("N"));
        TestContent.CopyDir(Path.Combine(TestContent.ContentRoot, "base"), Path.Combine(root, "base"));
        TestContent.CopyDir(Path.Combine(TestContent.ContentRoot, "..", "sim", "Evolve.Core.Tests", "Fixtures", "warden-pattern"), Path.Combine(root, "warden-pattern"));
        File.WriteAllText(Path.Combine(root, "warden-pattern", "enemies", "warden-unit.json"), json);
        File.WriteAllText(Path.Combine(root, "manifest.json"), """{"format":1,"packs":["base","warden-pattern"]}""");
        return ContentLoader.Load(root);
    }

    [Theory]
    [InlineData("\"windupFrames\": 36", "\"windupFrames\": 20", "telegraph floor")]                     // a telegraph step under 24 f
    [InlineData("\"windupFrames\": 45", "\"windupFrames\": 12", "telegraph floor")]                     // a piece wind-up under 24 f
    [InlineData("\"shape\": \"circle\"", "\"shape\": \"star\"", "shape table")]                         // vfx-language §2
    [InlineData("\"cover\": [", "\"pillar\": [", "no outcome 'pillar'")]                               // on keys = declared outcomes
    [InlineData("{ \"ref\": \"deploy\" }", "{ \"ref\": \"depoly\" }", "unknown fragment")]             // refs resolve
    [InlineData("\"beams\": { \"byPhase\": [1, 1, 2] }", "\"beams\": { \"byPhase\": [1, 2] }", "one per phase")] // adaptive lengths
    [InlineData("\"count\": { \"byUp\": [1, 2, 3, 3] }", "\"count\": { \"byUp\": [1, 2, 3] }", "1-4 players")]
    [InlineData("\"idle\": \"behaviour/chase\", \"gapFrames\": 30", "\"idle\": { \"use\": \"behaviour/lunge\", \"params\": { \"windupTicks\": 30, \"damage\": 5, \"kind\": \"hit\" } }, \"gapFrames\": 30", "movement only")]
    [InlineData("\"channels\": [\"channel/vuln\", \"channel/jammed\"]", "\"channels\": [\"channel/vuln\"]", "isn't one of this boss's channels")]
    [InlineData("\"channels\": [\"channel/vuln\", \"channel/jammed\"]", "\"channels\": [\"channel/vuln\", \"channel/jamed\"]", "unknown channel")]
    [InlineData("\"chainTarget\": \"target/spread\"", "\"chainTarget\": \"target/sprad\"", "unknown target selector")]
    [InlineData("\"piece/ram-charge\"", "\"piece/charge\"", "unknown piece")]
    [InlineData("\"verb\": \"verb/spawn-enemy\"", "\"verb\": \"verb/area-damage\"", "player effects only")] // a player verb in a pattern
    [InlineData("\"pick\": \"priority\",\n        \"attacks\": [ { \"attack\": \"sweep\"", "\"pick\": \"priority\",\n        \"attacks\": [ { \"attack\": \"swep\"", "unknown attack")]
    public void TheValidator_RejectsABadPattern(string from, string to, string message)
    {
        string json = Warden(s => s);
        Assert.Contains(from, json);
        LoadResult r = LoadWarden(json.Replace(from, to));
        Assert.False(r.Ok);
        Assert.Contains(r.Report.Errors, e => e.Message.Contains(message) && e.File.Contains("warden-unit.json"));
    }

    [Fact]
    public void TheValidator_RejectsARefCycle_AndABadDirector()
    {
        string json = Warden(s => s.Replace("\"deploy\": [", "\"loop\": [ { \"ref\": \"loop\" } ],\n      \"deploy\": [ { \"ref\": \"loop\" },"));
        Assert.Contains(LoadWarden(json).Report.Errors, e => e.Message.Contains("cycle"));
        json = Warden(s => s.Replace("\"breatherTicks\": 120,", "\"breatherTicks\": 120, \"director\": [ { \"use\": \"piece/sweep-beam\" } ],"));
        Assert.Contains(LoadWarden(json).Report.Errors, e => e.Message.Contains("unknown director piece") && e.Message.Contains("attack piece"));
        json = Warden(s => s.Replace("\"breatherTicks\": 120,", "\"breatherTicks\": 120, \"director\": [ { \"use\": \"piece/occupied-sector-spawns\", \"params\": { \"vents\": [[1, 2]] }, \"on\": { \"spawned\": [] } } ],"));
        Assert.Contains(LoadWarden(json).Report.Errors, e => e.Message.Contains("no outcome 'spawned'"));
    }

    [Fact]
    public void AnEncounterVerb_InAPlayerEffect_FailsValidation()
    {
        using var t = new TempContent();
        t.Pack("base", new Dictionary<string, string>
        {
            ["weapons/pod-gun.json"] = TempContent.Weapon("pod-gun", extra: ", \"effects\": [ { \"on\": \"trigger:on-hit\", \"do\": [ { \"verb\": \"verb/spawn-enemy\", \"enemy\": \"enemy/x\" } ] } ]"),
            ["enemies/x.json"] = TempContent.Enemy("x"),
        });
        LoadResult r = t.Load();
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("boss patterns only"));
    }

    // ---------------------------------------------------------------- pieces and targets (contracts)

    [Fact]
    public void Pieces_RejectUnknownParams_ValidateWithoutThrowing_AndMeetTheFloor()
    {
        PluginRegistry plugins = PluginRegistry.CreateDefault();
        var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };
        foreach (IPatternPiece piece in plugins.Pieces)
        {
            Assert.Matches("^piece/[a-z0-9-]+$", piece.Id);
            Assert.DoesNotContain("warden", piece.Id); // generic: never named by a boss (§3 lint)
            Assert.DoesNotContain("lockdown", piece.Id);
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("{\"bogus\":1}", piece.ParamsType, json));
            object p = JsonSerializer.Deserialize("{}", piece.ParamsType, json)!;
            var report = new ValidationReport();
            piece.Validate(p, ParamValidation.Standalone(TestContent.Base, report));
            Assert.All(piece.WindupTicks(p), w => Assert.True(w >= TestContent.Base.Combat.TelegraphFloorTicks, $"{piece.Id}: {w}"));
            Assert.NotEmpty(piece.Outcomes);
        }
        foreach (string id in new[] { "target/nearest", "target/not-last", "target/spread" }) Assert.True(plugins.TryGetTarget(id, out _), id);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void TheLastPhasesChains_CoverDifferentPlayers(int players)
    {
        // Phase 3: chains of 2 (target/spread): the two links of one chain go at different players while 2+ are up.
        var w = new World(TestContent.WardenPattern, new WorldSetup { PlayerCount = players, Wave = "wave/warden-unit", Seed = 12,
                                                                    PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.Step(Idle);
        int boss = w.BossBar!.Value.EnemyId;
        for (int k = 0; k < 2; k++) { w.DamageEnemyForTest(boss, 1e6f); for (int t = 0; t < 125; t++) w.Step(Idle); }
        Assert.Equal(2, w.BossBar!.Value.Phase);
        float[][] spots = [[-10f, -6f], [10f, -6f], [-10f, 6f], [10f, 6f]];
        var seen = new HashSet<int>();
        var lanes = new List<(int Tick, int Player)>();
        for (int t = 0; t < 40 * SimConstants.TickRate; t++)
        {
            for (int p = 0; p < players; p++) w.SetPlayerPosition(p, spots[p][0], spots[p][1]);
            w.Step(Idle);
            foreach (TelegraphState tg in w.Telegraphs)
            {
                if (tg.EnemyId != boss || tg.Shape != TelegraphShape.Line || tg.Width < 1.5f || !seen.Add(tg.Id)) continue;
                int best = -1;
                float bestDot = 0.9f;
                for (int p = 0; p < players; p++)
                {
                    float dx = spots[p][0] - tg.X, dy = spots[p][1] - tg.Y, d = MathF.Sqrt(dx * dx + dy * dy);
                    float dot = d < 1e-3f ? 0f : (dx * tg.DirX + dy * tg.DirY) / d;
                    if (dot > bestDot) (best, bestDot) = (p, dot);
                }
                if (best >= 0) lanes.Add((w.Tick, best));
            }
        }
        Assert.True(lanes.Count >= 4, $"{lanes.Count} lanes");
        for (int i = 1; i < lanes.Count; i++) Assert.NotEqual(lanes[i - 1].Player, lanes[i].Player);
    }
}
