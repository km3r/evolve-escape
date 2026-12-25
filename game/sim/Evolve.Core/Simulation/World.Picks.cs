using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>One card in a level-up offer: a stat boost (stat ID, tier 1–3, value) or, from Issue 5, a mutation.</summary>
public readonly record struct PickCard(string Id, int Tier, float Value, ModifierOp Op);

/// <summary>The cards on offer for a player's oldest pending pick.</summary>
public sealed record PickOffer(PickKind Kind, int Level, IReadOnlyList<PickCard> Cards);

/// <summary>
/// Level-up offers and rerolls (M2 Issue 4; progression.md §2, economy-m2.md §5 and §8). Offers are rolled in the sim
/// on the player's own RNG stream at fixed moments (the break starts, a pick is taken, a reroll), never on read, so
/// clients can look at them freely and replays stay exact. One offer at a time: the oldest queued level first.
/// </summary>
public sealed partial class World
{
    private readonly PickOffer?[] _offer = new PickOffer?[SimConstants.MaxPlayers];
    private readonly int[] _statRerolls = new int[SimConstants.MaxPlayers];
    private readonly int[] _mutationRerolls = new int[SimConstants.MaxPlayers];

    /// <summary>The offer for the player's oldest pending pick, or null (no pick, or not in a break yet).</summary>
    public PickOffer? CurrentOffer(int slot) => _offer[slot];

    /// <summary>The wave number prices and reroll costs use: the wave just played (1 outside runs).</summary>
    public int PriceWave => _run != null ? _waveIndex + 1 : 1;

    /// <summary>What the next reroll of this kind costs the player this break (economy-m2.md §5).</summary>
    public int RerollCost(int slot, PickKind kind)
    {
        RerollRulesDef r = Progression.Rerolls;
        float factor = kind == PickKind.Stat ? r.StatPickFactor : r.MutationPickFactor;
        int k = kind == PickKind.Stat ? _statRerolls[slot] : _mutationRerolls[slot];
        float baseCost = r.Base + r.PerWave * (PriceWave - 1);
        return Math.Max(r.Min, (int)MathF.Round(factor * baseCost * (1f + r.Step * k)));
    }

    /// <summary>
    /// Take card <paramref name="index"/> of the current offer. An implant for a full body slot needs
    /// <paramref name="confirmReplace"/> (the confirm step, progression.md §3.4).
    /// </summary>
    internal ActionResult TakeOffer(int slot, int index, bool confirmReplace = false)
    {
        if (_offer[slot] is not PickOffer offer) return ActionResult.Fail("no pick waiting");
        if (index < 0 || index >= offer.Cards.Count) return ActionResult.Fail("no such card");
        PickCard card = offer.Cards[index];
        if (offer.Kind == PickKind.Mutation && !confirmReplace && ReplacedBy(slot, card.Id) is string old)
            return ActionResult.Fail($"needs confirm: replaces {_content.Mutation(old).Display}");
        if (offer.Kind == PickKind.Stat)
        {
            var pick = new ModifierDef { Stat = card.Id, Op = card.Op, Value = card.Value };
            _modifiers[slot].Add(pick);
            _statPicks[slot].Add((pick, offer.Level)); // the Breakdown's sources (never read by the rules)
        }
        else if (offer.Kind == PickKind.Item) GiveItem(slot, card.Id);
        else GiveMutation(slot, card.Id);
        TakePick(slot, offer.Kind);
        _offer[slot] = null;
        RefreshOffer(slot);
        return ActionResult.Done;
    }

    /// <summary>Pay for a reroll of the current offer and roll new cards.</summary>
    internal ActionResult RerollOffer(int slot)
    {
        if (_offer[slot] is not PickOffer offer) return ActionResult.Fail("no pick waiting");
        if (offer.Kind == PickKind.Item) return ActionResult.Fail("bonus item picks can't be rerolled");
        int cost = RerollCost(slot, offer.Kind);
        if (!TrySpend(slot, cost)) return ActionResult.Fail($"can't afford ({cost})");
        if (offer.Kind == PickKind.Stat) _statRerolls[slot]++;
        else _mutationRerolls[slot]++;
        _offer[slot] = null;
        RefreshOffer(slot);
        return ActionResult.Done;
    }

