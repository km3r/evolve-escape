using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 2: runs of waves, the break between them, and break actions as recorded commands.</summary>
public class RunLoopTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static string WaveTypes => File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "wave-types.json"));

    private static ContentSet Content(string run = "{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/w\",\"wave/w\",\"wave/w\"]}")
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", damage: 0.01f),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", extra: ",\"threatCost\":1"),
            ["registries/wave-types.json"] = WaveTypes,
            ["waves/w.json"] = "{\"id\":\"wave/w\",\"display\":\"w\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":1},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"startDelaySeconds\":0,\"minPlayerDistance\":2,\"budget\":{\"threat\":0.001,\"seconds\":1,\"curve\":[0,1],\"eliteChance\":0}}}",
            ["runs/r.json"] = run,
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static RunSession Session(ContentSet content, int players = 1) =>
        new(content, new WorldSetup { PlayerCount = players, PlayerWeapons = Enumerable.Repeat("weapon/w", players).ToArray(), Run = "run/r" });

    private static void StepUntil(RunSession s, Func<World, bool> done, int max = 10 * SimConstants.TickRate)
    {
        for (int t = 0; t < max && !done(s.World); t++) s.Step(Idle);
        Assert.True(done(s.World), $"condition not reached by tick {s.World.Tick}");
    }

    [Fact]
    public void Run_GoesWaveBreakWave_AndWaitsForReady()
    {
        RunSession s = Session(Content());
        Assert.Equal(RunPhase.Wave, s.World.Run!.Value.Phase);
        StepUntil(s, w => w.InBreak);
        Assert.Equal(0, s.World.Run!.Value.WaveIndex);
        for (int t = 0; t < 120; t++) s.Step(Idle); // nobody ready: the break holds
        Assert.True(s.World.InBreak);

        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        Assert.Equal(RunPhase.Wave, s.World.Run!.Value.Phase);
        Assert.Equal(1, s.World.Run!.Value.WaveIndex);
        Assert.False(s.World.IsReady(0)); // ready resets for the next break
    }

    [Fact]
    public void LastWaveWon_EndsTheRun()
    {
        RunSession s = Session(Content("{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/w\"]}"));
        StepUntil(s, w => w.Run!.Value.Phase != RunPhase.Wave);
        Assert.Equal(RunPhase.Won, s.World.Run!.Value.Phase);
        Assert.False(s.World.InBreak);
    }

    [Fact]
    public void WaveLost_EndsTheRun()
    {
        // A wipe ends the run. Two players, so the solo second wind (SecondWindTests) doesn't apply.
        RunSession s = Session(Content(), players: 2);
        s.Step(Idle);
        s.World.DamagePlayer(0, 10_000f, -1, DamageKind.Hit);
        s.World.DamagePlayer(1, 10_000f, -1, DamageKind.Hit);
        s.Step(Idle);
        Assert.Equal(RunPhase.Lost, s.World.Run!.Value.Phase);
    }

    [Fact]
    public void WaveWon_OutPlayersReturnAtHalfHp_AndEveryoneHeals()
    {
        RunSession s = Session(Content(), players: 2);
        s.Step(Idle);
        s.World.DamagePlayer(0, 10_000f, -1, DamageKind.Hit); // P1 out, P2 hurt
        s.World.DamagePlayer(1, 40f, -1, DamageKind.Hit);
        float p2 = s.World.Hp(1), max0 = s.World.MaxHp(0), max1 = s.World.MaxHp(1);
        StepUntil(s, w => w.InBreak);
        Assert.False(s.World.IsOut(0));
        Assert.Equal(MathF.Min(max0, max0 * 0.5f + max0 * 0.25f), s.World.Hp(0), 3);
        Assert.Equal(MathF.Min(max1, p2 + max1 * 0.25f), s.World.Hp(1), 3);
    }

    [Fact]
    public void Nudge_CountsDown_ButNeverForcesTheLastPlayer()
    {
        RunSession s = Session(Content("{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/w\",\"wave/w\"],\"breakNudgeSeconds\":2}"), players: 2);
        StepUntil(s, w => w.InBreak);
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        s.Step(Idle);
        Assert.True(s.World.Run!.Value.NudgeTicksLeft > 0);
        for (int t = 0; t < 4 * SimConstants.TickRate; t++) s.Step(Idle); // well past the countdown
        Assert.True(s.World.InBreak, "Q-051: the nudge never forces");
        Assert.Equal(0, s.World.Run!.Value.NudgeTicksLeft);
        Assert.True(s.Act(new BreakCommand(1, "action/ready")).Ok);
        StepUntil(s, w => !w.InBreak, 10);
        Assert.Equal(1, s.World.Run!.Value.WaveIndex);
    }

    [Theory]
    [InlineData(0, "action/ready", "only between waves")] // during a wave
    [InlineData(0, "action/nope", "unknown action")]
    [InlineData(3, "action/ready", "no such player")]
    public void BadActions_AreRejected_WithAReason_AndChangeNothing(int slot, string action, string reason)
    {
        RunSession s = Session(Content());
        s.Step(Idle);
        ulong before = s.World.ComputeHash();
        ActionResult r = s.Act(new BreakCommand(slot, action));
        Assert.False(r.Ok);
        Assert.Contains(reason, r.Reason);
        Assert.Equal(before, s.World.ComputeHash());
        Assert.Empty(s.BuildReplay().Actions);
    }

    [Fact]
    public void EveryBreakAction_RejectsWithoutChangingState()
    {
        // Action contract: a rejected command leaves the state hash unchanged (here: commands that can't apply).
        RunSession s = Session(Content());
        StepUntil(s, w => w.InBreak);
        foreach (IBreakAction action in s.World.Content.Plugins.BreakActions)
        {
            Assert.StartsWith("action/", action.Id);
            foreach (var cmd in new[] { new BreakCommand(0, action.Id, "nope/nope", 999), new BreakCommand(0, action.Id, null, -5) })
            {
                ulong before = s.World.ComputeHash();
                if (!s.World.Act(cmd).Ok) Assert.Equal(before, s.World.ComputeHash());
            }
        }
    }

    [Fact]
    public void BreakActions_AreRecorded_AndReplayExactly()
    {
        RunSession s = Session(Content(), players: 2);
        for (int t = 0; t < 8 * SimConstants.TickRate && s.World.Run!.Value.Phase != RunPhase.Won; t++)
        {
            BotBreak.Act(s);
            s.Step(Idle);
        }
        Assert.Equal(RunPhase.Won, s.World.Run!.Value.Phase);
        ReplayData replay = s.BuildReplay();
        Assert.Equal(4, replay.Actions.Count); // 2 players × 2 breaks
        Assert.True(ReplayVerifier.Verify(s.World.Content, replay).Ok);
    }

    [Fact]
    public void ConsoleWaveWin_GoesToTheBreak_AndReplays()
    {
        RunSession s = Session(Content());
        s.Step(Idle);
        Assert.True(s.Console("wave win").Ok);
        Assert.True(s.World.InBreak);
        Assert.False(s.Console("wave win").Ok); // nothing running
        Assert.True(s.Act(new BreakCommand(0, "action/ready")).Ok);
        for (int t = 0; t < 30; t++) s.Step(Idle);
        Assert.True(s.Console("wave lose").Ok);
        Assert.Equal(RunPhase.Lost, s.World.Run!.Value.Phase);
        Assert.True(ReplayVerifier.Verify(s.World.Content, s.BuildReplay()).Ok);
    }

    [Fact]
    public void Run_Validation()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["runs/bad.json"] = "{\"id\":\"run/bad\",\"display\":\"bad\",\"waves\":[\"wave/missing\"],\"arena\":\"arena/missing\"}",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Contains("unknown wave 'wave/missing'", r.Report.ToString());
        Assert.Contains("unknown arena 'arena/missing'", r.Report.ToString());
        Assert.Throws<ArgumentException>(() => new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/test-3", Wave = "wave/cellblock-survive" }));
    }
}

/// <summary>M2 Issue 16: bots make every kind of break choice through the session.</summary>
public class BotBreakTests
{
    [Fact]
    public void Bots_TakePicks_Shop_AndReady_AllRecorded()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3", Seed = 3 });
        s.Console("give currency 200");
        s.Console("level");
        s.Console("level");
        s.Console("wave win");
        var log = new Dictionary<string, int>();
        BotBreak.Act(s, log: log);
        Assert.Empty(s.World.PendingPicks(0));
        Assert.Contains(log.Keys, k => k.StartsWith("stat "));
        Assert.Contains(log.Keys, k => k.StartsWith("mutation "));
        Assert.Contains(log.Keys, k => k.StartsWith("buy "));
        Assert.True(s.World.IsReady(0));
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok);
    }
}
