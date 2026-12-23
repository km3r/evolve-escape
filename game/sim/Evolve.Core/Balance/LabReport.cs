using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>An item's price check: what it is worth on each build, and the price that worth deserves.</summary>
/// <param name="Typical">Average worth over the builds.</param>
/// <param name="Best">Worth on the build it suits most.</param>
/// <param name="FairPrice">The price at which it is as good a buy as the shipped plain items; 0 = too weak to measure.</param>
/// <param name="FairLow">The fair price at one standard error less worth.</param>
/// <param name="FairHigh">The fair price at one standard error more worth.</param>
public sealed record LabPrice(string Id, int Price, double Typical, double Best, string BestBuild, double Worst, string WorstBuild, double Error, int FairPrice, int FairLow, int FairHigh, double Repeat);

/// <summary>Turns the lab's JSON into one report: fair prices, combos, broken builds, and how a run of shops feels.</summary>
public static class LabReport
{
    /// <summary>
    /// Fair prices. People buy what suits them, so an item is priced by the average of its typical worth and its best.
    /// The rate (worth per currency) comes from the shipped plain items, whose prices the user has approved.
    /// </summary>
    public static LabPrice[] Prices(ContentSet content, IReadOnlyList<LabTrialResult> trials, IReadOnlySet<string> shipped)
    {
        var rows = new List<(ItemDef Item, double Typical, LabEffect Best, string BestBuild, LabEffect Worst, string WorstBuild, double Error, double Repeat)>();
        foreach (ItemDef item in content.ItemList.Where(i => i.Price > 0))
        {
            var by = trials.Select(t => (t.Build, E: t.Items.First(e => e.Id == item.Id))).OrderByDescending(x => x.E.Value).ToArray();
            double[] repeat = [.. trials.SelectMany(t => t.Stacks.Where(s => s.Id == item.Id)).Select(s => s.Value)];
            rows.Add((item, by.Average(x => x.E.Value), by[0].E, by[0].Build, by[^1].E, by[^1].Build, SimMath.Sqrt(by.Sum(x => x.E.Error * x.E.Error)) / by.Length, repeat.Length > 0 ? repeat.Average() : double.NaN));
        }
        double Priced((ItemDef Item, double Typical, LabEffect Best, string, LabEffect, string, double Error, double) r) => (r.Typical + r.Best.Value) / 2;
        var plain = rows.Where(r => shipped.Contains(r.Item.Id) && r.Item.Rarity == 1).ToArray();
        double rate = plain.Sum(Priced) / plain.Sum(r => r.Item.Price);
        int P(double worth) => (int)Math.Max(0, Math.Round(worth / rate));
        return [.. rows.Select(r => new LabPrice(r.Item.Id, r.Item.Price, r.Typical, r.Best.Value, r.BestBuild, r.Worst.Value, r.WorstBuild, r.Error,
            P(Priced(r)), P(Priced(r) - r.Error * 1.5), P(Priced(r) + r.Error * 1.5), r.Repeat))];
    }

