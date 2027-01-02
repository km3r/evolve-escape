using System.Text.Json;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Menus;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Core.Telemetry;

namespace Evolve.Core.Tests;

/// <summary>The review scenarios (0.2 Issue 11, presentation/playtest-review.json): every piece can be reached and rated in at most five minutes.</summary>
public class ReviewScenarioTests
{
    private static readonly PlaytestDoc Doc = PlaytestDoc.Load(Path.Combine(TestContent.ContentRoot, "base", "presentation", "playtest.json"));
    private static readonly PlaytestScenarioDef[] Review = [.. Doc.Scenarios.Where(s => s.Stations.Length > 0)];
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    public static TheoryData<string> ReviewIds() => [.. Review.Select(s => s.Id)];

    private static IEnumerable<string> Pieces()
    {
        ContentSet c = TestContent.Base;
        return c.WeaponList.Where(w => !w.Part).Select(w => w.Id)
            .Concat(c.ItemList.Select(i => i.Id)).Concat(c.MutationList.Select(m => m.Id)).Concat(c.CharacterList.Select(x => x.Id));
    }

    [Fact]
    public void EveryPiece_IsRated_InAScenarioOfAtMostFiveMinutes()
    {
        HashSet<string> rated = [.. Review.Where(s => s.Minutes <= 5).SelectMany(s => s.Stations).SelectMany(s => s.Rated)];
        Assert.Empty(Pieces().Where(id => !rated.Contains(id)));
    }

    [Fact]
    public void EveryPlayStyle_OfTheMap_HasAScenario_WithOneStationPerToolSet()
    {
        string map = Path.Combine(TestContent.GameDir, "..", "tools", "content-review", "data", "play-styles.json");
        using JsonDocument d = JsonDocument.Parse(File.ReadAllText(map));
        string[] stages = [.. d.RootElement.GetProperty("stages").EnumerateArray().Select(s => s.GetProperty("id").GetString()!)];
        foreach (JsonElement style in d.RootElement.GetProperty("styles").EnumerateArray())
        {
            string id = style.GetProperty("id").GetString()!;
            PlaytestScenarioDef s = Assert.Single(Review, x => x.Id == $"playtest/style-{id}");
            Assert.Equal(stages.Select(g => $"style/{id}/{g}"), s.Stations.SelectMany(x => x.Rate));
        }
    }

    [Fact]
    public void Groups_AreKnown_AndEveryListFitsTheMenu()
    {
        Assert.Equal(Doc.Groups.Length, Doc.Groups.Select(g => g.Id).Distinct().Count());
        Assert.All(Doc.Scenarios, s => Assert.Contains(Doc.Groups, g => g.Id == s.Group));
        Assert.All(Doc.Groups, g => Assert.Equal(Doc.Scenarios.Count(s => s.Group == g.Id), Doc.InGroup(g.Id).Length)); // none cut off
    }

    [Theory]
    [MemberData(nameof(ReviewIds))]
    public void EveryStation_SetsUp_AndLeavesExactlyItsBuild(string id)
    {
        PlaytestScenarioDef s = Review.Single(x => x.Id == id);
        ContentSet c = TestContent.Base;
        foreach (int players in new[] { 1, 2, 4 })
        {
            string[] cast = [.. Enumerable.Repeat(s.Launch.Character!, players)];
            var session = new RunSession(c, s.Setup(c, players, cast));
            foreach (string line in s.StartLines) Ok(session, line);
            List<string> held = [];
            for (int i = 0; i < s.Stations.Length; i++)
            {
                PlaytestStationDef st = s.Stations[i];
                if (i > 0)
                {
                    Ok(session, "wave win");
                    session.Step(Idle);
                    Assert.Equal(RunPhase.Break, session.World.Run!.Value.Phase);
                    foreach (string line in st.Lines()) Ok(session, line);
                }
                held = [.. st.Keep ? held : [], .. st.With, .. st.Give];
                for (int p = 0; p < players; p++)
                    Assert.Equal(held.Order(StringComparer.Ordinal), Build(session.World, p).Order(StringComparer.Ordinal));
                PlaytestRater[] raters = [.. cast.Select((who, p) => new PlaytestRater(who, [.. Build(session.World, p)]))];
                Assert.Equal(st.Rated, s.RatingQuestions(i, c, raters).Select(q => q.Id)); // everyone can judge everything it asks
                if (i == 0) continue;
                for (int p = 0; p < players; p++) Assert.True(session.Act(new BreakCommand(p, "action/ready")).Ok);
                for (int t = 0; t < 600 && session.World.Run!.Value.Phase == RunPhase.Break; t++) session.Step(Idle);
                Assert.Equal(RunPhase.Wave, session.World.Run!.Value.Phase);
                Assert.Equal(i, session.World.Run!.Value.WaveIndex);
            }
        }
    }

