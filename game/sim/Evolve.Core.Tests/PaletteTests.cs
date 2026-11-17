using Evolve.Core.Feedback;

namespace Evolve.Core.Tests;

/// <summary>M4 Issue 9 (ui-ux §20.7.5, Q-116, TP-m4-51): the palette lint and the shipped player colours.</summary>
public class PaletteTests
{
    private static string File_ => Path.Combine(TestContent.ContentRoot, "base", "presentation", "palette.json");

    [Fact]
    public void ShippedPalette_PassesTheColourBlindLint()
    {
        PaletteDef p = PaletteDef.Load(File_);
        Assert.Equal(4, p.Players.Length);
        Assert.Equal("#FFB020", p.Players[1]); // P2 amber unchanged (Q-116)
        List<string> issues = PaletteLint.Check(p);
        Assert.True(issues.Count == 0, string.Join("\n", issues));
    }

    [Fact]
    public void OldPalette_FailsWhereTheSpecSaysItDoes()
    {
        var old = new PaletteDef { Players = ["#4A90FF", "#FFB020", "#3FE0A0", "#B070FF"] };
        List<string> issues = PaletteLint.Check(old);
        Assert.Contains(issues, i => i.StartsWith("deuteranopia: P1", StringComparison.Ordinal) && i.Contains("P4"));
        Assert.Contains(issues, i => i.StartsWith("protanopia: P1", StringComparison.Ordinal) && i.Contains("P4"));
        Assert.Contains(issues, i => i.StartsWith("greyscale:", StringComparison.Ordinal) && i.Contains("P1") && i.Contains("P4"));
        Assert.Contains(issues, i => i.StartsWith("greyscale:", StringComparison.Ordinal) && i.Contains("P2") && i.Contains("P3"));
        // The §20.7.5 starting points fix greyscale but not protanopia (P1 vs P4), which is why the shipped hexes differ.
        var start = new PaletteDef { Players = ["#3F7FFF", "#FFB020", "#6CF5B8", "#B98AFF"] };
        Assert.Contains(PaletteLint.Check(start), i => i.StartsWith("protanopia: P1", StringComparison.Ordinal));
    }

    [Fact]
    public void Lint_CatchesADarkColour_AndABadHex()
    {
        Assert.Contains(PaletteLint.Check(new PaletteDef { Players = ["#101040", "#FFB020", "#80FFD4", "#E7C2FF"] }), i => i.Contains("too dark"));
        Assert.Contains(PaletteLint.Check(new PaletteDef { Players = ["blue", "#FFB020", "#80FFD4", "#E7C2FF"] }), i => i.Contains("not a #RRGGBB"));
    }

    [Fact]
    public void Simulation_AndDeltaE_MatchReferenceValues()
    {
        // Sharma, Wu and Dalal (2005) test pair 1: ΔE2000 = 2.0425.
        Assert.Equal(2.0425, PaletteLint.Ciede2000((50, 2.6772, -79.7751), (50, 0, -82.7485)), 4);
        // Sharma pair 17: ΔE2000 = 27.1492.
        Assert.Equal(27.1492, PaletteLint.Ciede2000((50, 2.5, 0), (73, 25, -18)), 4);
        Assert.Equal(0.0, PaletteLint.DeltaE("#FFB020", "#FFB020", "protanopia"), 6);
        Assert.Equal(1.0, PaletteLint.Luminance("#FFFFFF"), 6);
        double[] grey = PaletteLint.Simulate([0.2, 0.4, 0.6], "greyscale");
        Assert.Equal(grey[0], grey[2], 9);
        // Deuteranopia maps the old P4 violet near the old P1 blue (ui-ux §20.7.5 table).
        Assert.True(PaletteLint.DeltaE("#4A90FF", "#B070FF", "deuteranopia") < 5);
    }

    [Fact]
    public void ShippedBuildIconColours_PassTheBuildLint()
    {
        // F14 (ui-ux §21): element and strain colours come from content; thresholds from palette.json buildLint.
        BuildLintDef bl = PaletteDef.Load(File_).BuildLint;
        var c = TestContent.Base;
        List<string> issues = PaletteLint.CheckGroup("elements", c.Elements.Select(e => (e.Display, e.Color, e.Glyph)).ToList(), bl);
        issues.AddRange(PaletteLint.CheckGroup("strains", c.StrainList.Select(s => (s.Display, s.Color ?? "", s.Glyph)).ToList(), bl));
        Assert.True(issues.Count == 0, string.Join("\n", issues));
    }

    [Fact]
    public void BuildLint_CatchesCloseColoursDarkChipsAndSharedPictograms()
    {
        var bl = new BuildLintDef();
        List<string> issues = PaletteLint.CheckGroup("strains", [("A", "#FF8FA3", "fiber"), ("B", "#FF8FA5", "fiber"), ("C", "#202020", "x")], bl);
        Assert.Contains(issues, i => i.Contains("normal") && i.Contains("A") && i.Contains("B"));
        Assert.Contains(issues, i => i.Contains("share the pictogram 'fiber'"));
        Assert.Contains(issues, i => i.Contains("too dark"));
    }
}
