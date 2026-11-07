using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Stats;

namespace Evolve.Core.Simulation;

/// <summary>One stat in a before → after preview.</summary>
public readonly record struct StatChange(StatDef Stat, float Before, float After)
{
    public bool Changed => MathF.Abs(After - Before) > 1e-5f;
}

/// <summary>
/// Stat previews for offers (M2 Issue 14): the real stat evaluator on a copy of the player's modifiers with the offer's
/// changes applied, so the UI never re-implements a rule. Values are in the context of the player's first weapon (as
/// the stat panel shows them).
/// </summary>
public sealed partial class World
{
    /// <summary>Every stat before → after adding <paramref name="added"/> and removing <paramref name="removed"/>.</summary>
    public IReadOnlyList<StatChange> PreviewStats(int slot, IEnumerable<ModifierDef> added, IEnumerable<ModifierDef>? removed = null)
    {
        // Conditional modifiers count only if their condition holds right now (as they would once taken).
        var after = new List<ModifierDef>(_modifiers[slot]);
        if (removed != null) foreach (ModifierDef m in removed) after.Remove(m);
        foreach (ModifierDef m in added)
            if (m.When == null || Holds(slot, m.When)) after.Add(m);
        IReadOnlyCollection<string> tags = WeaponTags(slot, 0);
        var changes = new List<StatChange>();
        foreach (StatDef stat in _content.Stats.All)
            changes.Add(new StatChange(stat, StatEvaluator.Evaluate(stat, _modifiers[slot], tags).Value, StatEvaluator.Evaluate(stat, after, tags).Value));
        return changes;
    }

    /// <summary>The modifiers taking card <paramref name="index"/> of the current offer adds and removes (set bonuses and implant replaces included).</summary>
    public (List<ModifierDef> Added, List<ModifierDef> Removed) OfferModifiers(int slot, int index)
    {
        var added = new List<ModifierDef>();
        var removed = new List<ModifierDef>();
        if (_offer[slot] is not PickOffer offer || index < 0 || index >= offer.Cards.Count) return (added, removed);
        PickCard card = offer.Cards[index];
        if (offer.Kind == PickKind.Stat)
        {
            added.Add(new ModifierDef { Stat = card.Id, Op = card.Op, Value = card.Value });
            return (added, removed);
        }
        if (offer.Kind == PickKind.Item)
        {
            added.AddRange(_content.Item(card.Id).Modifiers); // a bonus item pick (M3 Issue 9)
            return (added, removed);
        }
        MutationDef m = _content.Mutation(card.Id);
        added.AddRange(m.Modifiers);
        string? old = ReplacedBy(slot, card.Id);
        if (old != null) removed.AddRange(_content.Mutation(old).Modifiers);
        // Set bonuses that would turn on (this strain +1) or off (the replaced implant's strain −1).
        foreach (StrainDef strain in _content.StrainList)
        {
            int now = StrainCount(slot, strain.Tag);
            int next = now + (strain.Tag == m.Strain ? 1 : 0) - (old != null && _content.Mutation(old).Strain == strain.Tag ? 1 : 0);
            foreach (SetBonusDef set in strain.Sets)
            {
                if (now < set.Count && next >= set.Count) added.AddRange(set.Modifiers);
                if (now >= set.Count && next < set.Count) removed.AddRange(set.Modifiers);
            }
        }
        return (added, removed);
    }
}
