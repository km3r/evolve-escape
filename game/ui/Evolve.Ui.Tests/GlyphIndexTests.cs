using System.Text.Json.Nodes;
using Evolve.Core.Content;

namespace Evolve.Ui.Tests;

/// <summary>N1 Issue 20: the glyph atlas index in data (glyphs.json + SVGs) replaces the client's Icon enum and Glyphs map.</summary>
public class GlyphIndexTests
{
    [Fact]
    public void BaseIndex_HasNoErrors_AndCoversEveryGlyphContentNames()
    {
        GlyphIndex g = GlyphIndex.Load(TestData.ContentRoot, UiTheme.Load(TestData.ContentRoot));
        Assert.Empty(g.Errors);
        Assert.Empty(g.MissingFrom(TestData.Base));
        Assert.Equal(["circle", "triangle", "square", "diamond"], g.Players);
        Assert.Equal("reaction", g.Get("frost-drop")!.Family);
        Assert.Contains(g.Get("burst")!.Layers, l => l.Tint == "a"); // two-tone: a reaction's element colour
    }

    [Fact]
    public void MenuDataIcons_ThatLookLikeGlyphNames_AreGlyphs()
    {
        GlyphIndex g = GlyphIndex.Load(TestData.ContentRoot);
        foreach (string file in new[] { "help.json", "playtest.json" })
        {
            string text = File.ReadAllText(Path.Combine(TestData.ContentRoot, "base", "presentation", file));
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "\"icon\":\\s*\"([a-z-]+)\""))
                Assert.True(g.Has(m.Groups[1].Value), $"{file}: icon '{m.Groups[1].Value}' is not in glyphs.json");
        }
    }

    [Fact]
    public void ANewElementGlyph_IsADataEdit() // acceptance: one SVG + one entry, no code
    {
        using var copy = new TestData.Copy();
        File.Copy(copy.Path_("base/presentation/glyphs/star.svg"), copy.Path_("base/presentation/glyphs/void-star.svg"));
        Edit(copy.Path_("base/presentation/glyphs.json"), j => j["glyphs"]!["void-star"] = JsonNode.Parse("""{ "family": "element", "file": "glyphs/void-star.svg" }"""));
        Edit(copy.Path_("base/registries/elements.json"), j => FirstElement(j)["glyph"] = "void-star");
        LoadResult r = ContentLoader.Load(copy.Root);
        Assert.True(r.Ok, r.Report.ToString());
        GlyphIndex g = GlyphIndex.Load(copy.Root);
        Assert.Empty(g.Errors);
        Assert.Empty(g.MissingFrom(r.Content!));
        Assert.Equal("void-star", r.Content!.Elements.First(e => e.Id == "element/thermal").Glyph);
        Assert.EndsWith("void-star.svg", g.Get("void-star")!.Layers[0].File);
    }

    [Fact]
    public void ANewStrainGlyph_IsADataEdit_InAnAddOnPack()
    {
        using var copy = new TestData.Copy();
        Directory.CreateDirectory(copy.Path_("addon/presentation/glyphs"));
        File.Copy(copy.Path_("base/presentation/glyphs/shard.svg"), copy.Path_("addon/presentation/glyphs/comb.svg"));
        File.WriteAllText(copy.Path_("addon/presentation/glyphs.json"), """{ "glyphs": { "comb": { "family": "strain", "file": "glyphs/comb.svg" } } }""");
        File.WriteAllText(copy.Path_("addon/pack.json"), """{ "id": "addon", "version": "0.1.0", "contentFormat": 1, "dependsOn": ["base"] }""");
        File.WriteAllText(copy.Path_("manifest.json"), """{ "format": 1, "packs": ["base", "addon"] }""");
        string strain = Directory.EnumerateFiles(copy.Path_("base/strains"), "*.json").First();
        Edit(strain, j => j["glyph"] = "comb");
        LoadResult r = ContentLoader.Load(copy.Root);
        Assert.True(r.Ok, r.Report.ToString());
        GlyphIndex g = GlyphIndex.Load(copy.Root);
        Assert.Empty(g.Errors);
        Assert.Empty(g.MissingFrom(r.Content!));
        Assert.Contains(Path.Combine("addon", "presentation", "glyphs", "comb.svg"), g.Get("comb")!.Layers[0].File);
        Assert.True(g.Has("shard")); // base glyphs stay
    }

    [Fact]
    public void AGlyphNameWithNoEntry_IsReported_AndABadEntryIsAnError()
    {
        using var copy = new TestData.Copy();
        Edit(copy.Path_("base/registries/elements.json"), j => FirstElement(j)["glyph"] = "nothing-here");
        Edit(copy.Path_("base/presentation/glyphs.json"), j => j["glyphs"]!["broken"] = JsonNode.Parse("""{ "family": "nope", "file": "glyphs/missing.svg" }"""));
        LoadResult r = ContentLoader.Load(copy.Root);
        GlyphIndex g = GlyphIndex.Load(copy.Root);
        Assert.Contains(g.MissingFrom(r.Content!), w => w.Contains("nothing-here"));
        Assert.Contains(g.Errors, e => e.Contains("[broken].family"));
        Assert.Contains(g.Errors, e => e.Contains("missing.svg"));
    }

    private static JsonObject FirstElement(JsonObject j) =>
        (j["elements"] ?? j["values"] ?? j.First(kv => kv.Value is JsonArray).Value)!.AsArray()[0]!.AsObject();

    private static void Edit(string path, Action<JsonObject> edit)
    {
        JsonObject j = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        edit(j);
        File.WriteAllText(path, j.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
}
