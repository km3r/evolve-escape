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

    private void InitAvailable()
    {
        _available = Setup.Available is string[] ids ? new HashSet<string>(ids, StringComparer.Ordinal) : null;
        HasSerums = HasImplants = false;
        foreach (MutationDef m in _content.MutationList)
            if (IsAvailable(m.Id)) { if (m.Kind == MutationKind.Serum) HasSerums = true; else HasImplants = true; }
        HasFusion = false;
        foreach (RecipeDef r in _content.RecipeList) if (RecipeAvailable(r)) HasFusion = true;
    }

    /// <summary>This run can offer serums, implants or fusion at all (Q-230: a ladder step may close them). Screens hide what isn't there.</summary>
    public bool HasSerums { get; private set; }
    public bool HasImplants { get; private set; }
    public bool HasFusion { get; private set; }
    public bool HasMutations => HasSerums || HasImplants;

    /// <summary>What an even level gives: a mutation, or a free item when the run has none (Q-231).</summary>
    private PendingPick EvenLevelPick(int level) => HasMutations ? new PendingPick(level, PickKind.Mutation) : FreeItemPick();

    private PendingPick FreeItemPick()
    {
        FreeItemRulesDef r = Progression.FreeItems;
        int biome = _slots.Count > 0 ? Math.Max(0, _slots[_waveIndex].Biome) : 0;
        return new PendingPick(r.Cards, PickKind.Item, r.RarityWeights, r.MinRarityByBiome.Length > 0 ? r.MinRarityByBiome[Math.Min(biome, r.MinRarityByBiome.Length - 1)] : 0);
    }

    /// <summary>True when the player may still get one more of this item (<c>unique</c>, <c>maxHeld</c>).</summary>
    private bool CanHoldMore(int slot, ItemDef item)
    {
        if (item.Unique) return !_ownedItems[slot].Contains(item.Id);
        if (item.MaxHeld <= 0) return true;
        int held = 0;
        foreach (string id in _ownedItems[slot]) if (id == item.Id) held++;
        return held < item.MaxHeld;
    }

    /// <summary>True when this run may offer <paramref name="id"/> (a character, weapon, mutation or item).</summary>
    public bool IsAvailable(string id) => _available == null || _available.Contains(id);

    /// <summary>A recipe exists in this run only when both parents are available (Q-115), and its result (a step without fusion has none).</summary>
    public bool RecipeAvailable(RecipeDef r) => IsAvailable(r.Parents[0]) && IsAvailable(r.Parents[1]) && IsAvailable(r.Result);

    /// <summary>The available recipe that fuses these two weapons (by ID), or null.</summary>
    public RecipeDef? RecipeFor(string a, string b) => _content.RecipeFor(a, b) is RecipeDef r && RecipeAvailable(r) ? r : null;
}
