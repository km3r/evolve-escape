using System.Text.Json;

namespace Evolve.Ui.Tests;

/// <summary>N1 Issue 12: the per-content rows generator (interactions.md §12.1) and its staleness check.</summary>
public class InteractionRowsTests
{
    private static readonly HashSet<string> Tags = new(StringComparer.Ordinal)
    {
        "mode:auto", "family:tech", "delivery:beam", "element:shock", "trigger:on-wave-end", "effect:economy", "tier:1",
    };

    private const string Doc = """
        # Interactions
        ## 1. Tag registry (closed list)
        | Namespace | Values |
        |---|---|
        | `mode:` | `auto` |

        ## 12. Per-content rows
        ### 12.2 Tag → rules table
        | Tag or field | Rules |
        |---|---|
        | `mode:auto` | §5.6 (auto targeting), §7.2 (strict fallback) |
        | `family:*` | §2 step 3, §6.1 |
        | `element:*` | §4.1, §4.3 |
        | `trigger:*` | §3 |
        | `effect:economy` | §10 |
        | `tier:1`–`tier:4` | §5.3 |
        | field `procCoefficient` | §3, §4.3 |

        ### 12.3 Hand notes: weapons
        | ID | Item | Spec tags (+ data) | Worst combo |
        |---|---|---|---|
        | `weapon/zap-gun` | Zap Gun | `mode:auto` `family:tech` `delivery:beam` `element:shock` | two of them \| a coil |

        ## 13. Something else
        | ID | Not | Rows |
        |---|---|---|
        | `weapon/ghost` | ignored | outside §12 |
        """;

