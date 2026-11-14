using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// The run's unlock snapshot (M4 Issue 6, meta-unlocks.md §2): <see cref="WorldSetup.Available"/>, fixed for the run.
/// Shops, level and starting picks, item picks (branch rewards), the special shop's recipe card, fusion and recipe hints
/// only use available content; a recipe is available only when both parents are. Null = everything is available.
/// </summary>
public sealed partial class World
{
    private HashSet<string>? _available;

    private void InitAvailable() =>
        _available = Setup.Available is string[] ids ? new HashSet<string>(ids, StringComparer.Ordinal) : null;

    /// <summary>True when this run may offer <paramref name="id"/> (a character, weapon, mutation or item).</summary>
    public bool IsAvailable(string id) => _available == null || _available.Contains(id);

    /// <summary>A recipe exists in this run only when both parents are available (Q-115).</summary>
    public bool RecipeAvailable(RecipeDef r) => IsAvailable(r.Parents[0]) && IsAvailable(r.Parents[1]);

    /// <summary>The available recipe that fuses these two weapons (by ID), or null.</summary>
    public RecipeDef? RecipeFor(string a, string b) => _content.RecipeFor(a, b) is RecipeDef r && RecipeAvailable(r) ? r : null;
}
