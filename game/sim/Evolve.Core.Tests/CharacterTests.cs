using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Input;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 18: characters as data, Baseline and Bulwark, the restriction rule, Threat targeting and DR.</summary>
public class CharacterTests
{
    private static World Make(string character, params EnemySpawn[] enemies) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerCharacters = [character], Enemies = enemies });

    private static string Character(string name, string extra = "") =>
        $"{{\"id\":\"character/{name}\",\"display\":\"{name}\",\"role\":\"any\",\"startingWeapons\":[\"weapon/saw\"]{extra}}}";

    private static readonly string Melee = TempContent.Weapon("saw", tags: "\"mode:auto\",\"family:melee\",\"delivery:strike\",\"tier:1\"");
    private static readonly string Gun = TempContent.Weapon("gun");

    [Fact]
    public void BaseCharacters_Load_AndAreAllSelectable()
    {
        Assert.True(TestContent.Base.HasCharacter("character/baseline"));
        Assert.True(TestContent.Base.HasCharacter("character/bulwark"));
        Assert.All(TestContent.Base.CharacterList, c => Assert.NotEmpty(c.StartingWeapons));
    }

    [Fact]
    public void Character_StartsWithItsWeapons_WhenTheSetupNamesNone()
    {
        World w = Make("character/bulwark");
        Assert.Equal("weapon/bone-saw", w.WeaponId(0, 0));
        Assert.Equal("Bulwark", w.Character(0)!.Display);
    }

    /// <summary>Its own, and 2 for holding its Bone Saw.</summary>
    private static float BulwarkArmor => TestContent.Base.Character("character/bulwark").Modifiers.Single(m => m.Stat == "stat/armor").Value + 2f;

    [Fact]
    public void Bulwark_ModifiersApply()
    {
        World baseline = Make("character/baseline"), bulwark = Make("character/bulwark");
        StatDef armor = TestContent.Base.Stats.Get("stat/armor"), move = TestContent.Base.Stats.Get("stat/move-speed");
        Assert.Equal(0f, baseline.PlayerStat(0, armor).Value);
        Assert.Equal(BulwarkArmor, bulwark.PlayerStat(0, armor).Value);
        Assert.Equal(-0.06f, bulwark.PlayerStat(0, move).Value, 4);
        Assert.Equal(1.5f, bulwark.Threat(0), 4);
        Assert.Equal(0.15f, bulwark.ThreatReduction(0), 4);
    }

    [Fact]
    public void Bulwark_TakesLessFromTargetedAttacks_ThreatDrStacksWithArmorUnderTheCap()
    {
        // A Crawler touching the player: contact damage is a targeted attack.
        World bulwark = Make("character/bulwark", new EnemySpawn("enemy/crawler", 0.9f, 0f));
        World baseline = Make("character/baseline", new EnemySpawn("enemy/crawler", 0.9f, 0f));
        bulwark.SetPlayerPosition(0, 0f, 0f);
        baseline.SetPlayerPosition(0, 0f, 0f);
        StepUntilHurt(bulwark);
        StepUntilHurt(baseline);
        PlayerDamageTaken b = bulwark.LastTaken(0)!, a = baseline.LastTaken(0)!;
        Assert.True(b.Targeted);
        Assert.Equal(BulwarkArmor / (BulwarkArmor + 15f), b.ArmorReduction, 3); // a / (a + 15)
        Assert.Equal(0.15f, b.ThreatReduction, 3);
        Assert.Equal(1f - 15f / (BulwarkArmor + 15f) * 0.85f, b.TotalReduction, 3);
        Assert.Equal(0f, a.TotalReduction);
        Assert.True(b.Dealt < a.Dealt);
    }

    [Fact]
    public void ThreatDr_NeverAppliesToUntargetedDamage_AndTheClampAndMinOneHold()
    {
        World w = Make("character/bulwark");
        w.DamagePlayer(0, 10f, -1, DamageKind.Zone);
        Assert.Equal(0f, w.LastTaken(0)!.ThreatReduction);
        w.DamagePlayer(0, 0.5f, -1, DamageKind.Zone);
        Assert.Equal(0.5f, w.LastTaken(0)!.Dealt, 4); // below 1 raw: never raised above the raw amount
        w.DamagePlayer(0, 2f, -1, DamageKind.Zone);
        Assert.True(w.LastTaken(0)!.Dealt >= 1f); // min 1 for a non-dodged hit

        // Huge armor: total reduction stops at playerDrCap.
        var heavy = new World(Heavy.Value, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/wall"] });
        heavy.DamagePlayer(0, 100f, -1, DamageKind.Hit);
        Assert.Equal(TestContent.Base.Combat.PlayerDrCap, heavy.LastTaken(0)!.TotalReduction, 3);
        Assert.Equal(35f, heavy.LastTaken(0)!.Dealt, 2);
    }

    private static readonly Lazy<ContentSet> Heavy = new(() =>
    {
        var c = new TempContent().Pack("p", new()
        {
            ["weapons/saw.json"] = Melee,
            ["characters/wall.json"] = Character("wall", ",\"modifiers\":[{\"stat\":\"stat/armor\",\"op\":\"flat\",\"value\":500}]"),
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    });

    [Fact]
    public void Threat_PullsTargets_FromACloserBaseline()
    {
        // P1 Baseline at the enemy's side, P2 Bulwark 2.4x farther: score = distance / (1 + Threat) picks the Bulwark.
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 2, PlayerCharacters = ["character/baseline", "character/bulwark"], Enemies = [new EnemySpawn("enemy/crawler", 0f, 5f)],
        });
        w.SetPlayerPosition(0, 0f, 3f);   // 2 u away
        w.SetPlayerPosition(1, 0f, 0.2f); // 4.8 u away → 4.8 / 2.5 = 1.92 < 2
        w.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        Assert.Equal(1, w.EnemyTarget(w.Enemies[0].Id));
    }

    [Fact]
    public void BadCharacterFile_IsAnError()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/saw.json"] = Melee,
            ["characters/bad.json"] = Character("bad", ",\"modifiers\":[{\"stat\":\"stat/nope\",\"op\":\"flat\",\"value\":1}],\"cannotUse\":[\"family:nope\"],\"startingWeapons\":[\"weapon/missing\"]")
                .Replace(",\"startingWeapons\":[\"weapon/saw\"]", ""),
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        string report = r.Report.ToString();
        Assert.Contains("stat/nope", report);
        Assert.Contains("family:nope", report);
        Assert.Contains("weapon/missing", report);
    }

    [Fact]
    public void RestrictedFamily_IsRefused_InSetupGiveAndValidation()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/saw.json"] = Melee,
            ["weapons/gun.json"] = Gun,
            ["characters/monk.json"] = Character("monk", ",\"cannotUse\":[\"family:firearm\"]"),
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/monk"] });
        Assert.NotNull(w.WhyCannotHold(0, "weapon/gun"));
        Assert.False(w.AddWeapon(0, "weapon/gun"));
        DebugResult give = DebugConsole.Execute(w, "give weapon gun");
        Assert.False(give.Ok);
        Assert.Contains("can't use firearm weapons", give.Output);
        Assert.Throws<ArgumentException>(() => new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/monk"], PlayerWeapons = ["weapon/gun"] }));

        using var bad = new TempContent().Pack("p", new()
        {
            ["weapons/gun.json"] = Gun,
            ["characters/monk.json"] = Character("monk", ",\"cannotUse\":[\"family:firearm\"]").Replace("weapon/saw", "weapon/gun"),
        });
        Assert.Contains("can't use", bad.Load().Report.ToString());
    }

    [Theory]
    [InlineData("character/baseline")]
    [InlineData("character/bulwark")]
    public void BotRun_WithEachCharacter_Completes(string character)
    {
        BotRunSummary s = BotRunner.Run(TestContent.Base, new BotRunOptions { Seeds = 1, Players = 1, Character = character, Weapons = null });
        Assert.DoesNotContain(s.Problems, p => p.Contains("crashed")); // budget warnings depend on machine load
        Assert.Single(s.Runs);
        Assert.False(s.Runs[0].Crashed);
    }

    private static void StepUntilHurt(World w)
    {
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 120 && w.LastTaken(0) == null; t++) w.Step(commands);
        Assert.NotNull(w.LastTaken(0));
    }
}

