using Evolve.Core.Content;

namespace Evolve.Ui.Tests;

/// <summary>
/// N1 Issue 13: <c>evolve-runner new</c>'s scaffolder. Every kind scaffolds into a throwaway copy of the content (and a temp
/// docs folder), and the result loads, passes the presentation lint without a waiver, gets an interactions row, and is
/// removed again by <c>--remove</c>. Nothing is written into the repo.
/// </summary>
public class ScaffoldTests
{
    private static string ScaffoldDir => Path.Combine(TestData.GameDir, "tools", "scaffold");
    private static string RepoDocs => Path.GetFullPath(Path.Combine(TestData.GameDir, "..", "docs"));

    /// <summary>A temp docs/ folder holding a copy of docs/templates (specs are written under it).</summary>
    private sealed class TempDocs : IDisposable
    {
        public string Dir { get; } = Path.Combine(Path.GetTempPath(), "evolve-scaffold-tests", Guid.NewGuid().ToString("N"), "docs");

        public TempDocs()
        {
            Directory.CreateDirectory(Path.Combine(Dir, "templates"));
            foreach (string f in Directory.GetFiles(Path.Combine(RepoDocs, "templates")))
                File.Copy(f, Path.Combine(Dir, "templates", Path.GetFileName(f)));
        }

