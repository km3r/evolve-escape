using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>How the climb (<see cref="LastStand.Climb"/>) maps to plain strength: how many times as tough as the step's own the enemies can be.</summary>
/// <param name="Scale">Real strength for each unit of climb (both ln).</param>
/// <param name="HalfAt">The strength at which an average ordinary build wins half its runs.</param>
/// <param name="Spread">How much ordinary builds really differ (ln, one standard deviation), without the noise.</param>
public sealed record StandScale(double Scale, double ScaleError, double HalfAt, double Spread, double Noise, double Middle, (double Strength, double Won)[] Wins);

/// <summary>Share of builds over a bar; the bar is a multiple of what an ordinary build of the step handles.</summary>
public sealed record BrokenRate(string Who, double Factor, double Share, double Low, double High, int Builds);

/// <param name="Strength">Times what an ordinary build handles.</param>
/// <param name="OnPurpose">Share of runs that chase this build and end over the bar.</param>
/// <param name="ByAccident">Share of ordinary runs with this character that end up with its needed pieces anyway.</param>
/// <param name="Needs">The pieces it can't be over the bar without, with the copies it usually has.</param>
/// <param name="WithOne">Strength of ordinary builds of this character given only the best piece, and the best two: over the bar = a bug.</param>
public sealed record BrokenPlan(BuildPlan Plan, double Strength, double OnPurpose, double ByAccident, LabPart[] Needs, int Rare, double WithOne, double WithTwo);

public sealed record BrokenReport(string Step, double Bar, StandScale Scale, BrokenRate[] Rates, (string Character, double Share, double Strength, int Builds)[] ByCharacter, BrokenPlan[] Plans,
    int QueuePeak, long Dropped, int LoopBuilds);

/// <summary>
/// How easily do broken builds happen? (0.2 Issue 7.) Strength is measured next to the step's ordinary build, because whole
/// builds outgrow their step by far (an average one still wins half its runs at 6 to 9 times the toughness): "still wins
/// at 1.5 times as tough" would call every build broken.
/// </summary>
public sealed class BrokenBuilds(ContentSet content, string step, int jobs)
{
    /// <summary>Broken: handles enemies twice as tough as the ordinary build of its step does (docs/balance/2027-01-01-broken-builds.md).</summary>
    public const double Bar = 2.0;
    private const double UsualScaleError = 0.2;
    /// <summary>More effects than this waiting at once points to pieces that trigger each other without end.</summary>
    public const int LoopQueue = 400;

    private readonly BuildHunt _lab = new(content, new HuntOptions { Step = step, Jobs = jobs });
    private readonly string[] _characters = [.. content.CharacterList.Select(c => c.Id).Order(StringComparer.Ordinal)];

