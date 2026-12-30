using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M4 Issue 6: unlock blocks, the unlock lint, the <see cref="WorldSetup.Available"/> snapshot and what reads it.</summary>
public class UnlockTests
{
    private static ContentSet C => TestContent.Base;
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static readonly string[] Locked =
    [
        "character/breaker", "character/carrier", "character/meltdown", // Q-220; their exclusives follow them
        "character/sightline", "character/swarm-host", "character/the-gambler", "character/triage", "character/twin", // M4 Issue 12 (Q-114); their exclusives follow them
        "item/minimalist-kit", "item/ricochet-rounds", "mutation/accelerant-serum", "mutation/brood-serum", "mutation/carapace-nest", "mutation/core-breach", "mutation/donor-serum", "mutation/hypertrophy-serum", "mutation/hypothermic-serum",
        "mutation/incubator", "mutation/jackpot-gland", "mutation/mutagen-serum", "mutation/overclock-serum", "mutation/reflex-serum", "mutation/spotter-lens", "mutation/stim-injectors", "mutation/synced-cortex", "mutation/wrecking-knuckles", "weapon/auto-shotgun",
    ];

    private static string[] Fresh => UnlockRules.Available(C, []);

    /// <summary>Every lockable ID the fresh snapshot leaves out.</summary>
    private static HashSet<string> LockedIn(string[] available)
    {
        var all = C.CharacterList.Select(x => x.Id).Concat(C.WeaponList.Select(x => x.Id)).Concat(C.ItemList.Select(x => x.Id)).Concat(C.MutationList.Select(x => x.Id));
        return [.. all.Except(available)];
    }

    // ---------------------------------------------------------------- data

    [Fact]
    public void TheSpecTable_IsInData()
    {
        Assert.Equal(Locked, LockedIn(Fresh).Order(StringComparer.Ordinal));
        Assert.All(C.CharacterList.Where(ch => ch.Id is not ("character/triage" or "character/sightline" or "character/meltdown" or "character/carrier" or "character/swarm-host" or "character/the-gambler" or "character/twin" or "character/breaker")), ch => Assert.True(C.StartsUnlocked(ch.Id))); // Q-114: the 4 current characters start
        Assert.Equal(80, C.UnlockOf("character/triage")!.Cost);
        Assert.Equal((100, "challenge/bare-hands", "challenge/high-roller"), (C.UnlockOf("character/twin")!.Cost, C.UnlockOf("character/breaker")!.Challenge, C.UnlockOf("character/the-gambler")!.Challenge));
        Assert.Equal("challenge/steady-hand", C.UnlockOf("character/sightline")!.Challenge);
        Assert.Equal((80, "challenge/outbreak"), (C.UnlockOf("character/meltdown")!.Cost, C.UnlockOf("character/carrier")!.Challenge));
        Assert.True(C.StartsUnlocked("mutation/stim-injectors") && C.StartsUnlocked("mutation/spotter-lens")); // own rule start; follow the character
        Assert.Equal(30, C.UnlockOf("weapon/auto-shotgun")!.Cost);
        Assert.Equal([25, 25, 25, 25, 25, 25, 25], new[] { "accelerant", "mutagen", "brood", "donor", "hypertrophy", "overclock", "reflex" }.Select(n => C.UnlockOf($"mutation/{n}-serum")!.Cost!.Value));
        Assert.Equal((35, 45), (C.UnlockOf("item/minimalist-kit")!.Cost, C.UnlockOf("item/ricochet-rounds")!.Cost));
        UnlockDef cold = C.UnlockOf("mutation/hypothermic-serum")!;
        Assert.Equal(("challenge", "challenge/cold-storage"), (cold.Type, cold.Challenge));
        Assert.Equal("Cold Storage", C.Challenge("challenge/cold-storage")!.Display);
        Assert.True(C.Contains("challenge/cold-storage")); // a known ID for the profile's dormant check
    }

