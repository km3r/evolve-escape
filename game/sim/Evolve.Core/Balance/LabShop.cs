using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Balance;

/// <summary>
/// What the trials say an item or mutation is worth to the build a player holds right now: each lab build's number,
/// weighted by how much the player's weapons look like that build, plus the confirmed pairs with what they already own.
/// </summary>
public sealed class LabValues
{
    private readonly (Dictionary<string, double> Tags, Dictionary<string, double> Worth, Dictionary<string, double> Repeat, double Damage)[] _builds;
    private readonly Dictionary<(string, string), double> _pairs = [];
    private readonly LabComboResult[] _combos;

    public LabValues(ItemLab lab, IEnumerable<LabTrialResult> trials, IEnumerable<LabPair> pairs, IEnumerable<LabComboResult>? combos = null)
    {
        _builds = [.. trials.Select(t =>
        {
            LabBuild b = lab.Setup.Builds.First(x => x.Id == t.Build);
            // Small measured numbers are mostly noise: pull each toward 0 by how sure it is.
            static double Shrunk(LabEffect e) => e.Value * (e.Value * e.Value / (e.Value * e.Value + e.Error * e.Error));
            return (Tags(lab.Content, b.Weapons.Select(w => w.Split('@')[0])),
                t.Items.Concat(t.Mutations).ToDictionary(e => e.Id, Shrunk),
                t.Stacks.ToDictionary(e => e.Id, Shrunk),
                Math.Max(0.02, t.Damage20.Value) / SimMath.Log(1.2));
        })];
        _combos = [.. (combos ?? []).Where(c => c.Extra > 2 * c.Error)];
        foreach (LabPair p in pairs.Where(p => Math.Abs(p.Z) >= 2.5)) _pairs[(p.A, p.B)] = p.Extra;
    }

    private static Dictionary<string, double> Tags(ContentSet content, IEnumerable<string> weapons)
    {
        var tags = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (string id in weapons)
            foreach (string t in content.Weapon(id).Tags)
                if (t.StartsWith("mode:", StringComparison.Ordinal) || t.StartsWith("family:", StringComparison.Ordinal) || t.StartsWith("element:", StringComparison.Ordinal))
                    tags[t] = tags.GetValueOrDefault(t) + 1;
        return tags;
    }

    private double[] Likeness(World w, int p)
    {
        Dictionary<string, double> mine = Tags(w.Content, Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.WeaponId(p, i)));
        double Norm(Dictionary<string, double> a) => SimMath.Sqrt(a.Values.Sum(v => v * v)) + 1e-9;
        double[] like = [.. _builds.Select(b => SimMath.Pow(b.Tags.Sum(t => t.Value * mine.GetValueOrDefault(t.Key)) / Norm(b.Tags) / Norm(mine), 4) + 1e-3)];
        double sum = like.Sum();
        return [.. like.Select(x => x / sum)];
    }

    /// <summary>What a card adds to this player's build now (0.05 = enemies about 5% tougher handled).</summary>
    public double Worth(World w, int p, string id)
    {
        double[] like = Likeness(w, p);
        bool owned = w.Items(p).Contains(id);
        double v = 0;
        for (int i = 0; i < _builds.Length; i++)
            v += like[i] * (owned && _builds[i].Repeat.TryGetValue(id, out double r) ? r : _builds[i].Worth.GetValueOrDefault(id));
        // A family chip is only worth something with a weapon of the family.
        if (id.StartsWith("item/", StringComparison.Ordinal) && w.Fits(p, w.Content.Item(id).Modifiers, w.Content.Item(id).Effects, null).Exists(x => x.Kind == PairingKind.FitsNone)) v = Math.Min(v, 0);
        return v + Extra(w, p, id);
    }

    /// <summary>What confirmed combos add with what is already owned: a pair at once, a designed set piece by piece from its second part.</summary>
    public double Extra(World w, int p, string id)
    {
        double v = 0;
        foreach (string other in w.Items(p).Concat(w.Mutations(p)).Distinct())
            v += _pairs.GetValueOrDefault((id, other)) + _pairs.GetValueOrDefault((other, id));
        foreach (LabComboResult c in _combos)
        {
            if (!c.Alone.Any(a => a.Id.Split('+').Contains(id)) || w.Items(p).Contains(id)) continue;
            if (c.Alone.Any(a => !a.Id.Split('+').Contains(id) && a.Id.Split('+').All(x => w.Items(p).Contains(x) || w.Mutations(p).Contains(x)))) v += c.Extra / (c.Alone.Length - 1);
        }
        return v;
    }

    /// <summary>What raising total damage from <paramref name="from"/> to <paramref name="to"/> is worth.</summary>
    public double Damage(World w, int p, double from, double to)
    {
        double[] like = Likeness(w, p);
        return _builds.Select((b, i) => like[i] * b.Damage).Sum() * SimMath.Log(Math.Max(to, 1) / Math.Max(from, 1));
    }
}

