using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;

namespace Evolve.Core.Balance;

public sealed record HuntOptions
{
    public required string Step { get; init; }
    public ulong Seed { get; init; } = 1;
    public int Jobs { get; init; } = 8;
    /// <summary>Random plans to start from, plans kept, rounds, and seeds a plan is tried on each round.</summary>
    public int First { get; init; } = 40;
    public int Keep { get; init; } = 12;
    public int Rounds { get; init; } = 7;
    public int Seeds { get; init; } = 2;
    /// <summary>Ordinary builds for the yardstick, and fresh seeds for each build that is reported.</summary>
    public int Ordinary { get; init; } = 52;
    public int FinalSeeds { get; init; } = 8;
    public int Top { get; init; } = 10;
    /// <summary>Pieces tested for each reported build, and how many of its builds each is taken out of.</summary>
    public int PartsTested { get; init; } = 8;
    public int PartSeeds { get; init; } = 4;

    public static HuntOptions Long(string step) => new() { Step = step, First = 200, Keep = 40, Rounds = 25, Seeds = 4, Ordinary = 390, FinalSeeds = 40, PartsTested = 16, PartSeeds = 16 };
}

/// <summary>An ordinary build or a plan's build, and how tough the enemies it handled were (ln).</summary>
public sealed record ScoredBuild(HeldBuild Build, ulong Seed, double Power, int QueuePeak, long Dropped);

/// <summary>One plan and what comes of it over fresh seeds.</summary>
/// <param name="Broken">Share of those runs whose build is over the bar.</param>
/// <param name="Parts">What each piece is worth: the power lost when all its copies are taken out of the finished builds.</param>
public sealed record HuntFound(BuildPlan Plan, double Power, double Error, double Broken, LabPart[] Parts, ScoredBuild[] Builds);

/// <param name="Typical">Median power of ordinary builds (an average player's shopping, every character).</param>
/// <param name="Bar">Broken: handles enemies 1.5 times as tough as the ordinary build does.</param>
public sealed record HuntResult(string Step, double Typical, double GoodTenth, double Bar, double OrdinaryBroken, int Tried, HuntFound[] Found, ScoredBuild[] OrdinaryBuilds);

/// <summary>
/// Looks for the strongest complete builds of a ladder step (0.2 Issue 6). It doesn't put builds together itself: it searches
/// for the best <em>plan</em> (who to play, what to look for), and the real shop and level-ups decide what each plan gets on
/// each seed (<see cref="FastRun"/>). So locks, slots, unique limits, prices and the step's closed tools always hold, and a
/// plan that needs luck scores as its average run does. Starts from short random plans and changes them piece by piece.
/// New pieces are drawn with a lean toward those that strong builds held. Same options, same result, whatever the jobs.
/// </summary>
public sealed class BuildHunt
{
    /// <summary>Broken = enemies this many times as tough as an ordinary build handles (roadmap §4).</summary>
    public const double BrokenFactor = 1.5;

    private readonly ContentSet _content;
    private readonly HuntOptions _o;
    private readonly BotRunOptions _run;
    private readonly LastStand _stand;
    private readonly RunIncome _income;
    private readonly string[] _characters, _weapons, _items, _mutations, _stats;
    private int _tried;
    private long _draws;

    public BuildHunt(ContentSet content, HuntOptions o)
    {
        (_content, _o) = (content, o);
        DifficultyDef step = content.Difficulty(o.Step) ?? throw new ArgumentException($"unknown step '{o.Step}'");
        string[]? open = UnlockRules.EverythingOn(content, o.Step);
        HashSet<string>? has = open?.ToHashSet(StringComparer.Ordinal);
        bool Open(string id) => has == null || has.Contains(id);
        _run = new BotRunOptions { Players = 1, Run = step.Run, Difficulty = o.Step, Available = open, Profile = BotProfile.Skilled with { ShopSlips = 0f }, BudgetMsPerTick = 1e9 };
        _characters = [.. content.CharacterList.Select(c => c.Id).Where(Open).Order(StringComparer.Ordinal)];
        _weapons = [.. content.WeaponList.Where(w => StartRules.IsBase(w) && Open(w.Id)).Select(w => w.Id).Order(StringComparer.Ordinal)];
        _items = [.. content.ItemList.Where(i => i.Price > 0 && Open(i.Id)).Select(i => i.Id).Order(StringComparer.Ordinal)];
        _mutations = [.. content.MutationList.Where(m => Open(m.Id)).Select(m => m.Id).Order(StringComparer.Ordinal)];
        _stats = [.. content.StatPicks.Cards.Select(c => c.Stat).Order(StringComparer.Ordinal)];
        _stand = new LastStand(content, o.Step, BotProfile.Skilled);
        _income = RunIncome.Measure(content, _run with { Seeds = 12, FirstSeed = 40_001, Jobs = o.Jobs, Policies = ["sensible"], Character = null });
    }