    /// <summary>At break start: new reroll counters and an offer for everyone with a pick waiting.</summary>
    private void StartBreakOffers()
    {
        Array.Clear(_statRerolls);
        Array.Clear(_mutationRerolls);
        for (int p = 0; p < SimConstants.MaxPlayers; p++) RefreshOffer(p);
    }

    /// <summary>Roll an offer for the oldest pending pick if there isn't one (only in a break).</summary>
    private void RefreshOffer(int slot)
    {
        if (!InBreak || !_active[slot] || _offer[slot] != null || _picks[slot].Count == 0) return;
        PendingPick front = _picks[slot][0];
        _offer[slot] = front.Kind switch
        {
            PickKind.Stat => new PickOffer(PickKind.Stat, front.Level, RollStatCards(slot, front.Level)),
            PickKind.Item => new PickOffer(PickKind.Item, front.Level, RollItemCards(slot, front.Level, front.RarityWeights, front.MinRarity)),
            _ => new PickOffer(PickKind.Mutation, front.Level, RollMutationCards(slot, front.Only)),
        };
        if (_offer[slot] is { Kind: PickKind.Item, Cards.Count: 0 })
        {
            // Nothing valid to offer: the pick is dropped (branch-rewards.md §1.4 pays Extra money instead: Issue 17 data).
            TakePick(slot, PickKind.Item);
            _offer[slot] = null;
            RefreshOffer(slot);
        }
    }

    /// <summary>3 stat cards, no duplicate stats, tier odds by level, ×lean for the player's character (economy-m2.md §8).</summary>
    private List<PickCard> RollStatCards(int slot, int level)
    {
        StatPickPoolDef pool = _content.StatPicks;
        ref Pcg32 rng = ref Rng.Player(slot);
        string? character = _character[slot] >= 0 ? _content.CharacterList[_character[slot]].Id : null;
        int[] odds = pool.TierOdds[0].Weights;
        foreach (TierOddsDef t in pool.TierOdds)
            if (level >= t.FromLevel) odds = t.Weights;
        if (pool.LuckPerPoint > 0f) odds = LuckyOdds(odds, pool.LuckPerPoint * Luck(slot));

        var cards = new List<PickCard>(pool.Cards.Length);
        var used = new bool[pool.Cards.Length];
        for (int c = 0; c < Math.Min(pool.CardsPerOffer, pool.Cards.Length); c++)
        {
            float total = 0f;
            for (int i = 0; i < pool.Cards.Length; i++)
                if (!used[i]) total += Weight(pool.Cards[i]);
            float r = rng.NextFloat() * total;
            int pick = -1;
            for (int i = 0; i < pool.Cards.Length; i++)
            {
                if (used[i]) continue;
                pick = i;
                r -= Weight(pool.Cards[i]);
                if (r < 0f) break;
            }
            used[pick] = true;
            int tier = RollTier(ref rng, odds);
            StatPickCardDef card = pool.Cards[pick];
            cards.Add(new PickCard(card.Stat, tier + 1, card.Values[tier], card.Op));
        }
        return cards;

        float Weight(StatPickCardDef card) => card.Weight * (character != null && Array.IndexOf(card.Lean, character) >= 0 ? pool.LeanMultiplier : 1f);
    }

    private static int RollTier(ref Pcg32 rng, int[] weights)
    {
        int total = 0;
        foreach (int w in weights) total += w;
        int r = rng.NextInt(Math.Max(1, total));
        for (int i = 0; i < weights.Length; i++)
        {
            r -= weights[i];
            if (r < 0) return i;
        }
        return weights.Length - 1;
    }

    private void MixPickHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _statRerolls[p]);
            StateHash.Mix(ref h, _mutationRerolls[p]);
            if (_offer[p] is not PickOffer o)
            {
                StateHash.Mix(ref h, -1);
                continue;
            }
            StateHash.Mix(ref h, o.Level * 4 + (int)o.Kind);
            foreach (PickCard c in o.Cards)
            {
                StateHash.Mix(ref h, c.Id);
                StateHash.Mix(ref h, c.Tier);
                StateHash.Mix(ref h, c.Value);
            }
        }
    }
}
