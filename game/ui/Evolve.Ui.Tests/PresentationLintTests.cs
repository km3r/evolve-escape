using System.Text.Json.Nodes;
using Evolve.Core.Content;

namespace Evolve.Ui.Tests;

/// <summary>
/// N1 Issue 11: presentation records parse outside Godot and <c>evolve-runner validate</c> lints them (strict fields, model
/// coverage, references, res:// files) and the tag registry against <c>interactions.md</c> §1. Every problem is
/// <c>file › field › message</c>.
/// </summary>
public class PresentationLintTests
{
    private static string ClientDir => Path.Combine(TestData.GameDir, "client");

    private static List<ValidationIssue> Lint(string contentRoot, ContentSet? content = null, string? clientDir = null) =>
        PresentationLint.Check(PresentationBook.Load(contentRoot), content ?? TestData.Base, clientDir);

    private static List<ValidationIssue> Errors(List<ValidationIssue> issues) => issues.Where(i => i.Severity == Severity.Error).ToList();

    private static void Edit(string path, Action<JsonObject> edit)
    {
        var j = (JsonObject)JsonNode.Parse(File.ReadAllText(path))!;
        edit(j);
        File.WriteAllText(path, j.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }

    [Fact]
    public void TodaysContent_PassesThePresentationLint_IncludingModelFiles()
    {
        List<ValidationIssue> issues = Lint(TestData.ContentRoot, clientDir: ClientDir);
        Assert.True(Errors(issues).Count == 0, string.Join("\n", issues));
        PresentationBook book = PresentationBook.Load(TestData.ContentRoot);
        Assert.Equal("res://art/weapons/wpn_attack-drone.glb", book.Entry("weapon/attack-drone")!.Model);
        Assert.Equal("base/presentation/weapons/attack-drone.json", book.FileOf("weapon/attack-drone"));
        Assert.Equal(-90f, book.Entry("weapon/attack-drone")!.YawDegrees);
        Assert.NotNull(book.Entry("vfx/shot-shapes")!.Shapes);
    }

    [Fact]
    public void ATypoedField_FailsWithFileFieldMessage() // acceptance 1 (QA 11-01)
    {
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/presentation/weapons/railgun.json"), j => j["yawDegree"] = -90); // yawDegrees
        Edit(copy.Path_("base/presentation/enemies/brute.json"), j => j["creature"]!["stepLenght"] = 0.5); // nested typo
        List<ValidationIssue> errors = Errors(Lint(copy.Root));
        ValidationIssue top = Assert.Single(errors, e => e.File == "base/presentation/weapons/railgun.json" && e.Field != "model");
        Assert.Equal("$.yawDegree", top.Field);
        Assert.Contains("yawDegree", top.Message);
        Assert.StartsWith("ERROR base/presentation/weapons/railgun.json › $.yawDegree › ", top.ToString());
        Assert.Contains(errors, e => e.File == "base/presentation/enemies/brute.json" && e.Field == "$.creature.stepLenght");
        // The bad file is skipped, so its ID is left without a model: coverage names that too.
        Assert.Contains(errors, e => e.File == "presentation/weapons/railgun.json" && e.Field == "model" && e.Message.Contains("weapon/railgun"));
    }

    [Fact]
    public void AnIdWithNoModel_FailsWithFileFieldMessage_UnlessGreybox() // acceptance 1 (QA 11-02)
    {
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/presentation/enemies/crawler.json"), j => j.Remove("model"));
        File.Delete(copy.Path_("base/presentation/characters/triage.json"));
        List<ValidationIssue> errors = Errors(Lint(copy.Root));
        Assert.Equal(2, errors.Count);
        Assert.Equal("ERROR base/presentation/enemies/crawler.json › model › 'enemy/crawler' has no model, so it draws as a plain greybox box (G9); add one, or \"greybox\": true",
            errors.Single(e => e.Message.Contains("enemy/crawler")).ToString());
        ValidationIssue missing = errors.Single(e => e.Message.Contains("character/triage"));
        Assert.Equal(("presentation/characters/triage.json", "model"), (missing.File, missing.Field));

        // "greybox": true is the deliberate stand-in: no error.
        Edit(copy.Path_("base/presentation/enemies/crawler.json"), j => j["greybox"] = true);
        File.WriteAllText(copy.Path_("base/presentation/characters/triage.json"), """{ "id": "character/triage", "greybox": true }""");
        Assert.Empty(Errors(Lint(copy.Root)));
    }

    [Fact]
    public void G9_ADroneWeaponWithNoModel_WouldHaveFailed() // acceptance 2
    {
        // Playtest 2026-11-17 G9: "some item or weapon was just an orbiting cube": the attack drone circled the player as a
        // plain 0.4 m box. The client still draws a drone (and any model-less weapon) as that box when its weapon has no
        // model (WorldView.PlaceDrone: model ?? _droneBox), so a summon weapon without art must now fail validate.
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/presentation/weapons/attack-drone.json"), j => j.Remove("model"));
        File.Delete(copy.Path_("base/presentation/weapons/gunship-drone.json"));
        List<ValidationIssue> errors = Errors(Lint(copy.Root));
        Assert.Contains(errors, e => e.ToString().StartsWith("ERROR base/presentation/weapons/attack-drone.json › model › 'weapon/attack-drone' has no model", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.ToString().StartsWith("ERROR presentation/weapons/gunship-drone.json › model › 'weapon/gunship-drone' has no presentation entry", StringComparison.Ordinal));
    }

    [Fact]
    public void AMissingOrMisspelledModelFile_Fails_WhenTheClientFolderIsKnown()
    {
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/presentation/weapons/attack-drone.json"), j => j["model"] = "res://art/weapons/wpn_atack-drone.glb");
        Edit(copy.Path_("base/presentation/kits/containment.json"), j => j["pieces"]!["wall"] = "art/kit/env_containment-wall.glb");
        List<ValidationIssue> errors = Errors(Lint(copy.Root, clientDir: ClientDir));
        Assert.Contains(errors, e => e.File == "base/presentation/weapons/attack-drone.json" && e.Field == "model" && e.Message.Contains("wpn_atack-drone"));
        Assert.Contains(errors, e => e.File == "base/presentation/kits/containment.json" && e.Field == "pieces.wall" && e.Message.Contains("res://"));
        Assert.Empty(Errors(Lint(copy.Root))); // without the client folder (an export), files aren't checked
    }

    [Fact]
    public void References_IdsAndStyles_AreChecked()
    {
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/presentation/arenas/cellblock-a.json"), j => { j["kit"] = "kit/contaiment"; j["dirtSet"] = "dirt/nowhere"; });
        Edit(copy.Path_("base/presentation/weapons/railgun.json"), j => j["look"] = JsonNode.Parse("""{ "shot": "slugg", "muzzle": "flare", "aim": "laser" }"""));
        File.WriteAllText(copy.Path_("base/presentation/enemies/lunger2.json"), """{ "id": "enemy/lungr", "model": "res://art/enemies/x.glb" }""");
        List<ValidationIssue> errors = Errors(Lint(copy.Root));
        Assert.Contains(errors, e => e.Field == "kit" && e.Message.Contains("kit/contaiment"));
        Assert.Contains(errors, e => e.Field == "dirtSet" && e.Message.Contains("dirt/nowhere"));
        Assert.Contains(errors, e => e.Field == "look.shot" && e.Message.Contains("slugg"));
        Assert.Contains(errors, e => e.Field == "look.muzzle" && e.Message.Contains("flare"));
        Assert.DoesNotContain(errors, e => e.Field == "look.aim");
        Assert.Contains(errors, e => e.File == "base/presentation/enemies/lunger2.json" && e.Field == "id" && e.Message.Contains("enemy/lungr"));
    }

    [Fact]
    public void ImplantPieces_AreCovered_AndGreyboxWithAModelWarns()
    {
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/presentation/implants/myo-legs.json"), j => j.Remove("mount"));
        Edit(copy.Path_("base/presentation/weapons/railgun.json"), j => j["greybox"] = true); // QA 11-06
        List<ValidationIssue> issues = Lint(copy.Root);
        Assert.Contains(Errors(issues), e => e.File == "base/presentation/implants/myo-legs.json" && e.Field == "mount");
        Assert.Contains(issues, e => e.Severity == Severity.Warning && e.File == "base/presentation/weapons/railgun.json" && e.Field == "greybox");
        Assert.Contains("implant/myo-legs", PresentationLint.ImplantPieces(TestData.Base)); // mutation/spring-tendons
    }

    [Fact]
    public void AnAddOnOverride_IsParsedStrictlyToo()
    {
        using var copy = new TestData.Copy();
        Directory.CreateDirectory(copy.Path_("addon/presentation/weapons"));
        File.WriteAllText(copy.Path_("addon/pack.json"), """{ "id": "addon", "contentFormat": 1, "dependsOn": ["base"] }""");
        Edit(copy.Path_("manifest.json"), j => j["packs"]!.AsArray().Add("addon"));
        File.WriteAllText(copy.Path_("addon/presentation/weapons/railgun.json"), """{ "id": "weapon/railgun", "modle": "res://art/x.glb" }""");
        List<ValidationIssue> errors = Errors(Lint(copy.Root));
        Assert.Contains(errors, e => e.File == "addon/presentation/weapons/railgun.json" && e.Field == "$.modle");
        File.WriteAllText(copy.Path_("addon/presentation/weapons/railgun.json"), """{ "id": "weapon/railgun", "greybox": true }""");
        PresentationBook book = PresentationBook.Load(copy.Root);
        Assert.True(book.Entry("weapon/railgun")!.Greybox); // the later pack wins
        Assert.Equal("addon/presentation/weapons/railgun.json", book.FileOf("weapon/railgun"));
        Assert.Empty(Errors(PresentationLint.Check(book, TestData.Base)));
    }

    // ---------------------------------------------------------------- icons

    [Fact]
    public void IconCoverage_TodaysContentIsComplete_AndAGapIsNamed() // QA 11-03
    {
        GlyphIndex glyphs = GlyphIndex.Load(TestData.ContentRoot);
        Assert.Empty(IconCoverage.Check(glyphs, TestData.Base));
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/registries/elements.json"), j => FirstElement(j).Remove("glyph"));
        LoadResult r = ContentLoader.Load(copy.Root);
        Assert.True(r.Ok, r.Report.ToString());
        ValidationIssue gap = Assert.Single(IconCoverage.Check(GlyphIndex.Load(copy.Root), r.Content!));
        Assert.Equal(("registries/elements.json", Severity.Warning), (gap.File, gap.Severity));
        Assert.EndsWith(".glyph", gap.Field);
    }

    private static JsonObject FirstElement(JsonObject j) => (JsonObject)j["elements"]![0]!;

    // ---------------------------------------------------------------- tags.json ↔ interactions.md §1

    private const string Doc = """
        # Interactions
        ## 1. Tag registry (closed list)
        Intro.

        | Namespace | Values | Applies to |
        |---|---|---|
        | `mode:` | `auto` | weapon |
        | | `aimed` | weapon |
        | `tier:` | `1`, `2`, `evolved` | weapon |

        **Not tags**
        | Thing | Identified by |
        |---|---|
        | `enemy:heavy` | not here |
        ## 2. Next
        """;

    [Fact]
    public void TagDoc_ParsesTheFirstTableOfSection1Only()
    {
        Assert.Equal(["mode:aimed", "mode:auto", "tier:1", "tier:2", "tier:evolved"], TagDocLint.DocumentedTags(Doc).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TagDoc_TodaysTags_PassWithTheAllowList() // QA 11-04
    {
        string doc = File.ReadAllText(Path.Combine(TestData.GameDir, "..", "docs", "design", "interactions.md"));
        var issues = new List<ValidationIssue>();
        Dictionary<string, string> allow = TagDocLint.LoadAllowList(Path.Combine(TestData.GameDir, "tools", "lint-allow.json"), issues);
        issues.AddRange(TagDocLint.Check(TestData.Base.Tags, doc, allow));
        Assert.True(Errors(issues).Count == 0, string.Join("\n", issues));
    }

    [Fact]
    public void TagDoc_AnUndocumentedTagFails_ADocOnlyTagWarns() // QA 11-04
    {
        // Issue 12 documented every tag, so drop one row from a copy of the live doc to make it undocumented.
        string live = File.ReadAllText(Path.Combine(TestData.GameDir, "..", "docs", "design", "interactions.md")).Replace("\r\n", "\n");
        string row = live.Split('\n').Single(l => l.StartsWith("| | `on-dash-end` |", StringComparison.Ordinal));
        string doc = live.Replace(row + "\n", "");
        List<ValidationIssue> issues = TagDocLint.Check(TestData.Base.Tags, doc, new Dictionary<string, string>());
        ValidationIssue undocumented = Assert.Single(issues, i => i.Field == "trigger:on-dash-end");
        Assert.Equal(Severity.Error, undocumented.Severity);
        Assert.StartsWith("ERROR registries/tags.json › trigger:on-dash-end › not documented in docs/design/interactions.md §1", undocumented.ToString());

        string withExtra = live.Replace("| `enemy:` | `elite`, `boss`, `heavy` |", "| `enemy:` | `elite`, `boss`, `heavy`, `ghost` |");
        Assert.NotEqual(live, withExtra);
        ValidationIssue docOnly = Assert.Single(TagDocLint.Check(TestData.Base.Tags, withExtra, new Dictionary<string, string>()), i => i.Field == "enemy:ghost");
        Assert.Equal((Severity.Warning, TagDocLint.DocName), (docOnly.Severity, docOnly.File));
    }

    [Fact]
    public void TagDoc_AStaleAllowEntryWarns()
    {
        List<ValidationIssue> issues = TagDocLint.Check(TestData.Base.Tags, Doc, new Dictionary<string, string> { ["mode:auto"] = "old" });
        Assert.Contains(issues, i => i.Severity == Severity.Warning && i.Field == "tagsDoc.mode:auto");
    }
}