        public void Dispose()
        {
            try { Directory.Delete(Path.GetDirectoryName(Dir)!, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void Registry_Loads_EveryKindHasItsTemplates()
    {
        ContentScaffold s = ContentScaffold.Load(ScaffoldDir);
        Assert.Equal(["weapon", "enemy", "character", "item", "mutation", "arena", "boss"], s.Kinds.Select(k => k.Kind));
        foreach (ScaffoldKind k in s.Kinds)
            if (k.Spec is ScaffoldSpec spec) Assert.True(File.Exists(Path.Combine(RepoDocs, "templates", spec.Template)), $"{k.Kind}: {spec.Template}");
        Assert.Equal("weapon", s.KindOf("Weapons")?.Kind);
        Assert.Equal("boss", s.KindOf("bosses")?.Kind);
    }

    [Theory]
    [InlineData("weapon", "test-gun", "weapon/test-gun", 3)]
    [InlineData("enemy", "test-mob", "enemy/test-mob", 3)]
    [InlineData("character", "test-hero", "character/test-hero", 3)]
    [InlineData("item", "test-item", "item/test-item", 2)]
    [InlineData("mutation", "test-serum", "mutation/test-serum", 2)]
    [InlineData("arena", "test-room", "arena/test-room", 3)]
    [InlineData("boss", "test-boss", "enemy/test-boss", 4)]
    public void New_PassesValidate_GetsARow_AndRemoves(string kind, string name, string id, int files)
    {
        using var copy = new TestData.Copy();
        using var docs = new TempDocs();
        ContentScaffold s = ContentScaffold.Load(ScaffoldDir);
        var req = new ScaffoldRequest
        {
            Kind = kind, Name = name, PackDir = copy.Path_("base"), DocsDir = docs.Dir, Date = "2026-12-19",
            ExistingIds = new HashSet<string>(TestData.Base.AllIds, StringComparer.Ordinal),
        };
        ScaffoldPlan plan = s.Plan(req);
        Assert.True(plan.Ok, string.Join("; ", plan.Errors));
        Assert.Equal(id, plan.Id);
        List<string> written = ContentScaffold.Write(plan);
        Assert.Equal(files, written.Count);
        Assert.All(written, p => Assert.True(p.StartsWith(copy.Root, StringComparison.Ordinal) || p.StartsWith(docs.Dir, StringComparison.Ordinal), p));

        // validate: the content loads, the presentation lint has no errors (greybox stub, no waiver), the rows generate.
        LoadResult load = ContentLoader.Load(copy.Root);
        Assert.True(load.Ok, load.Report.ToString());
        Assert.Contains(id, load.Content!.AllIds);
        List<ValidationIssue> lint = PresentationLint.Check(PresentationBook.Load(copy.Root), load.Content);
        Assert.DoesNotContain(lint, i => i.Severity == Severity.Error);
        var rows = InteractionRows.Generate(copy.Root, load.Content, File.ReadAllText(Path.Combine(RepoDocs, "design", "interactions.md")));
        Assert.Empty(rows.Errors);
        if (kind != "arena") Assert.Contains($"| `{id}` |", rows.Text); // arenas carry no tags, so no row (§12.1)

        // The spec stub: the heading, Status: Draft, the date, the scaffold line.
        string spec = File.ReadAllText(written.Single(p => p.EndsWith(".md", StringComparison.Ordinal)));
        string[] lines = spec.Split('\n');
        Assert.Equal($"# {(kind == "mutation" ? "Mutation" : ContentScaffold.TitleCase(kind))}: {ContentScaffold.TitleCase(name)}", lines[0]);
        Assert.StartsWith("Status: Draft · Owner: ", lines[2]);
        Assert.EndsWith("Last updated: 2026-12-19", lines[2]);
        Assert.Contains(s.Marker, spec);
        Assert.DoesNotContain("<Name>", spec);

        // Again: refused, nothing changes.
        ScaffoldPlan again = s.Plan(req with { ExistingIds = new HashSet<string>(load.Content.AllIds, StringComparer.Ordinal) });
        Assert.False(again.Ok);
        Assert.Contains(again.Errors, e => e.Contains("already exists in the content"));
        Assert.Equal(files, again.Errors.Count(e => e.EndsWith("(new never overwrites)", StringComparison.Ordinal)));
        Assert.Throws<InvalidOperationException>(() => ContentScaffold.Write(again));

        // --remove deletes exactly the scaffolded files, and the content is as before.
        (List<string> deleted, List<string> kept) = s.Remove(req);
        Assert.Equal(written.OrderBy(p => p), deleted.OrderBy(p => p));
        Assert.Empty(kept);
        Assert.All(written, p => Assert.False(File.Exists(p)));
        Assert.DoesNotContain(id, ContentLoader.Load(copy.Root).Content!.AllIds);
    }

    [Fact]
    public void Remove_KeepsFilesWithoutTheMarker()
    {
        using var copy = new TestData.Copy();
        ContentScaffold s = ContentScaffold.Load(ScaffoldDir);
        // Real content has no marker: --remove on an existing name deletes nothing.
        (List<string> deleted, List<string> kept) = s.Remove(new ScaffoldRequest { Kind = "weapon", Name = "flare-pistol", PackDir = copy.Path_("base") });
        Assert.Empty(deleted);
        Assert.Equal(2, kept.Count);
        Assert.True(File.Exists(copy.Path_("base/weapons/flare-pistol.json")));
    }

    [Theory]
    [InlineData("weapon", "Test_Gun", "kebab-case")]
    [InlineData("gizmo", "test-gizmo", "unknown kind")]
    public void Plan_RejectsBadInput(string kind, string name, string message)
    {
        ContentScaffold s = ContentScaffold.Load(ScaffoldDir);
        ScaffoldPlan plan = s.Plan(new ScaffoldRequest { Kind = kind, Name = name, PackDir = Path.Combine(Path.GetTempPath(), "nowhere") });
        Assert.False(plan.Ok);
        Assert.Contains(plan.Errors, e => e.Contains(message));
        Assert.DoesNotContain(plan.Files, f => File.Exists(f.Path));
    }

    [Fact]
    public void Display_IsJsonEscaped()
    {
        using var copy = new TestData.Copy();
        ContentScaffold s = ContentScaffold.Load(ScaffoldDir);
        ScaffoldPlan plan = s.Plan(new ScaffoldRequest { Kind = "item", Name = "odd-name", Display = "The \"Odd\" One", PackDir = copy.Path_("base") });
        ContentScaffold.Write(plan);
        LoadResult load = ContentLoader.Load(copy.Root);
        Assert.True(load.Ok, load.Report.ToString());
        Assert.Contains("The \\\"Odd\\\" One", File.ReadAllText(copy.Path_("base/items/odd-name.json")));
        Assert.Contains(plan.Notes, n => n.Contains("spec stub skipped")); // no docs folder given
    }
}
