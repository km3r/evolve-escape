using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Stats;

namespace Evolve.Core.Simulation;

/// <summary>A timed, stacking stat modifier on a player (<c>verb/buff</c>): one modifier copy per stack.</summary>
internal sealed class PlayerBuff(string key, ModifierDef modifier)
{
    public string Key { get; } = key;
    public ModifierDef Modifier { get; } = modifier;
    public int Stacks;
    public int Until;
}

/// <summary>
/// Implants (M2 Issue 6; progression.md §3.1, §3.4): one per body slot. Taking an implant for a full slot needs a
/// confirm that lists what is lost; the replace removes the old implant's modifiers, effects, fills and buffs, and HP
/// clamps down (never up). Also the player-side effect hooks implants need: on-dash, on-hurt, area damage and buffs.
/// </summary>
public sealed partial class World
{
    private readonly List<PlayerBuff>[] _buffs = [[], [], [], []];

    /// <summary>The implant in a body slot (<c>slot:arms</c> …), or null.</summary>
    public string? ImplantIn(int slot, string bodySlot)
    {
        foreach (string id in _mutations[slot])
        {
            MutationDef m = _content.Mutation(id);
            if (m.Kind == MutationKind.Implant && m.Slot == bodySlot) return id;
        }
        return null;
    }

    /// <summary>The implant taking <paramref name="mutationId"/> would replace (same body slot), or null.</summary>
    public string? ReplacedBy(int slot, string mutationId)
    {
        MutationDef m = _content.Mutation(mutationId);
        return m.Kind == MutationKind.Implant ? ImplantIn(slot, m.Slot!) : null;
    }

    /// <summary>What replacing <paramref name="oldId"/> loses, for the confirm (progression.md §3.4).</summary>
    public IReadOnlyList<string> ReplaceLosses(int slot, string oldId)
    {
        MutationDef old = _content.Mutation(oldId);
        var lines = new List<string> { $"lose {old.Display}" };
        string strain = old.Strain["strain:".Length..];
        int count = StrainCount(slot, old.Strain);
        lines.Add($"{char.ToUpperInvariant(strain[0])}{strain[1..]} strain {count} → {count - 1}");
        foreach (string bonus in SetBonusesLostBy(slot, oldId)) lines.Add($"lose set bonus: {bonus}");
        foreach (ModifierDef mod in old.Modifiers)
            if (mod.Stat == _content.Stats.ByRole(StatRole.MaxHp)?.Id) lines.Add($"max HP {(mod.Value >= 0 ? "-" : "+")}{MathF.Abs(mod.Value):0.#}");
        if (old.Fill != null) lines.Add($"weapons filled by it lose {old.Fill.Element["element:".Length..]}");
        return lines;
    }

    /// <summary>Remove one copy of a mutation: its modifiers, effects, fill and buffs; HP clamps to the new max.</summary>
    public bool RemoveMutation(int slot, string mutationId)
    {
        if (!_mutations[slot].Remove(mutationId)) return false;
        MutationDef m = _content.Mutation(mutationId);
        foreach (ModifierDef mod in m.Modifiers) _modifiers[slot].Remove(mod);
        foreach (CompiledEffect fx in _content.MutationEffects(mutationId)) _itemEffects[slot].Remove(fx);
        if (_fills[slot].RemoveAll(f => f.Source == mutationId) > 0) RebuildFills(slot); // §3.3 rule 4: re-check the rest
        EndBuffs(slot, mutationId);
        RefreshSetBonuses(slot);
        RefreshCountModifiers(slot);
        _hp[slot] = MathF.Min(_hp[slot], MaxHp(slot)); // clamps down, never up (no free heal)
        return true;
    }

    /// <summary>Apply a buff stack (refreshing every stack) up to the cap.</summary>
    internal void BuffPlayer(int slot, string key, ModifierDef modifier, int frames, int maxStacks)
    {
        PlayerBuff? b = _buffs[slot].Find(x => x.Key == key);
        if (b == null) _buffs[slot].Add(b = new PlayerBuff(key, modifier));
        if (b.Stacks < maxStacks)
        {
            b.Stacks++;
            _modifiers[slot].Add(b.Modifier);
        }
        b.Until = Tick + frames;
    }

    private void EndBuffs(int slot, string key)
    {
        for (int i = _buffs[slot].Count - 1; i >= 0; i--)
        {
            PlayerBuff b = _buffs[slot][i];
            if (b.Key != key) continue;
            for (int s = 0; s < b.Stacks; s++) _modifiers[slot].Remove(b.Modifier);
            _buffs[slot].RemoveAt(i);
        }
    }

    private void TickBuffs()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            for (int i = _buffs[p].Count - 1; i >= 0; i--)
                if (Tick >= _buffs[p][i].Until) EndBuffs(p, _buffs[p][i].Key);
    }

    /// <summary>Area damage as follow-up hits (verb/area-damage): non-hit scaling by the owner's stats for the area's tags.</summary>
    internal int DamageArea(in EffectEvent cause, float x, float y, float radius, float damage, string[] tags, string? statusId)
    {
        int owner = cause.Source;
        float scaled = DamageFormula.ScaleNonHit(_content.Stats, _modifiers[owner], tags, damage);
        int status = statusId != null ? _content.StatusIndex(statusId) : -1;
        int hits = 0;
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyState e = enemies[i];
            if (e.Dead) continue;
            float dx = e.X - x, dy = e.Y - y, r = radius + EnemyRadius(e);
            if (dx * dx + dy * dy > r * r) continue;
            _queue.RaiseFollowUp(cause, cause with
            {
                Trigger = Triggers.OnHit, Weapon = -1, Target = e.Id, X = e.X, Y = e.Y, Amount = scaled,
                ProcCoefficient = 0.5f, FollowUpDamage = scaled, FollowUpStatus = status,
            });
            hits++;
        }
        return hits;
    }

    private void MixImplantHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            foreach (PlayerBuff b in _buffs[p])
            {
                StateHash.Mix(ref h, b.Key);
                StateHash.Mix(ref h, b.Stacks);
                StateHash.Mix(ref h, b.Until);
            }
    }
}
