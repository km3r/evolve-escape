using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Evolve.Ui.Tests;

/// <summary>N1 Issue 20: tokens in data (ui-theme.json), the colour and size lint, and no colour literals in the client UI.</summary>
public class UiThemeTests
{
    [Fact]
    public void BaseTheme_PassesTheLint()
    {
        UiTheme t = UiTheme.Load(TestData.ContentRoot);
        Assert.Empty(UiThemeLint.Check(t));
    }

    [Fact]
    public void Aliases_PointIntoThePalette_NeverCopies()
    {
        UiTheme t = UiTheme.Load(TestData.ContentRoot);
        Assert.Equal("@players[0]", t.RawColors["owner.1"]);
        Assert.Equal(t.Palette.Players[0], t.Color("owner.1").Hex6);
        Assert.Equal(t.Palette.Hostile, t.Color("hostile").Hex6);
        Assert.Equal(t.Color("surface.panel"), t.Color("surface.strip"));
        // No player or hostile hex is written into the theme itself (design-system §2: by alias only).
        foreach (string hex in t.Palette.Players.Append(t.Palette.Hostile))
            Assert.DoesNotContain(t.RawColors.Values, v => v.StartsWith(hex, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TypeScale_IsInScreenHeightPercent_AndNothingIsBelowTheFloor()
    {
        UiTheme t = UiTheme.Load(TestData.ContentRoot);
        Assert.Equal(20, t.FloorPx);
        Assert.Equal(22, t.Type["body"].Px); // 2.75% of 800
        Assert.Contains("tnum", t.Type["num"].Features);
        foreach (double s in UiThemeLint.TextScales)
            Assert.All(t.TypePx(s), x => Assert.True(x.Px >= 20, $"{x.Name} {x.Px}px at {s}"));
    }

    [Fact]
    public void Motion_EveryTokenHasAReducedTwin()
    {
        UiTheme t = UiTheme.Load(TestData.ContentRoot);
        Assert.All(UiTokens.Motions, m => Assert.True(t.Motion.ContainsKey(m), m));
        Assert.Equal(0.15, t.Motion["base"].SecondsFor(reduced: true), 3);
        Assert.Equal(0.3, t.Motion["base"].SecondsFor(reduced: false), 3);
        Assert.Equal(0.5, t.Motion["hold.confirm"].SecondsFor(reduced: true), 3); // input timing never changes
    }

    [Fact]
    public void Lint_CatchesUnknownAliases_LowContrast_AndCaution_TokensNearHostile()
    {
        JsonObject json = Theme();
        json["color"]!["text.2"] = "#262A33"; // dark grey text: fails 4.5:1 on cards
        json["color"]!["focus"] = "@nope";
        json["color"]!["stripe"] = "#FF3355"; // hazard stripes in the hostile hue
        var t = new UiTheme(json, UiTheme.Load(TestData.ContentRoot).Palette);
        List<string> issues = UiThemeLint.Check(t);
        Assert.Contains(issues, i => i.Contains("'@nope'"));
        Assert.Contains(issues, i => i.StartsWith("contrast (normal): text.2", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.StartsWith("contrast (greyscale): text.2", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("stripe") && i.Contains("hostile"));
    }

    [Fact]
    public void Lint_FailsTypeBelowTheFloor()
    {
        JsonObject json = Theme();
        json["type"]!["min"]!["pct"] = 2.25; // 18 px, the old Ui.MinPx
        var t = new UiTheme(json, UiTheme.Load(TestData.ContentRoot).Palette);
        Assert.Contains(UiThemeLint.Check(t), i => i.Contains("type.min") && i.Contains("18 px"));
    }

    [Fact]
    public void AddOnPack_OverridesOneToken()
    {
        using var copy = new TestData.Copy();
        Directory.CreateDirectory(copy.Path_("addon/presentation"));
        File.WriteAllText(copy.Path_("addon/presentation/ui-theme.json"), """{ "color": { "surface.card": "#202530" } }""");
        File.WriteAllText(copy.Path_("manifest.json"), """{ "format": 1, "packs": ["base", "addon"] }""");
        UiTheme t = UiTheme.Load(copy.Root);
        Assert.Equal("#202530", t.Color("surface.card").Hex6);
        Assert.Equal(UiTheme.Load(TestData.ContentRoot).Color("text.1"), t.Color("text.1"));
    }

    private static JsonObject Theme() => JsonNode.Parse(File.ReadAllText(Path.Combine(TestData.ContentRoot, "base", "presentation", "ui-theme.json")))!.AsObject();

    // ------------------------------------------------------------------ source lint

    /// <summary>The token loader is the one place colours may be built from strings.</summary>
    private static readonly string[] Exempt = ["Theme.cs"];

    private static readonly Regex[] ColourLiterals =
    [
        new(@"new\s+Color\s*\(", RegexOptions.Compiled),                    // new Color(…)
        new(@"\bColor\.(Color8|FromHtml|FromHsv|FromOkHsl|FromString|FromRgbe9995)\b", RegexOptions.Compiled),
        new(@"""#[0-9A-Fa-f]{3,8}""", RegexOptions.Compiled),               // "#hex"
        new(@"\bColors\.(?!Transparent\b)[A-Z]\w*", RegexOptions.Compiled), // named colours (Transparent is "no fill")
        new(@"\bColor\b[^;]*=\s*new\s*\(\s*[\d.]", RegexOptions.Compiled),  // Color x = new(0.1f, …)
        new(@"\bnew\s*\(\s*""#", RegexOptions.Compiled),                    // new("#…")
    ];

    [Fact]
    public void ClientUi_HasNoInlineColourLiterals() // design-system §1, ADR-0006 §2
    {
        var hits = new List<string>();
        foreach (string file in Directory.EnumerateFiles(TestData.ClientUiDir, "*.cs", SearchOption.AllDirectories))
        {
            if (Exempt.Contains(Path.GetFileName(file))) continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string code = StripComment(lines[i]);
                if (ColourLiterals.Any(r => r.IsMatch(code))) hits.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
            }
        }
        Assert.True(hits.Count == 0, "colour literals in client/src/Ui (use a ui-theme.json token):\n" + string.Join("\n", hits));
    }

    [Fact]
    public void SourceLint_CatchesEachLiteralForm()
    {
        string[] bad = ["c.DrawRect(r, new Color(0, 0, 0, 0.5f));", "var x = new Color(\"#1b2029\");", "Color a = new(1f, 1f, 1f, 0.4f);", "Box(c, r, Colors.White);", "Color.FromHtml(s)", "private static readonly Color Ink = new(\"#10141A\");"];
        Assert.All(bad, b => Assert.Contains(ColourLiterals, r => r.IsMatch(b)));
        string[] ok = ["Box(c, r, Colors.Transparent);", "Color fill = Ui.Card with { A = 0.5f };", "var v = new Vector2(1, 2);"];
        Assert.All(ok, o => Assert.DoesNotContain(ColourLiterals, r => r.IsMatch(o)));
    }

    private static string StripComment(string line)
    {
        int i = line.IndexOf("//", StringComparison.Ordinal);
        return i >= 0 && !line[..i].Contains('"') ? line[..i] : line;
    }
}
