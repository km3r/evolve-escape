using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>0.2 Issue 3: a bot run with no progress saves its replay and names the wave; a healthy run reports nothing.</summary>
public class StuckWatchdogTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A run of two kill-quota waves that can't be won: <paramref name="enemy"/> stands still and never dies.
    /// <paramref name="away"/>: it appears too far off for the 0.5 u weapon, and the bots can't see a way to hurt it.</summary>
    private static ContentSet Endless(bool away, float hardLimit = 100f)
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 1f, range: away ? 0.1f : 30f),
            ["enemies/wall.json"] = TempContent.Enemy("wall", hp: 1e7f, extra: ",\"threatCost\":1"),
            ["registries/wave-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json")),
            ["waves/endless.json"] = "{\"id\":\"wave/endless\",\"display\":\"e\",\"type\":\"wave-type/purge\",\"params\":{\"quota\":[10]},\"hardLimitSeconds\":" + TempContentNumber(hardLimit) + ","
                + "\"spawns\":{\"pool\":[\"enemy/wall\"],\"startDelaySeconds\":0,\"minPlayerDistance\":8,\"budget\":{\"threat\":3,\"seconds\":1,\"curve\":[0,1],\"eliteChance\":0}}}",
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/endless\",\"wave/endless\"]}",
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static string TempContentNumber(float f) => f.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static BotRunOptions Options(int players, string? crashes = null) => new()
    {
        Seeds = 1, Players = players, Run = "run/r", Weapons = ["weapon/w"], BudgetMsPerTick = TestBudget.Ms, CrashDirectory = crashes,
    };

    [Theory]
    [InlineData(1, true, "nobody is fighting")]
    [InlineData(4, true, "nobody is fighting")]
    [InlineData(1, false, "though players are at it")] // they shoot it all the time: it never dies
    [InlineData(4, false, "though players are at it")]
    public void AWaveThatCantEnd_IsNamed_ItsReplaySaved_AndTheRunGoesOn(int players, bool away, string why)
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"));
        try
        {
            ContentSet content = Endless(away);
            BotRunSummary s = BotRunner.Run(content, Options(players, dir));
            BotRunResult r = s.Runs[0];
            Assert.Equal([0, 1], r.Stuck.Select(x => x.Slot)); // once per wave: the run went on to the second
            Assert.All(r.Stuck, x => { Assert.Equal("wave/endless", x.Wave); Assert.Contains(why, x.Why); Assert.Contains("PURGE", x.Why); });
            Assert.Equal(1, s.ExitCode);
            Assert.Contains("stuck at", s.ToMarkdown());
            Assert.Contains("wave/endless", s.ToMarkdown());
            foreach (StuckReport x in r.Stuck)
            {
                Assert.Contains("endless", Path.GetFileName(x.Replay!));
                ReplayData replay = ReplayFile.Load(x.Replay!);
                Assert.Equal(x.Tick, replay.EndTick); // it stops where it got stuck
                Assert.True(ReplayVerifier.Verify(content, replay).Ok);
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void AGoalThatNeverMoves_IsReported_EvenWhenTheWavesOwnLimitIsShorter()
    {
        BotRunResult r = BotRunner.Run(Endless(away: false, hardLimit: 10f), Options(1)).Runs[0];
        Assert.Equal(2, r.Stuck.Count);
        Assert.All(r.Stuck, x => { Assert.Contains("the goal never moved", x.Why); Assert.Null(x.Replay); });
    }

    [Fact]
    public void ABossThatCantBeHurt_IsReported()
    {
        // The real Warden, and a player who can only hold still and survive.
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/warden-unit", Seed = 1, PlayerWeapons = ["weapon/security-smg"] });
        s.Console("god all on");
        s.Console("drop weapon 1");
        var dog = new StuckWatchdog(s);
        for (int t = 0; t < 149 * SimConstants.TickRate && dog.Reports.Count == 0; t++) { s.Step(Idle); dog.Observe(); }
        StuckReport report = Assert.Single(dog.Reports);
        Assert.Equal("wave/warden-unit", report.Wave);
        Assert.Contains("the boss takes no damage", report.Why);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ABreakNobodyLeaves_IsReported(int players)
    {
        if (!BotPolicies.Ids.Contains("test/never-ready")) BotPolicies.Register(new NeverReady());
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 1, Players = players, Run = "run/test-3", God = true, BudgetMsPerTick = TestBudget.Ms, MaxSeconds = 40, Policies = ["test/never-ready"],
        });
        Assert.Equal("timeout", s.Runs[0].Outcome);
        StuckReport report = Assert.Single(s.Runs[0].Stuck);
        Assert.Contains("nobody leaves the break", report.Why);
        Assert.Equal(0, report.Slot); // the break after the first wave
    }

    private sealed class NeverReady : IBotPolicy
    {
        public string Id => "test/never-ready";
        public bool Answers => false;
        public void Answer(BotTurn turn) { }
        public bool Act(BotTurn turn) => false;
    }

    [Theory]
    [InlineData(1, "human-normal")]
    [InlineData(4, "human-normal")]
    [InlineData(2, "novice")]
    public void HealthyRuns_ReportNothing(int players, string profile)
    {
        // A small sample; the 50-seed sweeps at 1-4 players are in docs/qa/test-plans/0.2-rounded-set.md.
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 3, Players = players, Run = "run/biome-1", Profile = BotProfile.ByName(profile), BudgetMsPerTick = TestBudget.Ms,
        });
        Assert.Empty(s.Runs.SelectMany(r => r.Stuck));
        Assert.Equal(0, s.ExitCode);
    }

    [Fact]
    public void WatchingARun_ChangesNothing()
    {
        ulong Hash(bool watched)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 2, Run = "run/biome-1", Seed = 5, PlayerWeapons = ["weapon/security-smg", "weapon/railgun"] });
            s.Console("god all on");
            var dog = new StuckWatchdog(s);
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < 90 * SimConstants.TickRate; t++)
            {
                BotBreak.Act(s);
                BotInput.Fill(s.World, commands);
                s.Step(commands);
                if (watched) dog.Observe();
            }
            return s.World.ComputeHash();
        }
        Assert.Equal(Hash(false), Hash(true));
    }
}
