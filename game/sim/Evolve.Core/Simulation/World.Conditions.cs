using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// Conditional modifiers (M2 pending piece; interactions.md §10.5): a modifier with <c>when</c> applies only while its
/// condition holds — aimed by hand (aiming, grace or focus, never fallback), or the owner's HP above / at-or-below a
/// share. They're re-checked every tick before weapons fire, so stat reads during the tick see the current state.
/// </summary>
public sealed partial class World
{
    private readonly List<ModifierDef>[] _condSources = [[], [], [], []];
    private readonly List<ModifierDef>[] _condActive = [[], [], [], []];

    /// <summary>Add data modifiers to a player: plain ones now, conditional ones to the checked list.</summary>
    internal void AddModifiers(int slot, IEnumerable<ModifierDef> mods)
    {
        foreach (ModifierDef m in mods)
            if (m.When != null) _condSources[slot].Add(m);
            else _modifiers[slot].Add(m);
        TickConditionals(slot);
    }

    /// <summary>Something pays this player for keeping their hands off the aim (bots with only auto weapons then don't aim).</summary>
    internal bool GainsHandsOff(int slot) => _condSources[slot].Exists(m => m.When!.HandsOff == true);

    /// <summary>Remove one copy of each modifier (plain or conditional).</summary>
    internal void RemoveModifiers(int slot, IEnumerable<ModifierDef> mods)
    {
        foreach (ModifierDef m in mods)
            if (m.When != null) _condSources[slot].Remove(m);
            else _modifiers[slot].Remove(m);
        TickConditionals(slot);
    }

    private bool Holds(int slot, ModifierConditionDef when)
    {
        if (when.TriggerAimed != null || when.AtHit) return false; // known only at the reaction (ReactionDamageBonus) or the hit (AtHitModifiers)
        return HoldsNow(slot, when);
    }

    private bool HoldsNow(int slot, ModifierConditionDef when)
    {
        if (when.Aimed is bool aimed && aimed != (_aim[slot] != AimState.Fallback)) return false;
        if (when.HandsOff is bool off && off != (_aim[slot] == AimState.Fallback)) return false;
        if (when.HpAbove == null && when.HpAtOrBelow == null) return true;
        float frac = _hp[slot] / MathF.Max(1f, MaxHpBase(slot));
        if (when.HpAbove is float above && !(frac > above)) return false;
        if (when.HpAtOrBelow is float below && !(frac <= below)) return false;
        return true;
    }

    private readonly List<ModifierDef> _plainScratch = [];
    private readonly int[] _baseHpVersion = [-1, -1, -1, -1];
    private readonly float[] _baseHp = new float[SimConstants.MaxPlayers];
    /// <summary>The modifiers' version right after the last swap: unchanged = the active conditional ones are still its tail.</summary>
    private readonly int[] _condVersion = [-1, -1, -1, -1];

    /// <summary>Max HP without conditional modifiers (so an HP condition can't depend on itself).</summary>
    private float MaxHpBase(int slot)
    {
        StatDef? stat = _content.Stats.ByRole(StatRole.MaxHp);
        if (stat == null) return 100f;
        if (_baseHpVersion[slot] == _modifiers[slot].Version) return _baseHp[slot];
        List<ModifierDef> plain = _plainScratch;
        plain.Clear();
        plain.AddRange(_modifiers[slot]);
        foreach (ModifierDef m in _condActive[slot]) plain.Remove(m);
        _baseHpVersion[slot] = _modifiers[slot].Version;
        return _baseHp[slot] = Stats.StatEvaluator.Evaluate(stat, plain, []).Value;
    }

    /// <summary>True when a swap would put back exactly the list that is there: same modifiers, same order.</summary>
    private bool ConditionalsAreCurrent(int slot)
    {
        if (_condVersion[slot] != _modifiers[slot].Version) return false;
        List<ModifierDef> active = _condActive[slot];
        int at = 0;
        foreach (ModifierDef m in _condSources[slot])
            if (Holds(slot, m.When!) && (at >= active.Count || !ReferenceEquals(active[at++], m))) return false;
        return at == active.Count;
    }

    /// <summary>Swap in the conditional modifiers whose condition holds now.</summary>
    internal void TickConditionals(int slot)
    {
        if (_condSources[slot].Count == 0 && _condActive[slot].Count == 0) return;
        if (ConditionalsAreCurrent(slot)) return;
        foreach (ModifierDef m in _condActive[slot]) _modifiers[slot].Remove(m);
        _condActive[slot].Clear();
        foreach (ModifierDef m in _condSources[slot])
            if (Holds(slot, m.When!))
            {
                _condActive[slot].Add(m);
                _modifiers[slot].Add(m);
            }
        _condVersion[slot] = _modifiers[slot].Version;
    }

