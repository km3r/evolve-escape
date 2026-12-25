using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>What one part of a found build is worth: the score lost without it.</summary>
public sealed record LabPart(string Id, int Copies, double Worth);

/// <summary>The strongest build found for a budget, against ordinary builds of the same budget.</summary>
/// <param name="TypicalPower">Average score of random builds with the same money and mutations.</param>
/// <param name="GoodPower">The top tenth of those random builds: what a player who chooses well gets.</param>
/// <param name="BestPower">The found build, on fresh seeds.</param>
public sealed record LabHuntResult(string Build, int Budget, double TypicalPower, double GoodPower, double BestPower, double BestError, LabPart[] Parts, string[][] OtherTop)
{
    /// <summary>How much tougher enemies the best build handles than a good one (0.30 = 30%).</summary>
    public double OverGood => SimMath.Exp(BestPower - GoodPower) - 1;
}

/// <summary>
/// Broken-build hunter: evolves item and mutation sets with a fixed budget for the highest score, the way an
/// optimizing player would, stacking included. A big gap over well-chosen ordinary builds means something is broken.
/// </summary>
public static class LabHunt
{
    private sealed record Genome(string[] Items, string[] Mutations);

    public static LabHuntResult Run(ItemLab lab, LabBuild build, int budget, int mutations, int population = 30, int generations = 7, int seeds = 6, int finalSeeds = 120, LabTrialResult? trial = null)
    {
        ItemDef[] shop = [.. lab.ShopItems];
        string[] muts = [.. lab.OpenMutations.Select(m => m.Id)];
        ulong salt = 7000;
        double Draw(long k) => BotProfile.Draw(salt, budget, 77, k);
        long n = 0;
        int Pick(int count) => (int)(Draw(n++) * count);

        // Price of a set, with each repeat of a rising item dearer (no wave inflation: a common yardstick).
        double Cost(IEnumerable<string> ids)
        {
            var count = new Dictionary<string, int>();
            double sum = 0;
            foreach (string id in ids)
            {
                ItemDef d = lab.Content.Item(id);
                int had = count.GetValueOrDefault(id);
                sum += d.Price * SimMath.Pow(1 + d.PriceRisePerCopy, had);
                count[id] = had + 1;
            }
            return sum;
        }
        string[] FillUp(List<string> items)
        {
            while (Cost(items) > budget) items.RemoveAt(Pick(items.Count));
            for (int tries = 0; tries < 30; tries++)
            {
                ItemDef d = shop[Pick(shop.Length)];
                if (d.Unique && items.Contains(d.Id) || Cost(items.Append(d.Id)) > budget) continue;
                items.Add(d.Id);
            }
            return [.. items.Order(StringComparer.Ordinal)];
        }
        // Serums stack; one implant per body slot.
        string[] FillMuts(List<string> ms)
        {
            for (int guard = 0; ms.Count < mutations && guard < 200; guard++)
            {
                string id = muts[Pick(muts.Length)];
                MutationDef d = lab.Content.Mutation(id);
                if (d.Kind == MutationKind.Implant && ms.Concat(build.Mutations).Any(x => lab.Content.Mutation(x).Slot == d.Slot)) continue;
                ms.Add(id);
            }
            return [.. ms.Order(StringComparer.Ordinal)];
        }
        Genome Random() => new(FillUp([]), FillMuts([]));
        Genome Child(Genome a, Genome b)
        {
            List<string> items = [.. a.Items.Concat(b.Items).Where(_ => Draw(n++) < 0.55)];
            items = [.. items.Where((id, i) => !lab.Content.Item(id).Unique || items.IndexOf(id) == i)];
            List<string> ms = [.. a.Mutations.Where(_ => Draw(n++) < 0.75)];
            foreach (string m in b.Mutations)
                if (ms.Count < mutations && Draw(n++) < 0.5 && (lab.Content.Mutation(m).Kind == MutationKind.Serum || !ms.Any(x => lab.Content.Mutation(x).Slot == lab.Content.Mutation(m).Slot))) ms.Add(m);
            if (items.Count > 0 && Draw(n++) < 0.5) items.Add(items[Pick(items.Count)] is string dup && !lab.Content.Item(dup).Unique ? dup : shop.First(s => !s.Unique).Id); // try stacking
            return new Genome(FillUp(items), FillMuts(ms));
        }
        double[] Score(IReadOnlyList<Genome> gs, int runs, ulong first)
        {
            LabScore[] s = lab.RunAll([.. gs.SelectMany(g => Enumerable.Range(0, runs).Select(i => new LabJob(build, g.Items, g.Mutations, first + (ulong)i)))]);
            return [.. gs.Select((_, k) => s.Skip(k * runs).Take(runs).Average(x => x.Power))];
        }

        Genome[] ordinary = [.. Enumerable.Range(0, 60).Select(_ => Random())];
        // Many seeds for the ordinary builds: the top tenth of a noisy average would flatter them.
        double[] normal = Score(ordinary, seeds * 3, 10_000);
        double[] sorted = [.. normal.OrderDescending()];
        var pool = ordinary.Zip(normal, (g, v) => (G: g, V: v)).OrderByDescending(x => x.V).Take(population).ToList();
        // An optimizing player doesn't start from nothing: they know the designed combos and which items are good.
        var known = new List<Genome>();
        foreach (LabCombo c in lab.Setup.Combos)
        {
            string[] names = [.. c.Parts.SelectMany(p => p.Split('+'))];
            for (int i = 0; i < 2; i++)
                known.Add(new Genome(FillUp([.. names.Where(p => p.StartsWith("item/", StringComparison.Ordinal))]), FillMuts([.. names.Where(p => p.StartsWith("mutation/", StringComparison.Ordinal) && !build.Mutations.Contains(p)).Where(p =>
                    !build.Mutations.Any(x => lab.Content.Mutation(x).Kind == MutationKind.Implant && lab.Content.Mutation(x).Slot == lab.Content.Mutation(p).Slot)).Take(mutations)])));
        }
        if (trial != null)
        {
            string[] bestItems = [.. trial.Items.OrderByDescending(e => e.Value / lab.Content.Item(e.Id).Price).Take(10).Select(e => e.Id)], bestMuts = [.. trial.Mutations.OrderByDescending(e => e.Value).Take(5).Select(e => e.Id)];
            for (int i = 0; i < 12; i++)
                known.Add(new Genome(FillUp([.. bestItems.Where(_ => Draw(n++) < 0.6)]), FillMuts([.. bestMuts.Where(m => lab.Content.Mutation(m).Kind == MutationKind.Serum && Draw(n++) < 0.6).Take(mutations)])));
        }
        pool = [.. pool.Concat(known.Zip(Score(known, seeds * 2, 10_000), (g, v) => (G: g, V: v))).OrderByDescending(x => x.V).Take(population)];
        for (int gen = 0; gen < generations; gen++)
        {
            Genome[] kids = [.. Enumerable.Range(0, population).Select(_ => Child(pool[Pick(population / 2)].G, pool[Pick(population / 2)].G))];
            double[] v = Score(kids, seeds, 20_000 + (ulong)gen * 100);
            // Parents are scored again with the children, so a lucky score doesn't stay on top.
            double[] again = Score([.. pool.Select(x => x.G)], seeds, 20_000 + (ulong)gen * 100);
            pool = [.. pool.Select((x, i) => (x.G, V: (x.V + again[i]) / 2)).Concat(kids.Zip(v, (g, s) => (G: g, V: s - 0.02)))
                .OrderByDescending(x => x.V).DistinctBy(x => string.Join(",", x.G.Items.Concat(x.G.Mutations))).Take(population)];
        }
        Genome[] finalists = [.. pool.Take(6).Select(x => x.G)];
        double[] f = Score(finalists, finalSeeds / 2, 40_000);
        Genome best = finalists[Array.IndexOf(f, f.Max())];
        var (mean, var) = LabTrial.Mean(lab, build, best.Items, best.Mutations, finalSeeds, 50_000);
        var parts = new List<LabPart>();
        foreach (IGrouping<string, string> part in best.Items.Concat(best.Mutations).GroupBy(x => x))
        {
            double without = LabTrial.Mean(lab, build, [.. best.Items.Where(x => x != part.Key)], [.. best.Mutations.Where(x => x != part.Key)], finalSeeds / 2, 50_000).Mean;
            parts.Add(new LabPart(part.Key, part.Count(), mean - without));
        }
        return new LabHuntResult(build.Id, budget, normal.Average(), sorted.Take(6).Average(), mean, SimMath.Sqrt(var),
            [.. parts.OrderByDescending(x => x.Worth)], [.. finalists.Where(g => g != best).Take(3).Select(g => g.Items.Concat(g.Mutations).ToArray())]);
    }
}
