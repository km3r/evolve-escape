using System;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>Weapon tiers (M2 Issue 10): the shared damage curve, and combining two copies into one tier higher.</summary>
public sealed partial class World
{
    /// <summary>Damage × for the weapon in a player's loadout slot: its tier on its curve (1 when there is no such slot).</summary>
    public float TierDamage(int owner, int slot)
    {
        if (owner < 0 || slot < 0 || slot >= _loadout[owner].Count) return 1f;
        WeaponSlot ws = _loadout[owner][slot];
        float[] curve = _content.WeaponList[ws.Weapon].TierDamage ?? _content.Combat.TierDamage;
        return curve[Math.Clamp(ws.Tier, 1, curve.Length) - 1];
    }

    /// <summary>The other loadout slot holding the same weapon at the same tier as <paramref name="index"/>, or -1.</summary>
    public int CombinePartner(int slot, int index)
    {
        if (index < 0 || index >= _loadout[slot].Count) return -1;
        WeaponSlot a = _loadout[slot][index];
        for (int j = 0; j < _loadout[slot].Count; j++)
            if (j != index && _loadout[slot][j].Weapon == a.Weapon && _loadout[slot][j].Tier == a.Tier) return j;
        return -1;
    }

    /// <summary>Combine the weapon at <paramref name="index"/> with its twin: one weapon a tier higher, one slot freed (free).</summary>
    internal ActionResult Combine(int slot, int index)
    {
        if (index < 0 || index >= _loadout[slot].Count) return ActionResult.Fail("no weapon there");
        WeaponSlot a = _loadout[slot][index];
        if (IsEvolved(a.Weapon)) return ActionResult.Fail("Evolved weapons never combine or fuse again");
        int max = (_content.WeaponList[a.Weapon].TierDamage ?? _content.Combat.TierDamage).Length;
        if (a.Tier >= max) return ActionResult.Fail($"already tier {max}");
        int j = CombinePartner(slot, index);
        if (j < 0) return ActionResult.Fail($"needs a second {_content.WeaponList[a.Weapon].Display} at tier {a.Tier}");
        a.Tier++;
        a.Cooldown = 0f;
        _loadout[slot][index] = a;
        _loadout[slot].RemoveAt(j);
        RefreshCountModifiers(slot);
        return ActionResult.Done;
    }
}
