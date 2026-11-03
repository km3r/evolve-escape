using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

public class ReplayTests
{
    private static WorldSetup Scene(ulong seed = 7) => new()
    {
        PlayerCount = 2,
        PlayerWeapons = ["weapon/security-smg", "weapon/auto-shotgun"],
        Enemies = Enumerable.Range(0, 8).Select(i => new EnemySpawn("enemy/crawler", -7f + 2f * i, 5f)).ToArray(),
        Seed = seed,
    };

    /// <summary>Drives a session with the skeleton input (P1 walks back and forth) for <paramref name="ticks"/> ticks.</summary>
    private static RunSession Run(int ticks, WorldSetup? setup = null, RunSessionOptions? options = null, Action<int, PlayerCommand[]>? tweak = null)
    {
        var session = new RunSession(TestContent.Base, setup ?? Scene(), options);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < ticks; t++)
        {
            SkeletonInput.Fill(session.World.Tick, commands);
            tweak?.Invoke(session.World.Tick, commands);
            session.Step(commands);
        }
        return session;
    }

    [Fact]
    public void SameSeedAndCommands_GiveIdenticalHashes()
    {
        Assert.Equal(Run(600).World.ComputeHash(), Run(600).World.ComputeHash());
    }

    [Fact]
    public void RecordedReplay_ReproducesEveryCheckpoint_ThroughAFile()
    {
        RunSession session = Run(900);
        ReplayData replay = session.BuildReplay();
        string path = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N") + ".replay.json");
        ReplayFile.Save(path, replay);
        try
        {
            ReplayVerifyResult result = ReplayVerifier.Verify(TestContent.Base, ReplayFile.Load(path));
            Assert.True(result.Ok, result.ToString());
            Assert.True(result.ContentMatches);
            Assert.Equal(15, result.CheckpointsChecked); // 900 ticks / 60
            Assert.Equal(session.World.ComputeHash().ToString("X16"), result.FinalHash);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ChangingOneCommand_MakesHashesDiverge()
    {
        ReplayData replay = Run(600).BuildReplay();
        var tampered = replay with
        {
            Commands = replay.Commands.Select(c => c.Tick == 0 && c.Slot == 0 ? c with { MoveY = 1f } : c).ToList(),
        };
        ReplayVerifyResult result = ReplayVerifier.Verify(TestContent.Base, tampered);
        Assert.False(result.Ok);
        Assert.Equal(60, result.MismatchTick);
    }

    [Fact]
    public void Replay_OnlyStoresCommandChanges()
    {
        ReplayData replay = Run(600).BuildReplay();
        // 4 slots at tick 0, then P1 flips direction every 120 ticks (4 more changes in 600 ticks).
        Assert.Equal(4 + 4, replay.Commands.Count);
    }

    [Fact]
    public void Crash_WritesBundle_WhoseReplayReproducesTheStateUpToTheCrash()
    {
        string crashDir = Path.Combine(Path.GetTempPath(), "evolve-tests", "crash-" + Guid.NewGuid().ToString("N"));
        var options = new RunSessionOptions
        {
            CrashDirectory = crashDir,
            BeforeStep = tick => { if (tick == 250) throw new InvalidOperationException("injected fault"); },
        };
        var session = new RunSession(TestContent.Base, Scene(), options);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];

        var crash = Assert.Throws<SimCrashException>(() =>
        {
            for (int t = 0; t < 600; t++)
            {
                SkeletonInput.Fill(session.World.Tick, commands);
                session.Step(commands);
            }
        });

        try
        {
            Assert.Equal(250, crash.Tick);
            Assert.NotNull(crash.BundlePath);
            Assert.True(File.Exists(Path.Combine(crash.BundlePath!, "crash.log")));
            Assert.Contains("injected fault", File.ReadAllText(Path.Combine(crash.BundlePath!, "crash.log")));

            ReplayData replay = ReplayFile.Load(Path.Combine(crash.BundlePath!, "replay.json"));
            Assert.Equal(250, replay.EndTick);
            ReplayVerifyResult result = ReplayVerifier.Verify(TestContent.Base, replay);
            Assert.True(result.Ok, result.ToString());
            Assert.Equal(session.World.ComputeHash().ToString("X16"), result.FinalHash);
        }
        finally
        {
            Directory.Delete(crashDir, recursive: true);
        }
    }

    [Fact]
    public void RngStreams_AreSeededAndIndependent()
    {
        var a = new RngStreams(42);
        var b = new RngStreams(42);
        Assert.Equal(a.System(RngSystem.Spawns).NextUInt(), b.System(RngSystem.Spawns).NextUInt());

        // Drawing from Combat in 'a' must not change what Loot produces.
        a.System(RngSystem.Combat).NextUInt();
        a.System(RngSystem.Combat).NextUInt();
        Assert.Equal(b.System(RngSystem.Loot).NextUInt(), a.System(RngSystem.Loot).NextUInt());

        Assert.NotEqual(new RngStreams(1).Player(0).NextUInt(), new RngStreams(1).Player(1).NextUInt());
        Assert.NotEqual(new RngStreams(1).System(RngSystem.Spawns).NextUInt(), new RngStreams(2).System(RngSystem.Spawns).NextUInt());
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentHashes()
    {
        Assert.NotEqual(Run(60, Scene(1)).World.ComputeHash(), Run(60, Scene(2)).World.ComputeHash());
    }
}