/// <summary>
/// <c>lab-shopper</c>: buys like a player who knows roughly what things do. Values every card with <see cref="LabValues"/>
/// (weapons by the damage they add), sees each with some error, and prefers good value for the price.
/// </summary>
public sealed class LabShopperPolicy(LabValues values, float misjudge = 0.35f) : BuildPolicy
{
    public override string Id => "lab-shopper";
    protected override bool TakesFusions => true;

    /// <summary>Below this a card isn't worth a click.</summary>
    public const double Useful = 0.008;

    private static double Dps(World w, int p, int skip = -1)
    {
        double sum = 0;
        for (int i = 0; i < w.WeaponCount(p); i++) if (i != skip) sum += w.EstimateDps(p, w.WeaponId(p, i), w.WeaponAt(p, i).Tier);
        return sum;
    }

    /// <summary>The card's true worth to the build (no misjudging). Null: it can't be used at all.</summary>
    public double? Worth(World w, int p, ShopOffer o)
    {
        if (o.Kind == ShopOfferKind.Item) return values.Worth(w, p, o.Id);
        if (w.WhyCannotHold(p, o.Id) != null) return null;
        double have = Dps(w, p);
        bool twin = IsTwin(w, p, o);
        double add = twin ? w.EstimateDps(p, o.Id, o.Tier + 1) - w.EstimateDps(p, o.Id, o.Tier) : w.EstimateDps(p, o.Id, o.Tier);
        if (!twin && w.WeaponCount(p) >= w.WeaponSlotCount(p))
        {
            if (w.CanPlaceWeapon(p, o.Id, o.Tier)) return 0.04; // feeds an Evolved weapon or fuses with a held one
            double worst = Enumerable.Range(0, w.WeaponCount(p)).Min(i => w.EstimateDps(p, w.WeaponId(p, i), w.WeaponAt(p, i).Tier));
            add -= worst;
        }
        return add <= 0 ? 0 : values.Damage(w, p, have, have + add);
    }

    protected override float? CardValue(BotTurn t, int index, ShopOffer o)
    {
        if (Worth(t.World, t.Slot, o) is not double worth) return null;
        // The same card looks the same all break long; the error differs per run, wave and card.
        ulong salt = 0x5B0Bul ^ (ulong)StringHash(o.Id);
        float roll = BotProfile.Draw(t.World.Setup.Seed, t.Slot, salt, (t.World.Run?.WaveIndex ?? 0) * 8 + o.Tier) + BotProfile.Draw(t.World.Setup.Seed, t.Slot, salt + 1, (t.World.Run?.WaveIndex ?? 0) * 8 + o.Tier) - 1f;
        double seen = worth * (1 + 2.4 * misjudge * roll);
        return seen < Useful ? null : (float)(seen / SimMath.Pow(Math.Max(1, o.Price), 0.7) * 1000);
    }