public class CharacterSelectTests
{
    [Fact]
    public void Select_ListsUnlocked_WrapsAndStartsWhenAllReady()
    {
        var s = new CharacterSelect(TestContent.Base, 2);
        Assert.All(s.Choices, c => Assert.True(TestContent.Base.StartsUnlocked(c.Id)));
        Assert.Contains(s.Choices, c => c.Id == "character/bulwark");
        s.Move(0, -1); // wraps to the last
        Assert.Equal(s.Choices[^1].Id, s.Current(0).Id);
        s.Confirm(0);
        s.Move(0, 1); // ignored once ready
        Assert.Equal(s.Choices[^1].Id, s.Current(0).Id);
        Assert.False(s.AllReady);
        s.Confirm(1);
        Assert.True(s.AllReady);
        Assert.Equal([s.Choices[^1].Id, s.Choices[0].Id], s.Picks);
        Assert.True(s.Back(1));
        Assert.False(s.Back(1));
    }

    [Fact]
    public void NewCharacterFile_AppearsInSelect_WithNoCodeChange()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["characters/new-kid.json"] = "{\"id\":\"character/new-kid\",\"display\":\"New Kid\",\"role\":\"support\",\"rule\":\"Brand new.\",\"startingWeapons\":[\"weapon/w\"]}",
            ["characters/locked.json"] = "{\"id\":\"character/locked\",\"display\":\"Locked\",\"role\":\"any\",\"startingWeapons\":[\"weapon/w\"],\"unlock\":{\"type\":\"research\",\"cost\":80}}",
            ["registries/unlock-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "unlock-types.json")),
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var s = new CharacterSelect(r.Content!, 1);
        Assert.Equal(["character/new-kid"], s.Choices.Select(x => x.Id));
        Assert.Equal("Brand new.", s.Current(0).Rule);
    }
}
