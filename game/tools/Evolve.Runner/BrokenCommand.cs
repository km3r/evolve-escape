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

/// <summary><c>evolve-runner broken</c> (<see cref="BrokenBuilds"/>): how often ordinary runs of a step end in a broken build, and how
/// easily each build of a hunt (<c>hunt-&lt;step&gt;.json</c> in <c>--hunt</c>) comes together. Writes <c>broken-&lt;step&gt;.json</c> and <c>.md</c>.</summary>
internal static class BrokenCommand
{
    public const string Usage = "broken --step <easy..a5> [--hunt <dir>] [--builds N] [--calibrate N] [--jobs N] [--out <dir>]";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IncludeFields = true };

    public static int Run(string[] args, ContentSet content, string contentRoot)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string? Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        int Int(string name, int fallback) => int.Parse(Opt(name) ?? fallback.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        if (Opt("--step") is not string step || content.Difficulty("difficulty/" + step) == null) { Console.Error.WriteLine("usage: evolve-runner " + Usage); return 2; }
        string outDir = Opt("--out") ?? Path.Combine(contentRoot, "..", "build", "broken");
        Directory.CreateDirectory(outDir);
        HuntResult? hunt = Opt("--hunt") is string h && File.Exists(Path.Combine(h, $"hunt-{step}.json")) ? JsonSerializer.Deserialize<HuntResult>(File.ReadAllText(Path.Combine(h, $"hunt-{step}.json"))) : null;
        var watch = Stopwatch.StartNew();
        BrokenReport r = new BrokenBuilds(content, "difficulty/" + step, Int("--jobs", 8)).Report(hunt, Int("--builds", 390), Int("--calibrate", 104), 1000);
        File.WriteAllText(Path.Combine(outDir, $"broken-{step}.json"), JsonSerializer.Serialize(r, Json));
        string md = Markdown(content, r);
        File.WriteAllText(Path.Combine(outDir, $"broken-{step}.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"{watch.Elapsed.TotalSeconds:0} s");
        return 0;
    }

    private static string Markdown(ContentSet c, BrokenReport r)
    {
        var inv = CultureInfo.InvariantCulture;
        string Name(string id) => id.StartsWith("stat/", StringComparison.Ordinal) ? c.Stats.Get(id).Display : UnlockRules.Display(c, id);
        var md = new StringBuilder();
        md.AppendLine($"# Broken builds on {c.Difficulty(r.Step)!.Display}\n");
        md.AppendLine(string.Create(inv, $"An ordinary build wins half its last biomes at x{r.Scale.HalfAt:0.0} the step's toughness; builds differ by ±{100 * (Math.Exp(r.Scale.Spread) - 1):0}% (one standard deviation). Climb to real strength: {r.Scale.Scale:0.00} ± {2 * r.Scale.ScaleError:0.00}. Won at a fixed strength: {string.Join(", ", r.Scale.Wins.Select(w => $"x{w.Strength} {100 * w.Won:0}%"))}."));
        md.AppendLine("\n| Share of builds that handle | average shopper | good shopper |\n|---|---|---|");
        foreach (var g in r.Rates.GroupBy(x => x.Factor))
            md.AppendLine(string.Create(inv, $"| {g.Key:0.0}x an ordinary build | {string.Join(" | ", g.Select(x => $"{100 * x.Share:0.0}% ({100 * x.Low:0.0} to {100 * x.High:0.0})"))} |"));
        md.AppendLine(string.Create(inv, $"\n| Character | Broken (x{r.Bar:0.0}) | Average strength |\n|---|---|---|"));
        foreach (var x in r.ByCharacter) md.AppendLine(string.Create(inv, $"| {Name(x.Character)} | {100 * x.Share:0}% of {x.Builds} | {x.Strength:0.00} |"));
        if (r.Plans.Length > 0) md.AppendLine("\n| Strength | On purpose | By accident | Character, start | Needs | Rare | With its best piece / two |\n|---|---|---|---|---|---|---|");
        foreach (BrokenPlan p in r.Plans)
            md.AppendLine(string.Create(inv, $"| {p.Strength:0.0} | {100 * p.OnPurpose:0}% | {100 * p.ByAccident:0.0}% | {Name(p.Plan.Character)}, {Name(p.Plan.Start)} | {(p.Needs.Length == 0 ? "no single piece" : string.Join(", ", p.Needs.Select(n => (n.Copies > 1 ? n.Copies + "× " : "") + Name(n.Id))))} | {p.Rare} | {p.WithOne:0.0} / {p.WithTwo:0.0} |"));
        md.AppendLine(string.Create(inv, $"\nTrigger loops: at most {r.QueuePeak} effects waiting at once, {r.Dropped} thrown away; {r.LoopBuilds} builds over the loop mark ({BrokenBuilds.LoopQueue})."));
        return md.ToString();
    }
}
