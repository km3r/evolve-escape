using Evolve.Core.Content;

namespace Evolve.Ui.Tests;

/// <summary>Music data and levels (Q-171): which track plays where, fades, ducking, and that bad data only means silence.</summary>
public class MusicTests
{
    private const string Labs = "biome/overgrown-labs";

    private static MusicDef Def() => new()
    {
        FadeSeconds = 1f, StateFadeSeconds = 1f, PausedDb = -20f, Duck = new() { Db = -20f, AttackSeconds = 0.05f, ReleaseSeconds = 1f },
        States = new() { ["wave"] = new(), ["break"] = new() { VolumeDb = -20f } },
        Tracks = new()
        {
            ["biome/a"] = new() { Stems = [new() { File = "res://bed.ogg" }, new() { File = "res://drive.ogg", In = ["wave"] }] },
            ["biome/a/boss"] = new() { Stems = [new() { File = "res://boss.ogg" }] },
        },
    };

    private static void Run(MusicMixer m, string? biome, string? state, double seconds, bool paused = false, bool duck = false)
    {
        for (int i = 0; i < (int)(seconds * 60); i++) m.Update(biome, state, paused, duck, 1 / 60.0);
    }

    [Fact]
    public void ShippedData_IsClean_AndEveryFileHasALedgerRow()
    {
        MusicDef def = MusicDef.Load(TestData.ContentRoot, out List<ValidationIssue> issues);
        Assert.Empty(issues);
        Assert.Empty(def.Check(TestData.Base, Path.Combine(TestData.GameDir, "client")));
        Assert.Equal(Labs, def.TrackFor(Labs, MusicStates.Boss)); // no boss track of its own yet
        Assert.Null(def.TrackFor("biome/containment", MusicStates.Wave)); // Biome 1 has none: silence
        string ledger = File.ReadAllText(Path.Combine(TestData.GameDir, "..", "docs", "art", "licenses.md"));
        foreach (MusicStemDef s in def.Tracks.Values.SelectMany(t => t.Stems)) Assert.Contains(s.File, ledger);
    }

    [Fact]
    public void States_FadeStemsAndLevel_AndABossTrackOfItsOwnCrossfades()
    {
        var m = new MusicMixer(Def());
        Run(m, "biome/a", "wave", 0.5);
        MusicMixer.Voice v = Assert.Single(m.Voices);
        Assert.InRange(v.Gain, 0.45f, 0.55f); // halfway in from silence
        Run(m, "biome/a", "wave", 1);
        Assert.Equal((1f, 1f, 1f), (v.Gain, v.Stems[0], v.Stems[1]));
        Run(m, "biome/a", "break", 1.2);
        Assert.Equal((1f, 0f), (v.Stems[0], v.Stems[1])); // the calm bed goes on alone, quieter
        Assert.Equal(0.1f, v.Gain, 3);
        Run(m, "biome/a", "boss", 0.5);
        Assert.Equal(2, m.Voices.Count);
        Run(m, "biome/a", "boss", 1);
        Assert.Equal("biome/a/boss", Assert.Single(m.Voices).Key);
        Run(m, null, null, 1.2); // back to the menu
        Assert.Empty(m.Voices);
        Run(m, "biome/none", "wave", 1); // a biome with no track
        Assert.Empty(m.Voices);
    }

    [Fact]
    public void Duck_DropsFast_AndComesBackSlowly_PauseIsQuieter()
    {
        var m = new MusicMixer(Def());
        Run(m, "biome/a", "wave", 2);
        MusicMixer.Voice v = m.Voices[0];
        Run(m, "biome/a", "wave", 0.06, duck: true);
        Assert.Equal(0.1f, v.Gain, 3); // −20 dB within 3 frames
        Run(m, "biome/a", "wave", 0.4);
        Assert.InRange(v.Gain, 0.4f, 0.6f);
        Run(m, "biome/a", "wave", 1);
        Assert.Equal(1f, v.Gain, 3);
        Run(m, "biome/a", "wave", 1.1, paused: true);
        Assert.Equal(0.1f, v.Gain, 3);
    }

    [Fact]
    public void BadData_IsReported_AndLeavesTheGameSilent()
    {
        using var copy = new TestData.Copy();
        string path = copy.Path_("base/presentation/music.json");
        string good = File.ReadAllText(path);
        File.WriteAllText(path, good.Replace("\"stems\"", "\"stem\""));
        MusicDef def = MusicDef.Load(copy.Root, out List<ValidationIssue> issues);
        Assert.Equal(Severity.Error, Assert.Single(issues).Severity);
        Assert.Null(def.TrackFor(Labs, MusicStates.Wave));

        File.WriteAllText(path, good.Replace("\"boss\"]", "\"bos\"]").Replace("overgrown-labs.ogg", "nope.ogg"));
        issues = MusicDef.Load(copy.Root, out _).Check(TestData.Base, Path.Combine(TestData.GameDir, "client"));
        Assert.Contains(issues, i => i.Severity == Severity.Error && i.Message.Contains("'bos'"));
        Assert.Contains(issues, i => i.Severity == Severity.Warning && i.Message.Contains("nope.ogg")); // a missing file never stops the game

        File.Delete(path);
        Assert.Empty(MusicDef.Load(copy.Root, out issues).Tracks);
        Assert.Empty(issues);
    }
}