    private sealed class Fixture : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "evolve-rows-tests", Guid.NewGuid().ToString("N"));

        public Fixture()
        {
            Put("base/weapons/zap-gun.json", """
                { "id": "weapon/zap-gun", "display": "Zap Gun",
                  "notes": "Spec: docs/design/content/weapons/zap-gun.md (Draft).",
                  "tags": ["mode:auto", "family:tech", "delivery:beam", "element:shock", "tier:1"],
                  "stats": { "damage": 9, "procCoefficient": 0.5 }, "fusesWith": ["weapon/other"] }
                """);
            Put("base/items/coin-purse.json", """
                { "id": "item/coin-purse", "display": "Coin Purse", "tags": ["effect:economy"], "unique": true, "rarity": 2,
                  "effects": [ { "on": "trigger:on-wave-end", "do": [ { "verb": "verb/grant-currency", "fraction": 0.1 } ] } ] }
                """);
            Put("base/registries/tags.json", """{ "id": "registry/not-a-row" }""");
        }

        public void Put(string rel, string json)
        {
            string path = Path.Combine(Root, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }

        public InteractionRowsResult Generate() => InteractionRows.Generate(Root, ["base"], Tags, Doc);

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void TwoItems_ProduceTheExpectedRows()
    {
        using var fx = new Fixture();
        InteractionRowsResult r = fx.Generate();
        Assert.Empty(r.Errors);
        Assert.Equal(2, r.RowCount);
        string[] lines = r.Text.Split('\n');
        Assert.Contains("| `weapon/zap-gun` | Zap Gun | `mode:auto` `family:tech` `delivery:beam` `element:shock` `tier:1` | — | procCoefficient 0.5 · fusesWith `weapon/other` | §2 step 3, §3, §4.1, §4.3, §5.3, §5.6, §6.1, §7.2 | **Item:** Zap Gun<br>**Worst combo:** two of them \\| a coil | `docs/design/content/weapons/zap-gun.md` |", lines);
        Assert.Contains("| `item/coin-purse` | Coin Purse | `effect:economy` | `trigger:on-wave-end` → `verb/grant-currency` | unique true · rarity 2 | §3, §10 | TBD: no hand note | — |", lines);
        // One table per kind, in §12.1's order; empty kinds print nothing.
        Assert.True(Array.IndexOf(lines, "## Weapons (1)") < Array.IndexOf(lines, "## Items (1)"));
        Assert.DoesNotContain("## Evolved weapons (0)", lines);
        // Checks: the missing hand note, the spec-vs-data difference, §12.2 gaps; tables outside §12 are not hand notes.
        Assert.Contains(r.Checks, c => c.StartsWith("no hand note (1;") && c.Contains("`item/coin-purse`"));
        Assert.Contains("`weapon/zap-gun`: spec tags differ from data (data has `tier:1`)", r.Checks);
        Assert.Contains("tag `delivery:beam` has no row in §12.2 (tag → rules)", r.Checks);
        Assert.DoesNotContain(r.Checks, c => c.Contains("weapon/ghost"));
        Assert.Contains("Status: Generated", r.Text);
        Assert.DoesNotContain("\r", r.Text);
    }

    [Fact]
    public void Output_IsDeterministic()
    {
        using var fx = new Fixture();
        Assert.Equal(fx.Generate().Text, fx.Generate().Text);
    }

    [Fact]
    public void Check_CatchesAStaleFile()
    {
        using var fx = new Fixture();
        string file = Path.Combine(fx.Root, "rows.md");
        Assert.False(InteractionRows.IsCurrent(file, fx.Generate().Text)); // no file yet
        InteractionRows.Write(file, fx.Generate().Text);
        Assert.True(InteractionRows.IsCurrent(file, fx.Generate().Text));
        File.WriteAllText(file, File.ReadAllText(file).Replace("\n", "\r\n"));
        Assert.True(InteractionRows.IsCurrent(file, fx.Generate().Text)); // a CRLF checkout is still current

        // A tag edit without regenerating: stale.
        fx.Put("base/items/coin-purse.json", """{ "id": "item/coin-purse", "display": "Coin Purse", "tags": ["effect:economy", "family:tech"] }""");
        Assert.False(InteractionRows.IsCurrent(file, fx.Generate().Text));
    }

    [Fact]
    public void PartWeapons_FoldIntoTheirParent_AndEvolvedRowsGetParentsAndBudget()
    {
        using var fx = new Fixture();
        fx.Put("base/weapons/big-zap.json", """
            { "id": "weapon/big-zap", "display": "Big Zap", "tags": ["mode:auto", "family:tech", "tier:evolved"], "autoPart": "weapon/big-zap-arc" }
            """);
        fx.Put("base/weapons/big-zap-arc.json", """
            { "id": "weapon/big-zap-arc", "display": "arc", "part": true, "tags": ["mode:auto", "element:shock", "tier:evolved"], "stats": { "procCoefficient": 0.3 } }
            """);
        fx.Put("base/recipes/big-zap.json", """{ "id": "recipe/big-zap", "parents": ["weapon/zap-gun", "weapon/other"], "result": "weapon/big-zap" }""");
        InteractionRowsResult r = fx.Generate();
        Assert.Equal(3, r.RowCount);
        Assert.DoesNotContain("| `weapon/big-zap-arc` |", r.Text);
        string row = Assert.Single(r.Text.Split('\n'), l => l.StartsWith("| `weapon/big-zap` |"));
        Assert.Contains("`mode:auto` `family:tech` `tier:evolved` `element:shock`", row);
        Assert.Contains("parents `weapon/zap-gun` + `weapon/other` · budget 1·0·1·1", row);
        Assert.Contains("part procCoefficient 0.3", row);
        Assert.Contains("## Evolved weapons (1)", r.Text);
    }

    /// <summary>Issue 12 acceptance: the generated rows cover every content item that has tags (parts fold into their parent).</summary>
    [Fact]
    public void RealContent_EveryTaggedItemHasARow()
    {
        string doc = File.ReadAllText(Path.Combine(TestData.GameDir, "..", "docs", "design", "interactions.md"));
        InteractionRowsResult r = InteractionRows.Generate(TestData.ContentRoot, TestData.Base, doc);
        Assert.Empty(r.Errors);
        int tagged = 0;
        foreach (string file in Directory.EnumerateFiles(Path.Combine(TestData.ContentRoot, "base"), "*.json", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(Path.Combine(TestData.ContentRoot, "base"), file).Replace('\\', '/');
            if (rel.StartsWith("registries/") || rel.StartsWith("presentation/")) continue;
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            JsonElement root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("id", out JsonElement id)) continue;
            bool hasTags = (root.TryGetProperty("tags", out JsonElement t) && t.GetArrayLength() > 0)
                           || root.TryGetProperty("tag", out _) || root.TryGetProperty("strain", out _);
            if (!hasTags) continue;
            tagged++;
            bool part = root.TryGetProperty("part", out JsonElement p) && p.ValueKind == JsonValueKind.True;
            if (part) Assert.Contains($"autoPart `{id.GetString()}`", r.Text);
            else Assert.Contains($"| `{id.GetString()}` |", r.Text);
        }
        Assert.True(tagged > 40, $"only {tagged} tagged items found");
    }
}
