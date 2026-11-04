using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>Strains (mutation families): counts per player. Set bonuses: M2 Issue 7.</summary>
public sealed partial class World
{
    /// <summary>How many of the player's mutations carry this <c>strain:</c> tag.</summary>
    public int StrainCount(int slot, string strain)
    {
        int n = 0;
        foreach (string id in _mutations[slot])
            if (_content.Mutation(id).Strain == strain) n++;
        return n;
    }

    /// <summary>The set bonuses the player would lose if <paramref name="mutationId"/> were removed (Issue 7).</summary>
    public IReadOnlyList<string> SetBonusesLostBy(int slot, string mutationId) => [];
}
