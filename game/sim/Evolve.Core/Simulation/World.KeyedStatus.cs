using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// <c>verb/apply-status</c> with <c>maxActiveTargets</c> (M4 Issue 12, Spotter Lens; G18 in interactions.md §13.2): one
/// owner's applications from one effect hold at most N targets. A landed application moves the key's instance to the new
/// target (the oldest beyond N ends at once); an equal mark refreshes and becomes this key's; one that doesn't land
/// (non-enemy target, <c>state/immune</c>, gone) changes nothing. Several in one tick: the last in hit order holds it.
/// Only the weapon's own hit applies (no follow-ups, bounces, chain jumps or extra shot copies), and none while the
/// owner is out; an existing instance runs to expiry when the source goes.
/// </summary>
public sealed partial class World
{
    /// <summary>Per owner + effect key: the enemies holding that key's status, oldest first (≤ maxActiveTargets).</summary>
    private readonly SortedDictionary<long, List<int>> _keyedTargets = new();

    /// <summary>The status index each key applies (a key's effect always applies one status).</summary>
    private readonly SortedDictionary<long, int> _keyedStatus = new();

    internal bool ApplyKeyedStatus(in EffectEvent ev, string statusId, int stacks, int maxActiveTargets)
    {
        int owner = ev.Source;
        if (owner < 0 || owner >= SimConstants.MaxPlayers || _out[owner]) return false; // out or downed: no new ones
        if (ev.Depth > 0 || ev.Extra || ev.Target < 0) return false; // only the weapon's own hit
        int s = _content.StatusIndex(statusId);
        if (s < 0 || !ApplyStatus(ev.Target, s, owner, stacks, ev.Weapon, null)) return false; // didn't land: nothing moves
        long key = ((long)owner << 32) | (uint)(ev.Chain?.EffectKey ?? 0);
        if (!_keyedTargets.TryGetValue(key, out List<int>? held)) _keyedTargets[key] = held = [];
        // An equal instance refreshed here becomes this key's: no other key of the same status holds this target now.
        foreach ((long other, List<int> ids) in _keyedTargets)
            if (other != key && _keyedStatus.GetValueOrDefault(other, -1) == s) ids.Remove(ev.Target);
        _keyedStatus[key] = s;
        held.Remove(ev.Target);
        held.Add(ev.Target);
        while (held.Count > maxActiveTargets)
        {
            int old = held[0];
            held.RemoveAt(0);
            if (!_enemyIndexById.TryGetValue(old, out int i)) continue;
            ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[i];
            if (e.Statuses != null && s < e.Statuses.Length) e.Statuses[s] = null; // the key's previous instance ends
        }
        return true;
    }

    /// <summary>The enemies holding a keyed status of <paramref name="owner"/> (tests and the mark log).</summary>
    public IReadOnlyList<int> KeyedTargets(int owner)
    {
        var all = new List<int>();
        foreach ((long key, List<int> ids) in _keyedTargets)
            if ((int)(key >> 32) == owner) all.AddRange(ids);
        return all;
    }

    private void MixKeyedStatusHash(ref ulong h)
    {
        foreach ((long key, List<int> ids) in _keyedTargets) // empty unless content uses maxActiveTargets
        {
            StateHash.Mix64(ref h, (ulong)key);
            StateHash.Mix(ref h, _keyedStatus.GetValueOrDefault(key, -1));
            foreach (int id in ids) StateHash.Mix(ref h, id);
        }
    }
}