    private static IEnumerable<string> Build(World w, int p) =>
        Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.WeaponId(p, i)).Concat(w.Items(p)).Concat(w.Mutations(p));

    private static void Ok(RunSession s, string line)
    {
        Debug.DebugResult r = s.Console(line);
        Assert.True(r.Ok, $"'{line}' failed: {r.Output.Split('\n')[0]}");
    }

    [Theory]
    [InlineData("playtest/review-weapons-auto-melee")] // one weapon alone is the hardest a station gets
    [InlineData("playtest/review-fusions-lobs")]
    [InlineData("playtest/review-items-armor")]
    [InlineData("playtest/review-character-breaker")]
    [InlineData("playtest/style-support")]
    public void AnAveragePlayer_FinishesAReviewScenario_InTime(string id)
    {
        PlaytestScenarioDef s = Review.Single(x => x.Id == id);
        ContentSet c = TestContent.Base;
        var session = new RunSession(c, s.Setup(c, 1, [s.Launch.Character!]) with { Seed = 7 });
        foreach (string line in s.StartLines) Ok(session, line);
        World w = session.World;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int station = 0;
        while (w.Run!.Value.Phase is RunPhase.Wave or RunPhase.Break && w.Tick < s.Minutes * 60 * SimConstants.TickRate)
        {
            if (w.Run.Value.Phase == RunPhase.Break)
            {
                if (w.Run.Value.WaveIndex == station) foreach (string line in s.Stations[++station].Lines()) Ok(session, line);
                session.Act(new BreakCommand(0, "action/ready"));
            }
            BotInput.Fill(w, commands, profile: BotProfile.HumanNormal);
            session.Step(commands);
        }
        Assert.Equal(RunPhase.Won, w.Run.Value.Phase);
        Assert.Equal(s.Stations.Length - 1, station);
        Assert.True(w.Tick < (s.Minutes - 1) * 60 * SimConstants.TickRate, "leaves a minute for the breaks and the ratings");
    }

    [Fact]
    public void Strip_LeavesNothingBehind()
    {
        ContentSet c = TestContent.Base;
        var s = new RunSession(c, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/baseline"], Run = "run/review-3" });
        Ok(s, "strip");
        float hp = s.World.MaxHp(0);
        float[] before = [.. c.Stats.All.Select(d => s.World.PlayerStat(0, d).Value)];
        foreach (ItemDef i in c.ItemList) Ok(s, $"give item {i.Id}");
        foreach (MutationDef m in c.MutationList) Ok(s, $"give mutation {m.Id}");
        Ok(s, "give weapon bone-saw");
        for (int t = 0; t < 120; t++) s.Step(Idle);
        Assert.NotEqual(hp, s.World.MaxHp(0));
        Ok(s, "strip 1");
        Assert.Empty(Build(s.World, 0));
        s.Step(Idle); // auras are worked out each tick
        Assert.Equal(hp, s.World.MaxHp(0));
        Assert.Equal(before, c.Stats.All.Select(d => s.World.PlayerStat(0, d).Value));
    }

    [Fact]
    public void OnlyWhoHeldOrPlayedAPiece_CanRateIt()
    {
        ContentSet c = TestContent.Base;
        PlaytestScenarioDef breaker = Review.Single(x => x.Id == "playtest/review-character-breaker");
        Assert.Equal("character/breaker", Assert.Single(breaker.RatingQuestions(1, c, [new("character/breaker", [])])).Id);
        Assert.Empty(breaker.RatingQuestions(1, c, [new("character/twin", [])]));
        PlaytestScenarioDef guns = Review.Single(x => x.Id == "playtest/review-weapons-auto-guns");
        PlaytestRater holds = new("character/baseline", ["weapon/security-smg"]), cannot = new("character/swarm-host", ["weapon/attack-drone"]); // no firearms
        Assert.Equal(["weapon/security-smg"], guns.RatingQuestions(0, c, [cannot, holds]).Select(q => q.Id));
        Assert.Empty(guns.RatingQuestions(0, c, [cannot]));
        Assert.False(guns.CanRate(0, "weapon/security-smg", cannot));
        PlaytestScenarioDef style = Review.Single(x => x.Id == "playtest/style-aimed");
        Assert.Empty(style.RatingQuestions(0, c, [new("character/sightline", ["weapon/railgun"])])); // only part of the build
        Assert.Empty(guns.RatingQuestions(9, c, [holds]));
        Assert.Equal("Aimed play", PlaytestStationDef.NameOf(c, "style/aimed/hard"));
    }

    [Fact]
    public void AScenariosOwnTuning_IsNotCountedAsTuned_ButAnotherValueIs()
    {
        PlaytestScenarioDef s = Review.Single(x => x.Id == "playtest/review-fusions-lobs");
        Assert.True(s.Tunes("enemyHp", 2.5f));
        Assert.False(s.Tunes("enemyHp", 4f));
        Assert.False(s.Tunes("budget", 2f));
    }

    [Fact]
    public void ABadStation_MakesTheScenarioUnavailable()
    {
        PlaytestScenarioDef s = Review[0];
        Assert.Contains("needs one wave per station", (s with { Stations = [.. s.Stations.Skip(1)] }).Unavailable(TestContent.Base));
        Assert.Contains("weapon/nope", (s with { Stations = [new() { Give = ["weapon/nope"] }, .. s.Stations.Skip(1)] }).Unavailable(TestContent.Base));
        Assert.Contains("max", (s with { Stations = [new() { Rate = ["style/a", "style/b", "style/c", "style/d", "style/e"] }, .. s.Stations.Skip(1)] }).Unavailable(TestContent.Base));
        Assert.Contains("character", (s with { Launch = s.Launch with { Character = "character/nope" } }).Unavailable(TestContent.Base));
    }

    // ---------------------------------------------------------------- what a rating is stored with

    [Fact]
    public void PieceFingerprint_ChangesWithThePiece_NotWithItsNotes()
    {
        using var temp = new TempDir();
        string dir = Path.Combine(temp.Path, "base", "weapons");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "zap.json");
        File.WriteAllText(file, """{"id":"weapon/zap","notes":"a","stats":{"damage":4.50,"range":3},"autoPart":"weapon/zap-arc","tags":["mode:auto"],"display":"Zäp"}""");
        File.WriteAllText(Path.Combine(dir, "zap-arc.json"), """{"id":"weapon/zap-arc","part":true,"stats":{"damage":1}}""");
        string a = PieceFingerprint.Of(temp.Path, "weapon/zap")!;
        Assert.Equal("11D880B9B043E93C", a); // the same value is pinned in tools/content-review/tests: the review page computes it too
        File.WriteAllText(file, """{ "display":"Zäp", "id":"weapon/zap", "tags":["mode:auto"], "autoPart":"weapon/zap-arc", "stats":{"range":3,"damage":4.50}, "notes":"changed" }""");
        Assert.Equal(a, PieceFingerprint.Of(temp.Path, "weapon/zap"));
        File.WriteAllText(Path.Combine(dir, "zap-arc.json"), """{"id":"weapon/zap-arc","part":true,"stats":{"damage":2}}""");
        Assert.NotEqual(a, PieceFingerprint.Of(temp.Path, "weapon/zap"));
        Assert.Null(PieceFingerprint.Of(temp.Path, "style/aimed/hard"));
        Assert.Null(PieceFingerprint.Of(temp.Path, "weapon/../../x"));
        Assert.All(Pieces(), id => Assert.NotNull(PieceFingerprint.Of(TestContent.ContentRoot, id)));
    }

    [Fact]
    public void ARating_IsInTheReport()
    {
        using var temp = new TempDir();
        PlaytestSession s = PlaytestSession.Start(temp.Path, "0.1.1", "ABC");
        s.Log(new PlaytestEntry { Kind = "rate", Run = 1, Slot = 0, Answers = new() { ["weapon/railgun"] = "4" } });
        s.WriteReports();
        Assert.Contains("weapon/railgun**: 4 ×1", File.ReadAllText(Path.Combine(s.Dir, "report.md")));
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("evolve-review").FullName;
        public void Dispose() => Directory.Delete(Path, true);
    }
}