    protected override float HeldValue(BotTurn t, int index)
    {
        World w = t.World;
        double all = Dps(w, t.Slot), rest = Dps(w, t.Slot, index);
        return (float)(values.Damage(w, t.Slot, rest, all) / SimMath.Pow(w.WeaponPrice(w.WeaponAt(t.Slot, index).Tier), 0.7) * 1000);
    }

    protected override float PickScore(BotTurn t, PickOffer offer, int i) => offer.Kind == PickKind.Stat
        ? base.PickScore(t, offer, i)
        : (float)(values.Worth(t.World, t.Slot, offer.Cards[i].Id) * 1000) + (t.World.ReplacedBy(t.Slot, offer.Cards[i].Id) != null ? -40f : 0f);

    private static int StringHash(string s) { int h = 17; foreach (char c in s) h = h * 31 + c; return h; }
}

/// <summary>One player's visit to one shop.</summary>
/// <param name="Good">Cards worth buying that they could use and afford when it opened.</param>
/// <param name="Close">Of those, cards worth at least 60% of the best for the price: 2 or more is a real choice.</param>
/// <param name="Clicks">Things bought that make a confirmed combo with something already owned.</param>
public sealed record LabVisit(ulong Seed, int Slot, int Wave, int MoneyIn, int MoneyOut, int Good, int Close, string[] Offered, string[] Affordable, string[] Bought, double Gain, int Clicks)
{
    /// <summary>How close to a fusion the player was when the shop opened (<see cref="LabShop.FusionStep"/>).</summary>
    public int Fusion { get; init; }
}

/// <summary>One player's whole run.</summary>
/// <param name="TopSource">Share of damage from the strongest weapon.</param>
public sealed record LabRunRow(ulong Seed, int Slot, bool Won, int Waves, string[] Items, string[] Weapons, double TopSource, double[] DpsByWave, double[] HpLostShareByWave)
{
    /// <summary>The most pieces of one combo theme held at the end (items and mutations; at least one item).</summary>
    public int ComboPieces { get; init; }
    /// <summary>The waves played, in order, and how long each took (seconds).</summary>
    public string[] WaveIds { get; init; } = [];
    public double[] SecondsByWave { get; init; } = [];
    /// <summary>How close to a fusion the player ended (<see cref="LabShop.FusionStep"/>).</summary>
    public int Fusion { get; init; }
}

public sealed record LabShopResult(int Players, int Seeds, string Profile, LabVisit[] Visits, LabRunRow[] Runs);

/// <summary>Whole Biome 1 runs with the shopper: does the pool give real choices, a use for money and builds that differ?</summary>
public static class LabShop
{
    /// <summary>
    /// How far a player is on the way to a fusion: 0 no two weapons that fuse, 1 a pair below the tier gate, 2 one of them at
    /// the gate, 3 ready but for the fee (both at the gate, or a partner card at the gate in the shop), 4 can pay too, 5 fused.
    /// </summary>
    public static int FusionStep(World w, int p)
    {
        int gate = w.Content.Shop.FusionMinTier, step = 0, fee = w.FusionFee(p);
        for (int a = 0; a < w.WeaponCount(p); a++)
        {
            if (w.Content.RecipeByResult(w.WeaponId(p, a)) != null) return 5;
            for (int b = a + 1; b < w.WeaponCount(p); b++)
            {
                if (w.RecipeFor(p, a, b) == null) continue;
                int ready = (w.WeaponAt(p, a).Tier >= gate ? 1 : 0) + (w.WeaponAt(p, b).Tier >= gate ? 1 : 0);
                step = Math.Max(step, 1 + ready + (ready == 2 && w.Currency(p) >= fee ? 1 : 0));
            }
        }
        for (int i = 0; i < w.ShopOffers(p).Length; i++)
            if (w.ShopFusePartner(p, i) >= 0) step = Math.Max(step, w.Currency(p) >= fee + w.ShopOffers(p)[i]!.Value.Price ? 4 : 3);
        return step;
    }

