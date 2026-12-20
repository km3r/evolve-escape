using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M0 Issues 11 and 12: bot runs, the golden hash, waves, and the debug console through replays.</summary>
public class RunnerTests
{
    // ---------------------------------------------------------------- bot runner

    [Fact]
    public void FiveSeeds_AllComplete_ExitZero()
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions { Seeds = 5, Players = 4, BudgetMsPerTick = TestBudget.Ms });
        Assert.Equal(0, s.ExitCode);
        Assert.Equal([1UL, 2, 3, 4, 5], s.Runs.Select(r => r.Seed));
        Assert.All(s.Runs, r => Assert.Contains(r.Outcome, new[] { "success", "failed" })); // bots may lose; runs must finish
        Assert.All(s.Runs, r => Assert.True(r.Kills > 0));
        Assert.Contains("RUN PASS", s.ToMarkdown());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AnyPlayerCount_Works(int players)
    {
        // Player counts, not speed: a huge tick budget keeps the parallel test suite's load from failing this (p99 > 50 ms).
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions { Seeds = 1, Players = players, BudgetMsPerTick = 10_000 });
        Assert.Equal(0, s.ExitCode);
    }

    [Fact]
    public void CrashInOneRun_ExitsNonZero_AndNamesTheSeed()
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions
        {
            Seeds = 4,
            Players = 2,
            BudgetMsPerTick = TestBudget.Ms,
            BeforeStep = (seed, tick) =>
            {
                if (seed == 3 && tick == 100) throw new InvalidOperationException("injected fault");
            },
        });
        Assert.Equal(3, s.ExitCode);
        BotRunResult crashed = Assert.Single(s.Runs, r => r.Crashed);
        Assert.Equal(3UL, crashed.Seed);
        Assert.Contains("injected fault", crashed.Error);
        Assert.Contains(s.Problems, p => p.StartsWith("seed 3 crashed"));
        Assert.Equal(3, s.Runs.Count(r => !r.Crashed && r.GameSeconds > 0)); // the other seeds still ran
    }

    [Fact]
    public void BudgetBreach_ExitsOne()
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions { Seeds = 1, Players = 1, BudgetMsPerTick = 0 });
        Assert.Equal(1, s.ExitCode);
        Assert.Contains(s.Problems, p => p.Contains("budget"));
    }

    [Fact]
    public void GoldenScenario_MatchesStoredHash()
    {
        string file = Path.Combine(TestContent.ContentRoot, "..", "tools", "golden-hash.txt");
        string expected = File.ReadAllText(file).Trim();
        string actual = GoldenScenario.Hash(TestContent.Base);
        Assert.True(expected == actual,
            $"golden hash changed: expected {expected}, actual {actual}. If the sim or base content changed on purpose, run: evolve-runner golden --update");
    }

    [Fact]
    public void SurviveWave_SpawnsFromThePool_AndSucceedsOnTime()
    {
        var w = new World(TestContent.Base, BotRunner.SetupFor(TestContent.Base, new BotRunOptions { Players = 1, Wave = "wave/placeholder-survive" }, 9));
        w.SetGodMode(0, true); // this test is about wave timing and spawning, not survival
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        while (w.Wave!.Value.Status == ObjectiveStatus.Running && w.Tick < 100 * SimConstants.TickRate)
        {
            Bots.BotInput.Fill(w, commands);
            w.Step(commands);
        }
        WaveView wave = w.Wave!.Value;
        Assert.Equal(ObjectiveStatus.Success, wave.Status);
        Assert.Equal(30 * SimConstants.TickRate, wave.ElapsedTicks);
        Assert.True(wave.Spawned > 0);
        Assert.All(w.Enemies.ToArray(), e => Assert.Equal("enemy/crawler", w.EnemyDefId(e.Def)));
    }

    [Fact]
    public void Wave_FailsWhenEveryoneIsOut()
    {
        var w = new World(TestContent.Base, BotRunner.SetupFor(TestContent.Base, new BotRunOptions { Players = 1 }, 9));
        w.SetPlayerOut(0, true);
        w.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        Assert.Equal(ObjectiveStatus.Failed, w.Wave!.Value.Status);
    }

    // ---------------------------------------------------------------- debug console

    private static RunSession Session(int players = 1) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(), Seed = 5 });

    [Fact]
    public void Spawn20Crawlers_ExistNextTick()
    {
        RunSession s = Session();
        DebugResult r = s.Console("spawn crawler 20");
        Assert.True(r.Ok, r.Output);
        s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        Assert.Equal(20, s.World.Enemies.Length);
    }

    [Fact]
    public void GiveWeapon_GodMode_Seed()
    {
        RunSession s = Session(players: 2);
        Assert.True(s.Console("give weapon flare-pistol 2").Ok);
        Assert.Equal("weapon/flare-pistol", s.World.WeaponId(1, 1)); // added to P2's second slot
        Assert.True(s.Console("give item ballistics-chip").Ok);
        Assert.True(s.Console("god").Ok);
        Assert.True(s.World.IsGod(0));
        Assert.True(s.Console("god all off").Ok);
        Assert.False(s.World.IsGod(0));
        Assert.Contains("seed 5", s.Console("seed").Output);
        Assert.True(s.Console("seed 77").Ok);
        Assert.Equal(77UL, s.World.Rng.Seed);
    }

    [Theory]
    [InlineData("fly away")]
    [InlineData("spawn dragon 3")]
    [InlineData("spawn crawler -2")]
    [InlineData("spawn crawler 3 1")]
    [InlineData("give weapon laser")]
    [InlineData("give weapon flare-pistol 4")]
    [InlineData("god 9")]
    [InlineData("seed banana")]
    public void BadCommands_PrintUsage_AndChangeNothing(string line)
    {
        RunSession s = Session();
        ulong before = s.World.ComputeHash();
        DebugResult r = s.Console(line);
        Assert.False(r.Ok);
        Assert.Contains("commands:", r.Output);
        Assert.Equal(before, s.World.ComputeHash());
        Assert.Empty(s.BuildReplay().Console);
    }

    [Fact]
    public void ConsoleCommands_AreRecorded_AndReplay()
    {
        RunSession s = Session();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 200; t++)
        {
            if (t == 30) s.Console("spawn crawler 8");
            if (t == 90) s.Console("give weapon flare-pistol");
            if (t == 120) s.Console("seed 42");
            SkeletonInput.Fill(s.World.Tick, commands);
            s.Step(commands);
        }
        ReplayData replay = s.BuildReplay();
        Assert.Equal(["spawn crawler 8", "give weapon flare-pistol", "seed 42"], replay.Console.Select(c => c.Line));
        Assert.Equal([30, 90, 120], replay.Console.Select(c => c.Tick));

        // Round-trip through the file format too.
        string path = Path.Combine(Path.GetTempPath(), $"evolve-console-{Guid.NewGuid():N}.json");
        ReplayFile.Save(path, replay);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, ReplayFile.Load(path));
        File.Delete(path);
        Assert.True(v.Ok, v.ToString());
        Assert.Equal(s.World.ComputeHash().ToString("X16"), v.FinalHash);
    }
}