    private void TickAllConditionals()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) TickConditionals(p);
    }

    /// <summary>The reaction-damage pool for a reaction the player triggers: the plain pool plus <c>triggerAimed</c> modifiers that match.</summary>
    internal float ReactionDamageBonus(int slot, bool triggerAimed)
    {
        if (slot < 0 || slot >= SimConstants.MaxPlayers || _content.Stats.ByRole(StatRole.ReactionDamage) is not StatDef stat) return 0f;
        List<ModifierDef>? extra = null;
        foreach (ModifierDef m in _condSources[slot])
            if (m.When!.TriggerAimed is bool want && want == triggerAimed && HoldsNow(slot, m.When))
                (extra ??= new List<ModifierDef>(_modifiers[slot])).Add(m);
        return Stats.StatEvaluator.Evaluate(stat, (IReadOnlyList<ModifierDef>?)extra ?? _modifiers[slot], []).Value;
    }

    /// <summary>
    /// The modifiers a hit uses (G16, interactions.md §13.2): <c>when: { aimed }</c> reads the hit's origin flag, set when
    /// the shot fired and carried by projectiles, lobs, zones and mines, never the owner's live aim state. The live list
    /// already holds the aimed-conditionals that match the owner's current state, so when the hit's flag agrees it is
    /// returned as is (same list, same order); otherwise a copy swaps the aimed-conditionals to match the flag.
    /// </summary>
    internal IReadOnlyList<ModifierDef> HitModifiers(int owner, bool aimed)
    {
        Stats.ModifierList live = _modifiers[owner];
        List<ModifierDef> sources = _condSources[owner];
        if (sources.Count == 0) return live;
        List<ModifierDef>? copy = null;
        for (int i = 0; i < sources.Count; i++)
        {
            ModifierDef m = sources[i];
            if (m.When!.Aimed is not bool want || sources.IndexOf(m) != i) continue; // each distinct modifier once
            int have = 0, total = 0;
            foreach (ModifierDef x in _condActive[owner]) if (ReferenceEquals(x, m)) have++;
            foreach (ModifierDef x in sources) if (ReferenceEquals(x, m)) total++;
            ModifierConditionDef rest = m.When with { Aimed = null };
            int need = want == aimed && Holds(owner, rest) ? total : 0;
            if (need == have) continue;
            copy ??= new List<ModifierDef>(live);
            for (int k = have; k < need; k++) copy.Add(m);
            for (int k = need; k < have; k++) copy.Remove(m);
        }
        return copy ?? (IReadOnlyList<ModifierDef>)live;
    }

    /// <summary>Hits landed by each player's weapons (by weapon index), kept only while something counts them (<c>everyNthHit</c>).</summary>
    private readonly SortedDictionary<int, int>[] _hitCount = [new(), new(), new(), new()];

    /// <summary>
    /// <paramref name="mods"/> plus the player's hit-time bonuses that hold for this weapon hit (Q-193): their first on this
    /// enemy, every Nth of this weapon, a target with a status. Call once per landing hit: it counts it.
    /// </summary>
    private IReadOnlyList<ModifierDef> AtHitModifiers(int owner, int weapon, ref EnemyState e, bool aimed, IReadOnlyList<ModifierDef> mods)
    {
        List<ModifierDef>? copy = null;
        int count = 0;
        bool first = (e.HitBy & (1 << owner)) == 0, watched = false;
        foreach (ModifierDef m in _condSources[owner])
        {
            if (m.When is not { AtHit: true } when) continue;
            if (when.EveryNthHit is int nth)
            {
                if (count == 0) _hitCount[owner][weapon] = count = _hitCount[owner].GetValueOrDefault(weapon) + 1;
                if (count % nth != 0) continue;
            }
            if (when.FirstHit is bool wantFirst)
            {
                watched = true;
                if (wantFirst != first) continue;
            }
            if (when.TargetStatus is string id && !HasStatus(e, _content.StatusIndex(id))) continue;
            if (when.Aimed is bool want && want != aimed || !HoldsNow(owner, when with { Aimed = null })) continue; // the hit's own flag (G16)
            (copy ??= new List<ModifierDef>(mods)).Add(m);
        }
        if (watched) e.HitBy |= (byte)(1 << owner);
        return copy ?? mods;
    }

    private static bool HasStatus(in EnemyState e, int status) => status >= 0 && e.Statuses?[status] is StatusSlot s && s.StackList.Count > 0;

    /// <summary><c>trigger:on-pulse</c>: every half second of a running wave, for players up who have something that listens.</summary>
    private void RaisePulses()
    {
        if (_wave == null || _waveResult.Status != Encounters.ObjectiveStatus.Running || Tick % (SimConstants.TickRate / 2) != 0) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || _exited[p]) continue;
            foreach (CompiledEffect fx in _itemEffects[p])
                if (fx.Trigger == EngineTags.OnPulse)
                {
                    _queue.RaiseRoot(new Effects.EffectEvent(EngineTags.OnPulse, 0, p, -1, -1, _x[p], _y[p], 0f, 1f));
                    break;
                }
        }
    }

    /// <summary>The player moved this tick (not reeled in, pushed or standing).</summary>
    private bool IsMoving(int slot)
    {
        float dx = _x[slot] - _prevX[slot], dy = _y[slot] - _prevY[slot];
        return dx * dx + dy * dy > 1e-5f;
    }

    private void MixHitCountHash(ref ulong h)
    {
        foreach (SortedDictionary<int, int> counts in _hitCount)
            foreach ((int weapon, int n) in counts) { StateHash.Mix(ref h, weapon); StateHash.Mix(ref h, n); }
    }

    /// <summary>A player's value for a stat found by role (0 when the registry has no such stat).</summary>
    internal float RoleStat(int slot, StatRole role) =>
        slot >= 0 && _content.Stats.ByRole(role) is StatDef s ? PlayerStat(slot, s).Value : 0f;
}
