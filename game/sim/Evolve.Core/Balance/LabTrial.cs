using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>A measured effect on <see cref="LabScore.Power"/>, with its standard error.</summary>
public sealed record LabEffect(string Id, double Value, double Error)
{
    public double Z => Error > 0 ? Value / Error : 0;
}

/// <summary>What two things add together beyond the sum of each alone.</summary>
public sealed record LabPair(string A, string B, double Extra, double Error)
{
    public double Z => Error > 0 ? Extra / Error : 0;
}

/// <summary>One build's trial: each item's worth, each pair's extra, what 20% damage is worth, and three copies against one.</summary>
public sealed record LabTrialResult(string Build, int Runs, LabEffect[] Items, LabEffect[] Mutations, LabPair[] Pairs, LabEffect Damage20, LabEffect[] Stacks);

/// <summary>
/// Item trial and combo screen. Every run gets a random handful of items and mutations, so one batch measures every item
/// and every pair at once, in many different builds, instead of one item on one build. A ridge regression splits the
/// score into what each thing adds alone and what each pair adds on top. Pairs are then re-tested on their own.
/// </summary>
public static class LabTrial
{
    public const float ItemShare = 0.18f;
    public const int ExtraMutations = 2;

    public static LabTrialResult Run(ItemLab lab, LabBuild build, int runs, int stackRuns, ulong firstSeed = 1)
    {
        string[] items = [.. lab.ShopItems.Select(i => i.Id)];
        string[] muts = [.. lab.OpenMutations.Select(m => m.Id).Where(m => !build.Mutations.Contains(m))];
        var jobs = new LabJob[runs];
        for (int i = 0; i < runs; i++)
        {
            ulong seed = firstSeed + (ulong)i;
            var its = items.Where((_, k) => BotProfile.Draw(seed, 0, 101, k) < ItemShare).ToArray();
            var ms = muts.OrderBy(m => BotProfile.Draw(seed, 0, 102, Array.IndexOf(muts, m))).Take(ExtraMutations).ToArray();
            jobs[i] = new LabJob(build, its, ms, seed);
        }
        LabScore[] scores = lab.RunAll(jobs);

        // Columns: one per play style (their average is the baseline), each item, each mutation, each pair with an item in it.
        int styles = lab.Setup.Styles.Length;
        string[] all = [.. items, .. muts];
        var index = all.Select((id, k) => (id, k)).ToDictionary(x => x.id, x => x.k);
        var pairs = new List<(int A, int B)>();
        var pairIndex = new Dictionary<(int, int), int>();
        for (int a = 0; a < items.Length; a++)
            for (int b = a + 1; b < all.Length; b++) { pairIndex[(a, b)] = pairs.Count; pairs.Add((a, b)); }
        int cols = styles + all.Length + pairs.Count;
        var model = new Ridge(cols);
        var active = new List<int>();
        for (int i = 0; i < runs; i++)
        {
            active.Clear();
            active.Add((int)(jobs[i].Seed % (ulong)styles));
            int[] has = [.. jobs[i].Items.Concat(jobs[i].Mutations).Select(x => index[x]).Order()];
            foreach (int h in has) active.Add(styles + h);
            for (int x = 0; x < has.Length; x++)
                for (int y = x + 1; y < has.Length; y++)
                    if (pairIndex.TryGetValue((has[x], has[y]), out int pc)) active.Add(styles + all.Length + pc);
            model.Add(active, scores[i].Power);
        }
        // Prior: a pair is probably worth nothing (sd 0.04); single items are left free.
        (double[] beta, double[] se, double[,] cov) = model.Solve(c => c < styles + all.Length ? 1e-3 : 1.0 / (0.04 * 0.04));
        double Freq(int k) => k < items.Length ? ItemShare : ExtraMutations / (double)muts.Length;
        LabEffect Main(int k)
        {
            // An item's worth in the average run: alone, plus its pairs with what the average run also holds.
            var terms = new List<(int Col, double W)> { (styles + k, 1) };
            foreach (((int a, int b), int pc) in pairIndex)
                if (a == k) terms.Add((styles + all.Length + pc, Freq(b)));
                else if (b == k) terms.Add((styles + all.Length + pc, Freq(a)));
            double v = 0, var = 0;
            foreach ((int c, double w) in terms)
            {
                v += beta[c] * w;
                foreach ((int d, double u) in terms) var += w * u * cov[c, d];
            }
            return new LabEffect(all[k], v, SimMath.Sqrt(Math.Max(0, var)));
        }
        LabEffect[] main = [.. Enumerable.Range(0, all.Length).Select(Main)];
        LabPair[] found = [.. pairs.Select((p, k) => new LabPair(all[p.A], all[p.B], beta[styles + all.Length + k], se[styles + all.Length + k]))];

        var none = Mean(lab, build, [], [], stackRuns, 500_000);
        LabEffect Against(string id, string[] with, (double Mean, double Var) from)
        {
            var w = Mean(lab, build, with, [], stackRuns, 500_000);
            return new LabEffect(id, w.Mean - from.Mean, SimMath.Sqrt(w.Var + from.Var));
        }
        LabEffect damage = Against("item/lab-damage", ["item/lab-damage"], none);
        // Stacks: the third copy against the first, as (3 copies - none) / 3.
        LabEffect[] stacks = [.. lab.ShopItems.Where(i => !i.Unique).Select(i =>
        {
            LabEffect three = Against(i.Id, [i.Id, i.Id, i.Id], none);
            return three with { Value = three.Value / 3, Error = three.Error / 3 };
        })];
        return new LabTrialResult(build.Id, runs, main[..items.Length], main[items.Length..], found, damage, stacks);
    }

