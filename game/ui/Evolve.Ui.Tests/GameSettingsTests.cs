using Evolve.Core.Profile;

namespace Evolve.Ui.Tests;

/// <summary>Main-menu settings (ui-ux §18): defaults, forgiving reads, clamped steps, reset, and persistence through the profile.</summary>
public class GameSettingsTests
{
    [Fact]
    public void Tips_DefaultOff_PerDevice_AndSurviveARoundTrip()
    {
        var s = new GameSettings();
        Assert.False(s.TipsFor("pad-guid-1")); // a new device (a guest) starts without tips (S-b)
        s.SetTips("pad-guid-1", true);
        Assert.True(s.TipsFor("pad-guid-1"));
        Assert.False(s.TipsFor("kbm"));
        var back = new GameSettings(s.ToDictionary());
        Assert.True(back.TipsFor("pad-guid-1"));
        Assert.False(back.TipsFor("pad-guid-2"));
    }

    [Fact]
    public void FreshSettings_AreAllDefaults()
    {
        var s = new GameSettings();
        foreach (SettingDef d in GameSettings.All)
        {
            Assert.True(s.IsDefault(d.Key), d.Key);
            Assert.Equal(d.Values.Length, d.Labels.Length);
            Assert.Contains(d.Default, d.Values);
        }
        Assert.Equal(1f, s.Fraction(GameSettings.Shake));
        Assert.False(s.On(GameSettings.BossHp));
    }

    [Fact]
    public void InvalidOrMissingValues_ReadAsTheDefault()
    {
        var s = new GameSettings(new Dictionary<string, string> { [GameSettings.Shake] = "37", [GameSettings.BuildStrip] = "sideways" });
        Assert.Equal("100", s.Get(GameSettings.Shake));
        Assert.Equal("auto", s.Get(GameSettings.BuildStrip));
    }

    [Fact]
    public void Step_ClampsAtTheEnds()
    {
        var s = new GameSettings();
        Assert.False(s.Step(GameSettings.Shake, +1)); // already 100%
        Assert.True(s.Step(GameSettings.Shake, -1));
        Assert.Equal(0.9f, s.Fraction(GameSettings.Shake), 3);
        for (int i = 0; i < 20; i++) s.Step(GameSettings.Shake, -1);
        Assert.Equal("0", s.Get(GameSettings.Shake));
        Assert.False(s.Step(GameSettings.BossHp, -1));
        Assert.True(s.Step(GameSettings.BossHp, +1));
        Assert.True(s.On(GameSettings.BossHp));
    }

    [Fact]
    public void Step_SkipsValuesThatArentAllowed()
    {
        var s = new GameSettings(); // window size 1280x800
        Func<string, bool> fits = v => GameSettings.ParseResolution(v) is (int w, _) && w <= 1600; // a 1600-wide screen
        Assert.True(s.Step(GameSettings.WindowSize, +1, fits));
        Assert.Equal("1600x900", s.Get(GameSettings.WindowSize));
        Assert.False(s.CanStep(GameSettings.WindowSize, +1, fits));
        Assert.False(s.Step(GameSettings.WindowSize, +1, fits));
        Assert.True(s.CanStep(GameSettings.WindowSize, -1, fits));
    }

    [Fact]
    public void AccessibilityPage_HasTheSpecRows_AndRoundTripsThroughTheProfile() // M4 Issue 9, ui-ux §20.7.1, TP-m4-47
    {
        Assert.Equal([GameSettings.Shake, GameSettings.FlashReduction, GameSettings.ReducedMotion, GameSettings.TextScale],
            GameSettings.OnPage(GameSettings.Accessibility).Select(d => d.Key));
        Assert.DoesNotContain(GameSettings.OnPage(GameSettings.General), d => d.Key == GameSettings.Shake);
        Assert.Equal(GameSettings.All.Count(d => d.Page != GameSettings.FileOnly), GameSettings.Pages.Sum(p => GameSettings.OnPage(p).Count));
        Assert.Equal(["100", "115", "130"], GameSettings.Def(GameSettings.TextScale).Values); // Q-117
        var s = new GameSettings();
        Assert.False(s.On(GameSettings.FlashReduction) || s.On(GameSettings.ReducedMotion));
        Assert.Equal("100", s.Get(GameSettings.TextScale));
        Assert.True(s.Step(GameSettings.TextScale, +1) && s.Step(GameSettings.TextScale, +1) && !s.Step(GameSettings.TextScale, +1));
        s.Set(GameSettings.FlashReduction, "true");
        s.Set(GameSettings.ReducedMotion, "true");
        string path = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"), "profile.json");
        ProfileStore.Save(path, new ProfileData { Settings = s.ToDictionary() });
        var back = new GameSettings(ProfileStore.Load(path, TestData.Base).Profile.Settings);
        Assert.Equal(("true", "true", "130"), (back.Get(GameSettings.FlashReduction), back.Get(GameSettings.ReducedMotion), back.Get(GameSettings.TextScale)));
        back.ResetAll(); // "Reset all settings" covers both pages
        Assert.All(GameSettings.All, d => Assert.True(back.IsDefault(d.Key)));
        Assert.DoesNotContain("text size", GameSettings.ComingLater);
    }

