using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M2 Issue 13 (recipe hints + discovery) and Issue 15 (character restrictions in the shop and fusion).</summary>
public class HintAndRestrictionTests
{
    [Fact]
    public void Hints_DescribeThePartnerByTags_UntilDiscovered()
    {
        var none = new HashSet<string>();
        Assert.Equal(["fuses with a Shock tech weapon", "fuses with a Thermal firearm weapon"], RecipeHints.For(TestContent.Base, "weapon/railgun", none).Order(StringComparer.Ordinal));
        Assert.Equal(["fuses with an aimed firearm weapon", "fuses with an auto tech weapon"], RecipeHints.For(TestContent.Base, "weapon/tesla-coil", none).Order(StringComparer.Ordinal));
        Assert.Equal(["fuses with Tesla Coil → Coilgun", "fuses with a Thermal firearm weapon"], RecipeHints.For(TestContent.Base, "weapon/railgun", new HashSet<string> { "recipe/coilgun" }).Order(StringComparer.Ordinal)); // one found, one still a hint
        Assert.Empty(RecipeHints.For(TestContent.Base, "weapon/coilgun", none));
        Assert.Equal("recipe/coilgun", RecipeHints.MadeBy(TestContent.Base, "weapon/coilgun")!.Id);
    }

    [Fact]
    public void Discovery_PersistsInTheProfile_AndRemovedRecipesAreSkipped()
    {
        string dir = Path.Combine(Path.GetTempPath(), "evolve-hints-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "profile.json");
        try
        {
            ProfileStore.Save(path, new ProfileData { DiscoveredRecipes = ["recipe/coilgun", "recipe/removed-in-an-update"] });
            ProfileLoadResult r = ProfileStore.Load(path, TestContent.Base);
            Assert.Equal(["recipe/coilgun"], ProfileStore.Installed(r.Profile.DiscoveredRecipes, TestContent.Base));
            Assert.Contains("recipe/removed-in-an-update", r.DormantIds); // kept for when it comes back (Q-102)
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>A test pack with a character that can't hold firearms, and a firearm recipe.</summary>
    private static ContentSet BannedContent()
    {
        string Read(string rel) => File.ReadAllText(Path.Combine(TestContent.ContentRoot, "base", rel));
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/saw.json"] = TempContent.Weapon("saw", tags: "\"mode:auto\",\"family:melee\",\"delivery:strike\",\"tier:1\""),
            ["weapons/gun.json"] = TempContent.Weapon("gun"),
            ["weapons/evo.json"] = TempContent.Weapon("evo", tags: "\"mode:auto\",\"family:firearm\",\"delivery:projectile\",\"tier:evolved\""),
            ["recipes/r.json"] = "{\"id\":\"recipe/r\",\"parents\":[\"weapon/saw\",\"weapon/gun\"],\"result\":\"weapon/evo\"}",
            ["characters/brawler.json"] = "{\"id\":\"character/brawler\",\"display\":\"Brawler\",\"role\":\"tank\",\"startingWeapons\":[\"weapon/saw\"],\"cannotUse\":[\"family:firearm\"]}",
            ["registries/wave-types.json"] = Read("registries/wave-types.json"),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", extra: ",\"threatCost\":1"),
            ["waves/w.json"] = "{\"id\":\"wave/w\",\"display\":\"w\",\"type\":\"wave-type/survive\",\"params\":{\"seconds\":1},"
                + "\"spawns\":{\"pool\":[\"enemy/dummy\"],\"startDelaySeconds\":0,\"minPlayerDistance\":2,\"budget\":{\"threat\":0.001,\"seconds\":1,\"curve\":[0,1],\"eliteChance\":0}}}",
            ["runs/r.json"] = "{\"id\":\"run/r\",\"display\":\"r\",\"waves\":[\"wave/w\",\"wave/w\"]}",
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    [Fact]
    public void BannedFamilies_AreNeverStocked_AndCantBeFusedInto()
    {
        ContentSet content = BannedContent();
        for (ulong seed = 1; seed <= 15; seed++)
        {
            var w = new World(content, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/brawler"], Run = "run/r", Seed = seed });
            w.EndWaveNow(win: true);
            foreach (ShopOffer? o in w.ShopOffers(0)) Assert.NotEqual("weapon/gun", o?.Id);
        }
        var world = new World(content, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/brawler"] });
        Assert.NotNull(world.WhyCannotHold(0, "weapon/evo")); // a fusion result in a banned family is blocked too (Fuse checks it)
    }
}
