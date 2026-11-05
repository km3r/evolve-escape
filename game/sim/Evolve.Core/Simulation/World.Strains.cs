using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// Strains and set bonuses (M2 Issue 7; progression.md §3.5): each player's count per strain; a set bonus turns on at
/// its count and off when the count drops (implant replace). Bonuses are modifiers and effects from strain data.
/// </summary>
public sealed partial class World
{
    private readonly SortedSet<string>[] _activeSets = [new(System.StringComparer.Ordinal), new(System.StringComparer.Ordinal),
                                                       new(System.StringComparer.Ordinal), new(System.StringComparer.Ordinal)];

    /// <summary>How many of the player's mutations carry this <c>strain:</c> tag.</summary>
    public int StrainCount(int slot, string strain)
    {
        int n = 0;
        foreach (string id in _mutations[slot])
            if (_content.Mutation(id).Strain == strain) n++;
        return n;
    }

    /// <summary>The player's active set bonuses, as <c>strain/x#2</c> keys.</summary>
    public IReadOnlyCollection<string> ActiveSetBonuses(int slot) => _activeSets[slot];

    /// <summary>The set bonuses (descriptions) the player would lose if one copy of <paramref name="mutationId"/> went.</summary>
    public IReadOnlyList<string> SetBonusesLostBy(int slot, string mutationId)
    {
        string tag = _content.Mutation(mutationId).Strain;
        var lost = new List<string>();
        if (_content.StrainForTag(tag) is not StrainDef strain) return lost;
        int count = StrainCount(slot, tag);
        foreach (SetBonusDef set in strain.Sets)
            if (count >= set.Count && count - 1 < set.Count) lost.Add($"{strain.Display} {set.Count}: {set.Description}");
        return lost;
    }

    /// <summary>Turn set bonuses on or off to match the player's strain counts (after any mutation change).</summary>
    private void RefreshSetBonuses(int slot)
    {
        foreach (StrainDef strain in _content.StrainList)
        {
            int count = StrainCount(slot, strain.Tag);
            foreach (SetBonusDef set in strain.Sets)
            {
                string key = $"{strain.Id}#{set.Count}";
                bool want = count >= set.Count, has = _activeSets[slot].Contains(key);
                if (want == has) continue;
                if (want)
                {
                    _activeSets[slot].Add(key);
                    _modifiers[slot].AddRange(set.Modifiers);
                    _itemEffects[slot].AddRange(_content.SetEffects(strain.Id, set.Count));
                }
                else
                {
                    _activeSets[slot].Remove(key);
                    foreach (ModifierDef m in set.Modifiers) _modifiers[slot].Remove(m);
                    foreach (CompiledEffect fx in _content.SetEffects(strain.Id, set.Count)) _itemEffects[slot].Remove(fx);
                    EndBuffs(slot, key);
                }
            }
        }
    }

    private void MixStrainHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            foreach (string k in _activeSets[p]) StateHash.Mix(ref h, k);
    }
}
