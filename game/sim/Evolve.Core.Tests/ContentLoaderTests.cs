using Evolve.Core.Content;

namespace Evolve.Core.Tests;

public class ContentLoaderTests
{
    [Fact]
    public void BasePack_LoadsWithoutErrors()
    {
        LoadResult r = ContentLoader.Load(TestContent.ContentRoot);
        Assert.True(r.Ok, r.Report.ToString());
        Assert.True(r.Content!.HasWeapon("weapon/security-smg"));
        Assert.True(r.Content.HasWeapon("weapon/auto-shotgun"));
        Assert.True(r.Content.HasEnemy("enemy/crawler"));
        Assert.True(r.Content.Tags.Contains("mode:auto"));
        Assert.Equal(16, r.Content.Fingerprint.Length);
    }

    [Fact]
    public void UnknownTag_FailsWithFileFieldAndTag()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", tags: "\"mode:auto\",\"family:firearm\",\"delivery:projectile\",\"tier:1\",\"element:plasma\""),
        });
        LoadResult r = c.Load();

        Assert.False(r.Ok);
        ValidationIssue issue = Assert.Single(r.Report.Errors);
        Assert.Equal("p/weapons/w.json", issue.File);
        Assert.Equal("tags[4]", issue.Field);
        Assert.Contains("element:plasma", issue.Message);
    }

    [Fact]
    public void UnknownField_IsRejected()
    {
        using var c = new TempContent().Pack("p", new() { ["enemies/e.json"] = TempContent.Enemy("e", extra: ",\"armour\":5") });
        ValidationIssue issue = Assert.Single(c.Load().Report.Errors);
        Assert.Equal("p/enemies/e.json", issue.File);
        Assert.Contains("armour", issue.Message + issue.Field);
    }

    [Theory]
    [InlineData("steer/no-room", "0", "never removes a card")] // Q-183: steering makes a card rarer, never impossible
    [InlineData("steer/nope", "0.5", "unknown steering plug-in")]
    public void ShopSteering_RejectsAZeroWeight_AndAnUnknownRule(string when, string weight, string says)
    {
        using var c = new TempContent().Pack("p", new() { ["registries/shop.json"] = $"{{\"steer\":{{\"rules\":[{{\"when\":\"{when}\",\"weight\":{weight}}}]}}}}" });
        Assert.Contains(c.Load().Report.Errors, e => e.Field == "steer.rules" && e.Message.Contains(says));
    }

    [Fact]
    public void MissingRequiredField_IsRejected()
    {
        using var c = new TempContent().Pack("p", new() { ["enemies/e.json"] = "{\"id\":\"enemy/e\",\"display\":\"e\"}" });
        ValidationIssue issue = Assert.Single(c.Load().Report.Errors);
        Assert.Contains("stats", issue.Message);
    }

    [Fact]
    public void IdMustMatchFilePath()
    {
        using var c = new TempContent().Pack("p", new() { ["weapons/w.json"] = TempContent.Weapon("other") });
        ValidationIssue issue = Assert.Single(c.Load().Report.Errors);
        Assert.Equal("id", issue.Field);
        Assert.Contains("weapon/w", issue.Message);
    }

    [Fact]
    public void TagCountRules_AreEnforced()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w", tags: "\"mode:auto\",\"mode:aimed\",\"family:firearm\",\"delivery:projectile\",\"tier:1\""),
        });
        ValidationIssue issue = Assert.Single(c.Load().Report.Errors);
        Assert.Contains("'mode:'", issue.Message);
    }

    [Fact]
    public void DuplicateIdInLaterPack_NeedsOverride()
    {
        using var clash = new TempContent()
            .Pack("a", new() { ["enemies/e.json"] = TempContent.Enemy("e", hp: 20) })
            .Pack("b", new() { ["enemies/e.json"] = TempContent.Enemy("e", hp: 99) }, withBaseTags: false, dependsOn: ["a"]);
        Assert.Contains(clash.Load().Report.Errors, i => i.File == "b/enemies/e.json" && i.Message.Contains("override"));

        using var ok = new TempContent()
            .Pack("a", new() { ["enemies/e.json"] = TempContent.Enemy("e", hp: 20) })
            .Pack("b", new() { ["enemies/e.json"] = TempContent.Enemy("e", hp: 99, extra: ",\"override\":true") }, withBaseTags: false, dependsOn: ["a"]);
        LoadResult r = ok.Load();
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Equal(99, r.Content!.Enemy("enemy/e").Stats.Hp);
    }

    [Fact]
    public void UnknownReference_IsReported()
    {
        using var c = new TempContent().Pack("p", new() { ["weapons/w.json"] = TempContent.Weapon("w", extra: ",\"fusesWith\":[\"weapon/ghost\"]") });
        ValidationIssue issue = Assert.Single(c.Load().Report.Errors);
        Assert.Equal("fusesWith[0]", issue.Field);
        Assert.Contains("weapon/ghost", issue.Message);
    }

    [Fact]
    public void AllErrors_AreReportedInOnePass()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/a.json"] = TempContent.Weapon("a", damage: 0),                     // rule error
            ["weapons/b.json"] = TempContent.Weapon("b", tags: "\"mode:auto\",\"family:firearm\",\"delivery:projectile\",\"tier:9\""), // unknown tag
            ["enemies/c.json"] = "{ not json",                                         // shape error
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Equal(3, r.Report.Errors.Count());
        Assert.Equal(["p/enemies/c.json", "p/weapons/a.json", "p/weapons/b.json"], r.Report.Errors.Select(e => e.File).Order());
    }

    [Fact]
    public void UnsupportedContentFolder_IsAWarningNotAnError()
    {
        using var c = new TempContent().Pack("p", new() { ["bosses/b.json"] = "{}", ["enemies/e.json"] = TempContent.Enemy("e") });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        Assert.Contains(r.Report.Warnings, w => w.Message.Contains("bosses"));
    }
}