    [Fact]
    public void Unlocking_AddsTheId_AndExclusivesFollowTheirCharacter()
    {
        Assert.Contains("weapon/auto-shotgun", UnlockRules.Available(C, ["weapon/auto-shotgun"]));
        Assert.Contains("mutation/hypothermic-serum", UnlockRules.Available(C, ["mutation/hypothermic-serum", "item/not-installed"]));
        using var c = new TempContent().Pack("p", new()
        {
            ["registries/unlock-types.json"] = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "unlock-types.json")),
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["characters/a.json"] = """{"id":"character/a","display":"A","role":"any","startingWeapons":["weapon/w"]}""",
            ["characters/b.json"] = """{"id":"character/b","display":"B","role":"any","startingWeapons":["weapon/w"],"unlock":{"type":"research","cost":80}}""",
            ["mutations/b-gland.json"] = """{"id":"mutation/b-gland","display":"B Gland","kind":"serum","strain":"strain:cryo","exclusive":"character/b"}""",
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Equal(["character/a", "weapon/w"], UnlockRules.Available(r.Content!, []));
        Assert.Equal(["character/a", "character/b", "mutation/b-gland", "weapon/w"], UnlockRules.Available(r.Content!, ["character/b"]));
        // Select: B is shown locked with its condition; Random picks only A.
        var s = new SelectState(r.Content!, UnlockRules.Available(r.Content!, []).Where(r.Content!.HasCharacter));
        Assert.True(s.IsLocked(r.Content!.CharacterList.Single(x => x.Id == "character/b")));
        UnlockCondition u = UnlockRules.Condition(r.Content!, "character/b", new ProfileData { ResearchData = 64 })!;
        Assert.Equal(("RESEARCH", "80 · you have 64", "16 more · unlock in the LAB (main menu)", false), (u.Kind, u.Line, u.Detail, u.Affordable));
        Assert.True(UnlockRules.Condition(r.Content!, "character/b", new ProfileData { ResearchData = 90 })!.Affordable);
        Assert.Null(UnlockRules.Condition(r.Content!, "character/a", new ProfileData()));
    }

    [Fact]
    public void AddonUnlockBlocks_AndChallenges_LoadWithNoCodeChange()
    {
        ContentSet c = AddonContent.Set;
        Assert.False(c.StartsUnlocked("item/sonic-amp"));
        Assert.Equal("challenge/echo-hunt", c.UnlockOf("item/sonic-amp")!.Challenge);
        Assert.Equal("Echo Hunt", c.Challenge("challenge/echo-hunt")!.Display);
        Assert.DoesNotContain("item/sonic-amp", UnlockRules.Available(c, []));
        Assert.Contains("item/sonic-amp", UnlockRules.Available(c, ["item/sonic-amp"]));
        Assert.Contains("weapon/sonic-emitter", UnlockRules.Available(c, []));
    }

    // ---------------------------------------------------------------- the lint