    [Fact]
    public void Reset_RestoresDefaults_AndKeepsUnknownKeys()
    {
        var s = new GameSettings(new Dictionary<string, string> { ["future.setting"] = "x", [GameSettings.Mute] = "true" });
        s.ResetAll();
        Assert.True(s.IsDefault(GameSettings.Mute));
        Assert.Equal("x", s.ToDictionary()["future.setting"]);
    }

    [Fact]
    public void Settings_PersistThroughTheProfile()
    {
        string path = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"), "profile.json");
        var s = new GameSettings();
        s.Set(GameSettings.Fullscreen, "false");
        s.Set(GameSettings.WindowSize, "1920x1080");
        s.Step(GameSettings.Master, -1);
        s.Step(GameSettings.Master, -1);
        ProfileStore.Save(path, new ProfileData { Settings = s.ToDictionary() });

        var loaded = new GameSettings(ProfileStore.Load(path, TestData.Base).Profile.Settings);
        Assert.False(loaded.On(GameSettings.Fullscreen));
        Assert.Equal((1920, 1080), GameSettings.ParseResolution(loaded.Get(GameSettings.WindowSize)));
        Assert.Equal(0.8f, loaded.Fraction(GameSettings.Master), 3);
    }

    [Fact]
    public void ReplaysKeptSetting_DefaultsTo100_AllMeansZero()
    {
        var settings = new GameSettings();
        Assert.Equal(100, settings.ReplayKeep);
        settings.Set(GameSettings.ReplaysKept, "0");
        Assert.Equal(0, settings.ReplayKeep);
        Assert.Equal("All", settings.Label(GameSettings.ReplaysKept));
    }

    [Fact]
    public void Rows_AreData_NoErrors_AndComingLaterIsData() // N1 Issue 20
    {
        SettingsBook book = SettingsBook.Load(TestData.ContentRoot);
        Assert.Empty(book.Errors);
        Assert.Empty(book.Warnings);
        Assert.Equal(["colorblind modes", "screen margin"], book.ComingLater);
    }

    [Fact]
    public void Rows_UnknownIdIsSkippedAndReported_MissingKnownIdIsAnError()
    {
        using var copy = new TestData.Copy();
        string path = copy.Path_("base/presentation/settings.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var rows = json["rows"]!.AsArray();
        rows.Add(System.Text.Json.Nodes.JsonNode.Parse("""{ "id": "future.thing", "page": "GENERAL", "group": "X", "label": "Thing", "kind": "choice", "values": ["a"], "labels": ["A"], "default": "a", "help": "" }"""));
        rows.RemoveAt(rows.Select((r, i) => (r, i)).First(x => x.r!["id"]!.GetValue<string>() == GameSettings.Mute).i);
        File.WriteAllText(path, json.ToJsonString());
        SettingsBook book = SettingsBook.Load(copy.Root);
        Assert.Contains(book.Warnings, w => w.Contains("future.thing"));
        Assert.DoesNotContain(book.Rows, r => r.Key == "future.thing");
        Assert.Contains(book.Errors, e => e.Contains(GameSettings.Mute));
    }

    [Fact]
    public void ParseResolution_RejectsJunk()
    {
        Assert.Null(GameSettings.ParseResolution("big"));
        Assert.Null(GameSettings.ParseResolution("0x800"));
        Assert.Equal((1280, 800), GameSettings.ParseResolution("1280x800"));
    }

    [Fact]
    public void TextScale_CapsAt115_ForThreeAndFourPlayers()
    {
        // Q-182: 130% only at 1-2P; 3-4P draw at most 115%, and the chosen value comes back when the count drops.
        Assert.Equal(1.3f, GameSettings.EffectiveTextScale(1.3f, 1));
        Assert.Equal(1.3f, GameSettings.EffectiveTextScale(1.3f, 2));
        Assert.Equal(1.15f, GameSettings.EffectiveTextScale(1.3f, 3));
        Assert.Equal(1.15f, GameSettings.EffectiveTextScale(1.3f, 4));
        Assert.Equal(1.15f, GameSettings.EffectiveTextScale(1.15f, 4));
        Assert.Equal(1f, GameSettings.EffectiveTextScale(1f, 4));
    }
}
