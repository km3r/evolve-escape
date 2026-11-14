using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Stats;

namespace Evolve.Core.Simulation;

/// <summary>A ranked element-fill source (progression.md §3.3): the character first, then mutations in pick order.</summary>
internal readonly record struct FillSource(string Source, string Element, TagFilterDef? Filter);

/// <summary>
/// Mutations (M2 Issue 5; progression.md §3, economy-m2.md §6): serums and implants as data. A mutation adds its
/// modifiers, effects and element fill to the player. Fills are ranked: the earliest matching source fills an
/// element-less weapon (first fill wins); removing a source re-checks the rest in order.
/// </summary>
public sealed partial class World
{
    private readonly List<string>[] _mutations = [[], [], [], []];
    private readonly List<FillSource>[] _fills = [[], [], [], []];

    /// <summary>The player's mutations in pick order.</summary>
    public IReadOnlyList<string> Mutations(int slot) => _mutations[slot];

    /// <summary>
    /// Give a player a mutation now (picks, debug). An implant for a full body slot replaces the old one (callers that
    /// need the player's confirm check <see cref="ReplacedBy"/> first).
    /// </summary>
    public void GiveMutation(int slot, string mutationId)
    {
        MutationDef m = _content.Mutation(mutationId);
        if (ReplacedBy(slot, mutationId) is string old) RemoveMutation(slot, old);
        _mutations[slot].Add(m.Id);
        AddModifiers(slot, m.Modifiers);
        _itemEffects[slot].AddRange(_content.MutationEffects(m.Id));
        if (m.Fill != null)
        {
            _fills[slot].Add(new FillSource(m.Id, m.Fill.Element, m.Fill.Filter));
            RebuildFills(slot);
        }
        RefreshSetBonuses(slot);
        RefreshCountModifiers(slot);
    }

    /// <summary>Rebuild the player's effective weapon tags from the ranked fill sources.</summary>
    private void RebuildFills(int slot)
    {
        if (_fills[slot].Count == 0)
        {
            _filledTags[slot] = null;
            return;
        }
        var filled = new string[_content.WeaponList.Count][];
        for (int w = 0; w < filled.Length; w++)
        {
            string[] tags = _content.WeaponList[w].Tags;
            filled[w] = tags;
            if (Array.Exists(tags, t => _content.ElementForTag(t) != null)) continue; // a native element is never replaced
            foreach (FillSource f in _fills[slot])
                if (TagFilter.Matches(f.Filter, tags, out _))
                {
                    filled[w] = [.. tags, f.Element];
                    break;
                }
        }
        _filledTags[slot] = filled;
    }

    /// <summary>
    /// Dead-offer filter (economy-m2.md §6): a mutation whose only effect is a fill that would colour no weapon for this
    /// player (every matching element-less weapon is already filled by an earlier source) isn't offered.
    /// </summary>
    private bool IsDeadOffer(int slot, MutationDef m)
    {
        if (m.Fill == null || m.Modifiers.Length > 0 || m.Effects.Length > 0) return false;
        for (int w = 0; w < _content.WeaponList.Count; w++)
        {
            string[] tags = _content.WeaponList[w].Tags;
            if (Array.Exists(tags, t => _content.ElementForTag(t) != null) || !TagFilter.Matches(m.Fill.Filter, tags, out _)) continue;
            bool covered = false;
            foreach (FillSource f in _fills[slot])
                if (TagFilter.Matches(f.Filter, tags, out _)) { covered = true; break; }
            if (!covered) return false;
        }
        return true;
    }

    /// <summary>
    /// 3 mutation cards (economy-m2.md §6): serums and implants by the offer rule, weighted by the mutation's weight ×
    /// the character's strain lean × its own exclusives; other characters' exclusives never roll; no duplicates in a roll.
    /// </summary>
    private List<PickCard> RollMutationCards(int slot, MutationKind? only = null)
    {
        MutationOfferRulesDef rules = Progression.MutationOffers;
        ref Pcg32 rng = ref Rng.Player(slot);
        CharacterDef? character = _character[slot] >= 0 ? _content.CharacterList[_character[slot]] : null;
        var pool = new List<(MutationDef M, float Weight)>();
        foreach (MutationDef m in _content.MutationList)
        {
            if (m.Exclusive != null && m.Exclusive != character?.Id) continue;
            if (!IsAvailable(m.Id)) continue; // the unlock snapshot (an exclusive follows its character)
            if (IsDeadOffer(slot, m)) continue;
            float w = m.Weight;
            if (character != null && Array.IndexOf(character.StrainLean, m.Strain) >= 0) w *= rules.LeanMultiplier;
            if (m.Exclusive != null) w *= rules.ExclusiveMultiplier;
            pool.Add((m, w));
        }

        var cards = new List<PickCard>(rules.Serums + rules.Implants);
        if (only is MutationKind kind)
        {
            // A starting pick (Q-110): every card of one kind; with none valid, the usual mixed offer.
            Draw(ref rng, pool, cards, kind, rules.Serums + rules.Implants);
            if (cards.Count > 0) return cards;
        }
        Draw(ref rng, pool, cards, MutationKind.Serum, rules.Serums);
        Draw(ref rng, pool, cards, MutationKind.Implant, rules.Implants);
        // A pool that runs dry fills from the other kind.
        Draw(ref rng, pool, cards, null, rules.Serums + rules.Implants - cards.Count);
        return cards;

        static void Draw(ref Pcg32 rng, List<(MutationDef M, float Weight)> pool, List<PickCard> cards, MutationKind? kind, int count)
        {
            for (int c = 0; c < count; c++)
            {
                float total = 0f;
                foreach ((MutationDef m, float w) in pool)
                    if (kind == null || m.Kind == kind) total += w;
                if (total <= 0f) return;
                float r = rng.NextFloat() * total;
                int pick = -1;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (kind != null && pool[i].M.Kind != kind) continue;
                    pick = i;
                    r -= pool[i].Weight;
                    if (r < 0f) break;
                }
                cards.Add(new PickCard(pool[pick].M.Id, 0, 0f, ModifierOp.Flat));
                pool.RemoveAt(pick);
            }
        }
    }

    private void MixMutationHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _mutations[p].Count);
            foreach (string m in _mutations[p]) StateHash.Mix(ref h, m);
        }
    }
}
