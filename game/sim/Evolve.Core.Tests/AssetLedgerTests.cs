using System.Text.Json;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 24: every model referenced from presentation data has a row in docs/art/licenses.md (pipeline.md §7).</summary>
public class AssetLedgerTests
{
    [Fact]
    public void EveryPresentationModel_HasALedgerRow()
    {
        string ledger = File.ReadAllText(Path.Combine(TestContent.ContentRoot, "..", "..", "docs", "art", "licenses.md"));
        var missing = new List<string>();
        foreach (string pack in Directory.GetDirectories(TestContent.ContentRoot))
        {
            string dir = Path.Combine(pack, "presentation");
            if (!Directory.Exists(dir)) continue;
            foreach (string kind in Directory.GetDirectories(dir))
                foreach (string file in Directory.GetFiles(kind, "*.json"))
                {
                    using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
                    if (!doc.RootElement.TryGetProperty("model", out JsonElement model) || model.ValueKind != JsonValueKind.String) continue;
                    string id = doc.RootElement.GetProperty("id").GetString()!;
                    // A ledger row names the content ID (or the model path) in its first column.
                    if (!ledger.Contains($"| {id}") && !ledger.Contains(model.GetString()!)) missing.Add($"{id} ({model.GetString()})");
                }
        }
        Assert.True(missing.Count == 0, "add licenses.md ledger rows for: " + string.Join(", ", missing));
    }
}
