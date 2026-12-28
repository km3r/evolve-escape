using Evolve.Core.Content;
using Evolve.Core.Profile;

namespace Evolve.Core.Tests;

/// <summary>The codex (ui-ux §25): what each category lists, what a profile has of it, and that a locked entry gives nothing away.</summary>
public class CodexTests
{
    private static ContentSet C => TestContent.Base;
    private static readonly string[] Runs = ["run/biome-1", "run/two-biomes"];
    private static Codex New(params string[] runs) => new(C, runs.Length > 0 ? runs : Runs);

    private static CodexCategoryDef Def(string source, int order = 0) => new("codex/" + source, order, source, source.ToUpperInvariant(), "codex-source/" + source, "");

    private static IReadOnlyList<CodexEntry> Entries(string source, ProfileData p, Codex? codex = null)
    {
        codex ??= New();
        return Assert.Single(codex.Build([Def(source)], codex.View(p))).Entries;
    }

    private static string[] Known(string source, ProfileData p) => [.. Entries(source, p).Where(e => e.Known).Select(e => e.Id)];

    [Fact]
    public void Lists_come_from_the_content_and_split_it_without_overlap()
    {
        var p = new ProfileData();
        Assert.Equal(C.CharacterList.Count, Entries("characters", p).Count);
        Assert.Equal(C.ItemList.Count, Entries("items", p).Count);
        Assert.Equal(C.MutationList.Count, Entries("implants", p).Count + Entries("serums", p).Count);
        Assert.All(Entries("serums", p), e => Assert.Equal(MutationKind.Serum, C.Mutation(e.Id).Kind));
        Assert.Equal(C.StrainList.Count, Entries("strains", p).Count);
        string[] weapons = [.. Entries("weapons", p).Select(e => e.Id)], evolved = [.. Entries("evolved", p).Select(e => e.Id)];
        Assert.Equal(C.RecipeList.Count, evolved.Length);
        Assert.Empty(weapons.Intersect(evolved));
        Assert.Equal(C.WeaponList.Where(w => !w.Part).Select(w => w.Id).Order(), weapons.Concat(evolved).Order()); // a weapon's hidden parts aren't entries
    }

    [Fact]
    public void Unlocks_use_what_is_available_so_starting_content_is_known()
    {
        var fresh = new ProfileData();
        Assert.Contains("character/baseline", Known("characters", fresh)); // starts unlocked, never in the profile
        Assert.DoesNotContain("character/triage", Known("characters", fresh));
        Assert.DoesNotContain("mutation/stim-injectors", Known("implants", fresh)); // Triage's own
        var bought = fresh with { Unlocks = ["character/triage", "weapon/auto-shotgun"] };
        Assert.Contains("character/triage", Known("characters", bought));
        Assert.Contains("mutation/stim-injectors", Known("implants", bought));
        Assert.Contains("weapon/auto-shotgun", Known("weapons", bought));
        Assert.Equal(UnlockRules.Available(C, bought).Length,
            new[] { "characters", "weapons", "items", "implants", "serums" }.Sum(s => Known(s, bought).Length) + UnlockRules.Available(C, bought).Count(id => C.HasWeapon(id) && (C.Weapon(id).Part || C.RecipeList.Any(r => r.Result == id))));
    }

    [Fact]
    public void An_evolved_weapon_is_known_once_fused_and_never_spoiled_before()
    {
        var fresh = new ProfileData();
        Codex codex = New();
        Assert.Empty(Known("evolved", fresh)); // "available" isn't enough: every Evolved weapon starts unlocked
        Assert.Equal(["weapon/coilgun"], Known("evolved", fresh with { DiscoveredRecipes = ["recipe/coilgun", "recipe/not-installed"] }));
        foreach (ProfileData p in new[] { fresh, new ProfileData { Unlocks = ["weapon/auto-shotgun"] } })
            foreach (RecipeDef r in C.RecipeList)
            {
                string how = string.Join("\n", codex.HowTo(r.Result, p, codex.View(p)));
                Assert.NotEmpty(how);
                foreach (string id in r.Parents.Append(r.Result)) Assert.DoesNotContain(C.Weapon(id).Display, how, StringComparison.OrdinalIgnoreCase);
            }
        RecipeDef locked = C.RecipeList.First(r => r.Parents.Contains("weapon/auto-shotgun"));
        Assert.Equal(["Fuse two weapons. One of them is still locked."], codex.HowTo(locked.Result, fresh, codex.View(fresh)));
    }

    [Fact]
    public void A_locked_entry_says_how_to_get_it()
    {
        var p = new ProfileData { ResearchData = 64 };
        Codex codex = New();
        CodexView v = codex.View(p);
        Assert.Equal(["Costs 80 research data. You have 64.", "Unlock it in the LAB."], codex.HowTo("character/triage", p, v));
        IReadOnlyList<string> exclusive = codex.HowTo("mutation/stim-injectors", p, v);
        Assert.Equal("Comes with a subject you haven't unlocked.", exclusive[0]);
        Assert.Equal(codex.HowTo("character/triage", p, v), exclusive.Skip(1));
        Assert.Contains(ChallengeRules.Status(C, p, "challenge/steady-hand")!.Description, codex.HowTo("character/sightline", p, v));
        foreach (string id in C.CharacterList.Select(c => c.Id).Concat(C.ItemList.Select(i => i.Id)).Concat(C.MutationList.Select(m => m.Id)).Where(id => !v.Available.Contains(id)))
        {
            Assert.NotEmpty(codex.HowTo(id, p, v));
            Assert.DoesNotContain(UnlockRules.Display(C, id), string.Join("\n", codex.HowTo(id, p, v)));
        }
    }

