using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Evolve.Core.Content;

namespace Evolve.Core.Balance;

/// <summary>An abstract offer pool for the odds model: weapons in the shop, items, strains with serums and implants each,
/// recipe partners of the starter (or <see cref="Cycle2"/>: every weapon on one random recipe cycle, 2 partners each).</summary>
public sealed record OddsPool(string Name, int Weapons, int Items, int Strains, int Serums, int Implants, int Partners, bool Cycle2 = false)
{
    /// <summary>The Biome 1 slice ("today" in the 2026-11-16/17 reports): 13 weapons, 11 items, 4 strains.</summary>
    public static readonly OddsPool Slice = new("today", 13, 11, 4, 2, 2, 1);
    public static readonly OddsPool X3 = new("3x", 40, 33, 8, 4, 4, 1);
    public static readonly OddsPool X3TwoPartners = new("3x-2p", 40, 33, 8, 4, 4, 2);
    /// <summary>Q-141 (a): 40 weapons, every one with 2 partners (40 recipes).</summary>
    public static readonly OddsPool Q141 = new("q141", 40, 33, 8, 4, 4, 2, Cycle2: true);
    /// <summary>The Q-049 launch count (~30 weapons; 25 items is an assumption).</summary>
    public static readonly OddsPool Launch30 = new("30", 30, 25, 8, 4, 4, 1);
    public static readonly OddsPool Launch30Q141 = new("30-q141", 30, 25, 8, 4, 4, 2, Cycle2: true);

    public static IReadOnlyList<OddsPool> All => [Slice, X3, X3TwoPartners, Q141, Launch30, Launch30Q141];

    public static OddsPool ByName(string name) =>
        All.FirstOrDefault(p => p.Name == name) ?? throw new ArgumentException($"unknown pool '{name}' ({string.Join(", ", All.Select(p => p.Name))})");
}

/// <summary><c>progression.json</c> <c>mutationOffers</c> as the model reads it.</summary>
public sealed record MutationOddsConfig(int Serums = 2, int Implants = 1, double Lean = 2.0, double Exclusive = 1.5, double Owned = 2.0, int Pity = 3)
{
    public static MutationOddsConfig From(ContentSet c)
    {
        MutationOfferRulesDef m = c.Progression.MutationOffers;
        return new(m.Serums, m.Implants, D(m.LeanMultiplier), D(m.ExclusiveMultiplier), D(m.OwnedStrainMultiplier), m.PityOffers);
    }

    /// <summary>A data float as the decimal it was written as (0.4f → 0.4, not 0.4000000059604645).</summary>
    internal static double D(float f) => double.Parse(f.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}

/// <summary><c>shop.json</c> as the model reads it: Q-140 affinity (target share, clamped to [1, max]), explore, pity;
/// plus the stock rules (cards, item chance, tier odds, the early weapon guarantee).</summary>
public sealed record ShopOddsConfig
{
    public bool Affinity { get; init; } = true;
    public bool Explore { get; init; } = true;
    public int Pity { get; init; } = 3;
    public double Share { get; init; } = 0.33;
    public double MaxMult { get; init; } = 4.0;
    public int Cards { get; init; } = 4;
    public double ItemChance { get; init; } = 0.33;
    public (int FromWave, int[] Weights)[] TierOdds { get; init; } =
        [(1, [100, 0, 0, 0]), (4, [70, 30, 0, 0]), (7, [40, 45, 15, 0]), (13, [15, 40, 35, 10])];
    public int GuaranteeWeaponThroughWave { get; init; } = 2;

    /// <summary>No Q-140 rules: a uniform shop.</summary>
    public ShopOddsConfig Uniform() => this with { Affinity = false, Explore = false, Pity = 0 };