    /// <summary>The average score of one exact build, and the variance of that average.</summary>
    public static (double Mean, double Var) Mean(ItemLab lab, LabBuild build, string[] items, string[] mutations, int runs, ulong firstSeed)
    {
        LabScore[] s = lab.RunAll([.. Enumerable.Range(0, runs).Select(i => new LabJob(build, items, mutations, firstSeed + (ulong)i))]);
        double mean = s.Average(x => x.Power);
        return (mean, s.Sum(x => (x.Power - mean) * (x.Power - mean)) / Math.Max(1, runs - 1) / runs);
    }

    /// <summary>A designed combo: every part alone, then all together.</summary>
    public static LabComboResult Combo(ItemLab lab, LabCombo c, int runs, ulong firstSeed = 700_000)
    {
        LabBuild build = lab.Setup.Builds.First(b => b.Id == c.Build) with { Knobs = c.Knobs };
        (double Mean, double Var) Of(IEnumerable<string> ids) => Mean(lab, build, [.. ids.SelectMany(x => x.Split('+')).Where(x => x.StartsWith("item/", StringComparison.Ordinal))], [.. ids.SelectMany(x => x.Split('+')).Where(x => x.StartsWith("mutation/", StringComparison.Ordinal))], runs, firstSeed);
        string[][] parts = [.. c.Parts.GroupBy(x => x).Select(g => g.ToArray())];
        var none = Of([]); var all = Of(c.Parts);
        var alone = parts.Select(p => (Id: p[0], Copies: p.Length, Score: Of(p))).ToArray();
        // All together against the sum of each alone.
        double extra = all.Mean - none.Mean - alone.Sum(a => a.Score.Mean - none.Mean);
        double error = SimMath.Sqrt(all.Var + alone.Sum(a => a.Score.Var) + (parts.Length - 1) * (parts.Length - 1) * none.Var);
        return new LabComboResult(c.Id, c.Build, [.. alone.Select(a => new LabPart(a.Id, a.Copies, a.Score.Mean - none.Mean))], all.Mean - none.Mean, extra, error);
    }

    /// <summary>Test pairs on their own: neither, each alone, both. Fresh seeds, no other extras. Each set is played once.</summary>
    public static LabPair[] Confirm(ItemLab lab, LabBuild build, IEnumerable<(string A, string B)> pairs, int runs, ulong firstSeed = 900_000)
    {
        var played = new Dictionary<string, (double Mean, double Var)>(StringComparer.Ordinal);
        (string[] I, string[] M) Split(params string[] ids) => ([.. ids.Where(x => x.StartsWith("item/", StringComparison.Ordinal))], [.. ids.Where(x => x.StartsWith("mutation/", StringComparison.Ordinal))]);
        (double Mean, double Var) Of(params string[] ids)
        {
            string key = string.Join("+", ids);
            if (played.TryGetValue(key, out var seen)) return seen;
            var (i, m) = Split(ids);
            return played[key] = Mean(lab, build, i, m, runs, firstSeed);
        }
        return [.. pairs.Select(p =>
        {
            var none = Of(); var onlyA = Of(p.A); var onlyB = Of(p.B); var both = Of(p.A, p.B);
            return new LabPair(p.A, p.B, both.Mean - onlyA.Mean - onlyB.Mean + none.Mean, SimMath.Sqrt(both.Var + onlyA.Var + onlyB.Var + none.Var));
        })];
    }
}