    [Fact]
    public void Biomes_and_enemies_are_the_ones_players_can_reach()
    {
        Codex codex = New();
        Assert.Equal(["biome/containment", "biome/overgrown-labs"], codex.Biomes);
        string[] foes = [.. Entries("enemies", new()).Select(e => e.Id)], bosses = [.. Entries("bosses", new()).Select(e => e.Id)];
        Assert.Equal("enemy/crawler", foes[0]); // in the order a run meets them
        Assert.Contains("enemy/hatchling", foes); // spawned by a Hive Node, in no pool
        Assert.Contains("enemy/splitling", foes);
        Assert.DoesNotContain("enemy/cutter", foes); // only in the lift's test run
        Assert.DoesNotContain(foes.Concat(bosses), id => C.Enemy(id).ObjectiveTarget); // vents, nests and terminals aren't creatures
        Assert.Equal(["enemy/warden-unit", "enemy/lockdown-core", "enemy/brood-claw", "enemy/brood-maw", "enemy/specimen-zero"], bosses);
        Assert.Equal("Mini-boss", codex.RoleOf("enemy/brood-maw"));
        Assert.Equal("Boss", codex.RoleOf("enemy/specimen-zero"));
        // Met off the menu's runs: listed all the same.
        Assert.Contains("enemy/cutter", Entries("enemies", new ProfileData { Met = ["enemy/cutter"] }).Select(e => e.Id));
        // Another run on the menu brings its biome with no code edit.
        Assert.Contains("biome/long-lift", New("run/lift-test").Biomes);
    }

    [Fact]
    public void Met_marks_once_keeps_unknown_ids_and_counts_only_installed_ones()
    {
        var p = new ProfileData { Met = ["enemy/from-an-add-on"] };
        ProfileData next = Codex.MarkMet(p, ["enemy/crawler", "biome/containment"]);
        Assert.Equal(["biome/containment", "enemy/crawler", "enemy/from-an-add-on"], next.Met);
        Assert.Same(next, Codex.MarkMet(next, ["enemy/crawler"])); // nothing new: nothing to save
        Assert.Equal(["enemy/crawler"], Known("enemies", next));
        Assert.Equal(["biome/containment"], Known("biomes", next));
        Codex codex = New();
        Assert.Equal("Found in Containment", codex.FoundIn("enemy/crawler", codex.View(next))); // it's in both; only one was visited
    }

    [Fact]
    public void An_old_save_gets_credit_for_what_it_proves()
    {
        Assert.Empty(Known("biomes", new()));
        Assert.Empty(Known("enemies", new()));
        var played = new ProfileData { RunsEnded = 3 };
        Assert.Equal(["biome/containment"], Known("biomes", played));
        Assert.Equal(C.Wave("wave/cellblock-survive").Def.Spawns.Pool.Order(), Known("enemies", played).Order()); // the first fight
        Assert.Empty(Known("bosses", played));
        ProfileData won = played with { RunsCleared = 1 };
        Assert.Equal(["enemy/warden-unit", "enemy/lockdown-core"], Known("bosses", won));
        Assert.Equal(["biome/containment"], Known("biomes", won));
        Assert.Empty(won.Met); // read, never written back
    }

    [Fact]
    public void Old_profiles_load_and_met_ids_survive_a_save()
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-codex-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "profile.json");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, """{ "version": 2, "runsEnded": 1, "unlocks": ["character/triage"] }""");
            ProfileLoadResult old = ProfileStore.Load(path, C);
            Assert.Empty(old.Profile.Met);
            Assert.Empty(old.Notices);
            ProfileStore.Save(path, Codex.MarkMet(old.Profile, ["enemy/crawler", "enemy/from-an-add-on"]));
            ProfileLoadResult again = ProfileStore.Load(path, C);
            Assert.Equal(["enemy/crawler", "enemy/from-an-add-on"], again.Profile.Met); // dormant, kept (Q-102)
            Assert.Equal(["character/triage"], again.Profile.Unlocks);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Categories_keep_their_order_and_skip_unknown_sources()
    {
        Codex codex = New();
        IReadOnlyList<CodexCategory> cats = codex.Build([Def("items", 2), Def("strains", 1), Def("no-such-thing", 0)], codex.View(new()));
        Assert.Equal(["strains", "items"], cats.Select(c => c.Def.Label));
        Assert.Equal((C.StrainList.Count, C.StrainList.Count), (cats[0].Known, cats[0].Total));
        Assert.Equal((C.ItemList.Count - 2, C.ItemList.Count), (cats[1].Known, cats[1].Total)); // two items are bought in the Lab
    }
}
