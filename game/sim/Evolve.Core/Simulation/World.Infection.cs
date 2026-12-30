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
                if (IsNearby(c.Count)) key = (key * 1009 + CountFor(slot, c)) & 0x3fffffff;
        }
        if (_character[slot] >= 0) Add(_content.CharacterList[_character[slot]].CountModifiers);
        foreach (string id in _ownedItems[slot]) Add(_content.Item(id).CountModifiers);
        foreach (string id in _mutations[slot]) Add(_content.Mutation(id).CountModifiers);
        return key;
    }

    /// <summary>Counts that change during a wave with nothing to announce it: enemies near, drones out, the level.</summary>
    private static bool IsNearby(string count) => count is EnemiesNear or DronesOut or LevelHeld;

    private int CountFor(int slot, CountModifierDef c) =>
        c.Count == EnemiesNear ? CountNear(slot, c.Status) : CountSources.TryGetValue(c.Count, out var source) ? source(this, slot) : 0;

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
        if (fx.HpAtOrBelow is float share && (_out[ev.Source] || _hp[ev.Source] > share * MaxHp(ev.Source))) return false;
        if (fx.UnhurtTicks > 0 && Tick - _hurtAt[ev.Source] < fx.UnhurtTicks) return false;
        if (fx.OncePerTarget && !(ev.Target >= 0 && _fxOnce[ev.Source].Add(((long)fx.Key << 32) | (uint)ev.Target))) return false;
        if (fx.EveryNth <= 1) return true;
        int n = _fxCount[ev.Source].GetValueOrDefault(fx.Key) + 1;
        _fxCount[ev.Source][fx.Key] = n % fx.EveryNth;
        return n >= fx.EveryNth;
    }

    /// <summary>When each player last lost HP to a hit, and how far their every-Nth-time effects have counted.</summary>
    private readonly int[] _hurtAt = new int[SimConstants.MaxPlayers];
    private readonly SortedDictionary<int, int>[] _fxCount = [new(), new(), new(), new()];

    /// <summary>verb/spread-status. No status = every element's status the target has, each stack as strong as its strongest there.</summary>
    internal int SpreadStatus(in EffectEvent cause, string? statusId, int count, float radius, int stacks)
    {
        if (statusId != null) return SpreadOne(cause, _content.StatusIndex(statusId), count, radius, stacks, false);
        int most = 0;
        foreach (ElementDef e in _content.Elements)
            if (e.Status is string s) most = Math.Max(most, SpreadOne(cause, _content.StatusIndex(s), count, radius, stacks, true));
        return most;
    }

    private int SpreadOne(in EffectEvent cause, int status, int count, float radius, int stacks, bool asStrong)
    {
        if (!_enemyIndexById.TryGetValue(cause.Target, out int from)) return 0;
        if (stacks <= 0)
        {
            if (!HasStatus(_enemies[from], status)) return 0;
            stacks = _enemies[from].Statuses![status]!.StackList.Count;
        }
        float dps = 0f;
        if (asStrong)
        {
            if (!HasStatus(_enemies[from], status)) return 0;
            foreach (StatusStack s in _enemies[from].Statuses![status]!.StackList) dps = MathF.Max(dps, s.DamagePerSecond);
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
            if (ApplyStatus(near[i].Id, status, cause.Source, stacks, cause.Weapon, null, canReact: false, copiedDps: dps)) n++;
        return n;
    }

    /// <summary>verb/heal: a player who is up gains HP, never past their max. <paramref name="cause"/>: the healer's event.</summary>
    internal float HealPlayer(int slot, float amount, in EffectEvent cause)
    {
        if (slot < 0 || slot >= SimConstants.MaxPlayers || !_active[slot] || _out[slot] || amount <= 0f) return 0f;
        float gain = MathF.Min(amount, MathF.Max(0f, MaxHp(slot) - _hp[slot]));
        _hp[slot] += gain;
        if (gain > 0f) _events.Add(new SimEvent(SimEventType.Healed, slot, -1, _x[slot], _y[slot], gain));
        RaiseHeal(cause.Source, slot, gain, cause);
        return gain;
    }

    /// <summary><c>trigger:on-heal</c>, only for healers with something that listens. A heal from an effect is its follow-up, so heals that heal end (§3).</summary>
    private void RaiseHeal(int healer, int healed, float gain, EffectEvent? cause = null)
    {
        if (gain <= 0f || healer < 0 || !_itemEffects[healer].Exists(fx => fx.Trigger == EngineTags.OnHeal)) return;
        var ev = new EffectEvent(EngineTags.OnHeal, 0, healer, -1, -1, _x[healed], _y[healed], gain, 1f, cause?.Chain, Healed: healed);
        if (cause is EffectEvent c) _queue.RaiseFollowUp(c, ev);
        else _queue.RaiseRoot(ev);
    }

    /// <summary>verb/heal: teammates up within <paramref name="radius"/>, or only the nearest who is hurt.</summary>
    internal float HealAllies(int slot, float amount, float radius, bool nearestOnly, in EffectEvent cause)
    {
        if (amount <= 0f || radius <= 0f) return 0f;
        float total = 0f, best = float.MaxValue;
        int nearest = -1;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (p == slot || !_active[p] || _out[p]) continue;
            float dx = _x[p] - _x[slot], dy = _y[p] - _y[slot], d2 = dx * dx + dy * dy;
            if (d2 > radius * radius) continue;
            if (!nearestOnly) total += HealPlayer(p, amount, cause);
            else if (d2 < best && _hp[p] < MaxHp(p)) (best, nearest) = (d2, p);
        }
        return nearest >= 0 ? HealPlayer(nearest, amount, cause) : total;
    }

    /// <summary>Who last healed a player as the most hurt, and until when others pass them over.</summary>
    private readonly int[] _mendRestUntil = new int[SimConstants.MaxPlayers], _mendedBy = new int[SimConstants.MaxPlayers];

    /// <summary>verb/heal with <c>mostHurt</c>: one heal for the player up within the radius who has lost the largest share of their HP (ties: the lowest slot).
    /// Whoever somebody else healed this way within the last <paramref name="rest"/> ticks is passed over. Nobody hurt = nothing.</summary>
    internal float HealMostHurt(int slot, float self, float ally, float radius, int rest, in EffectEvent cause)
    {
        int worst = -1;
        float least = 1f - 1e-4f;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || Tick < _mendRestUntil[p] && _mendedBy[p] != slot) continue;
            float dx = _x[p] - _x[slot], dy = _y[p] - _y[slot], share = _hp[p] / MaxHp(p);
            if (p != slot && (ally <= 0f || dx * dx + dy * dy > radius * radius) || share >= least) continue;
            (worst, least) = (p, share);
        }
        if (worst < 0) return 0f;
        (_mendRestUntil[worst], _mendedBy[worst]) = (Tick + rest, slot);
        float healed = HealPlayer(worst, worst == slot ? self : ally, cause);
        RaiseCue(_content.CueIndex(EngineCues.Mended), slot, worst, _x[worst], _y[worst], healed);
        return healed;
    }

    /// <summary><c>trigger:on-pickup</c>: only for players with something that listens, so nobody else's run changes.</summary>
    private void RaisePickup(int slot, float x, float y, int amount)
    {
        foreach (CompiledEffect fx in _itemEffects[slot])
            if (fx.Trigger == EngineTags.OnPickup)
            {
                _queue.RaiseRoot(new EffectEvent(EngineTags.OnPickup, 0, slot, -1, -1, x, y, amount, 1f));
                return;
            }
    }

    /// <summary>Only for players with one of these effects, so nothing else's hash moves.</summary>
    private void MixInfectionHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (Tick < _mendRestUntil[p]) { StateHash.Mix(ref h, _mendRestUntil[p]); StateHash.Mix(ref h, _mendedBy[p]); }
        foreach (SortedSet<long> seen in _fxOnce)
            foreach (long key in seen) { StateHash.Mix(ref h, (int)(key >> 32)); StateHash.Mix(ref h, (int)key); }
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            foreach ((int key, int n) in _fxCount[p]) { StateHash.Mix(ref h, key); StateHash.Mix(ref h, n); }
            if (_itemEffects[p].Exists(fx => fx.UnhurtTicks > 0)) StateHash.Mix(ref h, _hurtAt[p]);
            if (_out[p] && DroneCount(p) > 0) StateHash.Mix(ref h, _dronesAwakeUntil[p]);
            if (_dronesSent[p]) { StateHash.Mix(ref h, _dronePostX[p]); StateHash.Mix(ref h, _dronePostY[p]); StateHash.Mix(ref h, _dronePostWide[p]); }
            if (_droneMark[p] >= 0) { StateHash.Mix(ref h, _droneMark[p]); StateHash.Mix(ref h, _droneMarkUntil[p]); }
        }
    }
}