/// <summary>What a designed combo is worth, and how much of that is the combination.</summary>
public sealed record LabComboResult(string Id, string Build, LabPart[] Alone, double Together, double Extra, double Error);

/// <summary>Ridge regression on 0/1 columns, from its normal equations.</summary>
public sealed class Ridge(int columns)
{
    private readonly double[,] _xtx = new double[columns, columns];
    private readonly double[] _xty = new double[columns];
    private readonly List<(int[] Active, double Y)> _rows = [];

    public void Add(IReadOnlyList<int> active, double y)
    {
        int[] a = [.. active];
        foreach (int i in a) { _xty[i] += y; foreach (int j in a) _xtx[i, j] += 1; }
        _rows.Add((a, y));
    }

    /// <summary>Coefficients, standard errors and their covariance. <paramref name="prior"/>(column) = 1 / (prior sd)².</summary>
    public (double[] Beta, double[] Error, double[,] Covariance) Solve(Func<int, double> prior)
    {
        // The penalty is in units of the noise variance; two passes settle it.
        double noise = Variance(_rows.Select(r => r.Y));
        double[] beta = [];
        double[,] inverse = _xtx;
        for (int pass = 0; pass < 2; pass++)
        {
            var a = (double[,])_xtx.Clone();
            for (int i = 0; i < columns; i++) a[i, i] += Math.Max(1e-9, noise * prior(i));
            inverse = Invert(a);
            beta = new double[columns];
            for (int i = 0; i < columns; i++) for (int j = 0; j < columns; j++) beta[i] += inverse[i, j] * _xty[j];
            double[] b = beta;
            noise = _rows.Average(r => { double d = r.Y - r.Active.Sum(k => b[k]); return d * d; });
        }
        var error = new double[columns];
        for (int i = 0; i < columns; i++)
        {
            for (int j = 0; j < columns; j++) inverse[i, j] *= noise;
            error[i] = SimMath.Sqrt(inverse[i, i]);
        }
        return (beta, error, inverse);
    }

    private static double Variance(IEnumerable<double> ys) { double[] y = [.. ys]; double m = y.Average(); return y.Average(v => (v - m) * (v - m)); }

    /// <summary>Inverse of a symmetric positive matrix, by Cholesky.</summary>
    private static double[,] Invert(double[,] a)
    {
        int n = a.GetLength(0);
        var l = new double[n][];
        for (int i = 0; i < n; i++)
        {
            l[i] = new double[n];
            for (int j = 0; j <= i; j++)
            {
                double s = a[i, j];
                double[] li = l[i], lj = l[j];
                for (int k = 0; k < j; k++) s -= li[k] * lj[k];
                li[j] = i == j ? SimMath.Sqrt(Math.Max(s, 1e-12)) : s / lj[j];
            }
        }
        // Rows of L^-1, then (L^-1)' (L^-1).
        var m = new double[n][];
        for (int c = 0; c < n; c++) m[c] = new double[n];
        System.Threading.Tasks.Parallel.For(0, n, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 8 }, c =>
        {
            double[] x = m[c]; // column c of L^-1
            for (int i = c; i < n; i++)
            {
                double s = i == c ? 1 : 0;
                double[] li = l[i];
                for (int k = c; k < i; k++) s -= li[k] * x[k];
                x[i] = s / li[i];
            }
        });
        var inv = new double[n, n];
        System.Threading.Tasks.Parallel.For(0, n, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            for (int j = 0; j <= i; j++)
            {
                double s = 0;
                double[] mi = m[i], mj = m[j];
                for (int k = i; k < n; k++) s += mi[k] * mj[k];
                inv[i, j] = s;
            }
        });
        for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) inv[i, j] = inv[j, i];
        return inv;
    }
}
