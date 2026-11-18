using System;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>
/// One player's between-wave action (M2 Issue 2): a pick, a purchase, ready… Actions are commands: validated in the
/// sim, recorded in replays and replayed before their tick, so a break plays back bit for bit (PRD module 6).
/// <see cref="Target"/> and <see cref="Index"/> are the action's arguments (an offer index, a weapon slot, a content ID).
/// </summary>
public readonly record struct BreakCommand(int Slot, string Action, string? Target = null, int Index = -1);

/// <summary>An action's verdict: done, or rejected with a reason shown to the player (can't afford, no slot…).</summary>
public readonly record struct ActionResult(bool Ok, string? Reason)
{
    public static readonly ActionResult Done = new(true, null);
    public static ActionResult Fail(string reason) => new(false, reason);
}

/// <summary>
/// A between-wave action, registered by ID (<c>action/…</c>) like other plug-ins, so new break mechanics (trades,
/// votes, fusion) are new actions, not edits to the break loop. Contract: deterministic, and a rejected command
/// changes nothing (the state hash is unchanged). The action contract tests check both for every registered action.
/// </summary>
public interface IBreakAction
{
    /// <summary><c>action/&lt;name&gt;</c>.</summary>
    string Id { get; }

    /// <summary>Validate and apply. The world has already checked the phase and that the slot is an active player.</summary>
    ActionResult Run(World world, in BreakCommand command);
}

/// <summary>
/// <c>action/pick</c>: take card <c>Index</c> of the player's current level-up offer (M2 Issue 4). An implant for a full
/// body slot needs <c>Target = "replace"</c>: the confirm (Issue 6).
/// </summary>
public sealed class PickAction : IBreakAction
{
    public string Id => "action/pick";
    public ActionResult Run(World world, in BreakCommand c) => world.TakeOffer(c.Slot, c.Index, confirmReplace: c.Target == "replace");
}

/// <summary><c>action/reroll-pick</c>: pay to reroll the current level-up offer; the cost rises with each reroll this break.</summary>
public sealed class RerollPickAction : IBreakAction
{
    public string Id => "action/reroll-pick";
    public ActionResult Run(World world, in BreakCommand c) => world.RerollOffer(c.Slot);
}

/// <summary><c>action/buy</c>: buy shop card <c>Index</c> (M2 Issue 8).</summary>
public sealed class BuyAction : IBreakAction
{
    public string Id => "action/buy";
    public ActionResult Run(World world, in BreakCommand c) => world.Buy(c.Slot, c.Index, c.Target);
}

/// <summary><c>action/buy-fuse</c>: buy shop card <c>Index</c> and fuse it into held weapon <c>Target</c> (a number) by recipe (Q-109).</summary>
public sealed class BuyFuseAction : IBreakAction
{
    public string Id => "action/buy-fuse";

    public ActionResult Run(World world, in BreakCommand c) =>
        int.TryParse(c.Target, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int held)
            ? world.BuyFuse(c.Slot, c.Index, held)
            : ActionResult.Fail("pick the weapon to fuse with");
}

/// <summary><c>action/sell</c>: sell the weapon at loadout index <c>Index</c> for a share of its current price.</summary>
public sealed class SellAction : IBreakAction
{
    public string Id => "action/sell";
    public ActionResult Run(World world, in BreakCommand c) => world.Sell(c.Slot, c.Index);
}

/// <summary><c>action/reroll-shop</c>: pay to restock every unlocked card; the cost rises with each reroll this break.</summary>
public sealed class RerollShopAction : IBreakAction
{
    public string Id => "action/reroll-shop";
    public ActionResult Run(World world, in BreakCommand c) => world.RerollShop(c.Slot);
}

/// <summary><c>action/lock</c>: lock or unlock shop card <c>Index</c>; locked cards survive rerolls and the next break.</summary>
public sealed class LockAction : IBreakAction
{
    public string Id => "action/lock";
    public ActionResult Run(World world, in BreakCommand c) => world.ToggleLock(c.Slot, c.Index);
}

/// <summary><c>action/combine</c>: combine the weapon at loadout index <c>Index</c> with its twin into one tier higher (M2 Issue 10).</summary>
public sealed class CombineAction : IBreakAction
{
    public string Id => "action/combine";
    public ActionResult Run(World world, in BreakCommand c) => world.Combine(c.Slot, c.Index, c.Target);
}

/// <summary><c>action/fuse</c>: fuse the weapons at loadout indexes <c>Index</c> and <c>Target</c> (a number) by their recipe (M2 Issue 11).</summary>
public sealed class FuseAction : IBreakAction
{
    public string Id => "action/fuse";

    public ActionResult Run(World world, in BreakCommand c) =>
        int.TryParse(c.Target, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int other)
            ? world.Fuse(c.Slot, c.Index, other)
            : ActionResult.Fail("pick two of your weapons");
}

/// <summary><c>action/ready</c>: this player is done with the break (Index 0 = not ready again).</summary>
public sealed class ReadyAction : IBreakAction
{
    public string Id => "action/ready";

