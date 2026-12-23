using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>
/// Choice points (M3 Issue 9; core-loop.md, branch-rewards.md): in the break before a choice slot, players vote between
/// its valid branches (invalid ones never show, story 61). The vote resolves the tick the break ends: most votes wins, ties
/// are random (votes stream), no votes means the default branch. The winning branch's reward is paid at wave-end step 2b
/// of that wave, only if the wave succeeded (a hard-limit fail loses it, Q-063).
/// </summary>
/// <summary>Why a choice resolved the way it did.</summary>
public enum VoteReason { None, Majority, Tie, NoVotes }

/// <summary>A resolved vote: the reason and a bitmask of the players who voted for the winner.</summary>
public readonly record struct VoteResult(VoteReason Reason, int VoterMask);

public sealed partial class World
{
    /// <summary>Per player: the branch index voted for in the upcoming choice slot, or −1.</summary>
    private readonly int[] _vote = [-1, -1, -1, -1];
    /// <summary>The shop rule block this break uses (Special shop, Issue 10), or null.</summary>
    private string? _breakShopRules;

    /// <summary>The run slot the current break votes on (the next fight), or −1 when it isn't a choice.</summary>
    public int VoteSlot => InBreak && _waveIndex + 1 < _slots.Count && _slots[_waveIndex + 1].IsChoice ? _waveIndex + 1 : -1;

    /// <summary>A player's current vote (branch index in <see cref="SlotAt"/>), −1 for none, or <see cref="NoVote"/>.</summary>
    public int VoteOf(int slot) => _vote[slot];

    /// <summary>How a choice slot's vote resolved (ui-ux §12.4: the wave intro says it): who voted for the winner, and why it won.</summary>
    public VoteResult VoteResultAt(int slot) => slot >= 0 && slot < _voteResults.Length ? _voteResults[slot] : default;

    private VoteResult[] _voteResults = [];

    /// <summary>A player chose not to vote (the last call's "no vote", ui-ux §12.4): counts for nothing, but they're done.</summary>
    public const int NoVote = -2;

    /// <summary>The shop rule block active this break (<c>specialShop</c>), or null.</summary>
    public string? BreakShopRules => _breakShopRules;

    private int PlayersInRun
    {
        get
        {
            int n = 0;
            for (int p = 0; p < SimConstants.MaxPlayers; p++) if (InRun(p)) n++;
            return n;
        }
    }

    /// <summary>An active player who hasn't left the run ("continue without Pn", M5 Issue 8).</summary>
    private bool InRun(int p) => _active[p] && !_left[p];

    /// <summary>The branches of a choice slot that may show (story 61), as indexes into <see cref="RunSlot.Branches"/>; the
    /// slot's fallback (index = branch count) fills in when fewer than 2 are valid.</summary>
    public IReadOnlyList<int> ValidBranches(int index)
    {
        RunSlot s = _slots[index];
        var valid = new List<int>();
        for (int i = 0; i < s.Branches.Length; i++)
            if (s.Branches[i].Reward is not string r || _content.BranchReward(r).ValidFor(PlayersInRun)) valid.Add(i);
        if (valid.Count < 2 && FallbackOf(index) != null) valid.Add(s.Branches.Length);
        return valid;
    }

    /// <summary>A branch of a choice slot by index (the fallback at index = branch count).</summary>
    public BranchDef BranchAt(int index, int branch)
    {
        RunSlot s = _slots[index];
        return branch < s.Branches.Length ? s.Branches[branch] : FallbackOf(index)!;
    }

    private BranchDef? FallbackOf(int index)
    {
        RunSlot s = _slots[index];
        return s.BiomeId != null ? _content.Biome(s.BiomeId).Slots[s.IndexInBiome].Fallback : null;
    }

    /// <summary>Cast (or clear, with −1) a vote for the upcoming choice slot (<c>action/vote</c>).</summary>
    internal ActionResult CastVote(int slot, int branch)
    {
        int vs = VoteSlot;
        if (vs < 0) return ActionResult.Fail("no choice point after this break");
        if (branch != -1 && branch != NoVote && !((List<int>)ValidBranches(vs)).Contains(branch)) return ActionResult.Fail("no such branch");
        _vote[slot] = branch;
        return ActionResult.Done;
    }

