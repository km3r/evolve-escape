using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Evolve.Ui.Tests;

/// <summary>
/// One thing, one symbol, one name (UI/UX review 2027-01-01; docs/design/ui/rules.md): symbols in text come from our own
/// icons and never from the computer's fonts, the four player shapes mean players, and retired words stay retired.
/// </summary>
public class SymbolFontTests
{
    private static readonly string Game = Path.GetFullPath(Path.Combine(TestData.ContentRoot, ".."));
    private static readonly string Fonts = Path.Combine(Game, "client", "assets", "fonts");
    private static readonly string Symbols = Path.Combine(Fonts, "symbols", "EvolveSymbols.ttf");

    [Fact]
    public void TheSymbolFont_IsBuiltFromTheGlyphsAsTheyAre()
    {
        string data = Path.Combine(TestData.ContentRoot, "base", "presentation");
        static string Read(string path) => File.ReadAllText(path).Replace("\r", "");
        JsonObject index = JsonNode.Parse(Read(Path.Combine(data, "glyphs.json")))!.AsObject();
        JsonObject colors = JsonNode.Parse(Read(Path.Combine(data, "ui-theme.json")))!["color"]!.AsObject();
        using var all = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach ((string symbol, JsonNode? node) in index["symbols"]!.AsObject().OrderBy(s => char.ConvertToUtf32(s.Key, 0)))
        {
            string name = (string)node!;
            JsonObject g = index["glyphs"]![name]!.AsObject();
            (string File, string Tint)[] layers = g["layers"] is JsonArray ls ? [.. ls.Select(l => ((string)l!["file"]!, (string?)l["tint"] ?? "main"))] : [((string)g["file"]!, "main")];
            string[] parts = [symbol, name, .. layers.Select(l => l.Tint + Read(Path.Combine(data, l.File)) + (l.Tint[0] == '@' ? (string)colors[l.Tint[1..]]! : ""))];
            all.AppendData(Encoding.UTF8.GetBytes(string.Join('\n', parts)));
        }
        string want = Convert.ToHexStringLower(all.GetHashAndReset())[..16], font = Encoding.BigEndianUnicode.GetString(Table(File.ReadAllBytes(Symbols), "name"));
        Assert.True(font.Contains(want, StringComparison.Ordinal) || Encoding.BigEndianUnicode.GetString(Table(File.ReadAllBytes(Symbols), "name")[1..]).Contains(want, StringComparison.Ordinal),
            "a symbol or its SVG changed: run `uv run game/tools/symbol-font.py` and commit the font");
    }

    [Fact]
    public void EverySymbolInOurText_IsInOurFonts()
    {
        HashSet<int> have = [.. Chars(Symbols)];
        HashSet<int> letters = [.. Chars(Path.Combine(Fonts, "barlow", "Barlow-Regular.ttf"))];
        foreach (string face in new[] { "barlow/Barlow-SemiBold.ttf", "barlowsemicondensed/BarlowSemiCondensed-Regular.ttf", "barlowsemicondensed/BarlowSemiCondensed-SemiBold.ttf" })
            letters.IntersectWith(Chars(Path.Combine(Fonts, face)));
        var missing = Texts().SelectMany(t => t.Text.EnumerateRunes().Where(r => r.Value > 126 && !have.Contains(r.Value) && !letters.Contains(r.Value)).Select(r => $"{t.Where}: '{r}' (U+{r.Value:X4})")).Distinct().ToList();
        Assert.True(missing.Count == 0, "these would come from a system font; add a glyph to glyphs.json \"symbols\" or use one it has:\n" + string.Join('\n', missing));
    }

    [Fact]
    public void PlayerShapes_MeanPlayersOnly()
    {
        var used = Texts().Where(t => t.Text.IndexOfAny(['●', '▲', '■', '◆']) >= 0 && !t.Where.Contains("Ui.cs") && !t.Where.Contains("WarmUp") && !t.Where.Contains("Feedback.cs")).Select(t => $"{t.Where}: {t.Text}").ToList();
        Assert.True(used.Count == 0, "● ▲ ■ ◆ are the players' shapes (Ui.ShapeMark); use ⬆ ⬇ for a change:\n" + string.Join('\n', used));
        string help = File.ReadAllText(Path.Combine(TestData.ContentRoot, "base", "presentation", "help.json"));
        Assert.Equal(1, Regex.Count(help, "\"icon\": \"(circle|triangle|square|diamond)\"")); // the block that explains them
    }

    [Theory]
    [InlineData("currency", "money")]
    [InlineData("coins", "money")]
    [InlineData("loadout", "BUILD, or weapon slots")]
    [InlineData("build sheet", "FULL BUILD")]
    [InlineData("my build", "FULL BUILD")]
    [InlineData("about this", "Details")]
    public void RetiredWords_StayRetired(string word, string instead)
    {
        var found = Texts().Where(t => t.Words && Regex.IsMatch(t.Text, $@"(?<![\w/\-.:]){word}(?![\w/\-:])", RegexOptions.IgnoreCase)).Select(t => $"{t.Where}: {t.Text}").Distinct().ToList();
        Assert.True(found.Count == 0, $"\"{word}\" is now {instead}:\n" + string.Join('\n', found));
    }

