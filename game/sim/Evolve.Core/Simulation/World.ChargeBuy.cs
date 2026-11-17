using System;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>A pending team revive-charge purchase (coop.md "Buying revive charges"): who started it, the price, each
/// payer's held share, who has said yes, and when it expires.</summary>
public sealed record ChargePurchase(int Initiator, int Price, int[] Shares, int ConfirmedMask, int ExpiresAt)
{
    public int PayerMask
    {
        get
        {
            int m = 0;
            for (int p = 0; p < Shares.Length; p++) if (Shares[p] >= 0) m |= 1 << p;
            return m;
        }
    }

    /// <summary>True when every payer has said yes.</summary>
    public bool AllConfirmed => (ConfirmedMask & PayerMask) == PayerMask;
}

/// <summary>What the charge card shows (ui-ux §22.2): offered this break, the price, each payer's share (-1 = not a
/// payer), and why it can't be bought now (null = it can).</summary>
public readonly record struct ChargeOffer(bool Offered, int Price, int[] Shares, string? Blocked);

/// <summary>
/// Buying revive charges (M5 Issue 3; Q-038, Q-054, Q-065, Q-150): a team card in breaks whose reward sells it (Special
/// shop). Any player starts it; the price splits evenly over the players still in (remainder 1 each in slot order), a
/// player short of their share pays all they have and the gap is re-split among the others. Shares are held at start;
/// every other payer confirms or declines in their own panel. All yes = +1 charge; any no, a cancel, expiry or the break
/// ending = nothing paid. Solo: one press buys it.
/// </summary>
public sealed partial class World
{
    private bool _breakSellsCharge;
    private int _chargesBoughtRun, _chargesBoughtBreak;
    private ChargePurchase? _chargeBuy;

    /// <summary>The pending purchase, or null.</summary>
    public ChargePurchase? PendingChargeBuy => _chargeBuy;

    private ReviveChargeShopDef ChargeRules => _content.Shop.ReviveCharge;

    /// <summary>The charge card for this break (the price and split are recomputed live until a purchase starts).</summary>
    public ChargeOffer ChargeOfferNow
    {
        get
        {
            if (!InBreak || !_breakSellsCharge) return new ChargeOffer(false, 0, [], null);
            int price = ChargePrice();
            int[]? shares = SplitCharge(price);
            string? blocked = _chargeBuy != null ? "a buy is already waiting"
                : _chargesBoughtBreak >= ChargeRules.MaxPerBreak ? "one per break"
                : shares == null ? "team can't afford it" : null;
            return new ChargeOffer(true, price, shares ?? EmptyShares(), blocked);
        }
    }

    private static int[] EmptyShares() => [-1, -1, -1, -1];

    /// <summary>round(T3 price this wave × t3PriceMult × teamPriceMult[k] × (1 + risePerBuy × bought)), k = players still in.</summary>
    private int ChargePrice()
    {
        ReviveChargeShopDef r = ChargeRules;
        int k = Math.Max(1, PlayersInRun);
        float team = r.TeamPriceMult.Length == 0 ? 1f : r.TeamPriceMult[Math.Clamp(k, 1, r.TeamPriceMult.Length) - 1];
        return (int)MathF.Round(WeaponPrice(3) * r.T3PriceMult * team * (1f + r.RisePerBuy * _chargesBoughtRun), MidpointRounding.AwayFromZero);
    }