    public ActionResult Run(World world, in BreakCommand c)
    {
        bool ready = c.Index != 0;
        if (world.IsReady(c.Slot) == ready) return ActionResult.Fail(ready ? "already ready" : "not ready");
        world.SetReady(c.Slot, ready);
        return ActionResult.Done;
    }
}

/// <summary><c>action/gift</c> (M5 Issue 6): offer <c>Target</c> currency (a number) to player <c>Index</c> (0-based slot).</summary>
public sealed class GiftAction : IBreakAction
{
    public string Id => "action/gift";

    public ActionResult Run(World world, in BreakCommand c) =>
        int.TryParse(c.Target, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int amount)
            ? world.SendGift(c.Slot, c.Index, amount)
            : ActionResult.Fail("pick an amount");
}

/// <summary><c>action/pass</c> (M5 Issue 7): pass loadout weapon <c>Target</c> (a number) to player <c>Index</c> (0-based slot) for the fee.</summary>
public sealed class PassAction : IBreakAction
{
    public string Id => "action/pass";

    public ActionResult Run(World world, in BreakCommand c) =>
        int.TryParse(c.Target, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int weapon)
            ? world.SendPass(c.Slot, c.Index, weapon)
            : ActionResult.Fail("pick a weapon");
}

/// <summary><c>action/pool</c> (M5 Issue 7): pool for shop card <c>Index</c>; <c>Target</c> = the ask per player slot, "0,20,15,0".</summary>
public sealed class PoolAction : IBreakAction
{
    public string Id => "action/pool";

    public ActionResult Run(World world, in BreakCommand c)
    {
        string[] parts = (c.Target ?? "").Split(',');
        var asks = new int[SimConstants.MaxPlayers];
        if (parts.Length != asks.Length) return ActionResult.Fail("one ask per player");
        for (int i = 0; i < asks.Length; i++)
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out asks[i]))
                return ActionResult.Fail("asks are numbers");
        return world.StartPool(c.Slot, c.Index, asks);
    }
}

/// <summary><c>action/pool-answer</c>: <c>Target</c> "accept" (pay your share + tax) or "decline" (the pool cancels).</summary>
public sealed class PoolAnswerAction : IBreakAction
{
    public string Id => "action/pool-answer";

    public ActionResult Run(World world, in BreakCommand c) => c.Target switch
    {
        "accept" => world.AnswerPool(c.Slot, true),
        "decline" => world.AnswerPool(c.Slot, false),
        _ => ActionResult.Fail("accept or decline"),
    };
}

/// <summary><c>action/pool-cancel</c>: the buyer withdraws the pool.</summary>
public sealed class PoolCancelAction : IBreakAction
{
    public string Id => "action/pool-cancel";
    public ActionResult Run(World world, in BreakCommand c) => world.CancelPool(c.Slot);
}

/// <summary><c>action/trade-answer</c>: answer request <c>Index</c> (its id): <c>Target</c> "accept" or "decline".</summary>
public sealed class TradeAnswerAction : IBreakAction
{
    public string Id => "action/trade-answer";

    public ActionResult Run(World world, in BreakCommand c) => c.Target switch
    {
        "accept" => world.AnswerTrade(c.Slot, c.Index, true),
        "decline" => world.AnswerTrade(c.Slot, c.Index, false),
        _ => ActionResult.Fail("accept or decline"),
    };
}

/// <summary><c>action/trade-cancel</c>: the sender withdraws request <c>Index</c> (its id).</summary>
public sealed class TradeCancelAction : IBreakAction
{
    public string Id => "action/trade-cancel";
    public ActionResult Run(World world, in BreakCommand c) => world.CancelTrade(c.Slot, c.Index);
}

/// <summary><c>action/charge-buy</c> (M5 Issue 3): start a team revive-charge purchase (solo: buy it).</summary>
public sealed class ChargeBuyAction : IBreakAction
{
    public string Id => "action/charge-buy";
    public ActionResult Run(World world, in BreakCommand c) => world.StartChargeBuy(c.Slot);
}

/// <summary><c>action/charge-answer</c>: <c>Target</c> "accept" or "decline" the pending charge purchase.</summary>
public sealed class ChargeAnswerAction : IBreakAction
{
    public string Id => "action/charge-answer";

    public ActionResult Run(World world, in BreakCommand c) => c.Target switch
    {
        "accept" => world.AnswerChargeBuy(c.Slot, true),
        "decline" => world.AnswerChargeBuy(c.Slot, false),
        _ => ActionResult.Fail("accept or decline"),
    };
}

/// <summary><c>action/charge-cancel</c>: the initiator withdraws the pending charge purchase.</summary>
public sealed class ChargeCancelAction : IBreakAction
{
    public string Id => "action/charge-cancel";
    public ActionResult Run(World world, in BreakCommand c) => world.WithdrawChargeBuy(c.Slot);
}

/// <summary><c>action/vote</c>: vote for branch <c>Index</c> of the upcoming choice point (−1 clears the vote, −2 = no vote; M3 Issue 9).</summary>
public sealed class VoteAction : IBreakAction
{
    public string Id => "action/vote";
    public ActionResult Run(World world, in BreakCommand c) => world.CastVote(c.Slot, c.Index);
}