    /// <summary>Debug (console <c>branch force</c>): set the branch the upcoming choice slot plays, ignoring votes.</summary>
    public bool ForceBranch(int branch)
    {
        int vs = VoteSlot;
        if (vs < 0 || !((List<int>)ValidBranches(vs)).Contains(branch)) return false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) _vote[p] = _active[p] ? branch : -1;
        return true;
    }

    /// <summary>The break ends: resolve the vote for the next slot (if it's a choice) before its wave loads.</summary>
    private void ResolveVote(int index)
    {
        if (index >= _slots.Count || !_slots[index].IsChoice) { Array.Fill(_vote, -1); return; }
        if (_voteResults.Length != _slots.Count) _voteResults = new VoteResult[_slots.Count];
        IReadOnlyList<int> valid = ValidBranches(index);
        var counts = new Dictionary<int, int>();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && _vote[p] >= 0) counts[_vote[p]] = counts.GetValueOrDefault(_vote[p]) + 1;
        int chosen;
        if (counts.Count == 0)
        {
            chosen = valid[0];
            foreach (int b in valid)
                if (b < _slots[index].Branches.Length && _slots[index].Branches[b].Default) chosen = b;
        }
        else
        {
            int best = 0;
            var tied = new List<int>();
            foreach (int b in valid) // in branch order, so the draw below is deterministic
            {
                int c = counts.GetValueOrDefault(b);
                if (c > best) { best = c; tied.Clear(); }
                if (c == best && c > 0) tied.Add(b);
            }
            chosen = tied.Count == 1 ? tied[0] : tied[Rng.System(RngSystem.Votes).NextInt(tied.Count)];
        }
        _chosenBranch[index] = chosen;
        int mask = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && _vote[p] == chosen) mask |= 1 << p;
        int top = 0, topCount = 0;
        foreach (int c in counts.Values) { if (c > top) { top = c; topCount = 1; } else if (c == top) topCount++; }
        _voteResults[index] = new VoteResult(counts.Count == 0 ? VoteReason.NoVotes : topCount > 1 ? VoteReason.Tie : VoteReason.Majority, mask);
        Array.Fill(_vote, -1);
    }

    /// <summary>The wave of a choice slot, through its chosen branch (the fallback included).</summary>
    private string ChoiceWave(int index) => BranchAt(index, _chosenBranch[index]).Wave;

    /// <summary>Wave-end step 2b (branch-rewards.md §1.3): pay the chosen branch's reward (or a fixed slot's clear reward), only if the wave succeeded.</summary>
    private void PayBranchReward()
    {
        _breakShopRules = null;
        CloseExchange();
        CloseChargeShop();
        RunSlot slot = _slots[_waveIndex];
        string? id = slot.IsChoice ? BranchAt(_waveIndex, _chosenBranch[_waveIndex]).Reward : slot.Reward; // Q-103: a boss slot's clear reward
        if (id == null) return;
        CompiledBranchReward r = _content.BranchReward(id);
        if (_waveTimedOut && !r.Def.KeptOnFail) return; // Q-093: the Exchange opens even after a failed wave
        _breakSellsCharge = r.Def.SellsReviveCharge;
        r.Logic.Pay(r.Params, new RewardContext(this));
        if (_waveIndex < _outcomes.Length) _outcomes[_waveIndex] = _outcomes[_waveIndex] with { RewardPaid = true };
        _events.Add(new SimEvent(SimEventType.WaveEnd, -1, _waveIndex, 0f, 0f, 2f)); // amount 2 = a branch reward paid (HUD banner)
    }

    private void MixChoiceHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++) StateHash.Mix(ref h, _vote[p]);
        foreach (char ch in _breakShopRules ?? "") StateHash.Mix(ref h, ch);
        foreach (VoteResult r in _voteResults) { StateHash.Mix(ref h, (int)r.Reason); StateHash.Mix(ref h, r.VoterMask); }
    }

    private sealed class RewardContext(World world) : IRewardContext
    {
        public int Wave => world.PriceWave;
        public bool Gets(int slot) => slot >= 0 && slot < SimConstants.MaxPlayers && world.InRun(slot); // a player who left gets nothing
        public void GrantCurrency(int slot, int amount) { if (Gets(slot) && amount > 0) world.AddCurrency(slot, amount); }
        public void GrantXp(int slot, float xp) { if (Gets(slot)) world.GiveXp(slot, xp); }
        public float XpToNext(int slot) => world.XpToNext(slot);
        public void QueueItemPick(int slot, int cards, int[] rarityWeights, int minRarity)
        {
            if (Gets(slot)) world._picks[slot].Add(new PendingPick(cards, PickKind.Item, rarityWeights, minRarity));
        }
        public void SetBreakShopRules(string rules) => world._breakShopRules = rules;
        public void OpenExchange() => world.OpenExchange();
        public void Log(string text) { if (world.ProcLog.Enabled) world.ProcLog.Add(world.Tick, 0, "branch reward: " + text); }
    }

    /// <summary>Bonus item cards (branch-rewards.md §1.4): distinct stocked items the player doesn't hold as unique, on the
    /// player's own stream, weighted by rarity, with at least one card of the minimum rarity when the pool has one.</summary>
    private List<PickCard> RollItemCards(int slot, int count, int[]? rarityWeights = null, int minRarity = 0)
    {
        var pool = new List<ItemDef>();
        foreach (ItemDef item in _content.ItemList)
            if (item.Price > 0 && !(item.Unique && _ownedItems[slot].Contains(item.Id)) && IsAvailable(item.Id)) pool.Add(item);
        ref Pcg32 rng = ref Rng.Player(slot);
        var picked = new List<ItemDef>();
        for (int c = 0; c < count && pool.Count > 0; c++)
        {
            int i = WeightedItem(pool, ref rng, it => (rarityWeights is { Length: 3 } wts ? wts[Math.Clamp(it.Rarity, 1, 3) - 1] : 1f) * ItemNudge(slot, it) * RarityLuck(slot, it));
            picked.Add(pool[i]);
            pool.RemoveAt(i);
        }
        if (minRarity > 0 && picked.Count > 0 && !picked.Exists(it => it.Rarity >= minRarity))
        {
            var better = pool.FindAll(it => it.Rarity >= minRarity);
            if (better.Count > 0) picked[^1] = better[rng.NextInt(better.Count)]; // the guaranteed card replaces the last roll
        }
        return picked.ConvertAll(it => new PickCard(it.Id, 1, 0f, ModifierOp.Flat));
    }

    /// <summary>An index into <paramref name="pool"/> drawn by weight (all weights 0 → uniform).</summary>
    private static int WeightedItem(List<ItemDef> pool, ref Pcg32 rng, Func<ItemDef, float> weight)
    {
        float total = 0f;
        foreach (ItemDef it in pool) total += MathF.Max(0f, weight(it));
        if (total <= 0f) return rng.NextInt(pool.Count);
        float r = rng.NextFloat() * total;
        for (int i = 0; i < pool.Count; i++)
        {
            r -= MathF.Max(0f, weight(pool[i]));
            if (r < 0f) return i;
        }
        return pool.Count - 1;
    }
}