    /// <summary>The split (Q-065), or null when the team's money doesn't cover the price.</summary>
    private int[]? SplitCharge(int price)
    {
        int[] shares = EmptyShares();
        int total = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (InRun(p)) { shares[p] = 0; total += _currency[p]; }
        if (total < price) return null;
        int left = price;
        int open = 0; // payers who can still take more
        for (int p = 0; p < SimConstants.MaxPlayers; p++) if (shares[p] >= 0) open |= 1 << p;
        while (left > 0 && open != 0)
        {
            int n = System.Numerics.BitOperations.PopCount((uint)open), each = left / n, extra = left % n;
            int nextOpen = open;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if ((open & (1 << p)) == 0) continue;
                int want = each + (extra-- > 0 ? 1 : 0), can = _currency[p] - shares[p];
                int pay = Math.Min(want, can);
                shares[p] += pay;
                left -= pay;
                if (shares[p] >= _currency[p]) nextOpen &= ~(1 << p); // tapped out: the gap goes to the others
            }
            open = nextOpen;
        }
        return left == 0 ? shares : null;
    }

    /// <summary><c>action/charge-buy</c>: start a purchase (solo: buy at once).</summary>
    public ActionResult StartChargeBuy(int slot)
    {
        ChargeOffer offer = ChargeOfferNow;
        if (!offer.Offered) return ActionResult.Fail("no revive charges for sale here");
        if (!InRun(slot)) return ActionResult.Fail("you left the run");
        if (offer.Blocked is string why) return ActionResult.Fail(why);
        int[] shares = (int[])offer.Shares.Clone();
        for (int p = 0; p < SimConstants.MaxPlayers; p++) if (shares[p] > 0) _currency[p] -= shares[p]; // held
        _chargeBuy = new ChargePurchase(slot, offer.Price, shares, 1 << slot,
            Tick + (int)MathF.Round(ChargeRules.ConfirmSeconds * SimConstants.TickRate));
        _events.Add(new SimEvent(SimEventType.ChargeBuy, slot, 0, 0f, 0f, offer.Price, Flags: (int)TradeEvent.Sent));
        if (_chargeBuy.AllConfirmed) CompleteChargeBuy(); // solo (or everyone else tapped out of the split... still asked)
        return ActionResult.Done;
    }

    /// <summary><c>action/charge-answer</c>: a payer says yes or no.</summary>
    public ActionResult AnswerChargeBuy(int slot, bool yes)
    {
        if (_chargeBuy is not ChargePurchase b) return ActionResult.Fail("no purchase is waiting");
        if (b.Shares[slot] < 0) return ActionResult.Fail("you're not paying for this one");
        if ((b.ConfirmedMask & (1 << slot)) != 0) return ActionResult.Fail("already said yes");
        if (!yes)
        {
            CancelChargeBuy(TradeEvent.Declined, slot);
            return ActionResult.Done;
        }
        _chargeBuy = b with { ConfirmedMask = b.ConfirmedMask | 1 << slot };
        if (_chargeBuy.AllConfirmed) CompleteChargeBuy();
        return ActionResult.Done;
    }

    /// <summary><c>action/charge-cancel</c>: the initiator withdraws it.</summary>
    public ActionResult WithdrawChargeBuy(int slot)
    {
        if (_chargeBuy is not ChargePurchase b) return ActionResult.Fail("no purchase is waiting");
        if (b.Initiator != slot) return ActionResult.Fail("only who started it can cancel");
        CancelChargeBuy(TradeEvent.Cancelled, slot);
        return ActionResult.Done;
    }

    private void CompleteChargeBuy()
    {
        ChargePurchase b = _chargeBuy!;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) if (b.Shares[p] > 0) _spent[p] += b.Shares[p];
        _reviveCharges = ReviveCharges + 1;
        _chargesBoughtRun++;
        _chargesBoughtBreak++;
        _chargeBuy = null;
        _events.Add(new SimEvent(SimEventType.ChargeBuy, b.Initiator, 0, 0f, 0f, b.Price, Flags: (int)TradeEvent.Accepted));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"revive charge bought for {b.Price} (charges {ReviveCharges})"));
    }

    /// <summary>Nothing paid: every held share goes back.</summary>
    private void CancelChargeBuy(TradeEvent why, int by)
    {
        if (_chargeBuy is not ChargePurchase b) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) if (b.Shares[p] > 0) _currency[p] += b.Shares[p];
        _chargeBuy = null;
        _events.Add(new SimEvent(SimEventType.ChargeBuy, b.Initiator, by, 0f, 0f, 0f, Flags: (int)why));
    }

    /// <summary>Break tick: the confirm window runs out (commands come first, so a yes on the last tick wins).</summary>
    private void TickChargeBuy()
    {
        if (_chargeBuy is ChargePurchase b && Tick >= b.ExpiresAt) CancelChargeBuy(TradeEvent.Expired, -1);
    }

    /// <summary>The break ends: a pending purchase cancels; next break starts fresh.</summary>
    private void CloseChargeShop()
    {
        CancelChargeBuy(TradeEvent.Expired, -1);
        _breakSellsCharge = false;
        _chargesBoughtBreak = 0;
    }

    private void MixChargeHash(ref ulong h)
    {
        StateHash.Mix(ref h, _breakSellsCharge ? 1 : 0);
        StateHash.Mix(ref h, _chargesBoughtRun);
        StateHash.Mix(ref h, _chargesBoughtBreak);
        if (_chargeBuy is not ChargePurchase b) { StateHash.Mix(ref h, -1); return; }
        StateHash.Mix(ref h, b.Initiator);
        StateHash.Mix(ref h, b.Price);
        foreach (int s in b.Shares) StateHash.Mix(ref h, s);
        StateHash.Mix(ref h, b.ConfirmedMask);
        StateHash.Mix(ref h, b.ExpiresAt);
    }
}