    public static ShopOddsConfig From(ContentSet c)
    {
        ShopRulesDef s = c.Shop;
        return new ShopOddsConfig
        {
            Affinity = s.Affinity != null,
            Share = s.Affinity is ShopAffinityDef a ? MutationOddsConfig.D(a.TargetShare) : 0.33,
            MaxMult = s.Affinity is ShopAffinityDef b ? MutationOddsConfig.D(b.MaxMultiplier) : 4.0,
            Explore = s.Explore != null,
            Pity = s.Pity?.Breaks ?? 0,
            Cards = s.OffersPerBreak,
            ItemChance = MutationOddsConfig.D(s.ItemChance),
            TierOdds = [.. s.TierOdds.Select(t => (t.FromWave, t.Weights))],
            GuaranteeWeaponThroughWave = s.GuaranteeWeaponThroughWave,
        };
    }
}

/// <summary>How repeated serums count toward a strain set (Q-142): every copy (shipped), once, or copies with ≥ 2 distinct.</summary>
public enum SetCountMode { Full, Once, TwoDistinct }

/// <summary>The fusion buyer: chase a recipe of the starting weapon, or any recipe between held weapons (4 slots).</summary>
public enum FusionPolicy { Starter, Any }

/// <summary>One mutation-odds cell, averaged over trials (on = the target strain is the character's lean).</summary>
public sealed record MutationOddsRow(double OnBy12, double OnEnd, double OffBy12, double OffEnd, double OpenTargetShare,
                                     double OpenTwoPlus, double OnMono, double NewStrains, double OffChosenBy12);

/// <summary>One fusion-odds cell per buyer: median wave the recipe is ready (99 = never), ready by W12, ready by the end.</summary>
public sealed record FusionOdds(double MedianWave, double By12, double End);

public sealed record FusionOddsRow(double SeenBothBy12, FusionOdds Starter, FusionOdds Any, double NewFamilyCards);

/// <summary>
/// The Q-140 offer-odds model (N1 Issue 14; was <c>docs/balance/tools/shop_odds_model.py</c>, retired): a Monte Carlo of
/// one player's mutation offers and shops over a run under the shipped Q-140 rules (affinity, explore, pity). It mirrors
/// <c>World.Mutations.cs</c> RollMutationCards + MutationPity and <c>World.Shop.cs</c> RollShop + ShopPity on an abstract
/// pool, and uses CPython's RNG (<see cref="PyRandom"/>) so the numbers match the Python model's draw for draw.
/// Simplifications are listed in <c>docs/balance/2026-11-16-shop-odds.md</c> and <c>2026-11-17-set-odds.md</c>.
/// </summary>
public static class ShopOddsModel
{
    public const ulong DefaultSeed = 20261116;
    public const int DefaultTrials = 2000;
    private const int Families = 4;
    /// <summary>Shops after waves 1..17 (none after the final boss; assumption).</summary>
    private const int LastShopBreak = 17;
    /// <summary>Level mutation picks after these waves (round(1.7 × i), i = 1..10; assumption).</summary>
    private static readonly int[] LevelPickWaves = [2, 3, 5, 7, 8, 10, 12, 14, 15, 17];

    // ------------------------------------------------------------------ mutations (sim_mut2)

    private readonly record struct Mut(int Id, int Strain, bool Implant, bool Exclusive);

