using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Balance;
using Evolve.Core.Content;

/// <summary>
/// <c>evolve-runner lab</c>: item balance (docs/balance/item-simulator-plan.md). Each step writes JSON to <c>--out</c> and
/// the next one reads it: trial (worth of every item, pair screen), pairs (re-test the pairs that stood out), hunt
/// (broken builds), shop (full runs with a bot that shops on those numbers), report (all of it as Markdown).
/// </summary>
internal static class LabCommand
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static int Run(string[] args, string? contentRoot)
    {
        string Opt(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        int Int(string name, int fallback) => int.Parse(Opt(name, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
        string step = args.Length > 1 ? args[1] : "";
        if (contentRoot == null || step is not ("trial" or "pairs" or "hunt" or "shop" or "weapons" or "combos" or "report" or "score" or "implants"))
        {
            Console.Error.WriteLine("lab trial|pairs|hunt|shop|weapons|combos|score|implants|report [--build <id>|all] [--runs N] [--jobs N] [--out <dir>] [--lab <dir>]");
            return 2;
        }
        string labDir = Opt("--lab", Path.Combine(contentRoot, "..", "fixtures", "item-lab"));
        string outDir = Opt("--out", Path.Combine(contentRoot, "..", "build", "item-lab"));
        Directory.CreateDirectory(outDir);
        // --give stat/luck=20,stat/armor=4: every player starts with it, to compare what stat cards are worth.
        ContentPatch[] give = [.. Opt("--give", "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(g => new ContentPatch
        {
            Files = "registries/stats.json", Path = $"stats.[id={g.Split('=')[0]}].default", Op = "add", Value = double.Parse(g.Split('=')[1], CultureInfo.InvariantCulture),
        })];
        LoadResult load = ItemLab.LoadWithPack(contentRoot, Path.Combine(labDir, "pack"), give);
        if (!load.Ok) { Console.Error.WriteLine(load.Report); return 1; }
        var lab = new ItemLab(load.Content!, ItemLab.ReadSetup(Path.Combine(labDir, "builds.json")))
        {
            Jobs = Int("--jobs", Math.Max(1, Environment.ProcessorCount - 4)), Players = Int("--players", 1),
        };
        if (step == "combos")
        {
            var results = new List<LabComboResult>();
            Console.WriteLine("| Combo | Build | Each part alone | Together | More than the sum |");
            Console.WriteLine("|---|---|---|---|---|");
            foreach (LabCombo c in lab.Setup.Combos.Where(c => c.Id.Contains(Opt("--only", ""), StringComparison.OrdinalIgnoreCase)))
            {
                LabComboResult r = LabTrial.Combo(lab, c, Int("--runs", 240));
                results.Add(r);
                static string Pct(double x) => ((Math.Exp(x) - 1) * 100).ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + "%";
                Console.WriteLine($"| {r.Id} | {r.Build} | {string.Join(", ", r.Alone.Select(a => $"{a.Id.Split('/')[1]}{(a.Copies > 1 ? $" x{a.Copies}" : "")} {Pct(a.Worth)}"))} | {Pct(r.Together)} | {Pct(r.Extra)} ± {(r.Error * 100).ToString("0.0", CultureInfo.InvariantCulture)} |");
            }
            Save(Path.Combine(outDir, "combos.json"), results);
            return 0;
        }
        if (step == "score")
        {
            // Every set build of builds.json as it is (--only: part of its ID), to compare loadouts head to head.
            Console.WriteLine("| Build | Power | Damage per second | HP lost per minute |");
            Console.WriteLine("|---|---|---|---|");
            foreach (LabBuild b in lab.Setup.Builds.Where(b => b.Id.Contains(Opt("--only", ""), StringComparison.OrdinalIgnoreCase)))
            {
                LabScore[] s = lab.RunAll([.. Enumerable.Range(1, Int("--runs", 240)).Select(i => new LabJob(b, [], [], (ulong)i))]);
                double power = s.Average(x => x.Power), error = Math.Sqrt(s.Sum(x => (x.Power - power) * (x.Power - power)) / Math.Max(1, s.Length - 1) / s.Length);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {b.Id} | {power:0.00} +- {error:0.00} | {s.Average(x => x.DamagePerSecond):0} | {s.Average(x => x.HpLostPerMinute):0} |"));
            }
            return 0;
        }
        if (step == "implants")
        {
            // What each implant and its Mk II add to the reference builds with their own implants taken out (Q-193), on the
            // same seeds. --only: part of an implant's ID. --serums: the serums too, to compare. "-" = it doesn't fit the build.
            string only = Opt("--only", "");
            string[] on = Opt("--builds", "aimed-guns,auto-tech,melee-tank,elements,late-mixed,late-melee").Split(',');
            int runs = Int("--runs", 120);
            var rows = lab.Content.MutationList.Where(m => (m.Kind == MutationKind.Implant || args.Contains("--serums")) && m.Id.Contains(only, StringComparison.OrdinalIgnoreCase))
                .SelectMany(m => lab.Content.Mk2Of(m.Id) is MutationDef up ? new[] { m, up } : [m]).ToArray();
            var cells = rows.ToDictionary(m => m.Id, _ => new List<string>());
            foreach (string id in on)
            {
                LabBuild full = lab.Setup.Builds.First(b => b.Id == id);
                LabBuild b = full with { Mutations = [.. full.Mutations.Where(m => lab.Content.Mutation(m).Kind != MutationKind.Implant)] };
                bool Fits(MutationDef m) => m.Kind != MutationKind.Implant || m.Needs.All(n => b.Weapons.Any(x => Evolve.Core.Stats.TagFilter.Matches(n, lab.Content.Weapon(x.Split('@')[0]).Tags, out _)));
                MutationDef[] tried = [.. rows.Where(m => Fits(m) && (m.Exclusive == null || m.Exclusive == b.Character))];
                LabScore[] scores = lab.RunAll([.. Enumerable.Range(0, (tried.Length + 1) * runs).Select(i => new LabJob(b, [], i < runs ? [] : [tried[i / runs - 1].Id], (ulong)(i % runs + 1)))]);
                foreach (MutationDef m in rows)
                {
                    int at = Array.IndexOf(tried, m);
                    if (at < 0) { cells[m.Id].Add("-"); continue; }
                    double[] d = [.. Enumerable.Range(0, runs).Select(i => (double)(scores[(at + 1) * runs + i].Power - scores[i].Power))];
                    double mean = d.Average(), error = 2 * Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / (runs - 1) / runs);
                    cells[m.Id].Add(string.Create(CultureInfo.InvariantCulture, $"{(Math.Exp(mean) - 1) * 100:+0;-0} ± {error * 100:0}"));
                }
            }
            Console.WriteLine($"| Implant, % power | {string.Join(" | ", on)} |");
            Console.WriteLine($"|---{string.Concat(on.Select(_ => "|---"))}|");
            foreach (MutationDef m in rows) Console.WriteLine($"| {m.Display} | {string.Join(" | ", cells[m.Id])} |");
            return 0;
        }
        if (step == "weapons")
        {
            // Every shop weapon on equal terms: four of it, no items or mutations, on a neutral character. Close-range
            // weapons are played both ways (keeping away, brawling) and get the better one, as a person would choose.
            int runs = Int("--runs", 240), tier = Int("--tier", 1);
            Console.WriteLine($"| Weapon (x4, T{tier}) | Survives (s) | Power | Damage per second | HP lost per minute | Played |");
            Console.WriteLine("|---|---|---|---|---|---|");
            var rows = new List<(double Power, string Row)>();
            foreach (WeaponDef d in lab.Content.WeaponList.Where(x => x.InShop && !x.Part && x.Tags.Contains("tier:1")))
            {
                (double Power, string Row) best = (double.MinValue, "");
                foreach (string how in d.Tags.Contains("family:melee") ? new[] { "BrawlShare=0", "BrawlShare=0.5" } : [""])
                {
                    var b = new LabBuild { Id = d.Id, Character = "character/baseline", Weapons = [.. Enumerable.Repeat($"{d.Id}@{tier}", 4)], Knobs = how, StartLevel = float.Parse(Opt("--level", "1"), CultureInfo.InvariantCulture) };
                    LabScore[] s = lab.RunAll([.. Enumerable.Range(1, runs).Select(i => new LabJob(b, [], [], (ulong)i))]);
                    double power = s.Average(x => x.Power);
                    if (power > best.Power) best = (power, string.Create(CultureInfo.InvariantCulture, $"| {d.Display} | {s.Average(x => x.Seconds):0} | {power:0.00} | {s.Average(x => x.DamagePerSecond):0} | {s.Average(x => x.HpLostPerMinute):0} | {(how == "BrawlShare=0.5" ? "close" : "away")} |"));
                }
                rows.Add(best);
            }
            foreach (var r in rows.OrderByDescending(x => x.Power)) Console.WriteLine(r.Row);
            return 0;
        }
        if (step == "report")
        {
            T[] All<T>(string pattern) => [.. Directory.GetFiles(outDir, pattern).Order(StringComparer.Ordinal).Select(f => JsonSerializer.Deserialize<T>(File.ReadAllText(f))!)];
            LabTrialResult[] trials = [.. lab.Setup.Builds.Select(b => Path.Combine(outDir, $"trial-{b.Id}.json")).Where(File.Exists).Select(f => JsonSerializer.Deserialize<LabTrialResult>(File.ReadAllText(f))!)]; // solo
            var tested = lab.Setup.Builds.Where(b => File.Exists(Path.Combine(outDir, $"pairs-{b.Id}.json"))).SelectMany(b =>
                JsonSerializer.Deserialize<LabPair[]>(File.ReadAllText(Path.Combine(outDir, $"pairs-{b.Id}.json")))!
                    .Select(p => (b.Id, trials.First(t => t.Build == b.Id).Pairs.First(x => x.A == p.A && x.B == p.B), p))).ToArray();
            var shops = Directory.GetFiles(outDir, "shop-*.json").Order(StringComparer.Ordinal)
                .Select(f => (Path.GetFileName(f).Split('-')[1], JsonSerializer.Deserialize<LabShopResult>(File.ReadAllText(f))!)).ToArray();
            var shipped = ContentLoader.Load(contentRoot).Content!.ItemList.Select(i => i.Id).ToHashSet();
            string md = LabReport.Markdown(lab.Content, trials, tested, All<LabHuntResult>("hunt-*.json"), shops, shipped);
            File.WriteAllText(Path.Combine(outDir, "report.md"), md);
            Console.WriteLine($"wrote {Path.Combine(outDir, "report.md")}");
            return 0;
        }
        if (step == "shop")
        {
            // The numbers come from the solo trials; the runs can be any team size.
            var watch = Stopwatch.StartNew();
            LabTrialResult[] trials = [.. lab.Setup.Builds.Select(b => JsonSerializer.Deserialize<LabTrialResult>(File.ReadAllText(Path.Combine(outDir, $"trial-{b.Id}.json")))!)];
            LabPair[] pairs = [.. lab.Setup.Builds.Select(b => Path.Combine(outDir, $"pairs-{b.Id}.json")).Where(File.Exists).SelectMany(f => JsonSerializer.Deserialize<LabPair[]>(File.ReadAllText(f))!)];
            string comboFile = Path.Combine(outDir, "combos.json");
            LabComboResult[] combos = File.Exists(comboFile) ? JsonSerializer.Deserialize<LabComboResult[]>(File.ReadAllText(comboFile))! : [];
            // --set shop.nudge.perPiece=0.4: the same runs under another rule.
            if (Opt("--set", "") is { Length: > 0 } set) Evolve.Core.Runs.EconomySim.Apply(lab.Content, set.Split('=')[0], double.Parse(set.Split('=')[1], CultureInfo.InvariantCulture));
            string tag = Opt("--tag", "");
            // --pool shipped: only what the game sells today, for a before and after.
            string pool = Opt("--pool", "lab"), profile = Opt("--profile", "human-normal");
            string[]? available = null;
            if (pool == "shipped")
            {
                var shipped = ContentLoader.Load(contentRoot).Content!;
                available = [.. shipped.ItemList.Select(i => i.Id), .. shipped.WeaponList.Select(x => x.Id), .. shipped.MutationList.Select(x => x.Id), .. shipped.CharacterList.Select(x => x.Id)];
            }
            Save(Path.Combine(outDir, $"shop-{pool}{tag}-{profile}-{lab.Players}p.json"), LabShop.Run(lab, new LabValues(lab, trials, pairs, combos), Int("--runs", 200), profile, Opt("--character", "character/baseline"), available, Opt("--run", "run/biome-1")));
            Console.WriteLine($"lab shop {pool} {profile} {lab.Players}P: {watch.Elapsed.TotalSeconds:0} s");
            return 0;
        }
        string which = Opt("--build", "all");
        LabBuild[] builds = [.. lab.Setup.Builds.Where(b => which == "all" || b.Id == which)];
        if (builds.Length == 0) { Console.Error.WriteLine($"no lab build '{which}' ({string.Join(", ", lab.Setup.Builds.Select(b => b.Id))})"); return 2; }
        string team = lab.Players > 1 ? $"-{lab.Players}p" : "";
        foreach (LabBuild b in builds)
        {
            var watch = Stopwatch.StartNew();
            switch (step)
            {
                case "trial":
                    Save(Path.Combine(outDir, $"trial-{b.Id}{team}.json"), LabTrial.Run(lab, b, Int("--runs", 4000), Int("--stack-runs", 150)));
                    break;
                case "pairs":
                {
                    var trial = JsonSerializer.Deserialize<LabTrialResult>(File.ReadAllText(Path.Combine(outDir, $"trial-{b.Id}{team}.json")))!;
                    int top = Int("--top", 6);
                    LabPair[] pick = [.. trial.Pairs.OrderByDescending(p => p.Z).Take(top), .. trial.Pairs.OrderBy(p => p.Z).Take(top / 2)];
                    Save(Path.Combine(outDir, $"pairs-{b.Id}{team}.json"), LabTrial.Confirm(lab, b, pick.Select(p => (p.A, p.B)), Int("--runs", 300)));
                    break;
                }
                case "hunt":
                    Save(Path.Combine(outDir, $"hunt-{b.Id}{team}.json"), LabHunt.Run(lab, b, Int("--budget", b.Stage == "late" ? 350 : 240), Int("--mutations", b.Stage == "late" ? 4 : 3),
                        trial: File.Exists(Path.Combine(outDir, $"trial-{b.Id}.json")) ? JsonSerializer.Deserialize<LabTrialResult>(File.ReadAllText(Path.Combine(outDir, $"trial-{b.Id}.json"))) : null));
                    break;
            }
            Console.WriteLine($"lab {step} {b.Id}{team}: {watch.Elapsed.TotalSeconds:0} s");
        }
        return 0;
    }

    private static void Save<T>(string path, T value) => File.WriteAllText(path, JsonSerializer.Serialize(value, Json));
}
