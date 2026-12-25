using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>N1 Issue 2: every play session keeps its own replay and a run summary; nothing is overwritten; a cap prunes the oldest.</summary>
public class ReplayArchiveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "evolve-tests", "archive-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static RunSession Play(int players, ulong seed, int ticks, string? character = null)
    {
        var setup = new WorldSetup
        {
            PlayerCount = players,
            PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
            Run = "run/biome-1",
            Seed = seed,
        };
        if (character != null) setup = setup with { PlayerWeapons = [], PlayerCharacters = Enumerable.Repeat(character, players).ToArray() };
        var session = new RunSession(TestContent.Base, setup);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < ticks; t++)
        {
            SkeletonInput.Fill(session.World.Tick, commands);
            session.Step(commands);
        }
        return session;
    }

    [Fact]
    public void ALockedLastFile_CostsNothingButTheCopy()
    {
        Directory.CreateDirectory(_dir);
        using var held = new FileStream(Path.Combine(_dir, ReplayArchive.LastFile), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        ReplayArchive.Save(_dir, "a", Play(1, 3, 60), DateTime.UtcNow, keep: 100);
        Assert.True(File.Exists(Path.Combine(_dir, "a" + ReplayArchive.ReplaySuffix)));
        Assert.Equal(1, ReplayArchive.LoadSummary(Path.Combine(_dir, "a" + ReplayArchive.SummarySuffix)).PlayerCount);
    }

    [Fact]
    public void ThreeRunsInARow_LeaveThreeReplaysAndThreeSummaries_EachVerifies()
    {
        var at = new DateTime(2026, 11, 24, 15, 30, 12);
        for (int i = 0; i < 3; i++)
        {
            RunSession s = Play(players: i + 1, seed: (ulong)(10 + i), ticks: 300);
            // Same second for all three: the stems still differ, so no run overwrites another.
            string stem = ReplayArchive.FreeStem(_dir, ReplayArchive.Stamp(at));
            ReplayArchive.Save(_dir, stem, s, at.ToUniversalTime(), keep: 100);
        }

        IReadOnlyList<string> stems = ReplayArchive.Stems(_dir);
        Assert.Equal(["2026-11-24_153012", "2026-11-24_153012-2", "2026-11-24_153012-3"], stems);
        Assert.True(File.Exists(Path.Combine(_dir, ReplayArchive.LastFile)));
        for (int i = 0; i < 3; i++)
        {
            ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, ReplayFile.Load(Path.Combine(_dir, stems[i] + ReplayArchive.ReplaySuffix)));
            Assert.True(v.Ok, v.ToString());
            ReplaySummary sum = ReplayArchive.LoadSummary(Path.Combine(_dir, stems[i] + ReplayArchive.SummarySuffix));
            Assert.Equal(i + 1, sum.PlayerCount);
            Assert.Equal(stems[i] + ReplayArchive.ReplaySuffix, sum.Replay);
            Assert.Equal(TestContent.Base.Fingerprint, sum.ContentFingerprint);
            Assert.Equal("run/biome-1", sum.Run);
            Assert.Equal("running", sum.Result);
            Assert.Equal(1, sum.WaveReached);
            Assert.True(sum.WaveCount > 1);
            Assert.Equal(300, sum.Ticks);
            Assert.NotNull(sum.RunResult);
            Assert.Equal(i + 1, sum.RunResult!.Characters.Length);
        }
    }

    [Fact]
    public void SavingTheSameSessionAgain_RewritesOnlyItsOwnPair()
    {
        RunSession s = Play(1, 3, 120);
        string stem = ReplayArchive.FreeStem(_dir, "2026-11-24_100000");
        ReplayArchive.Save(_dir, stem, s, DateTime.UtcNow, keep: 0);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 60; t++) s.Step(commands);
        ReplayArchive.Save(_dir, stem, s, DateTime.UtcNow, keep: 0, abandoned: true);

        Assert.Single(ReplayArchive.Stems(_dir));
        ReplaySummary sum = ReplayArchive.LoadSummary(Path.Combine(_dir, stem + ReplayArchive.SummarySuffix));
        Assert.Equal(180, sum.Ticks);
        Assert.Equal("abandoned", sum.Result);
        Assert.True(sum.RunResult!.Abandoned);
    }

    [Fact]
    public void Cap_DropsTheOldestPairs_ZeroKeepsAll()
    {
        Directory.CreateDirectory(_dir);
        foreach (string stem in new[] { "2026-11-20_090000", "2026-11-21_090000", "2026-11-22_090000", "2026-11-23_090000" })
        {
            File.WriteAllText(Path.Combine(_dir, stem + ReplayArchive.ReplaySuffix), "{}");
            File.WriteAllText(Path.Combine(_dir, stem + ReplayArchive.SummarySuffix), "{}");
        }
        File.WriteAllText(Path.Combine(_dir, ReplayArchive.LastFile), "{}");

        Assert.Equal(0, ReplayArchive.Prune(_dir, 0));
        Assert.Equal(4, ReplayArchive.Stems(_dir).Count);
        Assert.Equal(2, ReplayArchive.Prune(_dir, 2));
        Assert.Equal(["2026-11-22_090000", "2026-11-23_090000"], ReplayArchive.Stems(_dir));
        Assert.False(File.Exists(Path.Combine(_dir, "2026-11-20_090000" + ReplayArchive.SummarySuffix)));
        Assert.True(File.Exists(Path.Combine(_dir, ReplayArchive.LastFile))); // never pruned, never counted
    }

    [Fact]
    public void Scene_SummaryHasNoRun()
    {
        var setup = new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Arena = "arena/cellblock-a", Wave = "wave/cellblock-survive" };
        var s = new RunSession(TestContent.Base, setup);
        ReplaySummary sum = ReplaySummary.From(s, "x.replay.json", DateTime.UtcNow);
        Assert.Equal("scene", sum.Result);
        Assert.Null(sum.RunResult);
        Assert.Equal("wave/cellblock-survive", sum.Wave);
        Assert.Equal(0, sum.WaveReached);
    }
}