    /// <summary>
    /// One run's mutation offers. Returns (3-set before W12, by the end, target share of level-offer cards, share of
    /// one-strain offers, mean unowned strains per offer, then raw counts while the target set is open: target cards,
    /// cards, offers with ≥ 2 target cards, offers).
    /// </summary>
    public static (bool By12, bool End, double TargetShare, double Mono, double NewStrains, int OpenTarget, int OpenCards, int OpenTwo, int OpenOffers)
        SimMutations(MutationOddsConfig cfg, OddsPool sc, PyRandom rng, bool leanOnTarget, SetCountMode mode = SetCountMode.Full, bool chooseAtStart = false)
    {
        int target = 0;
        int lean = leanOnTarget ? 0 : 1;
        if (chooseAtStart && !leanOnTarget) target = -1;
        var muts = new List<Mut>();
        for (int st = 0; st < sc.Strains; st++)
        {
            for (int i = 0; i < sc.Serums; i++) muts.Add(new Mut(muts.Count, st, false, false));
            for (int i = 0; i < sc.Implants; i++) muts.Add(new Mut(muts.Count, st, true, false));
        }
        muts.Add(new Mut(muts.Count, lean, true, true));
        var owned = new List<int>();
        var ownedImplants = new HashSet<int>();
        int dry = 0;
        bool got12 = false, gotEnd = false;
        int tgtCards = 0, allCards = 0, mono = 0, offers = 0, openOffers = 0, openTgt = 0, openTwo = 0;
        long exploreSum = 0;
        int exploreN = 0;

        int Copies(int st) => owned.Count(i => muts[i].Strain == st);
        int Distinct(int st) => owned.Where(i => muts[i].Strain == st).Distinct().Count();
        bool Has3(int st) => mode switch
        {
            SetCountMode.Once => Distinct(st) >= 3,
            SetCountMode.TwoDistinct => Copies(st) >= 3 && Distinct(st) >= 2,
            _ => Copies(st) >= 3,
        };
        bool IsOpen(int st)
        {
            int n = mode == SetCountMode.Once ? Distinct(st) : Copies(st);
            return n > 0 && !Has3(st);
        }

        var picks = new List<(int Only, int Wave)> { (1, -1), (0, -1) }; // 1 = implant only, 0 = serum only, -1 = any
        foreach (int w in LevelPickWaves) picks.Add((-1, w));
        foreach ((int only, int wave) in picks)
        {
            var openS = new HashSet<int>();
            for (int st = 0; st < sc.Strains; st++) if (IsOpen(st)) openS.Add(st);
            var pool = new List<(Mut M, double W)>();
            foreach (Mut m in muts)
            {
                if (m.Implant && ownedImplants.Contains(m.Id)) continue;
                double wt = (m.Strain == lean ? cfg.Lean : 1.0) * (m.Exclusive ? cfg.Exclusive : 1.0) * (openS.Contains(m.Strain) ? cfg.Owned : 1.0);
                pool.Add((m, wt));
            }
            var cards = new List<Mut>();

            void Draw(int kind, int count) // kind: 0 serum, 1 implant, -1 any
            {
                for (int c = 0; c < count; c++)
                {
                    var idx = new List<int>();
                    for (int i = 0; i < pool.Count; i++) if (kind < 0 || pool[i].M.Implant == (kind == 1)) idx.Add(i);
                    double total = PyRandom.Sum(idx.Select(i => pool[i].W));
                    if (total <= 0) return;
                    double r = rng.Random() * total;
                    int pick = idx[^1];
                    foreach (int i in idx)
                    {
                        r -= pool[i].W;
                        if (r < 0) { pick = i; break; }
                    }
                    cards.Add(pool[pick].M);
                    pool.RemoveAt(pick);
                }
            }

            int nCards = cfg.Serums + cfg.Implants;
            if (only >= 0) Draw(only, nCards); // starting pick: no pity (RollMutationCards returns before MutationPity)
            else
            {
                Draw(0, cfg.Serums);
                Draw(1, cfg.Implants);
                Draw(-1, nCards - cards.Count);
                if (cfg.Pity > 0)
                {
                    if (cards.Any(m => openS.Contains(m.Strain))) dry = 0;
                    else
                    {
                        var cand = pool.Where(x => openS.Contains(x.M.Strain)).ToList();
                        if (cand.Count > 0)
                        {
                            dry++;
                            if (dry >= cfg.Pity)
                            {
                                double r = rng.Random() * PyRandom.Sum(cand.Select(x => x.W));
                                Mut pm = cand[^1].M;
                                foreach ((Mut m, double wt) in cand)
                                {
                                    r -= wt;
                                    if (r < 0) { pm = m; break; }
                                }
                                int at = cards.Count - 1;
                                for (int i = cards.Count - 1; i >= 0; i--) if (cards[i].Implant == pm.Implant) { at = i; break; }
                                cards[at] = pm;
                                dry = 0;
                            }
                        }
                    }
                }
                offers++;
                allCards += cards.Count;
                tgtCards += cards.Count(m => m.Strain == target);
                if (cards.Select(m => m.Strain).Distinct().Count() == 1) mono++;
                exploreSum += cards.Where(m => Copies(m.Strain) == 0).Select(m => m.Strain).Distinct().Count();
                exploreN++;
                if (target >= 0 && IsOpen(target))
                {
                    int nT = cards.Count(m => m.Strain == target);
                    openOffers++;
                    openTgt += nT;
                    if (nT >= 2) openTwo++;
                }
            }
            if (target < 0)
            {
                foreach (Mut m in cards)
                    if (m.Strain != lean) { target = m.Strain; break; }
            }
            var onT = cards.Where(m => m.Strain == target).ToList();
            Mut pickM;
            if (onT.Count > 0) // committed: a target card, a new one first
            {
                var fresh = onT.Where(m => !owned.Contains(m.Id)).ToList();
                pickM = fresh.Count > 0 ? fresh[0] : onT[0];
            }
            else pickM = cards[rng.RandBelow(cards.Count)];
            owned.Add(pickM.Id);
            if (pickM.Implant) ownedImplants.Add(pickM.Id);
            if (target >= 0 && Has3(target))
            {
                if (wave < 12) got12 = true;
                gotEnd = true;
            }
        }
        return (got12, gotEnd, tgtCards / (double)allCards, mono / (double)offers, exploreSum / (double)exploreN,
                openTgt, 3 * openOffers, openTwo, openOffers);
    }

    /// <summary>One mutation cell: on-lean, off-lean (blind) and off-lean chosen at the start, <paramref name="trials"/> each, one RNG.</summary>
    public static MutationOddsRow RunMutations(MutationOddsConfig cfg, OddsPool sc, SetCountMode mode = SetCountMode.Full,
                                               ulong seed = DefaultSeed, int trials = DefaultTrials)
    {
        var rng = new PyRandom(seed);
        var on = Enumerable.Range(0, trials).Select(_ => SimMutations(cfg, sc, rng, true, mode)).ToList();
        var off = Enumerable.Range(0, trials).Select(_ => SimMutations(cfg, sc, rng, false, mode)).ToList();
        var ch = Enumerable.Range(0, trials).Select(_ => SimMutations(cfg, sc, rng, false, mode, chooseAtStart: true)).ToList();
        double Rate(IEnumerable<bool> xs) => xs.Count(x => x) / (double)trials;
        return new MutationOddsRow(
            Rate(on.Select(r => r.By12)), Rate(on.Select(r => r.End)), Rate(off.Select(r => r.By12)), Rate(off.Select(r => r.End)),
            on.Sum(r => r.OpenTarget) / (double)Math.Max(1, on.Sum(r => r.OpenCards)),
            on.Sum(r => r.OpenTwo) / (double)Math.Max(1, on.Sum(r => r.OpenOffers)),
            PyRandom.Sum(on.Select(r => r.Mono)) / trials, PyRandom.Sum(on.Select(r => r.NewStrains)) / trials,
            Rate(ch.Select(r => r.By12)));
    }

