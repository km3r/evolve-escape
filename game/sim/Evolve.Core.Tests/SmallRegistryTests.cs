using System.Text.RegularExpressions;
using Evolve.Core.Content;
using Evolve.Core.Menus;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 10: <c>presentation/defaults.json</c>, the roles registry's slot roles and stand-in widths, and the reward
/// <c>IsNone</c> flag. The acceptance case (QA 10-01): renaming a base character, weapon, team role and slot role in a copy
/// of the content is data edits only, and the client-independent logic still works.
/// </summary>
public class SmallRegistryTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Fact]
    public void BaseDefaults_ComeFromData()
    {
        DefaultsDef d = TestContent.Base.Defaults;
        Assert.NotSame(DefaultsDef.Legacy, d);
        Assert.True(TestContent.Base.HasWeapon(d.Weapon));
        Assert.True(TestContent.Base.HasRun(d.Run));
        Assert.Equal(4, d.Bench.Builds.Length);
        Assert.Equal(50f, TestContent.Base.Role("role/tank")!.StandInWidth);
        Assert.Equal("Mini-boss", TestContent.Base.SlotRoleWord("slot-role/mini-boss"));
    }

    [Fact]
    public void TheNormalReward_IsNone_AndThePrizesAreNot()
    {
        foreach (CompiledBranchReward r in TestContent.Base.BranchRewardList)
            Assert.Equal(r.Def.Logic == "reward/none", r.IsNone);
        Assert.Contains(TestContent.Base.BranchRewardList, r => r.IsNone);
    }

    [Fact]
    public void TheFrozenFixture_LoadsWithTheLegacyDefaultsAndSlotRoles()
    {
        LoadResult r = ContentLoader.Load(Path.GetFullPath(Path.Combine(TestContent.ContentRoot, "..", "fixtures", "m6")));
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Same(DefaultsDef.Legacy, r.Content!.Defaults);
        Assert.True(r.Content.SlotRole("boss")!.Boss);
        Assert.True(r.Content.SlotRole("mini-boss")!.Boss);
    }

    [Theory]
    [InlineData("weapon", "weapon/nope")]
    [InlineData("run", "run/nope")]
    [InlineData("bench.characters[0]", "character/nope")]
    [InlineData("weapon", "enemy/crawler")] // an ID of the wrong kind
    public void ADefaultsIdThatDoesNotExist_IsAValidationError(string field, string id) // QA 10-03
    {
        string tmp = CopyContent();
        try
        {
            string path = Path.Combine(tmp, "base", "presentation", "defaults.json");
            var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            if (field == "bench.characters[0]") json["bench"]!["characters"]![0] = id;
            else json[field] = id;
            File.WriteAllText(path, json.ToJsonString());
            LoadResult r = ContentLoader.Load(tmp);
            Assert.False(r.Ok);
            Assert.Contains(r.Report.Errors, e => e.File == "presentation/defaults.json" && e.Field == field && e.Message.Contains(id));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void AnUnknownSlotRole_IsAValidationError()
    {
        string tmp = CopyContent();
        try
        {
            string path = Path.Combine(tmp, "base", "biomes", "containment.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"slot-role/boss\"", "\"slot-role/nope\""));
            LoadResult r = ContentLoader.Load(tmp);
            Assert.False(r.Ok);
            Assert.Contains(r.Report.Errors, e => e.File == "base/biomes/containment.json" && e.Field.EndsWith(".role") && e.Message.Contains("slot-role/nope"));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    /// <summary>QA 10-01: rename a weapon, a character, a team role and a slot role by editing data only.</summary>
    [Fact]
    public void RenamingBaseContent_NeedsOnlyDataEdits()
    {
        string tmp = CopyContent();
        try
        {
            // Bare names (file names, console lines such as "give weapon security-smg") and full IDs both change.
            Rename(tmp, "security-smg", "patrol-smg");
            Rename(tmp, "bulwark", "rampart");
            ReplaceInJson(tmp, "\"role/tank\"", "\"role/vanguard\"");
            ReplaceInJson(tmp, "\"slot-role/boss\"", "\"slot-role/overseer\"");
            ReplaceInJson(tmp, "\"slot-role/mini-boss\"", "\"slot-role/sub-boss\"");

            LoadResult load = ContentLoader.Load(tmp);
            Assert.True(load.Ok, load.Report.ToString());
            ContentSet c = load.Content!;
            Assert.False(c.HasWeapon("weapon/security-smg"));
            Assert.Equal("weapon/patrol-smg", c.Defaults.Weapon);
            Assert.Contains("weapon/patrol-smg", c.Defaults.BotWeapons);

            // The demo ring (runner smoke, client demo) plays with the renamed default weapon.
            var demo = new RunSession(c, DemoScenes.CrawlerRing(c));
            demo.Console("god on");
            for (int t = 0; t < 20 * SimConstants.TickRate && demo.World.Enemies.Length > 0; t++)
            {
                var commands = new PlayerCommand[SimConstants.MaxPlayers];
                SkeletonInput.Fill(demo.World.Tick, commands);
                demo.Step(commands);
            }
            Assert.Empty(demo.World.Enemies.ToArray());

            // The bot runner: the default loadout, and the renamed character with its renamed role.
            BotRunSummary bots = BotRunner.Run(c, new BotRunOptions { Seeds = 1, Players = 2, BudgetMsPerTick = TestBudget.Ms, MaxSeconds = 20 });
            Assert.DoesNotContain(bots.Runs, r => r.Crashed);
            CharacterDef rampart = c.CharacterList.Single(ch => ch.Id == "character/rampart");
            Assert.Equal("role/vanguard", rampart.Role);
            Assert.Equal(50f, c.Role(rampart.Role)!.StandInWidth);
            BotRunSummary asRampart = BotRunner.Run(c, new BotRunOptions { Seeds = 1, Players = 1, Character = rampart.Id, BudgetMsPerTick = TestBudget.Ms, MaxSeconds = 20 });
            Assert.DoesNotContain(asRampart.Runs, r => r.Crashed);

            // The crowd scenes (bench, render checks) use the renamed IDs.
            var crowd = new World(c, CrowdScene.ArtSetup(c));
            CrowdScene.TopUp(crowd, enemies: 40, projectiles: 60, brutes: 2);
            crowd.Step(Idle);
            Assert.True(crowd.Enemies.Length >= 40);

            // Every playtest scenario launches and its console lines still work.
            PlaytestDoc doc = PlaytestDoc.Load(Path.Combine(tmp, "base", "presentation", "playtest.json"));
            Assert.NotEmpty(doc.Scenarios);
            foreach (PlaytestScenarioDef s in doc.Scenarios)
            {
                Assert.Null(s.Unavailable(c));
                var session = new RunSession(c, s.Setup(c, 2, []));
                foreach (string line in s.Launch.Console) Assert.True(session.Console(line).Ok, $"{s.Id}: '{line}'");
                session.Step(Idle);
            }

            // The default run with renamed slot roles: both boss slots count as boss kills, with their display words.
            var run = new RunSession(c, new WorldSetup { PlayerCount = 2, Run = c.Defaults.Run, Seed = 9, PlayerWeapons = [c.Defaults.Weapon, c.Defaults.Weapon] });
            run.Console("god all on");
            for (int i = 0; i < run.World.Run!.Value.WaveCount; i++) WinAndReady(run);
            RunResult result = run.BuildRunResult();
            Assert.Contains(result.Slots, s => s.Role == "slot-role/overseer");
            Assert.Equal(2, ProfileRules.BossesKilled(result));
            Assert.Equal("Boss", c.SlotRoleWord("slot-role/overseer"));
        }
        finally
        {
            Directory.Delete(tmp, recursive: true);
        }
    }

    private static void WinAndReady(RunSession s)
    {
        Assert.True(s.Console("wave win").Ok);
        if (!s.World.InBreak) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (s.World.IsActive(p))
            {
                if (s.World.VoteSlot >= 0) s.Act(new BreakCommand(p, "action/vote", Index: 0));
                s.Act(new BreakCommand(p, "action/ready"));
            }
        s.Step(Idle);
    }

    private static string CopyContent()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "evolve-tests", "rename-" + Guid.NewGuid().ToString("N"));
        foreach (string dir in Directory.EnumerateDirectories(TestContent.ContentRoot, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(tmp, Path.GetRelativePath(TestContent.ContentRoot, dir)));
        Directory.CreateDirectory(tmp);
        foreach (string file in Directory.EnumerateFiles(TestContent.ContentRoot, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(tmp, Path.GetRelativePath(TestContent.ContentRoot, file)));
        return tmp;
    }

    /// <summary>Renames a content name everywhere in the data: file names and every whole-word use in the JSON.</summary>
    private static void Rename(string root, string from, string to)
    {
        var word = new Regex($"(?<![a-z0-9-]){Regex.Escape(from)}(?![a-z0-9-])", RegexOptions.None, TimeSpan.FromSeconds(1));
        foreach (string file in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories).ToList())
        {
            File.WriteAllText(file, word.Replace(File.ReadAllText(file), to));
            if (Path.GetFileNameWithoutExtension(file) == from) File.Move(file, Path.Combine(Path.GetDirectoryName(file)!, to + ".json"));
        }
    }

    private static void ReplaceInJson(string root, string from, string to)
    {
        foreach (string file in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            if (text.Contains(from)) File.WriteAllText(file, text.Replace(from, to));
        }
    }
}