    private sealed class Watch(LabShopperPolicy inner, ConcurrentBag<LabVisit> visits, LabValues values) : IBotPolicy
    {
        private readonly ConcurrentDictionary<(World, int), (int Wave, LabVisit Visit)> _open = new();
        public string Id => inner.Id;
        public bool Answers => inner.Answers;
        public void Answer(BotTurn turn) => inner.Answer(turn);

        public bool Act(BotTurn t)
        {
            World w = t.World;
            int p = t.Slot;
            if (w.IsPrepBreak) return inner.Act(t);
            int wave = w.SlotOutcomes.Count(x => x.Ticks > 0);
            string[] before = [.. w.Items(p)];
            var weaponsBefore = (t.Log ?? []).Where(kv => kv.Key.StartsWith("buy weapon/", StringComparison.Ordinal)).ToDictionary();
            if (!_open.TryGetValue((w, p), out var o) || o.Wave != wave)
            {
                var offers = w.ShopOffers(p).ToArray().Where(x => x != null).Select(x => x!.Value).ToArray();
                var worth = offers.Select(x => (Card: x, Worth: inner.Worth(w, p, x) ?? 0)).Where(x => x.Worth >= LabShopperPolicy.Useful && x.Card.Price <= w.Currency(p)).ToArray();
                double Score((ShopOffer Card, double Worth) x) => x.Worth / SimMath.Pow(Math.Max(1, x.Card.Price), 0.7);
                double best = worth.Length > 0 ? worth.Max(Score) : 0;
                o = (wave, new LabVisit(w.Setup.Seed, p, wave, w.Currency(p), 0, worth.Length, worth.Count(x => Score(x) >= 0.6 * best),
                    [.. offers.Select(x => x.Id)], [.. offers.Where(x => x.Price <= w.Currency(p)).Select(x => x.Id)], [], 0, 0) { Fusion = FusionStep(w, p) });
            }
            // Value things before they are owned.
            var held = w.Items(p).Concat(w.Mutations(p)).ToHashSet();
            var price = w.Content.ItemList.Where(i => i.Price > 0).ToDictionary(i => i.Id, i => (Worth: values.Worth(w, p, i.Id), Click: values.Extra(w, p, i.Id) > 0));
            bool done = inner.Act(t);
            var bought = w.Items(p).Skip(before.Length).ToArray();
            string[] guns = [.. (t.Log ?? []).Where(kv => kv.Key.StartsWith("buy weapon/", StringComparison.Ordinal) && kv.Value > weaponsBefore.GetValueOrDefault(kv.Key)).Select(kv => kv.Key[4..])];
            LabVisit v = o.Visit with
            {
                MoneyOut = w.Currency(p), Bought = [.. o.Visit.Bought, .. bought, .. guns],
                Gain = o.Visit.Gain + bought.Sum(b => price.TryGetValue(b, out var x) ? x.Worth : 0), Clicks = o.Visit.Clicks + bought.Count(b => price.TryGetValue(b, out var x) && x.Click),
            };
            _open[(w, p)] = (wave, v);
            if (done) visits.Add(v);
            return done;
        }
    }

    public static LabShopResult Run(ItemLab lab, LabValues values, int seeds, string profile, string character, string[]? available = null, string run = "run/biome-1")
    {
        var visits = new ConcurrentBag<LabVisit>();
        var rows = new ConcurrentBag<LabRunRow>();
        string id = "lab-shopper-" + Guid.NewGuid().ToString("N")[..8];
        BotPolicies.Register(new Named(id, new Watch(new LabShopperPolicy(values), visits, values)));
        var options = new BotRunOptions
        {
            Seeds = seeds, Players = lab.Players, Run = run, Character = character, Policies = [.. Enumerable.Repeat(id, lab.Players)],
            Profile = BotProfile.With(BotProfile.ByName(profile), "DashChance=0.35,BrawlShare=0.5,ShopSlips=0"), Jobs = lab.Jobs, BudgetMsPerTick = 1e9, Available = available,
            Observer = session => new RunWatch(session.World, rows).Step,
        };
        BotRunSummary s = BotRunner.Run(lab.Content, options);
        if (s.Runs.FirstOrDefault(r => r.Crashed) is BotRunResult bad) throw new InvalidOperationException($"seed {bad.Seed} crashed: {bad.Error}");
        return new LabShopResult(lab.Players, seeds, profile, [.. visits.OrderBy(v => v.Seed).ThenBy(v => v.Slot).ThenBy(v => v.Wave)], [.. rows.OrderBy(r => r.Seed).ThenBy(r => r.Slot)]);
    }

