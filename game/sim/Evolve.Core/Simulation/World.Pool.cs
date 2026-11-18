using System;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>A pending "pool for a buy" (coop.md §4): the buyer's card, its fixed price, what each teammate is asked
/// (-1 = not asked), who has said yes (their share + tax is held), the buyer's held part, and when it expires.</summary>
public sealed record TradePool(int Initiator, int Card, string CardId, int Price, int[] Asks, int PaidMask, int OwnPart, int ExpiresAt, bool WasLocked)
{
    public int AskedMask
    {
        get
        {
            int m = 0;
            for (int p = 0; p < Asks.Length; p++) if (Asks[p] > 0) m |= 1 << p;
            return m;
        }
    }

    public bool Funded => (PaidMask & AskedMask) == AskedMask;
}

/// <summary>
/// Pool for a buy (M5 Issue 7, coop.md §4 "Pool for a buy"): at the Exchange the buyer marks a card in their own shop and
/// asks teammates for shares (each ≥ the minimum; Σ ≤ the price). The buyer's part (price − Σ shares) is held at send and
/// the card is locked with its price fixed. Each asked teammate says yes (their share + tax is held) or no (the whole pool
/// cancels). When every share is in, the buyer gets the card as a plain buy; if they can't take it then (no free slot),
/// the last yes is refused until they free one. Expiry, a cancel, the break ending or a leave move nothing.
/// </summary>
public sealed partial class World
{
    private TradePool? _pool;

    /// <summary>The pending pool, or null.</summary>
    public TradePool? PendingPool => _pool;

