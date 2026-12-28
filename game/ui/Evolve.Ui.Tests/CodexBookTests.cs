using System.Text.Json.Nodes;
using Evolve.Core.Profile;
using Evolve.Ui.Router;

namespace Evolve.Ui.Tests;

/// <summary>presentation/codex.json (ui-ux §25): loads clean, covers every source, and has a line for everything the player can meet.</summary>
public class CodexBookTests
{
    [Fact]
    public void The_shipped_file_covers_every_source_and_every_foe()
    {
        CodexBook book = CodexBook.Load(TestData.ContentRoot);
        Assert.Empty(book.Errors);
        Assert.False(book.HideLocked);
        Assert.Equal(Codex.Sources.Keys.Order(), book.Categories.Select(c => c.Source).Order());
        Assert.Empty(book.Gaps(TestData.Base, RunBook.Load(TestData.ContentRoot).All.Select(r => r.Id)));
    }

    [Fact]
    public void An_add_on_pack_adds_a_category_and_a_line_and_can_hide_locked_entries()
    {
        using var copy = new TestData.Copy();
        Directory.CreateDirectory(copy.Path_("more/presentation"));
        File.WriteAllText(copy.Path_("manifest.json"), """{ "format": 1, "packs": ["base", "more"] }""");
        File.WriteAllText(copy.Path_("more/presentation/codex.json"),
            """{ "locked": "hidden", "categories": { "codex/loot": { "order": 45, "label": "Loot", "one": "LOOT", "source": "codex-source/items" } }, "text": { "enemy/crawler": "New line." } }""");
        CodexBook book = CodexBook.Load(copy.Root);
        Assert.Empty(book.Errors);
        Assert.True(book.HideLocked);
        Assert.Contains(book.Categories, c => c.Id == "codex/loot");
        Assert.Contains(book.Categories, c => c.Id == "codex/items");
        Assert.Equal("New line.", book.Text("enemy/crawler"));
        Assert.NotEmpty(book.Text("enemy/guard"));
    }

    [Fact]
    public void Mistakes_are_reported_not_fatal()
    {
        using var copy = new TestData.Copy();
        string file = copy.Path_("base/presentation/codex.json");
        JsonNode json = JsonNode.Parse(File.ReadAllText(file))!;
        json["locked"] = "maybe";
        json["categories"]!["codex/items"]!["source"] = "codex-source/nothing";
        json["categories"]!["codex/serums"]!["colour"] = "red";
        json["text"]!["enemy/nobody"] = "?";
        json["text"]!.AsObject().Remove("enemy/brute");
        File.WriteAllText(file, json.ToJsonString());
        CodexBook book = CodexBook.Load(copy.Root);
        Assert.Equal(3, book.Errors.Count);
        Assert.DoesNotContain(book.Categories, c => c.Id == "codex/items");
        string[] gaps = [.. book.Gaps(TestData.Base, ["run/biome-1"])];
        Assert.Contains(gaps, g => g.Contains("enemy/nobody"));
        Assert.Contains(gaps, g => g.Contains("enemy/brute"));
    }
}
