using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Profile;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>One shop as a player found it.</summary>
/// <param name="Good">Affordable cards worth at least 60% of the best one for the price (and worth a click at all): 2 or more is a real choice.</param>
public sealed record ShopLook(int Wave, int Good, bool Money, string Best);

/// <summary>How one run was played, for telling builds apart.</summary>
/// <param name="Distance">Average distance to the nearest enemy while fighting.</param>
/// <param name="ByHand">Share of the damage aimed by hand.</param>
/// <param name="Sources">Share of damage by weapon.</param>
public sealed record PlayRow(ulong Seed, string Character, bool Won, string MainWeapon, double Distance, double ByHand, Dictionary<string, double> Sources);

/// <summary>Two pieces that do the same job for the same builds and are worth about the same.</summary>
public sealed record TwinPieces(string A, string B, double SameJob, double ValueA, double ValueB);

/// <param name="Choice">Share of shops with at least two good cards, all waves.</param>
/// <param name="ChoiceByWave">The same after each wave.</param>
/// <param name="WorthWanting">How many items are worth wanting: the effective number, by value for the price. One dominant item pulls it toward 1.</param>
/// <param name="MainWeapons">How many different main weapons win: the effective number over the winning runs.</param>
/// <param name="PairGain">How much a pair adds on top of its parts, averaged over the pairs tested, as a share of the parts.</param>
/// <param name="PlayDiffers">How differently two winning builds play, 0 (the same) to 1: distance, aiming by hand, and damage sources, averaged.</param>
public sealed record InterestResult(string Step, double Choice, double[] ChoiceByWave, double WorthWanting, int Items, double MainWeapons, int Winners, int Runs,
    double PairGain, double PlayDiffers, double DistanceDiffers, double AimDiffers, double SourcesDiffer, TwinPieces[] Twins)
{
    /// <summary>One number to compare two versions of the game with: the average of choice, the share of items worth wanting, and how differently builds play.</summary>
    public double Score => (Choice + Math.Min(1, WorthWanting / Math.Max(1, Items)) + PlayDiffers) / 3;
}

/// <summary>Is it interesting? (0.2 Issue 5, roadmap §4.) Four measures per ladder step, from measured piece values and bot runs.</summary>
public static class Interest
{
    public const double CloseEnough = 0.6;
    private const double Useful = 0.005;