/// <summary>M2 Issue 18: the economy simulator.</summary>
public class EconomySimTests
{
    private static readonly EconomyOptions Small = new() { Seeds = 2, Players = [1, 2] };

    [Fact]
    public void Rows_AddUp_AndAreDeterministic()
    {
        var a = EconomySim.Run(TestContent.ContentRoot, Small);
        var b = EconomySim.Run(TestContent.ContentRoot, Small);
        Assert.NotEmpty(a);
        Assert.Equal(a, b);
        Assert.All(a, r => Assert.Equal(r.Left, r.Earned - r.Spent));
        Assert.Contains(a, r => r.Players == 2 && r.Player == 2);
    }

    [Fact]
    public void Sweep_ChangesOnlyItsParameter_AndShowsInTheReport()
    {
        var o = Small with { Players = [1], Sweep = new EconomySweep("progression.currencyPerThreat", [0.25, 1.0]) };
        var rows = EconomySim.Run(TestContent.ContentRoot, o);
        double Income(string setting) => rows.Where(r => r.Setting == setting && r.Wave == 1).Average(r => r.Earned);
        Assert.True(Income("progression.currencyPerThreat=1") > Income("progression.currencyPerThreat=0.25"));
        string md = EconomySim.ToMarkdown(rows, o);
        Assert.Contains("progression.currencyPerThreat=0.25", md);
        Assert.Contains("First T2 weapon", md);
        Assert.StartsWith("setting,players,seed,wave", EconomySim.ToCsv(rows));
    }

    [Fact]
    public void Apply_RejectsUnknownPaths()
    {
        ContentSet c = ContentLoader.Load(TestContent.ContentRoot).Content!;
        Assert.Throws<ArgumentException>(() => EconomySim.Apply(c, "progression.nope", 1));
        Assert.Throws<ArgumentException>(() => EconomySim.Apply(c, "combat.dashDistance", 1));
        EconomySim.Apply(c, "progression.rerolls.step", 0.9);
        Assert.Equal(0.9f, c.Progression.Rerolls.Step, 3);
    }
}
