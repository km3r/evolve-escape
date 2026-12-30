using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// Items and count modifiers (M2 Issue 9; items/*.md, interactions.md §10.5): owned items (unique ones are offered
/// once), modifiers that scale with a live count ("+10% damage per empty weapon slot"), the fusion-fee stat, the
/// recipe reveal, and the player-side hooks rule items use (wave-end currency, bounce hits).
/// </summary>
public sealed partial class World
{
    /// <summary>Count sources by ID: what a <c>perCount</c> modifier multiplies by. New counts register here.</summary>
    public static readonly IReadOnlyDictionary<string, Func<World, int, int>> CountSources = new Dictionary<string, Func<World, int, int>>
    {
        // Empty weapon slots (Minimalist Kit); at most slots − 1, since you always hold a weapon.
        ["count/empty-weapon-slots"] = (w, p) => Math.Clamp(w._weaponSlots[p] - w._loadout[p].Count, 0, Math.Max(0, w._weaponSlots[p] - 1)),
        // Distinct strains with at least one held mutation (Adaptive Cortex Serum).
        ["count/strains-held"] = (w, p) =>
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in w._mutations[p]) seen.Add(w._content.Mutation(id).Strain);
            return seen.Count;
        },
        // Implants installed (at most one per body slot).
        ["count/implants-held"] = (w, p) => w._mutations[p].FindAll(id => w._content.Mutation(id).Kind == MutationKind.Implant).Count,
        // Weapons of the family the player holds most of (a hybrid counts for both its families).
        ["count/matched-weapons"] = (w, p) => w.TagCounts(p, "family:").Values.DefaultIfEmpty(0).Max(),
        // Different elements on the player's weapons, fills included.
        ["count/elements-held"] = (w, p) => w.TagCounts(p, "element:").Count,
        // Armor, short boosts included, so holders are re-checked every tick too. Counted last, after the rest of the refresh.
        [ArmorHeld] = (w, p) => w._content.Stats.ByRole(StatRole.Armor) is StatDef a ? Math.Max(0, (int)(w.PlayerStat(p, a).Value + 0.001f)) : 0,
        // Unspent currency. It changes during a wave, so holders are re-checked every tick (RefreshLiveCounts).
        [CurrencyHeld] = (w, p) => w._currency[p],
        // Enemies within 6 u (Antivenom Sac, Incubator: the corroded ones, by the modifier's own status). Re-checked every tick for holders.
        [EnemiesNear] = (w, p) => w.CountNear(p, null),
        // Drones out, small ones and weapons alike, and the player's level (Hive, Swarm Host). Re-checked every tick too.
        [DronesOut] = (w, p) => w.DroneCount(p),
        [LevelHeld] = (w, p) => w._level[p],
    };

    private const string CurrencyHeld = "count/currency-held", ArmorHeld = "count/armor";

    /// <summary>The currency the live counts were last computed for (-1 = the player has none that read it).</summary>
    private readonly int[] _countedCurrency = [-1, -1, -1, -1];

    /// <summary>How many held weapons carry each tag of a namespace.</summary>
    private Dictionary<string, int> TagCounts(int slot, string prefix)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (WeaponSlot held in _loadout[slot])
            foreach (string tag in EffectiveTags(slot, held.Weapon))
                if (tag.StartsWith(prefix, StringComparison.Ordinal)) counts[tag] = counts.GetValueOrDefault(tag) + 1;
        return counts;
    }

    /// <summary>The armor the live counts were last computed for (-1 = the player has none that read it).</summary>
    private readonly int[] _countedArmor = [-1, -1, -1, -1];

    private readonly List<string>[] _ownedItems = [[], [], [], []];
    private readonly List<ModifierDef>[] _countMods = [[], [], [], []];

    /// <summary>The player's items in purchase order.</summary>
    public IReadOnlyList<string> Items(int slot) => _ownedItems[slot];

    /// <summary>True if an owned item reveals exact fusion partners for the player's weapons (Recipe Scanner).</summary>
    public bool RevealsRecipes(int slot)
    {
        foreach (string id in _ownedItems[slot])
            if (_content.Item(id).RevealsRecipes) return true;
        return false;
    }

    /// <summary>Recompute the modifiers that scale with a live count, from the player's items and mutations.</summary>
    internal void RefreshCountModifiers(int slot)
    {
        foreach (ModifierDef m in _countMods[slot]) _modifiers[slot].Remove(m);
        _countMods[slot].Clear();
        _countedCurrency[slot] = _countedArmor[slot] = _countedNear[slot] = -1;
        void Add(CountModifierDef[] defs, bool armor = false)
        {
            foreach (CountModifierDef c in defs)
            {
                if (c.Count == ArmorHeld != armor) continue;
                int n = CountFor(slot, c);
                if (c.Count == CurrencyHeld) _countedCurrency[slot] = _currency[slot];
                if (armor) _countedArmor[slot] = n;
                if (IsNearby(c.Count)) _countedNear[slot] = NearKey(slot);
                if (c.Max > 0) n = Math.Min(n, c.Max);
                if (n <= 0) continue;
                var mod = new ModifierDef { Stat = c.Stat, Op = c.Op, Value = c.ValuePer * n, Filter = c.Filter };
                _countMods[slot].Add(mod);
                _modifiers[slot].Add(mod);
            }
        }
        foreach (WeaponSlot held in _loadout[slot])
            foreach (ModifierDef m in _content.WeaponList[held.Weapon].WhileHeld)
            {
                var mod = m with { }; // its own instance: two copies of a weapon add up and come off one at a time
                _countMods[slot].Add(mod);
                _modifiers[slot].Add(mod);
            }
        if (_character[slot] >= 0) Add(_content.CharacterList[_character[slot]].CountModifiers);
        foreach (string id in _ownedItems[slot]) Add(_content.Item(id).CountModifiers);
        foreach (string id in _mutations[slot]) Add(_content.Mutation(id).CountModifiers);
        foreach (string id in _ownedItems[slot]) Add(_content.Item(id).CountModifiers, armor: true);
        foreach (string id in _mutations[slot]) Add(_content.Mutation(id).CountModifiers, armor: true);
    }

    /// <summary>Counts that move during a wave (currency held, armor): recompute a holder's when the value changed.</summary>
    private void RefreshLiveCounts()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_countedCurrency[p] >= 0 && _countedCurrency[p] != _currency[p] || _countedArmor[p] >= 0 && _countedArmor[p] != CountSources[ArmorHeld](this, p)
                || _countedNear[p] >= 0 && _countedNear[p] != NearKey(p)) RefreshCountModifiers(p);
        TickDrones(); // the drones stat may just have changed
        TickLinks();
    }

    /// <summary>An item's shop price for this player this wave: inflation, then its rise per copy owned.</summary>
    public int ItemPrice(int slot, ItemDef item)
    {
        float price = item.Price;
        if (item.PriceRisePerCopy > 0f)
            foreach (string id in _ownedItems[slot])
                if (id == item.Id) price *= 1f + item.PriceRisePerCopy;
        return Inflate(price);
    }

    /// <summary>Wave end, step 5 (core-loop.md): <c>trigger:on-wave-end</c> effects for every player, resolved now.</summary>
    private void RaiseWaveEndEffects()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) _queue.RaiseRoot(new EffectEvent(EngineTags.OnWaveEnd, 0, p, -1, -1, _x[p], _y[p], 0f, 1f));
        _queue.Process(_runner.Handle); // the break is frozen, so resolve them before it opens
    }

    /// <summary>
    /// A bounce (Ricochet Rounds): a follow-up hit on the nearest other enemy within range of the event's target. With more
    /// <paramref name="jumps"/> it goes on from there, to an enemy it hasn't hit yet; <paramref name="drag"/> then pulls them all toward the first.
    /// </summary>
    internal bool BounceHit(in EffectEvent cause, float range, float share, int jumps = 1, float drag = 0f)
    {
        if (!_enemyIndexById.TryGetValue(cause.Target, out int from)) return false;
        Span<int> struck = stackalloc int[jumps + 1];
        struck[0] = cause.Target;
        (float x, float y) = (_enemies[from].X, _enemies[from].Y);
        int hit = 0;
        while (hit < jumps && (from = BounceTo(cause, _enemies[from], struck[..(hit + 1)], range, share)) >= 0) struck[++hit] = _enemies[from].Id;
        for (int j = 1; j <= hit && drag > 0f; j++) PullEnemy(_enemyIndexById[struck[j]], x, y, drag, 0.9f);
        return hit > 0;
    }

    /// <summary>One jump from an enemy to the nearest not in <paramref name="struck"/>; its index, or -1.</summary>
    private int BounceTo(in EffectEvent cause, in EnemyState src, ReadOnlySpan<int> struck, float range, float share)
    {
        int best = -1;
        float bestD2 = range * range;
        for (int i = 0; i < _enemies.Count; i++)
        {
            EnemyState e = _enemies[i];
            if (e.Away || struck.Contains(e.Id)) continue;
            float dx = e.X - src.X, dy = e.Y - src.Y, d2 = dx * dx + dy * dy;
            if (d2 <= bestD2 && _arena.ShotClear(src.X, src.Y, e.X, e.Y))
            {
                bestD2 = d2;
                best = i;
            }
        }
        if (best < 0) return -1;
        EnemyState to = _enemies[best];
        int status = -1;
        if (cause.Source >= 0 && cause.Weapon >= 0 && WeaponElement(cause.Source, cause.Weapon) is ElementDef { Status: string st }) status = _content.StatusIndex(st);
        _queue.RaiseFollowUp(cause, cause with
        {
            Target = to.Id, X = to.X, Y = to.Y, Amount = cause.Amount * share, ProcCoefficient = cause.ProcCoefficient * 0.5f,
            FollowUpDamage = cause.Amount * share, FollowUpStatus = status,
        });
        _events.Add(new SimEvent(SimEventType.Attack, cause.Source, to.Id, src.X, src.Y, 0f, cause.Weapon, to.X, to.Y));
        return best;
    }

    private void MixItemHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _ownedItems[p].Count);
            foreach (string id in _ownedItems[p]) StateHash.Mix(ref h, id);
        }
    }
}
