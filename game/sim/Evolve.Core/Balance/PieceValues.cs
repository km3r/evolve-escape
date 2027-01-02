using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>What one piece adds to the builds it is meant for (0.05 = enemies about 5% tougher handled), at one point of a run.</summary>
/// <param name="Error">One standard error.</param>
/// <param name="Fits">Share of ordinary builds it is meant for.</param>
public sealed record PieceValue(string Id, double Value, double Error, int Builds, double Fits);

/// <summary>How much two pieces together beat the sum of each alone.</summary>
public sealed record PairValue(string A, string B, double Together, double Extra, double Error, int Builds);

/// <param name="Damage">What 20% more damage is worth here: turns a weapon card's damage into the same scale.</param>
public sealed record StageValues(string Step, string Stage, int Slot, PieceValue[] Pieces, PairValue[] Pairs, double Damage)
{
    private Dictionary<string, PieceValue>? _by;
    public PieceValue? Of(string id) => (_by ??= Pieces.ToDictionary(p => p.Id, StringComparer.Ordinal)).GetValueOrDefault(id);

    /// <summary>A measured value pulled toward <paramref name="usual"/>, what pieces are worth on average, by how unsure it is.</summary>
    public double Believed(string id)
    {
        if (Of(id) is not PieceValue p) return 0;
        (double mean, double spread) = Usual();
        double trust = spread / (spread + p.Error * p.Error);
        return trust * p.Value + (1 - trust) * mean;
    }

    private (double Mean, double Spread)? _usual;
    /// <summary>The average value, and the real spread between pieces once the noise is taken out.</summary>
    public (double Mean, double Spread) Usual()
    {
        if (_usual is { } u) return u;
        PieceValue[] some = [.. Pieces.Where(p => p.Builds >= 8 && !p.Id.StartsWith("weapon/", StringComparison.Ordinal))];
        if (some.Length < 3) return (_usual = (0, 1e-4)).Value;
        double mean = some.Average(p => p.Value), all = some.Average(p => (p.Value - mean) * (p.Value - mean)), noise = some.Average(p => p.Error * p.Error);
        return (_usual = (mean, Math.Max(1e-4, all - noise))).Value;
    }
}

/// <summary>
/// Values pieces where runs are played: takes ordinary builds as they are at one point of a run (<see cref="FastRun"/>), adds
/// the piece, and lets both climb through the waves that follow (<see cref="LastStand"/>), against the same build's average. Only builds the
/// piece is meant for count: its bonuses reach their weapons, a weapon shares a family or an element with the others.
/// </summary>
public sealed class PieceLab
{
    /// <summary>Every piece is compared with the same few builds as they are, so those scores must be sure: an unlucky one would
    /// make every piece look good and every pair look bad.</summary>
    private const int BaseSeeds = 6;

    private sealed record Held(HeldBuild Build, ulong Seed, double Power, HashSet<string> Fits);

    private readonly ContentSet _content;
    private readonly string _step, _stage;
    private readonly int _slot, _jobs, _copies;
    private readonly LastStand _stand;
    private readonly Held[] _pool;
    private readonly string[] _pieces;

    /// <param name="slot">Builds as they are when this wave (0-based) starts.</param>
    /// <param name="only">Measure just these pieces; null = everything the step has.</param>
    /// <param name="copies">How many copies of a stacking item are added at once; the value is per copy.</param>
    public PieceLab(ContentSet content, string step, string stage, int slot, double start, RunIncome income, int builds, int copies, int jobs, Func<string, bool>? only = null)
    {
        (_content, _step, _stage, _slot, _jobs, _copies) = (content, step, stage, slot, jobs, copies);
        _stand = new LastStand(content, step, BotProfile.Skilled, slot, start);
        string[]? open = UnlockRules.EverythingOn(content, step);
        HashSet<string>? has = open?.ToHashSet(StringComparer.Ordinal);
        bool Open(string id) => has == null || has.Contains(id);
        bool late = slot >= 7;
        _pieces = [.. content.ItemList.Where(i => i.Price > 0 && Open(i.Id)).Select(i => i.Id).Order(StringComparer.Ordinal),
            .. content.MutationList.Where(m => Open(m.Id)).Select(m => m.Id).Order(StringComparer.Ordinal),
            .. content.WeaponList.Where(w => Open(w.Id) && !w.Part && (StartRules.IsBase(w) || late && content.RecipeByResult(w.Id) != null)).Select(w => w.Id).Order(StringComparer.Ordinal)];
        if (only != null) _pieces = [.. _pieces.Where(only)];
        string[] who = [.. content.CharacterList.Select(c => c.Id).Where(Open).Order(StringComparer.Ordinal)];
        var run = new BotRunOptions { Players = 1, Run = content.Difficulty(step)!.Run, Difficulty = step, Available = open, Profile = BotProfile.HumanNormal, BudgetMsPerTick = 1e9 };
        IBotPolicy sensible = BotPolicies.Get("sensible");
        _pool = All(builds, i =>
        {
            ulong seed = 60_001 + (ulong)i;
            World w = FastRun.Play(content, run with { Character = who[i % who.Length] }, seed, [sensible, sensible, sensible, sensible], income, until: slot);
            HeldBuild b = HeldBuild.Of(w, 0);
            return new Held(b, seed, Enumerable.Range(1, BaseSeeds).Average(k => _stand.Climb(b, seed + (ulong)k * 1_000_000).Power), [.. _pieces.Where(id => MeantFor(w, b, id))]);
        });
    }

