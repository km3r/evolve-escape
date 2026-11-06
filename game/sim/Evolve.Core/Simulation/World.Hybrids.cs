using System;
using System.Collections.Generic;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// M2 pending pieces E (Evolved weapons): element alternation (Napalm Lance) and detonating a weapon's deployables
/// (Cryoflare Beacon). Two-part hybrids fire their <c>autoPart</c> from <see cref="FireWeapons"/>.
/// </summary>
public sealed partial class World
{
    /// <summary>The element tag this fire cycle's hits carry (element alternation), or null for the weapon's own.</summary>
    private string? _elementOverride;

    /// <summary>Per player × loadout slot: fired by-hand cycles, for element alternation.</summary>
    private readonly SortedDictionary<int, int> _elementTurn = new();

    private int ElementTurn(int key) => _elementTurn.GetValueOrDefault(key);

    /// <summary>verb/detonate-deployables: the event weapon's (or its auto part's) mines near the event burst now.</summary>
    internal int DetonateDeployables(in EffectEvent cause, float radius, bool onlyArmed)
    {
        int owner = cause.Source, weapon = cause.Weapon;
        if (owner < 0 || weapon < 0) return 0;
        int part = _content.WeaponList[weapon].AutoPart is string partId ? _content.WeaponIndex(partId) : -1;
        int n = 0;
        for (int i = _mines.Count - 1; i >= 0; i--)
        {
            MineState m = _mines[i];
            if (m.Owner != owner || (m.Weapon != weapon && m.Weapon != part)) continue;
            if (onlyArmed && m.ArmTicks > 0) continue;
            float dx = m.X - cause.X, dy = m.Y - cause.Y;
            if (dx * dx + dy * dy > radius * radius) continue;
            _mines.RemoveAt(i);
            _weaponRunner.Begin(m.Owner, m.Slot, m.Weapon, 0f, false, 0f, 0f);
            _weaponRunner.HitCircle(m.X, m.Y, m.BurstRadius); // root hits, like a trigger
            n++;
        }
        return n;
    }

    /// <summary>Tests: place an armed (or arming) mine for a player's loadout slot.</summary>
    internal void AddMineForTest(int owner, int slot, string weaponId, float x, float y, int armTicks = 0, float trigger = 0.9f, float burst = 1.8f) =>
        _mines.Add(new MineState { Id = _nextMineId++, Owner = owner, Weapon = _content.WeaponIndex(weaponId), Slot = slot, X = x, Y = y,
                                   ArmTicks = armTicks, TriggerRadius = trigger, BurstRadius = burst });

    internal int MineCount => _mines.Count;

    internal bool MineAt(float x, float y) => _mines.Exists(m => MathF.Abs(m.X - x) < 0.01f && MathF.Abs(m.Y - y) < 0.01f);

    private void MixHybridHash(ref ulong h)
    {
        foreach ((int key, int turn) in _elementTurn)
        {
            StateHash.Mix(ref h, key);
            StateHash.Mix(ref h, turn);
        }
    }
}