    private static ValidationReport Lint(Dictionary<string, string> files)
    {
        files.TryAdd("registries/unlock-types.json", File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", "registries", "unlock-types.json")));
        using var c = new TempContent().Pack("p", files);
        return c.Load().Report;
    }

    private const string EvolvedTags = "\"mode:hybrid\",\"family:firearm\",\"family:tech\",\"delivery:beam\",\"tier:evolved\"";

    [Fact]
    public void TheLint_ReportsEachBrokenBlock()
    {
        ValidationReport r = Lint(new()
        {
            ["weapons/a.json"] = TempContent.Weapon("a"),
            ["weapons/b.json"] = TempContent.Weapon("b", extra: ",\"unlock\":{\"type\":\"research\",\"cost\":0}"),
            ["weapons/c.json"] = TempContent.Weapon("c", extra: ",\"unlock\":{\"type\":\"bribe\"}"),
            ["weapons/d.json"] = TempContent.Weapon("d", extra: ",\"unlock\":{\"type\":\"challenge\",\"challenge\":\"challenge/missing\"}"),
            ["weapons/e.json"] = TempContent.Weapon("e", tags: EvolvedTags, extra: ",\"unlock\":{\"type\":\"research\",\"cost\":20}"),
            ["weapons/f.json"] = TempContent.Weapon("f", extra: ",\"unlock\":{\"type\":\"start\",\"cost\":20}"),
            ["challenges/idle.json"] = """{"id":"challenge/idle","display":"Idle"}""",
        });
        Assert.Contains(r.Errors, e => e.File == "p/weapons/b.json" && e.Field == "unlock.cost");
        Assert.Contains(r.Errors, e => e.File == "p/weapons/c.json" && e.Field == "unlock.type" && e.Message.Contains("bribe"));
        Assert.Contains(r.Errors, e => e.File == "p/weapons/d.json" && e.Field == "unlock.challenge");
        Assert.Contains(r.Errors, e => e.File == "p/weapons/e.json" && e.Field == "unlock" && e.Message.Contains("Evolved"));
        Assert.Contains(r.Errors, e => e.File == "p/weapons/f.json" && e.Field == "unlock.cost");
        Assert.Contains(r.Errors, e => e.File == "p/challenges/idle.json" && e.Message.Contains("unlocks nothing"));
    }

    [Fact]
    public void TheLint_GuardsStarterKits_AndWarnsAboutHiddenRecipes()
    {
        ValidationReport r = Lint(new()
        {
            ["weapons/a.json"] = TempContent.Weapon("a", extra: ",\"unlock\":{\"type\":\"research\",\"cost\":20}"),
            ["weapons/b.json"] = TempContent.Weapon("b"),
            ["weapons/ab.json"] = TempContent.Weapon("ab", tags: EvolvedTags),
            ["recipes/ab.json"] = """{"id":"recipe/ab","parents":["weapon/a","weapon/b"],"result":"weapon/ab"}""",
            ["characters/k.json"] = """{"id":"character/k","display":"K","role":"any","startingWeapons":["weapon/a"]}""",
        });
        Assert.Contains(r.Errors, e => e.File == "p/characters/k.json" && e.Field == "startingWeapons[0]");
        ValidationIssue w = Assert.Single(r.Warnings, x => x.File == "p/recipes/ab.json");
        Assert.Contains("weapon/a", w.Message); // lists the locked parent, never an error (Q-115)
        Assert.DoesNotContain(r.Errors, e => e.File == "p/recipes/ab.json");
    }

    [Fact]
    public void TheLint_KeepsTheFreshPoolWhole()
    {
        string Serum(string n, string extra = "") => $"{{\"id\":\"mutation/{n}\",\"display\":\"{n}\",\"kind\":\"serum\",\"strain\":\"strain:cryo\"{extra}}}";
        string Implant(string n, string slot, string extra = "") => $"{{\"id\":\"mutation/{n}\",\"display\":\"{n}\",\"kind\":\"implant\",\"strain\":\"strain:cryo\",\"slot\":\"{slot}\"{extra}}}";
        const string Lock = ",\"unlock\":{\"type\":\"research\",\"cost\":25}";
        ValidationReport r = Lint(new()
        {
            ["weapons/fire.json"] = TempContent.Weapon("fire", tags: "\"mode:auto\",\"family:firearm\",\"delivery:projectile\",\"tier:1\",\"element:thermal\"", extra: Lock),
            ["weapons/plain.json"] = TempContent.Weapon("plain"),
            ["characters/k.json"] = """{"id":"character/k","display":"K","role":"any","startingWeapons":["weapon/plain"]}""",
            ["strains/cryo.json"] = """{"id":"strain/cryo","display":"Cryo","tag":"strain:cryo","sets":[{"count":2},{"count":3}]}""",
            ["mutations/s1.json"] = Serum("s1"),
            ["mutations/s2.json"] = Serum("s2", Lock),
            ["mutations/s3.json"] = Serum("s3", Lock),
            ["mutations/i1.json"] = Implant("i1", "slot:head"),
            ["mutations/i2.json"] = Implant("i2", "slot:arms", Lock),
            ["mutations/i3.json"] = Implant("i3", "slot:legs", Lock),
        });
        Assert.Contains(r.Errors, e => e.File == "p/weapons/fire.json" && e.Message.Contains("element:thermal"));
        Assert.Contains(r.Errors, e => e.Field == "unlock" && e.Message.Contains("Cryo keeps 2")); // ≥ 3 per strain
        Assert.Contains(r.Errors, e => e.File == "p/characters/k.json" && e.Message.Contains("1 serums")); // G13: starting picks need 3
        Assert.Contains(r.Errors, e => e.File == "p/characters/k.json" && e.Message.Contains("1 implants"));
    }

    [Fact]
    public void TheBaseContent_PassesTheLint_AndOnlyTheShotgunsFusionsWaitForAnUnlock()
    {
        LoadResult r = ContentLoader.Load(TestContent.ContentRoot);
        Assert.True(r.Ok, r.Report.ToString());
        // On purpose: the Auto-Shotgun is a research unlock (breacher.md, dragons-breath.md "Unlock").
        Assert.Equal(["base/recipes/breacher.json", "base/recipes/dragons-breath.json"],
            r.Report.Warnings.Where(w => w.Field is "unlock" or "parents").Select(w => w.File).Order(StringComparer.Ordinal));
    }

    // ---------------------------------------------------------------- the snapshot in the sim

    [Fact]
    public void NoSnapshot_MeansEverything_AndANormalAllUnlockedRun_MatchesTheOldHashes()
    {
        string[] all = UnlockRules.Available(C, Locked);
        Assert.Empty(LockedIn(all));
        foreach (string[]? available in new[] { null, all })
        {
            var s = new RunSession(C, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/security-smg", "weapon/flare-pistol"], Run = "run/biome-1", Seed = 4, Available = available });
            foreach (string id in Locked) Assert.True(s.World.IsAvailable(id));
        }
        var a = new RunSession(C, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/security-smg", "weapon/flare-pistol"], Run = "run/biome-1", Seed = 4 });
        var b = new RunSession(C, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/security-smg", "weapon/flare-pistol"], Run = "run/biome-1", Seed = 4, Available = all });
        foreach (RunSession s in new[] { a, b })
        {
            s.Console("god all on");
            for (int t = 0; t < 40 * SimConstants.TickRate && s.World.RunOutcome == RunOutcome.Running; t++)
            {
                BotBreak.Act(s);
                var cmds = new PlayerCommand[SimConstants.MaxPlayers];
                BotInput.Fill(s.World, cmds);
                s.Step(cmds);
            }
        }
        Assert.Equal(a.World.ComputeHash(), b.World.ComputeHash());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ASeedSweep_NeverOffersALockedId(int players) // TP-m4-30
    {
        string[] fresh = Fresh;
        HashSet<string> locked = LockedIn(fresh);
        int offers = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var s = new RunSession(C, new WorldSetup
            {
                PlayerCount = players, PlayerLoadouts = [.. Enumerable.Repeat<string[]>(["weapon/security-smg", "weapon/flare-pistol"], players)],
                Run = "run/biome-1", Seed = seed, Available = fresh,
            });
            World w = s.World;
            s.Console("god all on");
            int limit = 300 * SimConstants.TickRate * C.RunSlotCount("run/biome-1");
            var cmds = new PlayerCommand[SimConstants.MaxPlayers];
            while (w.Tick < limit && w.RunOutcome == RunOutcome.Running)
            {
                for (int p = 0; p < players; p++)
                {
                    foreach (ShopOffer? o in w.ShopOffers(p))
                        if (o is ShopOffer so) { offers++; Assert.DoesNotContain(so.Id, locked); }
                    if (w.CurrentOffer(p) is PickOffer pick)
                        foreach (PickCard card in pick.Cards) { offers++; Assert.DoesNotContain(card.Id, locked); }
                }
                BotBreak.Act(s);
                BotInput.Fill(w, cmds);
                s.Step(cmds);
            }
            Assert.NotEqual(RunOutcome.Running, w.RunOutcome);
            for (int p = 0; p < players; p++)
            {
                Assert.DoesNotContain(w.Items(p), locked.Contains);
                Assert.DoesNotContain(w.Mutations(p), locked.Contains);
                for (int i = 0; i < w.WeaponCount(p); i++) Assert.DoesNotContain(w.WeaponId(p, i), locked);
            }
        }
        Assert.True(offers > 100, $"only {offers} offers seen");
    }

    [Fact]
    public void ALockedRecipeParent_HidesTheRecipe_TheHint_AndTheFusion()
    {
        string[] available = [.. Fresh.Where(id => id is not ("weapon/tesla-coil" or "weapon/flare-pistol"))]; // both of its partners
        var s = new RunSession(C, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/railgun"]], Run = "run/biome-1", Seed = 2, Available = available });
        World w = s.World;
        Assert.NotNull(C.RecipeFor("weapon/railgun", "weapon/tesla-coil"));
        Assert.Null(w.RecipeFor("weapon/railgun", "weapon/tesla-coil"));
        Assert.Empty(RecipeHints.For(C, "weapon/railgun", [], w.IsAvailable)); // the hint never names a locked partner
        Assert.NotEmpty(RecipeHints.For(C, "weapon/railgun", []));
        Assert.DoesNotContain(w.PreviewWeapon(0, "weapon/railgun", 2).Partners, fp => fp.PartnerId == "weapon/tesla-coil");
        Assert.Contains(new World(C, w.Setup with { Available = null }).PreviewWeapon(0, "weapon/railgun", 2).Partners, fp => fp.PartnerId == "weapon/tesla-coil");
        // A debug-given locked weapon still can't fuse (no recipe this run).
        Assert.True(s.Console("give weapon tesla-coil 1 2").Ok);
        Assert.True(s.Console("give weapon railgun 1 2").Ok);
        Assert.Null(w.RecipeFor(0, 0, 1));
    }

    [Fact]
    public void TheSnapshot_IsInTheReplay_AndTheReplayVerifies()
    {
        string[] fresh = Fresh;
        var s = new RunSession(C, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/biome-1", Seed = 5, Available = fresh },
                               new RunSessionOptions { CheckpointInterval = 30 });
        for (int t = 0; t < 120; t++) s.Step(Idle);
        Assert.True(s.Console("wave win").Ok);
        for (int t = 0; t < 60; t++) { BotBreak.Act(s); s.Step(Idle); }
        string path = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"), "r.replay.json");
        ReplayFile.Save(path, s.BuildReplay());
        ReplayData back = ReplayFile.Load(path);
        Assert.Equal(fresh, back.Setup.Available);
        Assert.True(ReplayVerifier.Verify(C, back).Ok);
        // A setup recorded before M4 (no "available") reads as "everything".
        var json = new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase };
        Assert.Null(System.Text.Json.JsonSerializer.Deserialize<WorldSetup>("""{"playerCount":1,"seed":3}""", json)!.Available);
    }

    // ---------------------------------------------------------------- debug commands

    [Fact]
    public void ProfileConsole_ResearchUnlockLock()
    {
        var p = new ProfileData { ResearchData = 5 };
        (bool ok, ProfileData next, _) = ProfileConsole.Execute(C, p, "research add 20")!.Value;
        Assert.True(ok);
        Assert.Equal(25, next.ResearchData);
        Assert.Equal(0, ProfileConsole.Execute(C, p, "research add -50")!.Value.Profile.ResearchData);
        Assert.Equal(int.MaxValue, ProfileConsole.Execute(C, new ProfileData { ResearchData = int.MaxValue }, "research add 2147483647")!.Value.Profile.ResearchData); // E09
        ProfileData u = ProfileConsole.Execute(C, p, "unlock weapon/auto-shotgun")!.Value.Profile;
        Assert.Equal(["weapon/auto-shotgun"], u.Unlocks);
        Assert.Contains("weapon/auto-shotgun", UnlockRules.Available(C, u));
        Assert.Empty(ProfileConsole.Execute(C, u, "lock weapon/auto-shotgun")!.Value.Profile.Unlocks);
        Assert.False(ProfileConsole.Execute(C, p, "unlock weapon/security-smg")!.Value.Ok); // starts unlocked
        Assert.False(ProfileConsole.Execute(C, p, "unlock enemy/crawler")!.Value.Ok);
        Assert.Null(ProfileConsole.Execute(C, p, "god all on")); // a sim line: not the profile's
    }
}
