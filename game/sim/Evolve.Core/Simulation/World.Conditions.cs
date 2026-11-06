using System;
using System.Collections.Generic;
using Evolve.Core.Content;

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
        if (when.TriggerAimed != null) return false; // reaction-time only (ReactionDamageBonus)
        return HoldsNow(slot, when);
    }

    private bool HoldsNow(int slot, ModifierConditionDef when)
    {
        if (when.Aimed is bool aimed && aimed != (_aim[slot] != AimState.Fallback)) return false;
        float frac = _hp[slot] / MathF.Max(1f, MaxHpBase(slot));
        if (when.HpAbove is float above && !(frac > above)) return false;
        if (when.HpAtOrBelow is float below && !(frac <= below)) return false;
        return true;
    }

    /// <summary>Max HP without conditional modifiers (so an HP condition can't depend on itself).</summary>
    private float MaxHpBase(int slot)
    {
        StatDef? stat = _content.Stats.ByRole(StatRole.MaxHp);
        if (stat == null) return 100f;
        var plain = new List<ModifierDef>(_modifiers[slot]);
        foreach (ModifierDef m in _condActive[slot]) plain.Remove(m);
        return Stats.StatEvaluator.Evaluate(stat, plain, []).Value;
    }

    /// <summary>Swap in the conditional modifiers whose condition holds now.</summary>
    internal void TickConditionals(int slot)
    {
        if (_condSources[slot].Count == 0 && _condActive[slot].Count == 0) return;
        foreach (ModifierDef m in _condActive[slot]) _modifiers[slot].Remove(m);
        _condActive[slot].Clear();
        foreach (ModifierDef m in _condSources[slot])
            if (Holds(slot, m.When!))
            {
                _condActive[slot].Add(m);
                _modifiers[slot].Add(m);
            }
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
        return Stats.StatEvaluator.Evaluate(stat, extra ?? _modifiers[slot], []).Value;
    }

    /// <summary>A player's value for a stat found by role (0 when the registry has no such stat).</summary>
    internal float RoleStat(int slot, StatRole role) =>
        slot >= 0 && _content.Stats.ByRole(role) is StatDef s ? PlayerStat(slot, s).Value : 0f;
}
