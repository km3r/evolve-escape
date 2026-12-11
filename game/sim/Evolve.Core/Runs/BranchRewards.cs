using System;
using Evolve.Core.Effects;

namespace Evolve.Core.Runs;

/// <summary>What a branch reward may do when its wave is cleared (wave-end step 2b, branch-rewards.md §1.3).</summary>
public interface IRewardContext
{
    /// <summary>The wave number just cleared (1-based), for wave-scaled amounts.</summary>
    int Wave { get; }
    /// <summary>Players who get rewards: every active run player.</summary>
    bool Gets(int slot);
    void GrantCurrency(int slot, int amount);
    void GrantXp(int slot, float xp);
    /// <summary>XP from the player's level to the next.</summary>
    float XpToNext(int slot);
    /// <summary>Queue a free item pick of <paramref name="cards"/> cards after the level-up picks (step 6).</summary>
    void QueueItemPick(int slot, int cards, int[] rarityWeights, int minRarity);
    /// <summary>This break uses a named shop rule block (<c>specialShop</c>, Issue 10). Unknown names are ignored.</summary>
    void SetBreakShopRules(string rules);
    /// <summary>Open Exchange trading for this break (M5 Issue 6); a no-op when fewer than 2 players are still in.</summary>
    void OpenExchange();
    void Log(string text);
}

/// <summary>
/// A branch reward's logic (<c>reward/…</c>, M3 Issue 9; branch-rewards.md §8). Rows in <c>registries/branch-rewards.json</c>
/// point at one by ID with their own parameters; a new reward is a new row, and a plug-in only when its logic is new.
/// Pure and deterministic: everything goes through the context; it pays only when its wave succeeded.
/// </summary>
public interface IBranchReward
{
    string Id { get; }
    Type ParamsType { get; }
    /// <summary>The reward pays nothing (the Normal branch): no prize chip, no reward mark in results (N1 Issue 10).</summary>
    bool IsNone { get; }
    void Validate(object parameters, ParamValidation validation);
    void Pay(object parameters, IRewardContext context);
}

public abstract class BranchReward<TParams> : IBranchReward where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);
    public virtual bool IsNone => false;
    void IBranchReward.Validate(object p, ParamValidation v) => Validate((TParams)p, v);
    void IBranchReward.Pay(object p, IRewardContext c) => Pay((TParams)p, c);
    protected virtual void Validate(TParams p, ParamValidation v) { }
    protected abstract void Pay(TParams p, IRewardContext c);
}

public sealed record NoParams;

/// <summary><c>reward/none</c>: the Normal branch; the safer wave is the reward.</summary>
public sealed class NoReward : BranchReward<NoParams>
{
    public override string Id => "reward/none";
    public override bool IsNone => true;
    protected override void Pay(NoParams p, IRewardContext c) { }
}

public sealed record GrantCurrencyRewardParams
{
    /// <summary>[wave, amount] points, linear in between, flat past the ends (branch-rewards.md §1.2).</summary>
    public required float[][] AmountByWave { get; init; }
}

/// <summary><c>reward/grant-currency</c>: Extra money, the same amount to each player (fixed rewards aren't player-scaled).</summary>
public sealed class GrantCurrencyReward : BranchReward<GrantCurrencyRewardParams>
{
    public override string Id => "reward/grant-currency";

    protected override void Validate(GrantCurrencyRewardParams p, ParamValidation v)
    {
        if (p.AmountByWave.Length == 0) v.Error("amountByWave", "needs at least one [wave, amount] point");
        for (int i = 0; i < p.AmountByWave.Length; i++)
            if (p.AmountByWave[i].Length != 2 || p.AmountByWave[i][1] < 0f || (i > 0 && p.AmountByWave[i][0] <= p.AmountByWave[i - 1][0]))
                v.Error("amountByWave", "points are [wave, amount ≥ 0] with waves increasing");
    }

    public static int AmountAt(GrantCurrencyRewardParams p, int wave)
    {
        float[][] pts = p.AmountByWave;
        if (wave <= pts[0][0]) return (int)MathF.Round(pts[0][1]);
        for (int i = 1; i < pts.Length; i++)
            if (wave <= pts[i][0])
            {
                float t = (wave - pts[i - 1][0]) / (pts[i][0] - pts[i - 1][0]);
                return (int)MathF.Round(pts[i - 1][1] + (pts[i][1] - pts[i - 1][1]) * t);
            }
        return (int)MathF.Round(pts[^1][1]);
    }