    /// <summary><c>action/pool</c>: pool for shop card <paramref name="card"/>, asking each teammate <paramref name="asks"/>[p] (0 = not asked).</summary>
    public ActionResult StartPool(int slot, int card, int[] asks)
    {
        if (!ExchangeOpen) return ActionResult.Fail("trading is only at the Exchange");
        if (_pool != null || HasOutgoing(slot)) return ActionResult.Fail("you already have a request waiting");
        if (card < 0 || card >= OfferCount || _shop[slot][card] is not ShopOffer o) return ActionResult.Fail("pick one of your shop cards");
        if (asks.Length != SimConstants.MaxPlayers) return ActionResult.Fail("one ask per player");
        int sum = 0, asked = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (asks[p] <= 0) continue;
            if (p == slot || !InRun(p)) return ActionResult.Fail("ask your teammates");
            if (asks[p] < Exchange.MinAmount) return ActionResult.Fail(Fmt($"each share at least {Exchange.MinAmount}"));
            if (IncomingCount(p) >= Exchange.MaxIncoming) return ActionResult.Fail(Fmt($"P{p + 1} has too many requests waiting"));
            sum += asks[p];
            asked++;
        }
        if (asked == 0) return ActionResult.Fail("ask at least one teammate");
        if (sum > o.Price) return ActionResult.Fail("the shares are more than the price");
        int own = o.Price - sum;
        if (own > _currency[slot]) return ActionResult.Fail(Fmt($"your part is {own}"));
        _currency[slot] -= own; // held
        _shop[slot][card] = o with { Locked = true }; // held as a lock: a reroll keeps it, its price is fixed
        _pool = new TradePool(slot, card, o.Id, o.Price, (int[])asks.Clone(), 0, own, Tick + (int)MathF.Round(Exchange.RequestSeconds * SimConstants.TickRate), o.Locked);
        _events.Add(new SimEvent(SimEventType.Trade, slot, -1, 0f, 0f, o.Price, -1, Flags: (int)TradeEvent.Sent));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(slot)} pools for {o.Id} ({o.Price}): own part {own}"));
        return ActionResult.Done;
    }

    /// <summary>What an asked teammate pays on yes: their share + tax.</summary>
    public int PoolCost(int share) => share + TradeTax(share);

    /// <summary><c>action/pool-answer</c>: an asked teammate says yes (their share + tax is held) or no (the pool cancels).</summary>
    public ActionResult AnswerPool(int slot, bool yes)
    {
        if (_pool is not TradePool b) return ActionResult.Fail("no pool is waiting");
        if (b.Asks[slot] <= 0) return ActionResult.Fail("you weren't asked");
        if ((b.PaidMask & (1 << slot)) != 0) return ActionResult.Fail("already said yes");
        if (!yes)
        {
            EndPool(TradeEvent.Declined, slot);
            return ActionResult.Done;
        }
        int cost = PoolCost(b.Asks[slot]);
        if (cost > _currency[slot]) return ActionResult.Fail(Fmt($"you need {cost}"));
        bool last = (b.PaidMask | 1 << slot) == b.AskedMask;
        if (last && PoolBuyBlocked(b) is string why) return ActionResult.Fail(why); // the buyer must free a slot first
        _currency[slot] -= cost;
        _pool = b = b with { PaidMask = b.PaidMask | 1 << slot };
        if (b.Funded) CompletePool();
        return ActionResult.Done;
    }

    /// <summary><c>action/pool-cancel</c>: the buyer withdraws the pool.</summary>
    public ActionResult CancelPool(int slot)
    {
        if (_pool is not TradePool b || b.Initiator != slot) return ActionResult.Fail("no pool of yours is waiting");
        EndPool(TradeEvent.Cancelled, slot);
        return ActionResult.Done;
    }

    /// <summary>Why the buyer can't take the card right now (a weapon with no free slot, or a character restriction).</summary>
    private string? PoolBuyBlocked(TradePool b)
    {
        if (_shop[b.Initiator][b.Card] is not ShopOffer o || o.Kind != ShopOfferKind.Weapon) return null;
        if (WhyCannotHold(b.Initiator, o.Id) is string cant) return cant;
        if (_loadout[b.Initiator].Count >= _weaponSlots[b.Initiator] && BuyCombinesInto(b.Initiator, b.Card) < 0)
            return Fmt($"P{b.Initiator + 1} needs a free weapon slot first");
        return null;
    }

    private void CompletePool()
    {
        TradePool b = _pool!;
        int buyer = b.Initiator;
        // Everything lands on the price: the buyer's wallet gets the held part and the shares, then a plain buy spends it.
        int shares = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (b.Asks[p] > 0) { shares += b.Asks[p]; _spent[p] += PoolCost(b.Asks[p]); }
        _currency[buyer] += b.OwnPart + shares;
        _shop[buyer][b.Card] = _shop[buyer][b.Card] is ShopOffer o ? o with { Locked = b.WasLocked } : null;
        _pool = null;
        ActionResult r = Buy(buyer, b.Card, "add");
        if (!r.Ok) r = Buy(buyer, b.Card); // a twin combine or a feed, as a plain buy would
        if (!r.Ok) // can't happen after PoolBuyBlocked; refund rather than lose money
        {
            _currency[buyer] -= shares;
            for (int p = 0; p < SimConstants.MaxPlayers; p++) if (b.Asks[p] > 0) { _currency[p] += PoolCost(b.Asks[p]); _spent[p] -= PoolCost(b.Asks[p]); }
        }
        _events.Add(new SimEvent(SimEventType.Trade, buyer, -1, 0f, 0f, b.Price, -1, Flags: (int)TradeEvent.Accepted));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"pool funded: {PlayerName(buyer)} buys {b.CardId} for {b.Price}"));
    }

    /// <summary>Nothing moves: the buyer's part and every held share (+ tax) go back; the card's lock is as it was.</summary>
    private void EndPool(TradeEvent why, int by)
    {
        if (_pool is not TradePool b) return;
        _currency[b.Initiator] += b.OwnPart;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if ((b.PaidMask & (1 << p)) != 0) _currency[p] += PoolCost(b.Asks[p]);
        if (_shop[b.Initiator][b.Card] is ShopOffer o) _shop[b.Initiator][b.Card] = o with { Locked = b.WasLocked };
        _pool = null;
        _events.Add(new SimEvent(SimEventType.Trade, b.Initiator, -1, 0f, 0f, 0f, by, Flags: (int)why));
    }

    private void TickPool()
    {
        if (_pool is TradePool b && Tick >= b.ExpiresAt) EndPool(TradeEvent.Expired, -1);
    }

    private bool HasOutgoing(int slot)
    {
        foreach (TradeRequest t in _trades) if (t.From == slot) return true;
        return _pool?.Initiator == slot;
    }

    private int IncomingCount(int slot)
    {
        int n = 0;
        foreach (TradeRequest t in _trades) if (t.To == slot) n++;
        if (_pool is TradePool b && b.Asks[slot] > 0) n++;
        return n;
    }

    private void MixPoolHash(ref ulong h)
    {
        if (_pool is not TradePool b) { StateHash.Mix(ref h, -1); return; }
        StateHash.Mix(ref h, b.Initiator);
        StateHash.Mix(ref h, b.Card);
        StateHash.Mix(ref h, b.Price);
        foreach (int a in b.Asks) StateHash.Mix(ref h, a);
        StateHash.Mix(ref h, b.PaidMask);
        StateHash.Mix(ref h, b.OwnPart);
        StateHash.Mix(ref h, b.ExpiresAt);
        StateHash.Mix(ref h, b.WasLocked ? 1 : 0);
    }
}
