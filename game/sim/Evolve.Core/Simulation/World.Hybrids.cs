using System;
using System.Collections.Generic;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// M2 pending pieces E (Evolved weapons): element alternation (Napalm Lance) and detonating a weapon's deployables
/// (Cryoflare Beacon; in World.Deployables.cs). Two-part hybrids fire their <c>autoPart</c> from <see cref="FireWeapons"/>.
/// </summary>
public sealed partial class World
{
    /// <summary>The element tag this fire cycle's hits carry (element alternation), or null for the weapon's own.</summary>
    private string? _elementOverride;

    /// <summary>Per player × loadout slot: fired by-hand cycles, for element alternation.</summary>
    private readonly SortedDictionary<int, int> _elementTurn = new();

    private int ElementTurn(int key) => _elementTurn.GetValueOrDefault(key);

    private void MixHybridHash(ref ulong h)
    {
        foreach ((int key, int turn) in _elementTurn)
        {
            StateHash.Mix(ref h, key);
            StateHash.Mix(ref h, turn);
        }
    }
}
