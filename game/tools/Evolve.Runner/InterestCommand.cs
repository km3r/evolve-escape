using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Evolve.Core.Balance;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;

/// <summary>
/// <c>evolve-runner interest</c> (<see cref="Interest"/>): measures what every piece is worth early and late in a run of the step,
/// then shop choice, builds that win, pairs and play styles. Piece values are kept in <c>--out</c> and read again, also for
/// another step with the same tools (<c>--values-from hard</c>). Writes <c>interest-&lt;step&gt;.json</c> and <c>.md</c>.
/// </summary>
internal static class InterestCommand
{
    public const string Usage = "interest --step <easy..a5> [--profile <bot>] [--runs N per character] [--per-piece N] [--values-from <step>] [--jobs N] [--out <dir>]";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static int Run(string[] args, ContentSet content, string contentRoot)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string? Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        int Int(string name, int fallback) => int.Parse(Opt(name) ?? fallback.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        if (Opt("--step") is not string step || content.Difficulty("difficulty/" + step) is not DifficultyDef def) { Console.Error.WriteLine("usage: evolve-runner " + Usage); return 2; }
        string outDir = Opt("--out") ?? Path.Combine(contentRoot, "..", "build", "interest"), id = def.Id;
        Directory.CreateDirectory(outDir);
        int jobs = Int("--jobs", 8), per = Int("--per-piece", 120), runs = Int("--runs", 30);
        var watch = Stopwatch.StartNew();
        string[]? open = UnlockRules.EverythingOn(content, id);
        var run = new BotRunOptions { Players = 1, Run = def.Run, Difficulty = id, Available = open, Profile = BotProfile.Skilled with { ShopSlips = 0f }, BudgetMsPerTick = 1e9 };
        RunIncome Income(string of) => RunIncome.Measure(content, run with { Run = content.Difficulty(of)!.Run, Difficulty = of, Available = UnlockRules.EverythingOn(content, of), Seeds = 12, FirstSeed = 40_001, Jobs = jobs, Policies = ["sensible"] });
        string from = Opt("--values-from") is string other ? "difficulty/" + other : id;
        StageValues Values(string stage)
        {
            string file = Path.Combine(outDir, $"values-{from.Split('/')[1]}-{stage}-{content.Fingerprint[..8]}.json"); // other content, other values
            if (File.Exists(file)) return JsonSerializer.Deserialize<StageValues>(File.ReadAllText(file))!;
            int slots = content.RunSlotCount(content.Difficulty(from)!.Run!);
            RunIncome income = Income(from);
            StageValues v = stage == "early"
                ? new PieceLab(content, from, stage, 3, 0.6, income, per * 3, 1, jobs).Measure(per, Interest.ThemePairs(content, from), per / 2)
                : new PieceLab(content, from, stage, slots - 6, slots > 14 ? 3 : 1.5, income, per * 3 / 2, 2, jobs).Measure(per / 2);
            File.WriteAllText(file, JsonSerializer.Serialize(v, Json));
            Console.WriteLine($"{stage} values of {from}: {watch.Elapsed.TotalSeconds:0} s");
            return v;
        }
        StageValues early = Values("early"), late = content.RunSlotCount(def.Run!) > 7 ? Values("late") : early;
        ShopLook[] shops = Interest.Shops(content, id, Income(id), early, late, 1300, jobs);
        var plays = new ConcurrentBag<PlayRow>();
        string profile = Opt("--profile") ?? "human-normal";
        SweepCell[] cells = [.. content.CharacterList.Where(c => open == null || open.Contains(c.Id)).Select(c => new SweepCell(c.Id, run with
        {
            Character = c.Id, Seeds = runs, FirstSeed = 70_001, Profile = BotProfile.ByName(profile), Policies = ["sensible"], Observer = Interest.PlayWatch(plays),
        }))];
        BotSweep.Run(content, cells, jobs);
        InterestResult r = Interest.Measure(content, early, late, shops, plays, id);
        File.WriteAllText(Path.Combine(outDir, $"interest-{step}.json"), JsonSerializer.Serialize(r, Json));
        File.WriteAllText(Path.Combine(outDir, $"plays-{step}.json"), JsonSerializer.Serialize(plays.OrderBy(p => p.Character, StringComparer.Ordinal).ThenBy(p => p.Seed), Json));
        string md = Markdown(content, r, early, late, profile, plays);
        File.WriteAllText(Path.Combine(outDir, $"interest-{step}.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"{watch.Elapsed.TotalSeconds:0} s");
        return 0;
    }

    private static string Markdown(ContentSet c, InterestResult r, StageValues early, StageValues late, string profile, ConcurrentBag<PlayRow> plays)
    {
        var inv = CultureInfo.InvariantCulture;
        string Name(string id) => UnlockRules.Display(c, id);
        string Signed(double climb) => Math.Round(100 * (Math.Exp(climb * LastStand.RealScale) - 1)).ToString("+0;-0;0", inv);
        string Margin(double error) => (196 * error * LastStand.RealScale).ToString("0", inv);
        string Pct(PieceValue? p) => p == null || p.Builds < 2 ? "-" : $"{Signed(p.Value)} ± {Margin(p.Error)}";
        var md = new StringBuilder();
        md.AppendLine(string.Create(inv, $"# Is it interesting? {c.Difficulty(r.Step)!.Display}, {profile} bots"));
        md.AppendLine();
        md.AppendLine("| Measure | Result |\n|---|---|");
        md.AppendLine(string.Create(inv, $"| Shops with at least two good cards | {100 * r.Choice:0}% |"));
        md.AppendLine(string.Create(inv, $"| in the shop after each wave | {string.Join(" ", r.ChoiceByWave.Select(x => (100 * x).ToString("0", inv)))} |"));
        md.AppendLine(string.Create(inv, $"| Items worth wanting (effective number) | {r.WorthWanting:0.0} of {r.Items} |"));
        md.AppendLine(string.Create(inv, $"| Different main weapons that win (effective number) | {r.MainWeapons:0.0} over {r.Winners} wins in {r.Runs} runs |"));
        md.AppendLine(string.Create(inv, $"| A pair beats its parts by | {100 * r.PairGain:+0;-0}% |"));
        md.AppendLine(string.Create(inv, $"| How differently two winning builds play | {100 * r.PlayDiffers:0}% (distance {100 * r.DistanceDiffers:0}, aiming {100 * r.AimDiffers:0}, damage sources {100 * r.SourcesDiffer:0}) |"));
        md.AppendLine(string.Create(inv, $"| Score | {r.Score:0.00} |"));
        md.AppendLine("\n| Character | Won |\n|---|---|");
        foreach (var g in plays.GroupBy(p => p.Character).OrderByDescending(g => g.Count(p => p.Won) / (double)g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            (double lo, double hi) = SweepResult.Margin(g.Count(p => p.Won), g.Count());
            md.AppendLine(string.Create(inv, $"| {Name(g.Key)} | {100.0 * g.Count(p => p.Won) / g.Count():0}% ({100 * lo:0} to {100 * hi:0}) |"));
        }
        md.AppendLine("\nValue of a piece in the builds it is meant for, % tougher enemies handled (95% margin). Early: builds after wave 3. Late: the last biome.\n");
        md.AppendLine("| Piece | Early | Late | Fits |\n|---|---|---|---|");
        foreach (PieceValue p in early.Pieces.Concat(late.Pieces.Where(x => early.Of(x.Id) == null)).OrderBy(p => p.Id.Split('/')[0], StringComparer.Ordinal).ThenByDescending(p => p.Value))
            md.AppendLine(string.Create(inv, $"| {Name(p.Id)} ({p.Id.Split('/')[0]}) | {Pct(early.Of(p.Id))} | {Pct(late.Of(p.Id))} | {100 * p.Fits:0}% |"));
        md.AppendLine("\n| Pair | Together | More than the parts |\n|---|---|---|");
        foreach (PairValue p in early.Pairs.Where(p => p.Builds >= 8).OrderByDescending(p => p.Extra / Math.Max(1e-6, p.Error)))
            md.AppendLine(string.Create(inv, $"| {Name(p.A)} + {Name(p.B)} | {Signed(p.Together)} | {Signed(p.Extra)} ± {Margin(p.Error)} |"));
        md.AppendLine("\nPossible duplicates (the same job, values that can't be told apart):\n");
        foreach (TwinPieces t in r.Twins) md.AppendLine(string.Create(inv, $"- {Name(t.A)} and {Name(t.B)}: {100 * t.SameJob:0}% the same job"));
        return md.ToString();
    }
}
