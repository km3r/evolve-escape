using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// What Pyro, Toxin and their characters read and do (Q-220): the status an effect needs on its target, effects that
/// run once per enemy, copying a status to neighbours, healing, and the live count of corroded enemies near a player.
/// </summary>
public sealed partial class World
{
    private const string EnemiesNear = "count/enemies-near";
    /// <summary>How near counts for <c>count/enemies-near</c>, in units.</summary>
    public const float NearRadius = 6f;

    /// <summary>The <see cref="NearKey"/> the live counts were last computed for (-1 = the player has none that read it).</summary>
    private readonly int[] _countedNear = [-1, -1, -1, -1];

    /// <summary>Enemies each player's once-per-enemy effects already ran on this wave: effect key, then enemy.</summary>
    private readonly SortedSet<long>[] _fxOnce = [new(), new(), new(), new()];

    /// <summary>Every nearby count the player's items and mutations read, as one number: it moves when any of them does.</summary>
    private int NearKey(int slot)
    {
        int key = 17;
        void Add(CountModifierDef[] defs)
        {
            foreach (CountModifierDef c in defs)
                if (c.Count == EnemiesNear) key = (key * 1009 + CountNear(slot, c.Status)) & 0x3fffffff;
        }
        foreach (string id in _ownedItems[slot]) Add(_content.Item(id).CountModifiers);
        foreach (string id in _mutations[slot]) Add(_content.Mutation(id).CountModifiers);
        return key;
    }

    /// <summary>Enemies within <see cref="NearRadius"/> of a player, all or those with one status.</summary>
    private int CountNear(int slot, string? statusId)
    {
        int n = 0, status = statusId != null ? _content.StatusIndex(statusId) : -1;
        foreach (EnemyState e in _enemies)
        {
            if (e.Dead || e.Away || statusId != null && !HasStatus(e, status)) continue;
            float dx = e.X - _x[slot], dy = e.Y - _y[slot];
            if (dx * dx + dy * dy <= NearRadius * NearRadius) n++;
        }
        return n;
    }

    /// <summary>The effect's status and once-per-enemy conditions (the event's target, dead or alive this tick).</summary>
    private bool TargetAllows(CompiledEffect fx, in EffectEvent ev)
    {
        if (fx.TargetStatus is string id && !(_enemyIndexById.TryGetValue(ev.Target, out int i) && HasStatus(_enemies[i], _content.StatusIndex(id)))) return false;
        return !fx.OncePerTarget || ev.Target >= 0 && _fxOnce[ev.Source].Add(((long)fx.Key << 32) | (uint)ev.Target);
    }

    /// <summary>verb/spread-status.</summary>
    internal int SpreadStatus(in EffectEvent cause, string statusId, int count, float radius, int stacks)
    {
        int status = _content.StatusIndex(statusId);
        if (!_enemyIndexById.TryGetValue(cause.Target, out int from)) return 0;
        if (stacks <= 0)
        {
            if (!HasStatus(_enemies[from], status)) return 0;
            stacks = _enemies[from].Statuses![status]!.StackList.Count;
        }
        var near = new List<(float D2, int Id)>();
        foreach (EnemyState e in _enemies)
        {
            if (e.Dead || e.Away || e.Id == cause.Target || IsObjectiveTarget(e) || Immune(e)) continue;
            float dx = e.X - cause.X, dy = e.Y - cause.Y, d2 = dx * dx + dy * dy;
            if (d2 <= radius * radius) near.Add((d2, e.Id));
        }
        near.Sort((a, b) => a.D2 != b.D2 ? a.D2.CompareTo(b.D2) : a.Id.CompareTo(b.Id));
        int n = 0;
        for (int i = 0; i < near.Count && n < count; i++)
            if (ApplyStatus(near[i].Id, status, cause.Source, stacks, cause.Weapon, null, canReact: false)) n++;
        return n;
    }

    /// <summary>verb/heal: a player who is up gains HP, never past their max.</summary>
    internal float HealPlayer(int slot, float amount)
    {
        if (slot < 0 || slot >= SimConstants.MaxPlayers || !_active[slot] || _out[slot] || amount <= 0f) return 0f;
        float gain = MathF.Min(amount, MathF.Max(0f, MaxHp(slot) - _hp[slot]));
        _hp[slot] += gain;
        return gain;
    }

    /// <summary>Only for players with a once-per-enemy effect, so nothing else's hash moves.</summary>
    private void MixInfectionHash(ref ulong h)
    {
        foreach (SortedSet<long> seen in _fxOnce)
            foreach (long key in seen) { StateHash.Mix(ref h, (int)(key >> 32)); StateHash.Mix(ref h, (int)key); }
    }
}
