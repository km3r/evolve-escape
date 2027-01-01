using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

public enum SweepVerdict { Undecided, Above, Below }

/// <summary>
/// When a sweep cell may stop early: its win rate is clearly above or below a target. Looking again and again at growing
/// numbers finds "clear" differences by luck, so each look uses a stricter bar, chosen so that over <em>all</em> looks together
/// a cell exactly on the target is called above or below at most <see cref="FalseAlarm"/> of the time. That chance is worked
/// out exactly (every possible row of wins and losses, weighed), not simulated.
/// A stopped cell's win rate leans away from the target (it stopped because it looked extreme): fine for "above or below",
/// not for reporting the number itself.
/// </summary>
public sealed class StopRule
{
    public double Target { get; }
    public int MaxRuns { get; }
    public int FirstLook { get; }
    public int Every { get; }
    public double FalseAlarm { get; }
    /// <summary>The bar of one look: how unlikely (one-sided) a result must be when the target is the truth.</summary>
    public double PerLook { get; }

    private readonly Dictionary<int, (int Low, int High)> _bounds = [];

    public StopRule(double target, int maxRuns, int firstLook = 20, int every = 10, double falseAlarm = 0.05)
    {
        if (target is <= 0 or >= 1) throw new ArgumentException($"a stop target is a win rate between 0 and 1, not {target}");
        if (firstLook < 1 || every < 1) throw new ArgumentException("looks start at 1 run or later, at least 1 run apart");
        (Target, MaxRuns, FirstLook, Every, FalseAlarm) = (target, maxRuns, firstLook, every, falseAlarm);
        double low = 0, high = falseAlarm;
        for (int i = 0; i < 40; i++)
        {
            double mid = (low + high) / 2;
            SetBounds(mid);
            if (Chance(target) <= falseAlarm) low = mid;
            else high = mid;
        }
        PerLook = low;
        SetBounds(low);
    }

    /// <summary>The number of runs at the look after <paramref name="runs"/> (the last one is the maximum itself).</summary>
    public int NextLook(int runs) => Math.Min(MaxRuns, runs < FirstLook ? FirstLook : FirstLook + ((runs - FirstLook) / Every + 1) * Every);

    /// <summary>What <paramref name="wins"/> out of <paramref name="runs"/> says. Only looks count: call it at <see cref="NextLook"/> numbers.</summary>
    public SweepVerdict Look(int wins, int runs) => !_bounds.TryGetValue(runs, out var b) ? SweepVerdict.Undecided
        : wins >= b.High ? SweepVerdict.Above : wins <= b.Low ? SweepVerdict.Below : SweepVerdict.Undecided;

    /// <summary>The chance that a cell with this true win rate is ever called above or below.</summary>
    public double Chance(double winRate)
    {
        var p = new double[MaxRuns + 1]; // p[w] = chance of being here with w wins, not stopped yet
        p[0] = 1;
        double stopped = 0;
        for (int n = 1; n <= MaxRuns; n++)
        {
            for (int w = n; w >= 0; w--) p[w] = p[w] * (1 - winRate) + (w > 0 ? p[w - 1] * winRate : 0);
            if (!_bounds.ContainsKey(n)) continue;
            for (int w = 0; w <= n; w++)
                if (Look(w, n) != SweepVerdict.Undecided) { stopped += p[w]; p[w] = 0; }
        }
        return stopped;
    }

    private void SetBounds(double perLook)
    {
        _bounds.Clear();
        for (int n = NextLook(0); ; n = NextLook(n))
        {
            double[] chance = Binomial(n, Target);
            int low = -1, high = n + 1;
            for (double sum = 0; low + 1 <= n && (sum += chance[low + 1]) <= perLook;) low++;
            for (double sum = 0; high - 1 >= 0 && (sum += chance[high - 1]) <= perLook;) high--;
            _bounds[n] = (low, high);
            if (n >= MaxRuns) return;
        }
    }

    private static double[] Binomial(int n, double p)
    {
        var at = new double[n + 1];
        double log = n * SimMath.Log(1 - p);
        for (int k = 0; k <= n; k++)
        {
            at[k] = SimMath.Exp(log);
            if (k < n) log += SimMath.Log((n - k) / (double)(k + 1)) + SimMath.Log(p / (1 - p));
        }
        return at;
    }
}
