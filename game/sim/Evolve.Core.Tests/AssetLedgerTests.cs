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
                    string id = doc.RootElement.GetProperty("id").GetString()!;
                    // A ledger row names the content ID (or the model path) in its first column.
                    if (doc.RootElement.TryGetProperty("model", out JsonElement model) && model.ValueKind == JsonValueKind.String
                        && !ledger.Contains($"| {id}") && !ledger.Contains(model.GetString()!)) missing.Add($"{id} ({model.GetString()})");
                    // Kit pieces and damage-stage models (M6 B4) each need their own row, by model path.
                    if (doc.RootElement.TryGetProperty("pieces", out JsonElement pieces) && pieces.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty piece in pieces.EnumerateObject())
                            if (piece.Value.GetString() is string path && !ledger.Contains(path)) missing.Add($"{id} {piece.Name} ({path})");
                    if (doc.RootElement.TryGetProperty("stages", out JsonElement stages) && stages.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement stage in stages.EnumerateArray())
                            if (stage.TryGetProperty("model", out JsonElement sm) && sm.GetString() is string path && !ledger.Contains(path)) missing.Add($"{id} stage ({path})");
                }
        }
        Assert.True(missing.Count == 0, "add licenses.md ledger rows for: " + string.Join(", ", missing));
    }
}
