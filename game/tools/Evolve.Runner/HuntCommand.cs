using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Evolve.Core.Balance;
using Evolve.Core.Content;
using Evolve.Core.Profile;

/// <summary><c>evolve-runner hunt</c>: the strongest builds of a ladder step (<see cref="BuildHunt"/>). Quick (about a minute on a free
/// PC) unless <c>--long</c>. Writes <c>hunt-&lt;step&gt;.json</c> and <c>.md</c> to <c>--out</c>.</summary>
internal static class HuntCommand
{
    public const string Usage = "hunt --step <easy..a5> [--long] [--rounds N] [--seed N] [--jobs N] [--out <dir>]";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static int Run(string[] args, ContentSet content, string contentRoot)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string? Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        if (Opt("--step") is not string step) { Console.Error.WriteLine("usage: evolve-runner " + Usage); return 2; }
        string outDir = Opt("--out") ?? Path.Combine(contentRoot, "..", "build", "hunt");
        Directory.CreateDirectory(outDir);
        try
        {
            string id = "difficulty/" + step;
            HuntOptions o = (args.Contains("--long") ? HuntOptions.Long(id) : new HuntOptions { Step = id }) with
            {
                Seed = ulong.Parse(Opt("--seed") ?? "1", CultureInfo.InvariantCulture), Jobs = int.Parse(Opt("--jobs") ?? "8", CultureInfo.InvariantCulture),
            };
            if (Opt("--rounds") is string rounds) o = o with { Rounds = int.Parse(rounds, CultureInfo.InvariantCulture) }; // overnight: 100 or more
            var watch = Stopwatch.StartNew();
            HuntResult r = new BuildHunt(content, o).Run();
            File.WriteAllText(Path.Combine(outDir, $"hunt-{step}.json"), JsonSerializer.Serialize(r, Json));
            string md = Markdown(content, r);
            File.WriteAllText(Path.Combine(outDir, $"hunt-{step}.md"), md);
            Console.WriteLine(md);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{r.Tried} builds tried in {watch.Elapsed.TotalSeconds:0} s"));
            return 0;
        }
        catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
    }

    private static string Markdown(ContentSet c, HuntResult r)
    {
        var inv = CultureInfo.InvariantCulture;
        string Name(string id) => id.StartsWith("stat/", StringComparison.Ordinal) ? c.Stats.Get(id).Display : UnlockRules.Display(c, id);
        double Times(double power) => Math.Exp((power - r.Typical) * LastStand.RealScale);
        var md = new StringBuilder();
        md.AppendLine(string.Create(inv, $"# Strongest builds on {c.Difficulty(r.Step)!.Display}"));
        md.AppendLine();
        md.AppendLine(string.Create(inv, $"Strength = how tough the enemies it handles are, next to an ordinary build's (1.0). A well-built ordinary one (top tenth): {Times(r.GoodTenth):0.00}. Broken from {BrokenBuilds.Bar:0.0}: {100 * r.OrdinaryBroken:0}% of {r.OrdinaryBuilds.Length} ordinary builds."));
        md.AppendLine();
        md.AppendLine("| # | Strength | Broken runs | Character, start | Plan | What makes it work (strength without it) |");
        md.AppendLine("|---|---|---|---|---|---|");
        int n = 0;
        foreach (HuntFound f in r.Found)
            md.AppendLine(string.Create(inv, $"| {++n} | {Times(f.Power):0.00} ± {2 * f.Error * LastStand.RealScale * Times(f.Power):0.00} | {100 * f.Broken:0}% | {Name(f.Plan.Character)}, {Name(f.Plan.Start)} | {string.Join(", ", f.Plan.Pieces.Select(Name))}; {f.Plan.Rerolls} rerolls | {string.Join(", ", f.Parts.Where(p => p.Worth > 0.05).Take(6).Select(p => $"{(p.Copies > 1 ? p.Copies + "× " : "")}{Name(p.Id)} ({Times(f.Power - p.Worth):0.00})"))} |"));
        return md.ToString();
    }
}