    public RunIncome Income => _income;
    public LastStand Stand => _stand;

    // ---------------------------------------------------------------- builds

    /// <summary>The build a shopper ends up with on a seed, unscored.</summary>
    public HeldBuild Shop(IBotPolicy policy, string character, string? start, ulong seed, float slips = 0f, Dictionary<string, int>? log = null)
    {
        BotRunOptions o = _run with { Character = character, Weapons = start == null ? null : [start], Profile = _run.Profile with { ShopSlips = slips } };
        return HeldBuild.Of(FastRun.Play(_content, o, seed, [policy, policy, policy, policy], _income, log), 0);
    }

    public ScoredBuild Score(HeldBuild b, ulong seed)
    {
        StandScore s = _stand.Climb(b, seed);
        return new ScoredBuild(b, seed, s.Power, s.QueuePeak, s.Dropped);
    }

    private T[] All<T>(int count, Func<int, T> make)
    {
        var made = new T[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = _o.Jobs }, i => made[i] = make(i));
        return made;
    }

    /// <summary>What players without a plan hold at the end: every character in turn, sensible shopping with slips.</summary>
    public ScoredBuild[] Ordinary(int count, float slips, ulong first) => All(count, i =>
        Score(Shop(BotPolicies.Get("sensible"), _characters[i % _characters.Length], null, first + (ulong)i, slips), first + (ulong)i));

    /// <summary>A plan's builds on <paramref name="seeds"/> seeds from <paramref name="first"/>.</summary>
    public ScoredBuild[] Play(BuildPlan plan, int seeds, ulong first) => Play([plan], seeds, first)[0];

    private ScoredBuild[][] Play(IReadOnlyList<BuildPlan> plans, int seeds, ulong first)
    {
        _tried += plans.Count * seeds;
        ScoredBuild[] all = All(plans.Count * seeds, i =>
        {
            BuildPlan plan = plans[i / seeds];
            ulong seed = first + (ulong)(i % seeds);
            return Score(Shop(new PlanPolicy(plan), plan.Character, plan.Start, seed), seed);
        });
        return [.. plans.Select((_, k) => all[(k * seeds)..((k + 1) * seeds)])];
    }

    // ---------------------------------------------------------------- plans

    private float Draw() => BotProfile.Draw(_o.Seed, 0, 0xB01D, _draws++);
    private T Pick<T>(IReadOnlyList<T> from) => from[Math.Min(from.Count - 1, (int)(Draw() * from.Count))];

    // What the builds tried so far say about each piece: plans only name a few, but every build holds dozens by chance.
    private readonly Dictionary<string, (double Sum, int N)> _with = new(StringComparer.Ordinal);
    private double _sum;
    private int _n;

    private void Learn(IEnumerable<ScoredBuild> builds)
    {
        foreach (ScoredBuild b in builds)
        {
            _sum += b.Power;
            _n++;
            foreach (string id in b.Build.Weapons.Select(x => x.Split('@')[0]).Concat(b.Build.Items).Concat(b.Build.Mutations).Concat(b.Build.Stats.Select(x => x.Stat)).Distinct())
                _with[id] = _with.GetValueOrDefault(id) is var (sum, n) ? (sum + b.Power, n + 1) : default;
        }
    }

    /// <summary>How much likelier a piece is to be tried: builds that held it did better than those without (few cases count for less).</summary>
    private double Promise(string id)
    {
        if (!_with.TryGetValue(id, out var w) || w.N >= _n) return 1;
        double lead = w.Sum / w.N - (_sum - w.Sum) / (_n - w.N), sure = Math.Min(w.N, _n - w.N) / (Math.Min(w.N, _n - w.N) + 8.0);
        return SimMath.Exp(Math.Clamp(5 * lead * sure, -2, 3));
    }

    private string PickPromising(IReadOnlyList<string> from)
    {
        double[] weight = [.. from.Select(Promise)];
        double left = Draw() * weight.Sum();
        for (int i = 0; i < from.Count; i++) if ((left -= weight[i]) < 0) return from[i];
        return from[^1];
    }

    private string[] Holdable(string character)
    {
        CharacterDef c = _content.CharacterList.First(x => x.Id == character);
        return [.. _weapons.Where(w => StartRules.CanHold(c, _content.Weapon(w)))];
    }

    private string[] Growable(string character) => [.. _mutations.Where(m => _content.Mutation(m).Exclusive is not string only || only == character)];

    private string Start(string character) => Pick(StartRules.Options(_content, _content.CharacterList.First(x => x.Id == character)).Where(_weapons.Contains).DefaultIfEmpty(_weapons[0]).ToArray());

    private BuildPlan Random()
    {
        string c = Pick(_characters);
        string[] Some(string[] from, int n) => from.Length == 0 ? [] : [.. Enumerable.Range(0, n).Select(_ => PickPromising(from)).Distinct()];
        return new BuildPlan(c, Start(c), Some(Holdable(c), (int)(Draw() * 3)), Some(_items, 1 + (int)(Draw() * 4)), Some(Growable(c), (int)(Draw() * 4)), Some(_stats, 1 + (int)(Draw() * 2)), (int)(Draw() * Draw() * 6));
    }

    /// <summary>A copy with one or two pieces changed: added, dropped, swapped, or taken from another good plan.</summary>
    private BuildPlan Change(BuildPlan p, BuildPlan other)
    {
        for (int n = Draw() < 0.4f ? 2 : 1; n > 0; n--)
        {
            float what = Draw();
            if (what < 0.42f) p = p with { Items = Edit(p.Items, _items, other.Items, 10) };
            else if (what < 0.60f) p = p with { Weapons = Edit(p.Weapons, Holdable(p.Character), other.Weapons, 4) };
            else if (what < 0.76f && _mutations.Length > 0) p = p with { Mutations = Edit(p.Mutations, Growable(p.Character), other.Mutations, 7) };
            else if (what < 0.86f) p = p with { Stats = Edit(p.Stats, _stats, other.Stats, 4) };
            else if (what < 0.92f) p = p with { Rerolls = Math.Clamp(p.Rerolls + (Draw() < 0.5f ? 1 : -1) * (1 + (int)(Draw() * 2)), 0, 8) };
            else if (what < 0.95f) p = p with { Start = Start(p.Character) };
            else
            {
                string c = Draw() < 0.5f ? other.Character : Pick(_characters);
                p = p with { Character = c, Start = Start(c), Weapons = [.. p.Weapons.Intersect(Holdable(c))], Mutations = [.. p.Mutations.Intersect(Growable(c))] };
            }
        }
        return p;
    }

    private string[] Edit(string[] mine, string[] all, string[] theirs, int most)
    {
        var list = mine.ToList();
        float how = Draw();
        bool drop = list.Count > 0 && (how < 0.25f || list.Count >= most), swap = list.Count > 0 && how is >= 0.25f and < 0.55f;
        if (drop || swap) list.RemoveAt((int)(Draw() * list.Count));
        if (!drop || swap)
        {
            string[] from = theirs.Length > 0 && Draw() < 0.4f ? [.. theirs.Where(all.Contains)] : all;
            if (from.Length == 0) from = all;
            string one = PickPromising(from);
            if (!list.Contains(one)) list.Insert((int)(Draw() * (list.Count + 1)), one);
        }
        return [.. list];
    }

    // ---------------------------------------------------------------- the search

    public HuntResult Run()
    {
        ScoredBuild[] ordinary = Ordinary(_o.Ordinary, BotProfile.HumanNormal.ShopSlips, 50_001);
        double[] sorted = [.. ordinary.Select(x => x.Power).Order()];
        Learn(ordinary);
        double typical = Median(sorted), good = sorted[(int)(sorted.Length * 0.9)], bar = typical + SimMath.Log(BrokenFactor);

        // Each plan keeps every score it ever got, so a lucky round doesn't keep it on top; few tries count for less.
        var known = new Dictionary<string, (BuildPlan Plan, List<double> Got)>(StringComparer.Ordinal);
        void Try(List<BuildPlan> plans, ulong first)
        {
            plans = [.. plans.DistinctBy(p => p.Key)];
            ScoredBuild[][] got = Play(plans, _o.Seeds, first);
            for (int i = 0; i < plans.Count; i++)
            {
                if (!known.TryGetValue(plans[i].Key, out var k)) known[plans[i].Key] = k = (plans[i], []);
                k.Got.AddRange(got[i].Select(x => x.Power));
                Learn(got[i]);
            }
        }
        double Worth((BuildPlan Plan, List<double> Got) x) => (x.Got.Sum() + 4 * typical) / (x.Got.Count + 4);
        List<BuildPlan> Best(int n) => [.. known.Values.OrderByDescending(Worth).ThenBy(x => x.Plan.Key, StringComparer.Ordinal).Take(n).Select(x => x.Plan)];

        Try([.. Enumerable.Range(0, _o.First).Select(_ => Random())], 100_000);
        for (int round = 0; round < _o.Rounds; round++)
        {
            List<BuildPlan> pool = Best(_o.Keep);
            List<BuildPlan> next = [.. Enumerable.Range(0, _o.Keep).Select(_ => Change(pool[(int)(Draw() * Draw() * pool.Count)], Pick(pool)))]; // the better, the likelier
            Try([.. pool.Take(_o.Keep / 2), .. next], 101_000 + (ulong)(round * _o.Seeds));
        }

        // The strongest that differ: at most two with one character, and those with less than half their pieces in common.
        var top = new List<BuildPlan>();
        foreach (BuildPlan p in Best(known.Count))
        {
            if (top.Count >= _o.Top) break;
            if (top.Count(q => q.Character == p.Character) < 2 && top.All(q => q.Character != p.Character || q.Pieces.Intersect(p.Pieces).Count() < 0.5 * q.Pieces.Union(p.Pieces).Count())) top.Add(p);
        }
        ScoredBuild[][] final = Play(top, _o.FinalSeeds, 900_000);
        HuntFound[] found = [.. top.Select((p, k) =>
        {
            double[] v = [.. final[k].Select(x => x.Power)];
            double mean = v.Average(), error = SimMath.Sqrt(v.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, v.Length - 1) / v.Length);
            return new HuntFound(p, mean, error, v.Count(x => x >= bar) / (double)v.Length, Parts(p, final[k][..Math.Min(_o.PartSeeds, _o.FinalSeeds)], _o.PartsTested), final[k]);
        }).OrderByDescending(f => f.Power)];
        return new HuntResult(_o.Step, typical, good, bar, ordinary.Count(x => x.Power >= bar) / (double)ordinary.Length, _tried, found, ordinary);
    }

    /// <summary>What makes these builds work: take one piece (all its copies) out of every build that has it, same seeds.
    /// Tests the plan's own pieces first, then those that did best over the whole search.</summary>
    public LabPart[] Parts(BuildPlan plan, ScoredBuild[] builds, int most)
    {
        string[] pieces = [.. builds.SelectMany(b => b.Build.Weapons.Select(x => x.Split('@')[0]).Concat(b.Build.Items).Concat(b.Build.Mutations).Concat(b.Build.Stats.Select(s => s.Stat)).Distinct())
            .GroupBy(x => x).Where(g => g.Count() >= builds.Length * 0.4).OrderByDescending(g => plan.Pieces.Contains(g.Key)).ThenByDescending(g => Promise(g.Key)).ThenBy(g => g.Key, StringComparer.Ordinal).Take(most).Select(g => g.Key)];
        (string Piece, int Build)[] jobs = [.. pieces.SelectMany(p => Enumerable.Range(0, builds.Length).Where(i => builds[i].Build.Count(p) > 0 && builds[i].Build.Without(p).Weapons.Length > 0).Select(i => (p, i)))];
        double[] lost = All(jobs.Length, j => builds[jobs[j].Build].Power - Score(builds[jobs[j].Build].Build.Without(jobs[j].Piece), builds[jobs[j].Build].Seed).Power);
        return [.. jobs.Zip(lost).GroupBy(x => x.First.Piece).Select(g => new LabPart(g.Key, (int)Math.Round(g.Average(x => builds[x.First.Build].Build.Count(g.Key))), g.Average(x => x.Second)))
            .OrderByDescending(x => x.Worth).Take(most)];
    }

    public static double Median(double[] sorted) => sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2;
}