    protected override void Pay(GrantCurrencyRewardParams p, IRewardContext c)
    {
        int amount = AmountAt(p, c.Wave);
        for (int s = 0; s < Simulation.SimConstants.MaxPlayers; s++)
            if (c.Gets(s)) c.GrantCurrency(s, amount);
        c.Log($"extra money: {amount} each");
    }
}

public sealed record GrantXpRewardParams
{
    /// <summary>Share of the player's current level-to-next XP.</summary>
    public required float FractionOfLevel { get; init; }
}

/// <summary><c>reward/grant-xp</c>: Extra XP, a share of each player's next level (it can add a level-up to this break).</summary>
public sealed class GrantXpReward : BranchReward<GrantXpRewardParams>
{
    public override string Id => "reward/grant-xp";

    protected override void Validate(GrantXpRewardParams p, ParamValidation v)
    {
        if (p.FractionOfLevel is <= 0f or > 3f) v.Error("fractionOfLevel", "must be above 0 and at most 3");
    }

    protected override void Pay(GrantXpRewardParams p, IRewardContext c)
    {
        for (int s = 0; s < Simulation.SimConstants.MaxPlayers; s++)
            if (c.Gets(s)) c.GrantXp(s, c.XpToNext(s) * p.FractionOfLevel);
        c.Log($"extra XP: {p.FractionOfLevel:0.##} of a level each");
    }
}

public sealed record ItemPickRewardParams
{
    public int Cards { get; init; } = 3;
    /// <summary>Card weights by item rarity 1 / 2 / 3 (branch-rewards.md §1.4: 40 / 45 / 15). Empty = equal.</summary>
    public int[] RarityWeights { get; init; } = [];
    /// <summary>At least one card of this rarity or higher (0 = no rule).</summary>
    public int MinRarityCard { get; init; }
}

/// <summary><c>reward/item-pick</c>: Bonus item, a free pick of a few item cards after the level-ups (§1.4).</summary>
public sealed class ItemPickReward : BranchReward<ItemPickRewardParams>
{
    public override string Id => "reward/item-pick";

    protected override void Validate(ItemPickRewardParams p, ParamValidation v)
    {
        if (p.Cards is < 1 or > 5) v.Error("cards", "must be 1-5");
        if (p.RarityWeights.Length is not (0 or 3) || Array.Exists(p.RarityWeights, x => x < 0)) v.Error("rarityWeights", "3 weights >= 0 (rarity 1-3), or none");
    }

    protected override void Pay(ItemPickRewardParams p, IRewardContext c)
    {
        for (int s = 0; s < Simulation.SimConstants.MaxPlayers; s++)
            if (c.Gets(s)) c.QueueItemPick(s, p.Cards, p.RarityWeights, p.MinRarityCard);
    }
}

public sealed record ShopRulesRewardParams
{
    /// <summary>The shop.json rule block this break uses (<c>specialShop</c>).</summary>
    public required string Rules { get; init; }
}

/// <summary><c>reward/shop-rules</c>: Special shop (the rules land with M3 Issue 10).</summary>
public sealed class ShopRulesReward : BranchReward<ShopRulesRewardParams>
{
    public override string Id => "reward/shop-rules";
    protected override void Pay(ShopRulesRewardParams p, IRewardContext c) => c.SetBreakShopRules(p.Rules);
}

/// <summary><c>reward/exchange</c>: a normal shop plus trading (M5 Issue 6, coop.md §4): gifts with a tax, answered in each receiver's panel.</summary>
public sealed class ExchangeReward : BranchReward<NoParams>
{
    public override string Id => "reward/exchange";

    protected override void Pay(NoParams p, IRewardContext c)
    {
        c.OpenExchange();
        c.Log("exchange: trading open this break");
    }
}

/// <summary>A branch validity check (<c>branch-condition/…</c>, story 61): invalid branches never show.</summary>
public interface IBranchCondition
{
    string Id { get; }
    Type ParamsType { get; }
    void Validate(object parameters, ParamValidation validation);
    /// <param name="playersInRun">Run players minus any who left for good ("continue without Pn", M5).</param>
    bool Holds(object parameters, int playersInRun);
}

public sealed record MinPlayersParams
{
    public required int Min { get; init; }
}

/// <summary><c>branch-condition/min-active-players</c>: the branch needs at least this many players in the run (Exchange: 2).</summary>
public sealed class MinPlayersCondition : IBranchCondition
{
    public string Id => "branch-condition/min-active-players";
    public Type ParamsType => typeof(MinPlayersParams);
    public void Validate(object p, ParamValidation v)
    {
        if (((MinPlayersParams)p).Min is < 1 or > 4) v.Error("min", "must be 1-4");
    }
    public bool Holds(object p, int playersInRun) => playersInRun >= ((MinPlayersParams)p).Min;
}
