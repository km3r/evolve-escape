using System.Text.Json.Nodes;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>0.2 Issue 2: replays, summaries, run history, saves and crash bundles name their build; files from 0.1.1 have no such field and still load.</summary>
public class BuildStampTests : IDisposable
{
    private const string Build = "0.1.1+57.ab12cd3";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "evolve-tests", "build-" + Guid.NewGuid().ToString("N"));

    public BuildStampTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private string At(string file) => Path.Combine(_dir, file);

    private static RunSession Play(string? build, int ticks = 120, string? crashes = null, int crashAt = -1)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/biome-1", Seed = 5 },
            new RunSessionOptions { Build = build, CrashDirectory = crashes, BeforeStep = t => { if (t == crashAt) throw new InvalidOperationException("forced"); } });
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < ticks; t++)
        {
            SkeletonInput.Fill(s.World.Tick, commands);
            s.Step(commands);
        }
        return s;
    }

    /// <summary>Rewrites a file as 0.1.1 wrote it: without any <c>build</c> field.</summary>
    private static void StripBuild(string path)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        int gone = Strip(root);
        Assert.True(gone > 0, "the file had no build field to remove");
        File.WriteAllText(path, root.ToJsonString());

        static int Strip(JsonNode? n) => n switch
        {
            JsonObject o => (o.Remove("build") ? 1 : 0) + o.Sum(p => Strip(p.Value)),
            JsonArray a => a.Sum(Strip),
            _ => 0,
        };
    }

    [Fact]
    public void AKeptReplay_ItsSummaryAndItsRunResult_NameTheBuild()
    {
        string path = ReplayArchive.Save(_dir, "a", Play(Build), DateTime.UtcNow, keep: 0);
        Assert.Equal(Build, ReplayFile.Load(path).Build);
        ReplaySummary sum = ReplayArchive.LoadSummary(At("a" + ReplayArchive.SummarySuffix));
        Assert.Equal(Build, sum.Build);
        Assert.Equal(Build, sum.RunResult!.Build);
        Assert.Contains($"\"{Build}\"", File.ReadAllText(path)); // readable in the file itself: + is not escaped
    }

    [Fact]
    public void AReplayAndSummaryFrom011_Load_AndShowUnknownBuild()
    {
        string path = ReplayArchive.Save(_dir, "old", Play(Build), DateTime.UtcNow, keep: 0);
        string summary = At("old" + ReplayArchive.SummarySuffix);
        StripBuild(path);
        StripBuild(summary);

        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, ReplayFile.Load(path), "0.2.0");
        Assert.True(v.Ok, v.ToString());
        Assert.EndsWith("recorded by unknown build, played back by 0.2.0", v.ToString());
        Assert.Equal(BuildLabel.Unknown, BuildLabel.Of(ReplayArchive.LoadSummary(summary).Build));
    }

    [Fact]
    public void AReplayFromAnotherBuild_NamesBoth_WhetherItMatchesOrNot()
    {
        ReplayData replay = Play(Build).BuildReplay();
        string ok = ReplayVerifier.Verify(TestContent.Base, replay, "0.2.0").ToString();
        Assert.StartsWith("replay OK", ok);
        Assert.EndsWith($"recorded by {Build}, played back by 0.2.0", ok);

        ReplayData changed = replay with { Checkpoints = [replay.Checkpoints[0] with { Hash = "0" }] };
        string bad = ReplayVerifier.Verify(TestContent.Base, changed, "0.2.0").ToString();
        Assert.StartsWith("replay MISMATCH", bad);
        Assert.EndsWith($"recorded by {Build}, played back by 0.2.0", bad);

        string same = ReplayVerifier.Verify(TestContent.Base, replay, Build).ToString();
        Assert.EndsWith($"recorded by {Build}", same);
        Assert.DoesNotContain("played back", same);
    }

    [Fact]
    public void TheBuild_IsNotInTheStateHash()
    {
        RunSession a = Play(Build), b = Play(null);
        Assert.Equal(b.World.ComputeHash(), a.World.ComputeHash());
        Assert.Equal(b.BuildReplay().Checkpoints, a.BuildReplay().Checkpoints);
    }

    [Fact]
    public void ACrashBundle_NamesTheBuild_InTheLogAndTheReplay()
    {
        var crash = Assert.Throws<SimCrashException>(() => Play(Build, crashes: _dir, crashAt: 60));
        Assert.Contains($"\nbuild: {Build}\n", File.ReadAllText(Path.Combine(crash.BundlePath!, "crash.log")));
        Assert.Equal(Build, ReplayFile.Load(Path.Combine(crash.BundlePath!, "replay.json")).Build);
    }

    [Fact]
    public void ARunInTheHistory_AndTheSave_NameTheBuild()
    {
        string path = At("profile.json");
        RunResult result = Play(Build).BuildRunResult() with { Abandoned = true };
        ProfileStore.Save(path, ProfileRules.Apply(new ProfileData(), result, "2027-01-01", TestContent.Base).Profile, Build);
        ProfileData p = ProfileStore.Load(path, TestContent.Base).Profile;
        Assert.Equal(Build, p.Build);
        Assert.Equal(Build, Assert.Single(p.RunHistory).Build);
        Assert.Equal($"last saved by {Build}; run history: 1 from {Build}", ProfileStore.Describe(p));

        ProfileStore.Save(path, p); // a caller that names no build doesn't pass for the one before it
        Assert.Null(ProfileStore.Load(path, TestContent.Base).Profile.Build);
    }

    [Fact]
    public void ASaveFrom011_LoadsWithItsHistory_AndShowsUnknownBuild()
    {
        string path = At("profile.json");
        // As 0.1.1 wrote it: no build on the save or on the run.
        File.WriteAllText(path, """
            {"version":2,"unlocks":["character/overclocked"],"researchData":12,"researchEarnedTotal":140,"runsEnded":1,"runsCleared":0,
             "runHistory":[{"date":"2026-12-30","simVersion":5,"difficulty":"","playerCount":1,"characters":["character/baseline"],"outcome":"lost","slotsCleared":2,"slotsFailed":0,"bossesKilled":0,"ticks":9000,"research":20}]}
            """);
        ProfileLoadResult r = ProfileStore.Load(path, TestContent.Base);
        Assert.Empty(r.Notices);
        Assert.False(r.ReadOnly);
        Assert.Equal((12, "lost"), (r.Profile.ResearchData, Assert.Single(r.Profile.RunHistory).Outcome));
        Assert.Equal("last saved by unknown build; run history: 1 from unknown build", ProfileStore.Describe(r.Profile));

        // The next run is added by this build; the old one stays unknown.
        ProfileData next = ProfileRules.Apply(r.Profile, Play(Build).BuildRunResult() with { Abandoned = true }, "2027-01-01", TestContent.Base).Profile;
        ProfileStore.Save(path, next, Build);
        Assert.Equal($"last saved by {Build}; run history: 1 from unknown build, 1 from {Build}", ProfileStore.Describe(ProfileStore.Load(path, TestContent.Base).Profile));
    }

    [Theory]
    [InlineData("""{"version":99,"build":"0.9.0"}""", "0.9.0")]
    [InlineData("""{"version":99}""", "unknown build")]
    public void ANewerSave_SaysWhichBuildMadeIt(string json, string build)
    {
        string path = At("profile.json");
        File.WriteAllText(path, json);
        Assert.Contains(ProfileStore.Load(path, TestContent.Base).Notices, n => n.Contains($"newer version of the game ({build}, profile version 99)"));
    }
}
