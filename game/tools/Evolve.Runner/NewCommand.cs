using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Ui;

// N1 Issue 13: `evolve-runner new <kind> <name>` (the scaffolder). Program.cs regenerates the interactions rows and
// validates afterwards; this file only plans, writes and removes the files.
internal static class NewCommand
{
    public const string Usage =
        "new <kind> <name> [--display \"Name\"] [--content <root>] [--pack <dir|name>] [--docs <repo>/docs] [--dry-run] [--remove]";

    /// <summary>What Program.cs does next: nothing (dry run, error) or the rows + validate steps on the content root.</summary>
    public sealed record Outcome(int Code, bool Wrote, string? ContentRoot, string? DocsDir);

    public static Outcome Run(string[] args, string? contentRoot)
    {
        string[] positional = Positional(args);
        if (positional.Length < 2)
        {
            Console.Error.WriteLine("usage: evolve-runner " + Usage);
            return new Outcome(2, false, null, null);
        }
        string kindArg = positional[0], name = positional[1];
        bool dryRun = args.Contains("--dry-run"), remove = args.Contains("--remove");
        string? scaffoldDir = Opt(args, "--scaffold") ?? ContentScaffold.Find(contentRoot, Directory.GetCurrentDirectory(), AppContext.BaseDirectory);
        if (scaffoldDir == null)
        {
            Console.Error.WriteLine("scaffold registry not found (game/tools/scaffold/scaffold.json; pass --scaffold <dir>)");
            return new Outcome(2, false, null, null);
        }
        ContentScaffold scaffold = ContentScaffold.Load(scaffoldDir);

        // The pack: --pack <dir> (a folder) or <name> (a pack under the content root); default: the last pack in the manifest.
        string? packArg = Opt(args, "--pack");
        string? packDir = packArg != null && Directory.Exists(packArg) ? packArg
            : contentRoot == null ? null
            : packArg != null ? Path.Combine(contentRoot, packArg)
            : UiData.PackDirs(contentRoot).LastOrDefault();
        if (packDir == null || !Directory.Exists(packDir))
        {
            Console.Error.WriteLine(packDir == null ? "content folder not found (pass --content <dir> or --pack <dir>)" : $"pack folder not found: {packDir}");
            return new Outcome(2, false, null, null);
        }
        packDir = Path.GetFullPath(packDir);
        // An add-on pack outside a content root (--pack <dir> alone) is scaffolded but not validated here.
        if (contentRoot != null && !UiData.PackDirs(contentRoot).Any(p => string.Equals(Path.GetFullPath(p), packDir, StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine($"note: {packDir} is not a pack in {Path.GetFullPath(contentRoot)}/manifest.json; validate won't see the new files");
            contentRoot = null;
        }
        string? docs = Opt(args, "--docs") ?? DocsNextTo(contentRoot ?? Path.GetDirectoryName(packDir)!);

        HashSet<string>? existing = null;
        if (contentRoot != null && !remove)
        {
            LoadResult loaded = ContentLoader.Load(contentRoot);
            if (loaded.Ok) existing = new HashSet<string>(loaded.Content!.AllIds, StringComparer.Ordinal);
            else Console.WriteLine("note: the content doesn't load as it is (validate will list why); the ID check is file-based only");
        }
        var req = new ScaffoldRequest { Kind = kindArg, Name = name, Display = Opt(args, "--display"), PackDir = packDir, DocsDir = docs, ExistingIds = existing };

        if (remove)
        {
            (List<string> deleted, List<string> kept) = scaffold.Remove(req);
            foreach (string d in deleted) Console.WriteLine($"deleted {d}");
            foreach (string k in kept) Console.WriteLine($"kept    {k}");
            if (deleted.Count == 0) Console.WriteLine("nothing to remove");
            return new Outcome(scaffold.KindOf(kindArg) == null ? 2 : 0, deleted.Count > 0, contentRoot, docs);
        }

        ScaffoldPlan plan = scaffold.Plan(req);
        foreach (string n in plan.Notes) Console.WriteLine($"note: {n}");
        if (!plan.Ok)
        {
            foreach (string e in plan.Errors) Console.Error.WriteLine($"ERROR {e}");
            Console.Error.WriteLine("nothing written");
            return new Outcome(2, false, null, null);
        }
        if (dryRun)
        {
            Console.WriteLine($"dry run: {plan.Id} would write {plan.Files.Count} file(s):");
            foreach ((string path, string text) in plan.Files) Console.WriteLine($"  {path} ({text.Length} chars)");
            return new Outcome(0, false, null, null);
        }
        Console.WriteLine($"new {plan.Kind!.Kind} {plan.Id}:");
        foreach (string path in ContentScaffold.Write(plan)) Console.WriteLine($"wrote {path}");
        if (plan.Kind.Next is string next) Console.WriteLine("next: " + next.Replace("{{id}}", plan.Id).Replace("{{name}}", name));
        Console.WriteLine($"undo: evolve-runner new {plan.Kind.Kind} {name} --remove (deletes the files that still carry the scaffold marker)");
        return new Outcome(0, true, contentRoot, docs);
    }

    /// <summary>The repo's docs/ next to a content root (game/content → docs), if it has the templates.</summary>
    private static string? DocsNextTo(string contentRoot)
    {
        string game = Path.GetDirectoryName(Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? ".";
        string docs = Path.GetFullPath(Path.Combine(game, "..", "docs"));
        return Directory.Exists(Path.Combine(docs, "templates")) ? docs : null;
    }

    private static readonly HashSet<string> Valued = ["--display", "--content", "--pack", "--docs", "--scaffold"];

    private static string[] Positional(string[] args)
    {
        var list = new List<string>();
        for (int i = 1; i < args.Length; i++)
        {
            if (Valued.Contains(args[i])) { i++; continue; }
            if (args[i].StartsWith("--", StringComparison.Ordinal)) continue;
            list.Add(args[i]);
        }
        return [.. list];
    }

    private static string? Opt(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