    // ------------------------------------------------------------------ shop and fusion (sim_shop2)

    private static int WPick(PyRandom rng, IReadOnlyList<int> pool, Func<int, double> weight)
    {
        double total = PyRandom.Sum(pool.Select(weight));
        double r = rng.Random() * total;
        for (int i = 0; i < pool.Count; i++)
        {
            r -= weight(pool[i]);
            if (r < 0) return i;
        }
        return pool.Count - 1;
    }

    private static int[] TierWeights(ShopOddsConfig cfg, int wave)
    {
        int[] w = cfg.TierOdds[0].Weights;
        foreach ((int start, int[] ws) in cfg.TierOdds)
            if (wave >= start) w = ws;
        return w;
    }

    private static (List<HashSet<int>> Partner, List<int> Others) BuildRecipes(PyRandom rng, int nWeapons, int partners)
    {
        var partner = Enumerable.Range(0, nWeapons).Select(_ => new HashSet<int>()).ToList();
        for (int b = 1; b <= partners; b++)
        {
            partner[0].Add(b);
            partner[b].Add(0);
        }
        var rest = Enumerable.Range(partners + 1, Math.Max(0, nWeapons - partners - 1)).ToList();
        rng.Shuffle(rest);
        int keep = (int)(rest.Count * 0.9) / 2 * 2;
        for (int i = 0; i < keep; i += 2)
        {
            partner[rest[i]].Add(rest[i + 1]);
            partner[rest[i + 1]].Add(rest[i]);
        }
        return (partner, rest);
    }

    private static (List<HashSet<int>> Partner, int[] Fillers) BuildRecipes2(PyRandom rng, OddsPool sc)
    {
        List<HashSet<int>> partner;
        if (!sc.Cycle2) partner = BuildRecipes(rng, sc.Weapons, sc.Partners).Partner;
        else
        {
            int n = sc.Weapons;
            var order = Enumerable.Range(0, n).ToList();
            rng.Shuffle(order);
            partner = Enumerable.Range(0, n).Select(_ => new HashSet<int>()).ToList();
            for (int i = 0; i < n; i++)
            {
                int a = order[i], b = order[(i + 1) % n];
                partner[a].Add(b);
                partner[b].Add(a);
            }
        }
        var rest = Enumerable.Range(1, sc.Weapons - 1).Where(w => !partner[0].Contains(w)).ToList();
        rng.Shuffle(rest);
        return (partner, [rest[0], rest[1]]);
    }

    private readonly record struct Card(bool Weapon, int W, int Tier);

    /// <summary>
    /// One run's shops for one player who starts with weapon A (0) and two fillers. Returns the first break showing A and
    /// a partner of A (null = never), the break the recipe is ready (both at T2+; null = never) and the mean number of
    /// families per shop the player holds none of.
    /// </summary>
    public static (int? SeenA, int? SeenB, int? Ready, double NewFamilies) SimShops(OddsPool sc, PyRandom rng, ShopOddsConfig cfg, FusionPolicy policy = FusionPolicy.Starter)
    {
        int nW = sc.Weapons, nI = sc.Items, cards = cfg.Cards;
        (List<HashSet<int>> partner, int[] fillers) = BuildRecipes2(rng, sc);
        HashSet<int> targetsB = [.. partner[0]];
        static int Fam(int w) => w % Families;
        var held = new Dictionary<int, List<int>> { [0] = [1], [fillers[0]] = [1], [fillers[1]] = [1] };
        int? seenA = null, seenB = null, ready = null;
        int dry = 0;
        long newFamSum = 0;
        int newFamN = 0;

        int MaxTier(int w) => held.TryGetValue(w, out List<int>? t) ? t.Max() : 0;
        void AddCopy(int w, int t)
        {
            if (!held.TryGetValue(w, out List<int>? tiers)) held[w] = tiers = [];
            tiers.Add(t);
            tiers.Sort();
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < tiers.Count - 1; i++)
                    if (tiers[i] == tiers[i + 1] && tiers[i] < 4)
                    {
                        int t2 = tiers[i] + 1;
                        tiers.RemoveRange(i, 2);
                        tiers.Add(t2);
                        tiers.Sort();
                        merged = true;
                        break;
                    }
            }
        }

