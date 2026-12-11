using System.Text.Json.Nodes;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M4 Issue 3: profile v2 (migrations, newer saves read-only), the run result and the pure profile rules.</summary>
public class ProfileV2Tests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"), "profile.json");

    private static string WriteRaw(string json)
    {
        string path = TempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
        return path;
    }

    // ---------------------------------------------------------------- migrations and versions

    [Fact]
    public void AV1Profile_MigratesToV2_AndLosesNothing()
    {
        string path = WriteRaw("""
            {"version":1,"unlocks":["weapon/flare-pistol"],"discoveredRecipes":["recipe/coilgun"],"seenWaveTypes":["wave-type/purge"],
             "researchData":37,"settings":{"audio.master":"0.5"}}
            """);
        ProfileLoadResult r = ProfileStore.Load(path, TestContent.Base);
        ProfileData p = r.Profile;
        Assert.Empty(r.Notices);
        Assert.False(r.ReadOnly);
        Assert.Equal(ProfileData.CurrentVersion, p.Version);
        Assert.Equal(["weapon/flare-pistol"], p.Unlocks);
        Assert.Equal(["recipe/coilgun"], p.DiscoveredRecipes);
        Assert.Equal(["wave-type/purge"], p.SeenWaveTypes);
        Assert.Equal(37, p.ResearchData);
        Assert.Equal(37, p.ResearchEarnedTotal); // lifetime starts at the v1 balance
        Assert.Equal("0.5", p.Settings["audio.master"]);
        Assert.Empty(p.RunHistory);

        // Round trip: saved as v2, read back equal.
        Assert.True(ProfileStore.Save(path, p));
        Assert.Equal(2, (int)JsonNode.Parse(File.ReadAllText(path))!["version"]!);
        ProfileData again = ProfileStore.Load(path, TestContent.Base).Profile;
        Assert.Equal(p.ResearchEarnedTotal, again.ResearchEarnedTotal);
        Assert.Equal(p.Unlocks, again.Unlocks);
    }

    [Fact]
    public void AV2Profile_RoundTripsEveryField()
    {
        string path = TempPath();
        var p = new ProfileData
        {
            Unlocks = ["character/overclocked"],
            ResearchData = 12,
            ResearchEarnedTotal = 140,
            NewUnlocks = ["character/overclocked"],
            Challenges = new() { ["challenge/cold-storage"] = new ChallengeRecord { Progress = new JsonObject { ["best"] = 1 } } },
            RunHistory = [new RunSummary { Date = "2026-11-14", Outcome = "lost", PlayerCount = 2, Characters = ["character/bulwark", null] }],
            RunsEnded = 7,
            RunsCleared = 2,
        };
        ProfileStore.Save(path, p);
        ProfileData q = ProfileStore.Load(path, TestContent.Base).Profile;
        Assert.Equal(140, q.ResearchEarnedTotal);
        Assert.Equal(["character/overclocked"], q.NewUnlocks);
        Assert.Equal(1, (int)q.Challenges["challenge/cold-storage"].Progress!["best"]!);
        Assert.Equal("lost", Assert.Single(q.RunHistory).Outcome);
        Assert.Equal("character/bulwark", q.RunHistory[0].Characters[0]);
        Assert.Null(q.RunHistory[0].Characters[1]);
        Assert.Equal((7, 2), (q.RunsEnded, q.RunsCleared));
    }

    [Fact]
    public void ASaveFromANewerBuild_IsReadOnly_AndNeverOverwritten()
    {
        const string newer = """{"version":99,"unlocks":["weapon/from-the-future"],"researchData":500}""";
        string path = WriteRaw(newer);
        ProfileLoadResult r = ProfileStore.Load(path, TestContent.Base);
        Assert.True(r.ReadOnly);
        Assert.Equal(500, r.Profile.ResearchData); // shown read-only (what this build can read of it)
        Assert.Contains(r.Notices, n => n.Contains("newer version"));

        Assert.False(ProfileStore.Save(path, r.Profile with { ResearchData = 1 }));
        Assert.Equal(newer, File.ReadAllText(path));
        Assert.DoesNotContain(Directory.GetFiles(Path.GetDirectoryName(path)!), f => f.Contains(".corrupt-") || f.EndsWith(".bak"));
    }

    [Fact]
    public void AMissingMigrationStep_IsTreatedAsDamage_NotACrash()
    {
        string path = WriteRaw("""{"version":0}""");
        ProfileLoadResult r = ProfileStore.Load(path, TestContent.Base);
        Assert.Contains(r.Notices, n => n.Contains("no migration from profile version 0"));
        Assert.Equal(ProfileData.CurrentVersion, r.Profile.Version);
    }

    // ---------------------------------------------------------------- run result

    private static RunSession Biome1(int players = 2)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/biome-1", Seed = 9,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        });
        return s;
    }

    private static void WinAndReady(RunSession s)
    {
        Assert.True(s.Console("wave win").Ok);
        if (!s.World.InBreak) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (s.World.IsActive(p))
            {
                if (s.World.VoteSlot >= 0) s.Act(new BreakCommand(p, "action/vote", Index: 0)); // agree, so no last call waits
                s.Act(new BreakCommand(p, "action/ready"));
            }
        s.Step(Idle);
    }

    [Fact]
    public void TheRunResult_RecordsEachSlotAndTheBuildAtItsEnd()
    {
        RunSession s = Biome1();
        s.Console("god all on");
        for (int i = 0; i < s.World.Run!.Value.WaveCount; i++) WinAndReady(s);
        RunResult r = s.BuildRunResult();
        Assert.Equal("run/biome-1", r.Run);
        Assert.Equal(RunOutcome.Cleared, r.Outcome);
        Assert.Equal(2, r.PlayerCount);
        Assert.Equal(9UL, r.Seed);
        Assert.True(r.Tainted); // "wave win" is a debug command
        Assert.Equal(7, r.Slots.Length);
        Assert.All(r.Slots, x => Assert.Equal(SlotResult.Cleared, x.Result));
        Assert.Equal("slot-role/boss", r.Slots[6].Role);
        Assert.True(r.Slots[6].Boss && r.Slots[3].Boss && !r.Slots[0].Boss); // the slot role's boss flag (N1 Issue 10)
        Assert.Equal("wave/warden-unit", r.Slots[3].Wave);
        Assert.True(r.Slots[2].Branch >= 0); // a choice slot names its branch
        PlayerBuild p1 = r.Slots[6].Players[0];
        Assert.Equal(2, r.Slots[6].Players.Length);
        Assert.Contains(p1.Weapons, wpn => wpn.Id == "weapon/security-smg");
        Assert.Equal(2, ProfileRules.BossesKilled(r));
    }

    [Fact]
    public void ALostRun_HasUnreachedSlots_WithNoBuild()
    {
        RunSession s = Biome1(1);
        WinAndReady(s);
        Assert.True(s.Console("wave lose").Ok);
        RunResult r = s.BuildRunResult();
        Assert.Equal(RunOutcome.Lost, r.Outcome);
        Assert.Equal(SlotResult.Cleared, r.Slots[0].Result);
        Assert.Equal(SlotResult.Lost, r.Slots[1].Result);
        Assert.Equal(SlotResult.NotReached, r.Slots[2].Result);
        Assert.Empty(r.Slots[2].Players);
        Assert.Equal("", r.Slots[2].Wave); // an unreached choice slot has no wave yet
    }

    [Fact]
    public void AnUntouchedSession_IsNotTainted_AndTheResultDoesntChangeTheSim()
    {
        RunSession s = Biome1(1);
        for (int t = 0; t < 120; t++) s.Step(Idle);
        ulong before = s.World.ComputeHash();
        Assert.False(s.BuildRunResult().Tainted);
        Assert.Equal(before, s.World.ComputeHash());
    }

    // ---------------------------------------------------------------- profile rules

    private static RunResult Result(RunOutcome outcome = RunOutcome.Lost, bool scenario = false, bool tainted = false) => new()
    {
        Run = "run/biome-1", Seed = 1, PlayerCount = 1, Outcome = outcome, Ticks = 6000, Characters = ["character/baseline"],
        Slots = [new SlotRecord("wave/cellblock-survive", null, SlotResult.Cleared, -1, 3000, []),
                 new SlotRecord("wave/warden-unit", "mini-boss", outcome == RunOutcome.Lost ? SlotResult.Lost : SlotResult.Cleared, -1, 3000, [], Boss: true)],
        Scenario = scenario, Tainted = tainted,
    };

    [Fact]
    public void Apply_IsPure_AndRecordsTheRun()
    {
        var p = new ProfileData { ResearchData = 5 };
        ProfileData a = ProfileRules.Apply(p, Result(RunOutcome.Cleared), "2026-11-14", TestContent.Base).Profile;
        ProfileData b = ProfileRules.Apply(p, Result(RunOutcome.Cleared), "2026-11-14", TestContent.Base).Profile;
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(a), System.Text.Json.JsonSerializer.Serialize(b));
        Assert.Equal(5, p.ResearchData); // the input is untouched
        Assert.Empty(p.RunHistory);
        Assert.Equal((1, 1), (a.RunsEnded, a.RunsCleared));
        RunSummary h = Assert.Single(a.RunHistory);
        Assert.Equal(("2026-11-14", "cleared", 2, 1), (h.Date, h.Outcome, h.SlotsCleared, h.BossesKilled));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ScenarioAndDebugRuns_LeaveTheProfileAlone(bool scenario, bool tainted) // Q-107 (a)
    {
        var p = new ProfileData { ResearchData = 5, RunsEnded = 3 };
        Assert.Same(p, ProfileRules.Apply(p, Result(scenario: scenario, tainted: tainted), "2026-11-14", TestContent.Base).Profile);
    }

    [Fact]
    public void TheHistory_KeepsTheLastRuns()
    {
        var p = new ProfileData();
        for (int i = 0; i < 25; i++) p = ProfileRules.Apply(p, Result() with { Ticks = i }, "2026-11-14", TestContent.Base).Profile;
        Assert.Equal(ProfileRules.DefaultHistoryMax, p.RunHistory.Length);
        Assert.Equal(24, p.RunHistory[^1].Ticks);
        Assert.Equal(25, p.RunsEnded); // the counter isn't capped
    }

    [Fact]
    public void AnAbandonedRun_CountsAsEnded_NotCleared()
    {
        ProfileData p = ProfileRules.Apply(new ProfileData(), Result(RunOutcome.Cleared) with { Abandoned = true }, "2026-11-14", TestContent.Base).Profile;
        Assert.Equal((1, 0), (p.RunsEnded, p.RunsCleared));
        Assert.Equal("abandoned", p.RunHistory[0].Outcome);
    }
}