    private T[] All<T>(int count, Func<int, T> make)
    {
        var made = new T[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = _jobs }, i => made[i] = make(i));
        return made;
    }

    private bool MeantFor(World w, HeldBuild b, string id)
    {
        if (_content.HasWeapon(id))
        {
            if (w.WhyCannotHold(0, id) != null) return false;
            string[] mine = Kind(id);
            return Others(b).Any(x => Kind(x).Intersect(mine).Any());
        }
        if (id.StartsWith("item/", StringComparison.Ordinal))
        {
            ItemDef d = _content.Item(id);
            if (d.Unique && b.Count(id) > 0) return false;
            return !w.Fits(0, d.Modifiers, d.Effects, null).Exists(x => x.Kind == PairingKind.FitsNone || x.Kind == PairingKind.Fits && x.Of > 0 && x.Count * 2 < x.Of);
        }
        MutationDef m = _content.Mutation(id);
        return (m.Exclusive == null || m.Exclusive == b.Character) && (m.Kind == MutationKind.Serum || b.Count(id) == 0) && w.Fits(0, m);
    }

    private string[] Kind(string weapon) => [.. _content.Weapon(weapon).Tags.Where(t => t.StartsWith("family:", StringComparison.Ordinal) || t.StartsWith("element:", StringComparison.Ordinal))];

    /// <summary>The weapon a new one takes the place of (the weakest tier; never a fusion unless it is all there is).</summary>
    private int Weakest(HeldBuild b) => Enumerable.Range(0, b.Weapons.Length).OrderBy(i => (_content.RecipeByResult(b.Weapons[i].Split('@')[0]) != null ? 10 : 0) + b.Weapons[i][^1] - '0').ThenByDescending(i => i).First();
    private IEnumerable<string> Others(HeldBuild b) { int out_ = b.Weapons.Length > 1 ? Weakest(b) : -1; return b.Weapons.Where((_, i) => i != out_).Select(x => x.Split('@')[0]); }

    private HeldBuild With(HeldBuild b, string id, out int added)
    {
        added = 1;
        if (_content.HasWeapon(id))
        {
            int at = Weakest(b);
            bool fused = _content.RecipeByResult(id) != null;
            return b with { Weapons = [.. b.Weapons.Select((x, i) => i == at ? $"{id}@{(fused ? '1' : x[^1])}" : x)] };
        }
        if (id.StartsWith("item/", StringComparison.Ordinal))
        {
            added = _content.Item(id).Unique ? 1 : _copies;
            return b with { Items = [.. b.Items, .. Enumerable.Repeat(id, added)] };
        }
        return b with { Mutations = [.. b.Mutations, id] }; // an implant takes the old one's place by itself
    }

    public StageValues Measure(int perPiece, IReadOnlyList<(string A, string B)>? pairs = null, int perPair = 0)
    {
        pairs ??= [];
        (string Key, string[] Add, int Build)[] Jobs(IEnumerable<(string Key, string[] Add, Func<Held, bool> Ok)> what, int per) =>
            [.. what.SelectMany(w => Enumerable.Range(0, _pool.Length).Where(i => w.Ok(_pool[i])).Take(per).Select(i => (w.Key, w.Add, i)))];
        var jobs = Jobs(_pieces.Select(id => (id, new[] { id }, (Func<Held, bool>)(h => h.Fits.Contains(id)))), perPiece).Concat(
            Jobs([("damage", [], (Func<Held, bool>)(_ => true))], perPiece * 2)).Concat(
            Jobs(pairs.SelectMany(p => new (string, string[], Func<Held, bool>)[]
            {
                ($"{p.A}+{p.B}", [p.A, p.B], h => h.Fits.Contains(p.A) && h.Fits.Contains(p.B)),
                ($"{p.A}+{p.B}|a", [p.A], h => h.Fits.Contains(p.A) && h.Fits.Contains(p.B)),
                ($"{p.A}+{p.B}|b", [p.B], h => h.Fits.Contains(p.A) && h.Fits.Contains(p.B)),
            }), perPair)).ToArray();
        double[] gain = All(jobs.Length, k =>
        {
            Held h = _pool[jobs[k].Build];
            HeldBuild b = h.Build;
            int added = 1;
            foreach (string id in jobs[k].Add) b = With(b, id, out added);
            if (jobs[k].Key == "damage") b = b with { Stats = [.. b.Stats, new ModifierDef { Stat = _content.Stats.ByRole(StatRole.Damage)!.Id, Op = ModifierOp.Increased, Value = 0.2f }] };
            return (_stand.Climb(b, h.Seed).Power - h.Power) / (jobs[k].Add.Length == 1 && !jobs[k].Key.Contains('+') ? added : 1);
        });
        var by = jobs.Zip(gain).GroupBy(x => x.First.Key).ToDictionary(g => g.Key, g => g.Select(x => x.Second).ToArray(), StringComparer.Ordinal);
        (double Mean, double Error) Of(double[] v) { double m = v.Average(); return (m, v.Length < 2 ? 1 : SimMath.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Length - 1) / v.Length)); }
        PieceValue[] pieces = [.. _pieces.Select(id =>
        {
            double[] v = by.GetValueOrDefault(id, []);
            (double m, double e) = v.Length > 0 ? Of(v) : (0, 1);
            return new PieceValue(id, m, e, v.Length, _pool.Count(h => h.Fits.Contains(id)) / (double)_pool.Length);
        })];
        PairValue[] both = [.. pairs.Where(p => by.ContainsKey($"{p.A}+{p.B}")).Select(p =>
        {
            string k = $"{p.A}+{p.B}";
            (double m, double e) = Of([.. by[k].Select((x, i) => x - by[k + "|a"][i] - by[k + "|b"][i])]);
            return new PairValue(p.A, p.B, by[k].Average(), m, e, by[k].Length);
        })];
        return new StageValues(_step, _stage, _slot, pieces, both, by["damage"].Average());
    }
}