    private T[] All<T>(int count, Func<int, T> make)
    {
        var made = new T[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = jobs }, i => made[i] = make(i));
        return made;
    }

    private HeldBuild Ordinary(int i, float slips, ulong first) => _lab.Shop(BotPolicies.Get("sensible"), _characters[i % _characters.Length], null, first + (ulong)i, slips);

    // ---------------------------------------------------------------- scale

    public StandScale Calibrate(int builds)
    {
        double[] strengths = [2, 3, 4.5, 6.5, 9.5, 14, 20];
        const int climbs = 4;
        HeldBuild[] b = All(builds, i => Ordinary(i, BotProfile.HumanNormal.ShopSlips, 3_000));
        double[] climb = All(builds * climbs, k => _lab.Score(b[k / climbs], (ulong)(7_000 + k)).Power);
        bool[] won = All(builds * strengths.Length, k => _lab.Stand.Wins(b[k / strengths.Length], (ulong)(9_000 + k), strengths[k % strengths.Length]));
        double[] own = [.. Enumerable.Range(0, builds).Select(i => climb[(i * climbs)..((i + 1) * climbs)].Average())];
        double middle = own.Average(), all = own.Average(x => (x - middle) * (x - middle));
        double noise = Enumerable.Range(0, builds).Average(i => climb[(i * climbs)..((i + 1) * climbs)].Sum(x => (x - own[i]) * (x - own[i])) / (climbs - 1));
        double spread = Math.Max(1e-4, all - noise / climbs);
        // Won or not ~ the build's climb and the strength it faced. The climb's noise would flatten its slope, so it is shrunk first.
        (double Half, double Scale) Fit(Func<int, int> pick)
        {
            var rows = new List<(double[] X, double Y)>();
            for (int n = 0; n < builds; n++)
            {
                int i = pick(n);
                for (int j = 0; j < strengths.Length; j++) rows.Add(([1, (own[i] - middle) * spread / (spread + noise / climbs), SimMath.Log(strengths[j])], won[i * strengths.Length + j] ? 1 : 0));
            }
            double[] c = Logistic(rows);
            return (SimMath.Exp(-c[0] / c[2]), -c[1] / c[2]);
        }
        (double half, double scale) = Fit(n => n);
        double[] again = [.. Enumerable.Range(0, 60).Select(r => Fit(n => (int)(BotProfile.Draw(77, r, 0xB007, n) * builds)).Scale)];
        double mean = again.Average(), error = SimMath.Sqrt(again.Average(x => (x - mean) * (x - mean)));
        // Few builds, or builds that hardly differ, can't pin the scale down: then it leans on what the big steps measured.
        double trust = UsualScaleError * UsualScaleError / (UsualScaleError * UsualScaleError + error * error);
        (scale, error) = (trust * scale + (1 - trust) * LastStand.RealScale, SimMath.Sqrt(trust) * error);
        return new StandScale(scale, error, half, SimMath.Sqrt(spread) * scale, SimMath.Sqrt(noise), middle,
            [.. strengths.Select((s, j) => (s, Enumerable.Range(0, builds).Count(i => won[i * strengths.Length + j]) / (double)builds))]);
    }

    /// <summary>Logistic regression by Newton steps, with a whisper of ridge so a clean split can't run away.</summary>
    internal static double[] Logistic(IReadOnlyList<(double[] X, double Y)> rows)
    {
        int n = rows[0].X.Length;
        var c = new double[n];
        for (int step = 0; step < 25; step++)
        {
            var g = new double[n];
            var h = new double[n, n];
            for (int i = 0; i < n; i++) { g[i] = -1e-3 * c[i]; h[i, i] = 1e-3; }
            foreach ((double[] x, double y) in rows)
            {
                double z = 0;
                for (int i = 0; i < n; i++) z += c[i] * x[i];
                double p = 1 / (1 + SimMath.Exp(-Math.Clamp(z, -30, 30)));
                for (int i = 0; i < n; i++)
                {
                    g[i] += (y - p) * x[i];
                    for (int j = 0; j < n; j++) h[i, j] += p * (1 - p) * x[i] * x[j];
                }
            }
            // Gauss on the small system.
            for (int i = 0; i < n; i++)
                for (int r = i + 1; r < n; r++)
                {
                    double f = h[r, i] / h[i, i];
                    for (int k = i; k < n; k++) h[r, k] -= f * h[i, k];
                    g[r] -= f * g[i];
                }
            for (int i = n - 1; i >= 0; i--)
            {
                for (int k = i + 1; k < n; k++) g[i] -= h[i, k] * g[k];
                g[i] /= h[i, i];
            }
            for (int i = 0; i < n; i++) c[i] += Math.Clamp(g[i], -3, 3);
        }
        return c;
    }

    // ---------------------------------------------------------------- odds

    /// <summary>How often an ordinary run with this character ends with a build that fits <paramref name="has"/>, from runs without fights.</summary>
    public double Chance(string character, Func<HeldBuild, bool> has, int runs, float slips = 0f, string policy = "sensible", ulong first = 200_001) =>
        All(runs, i => has(_lab.Shop(BotPolicies.Get(policy), character, null, first + (ulong)i, slips))).Count(x => x) / (double)runs;

    // ---------------------------------------------------------------- the report

    /// <summary>Builds' strengths (ln, next to the ordinary build), each sure enough to say on which side of the lowest bar it is: one climb
    /// for all, six fresh ones for those that come near it (their first, lucky one is then dropped).</summary>
    private (double[] Strength, int Peak, long Dropped, int Loops) Strengths(IReadOnlyList<HeldBuild> builds, StandScale s, double near, ulong first)
    {
        ScoredBuild[] one = All(builds.Count, i => _lab.Score(builds[i], first + (ulong)i));
        double Real(double climb) => (climb - s.Middle) * s.Scale;
        double[] got = [.. one.Select(x => Real(x.Power))];
        int[] close = [.. Enumerable.Range(0, got.Length).Where(i => got[i] > near - s.Noise * s.Scale)];
        const int more = 6;
        ScoredBuild[] again = All(close.Length * more, k => _lab.Score(builds[close[k / more]], first + 1_000_000 + (ulong)k));
        for (int i = 0; i < close.Length; i++) got[close[i]] = again[(i * more)..((i + 1) * more)].Average(x => Real(x.Power));
        ScoredBuild[] all = [.. one, .. again];
        return (got, all.Max(x => x.QueuePeak), all.Sum(x => x.Dropped), one.Count(x => x.QueuePeak > LoopQueue || x.Dropped > 0));
    }

    public BrokenReport Report(HuntResult? hunt, int ordinary, int calibrate, int accident)
    {
        StandScale s = Calibrate(calibrate);
        double[] factors = [1.5, Bar, 3];
        var rates = new List<BrokenRate>();
        var by = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        int peak = 0, loops = 0;
        long dropped = 0;
        void Seen((double[], int Peak, long Dropped, int Loops) x) { peak = Math.Max(peak, x.Peak); dropped += x.Dropped; loops += x.Loops; }
        foreach ((string who, float slips, ulong first) in new[] { ("average", BotProfile.HumanNormal.ShopSlips, 300_001UL), ("good", BotProfile.Skilled.ShopSlips, 400_001UL) })
        {
            HeldBuild[] builds = All(ordinary, i => Ordinary(i, slips, first));
            var got = Strengths(builds, s, SimMath.Log(factors[0]), first);
            Seen(got);
            foreach (double f in factors)
            {
                int over = got.Strength.Count(x => x >= SimMath.Log(f));
                (double lo, double hi) = Runs.SweepResult.Margin(over, ordinary);
                rates.Add(new BrokenRate(who, f, over / (double)ordinary, lo, hi, ordinary));
            }
            for (int i = 0; i < ordinary; i++)
            {
                if (!by.TryGetValue(builds[i].Character, out var l)) by[builds[i].Character] = l = [];
                l.Add(got.Strength[i]);
            }
        }
        double bar = SimMath.Log(Bar);
        var plans = new List<BrokenPlan>();
        foreach (HuntFound f in hunt?.Found ?? [])
        {
            HeldBuild[] chased = [.. f.Builds.Select(b => b.Build)];
            var got = Strengths(chased, s, bar, 500_001);
            Seen(got);
            double strength = got.Strength.Average();
            // Needed: without it the build is under the bar, and the loss is more than noise could make it.
            LabPart[] needs = [.. f.Parts.Where(p => p.Worth * s.Scale > Math.Max(0.1, strength - bar) && p.Worth > 0.2).OrderByDescending(p => p.Worth)];
            bool Has(HeldBuild b) => needs.Length > 0 && needs.All(n => b.Count(n.Id) >= Math.Max(1, n.Copies / 2));
            double Given(int pieces)
            {
                LabPart[] add = [.. f.Parts.Where(p => !p.Id.StartsWith("stat/", StringComparison.Ordinal)).Take(pieces)];
                const int n = 24;
                double[] v = All(n, i => (_lab.Score(With(_lab.Shop(BotPolicies.Get("sensible"), f.Plan.Character, null, 600_001 + (ulong)i, 0.15f), add), 600_001 + (ulong)i).Power - s.Middle) * s.Scale);
                return SimMath.Exp(v.Average());
            }
            plans.Add(new BrokenPlan(f.Plan, SimMath.Exp(strength), got.Strength.Count(x => x >= bar) / (double)chased.Length, Chance(f.Plan.Character, Has, accident, BotProfile.HumanNormal.ShopSlips), needs,
                needs.Count(n => Rare(n.Id)), Given(1), Given(2)));
        }
        return new BrokenReport(step, Bar, s, [.. rates], [.. by.Select(k => (k.Key, k.Value.Count(x => x >= bar) / (double)k.Value.Count, SimMath.Exp(k.Value.Average()), k.Value.Count)).OrderByDescending(x => x.Item2).ThenByDescending(x => x.Item3)],
            [.. plans.OrderByDescending(p => p.Strength)], peak, dropped, loops);
    }

    private bool Rare(string id) => id.StartsWith("item/", StringComparison.Ordinal) ? content.Item(id).Rarity >= 3 : content.HasWeapon(id) && content.RecipeByResult(id) != null;

    private HeldBuild With(HeldBuild b, LabPart[] add)
    {
        foreach (LabPart p in add)
        {
            int missing = Math.Max(0, p.Copies - b.Count(p.Id));
            if (missing == 0) continue;
            if (p.Id.StartsWith("item/", StringComparison.Ordinal)) b = b with { Items = [.. b.Items, .. Enumerable.Repeat(p.Id, missing)] };
            else if (p.Id.StartsWith("mutation/", StringComparison.Ordinal)) b = b with { Mutations = [.. b.Mutations, .. Enumerable.Repeat(p.Id, missing)] };
            else if (b.Weapons.Length > 0) b = b with { Weapons = [.. b.Weapons[..^1], $"{p.Id}@{(content.RecipeByResult(p.Id) != null ? '1' : b.Weapons[^1][^1])}"] };
        }
        return b;
    }
}