    /// <summary>What a shop card adds to this player's build now, on the measured scale; null = they can't use it.</summary>
    public static double? CardWorth(World w, int p, ShopOffer o, StageValues v)
    {
        if (o.Kind == ShopOfferKind.Item)
        {
            ItemDef d = w.Content.Item(o.Id);
            return w.Fits(p, d.Modifiers, d.Effects, null).Exists(x => x.Kind == PairingKind.FitsNone) ? 0 : v.Believed(o.Id);
        }
        if (w.WhyCannotHold(p, o.Id) != null) return null;
        float Dps(string id, int tier) => 0.6f * w.EstimateDps(p, id, tier) + 0.4f * w.EstimateDps(p, id, tier, byHand: false);
        double have = 0, worst = double.MaxValue;
        bool twin = false;
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            double dps = Dps(w.WeaponId(p, i), w.WeaponAt(p, i).Tier);
            have += dps;
            if (w.Content.RecipeByResult(w.WeaponId(p, i)) == null) worst = Math.Min(worst, dps);
            twin |= w.WeaponId(p, i) == o.Id && w.WeaponAt(p, i).Tier == o.Tier;
        }
        double add = twin ? Dps(o.Id, o.Tier + 1) - Dps(o.Id, o.Tier) : Dps(o.Id, o.Tier);
        if (!twin && w.WeaponCount(p) >= w.WeaponSlotCount(p))
        {
            if (w.CanPlaceWeapon(p, o.Id, o.Tier)) add = Math.Max(0.2 * have, 1); // makes or feeds a fusion
            else if (worst == double.MaxValue) return null;
            else add -= worst;
        }
        return add <= 0 ? 0 : SimMath.Log((Math.Max(have, 1) + add) / Math.Max(have, 1)) / SimMath.Log(1.2) * Math.Max(0.01, v.Damage);
    }

    private sealed class Looker(IBotPolicy inner, Func<int, StageValues> at, ConcurrentBag<ShopLook> looks) : IBotPolicy
    {
        private readonly ConcurrentDictionary<World, int> _seen = new();
        public string Id => inner.Id;
        public bool Answers => inner.Answers;
        public void Answer(BotTurn turn) => inner.Answer(turn);

        public bool Act(BotTurn t)
        {
            World w = t.World;
            int p = t.Slot, wave = w.PriceWave;
            if (!w.IsPrepBreak && _seen.GetValueOrDefault(w, -1) != wave)
            {
                _seen[w] = wave;
                StageValues v = at(wave);
                var cards = w.ShopOffers(p).ToArray().Where(o => o is { } x && x.Price <= w.Currency(p)).Select(o => (o!.Value.Id, Worth: CardWorth(w, p, o.Value, v) ?? 0, o.Value.Price))
                    .Where(c => c.Worth >= Useful).Select(c => (c.Id, For: c.Worth / SimMath.Pow(Math.Max(1, c.Price), 0.7))).ToArray();
                double best = cards.Length > 0 ? cards.Max(c => c.For) : 0;
                looks.Add(new ShopLook(wave, cards.Count(c => c.For >= CloseEnough * best), w.Currency(p) >= w.WeaponPrice(1), cards.Length > 0 ? cards.First(c => c.For == best).Id : ""));
            }
            bool done = inner.Act(t);
            if (done) _seen.TryRemove(w, out _); // ready: the next look is the next break's
            return done;
        }
    }

    /// <summary>What shops look like to an ordinary player on a step: every character in turn, sensible shopping with an average player's slips.</summary>
    public static ShopLook[] Shops(ContentSet content, string step, RunIncome income, StageValues early, StageValues late, int runs, int jobs)
    {
        var looks = new ConcurrentBag<ShopLook>();
        int lastEarly = early.Slot + 4;
        IBotPolicy look = new Looker(BotPolicies.Get("sensible"), wave => wave <= lastEarly ? early : late, looks);
        string[]? open = UnlockRules.EverythingOn(content, step);
        string[] who = [.. content.CharacterList.Select(c => c.Id).Where(id => open == null || open.Contains(id)).Order(StringComparer.Ordinal)];
        var o = new BotRunOptions { Players = 1, Run = content.Difficulty(step)!.Run, Difficulty = step, Available = open, Profile = BotProfile.HumanNormal, BudgetMsPerTick = 1e9 };
        System.Threading.Tasks.Parallel.For(0, runs, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = jobs },
            i => FastRun.Play(content, o with { Character = who[i % who.Length] }, 80_001 + (ulong)i, [look, look, look, look], income));
        return [.. looks.OrderBy(l => l.Wave).ThenBy(l => l.Good).ThenBy(l => l.Best, StringComparer.Ordinal)];
    }

    /// <summary>Watches a bot run and writes down how each player played it.</summary>
    public static Func<Replay.RunSession, Action> PlayWatch(ConcurrentBag<PlayRow> rows) => session =>
    {
        World w = session.World;
        int n = w.Setup.PlayerCount;
        var dealt = new Dictionary<int, double>[n];
        for (int p = 0; p < n; p++) dealt[p] = [];
        double[] hand = new double[n], all = new double[n], far = new double[n];
        int[] seen = new int[n];
        bool done = false;
        return () =>
        {
            if (done || w.Run is not RunView r) return;
            foreach (SimEvent e in w.Events)
            {
                if (e.Owner < 0 || e.Owner >= n || e.Type is not (SimEventType.Hit or SimEventType.StatusTick)) continue;
                dealt[e.Owner][e.Weapon] = dealt[e.Owner].GetValueOrDefault(e.Weapon) + e.Amount;
                all[e.Owner] += e.Amount;
                if ((e.Flags & SimEventFlags.ByHand) != 0 && e.Type == SimEventType.Hit) hand[e.Owner] += e.Amount;
            }
            if (r.Phase == RunPhase.Wave && w.Tick % 15 == 0 && w.Enemies.Length > 0)
                for (int p = 0; p < n; p++)
                {
                    if (w.IsOut(p)) continue;
                    (float x, float y) = w.Position(p);
                    float best = float.MaxValue;
                    foreach (ref readonly EnemyState e in w.Enemies) best = MathF.Min(best, (e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y));
                    far[p] += SimMath.Sqrt(best);
                    seen[p]++;
                }
            if (r.Phase is not (RunPhase.Won or RunPhase.Lost)) return;
            done = true;
            for (int p = 0; p < n; p++)
            {
                var by = dealt[p].Where(k => k.Key >= 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key).ToArray();
                rows.Add(new PlayRow(w.Setup.Seed, w.Character(p)?.Id ?? "", r.Phase == RunPhase.Won, by.Length > 0 ? w.Content.WeaponList[by[0].Key].Id : "", far[p] / Math.Max(1, seen[p]), hand[p] / Math.Max(1, all[p]),
                    dealt[p].OrderBy(k => k.Key).ToDictionary(k => k.Key >= 0 ? w.Content.WeaponList[k.Key].Id : "items and effects", k => k.Value / Math.Max(1, all[p]))));
            }
        };
    };

    /// <summary>exp of the entropy: how many equal parts would be as spread out as these.</summary>
    public static double Effective(IEnumerable<double> weights)
    {
        double[] w = [.. weights.Where(x => x > 0)];
        double sum = w.Sum();
        return sum <= 0 ? 0 : SimMath.Exp(-w.Sum(x => x / sum * SimMath.Log(x / sum)));
    }

    public static InterestResult Measure(ContentSet content, StageValues early, StageValues late, ShopLook[] shops, IReadOnlyCollection<PlayRow> plays, string step)
    {
        ShopLook[] rich = [.. shops.Where(s => s.Money)];
        int waves = rich.Length > 0 ? rich.Max(s => s.Wave) : 0;
        double Share(IEnumerable<ShopLook> s) { ShopLook[] x = [.. s]; return x.Length == 0 ? 0 : x.Count(l => l.Good >= 2) / (double)x.Length; }
        // Value for the price, early: that is when money is short and the choice matters.
        var items = early.Pieces.Where(p => p.Id.StartsWith("item/", StringComparison.Ordinal)).Select(p => Math.Max(0, early.Believed(p.Id)) * p.Fits / SimMath.Pow(content.Item(p.Id).Price, 0.7)).ToArray();
        PlayRow[] won = [.. plays.Where(p => p.Won).OrderBy(p => p.Character, StringComparer.Ordinal).ThenBy(p => p.Seed)];
        double dist = 0, aim = 0, src = 0;
        int n = 0;
        for (int a = 0; a < won.Length; a++)
            for (int b = a + 1; b < won.Length; b++)
            {
                dist += Math.Min(1, Math.Abs(won[a].Distance - won[b].Distance) / 4); // 4 u: arm's length against across the room
                aim += Math.Abs(won[a].ByHand - won[b].ByHand);
                src += 1 - won[a].Sources.Sum(k => Math.Min(k.Value, won[b].Sources.GetValueOrDefault(k.Key)));
                n++;
            }
        (dist, aim, src) = n == 0 ? (0, 0, 0) : (dist / n, aim / n, src / n);
        PairValue[] pairs = [.. early.Pairs.Concat(late.Pairs).Where(p => p.Builds >= 8)];
        double parts = pairs.Sum(p => Math.Abs(p.Together - p.Extra));
        return new InterestResult(step, Share(rich), [.. Enumerable.Range(1, waves).Select(w => Share(rich.Where(s => s.Wave == w)))], Effective(items), items.Length,
            Effective(won.GroupBy(p => p.MainWeapon).Select(g => (double)g.Count())), won.Length, plays.Count, parts > 0 ? pairs.Sum(p => p.Extra) / parts : 0, (dist + aim + src) / 3, dist, aim, src, Twins(content, early, late));
    }

    /// <summary>Item pairs that share a combo theme: what the game itself says goes together.</summary>
    public static (string A, string B)[] ThemePairs(ContentSet content, string step)
    {
        string[]? open = UnlockRules.EverythingOn(content, step);
        ItemDef[] items = [.. content.ItemList.Where(i => i.Price > 0 && i.Links.Length > 0 && (open == null || open.Contains(i.Id))).OrderBy(i => i.Id, StringComparer.Ordinal)];
        return [.. items.SelectMany((a, i) => items.Skip(i + 1).Where(b => a.Links.Intersect(b.Links).Any()).Select(b => (a.Id, b.Id)))];
    }

    // ---------------------------------------------------------------- the same job twice

    /// <summary>Pairs of pieces of one kind whose job is at least 85% the same and whose values can't be told apart.</summary>
    public static TwinPieces[] Twins(ContentSet content, StageValues early, StageValues late, double sameJob = 0.85)
    {
        var jobs = early.Pieces.Select(p => p.Id).Union(late.Pieces.Select(p => p.Id)).ToDictionary(id => id, id => Job(content, id), StringComparer.Ordinal);
        var found = new List<TwinPieces>();
        string[] ids = [.. jobs.Keys.Order(StringComparer.Ordinal)];
        for (int i = 0; i < ids.Length; i++)
            for (int j = i + 1; j < ids.Length; j++)
            {
                if (ids[i].Split('/')[0] != ids[j].Split('/')[0]) continue;
                double same = Alike(jobs[ids[i]], jobs[ids[j]]);
                if (same < sameJob) continue;
                bool Apart(StageValues v) => v.Of(ids[i]) is { Builds: > 1 } a && v.Of(ids[j]) is { Builds: > 1 } b && Math.Abs(a.Value - b.Value) > 2 * SimMath.Sqrt(a.Error * a.Error + b.Error * b.Error);
                if (Apart(early) || Apart(late)) continue;
                found.Add(new TwinPieces(ids[i], ids[j], same, early.Of(ids[i])?.Value ?? 0, early.Of(ids[j])?.Value ?? 0));
            }
        return [.. found.OrderByDescending(t => t.SameJob)];
    }

    /// <summary>What a piece does, as weights: the stats it moves (and for which weapons), its triggers and effects; for a weapon its tags, reach and weight of hit.</summary>
    private static Dictionary<string, double> Job(ContentSet content, string id)
    {
        var job = new Dictionary<string, double>(StringComparer.Ordinal);
        void Add(string key, double weight) => job[key] = job.GetValueOrDefault(key) + weight;
        if (content.HasWeapon(id))
        {
            WeaponDef w = content.Weapon(id);
            foreach (string t in w.Tags.Where(t => !t.StartsWith("tier:", StringComparison.Ordinal))) Add(t, 1);
            Add("reach " + (w.Stats.Range < 4 ? "close" : w.Stats.Range < 9 ? "middle" : "far"), 1);
            return job;
        }
        (ModifierDef[] mods, EffectDef[] effects, CountModifierDef[] counts) = id.StartsWith("item/", StringComparison.Ordinal)
            ? (content.Item(id).Modifiers, content.Item(id).Effects, content.Item(id).CountModifiers) : (content.Mutation(id).Modifiers, content.Mutation(id).Effects, content.Mutation(id).CountModifiers);
        string For(TagFilterDef? f) => f == null ? "" : " for " + string.Join("+", f.All.Concat(f.Any).Concat(f.None.Select(x => "not " + x)).Order(StringComparer.Ordinal));
        foreach (ModifierDef m in mods) Add((m.Value < 0 ? "-" : "+") + m.Stat + For(m.Filter) + (m.When != null ? " when " + m.When : ""), m.Value < 0 ? 0.5 : 1);
        foreach (CountModifierDef m in counts) Add(m.Stat + " per " + m.Count, 1);
        foreach (EffectDef e in effects) foreach (var v in e.Do) Add(e.On + " " + v.Verb + string.Concat(v.Params.Where(k => k.Value.ValueKind == System.Text.Json.JsonValueKind.String).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => " " + k.Value.GetString())), 1);
        return job;
    }

    private static double Alike(Dictionary<string, double> a, Dictionary<string, double> b)
    {
        double dot = a.Sum(k => k.Value * b.GetValueOrDefault(k.Key)), na = a.Values.Sum(x => x * x), nb = b.Values.Sum(x => x * x);
        return na <= 0 || nb <= 0 ? 0 : dot / SimMath.Sqrt(na * nb);
    }
}
