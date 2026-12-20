using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Evolve.Ui;

/// <summary>One kind <c>evolve-runner new</c> knows (an entry of <c>game/tools/scaffold/scaffold.json</c>).</summary>
public sealed record ScaffoldKind
{
    public required string Kind { get; init; }
    public string[] Aliases { get; init; } = [];
    /// <summary>The content ID pattern, e.g. <c>weapon/{{name}}</c>.</summary>
    public required string Id { get; init; }
    public List<ScaffoldFile> Files { get; init; } = [];
    public ScaffoldSpec? Spec { get; init; }
    /// <summary>One line of next steps, printed after the files.</summary>
    public string? Next { get; init; }
}

/// <summary>A template in the scaffold folder and where it goes, relative to the pack folder.</summary>
public sealed record ScaffoldFile(string Template, string To);

/// <summary>A spec stub: <c>docs/templates/&lt;Template&gt;</c> copied to <c>docs/design/content/&lt;To&gt;</c>; <c>Title</c> renames the heading's kind word.</summary>
public sealed record ScaffoldSpec(string Template, string To, string? Title = null);

/// <summary>What to scaffold and where.</summary>
public sealed record ScaffoldRequest
{
    public required string Kind { get; init; }
    public required string Name { get; init; }
    /// <summary>The display name; null = the name in Title Case.</summary>
    public string? Display { get; init; }
    /// <summary>The pack folder the data and presentation files go into.</summary>
    public required string PackDir { get; init; }
    /// <summary>The repo's <c>docs/</c> folder (templates in <c>docs/templates</c>, specs into <c>docs/design/content</c>); null = no spec stub.</summary>
    public string? DocsDir { get; init; }
    /// <summary>Today, as YYYY-MM-DD (tests pin it).</summary>
    public string Date { get; init; } = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    /// <summary>Content IDs already loaded (any pack): the new ID must not be one of them.</summary>
    public ISet<string>? ExistingIds { get; init; }
}

/// <summary>The files a scaffold would write (path → text), or why it can't.</summary>
public sealed class ScaffoldPlan
{
    public string Id { get; init; } = "";
    public ScaffoldKind? Kind { get; init; }
    public List<(string Path, string Text)> Files { get; } = [];
    public List<string> Errors { get; } = [];
    public List<string> Notes { get; } = [];
    public bool Ok => Errors.Count == 0;
}

/// <summary>
/// <c>evolve-runner new &lt;kind&gt; &lt;name&gt;</c> (N1 Issue 13): from the scaffold registry
/// (<c>game/tools/scaffold/scaffold.json</c>, one entry and its template files per kind, so a new kind is data), write a
/// kind's data file(s) with placeholder numbers marked as such, a greybox presentation stub (so the presentation lint
/// passes without a waiver) and a spec stub from <c>docs/templates/</c>. The new item's placeholder tags are what put it in
/// the generated interactions rows (the runner regenerates <c>interactions-rows.md</c>, then validates). Never overwrites:
/// any existing target (or an ID that's already loaded) fails the whole plan and nothing is written.
/// </summary>
public sealed class ContentScaffold
{
    public const string RegistryFile = "scaffold.json";
    private static readonly Regex NamePattern = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record Registry
    {
        public string? Notes { get; init; }
        public string Marker { get; init; } = "SCAFFOLD (evolve-runner new";
        public List<ScaffoldKind> Kinds { get; init; } = [];
    }

    /// <summary>The scaffold folder (registry + templates).</summary>
    public string Dir { get; }
    /// <summary>Text every scaffolded file carries until someone edits it out (<see cref="Remove"/> deletes only files that still have it).</summary>
    public string Marker { get; }
    public IReadOnlyList<ScaffoldKind> Kinds { get; }

    private ContentScaffold(string dir, string marker, List<ScaffoldKind> kinds)
    {
        Dir = dir;
        Marker = marker;
        Kinds = kinds;
    }

