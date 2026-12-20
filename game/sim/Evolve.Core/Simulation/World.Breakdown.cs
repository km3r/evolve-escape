using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Stats;

namespace Evolve.Core.Simulation;

/// <summary>Where a stat modifier came from (the BUILD › Breakdown subscreen, build legibility round 3).</summary>
public enum StatSourceKind { Character, StatPick, Mutation, Item, SetBonus }

/// <summary>
/// One contribution to a player's stat: who gave it (<see cref="Kind"/>, <see cref="Id"/>, a display label) and the data
/// modifier. <see cref="Count"/> folds repeats of the same source (a serum taken twice, two copies of an item).
/// </summary>
public readonly record struct StatSource(StatSourceKind Kind, string Id, string Display, ModifierDef Modifier, int Count);

/// <summary>
/// Read-only build queries for the Breakdown subscreen: stat sources rebuilt from data (character, stat picks,
/// mutations, items, active set bonuses) and which source filled a weapon's element. Nothing here is read by the rules.
/// </summary>
public sealed partial class World
{
    /// <summary>The stat picks a player took, in order, with the level they came from (Breakdown only).</summary>
    private readonly List<(ModifierDef Modifier, int Level)>[] _statPicks = [[], [], [], []];

    /// <summary>The player's stat picks in order: the modifier and the level it came from.</summary>
    public IReadOnlyList<(ModifierDef Modifier, int Level)> StatPicks(int slot) => _statPicks[slot];

    /// <summary>
    /// Every data modifier on <paramref name="statId"/> this player holds, by source: character, stat picks, mutations
    /// (pick order), items, active set bonuses. Conditional (<c>when</c>) and filtered modifiers are included: the UI says
    /// when and for which weapons. Live count modifiers and effect-granted stacks aren't listed (the total includes them).
    /// </summary>
    public IReadOnlyList<StatSource> StatSources(int slot, string statId)
    {
        var raw = new List<StatSource>();
        void Add(StatSourceKind kind, string id, string display, IEnumerable<ModifierDef> mods)
        {
            foreach (ModifierDef m in mods)
                if (m.Stat == statId) raw.Add(new StatSource(kind, id, display, m, 1));
        }
        if (Character(slot) is CharacterDef ch) Add(StatSourceKind.Character, ch.Id, ch.Display, ch.Modifiers);
        foreach ((ModifierDef m, int level) in _statPicks[slot])
            if (m.Stat == statId) raw.Add(new StatSource(StatSourceKind.StatPick, $"level {level}", $"Stat pick · Lv {level}", m, 1));
        foreach (string id in _mutations[slot])
        {
            MutationDef md = _content.Mutation(id);
            Add(StatSourceKind.Mutation, md.Id, md.Display, md.Modifiers);
        }
        foreach (string id in _ownedItems[slot])
        {
            ItemDef it = _content.Item(id);
            Add(StatSourceKind.Item, it.Id, it.Display, it.Modifiers);
        }
        foreach (StrainDef strain in _content.StrainList)
            foreach (SetBonusDef set in strain.Sets)
                if (_activeSets[slot].Contains($"{strain.Id}#{set.Count}"))
                    Add(StatSourceKind.SetBonus, $"{strain.Id}#{set.Count}", $"{strain.Display} strain {set.Count}-set", set.Modifiers);
        // Fold repeats of one source and modifier (same serum twice, two copies of an item); stat picks stay one per level.
        var folded = new List<StatSource>();
        foreach (StatSource s in raw)
        {
            int at = s.Kind == StatSourceKind.StatPick ? -1 : folded.FindIndex(f => f.Kind == s.Kind && f.Id == s.Id && ReferenceEquals(f.Modifier, s.Modifier));
            if (at >= 0) folded[at] = folded[at] with { Count = folded[at].Count + 1 };
            else folded.Add(s);
        }
        return folded;
    }

    /// <summary>A stat's value with no weapon context: weapon-filtered modifiers don't count (Breakdown totals).</summary>
    public StatValue PlayerStatBare(int slot, StatDef stat) => StatEvaluator.Evaluate(stat, _modifiers[slot], Array.Empty<string>());

    /// <summary>
    /// The source that filled this weapon's element for the player (a mutation id or the character id; progression.md
    /// §3.3: first matching source wins), or null when the weapon has its own element or no fill reaches it.
    /// </summary>
    public string? FillSourceOf(int slot, int weaponIndex)
    {
        string[] tags = _content.WeaponList[weaponIndex].Tags;
        if (_content.WeaponList[weaponIndex].HitElement != null || Array.Exists(tags, t => _content.ElementForTag(t) != null)) return null;
        foreach (FillSource f in _fills[slot])
            if (TagFilter.Matches(f.Filter, tags, out _)) return f.Source;
        return null;
    }
}
