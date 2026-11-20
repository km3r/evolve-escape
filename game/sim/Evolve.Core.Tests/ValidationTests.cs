using Evolve.Core.Content;

namespace Evolve.Core.Tests;

/// <summary>M0 Issue 6: fixture sets with known errors, recipe-graph rules, and the last-valid fallback.</summary>
public class ValidationTests
{
    private const string EvolvedTags = "\"mode:hybrid\",\"family:firearm\",\"family:tech\",\"delivery:beam\",\"tier:evolved\"";

    [Fact]
    public void EvolvedWeapon_CantBeAFusionParent()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/railgun.json"] = TempContent.Weapon("railgun", extra: ",\"fusesWith\":[\"weapon/coilgun\"]"),
            ["weapons/coilgun.json"] = TempContent.Weapon("coilgun", tags: EvolvedTags),
        });
        ValidationIssue issue = Assert.Single(c.Load().Report.Errors);
        Assert.Equal("fusesWith[0]", issue.Field);
        Assert.Contains("Evolved", issue.Message);
    }

    [Fact]
    public void EvolvedWeapon_CantListPartners()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/a.json"] = TempContent.Weapon("a"),
            ["weapons/coilgun.json"] = TempContent.Weapon("coilgun", tags: EvolvedTags, extra: ",\"fusesWith\":[\"weapon/a\"]"),
        });
        Assert.Contains(c.Load().Report.Errors, e => e.File == "p/weapons/coilgun.json" && e.Field == "fusesWith");
    }

    [Fact]
    public void KnownErrorFixtures_EachReportTheirExactProblem()
    {
        using var c = new TempContent()
            .Pack("a", new()
            {
                ["weapons/tagged.json"] = TempContent.Weapon("tagged", tags: "\"mode:auto\",\"family:laser\",\"delivery:projectile\",\"tier:1\""),
                ["weapons/linked.json"] = TempContent.Weapon("linked", extra: ",\"fusesWith\":[\"weapon/missing\"]"),
                ["enemies/dup.json"] = TempContent.Enemy("dup"),
            })
            .Pack("b", new() { ["enemies/dup.json"] = TempContent.Enemy("dup") }, withBaseTags: false, dependsOn: ["a"]);

        ValidationIssue[] errors = c.Load().Report.Errors.ToArray();
        Assert.Equal(3, errors.Length);
        Assert.Contains(errors, e => e.File == "a/weapons/tagged.json" && e.Message.Contains("family:laser"));
        Assert.Contains(errors, e => e.File == "a/weapons/linked.json" && e.Message.Contains("weapon/missing"));
        Assert.Contains(errors, e => e.File == "b/enemies/dup.json" && e.Message.Contains("already defined"));
    }

    [Fact]
    public void Fallback_LoadsLastValidContent_OnlyWhenAllowed()
    {
        using var good = new TempContent().Pack("base", new() { ["enemies/e.json"] = TempContent.Enemy("e", hp: 33) });
        using var bad = new TempContent().Pack("base", new() { ["enemies/e.json"] = "{ broken" });
        string cache = Path.Combine(Path.GetTempPath(), "evolve-tests", "cache-" + Guid.NewGuid().ToString("N"));
        try
        {
            FallbackLoadResult first = ContentCache.LoadWithFallback(good.Root, cache, allowFallback: true);
            Assert.True(first.Result.Ok);
            Assert.False(first.UsedFallback);
            Assert.True(File.Exists(Path.Combine(cache, "manifest.json")), "a good load should refresh the cache");

            FallbackLoadResult release = ContentCache.LoadWithFallback(bad.Root, cache, allowFallback: true);
            Assert.True(release.Result.Ok);
            Assert.True(release.UsedFallback);
            Assert.True(release.PrimaryReport.HasErrors, "the failure must still be reported");
            Assert.Equal(33, release.Result.Content!.Enemy("enemy/e").Stats.Hp);

            FallbackLoadResult dev = ContentCache.LoadWithFallback(bad.Root, cache, allowFallback: false);
            Assert.False(dev.Result.Ok);
            Assert.False(dev.UsedFallback);
        }
        finally
        {
            if (Directory.Exists(cache)) Directory.Delete(cache, recursive: true);
        }
    }

    [Fact]
    public void Fallback_WithNoCache_ReportsTheErrors()
    {
        using var bad = new TempContent().Pack("base", new() { ["enemies/e.json"] = "{ broken" });
        FallbackLoadResult r = ContentCache.LoadWithFallback(bad.Root, Path.Combine(Path.GetTempPath(), "evolve-tests", "none-" + Guid.NewGuid().ToString("N")), allowFallback: true);
        Assert.False(r.Result.Ok);
        Assert.False(r.UsedFallback);
    }

    [Theory]
    [InlineData("[1, 1.6, 2.1]")]
    [InlineData("[1, 0, 2.1, 2.6]")]
    public void RewardByPlayers_NeedsFourPositiveValues(string values) // Q-152 (a)
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["enemies/boss.json"] = TempContent.Enemy("boss", extra: $",\"rewardByPlayers\":{values}"),
        });
        Assert.Contains(c.Load().Report.Errors, e => e.Field == "rewardByPlayers");
    }
}