    public static string Markdown(ContentSet content, IReadOnlyList<LabTrialResult> trials, IReadOnlyList<(string Build, LabPair Screen, LabPair Tested)> pairs,
        IReadOnlyList<LabHuntResult> hunts, IReadOnlyList<(string Pool, LabShopResult Result)> shops, IReadOnlySet<string> shipped)
    {
        var sb = new StringBuilder();
        void L(FormattableString s) => sb.AppendLine(s.ToString(CultureInfo.InvariantCulture));
        string N(string id) => id.StartsWith("item/", StringComparison.Ordinal) ? content.Item(id).Display : id.StartsWith("mutation/", StringComparison.Ordinal) ? content.Mutation(id).Display : id;
        static string Pct(double power) => ((SimMath.Exp(power) - 1) * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);

        L($"## Worth and fair price");
        L($"Worth = how much tougher enemies the build handles with the item, in percent.");
        L($"");
        L($"| Item | New | Price | Fair price (range) | Worth, average | Best build | Worst build | Each of 3 copies | {string.Join(" | ", trials.Select(t => t.Build))} |");
        L($"|---|---|---|---|---|---|---|---|{string.Concat(trials.Select(_ => "---|"))}");
        foreach (LabPrice p in Prices(content, trials, shipped).OrderByDescending(p => p.Typical))
            L($"| {N(p.Id)} | {(shipped.Contains(p.Id) ? "" : "new")} | {p.Price} | {p.FairPrice} ({p.FairLow}-{p.FairHigh}) | {Pct(p.Typical)} ±{p.Error * 100:0.0} | {p.BestBuild} {Pct(p.Best)} | {p.WorstBuild} {Pct(p.Worst)} | {(double.IsNaN(p.Repeat) ? "unique" : Pct(p.Repeat))} | {string.Join(" | ", trials.Select(t => Pct(t.Items.First(e => e.Id == p.Id).Value)))} |");
        L($"");
        L($"For scale, +20% damage is worth {string.Join(", ", trials.Select(t => $"{Pct(t.Damage20.Value)} ({t.Build})"))}.");
        L($"");
        L($"## Combos");
        L($"| Build | Pair | Extra when screened | Extra when re-tested | Sure? |");
        L($"|---|---|---|---|---|");
        foreach ((string build, LabPair screen, LabPair tested) in pairs.OrderByDescending(p => Math.Abs(p.Tested.Z)))
            L($"| {build} | {N(tested.A)} + {N(tested.B)} | {Pct(screen.Extra)} | {Pct(tested.Extra)} ±{tested.Error * 100:0.0} | {(Math.Abs(tested.Z) >= 3 ? "yes" : Math.Abs(tested.Z) >= 2 ? "maybe" : "no")} |");
        L($"");
        L($"## Broken-build hunt");
        L($"| Build | Money | Typical build | Well-chosen build | Best found | Best over well-chosen | What it is (worth of each part) |");
        L($"|---|---|---|---|---|---|---|");
        foreach (LabHuntResult h in hunts)
            L($"| {h.Build} | {h.Budget} | {h.TypicalPower:0.00} | {h.GoodPower:0.00} | {h.BestPower:0.00} ±{h.BestError:0.00} | {h.OverGood * 100:+0;-0}% | {string.Join(", ", h.Parts.Select(x => $"{N(x.Id)}{(x.Copies > 1 ? $" x{x.Copies}" : "")} ({Pct(x.Worth)})"))} |");
        if (shops.Count == 0) return sb.ToString();
        L($"");
        L($"## Whole runs");
        L($"| | {string.Join(" | ", shops.Select(s => $"{s.Pool}, {s.Result.Players}P {s.Result.Profile}"))} |");
        L($"|---|{string.Concat(shops.Select(_ => "---|"))}");
        void Row(string name, Func<LabShopResult, string> f) => L($"| {name} | {string.Join(" | ", shops.Select(s => f(s.Result)))} |");
        static string P0(double x) => (x * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
        static double Mean(IEnumerable<double> xs) { double[] a = [.. xs]; return a.Length == 0 ? 0 : a.Average(); }
        static double Median(IEnumerable<double> xs) { double[] a = [.. xs.Order()]; return a.Length == 0 ? 0 : a[a.Length / 2]; }
        static bool Late(LabVisit v) => v.Wave >= 4;
        Row("Players' runs", r => $"{r.Runs.Length}");
        Row("Won", r => P0(Mean(r.Runs.Select(x => x.Won ? 1.0 : 0))));
        Row("Waves cleared", r => Mean(r.Runs.Select(x => (double)x.Waves)).ToString("0.0", CultureInfo.InvariantCulture));
        Row("Shops with nothing or one thing worth buying, W1-W3", r => P0(Mean(r.Visits.Where(v => !Late(v)).Select(v => v.Good <= 1 ? 1.0 : 0))));
        Row("Same, W4 on", r => P0(Mean(r.Visits.Where(Late).Select(v => v.Good <= 1 ? 1.0 : 0))));
        Row("Shops with a real choice (2+ close cards), W4 on", r => P0(Mean(r.Visits.Where(Late).Select(v => v.Close >= 2 ? 1.0 : 0))));
        Row("Shops left without buying, W4 on", r => P0(Mean(r.Visits.Where(Late).Select(v => v.Bought.Length == 0 ? 1.0 : 0))));
        Row("Money left after the last shop (median)", r => Median(r.Visits.GroupBy(v => (v.Seed, v.Slot)).Select(g => (double)g.MaxBy(v => v.Wave)!.MoneyOut)).ToString("0", CultureInfo.InvariantCulture));
        Row("Money left after W6 (median)", r => Median(r.Visits.Where(v => v.Wave == 6).Select(v => (double)v.MoneyOut)).ToString("0", CultureInfo.InvariantCulture));
        Row("Items bought per player", r => Mean(r.Runs.Select(x => (double)x.Items.Length)).ToString("0.0", CultureInfo.InvariantCulture));
        Row("Runs with 2+ pieces of one combo theme", r => P0(Mean(r.Runs.Select(x => x.ComboPieces >= 2 ? 1.0 : 0))));
        Row("Runs with 3+ pieces", r => P0(Mean(r.Runs.Select(x => x.ComboPieces >= 3 ? 1.0 : 0))));
        Row("Same, runs that cleared 4+ waves", r => P0(Mean(r.Runs.Where(x => x.Waves >= 4).Select(x => x.ComboPieces >= 3 ? 1.0 : 0))));
        Row("Runs with a measured combo by the end", r => P0(Mean(r.Visits.GroupBy(v => (v.Seed, v.Slot)).Select(g => g.Sum(v => v.Clicks) > 0 ? 1.0 : 0))));
        Row("First combo after wave (median of those)", r => Median(r.Visits.Where(v => v.Clicks > 0).GroupBy(v => (v.Seed, v.Slot)).Select(g => (double)g.Min(v => v.Wave))).ToString("0", CultureInfo.InvariantCulture));
        Row("Damage per second, wave 6 against wave 1", r => "x" + (Mean(r.Runs.Where(x => x.DpsByWave.Length >= 6).Select(x => x.DpsByWave[5])) / Math.Max(1, Mean(r.Runs.Select(x => x.DpsByWave.FirstOrDefault())))).ToString("0.0", CultureInfo.InvariantCulture));
        Row("Damage from the main weapon", r => P0(Mean(r.Runs.Select(x => x.TopSource))));
        Row("How alike two runs' item sets are (0 = nothing shared)", r => P0(Alike(r.Runs)));
        L($"");
        foreach ((string pool, LabShopResult r) in shops.Where(s => s.Pool == "lab"))
        {
            L($"### Items in {r.Players}P {r.Profile} runs");
            L($"| Item | Offered and affordable | Bought when it was | Won with it | Won without |");
            L($"|---|---|---|---|---|");
            foreach (ItemDef i in content.ItemList.Where(i => i.Price > 0))
            {
                var seen = r.Visits.Where(v => v.Affordable.Contains(i.Id)).ToArray();
                var with = r.Runs.Where(x => x.Items.Contains(i.Id)).ToArray();
                var without = r.Runs.Where(x => !x.Items.Contains(i.Id)).ToArray();
                L($"| {i.Display} | {seen.Length} | {(seen.Length == 0 ? "-" : P0(Mean(seen.Select(v => v.Bought.Contains(i.Id) ? 1.0 : 0))))} | {(with.Length < 15 ? "-" : P0(Mean(with.Select(x => x.Won ? 1.0 : 0))))} | {P0(Mean(without.Select(x => x.Won ? 1.0 : 0)))} |");
            }
            L($"");
        }
        return sb.ToString();
    }

    /// <summary>Average overlap (shared / all) of the item sets of runs that got past wave 4, over random pairs of runs.</summary>
    private static double Alike(LabRunRow[] rows)
    {
        HashSet<string>[] sets = [.. rows.Where(r => r.Waves >= 4 && r.Items.Length > 0).Select(r => r.Items.ToHashSet())];
        double sum = 0;
        int n = 0;
        for (int i = 0; i < sets.Length; i++)
            for (int step = 1; step <= 7 && i + step < sets.Length; step += 2)
            {
                sum += sets[i].Intersect(sets[i + step]).Count() / (double)sets[i].Union(sets[i + step]).Count();
                n++;
            }
        return n == 0 ? 0 : sum / n;
    }
}
