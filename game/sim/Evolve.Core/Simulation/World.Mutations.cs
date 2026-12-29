using System;
using System.Collections.Generic;
using System.Linq;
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
        if (m.Kind == MutationKind.Implant && ImplantIn(slot, m.Slot!) is string old) RemoveMutation(slot, old); // its Mk II too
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

    /// <summary>An implant that would do something with the weapons held now (its <c>needs</c>). A serum fits unless it has needs too (Royal Serum: drones).</summary>
    public bool Fits(int slot, MutationDef m)
    {
        if (m.Needs.Length == 0) return true;
        foreach (TagFilterDef need in m.Needs)
        {
            bool met = false;
            foreach (WeaponSlot ws in _loadout[slot]) met |= TagFilter.Matches(need, EffectiveTags(slot, ws.Weapon), out _);
            if (!met && !DronesMeet(slot, need)) return false;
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
        foreach (MutationDef listed in _content.MutationList)
        {
            MutationDef m = listed;
            if (m.Exclusive != null && m.Exclusive != character?.Id) continue;
            if (!IsAvailable(m.Id)) continue; // the unlock snapshot (an exclusive follows its character)
            if (m.Kind == MutationKind.Implant && ImplantIn(slot, m.Slot!) is string held)
            {
                if (_content.Mutation(held).UpgradeOf == m.Id) continue; // its Mk II is in: nothing left to add
                if (held == m.Id)
                {
                    if (_content.Mk2Of(m.Id) is not MutationDef mk2) continue; // installed already: it would only replace itself
                    m = mk2;
                }
            }
            if (IsDeadOffer(slot, m)) continue;
            float w = m.Weight;
            if (character != null && Array.IndexOf(character.StrainLean, m.Strain) >= 0) w *= rules.LeanMultiplier;
            if (m.Exclusive != null) w *= rules.ExclusiveMultiplier;
            if (rules.OwnedStrainMultiplier != 1f && IsOpenStrain(slot, m.Strain)) w *= rules.OwnedStrainMultiplier; // Q-140 (a)
            w *= MutationNudge(slot, m); // goes with an item they own
            if (!Fits(slot, m)) w *= rules.UnfitMultiplier; // Q-193
            pool.Add((m, w));
        }

        var cards = new List<PickCard>(rules.Serums + rules.Implants);
        if (only is MutationKind kind)
        {
            // The first implant works with the weapon you start with, when enough of them do (Q-193).
            if (rules.UnfitMultiplier < 1f && pool.Count(x => x.M.Kind == kind && Fits(slot, x.M)) >= rules.Serums + rules.Implants) pool.RemoveAll(x => x.M.Kind == kind && !Fits(slot, x.M));
            // A starting pick (Q-110): every card of one kind; with none valid, the usual mixed offer.
            Draw(ref rng, pool, cards, kind, rules.Serums + rules.Implants);
            if (cards.Count > 0) return cards;
        }
        Draw(ref rng, pool, cards, MutationKind.Serum, rules.Serums);
        Draw(ref rng, pool, cards, MutationKind.Implant, rules.Implants);
        // A pool that runs dry fills from the other kind.
        Draw(ref rng, pool, cards, null, rules.Serums + rules.Implants - cards.Count);
        if (rules.PityOffers > 0) MutationPity(slot, rules.PityOffers, pool, cards, ref rng);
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

    /// <summary>Q-140 mutation pity: offers in a row with no card of a strain the player holds and hasn't finished.</summary>
    private readonly int[] _mutationDry = new int[SimConstants.MaxPlayers];

    /// <summary>A strain the player holds at least one of, with a set still to complete.</summary>
    private bool IsOpenStrain(int slot, string strainTag)
    {
        int n = StrainCount(slot, strainTag);
        return n > 0 && _content.StrainForTag(strainTag) is StrainDef s && s.Sets.Any(x => x.Count > n);
    }

    /// <summary>
    /// Q-140 (a): an offer with a card of an open strain resets the count; one without adds one, and at
    /// <paramref name="after"/> the last card of the same kind as an open-strain candidate becomes that candidate.
    /// </summary>
    private void MutationPity(int slot, int after, List<(MutationDef M, float Weight)> pool, List<PickCard> cards, ref Pcg32 rng)
    {
        if (cards.Any(c => IsOpenStrain(slot, _content.Mutation(c.Id).Strain)))
        {
            _mutationDry[slot] = 0;
            return;
        }
        var candidates = pool.FindAll(x => IsOpenStrain(slot, x.M.Strain));
        if (candidates.Count == 0) return;
        if (++_mutationDry[slot] < after) return;
        float total = 0f;
        foreach (var x in candidates) total += x.Weight;
        float r = rng.NextFloat() * total;
        MutationDef pick = candidates[^1].M;
        foreach (var x in candidates)
        {
            r -= x.Weight;
            if (r < 0f) { pick = x.M; break; }
        }
        int at = cards.FindLastIndex(c => _content.Mutation(c.Id).Kind == pick.Kind);
        if (at < 0) at = cards.Count - 1;
        if (at < 0) return;
        cards[at] = new PickCard(pick.Id, 0, 0f, ModifierOp.Flat);
        _mutationDry[slot] = 0;
    }

    private void MixMutationHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _mutationDry[p]);
            StateHash.Mix(ref h, _mutations[p].Count);
            foreach (string m in _mutations[p]) StateHash.Mix(ref h, m);
        }
    }
}