    private sealed class Named(string id, IBotPolicy inner) : IBotPolicy
    {
        public string Id => id;
        public bool Answers => inner.Answers;
        public void Answer(BotTurn turn) => inner.Answer(turn);
        public bool Act(BotTurn turn) => inner.Act(turn);
    }

    /// <summary>Damage by weapon and by wave, written down when the run ends.</summary>
    private sealed class RunWatch(World w, ConcurrentBag<LabRunRow> rows)
    {
        private readonly Dictionary<int, double>[] _by = [[], [], [], []];
        private readonly Dictionary<int, (double Dealt, double Lost, int Ticks)>[] _waves = [[], [], [], []];
        private readonly SortedDictionary<int, string> _ids = [];
        private bool _done;

        public void Step()
        {
            if (_done) return;
            int wave = w.SlotOutcomes.Count(x => x.Ticks > 0);
            bool fighting = w.Run?.Phase == RunPhase.Wave;
            if (fighting && !_ids.ContainsKey(wave) && w.Wave is WaveView v) _ids[wave] = v.Id;
            for (int p = 0; p < w.Setup.PlayerCount && fighting; p++)
            {
                var a = _waves[p].GetValueOrDefault(wave);
                _waves[p][wave] = (a.Dealt, a.Lost, a.Ticks + 1);
            }
            foreach (SimEvent e in w.Events)
            {
                if (e.Owner < 0 || e.Owner >= w.Setup.PlayerCount) continue;
                var a = _waves[e.Owner].GetValueOrDefault(wave);
                if (e.Type is SimEventType.Hit or SimEventType.StatusTick)
                {
                    _by[e.Owner][e.Weapon] = _by[e.Owner].GetValueOrDefault(e.Weapon) + e.Amount;
                    if (fighting) _waves[e.Owner][wave] = (a.Dealt + e.Amount, a.Lost, a.Ticks);
                }
                else if (e.Type == SimEventType.PlayerHurt && fighting) _waves[e.Owner][wave] = (a.Dealt, a.Lost + e.Amount / w.MaxHp(e.Owner), a.Ticks);
            }
            if (w.Run?.Phase is not (RunPhase.Won or RunPhase.Lost)) return;
            _done = true;
            for (int p = 0; p < w.Setup.PlayerCount; p++)
            {
                double all = _by[p].Values.Sum();
                rows.Add(new LabRunRow(w.Setup.Seed, p, w.Run?.Phase == RunPhase.Won, w.SlotOutcomes.Count(x => x.Result == SlotResult.Cleared), [.. w.Items(p)],
                    [.. Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.WeaponId(p, i))], all > 0 ? _by[p].Values.Max() / all : 0,
                    [.. _waves[p].OrderBy(x => x.Key).Select(x => x.Value.Dealt / Math.Max(1, x.Value.Ticks) * SimConstants.TickRate)], [.. _waves[p].OrderBy(x => x.Key).Select(x => x.Value.Lost)]) { ComboPieces = w.Content.Links.Select(l => w.LinkPieces(p, l.Id)).DefaultIfEmpty(0).Max(), Fusion = FusionStep(w, p),
                    WaveIds = [.. _ids.Values], SecondsByWave = [.. _waves[p].OrderBy(x => x.Key).Select(x => x.Value.Ticks / (double)SimConstants.TickRate)] });
            }
        }
    }
}
