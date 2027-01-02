using Evolve.Core.Menus;
using Evolve.Core.Replay;

namespace Evolve.Core.Tests;

/// <summary>Main-menu data (ui-ux §18.4, §18.10): the shipped help and playtest files load, fit their screens, and every scenario launches.</summary>
public class MenuDocsTests
{
    private static string Presentation(string file) => Path.Combine(TestContent.ContentRoot, "base", "presentation", file);

    [Fact]
    public void ShippedHelp_Loads_FitsTheScreen_AndEveryTopicHasPages()
    {
        HelpDoc doc = HelpDoc.Load(Presentation("help.json"));
        Assert.NotEmpty(doc.Groups);
        Assert.Empty(HelpBook.Check(doc));
        List<HelpTopicView> topics = HelpBook.Build(doc, TestContent.Base);
        Assert.All(topics, t => Assert.NotEmpty(t.Pages));
        Assert.All(topics.SelectMany(t => t.Pages), p => Assert.True(p.Controls.Length > 0 || p.Blocks.Length > 0 || p.Legend is { Length: > 0 }));
        Assert.Contains(topics, t => t.Keyboard); // a keyboard controls topic
    }

    [Fact]
    public void ShippedHelp_HasATip_ForEveryTipKey()
    {
        // Build legibility round 3: the break screen's tip lines are data; every key the UI asks for has short text.
        HelpDoc doc = HelpDoc.Load(Presentation("help.json"));
        Assert.All(HelpDoc.TipKeys, k => Assert.False(string.IsNullOrWhiteSpace(doc.Tips.GetValueOrDefault(k)), $"help.json tips has no '{k}'"));
        Assert.All(doc.Tips.Values, v => Assert.True(v.Length <= 72, $"tip too long for one line in a 4P quadrant: {v}"));
    }

    [Fact]
    public void IconLegend_IsBuiltFromTheRegistries()
    {
        // F14 (ui-ux §21.6): every element, strain and family in content shows in the legend with no text edit.
        HelpDoc doc = HelpDoc.Load(Presentation("help.json"));
        HelpTopicView icons = Assert.Single(HelpBook.Build(doc, TestContent.Base), t => t.Id == "icons");
        string[] keys = icons.Pages.SelectMany(p => p.Legend ?? []).SelectMany(s => s.Rows).Select(r => r.Key).ToArray();
        Assert.All(TestContent.Base.Elements, e => Assert.Contains(e.Tag, keys));
        Assert.All(TestContent.Base.StrainList, s => Assert.Contains(s.Tag, keys));
        Assert.All(TestContent.Base.Tags.Values("family"), f => Assert.Contains("family:" + f, keys));
        Assert.DoesNotContain(keys, k => k.StartsWith("first:", StringComparison.Ordinal)); // resolved to real content
    }

    [Fact]
    public void GeneratedHelp_FollowsTheContent()
    {
        var doc = new HelpDoc { Groups = [new HelpGroupDef { Title = "T", Topics = [
            new HelpTopicDef { Id = "w", Title = "Waves", Generate = "waveTypes" },
            new HelpTopicDef { Id = "r", Title = "Reactions", Generate = "reactions" }] }] };
        List<HelpTopicView> topics = HelpBook.Build(doc, TestContent.Base);
        Assert.Equal(TestContent.Base.WaveTypes.Count, topics[0].Pages.Sum(p => p.Blocks.Length));
        Assert.All(topics[0].Pages, p => Assert.True(p.Blocks.Length <= HelpBook.BlocksPerPage));
        Assert.All(topics[1].Pages.SelectMany(p => p.Blocks), b => Assert.Equal(2, b.Elements.Length));
        Assert.Contains("unknown generate", HelpBook.Check(new HelpDoc { Groups = [new HelpGroupDef { Title = "T", Topics = [new HelpTopicDef { Id = "x", Title = "X", Generate = "nope" }] }] })[0]);
    }

    [Fact]
    public void ShippedPlaytest_EveryScenarioLaunches_AndItsConsoleLinesRun()
    {
        PlaytestDoc doc = PlaytestDoc.Load(Presentation("playtest.json"));
        Assert.NotNull(doc.Guide);
        Assert.All(doc.Groups, g => Assert.InRange(doc.Scenarios.Count(s => s.Group == g.Id), 1, PlaytestDoc.MaxScenarios));
        Assert.Equal(doc.Scenarios.Length, doc.Scenarios.Select(s => s.Id).Distinct().Count());
        foreach (PlaytestScenarioDef s in doc.Scenarios)
        {
            Assert.Null(s.Unavailable(TestContent.Base));
            Assert.True(s.Try.Length <= 5 && s.Watch.Length <= 4, s.Id);
            foreach (int players in new[] { 1, 2 })
            {
                if (players == 1 && s.Players.StartsWith('2')) continue; // a 2-4 player scenario (M5: the Exchange, revives) can't run solo
                var session = new RunSession(TestContent.Base, s.Setup(TestContent.Base, players, []));
                foreach (string line in s.StartLines)
                {
                    Debug.DebugResult r = session.Console(line);
                    Assert.True(r.Ok, $"{s.Id} ({players}P): '{line}' failed: {r.Output}");
                }
                session.Step(new Simulation.PlayerCommand[Simulation.SimConstants.MaxPlayers]);
            }
        }
    }

    [Fact]
    public void MissingIds_MakeAScenarioUnavailable()
    {
        var s = new PlaytestScenarioDef { Id = "playtest/x", Title = "X", Launch = new PlaytestLaunchDef { Run = "run/nope" } };
        Assert.Equal("no run run/nope", s.Unavailable(TestContent.Base));
        Assert.Equal("run/biome-1", new PlaytestScenarioDef { Id = "a", Title = "A" }.Setup(TestContent.Base, 1, []).Run);
    }

    [Fact]
    public void AScenario_CanPresetADifficulty_AndOpenEveryUnlock() // M4 playtest
    {
        var hard = new PlaytestScenarioDef { Id = "a", Title = "A", Launch = new PlaytestLaunchDef { Difficulty = "difficulty/hard", Unlocks = "all" } };
        Assert.Null(hard.Unavailable(TestContent.Base));
        Assert.Equal("difficulty/hard", hard.Setup(TestContent.Base, 1, []).Difficulty);
        Assert.True(hard.Launch.AllUnlocked);
        Assert.Equal("no difficulty difficulty/nope",
            new PlaytestScenarioDef { Id = "b", Title = "B", Launch = new PlaytestLaunchDef { Difficulty = "difficulty/nope" } }.Unavailable(TestContent.Base));
        Assert.NotNull(new PlaytestScenarioDef { Id = "c", Title = "C", Launch = new PlaytestLaunchDef { Unlocks = "some" } }.Unavailable(TestContent.Base));
    }
}