        for (int wave = 1; wave <= LastShopBreak; wave++)
        {
            int[] weights = TierWeights(cfg, wave + 1);
            int Tier() => 1 + WPick(rng, [0, 1, 2, 3], i => weights[i]);
            var ob = new HashSet<int>();
            for (int w = 0; w < nW; w++)
                if (held.ContainsKey(w) || held.Keys.Any(h => partner[h].Contains(w))) ob.Add(w);
            HashSet<int> ownedF = [.. held.Keys.Select(Fam)];
            var wpool = Enumerable.Range(0, nW).ToList();
            int ipool = nI;
            double k = 1.0;
            if (cfg.Affinity && ob.Count > 0 && ob.Count < nW)
                k = Math.Min(cfg.MaxMult, Math.Max(1.0, cfg.Share * (nW - ob.Count) / ((1 - cfg.Share) * ob.Count)));
            var shop = new List<Card>();
            for (int c = 0; c < cards; c++)
            {
                if (ipool > 0 && rng.Random() < cfg.ItemChance)
                {
                    ipool--;
                    shop.Add(new Card(false, -1, 0));
                }
                else
                {
                    int at = WPick(rng, wpool, x => ob.Contains(x) ? k : 1.0);
                    int w = wpool[at];
                    wpool.RemoveAt(at);
                    shop.Add(new Card(true, w, Tier()));
                }
            }
            var placed = new HashSet<int>();
            if (cfg.Explore) // only if no card is new: the last card that isn't on-build becomes one
            {
                for (int i = 0; i < shop.Count; i++) if (shop[i].Weapon && !ownedF.Contains(Fam(shop[i].W))) placed.Add(i);
                if (placed.Count == 0)
                    for (int i = cards - 1; i >= 0; i--)
                    {
                        if (shop[i].Weapon && ob.Contains(shop[i].W)) continue;
                        var fresh = wpool.Where(w => !ownedF.Contains(Fam(w))).ToList();
                        if (fresh.Count == 0) break;
                        int w = fresh[rng.RandBelow(fresh.Count)];
                        wpool.Remove(w);
                        if (shop[i].Weapon) wpool.Add(shop[i].W);
                        shop[i] = new Card(true, w, Tier());
                        placed.Add(i);
                        break;
                    }
            }
            if (cfg.Pity > 0)
            {
                if (shop.Any(c => c.Weapon && ob.Contains(c.W))) dry = 0;
                else
                {
                    var cand = wpool.Where(ob.Contains).ToList();
                    if (cand.Count > 0)
                    {
                        dry++;
                        if (dry >= cfg.Pity)
                            for (int i = cards - 1; i >= 0; i--)
                            {
                                if (placed.Contains(i)) continue;
                                int w = cand[rng.RandBelow(cand.Count)];
                                shop[i] = new Card(true, w, Tier());
                                dry = 0;
                                break;
                            }
                    }
                }
            }
            if (wave + 1 <= cfg.GuaranteeWeaponThroughWave && !shop.Any(c => c.Weapon))
            {
                int w = wpool[rng.RandBelow(wpool.Count)];
                shop[^1] = new Card(true, w, Tier());
            }
            newFamSum += shop.Where(c => c.Weapon).Select(c => Fam(c.W)).Distinct().Count(f => !ownedF.Contains(f));
            newFamN++;
            foreach (Card c in shop)
            {
                if (!c.Weapon) continue;
                if (c.W == 0 && seenA == null) seenA = wave;
                if (targetsB.Contains(c.W) && seenB == null) seenB = wave;
            }
            if (ready == null && policy == FusionPolicy.Any)
            {
                // flexible player: any recipe between held weapons counts; 4 weapon slots (3 held at the start)
                int budget = 2;
                int? Prio(Card c)
                {
                    int w = c.W;
                    if (held.ContainsKey(w))
                    {
                        if (MaxTier(w) >= 2) return null;
                        if (partner[w].Any(held.ContainsKey)) return 0;
                        return held.Count < 4 && partner[w].Count > 0 ? 2 : null; // only while a partner can still join
                    }
                    if (held.Count < 4 && partner[w].Any(held.ContainsKey)) return 1;
                    return null;
                }
                var buys = shop.Where(c => c.Weapon && Prio(c) != null).Select(c => (P: Prio(c)!.Value, T: -c.Tier, C: c))
                               .OrderBy(x => x.P).ThenBy(x => x.T).ToList(); // stable, as Python's sorted
                foreach ((_, _, Card c) in buys)
                {
                    if (Prio(c) == null) continue;
                    int cost = c.Tier >= 3 ? 2 : 1;
                    if (cost <= budget)
                    {
                        budget -= cost;
                        AddCopy(c.W, c.Tier);
                    }
                }
                if (held.Keys.Any(a => MaxTier(a) >= 2 && partner[a].Any(b => held.ContainsKey(b) && MaxTier(b) >= 2))) ready = wave;
            }
            else if (ready == null)
            {
                int budget = 2;
                var mine = targetsB.Where(held.ContainsKey).ToList();
                foreach (Card c in shop.Where(c => c.Weapon && (c.W == 0 || targetsB.Contains(c.W))).OrderBy(c => -c.Tier).ToList())
                {
                    int w = c.W, t = c.Tier;
                    if (w == 0 && MaxTier(0) >= 2) continue;
                    if (targetsB.Contains(w) && (targetsB.Any(b => MaxTier(b) >= 2) || (mine.Count > 0 && !mine.Contains(w) && t < 2))) continue;
                    int cost = t >= 3 ? 2 : 1;
                    if (cost <= budget)
                    {
                        budget -= cost;
                        AddCopy(w, t);
                        if (targetsB.Contains(w) && !mine.Contains(w)) mine.Add(w);
                    }
                }
                if (MaxTier(0) >= 2 && targetsB.Any(b => MaxTier(b) >= 2)) ready = wave;
            }
        }
        return (seenA, seenB, ready, newFamSum / (double)newFamN);
    }

    /// <summary>One fusion cell: both buyers, <paramref name="trials"/> runs each, each buyer from a fresh RNG on the same seed.</summary>
    public static FusionOddsRow RunFusion(OddsPool sc, ShopOddsConfig cfg, ulong seed = DefaultSeed, int trials = DefaultTrials)
    {
        var rngS = new PyRandom(seed);
        var starter = Enumerable.Range(0, trials).Select(_ => SimShops(sc, rngS, cfg, FusionPolicy.Starter)).ToList();
        var rngA = new PyRandom(seed);
        var any = Enumerable.Range(0, trials).Select(_ => SimShops(sc, rngA, cfg, FusionPolicy.Any)).ToList();
        double ab12 = starter.Count(x => x.SeenA != null && x.SeenB != null && Math.Max(x.SeenA.Value, x.SeenB.Value) <= 11) / (double)trials;
        FusionOdds Odds(IEnumerable<int?> ready)
        {
            var rd = ready.Select(r => r != null ? r.Value + 1 : 99).ToList(); // fusion possible before wave r + 1
            rd.Sort();
            double med = rd.Count % 2 == 1 ? rd[rd.Count / 2] : (rd[rd.Count / 2 - 1] + rd[rd.Count / 2]) / 2.0;
            return new FusionOdds(med, rd.Count(r => r <= 12) / (double)trials, rd.Count(r => r < 99) / (double)trials);
        }
        return new FusionOddsRow(ab12, Odds(starter.Select(x => x.Ready)), Odds(any.Select(x => x.Ready)), PyRandom.Sum(starter.Select(x => x.NewFamilies)) / trials);
    }

    // ------------------------------------------------------------------ reports

    /// <summary>
    /// Python's <c>f"{x:.{d}f}"</c>: rounds the exact binary value, half-to-even only at an exact tie. (Scaling by 10^d
    /// first would turn 70.650000000000006 into a tie; .NET's own "F" rounds exact ties away from zero.)
    /// </summary>
    internal static string Fixed(double v, int decimals)
    {
        string exact = Math.Abs(v).ToString("F60", CultureInfo.InvariantCulture); // .NET Core 3+: exact digits
        int dot = exact.IndexOf('.');
        string digits = exact.Remove(dot, 1);
        int keep = dot + decimals; // digits kept
        char next = digits[keep];
        bool restZero = digits.AsSpan(keep + 1).TrimEnd('0').IsEmpty;
        var kept = digits[..keep].ToCharArray();
        bool up = next > '5' || (next == '5' && (!restZero || (kept[^1] - '0') % 2 == 1));
        string body = new(kept);
        if (up)
        {
            int i = kept.Length - 1;
            while (i >= 0 && kept[i] == '9') kept[i--] = '0';
            body = i >= 0 ? new string(kept.Select((c, j) => j == i ? (char)(c + 1) : c).ToArray()) : "1" + new string(kept);
        }
        int intLen = body.Length - decimals;
        string text = decimals > 0 ? body[..intLen] + "." + body[intLen..] : body;
        text = text.TrimStart('0');
        if (text.Length == 0 || text[0] == '.') text = "0" + text;
        return (v < 0 || (v == 0 && double.IsNegative(v))) && text.Any(c => c is >= '1' and <= '9') ? "-" + text : text;
    }

    private static string Pct(double x) => (Fixed(100 * x, 1) + "%").PadLeft(6);

    private static string MutHeader() =>
        $"{"pool",-6} {"config",-34} | {"on<w12",7} {"onEnd",7} {"off<w12",7} {"offEnd",7} {"offCh12",7} | {"onOpTgt",7} {"onOp2+",6} {"onMono",6} {"newStr",6}";

    /// <summary>One mutation row, formatted as the Python model printed it.</summary>
    public static string MutRow(string pool, string label, MutationOddsRow r) =>
        $"{pool,-6} {label,-34} | {Pct(r.OnBy12),7} {Pct(r.OnEnd),7} {Pct(r.OffBy12),7} {Pct(r.OffEnd),7} {Pct(r.OffChosenBy12),7} |" +
        $" {Pct(r.OpenTargetShare),7} {Pct(r.OpenTwoPlus),6} {Pct(r.OnMono),6} {Fixed(r.NewStrains, 2),6}";

    private static string FusionHeader() =>
        $"{"pool / recipes",-32} {"shop",-12} | {"AB<w12",6} | {"starter med",11} {"<w12",6} {"end",6} | {"any med",7} {"<w12",6} {"end",6} | {"newFam",6}";

    private static string FusionCell(FusionOdds f) =>
        $"{(f.MedianWave < 99 ? "w" + ((int)f.MedianWave).ToString(CultureInfo.InvariantCulture) : "never"),7} {Pct(f.By12),6} {Pct(f.End),6}";

    /// <summary>One fusion row, formatted as the Python model printed it.</summary>
    public static string FusionRow(string pool, string shop, FusionOddsRow r) =>
        $"{pool,-32} {shop,-12} | {Pct(r.SeenBothBy12),6} | {FusionCell(r.Starter),25} | {FusionCell(r.Any)} | {Fixed(r.NewFamilyCards, 2),6}";

    private static string G(double v) => v.ToString("0.###", CultureInfo.InvariantCulture); // Python's {:g} for these values

    /// <summary>
    /// The 2026-11-17 report tables (<c>docs/balance/2026-11-17-set-odds.md</c>), as <c>shop_odds_model.py --section 1117</c>
    /// printed them: the Q-142 set-count check, the <c>mutationOffers</c> sweep and the Q-141 fusion table, with that
    /// report's configs (owned 2.0, share 0.33), not today's data.
    /// </summary>
    public static string Report1117(ulong seed = DefaultSeed, int trials = DefaultTrials, Func<string, bool>? onlyPools = null)
    {
        bool Want(string pool) => onlyPools?.Invoke(pool) ?? true;
        var shipped = new MutationOddsConfig(2, 1, 2.0, 1.5, 2.0, 3);
        var sb = new StringBuilder();
        Ln(sb, Inv($"\n######## 2026-11-17 set odds (Q-142) and 2-partner fusion (Q-141), seed={seed} trials={trials}"));
        Ln(sb, "on/off = target strain is / isn't the character's lean; off = committed blind before any offer (the\n" +
                      "2026-11-16 metric); offCh12 = off-lean strain chosen at the starting implant pick; onOpTgt / onOp2+ =\n" +
                      "on-lean, while the set is open: share of offer cards in the strain / offers with >= 2 of its cards;\n" +
                      "onMono = on-lean offers whose 3 cards are one strain; newStr = unowned strains per offer");
        Ln(sb, "\n-- Q-142 repeats check (shipped mutationOffers): set-count rule");
        Ln(sb, MutHeader());
        OddsPool[] pools = [OddsPool.Slice, OddsPool.X3];
        foreach (OddsPool p in pools.Where(p => Want(p.Name)))
            foreach ((SetCountMode mode, string label) in new[] { (SetCountMode.Full, "repeats count fully (shipped)"), (SetCountMode.Once, "repeats count once (a)"), (SetCountMode.TwoDistinct, "3-set needs >= 2 distinct (b)") })
                Ln(sb, MutRow(p.Name, label, RunMutations(shipped, p, mode, seed, trials)));
        Ln(sb, "\n-- mutationOffers sweep (repeats count fully)");
        Ln(sb, MutHeader());
        var sweep = new List<(string Label, MutationOddsConfig Cfg)> { ("pre-Q-140 (owned 1, pity 0)", shipped with { Owned = 1.0, Pity = 0 }) };
        foreach (int pity in new[] { 3, 2 })
            foreach (double owned in new[] { 2.0, 2.5, 3.0, 4.0 })
                sweep.Add(($"owned {G(owned)}, pity {pity}" + (owned == 2.0 && pity == 3 ? "  (shipped)" : ""), shipped with { Owned = owned, Pity = pity }));
        sweep.Add(("owned 3, pity 1", shipped with { Owned = 3.0, Pity = 1 }));
        sweep.Add(("lean 1.5, owned 2, pity 3", shipped with { Lean = 1.5 }));
        sweep.Add(("lean 1.5, owned 3, pity 2", shipped with { Lean = 1.5, Owned = 3.0, Pity = 2 }));
        foreach (OddsPool p in pools.Where(p => Want(p.Name)))
            foreach ((string label, MutationOddsConfig cfg) in sweep)
                Ln(sb, MutRow(p.Name, label, RunMutations(cfg, p, SetCountMode.Full, seed, trials)));
        Ln(sb, "\n-- Q-141 fusion (shipped Q-140 shop: share 0.33 x1-4, explore if none new, pity 3 breaks)");
        Ln(sb, "starter = chase a recipe of the starter weapon A; any = any recipe between held weapons (4 slots)");
        Ln(sb, FusionHeader());
        var shops = new (string Name, OddsPool Pool, double[] Shares)[]
        {
            ("today 13w, 6 recipes", OddsPool.Slice, [0.40]),
            ("3x 40w, 18 recipes (~1 partner)", OddsPool.X3, []),
            ("3x 40w, 40 recipes (2 partners)", OddsPool.Q141, [0.40, 0.45]),
            ("30w, 14 recipes (~1 partner)", OddsPool.Launch30, []),
            ("30w, 30 recipes (2 partners)", OddsPool.Launch30Q141, [0.40]),
        };
        var q140 = new ShopOddsConfig();
        foreach ((string name, OddsPool pool, double[] shares) in shops.Where(s => Want(s.Pool.Name)))
        {
            var variants = new List<(string, ShopOddsConfig)> { ("uniform", q140.Uniform()), ("Q-140", q140) };
            variants.AddRange(shares.Select(x => ($"Q-140 sh{Fixed(x, 2)}", q140 with { Share = x })));
            foreach ((string shop, ShopOddsConfig cfg) in variants)
                Ln(sb, FusionRow(name, shop, RunFusion(pool, cfg, seed, trials)));
        }
        return sb.ToString();
    }

    /// <summary>
    /// <c>evolve-runner odds</c>: the mutation-set and fusion odds on <paramref name="pool"/> under the rules in the
    /// content (<c>progression.json</c> <c>mutationOffers</c>, <c>shop.json</c> affinity / explore / pity / stock), next to
    /// a uniform shop and no mutation weighting, so a data change shows its effect on the odds at once.
    /// </summary>
    public static string ForContent(ContentSet content, OddsPool pool, ulong seed = DefaultSeed, int trials = DefaultTrials)
    {
        MutationOddsConfig mut = MutationOddsConfig.From(content);
        ShopOddsConfig shop = ShopOddsConfig.From(content);
        var sb = new StringBuilder();
        Ln(sb, Inv($"# Offer odds (Q-140): pool {pool.Name} ({pool.Weapons} weapons, {pool.Items} items, {pool.Strains} strains × {pool.Serums} serums + {pool.Implants} implants, {(pool.Cycle2 ? "2 partners per weapon" : $"{pool.Partners} partner(s) of the starter")}), seed {seed}, {trials} trials"));
        Ln(sb, "");
        Ln(sb, Inv($"Mutation offers from the content: {mut.Serums} serums + {mut.Implants} implant, lean ×{G(mut.Lean)}, exclusive ×{G(mut.Exclusive)}, open strain ×{G(mut.Owned)}, pity {mut.Pity}."));
        Ln(sb, "on/off = the target strain is / isn't the character's lean (off: committed before any offer; offCh12: chosen at the starting implant pick); onOpTgt / onOp2+ = while the set is open, share of offer cards in the strain / offers with >= 2 of them; onMono = one-strain offers; newStr = unowned strains per offer.");
        Ln(sb, "");
        Ln(sb, MutHeader());
        Ln(sb, MutRow(pool.Name, "content", RunMutations(mut, pool, SetCountMode.Full, seed, trials)));
        Ln(sb, MutRow(pool.Name, "no weighting (owned 1, pity 0)", RunMutations(mut with { Owned = 1.0, Pity = 0 }, pool, SetCountMode.Full, seed, trials)));
        Ln(sb, "");
        Ln(sb, Inv($"Shop from the content: {shop.Cards} cards, items {G(shop.ItemChance)}, affinity {(shop.Affinity ? $"share {G(shop.Share)} ×1-{G(shop.MaxMult)}" : "off")}, explore {(shop.Explore ? "on" : "off")}, pity {shop.Pity}."));
        Ln(sb, "AB<w12 = the starter and a partner both seen by W12; starter / any = chase a recipe of the starting weapon / any recipe between held weapons: median wave the fusion is ready, ready by W12, by the end; newFam = new-family weapon cards per shop.");
        Ln(sb, "");
        Ln(sb, FusionHeader());
        Ln(sb, FusionRow(pool.Name, "uniform", RunFusion(pool, shop.Uniform(), seed, trials)));
        Ln(sb, FusionRow(pool.Name, "content", RunFusion(pool, shop, seed, trials)));
        return sb.ToString();
    }

    private static void Ln(StringBuilder sb, string line) => sb.Append(line).Append('\n'); // \n on every OS: reports diff cleanly

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