    /// <summary>Read <c>scaffold.json</c> from <paramref name="dir"/>; throws on a missing or bad registry (a tooling error).</summary>
    public static ContentScaffold Load(string dir)
    {
        string file = Path.Combine(dir, RegistryFile);
        Registry reg = JsonSerializer.Deserialize<Registry>(File.ReadAllText(file), Json) ?? throw new InvalidDataException($"{file} is empty");
        foreach (ScaffoldKind k in reg.Kinds)
            foreach (string t in k.Files.Select(f => f.Template))
                if (!File.Exists(Path.Combine(dir, t))) throw new InvalidDataException($"{file}: kind '{k.Kind}' names template '{t}', which isn't in {dir}");
        return new ContentScaffold(Path.GetFullPath(dir), reg.Marker, reg.Kinds);
    }

    /// <summary>The scaffold folder next to a content root (<c>game/tools/scaffold</c>), else upward from <paramref name="searchFrom"/>; null if none.</summary>
    public static string? Find(string? contentRoot, params string[] searchFrom)
    {
        if (contentRoot != null)
        {
            string game = Path.GetDirectoryName(Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? ".";
            string beside = Path.Combine(game, "tools", "scaffold");
            if (File.Exists(Path.Combine(beside, RegistryFile))) return beside;
        }
        foreach (string start in searchFrom)
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                foreach (string c in new[] { Path.Combine(dir.FullName, "game", "tools", "scaffold"), Path.Combine(dir.FullName, "tools", "scaffold"), Path.Combine(dir.FullName, "scaffold") })
                    if (File.Exists(Path.Combine(c, RegistryFile))) return c;
        return null;
    }

    /// <summary>The kind for a name or alias (case-insensitive), or null.</summary>
    public ScaffoldKind? KindOf(string kind) =>
        Kinds.FirstOrDefault(k => string.Equals(k.Kind, kind, StringComparison.OrdinalIgnoreCase) || k.Aliases.Any(a => string.Equals(a, kind, StringComparison.OrdinalIgnoreCase)));

    /// <summary>"test-gun" → "Test Gun".</summary>
    public static string TitleCase(string name) =>
        string.Join(' ', name.Split('-', StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    /// <summary>Work out every file and its text, checking the name, the ID and that no target exists yet. Writes nothing.</summary>
    public ScaffoldPlan Plan(ScaffoldRequest req)
    {
        ScaffoldKind? kind = KindOf(req.Kind);
        if (kind == null)
        {
            var bad = new ScaffoldPlan();
            bad.Errors.Add($"unknown kind '{req.Kind}' (known: {string.Join(", ", Kinds.Select(k => k.Kind))})");
            return bad;
        }
        if (!NamePattern.IsMatch(req.Name))
        {
            var bad = new ScaffoldPlan { Kind = kind };
            bad.Errors.Add($"'{req.Name}' is not a kebab-case name (lower-case letters and digits joined by '-', e.g. test-gun)");
            return bad;
        }
        var tokens = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["name"] = req.Name,
            ["display"] = string.IsNullOrWhiteSpace(req.Display) ? TitleCase(req.Name) : req.Display.Trim(),
            ["date"] = req.Date,
            ["pack"] = Path.GetFileName(Path.GetFullPath(req.PackDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
        };
        tokens["marker"] = $"{Marker}, {req.Date})";
        tokens["id"] = Fill(kind.Id, tokens, json: false);
        var plan = new ScaffoldPlan { Id = tokens["id"], Kind = kind };
        if (req.ExistingIds?.Contains(plan.Id) == true) plan.Errors.Add($"'{plan.Id}' already exists in the content; pick another name");

        foreach (ScaffoldFile f in kind.Files)
        {
            string path = Path.GetFullPath(Path.Combine(req.PackDir, Fill(f.To, tokens, json: false)));
            string text = Fill(File.ReadAllText(Path.Combine(Dir, f.Template)), tokens, json: Path.GetExtension(f.Template) == ".json");
            plan.Files.Add((path, text));
        }
        if (kind.Spec is ScaffoldSpec spec)
        {
            string? template = req.DocsDir == null ? null : Path.Combine(req.DocsDir, "templates", spec.Template);
            if (template == null || !File.Exists(template))
                plan.Notes.Add(req.DocsDir == null
                    ? "no docs/ folder next to this content (pass --docs <repo>/docs); spec stub skipped"
                    : $"no spec template {template}; spec stub skipped");
            else
            {
                string path = Path.GetFullPath(Path.Combine(req.DocsDir!, "design", "content", Fill(spec.To, tokens, json: false)));
                plan.Files.Add((path, SpecStub(File.ReadAllText(template), spec, tokens, plan, req.PackDir)));
            }
        }
        foreach ((string path, _) in plan.Files)
            if (File.Exists(path)) plan.Errors.Add($"{path} already exists (new never overwrites)");
        return plan;
    }

    /// <summary>Write a plan's files (refuses if any appeared since it was made). Returns the paths written.</summary>
    public static List<string> Write(ScaffoldPlan plan)
    {
        if (!plan.Ok) throw new InvalidOperationException("the plan has errors: " + string.Join("; ", plan.Errors));
        var written = new List<string>();
        foreach ((string path, string text) in plan.Files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write); // never overwrite, even in a race
            byte[] bytes = new UTF8Encoding(false).GetBytes(text.Replace("\r\n", "\n"));
            stream.Write(bytes);
            written.Add(path);
        }
        return written;
    }

    /// <summary>
    /// Undo a scaffold: delete each file <see cref="Plan"/> would write that exists and still carries the marker (an edited-out
    /// marker means someone worked on it, so it stays). Returns (deleted, kept with the reason).
    /// </summary>
    public (List<string> Deleted, List<string> Kept) Remove(ScaffoldRequest req)
    {
        var deleted = new List<string>();
        var kept = new List<string>();
        ScaffoldPlan plan = Plan(req with { ExistingIds = null });
        if (plan.Kind == null || plan.Errors.Any(e => !e.EndsWith("(new never overwrites)", StringComparison.Ordinal)))
        {
            kept.AddRange(plan.Errors);
            return (deleted, kept);
        }
        foreach ((string path, _) in plan.Files)
        {
            if (!File.Exists(path)) continue;
            if (!File.ReadAllText(path).Contains(Marker, StringComparison.Ordinal))
            {
                kept.Add($"{path}: no scaffold marker (edited since), kept");
                continue;
            }
            File.Delete(path);
            deleted.Add(path);
        }
        return (deleted, kept);
    }

    /// <summary>The template with the title, Status: Draft, the date and a scaffold line filled in.</summary>
    private static string SpecStub(string template, ScaffoldSpec spec, Dictionary<string, string> tokens, ScaffoldPlan plan, string packDir)
    {
        string[] lines = template.Replace("\r\n", "\n").Split('\n');
        int status = -1;
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == 0 && lines[i].StartsWith("# ", StringComparison.Ordinal))
            {
                string head = lines[i][2..];
                int colon = head.IndexOf(':');
                string kindWord = spec.Title ?? (colon > 0 ? head[..colon] : TitleCase(plan.Kind!.Kind));
                lines[i] = $"# {kindWord}: {tokens["display"]}";
            }
            else if (status < 0 && lines[i].StartsWith("Status:", StringComparison.Ordinal))
            {
                status = i;
                lines[i] = Regex.Replace(lines[i], @"^Status:\s*[^·]*", "Status: Draft ");
                lines[i] = Regex.Replace(lines[i], @"Last updated:\s*\S+", "Last updated: " + tokens["date"]);
            }
            else lines[i] = lines[i].Replace("<Name>", tokens["display"], StringComparison.Ordinal);
        }
        string pack = tokens["pack"];
        var data = plan.Kind!.Files.Select(f => $"`{pack}/{Fill(f.To, tokens, json: false)}`");
        string note = $"> {tokens["marker"]}: data {string.Join(", ", data)} (placeholder numbers; `{plan.Id}`). Fill in this spec, register its tags in `interactions.md` (rule 4), tune the data, then drop this line.";
        var outLines = lines.ToList();
        if (status >= 0) outLines.InsertRange(status + 1, ["", note]);
        else outLines.InsertRange(Math.Min(1, outLines.Count), ["", note]);
        return string.Join("\n", outLines);
    }

    /// <summary>Replace <c>{{token}}</c>s; in JSON templates the values are JSON-escaped (they sit inside strings).</summary>
    private static string Fill(string text, Dictionary<string, string> tokens, bool json) =>
        Regex.Replace(text, @"\{\{([a-z]+)\}\}", m =>
            tokens.TryGetValue(m.Groups[1].Value, out string? v)
                ? json ? JsonEncodedText.Encode(v, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping).ToString() : v
                : m.Value);
}