    // ---------------------------------------------------------------- what players can read

    private static readonly string[] NotForPlayers = ["/Mockups/", "/obj/", "/bin/", "Gallery.cs", "Probe", "RunMouseCheck", "BenchRun", "/Playtest/", "TunePanel", "/Main.cs", "/Docs/", "UiThemeLint", "Palette"];

    /// <summary>Every string the client, the UI library and the content hold that a player may read: where, the text, and whether it is words (not an ID or a command).</summary>
    private static IEnumerable<(string Where, string Text, bool Words)> Texts()
    {
        foreach (string file in new[] { "client/src", "ui/Evolve.Ui", "sim/Evolve.Core/Encounters", "sim/Evolve.Core/Menus" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(Game, d), "*.cs", SearchOption.AllDirectories)))
        {
            string where = Path.GetRelativePath(Game, file).Replace('\\', '/');
            if (NotForPlayers.Any(where.Contains)) continue;
            int n = 0;
            foreach (string line in File.ReadLines(file))
            {
                n++;
                string code = line.TrimStart().StartsWith("//", StringComparison.Ordinal) ? "" : Regex.Replace(line, @"\s//\s.*$", "");
                foreach (Match m in Regex.Matches(code, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    yield return ($"{where}:{n}", Regex.Replace(m.Groups[1].Value, @"\{[^{}]*\}", " "), m.Groups[1].Value is { Length: > 0 } s && (s.Contains(' ') || char.IsUpper(s[0])));
            }
        }
        string[] said = ["text", "display", "description", "rule", "short", "heading", "help", "label", "title", "cardText", "hudGoal", "howTo", "hudFailText", "hudFailBanner", "hint", "word", "footer", "blurb", "icon", "epithet", "openingWord", "lockedText", "tips", "playstyle", "newHere"];
        foreach (string file in Directory.EnumerateFiles(Path.Combine(TestData.ContentRoot, "base"), "*.json", SearchOption.AllDirectories))
        {
            string where = Path.GetRelativePath(Game, file).Replace('\\', '/');
            if (where.Contains("playtest") || where.EndsWith("tuning.json", StringComparison.Ordinal) || where.EndsWith("feedback.json", StringComparison.Ordinal)) continue;
            foreach ((string key, string text) in Strings(JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }), ""))
                if (said.Contains(key)) yield return (where, text, key != "icon");
        }
    }

    private static IEnumerable<(string Key, string Text)> Strings(JsonNode? node, string key) => node switch
    {
        JsonObject o => o.SelectMany(p => Strings(p.Value, key == "tips" ? key : p.Key)),
        JsonArray a => a.SelectMany(x => Strings(x, key)),
        JsonValue v when v.TryGetValue(out string? s) => [(key, s)],
        _ => [],
    };

    // ---------------------------------------------------------------- a font file's characters

    private static byte[] Table(byte[] font, string tag)
    {
        for (int i = 0, n = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4)); i < n; i++)
        {
            ReadOnlySpan<byte> row = font.AsSpan(12 + i * 16, 16);
            if (Encoding.ASCII.GetString(row[..4]) == tag) return [.. font.AsSpan((int)BinaryPrimitives.ReadUInt32BigEndian(row[8..]), (int)BinaryPrimitives.ReadUInt32BigEndian(row[12..]))];
        }
        throw new InvalidDataException($"no {tag} table");
    }

    /// <summary>The characters a TrueType file maps (cmap format 4: every one we use is below U+10000).</summary>
    private static IEnumerable<int> Chars(string file)
    {
        byte[] map = Table(File.ReadAllBytes(file), "cmap");
        int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(map.AsSpan(at));
        var found = new HashSet<int>();
        for (int t = 0; t < U16(2); t++)
        {
            int at = (int)BinaryPrimitives.ReadUInt32BigEndian(map.AsSpan(4 + t * 8 + 4));
            if (U16(at) != 4) continue;
            int segs = U16(at + 6) / 2, ends = at + 14, starts = ends + segs * 2 + 2, deltas = starts + segs * 2, offsets = deltas + segs * 2;
            for (int s = 0; s < segs; s++)
                for (int ch = U16(starts + s * 2); ch <= U16(ends + s * 2) && ch < 0xFFFF; ch++)
                {
                    int off = U16(offsets + s * 2), glyph = off == 0 ? (ch + U16(deltas + s * 2)) & 0xFFFF : U16(offsets + s * 2 + off + (ch - U16(starts + s * 2)) * 2);
                    if (glyph != 0) found.Add(ch);
                }
        }
        Assert.NotEmpty(found);
        return found;
    }
}
