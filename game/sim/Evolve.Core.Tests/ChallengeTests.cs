using System.Text.Json.Nodes;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// M4 Issue 8: challenges as <c>challenge/…</c> plug-ins, evaluated in <see cref="ProfileRules.Apply(ProfileData, RunResult, string, ContentSet)"/>
/// from the run result only (meta-unlocks.md §3; QA TP-m4-42 to 46, 82, 83, E31).
/// </summary>
public class ChallengeTests
{
    private static ContentSet C => TestContent.SetChallenge;
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private const string Cold = "challenge/cold-storage";
    private const string Hypothermic = "mutation/hypothermic-serum";

    private static PlayerBuild Build(int slot, int cryo, bool up = true, params string[] sets) =>
        new(slot, "character/baseline", up, new SortedDictionary<string, int> { ["strain:cryo"] = cryo }, []) { ActiveSets = sets };

    /// <summary>A hand-built result (no world, no content): W1, W2, then the Warden slot with these builds.</summary>
    private static RunResult Result(SlotResult warden, params PlayerBuild[] builds) => new()
    {
        Run = "run/biome-1", Seed = 1, PlayerCount = Math.Max(1, builds.Length), Outcome = RunOutcome.Lost, Ticks = 9000,
        Characters = [.. builds.Select(b => b.Character)],
        Slots =
        [
            new SlotRecord("wave/cellblock-survive", null, SlotResult.Cleared, -1, 3000, []),
            new SlotRecord("wave/cellblock-hunt", null, SlotResult.Cleared, -1, 3000, []),
            new SlotRecord("wave/warden-unit", "mini-boss", warden, -1, 3000, builds),
        ],
    };

    private static ApplyResult Apply(ProfileData p, RunResult r) => ProfileRules.Apply(p, r, "2026-11-14", C);

    [Fact]
    public void ColdStorage_IsData_OnTheCorePlugin()
    {
        CompiledChallenge ch = C.CompiledChallenge(Cold)!;
        Assert.Equal("challenge/boss-kill-with-build", ch.Logic!.Id);
        Assert.Equal([Hypothermic], C.UnlockedBy(Cold));
        ChallengeStatus s = ChallengeRules.Status(C, new ProfileData(), Cold)!;
        Assert.Equal(("Not attempted yet", false, new ChallengeProgress(0, 2)), (s.Text, s.Attempted, s.Progress));
    }

    [Fact]
    public void MeetingIt_CompletesOnce_AndUnlocksItsReward()
    {
        ApplyResult a = Apply(new ProfileData(), Result(SlotResult.Cleared, Build(0, 1), Build(1, 2, true, "strain:cryo#2")));
        ChallengeOutcome o = Assert.Single(a.Challenges, x => x.Id == Cold);
        Assert.True(o.Completed);
        Assert.Equal(1, o.Slot); // P2 met it
        Assert.Equal([Hypothermic], o.Unlocked);
        Assert.Equal(["Hypothermic Serum unlocked"], o.Lines);
        Assert.Equal("Best: Cryo 2/2", o.Text);
        Assert.Contains(Hypothermic, a.Profile.Unlocks);
        Assert.Contains(Hypothermic, a.Profile.NewUnlocks);
        Assert.Equal((true, "2026-11-14"), (a.Profile.Challenges[Cold].Completed, a.Profile.Challenges[Cold].CompletedOn));
        Assert.Contains(Hypothermic, UnlockRules.Available(C, a.Profile)); // the next run offers it

        // Meeting it again: no second completion, card or NEW (TP-m4-45).
        ApplyResult again = Apply(a.Profile with { NewUnlocks = [] }, Result(SlotResult.Cleared, Build(0, 3, true, "strain:cryo#2")));
        Assert.DoesNotContain(again.Challenges, x => x.Id == Cold);
        Assert.Empty(again.NewUnlocks);
        Assert.Empty(again.Profile.NewUnlocks);
    }

    [Theory]
    [InlineData(SlotResult.Failed, 3, true)]   // the Warden withdrew (Cryo 3): not a kill
    [InlineData(SlotResult.Cleared, 1, false)] // killed with Cryo 1
    [InlineData(SlotResult.Lost, 2, true)]     // wiped at the Warden
    public void MissingIt_KeepsTheBestCountAtAKill(SlotResult warden, int cryo, bool setActive)
    {
        RunResult r = Result(warden, Build(0, cryo, true, setActive ? ["strain:cryo#2"] : []));
        ApplyResult a = Apply(new ProfileData(), r);
        ChallengeOutcome o = Assert.Single(a.Challenges, x => x.Id == Cold);
        Assert.False(o.Completed);
        Assert.Empty(o.Unlocked);
        int best = warden == SlotResult.Cleared ? cryo : 0;
        Assert.Equal(new ChallengeProgress(best, 2), o.After);
        Assert.Equal($"Best: Cryo {best}/2", ChallengeRules.Status(C, a.Profile, Cold)!.Text);
        Assert.DoesNotContain("failed", o.Text, StringComparison.OrdinalIgnoreCase);
        // The best is kept across runs: a later miss never lowers it.
        ApplyResult b = Apply(a.Profile, Result(SlotResult.Cleared, Build(0, 0)));
        Assert.Equal(new ChallengeProgress(best, 2), b.Challenges.Single(x => x.Id == Cold).After);
    }

