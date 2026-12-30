using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// A persistent delivery in the world (N1 Issue 7): a lob in flight, a placed mine, a drone, or any kind an add-on adds
/// in <c>registries/deployables.json</c>. One shape for every kind; the kind's behaviour plug-in
/// (<see cref="Weapons.IDeployableBehaviour"/>) decides which fields it uses and what it does each tick.
/// </summary>
public struct DeployableState
{
    /// <summary>From the store's counter for kinds whose behaviour uses IDs (mines); 0 otherwise.</summary>
    public int Id;
    /// <summary>Index into <see cref="ContentSet.DeployableKinds"/>.</summary>
    public int Kind;
    public int Owner, Weapon, Slot;
    /// <summary>Where it is (a lob: where it lands; a drone: where it hovers).</summary>
    public float X, Y;
    /// <summary>Where it started (a lob's throw point); a turret: the way it faces, for drawing only.</summary>
    public float FromX, FromY;
    /// <summary>The enemy it is on or flying at (leeches), -1 = none.</summary>
    public int Target;
    /// <summary>Ticks since it started, and how long its flight takes (lobs).</summary>
    public int Elapsed, Duration;
    /// <summary>Ticks until it is live (mines).</summary>
    public int ArmTicks;
    /// <summary>Ticks left before it expires (the kind's <c>lifetimeSeconds</c>); 0 = no limit.</summary>
    public int Life;
    public float TriggerRadius, BurstRadius;
    /// <summary>Placed by a hand-aimed shot (G16): its hits count as hand-aimed.</summary>
    public bool Aimed;
    /// <summary>An extra copy (Hydra Gland): no weapon effects, half coefficient.</summary>
    public bool Extra;
    /// <summary>The behaviour's own payload (a lob's <see cref="Weapons.LobLanding"/>), or null.</summary>
    public object? Data;

    /// <summary>The weapon copy it belongs to: owner × 8 + loadout slot.</summary>
    public readonly int CopyKey => Owner * 8 + Slot;

    /// <summary>Flight progress 0..1 (1 when it has no flight time).</summary>
    public readonly float Progress => Duration <= 0 ? 1f : Elapsed / (float)Duration;
}

/// <summary>Hash mixing for deployable behaviours (they live outside the world, so they can't reach its hash helpers).</summary>
public static class DeployableHash
{
    public static void Mix(ref ulong h, int v) => StateHash.Mix(ref h, v);
    public static void Mix(ref ulong h, float v) => StateHash.Mix(ref h, v);
}

/// <summary>
/// Every deployable in the world, one list per kind (N1 Issue 7: it replaced the separate lob, mine and drone lists).
/// Kinds run, hash and draw in registry order; within a kind, in placement order (one-per-copy kinds such as drones
/// stay sorted by <see cref="DeployableState.CopyKey"/>).
/// </summary>
public sealed class DeployableStore
{
    private readonly IReadOnlyList<DeployableKind> _kinds;
    private readonly List<DeployableState>[] _byKind;

    internal DeployableStore(IReadOnlyList<DeployableKind> kinds)
    {
        _kinds = kinds;
        _byKind = new List<DeployableState>[kinds.Count];
        for (int k = 0; k < _byKind.Length; k++) _byKind[k] = [];
    }

    /// <summary>The next ID for kinds that use IDs (mines; it was the mine counter, so hashes kept their bytes).</summary>
    public int NextId { get; private set; }

    public int KindCount => _byKind.Length;

    /// <summary>The deployables of one kind, in run order.</summary>
    public ReadOnlySpan<DeployableState> Of(int kind) => CollectionsMarshal.AsSpan(_byKind[kind]);

    /// <summary>Every deployable, all kinds.</summary>
    public int Count
    {
        get
        {
            int n = 0;
            foreach (List<DeployableState> b in _byKind) n += b.Count;
            return n;
        }
    }

    /// <summary>True when this weapon copy (owner, loadout slot) has a deployable of this kind out.</summary>
    public bool HasCopy(int kind, int owner, int slot) => FindCopy(kind, owner * 8 + slot) >= 0;

    internal List<DeployableState> Bucket(int kind) => _byKind[kind];

    /// <summary>Add one at the end of its kind (an ID if its behaviour uses them, a lifetime if its kind has one).</summary>
    internal void Add(DeployableState d)
    {
        DeployableKind kind = _kinds[d.Kind];
        if (kind.Behaviour.UsesIds) d.Id = NextId++;
        if (kind.LifetimeTicks > 0) d.Life = kind.LifetimeTicks;
        _byKind[d.Kind].Add(d);
    }

    /// <summary>This weapon copy keeps at most <paramref name="cap"/> of this kind: the oldest go.</summary>
    internal void Trim(int kind, int owner, int slot, int cap)
    {
        List<DeployableState> b = _byKind[kind];
        int have = 0;
        foreach (DeployableState d in b)
            if (d.Owner == owner && d.Slot == slot) have++;
        for (int i = 0; i < b.Count && have > cap; i++)
        {
            if (b[i].Owner != owner || b[i].Slot != slot) continue;
            b.RemoveAt(i--);
            have--;
        }
    }

    /// <summary>The position of this copy's deployable of a one-per-copy kind, or -1.</summary>
    internal int FindCopy(int kind, int copyKey)
    {
        List<DeployableState> b = _byKind[kind];
        for (int i = 0; i < b.Count; i++)
            if (b[i].CopyKey == copyKey) return i;
        return -1;
    }

    /// <summary>Set this copy's one deployable of a kind, inserting it in copy-key order when it's new.</summary>
    internal void Upsert(DeployableState d)
    {
        List<DeployableState> b = _byKind[d.Kind];
        int at = FindCopy(d.Kind, d.CopyKey);
        if (at >= 0)
        {
            d.Id = b[at].Id;
            d.Life = b[at].Life;
            b[at] = d;
            return;
        }
        int i = 0;
        while (i < b.Count && b[i].CopyKey < d.CopyKey) i++;
        DeployableKind kind = _kinds[d.Kind];
        if (kind.Behaviour.UsesIds) d.Id = NextId++;
        if (kind.LifetimeTicks > 0) d.Life = kind.LifetimeTicks;
        b.Insert(i, d);
    }

    /// <summary>Remove every deployable whose kind matches (wave end: the ones not kept between waves; a new arena: the kept ones).</summary>
    internal void Clear(Func<DeployableKind, bool> which)
    {
        for (int k = 0; k < _byKind.Length; k++)
            if (which(_kinds[k])) _byKind[k].Clear();
    }

    /// <summary>Snapshot each kind's count (what a shot spawned is everything past it).</summary>
    internal void CountsInto(int[] counts)
    {
        for (int k = 0; k < _byKind.Length; k++) counts[k] = _byKind[k].Count;
    }

    /// <summary>
    /// Mix every deployable, kind by kind. Each behaviour mixes its own fields (lobs, mines and drones mix exactly what
    /// their old lists did, in the same order); the lifetime only when one is set.
    /// </summary>
    internal void MixInto(ref ulong h)
    {
        for (int k = 0; k < _byKind.Length; k++)
        {
            Weapons.IDeployableBehaviour behaviour = _kinds[k].Behaviour;
            foreach (DeployableState d in _byKind[k])
            {
                behaviour.MixHash(ref h, d);
                if (d.Life > 0) StateHash.Mix(ref h, d.Life);
            }
        }
    }
}