    [Fact]
    public void TheSetOnlyAfterTheBoss_DoesntCount()
    {
        RunResult r = Result(SlotResult.Cleared, Build(0, 1));
        r = r with { Slots = [.. r.Slots, new SlotRecord("wave/cellblock-hold", null, SlotResult.Cleared, -1, 3000, [Build(0, 2, true, "strain:cryo#2")])] };
        Assert.False(Apply(new ProfileData(), r).Challenges.Single(x => x.Id == Cold).Completed);
    }

    [Fact]
    public void AnOutPlayer_StillHoldsTheirBuild()
    {
        ApplyResult a = Apply(new ProfileData(), Result(SlotResult.Cleared, Build(0, 0), Build(3, 2, up: false, "strain:cryo#2")));
        ChallengeOutcome o = a.Challenges.Single(x => x.Id == Cold);
        Assert.True(o.Completed);
        Assert.Equal(3, o.Slot);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ScenarioAndDebugRuns_EvaluateNothing(bool scenario, bool tainted)
    {
        var start = new ProfileData();
        ApplyResult a = Apply(start, Result(SlotResult.Cleared, Build(0, 2, true, "strain:cryo#2")) with { Scenario = scenario, Tainted = tainted });
        Assert.Same(start, a.Profile);
        Assert.Empty(a.Challenges);
    }

    [Fact]
    public void Evaluate_ReadsOnlyTheRunResult_AndNeverChangesItsState()
    {
        IChallengeLogic logic = C.CompiledChallenge(Cold)!.Logic!;
        object p = C.CompiledChallenge(Cold)!.Params!;
        var state = new JsonObject { ["best"] = 1 };
        ChallengeEvaluation e = logic.Evaluate(Result(SlotResult.Cleared, Build(2, 2, true, "strain:cryo#2")), state, p);
        Assert.Equal("{\"best\":1}", state.ToJsonString());
        Assert.Equal((true, 2, "{\"best\":2}"), (e.Completed, e.Slot, e.State!.ToJsonString()));
        Assert.Equal(new ChallengeProgress(1, 2), logic.Progress(state, p));
    }

    [Fact]
    public void ARealRun_WritesActiveSets_FromTheSetBonus_AndCompletesColdStorage()
    {
        var s = new RunSession(C, new WorldSetup { PlayerCount = 2, Run = "run/biome-1", Seed = 4, PlayerWeapons = ["weapon/security-smg", "weapon/security-smg"] });
        s.Console("god all on");
        Assert.True(s.Console("give mutation coolant-serum 2").Ok);
        Assert.True(s.Console("give mutation coolant-serum 2").Ok);
        for (int i = 0; i < 4; i++) // W1, W2, choice 1, the Warden
        {
            Assert.True(s.Console("wave win").Ok);
            if (!s.World.InBreak) break;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (s.World.IsActive(p))
                {
                    if (s.World.VoteSlot >= 0) s.Act(new BreakCommand(p, "action/vote", Index: 0));
                    s.Act(new BreakCommand(p, "action/ready"));
                }
            s.Step(Idle);
        }
        RunResult r = s.BuildRunResult() with { Tainted = false };
        SlotRecord warden = r.Slots.Single(x => x.Wave == "wave/warden-unit");
        Assert.Equal(SlotResult.Cleared, warden.Result);
        PlayerBuild p2 = warden.Players.Single(b => b.Slot == 1);
        Assert.Contains("strain:cryo#2", p2.ActiveSets);
        Assert.Empty(warden.Players.Single(b => b.Slot == 0).ActiveSets);
        ApplyResult a = Apply(new ProfileData(), r);
        Assert.Equal((true, 1), a.Challenges.Where(x => x.Id == Cold).Select(x => (x.Completed, x.Slot)).Single());
    }

    // ---------------------------------------------------------------- missing plug-ins and dormant records (Q-102)

    [Fact]
    public void AMissingPlugin_LoadsWithAWarning_KeepsProgress_AndIsntEvaluated()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["registries/unlock-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "unlock-types.json")),
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["waves/boss.json"] = """{"id":"wave/boss","display":"Boss","type":"wave-type/survive","spawns":{"pool":["enemy/x"],"perSecond":1,"maxAlive":4},"params":{"seconds":10}}""",
            ["enemies/x.json"] = TempContent.Enemy("x"),
            ["registries/wave-types.json"] = """{"waveTypes":[{"id":"wave-type/survive","display":"Survive","objective":"objective/survive"}]}""",
            ["characters/a.json"] = """{"id":"character/a","display":"A","role":"any","startingWeapons":["weapon/w"]}""",
            ["characters/b.json"] = """{"id":"character/b","display":"B","role":"any","startingWeapons":["weapon/w"],"unlock":{"type":"challenge","challenge":"challenge/gone"}}""",
            ["challenges/gone.json"] = """{"id":"challenge/gone","display":"Gone","use":"challenge/not-installed","params":{"x":1}}""",
        });
        LoadResult load = c.Load();
        Assert.True(load.Ok, load.Report.ToString());
        Assert.Contains(load.Report.Warnings, w => w.Field == "use" && w.Message.Contains("challenge/not-installed"));
        var progress = new JsonObject { ["anything"] = 3 };
        var start = new ProfileData
        {
            Challenges = new(StringComparer.Ordinal)
            {
                ["challenge/gone"] = new ChallengeRecord { Progress = progress },
                ["challenge/from-a-removed-addon"] = new ChallengeRecord { Completed = true, CompletedOn = "2026-01-01" },
            },
        };
        RunResult r = new() { Run = "run/x", Seed = 1, PlayerCount = 1, Outcome = RunOutcome.Cleared, Ticks = 10, Characters = ["character/a"],
                              Slots = [new SlotRecord("wave/boss", "boss", SlotResult.Cleared, -1, 10, [Build(0, 2, true, "strain:cryo#2")])] };
        ApplyResult a = ProfileRules.Apply(start, r, "2026-11-14", load.Content!);
        Assert.Empty(a.Challenges);
        Assert.Same(progress, a.Profile.Challenges["challenge/gone"].Progress);
        Assert.True(a.Profile.Challenges["challenge/from-a-removed-addon"].Completed);
        Assert.Equal("not available in this build", ChallengeRules.Status(load.Content!, a.Profile, "challenge/gone")!.Text);
    }

    [Fact]
    public void BadParams_AndNoUse_AreErrors()
    {
        static LoadResult With(string challenge)
        {
            using var c = new TempContent().Pack("p", new()
            {
                ["registries/unlock-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "unlock-types.json")),
                ["weapons/w.json"] = TempContent.Weapon("w"),
                ["characters/a.json"] = """{"id":"character/a","display":"A","role":"any","startingWeapons":["weapon/w"]}""",
                ["characters/b.json"] = """{"id":"character/b","display":"B","role":"any","startingWeapons":["weapon/w"],"unlock":{"type":"challenge","challenge":"challenge/c"}}""",
                ["challenges/c.json"] = challenge,
            });
            return c.Load();
        }
        Assert.Contains(With("""{"id":"challenge/c","display":"C"}""").Report.Errors, e => e.Field == "use");
        Assert.Contains(With("""{"id":"challenge/c","display":"C","use":"challenge/boss-kill-with-build","params":{"boss":"wave/nope"}}""").Report.Errors, e => e.Field == "params.boss");
        Assert.Contains(With("""{"id":"challenge/c","display":"C","use":"challenge/boss-kill-with-build","params":{"boss":"wave/nope","set":"strain:cryo"}}""").Report.Errors, e => e.Field == "params.set");
        Assert.Contains(With("""{"id":"challenge/c","display":"C","use":"challenge/boss-kill-with-build","params":{"boss":"wave/nope","count":2}}""").Report.Errors, e => e.Field == "params");
    }

    [Fact]
    public void AnAddonChallenge_LoadsAndCompletes_WithNoCodeChange()
    {
        ContentSet c = AddonContent.Set;
        CompiledChallenge echo = c.CompiledChallenge("challenge/echo-hunt")!;
        Assert.NotNull(echo.Logic);
        RunResult r = new() { Run = "run/x", Seed = 1, PlayerCount = 1, Outcome = RunOutcome.Lost, Ticks = 10, Characters = [null],
                              Slots = [new SlotRecord("wave/sonic-cull", null, SlotResult.Cleared, -1, 10, [Build(0, 0)])] };
        ApplyResult a = ProfileRules.Apply(new ProfileData(), r, "2026-11-14", c);
        ChallengeOutcome o = a.Challenges.Single(x => x.Id == "challenge/echo-hunt");
        Assert.True(o.Completed);
        Assert.Equal(["item/sonic-amp"], o.Unlocked);
        Assert.Contains("item/sonic-amp", UnlockRules.Available(c, a.Profile));
    }

    // ---------------------------------------------------------------- debug (G21, E31) and the UI queries

    [Fact]
    public void DebugComplete_Grants_Reset_NeverRevokes_AndCompletingAgainGrantsNothing()
    {
        var (ok, p, _) = ProfileConsole.Execute(C, new ProfileData(), $"challenge complete {Cold}")!.Value;
        Assert.True(ok);
        Assert.True(p.Challenges[Cold].Completed);
        Assert.Contains(Hypothermic, p.Unlocks);
        (ok, p, _) = ProfileConsole.Execute(C, p with { NewUnlocks = [] }, $"challenge reset {Cold}")!.Value;
        Assert.True(ok);
        Assert.False(p.Challenges.ContainsKey(Cold));
        Assert.Contains(Hypothermic, p.Unlocks); // never revokes
        ApplyResult a = Apply(p, Result(SlotResult.Cleared, Build(0, 2, true, "strain:cryo#2")));
        ChallengeOutcome o = a.Challenges.Single(x => x.Id == Cold);
        Assert.True(o.Completed);
        Assert.Empty(o.Unlocked); // nothing new: no card, no NEW
        Assert.Empty(a.Profile.NewUnlocks);
        (ok, p, _) = ProfileConsole.Execute(C, a.Profile, $"lock {Hypothermic}")!.Value;
        Assert.True(ok);
        Assert.DoesNotContain(Hypothermic, p.Unlocks); // lock relocks
        Assert.False(ProfileConsole.Execute(C, p, "challenge complete challenge/nope")!.Value.Ok);
        Assert.False(ProfileConsole.Execute(C, p, "challenge finish x")!.Value.Ok);
        Assert.Contains("challenge complete", ProfileConsole.Usage);
    }

    [Fact]
    public void Highlights_PutCompletionsFirst_ThenChangedProgress()
    {
        ChallengeOutcome O(string id, bool done, int before, int after) => new(id, id, done, -1, [], [], new(before, 2), new(after, 2), "");
        Assert.Equal(["b"], ChallengeRules.Highlights([O("a", false, 0, 1), O("b", true, 1, 2)], 1).Select(x => x.Id));
        Assert.Equal(["a"], ChallengeRules.Highlights([O("a", false, 0, 1), O("b", false, 1, 1)], 2).Select(x => x.Id));
        Assert.Equal(["b", "a"], ChallengeRules.Highlights([O("a", false, 0, 0), O("b", false, 1, 1)], 2).Select(x => x.Id));
    }

    [Fact]
    public void SelectsUnlockBox_ShowsTheChallengeProgress()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["registries/unlock-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "unlock-types.json")),
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["enemies/x.json"] = TempContent.Enemy("x"),
            ["registries/wave-types.json"] = """{"waveTypes":[{"id":"wave-type/survive","display":"Survive","objective":"objective/survive"}]}""",
            ["waves/boss.json"] = """{"id":"wave/boss","display":"Boss","type":"wave-type/survive","spawns":{"pool":["enemy/x"],"perSecond":1,"maxAlive":4},"params":{"seconds":10}}""",
            ["characters/a.json"] = """{"id":"character/a","display":"A","role":"any","startingWeapons":["weapon/w"]}""",
            ["characters/b.json"] = """{"id":"character/b","display":"B","role":"any","startingWeapons":["weapon/w"],"unlock":{"type":"challenge","challenge":"challenge/c"}}""",
            ["challenges/c.json"] = """{"id":"challenge/c","display":"Steady","description":"Kill it with Cryo 2.","use":"challenge/boss-kill-with-build","params":{"boss":"wave/boss","set":"strain:cryo#2"},"progressText":"Best: Cryo {current}/{target}"}""",
        });
        LoadResult load = c.Load();
        Assert.True(load.Ok, load.Report.ToString());
        UnlockCondition u = UnlockRules.Condition(load.Content!, "character/b", new ProfileData())!;
        Assert.Equal(("CHALLENGE", "Steady", "Not attempted yet", -1f, "Kill it with Cryo 2."), (u.Kind, u.Line, u.Detail, u.Progress, u.Condition));
        var p = new ProfileData { Challenges = new(StringComparer.Ordinal) { ["challenge/c"] = new ChallengeRecord { Progress = new JsonObject { ["best"] = 1 } } } };
        u = UnlockRules.Condition(load.Content!, "character/b", p)!;
        Assert.Equal(("Best: Cryo 1/2", 0.5f), (u.Detail, u.Progress));
    }
}
