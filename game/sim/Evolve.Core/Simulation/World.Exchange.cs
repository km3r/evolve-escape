using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>What an Exchange request moves (M5 Issue 6 gifts; pools and weapon passes arrive in Issue 7).</summary>
public enum TradeKind
{
    Gift,
    /// <summary>Pass a weapon (M5 Issue 7): the weapon and the sender's fee are held; the receiver gets the weapon.</summary>
    Pass,
}

/// <summary>
/// One pending Exchange request (coop.md §4 handshake). The sender's money is held (taken from the wallet at send and
/// given back if nothing moves), so nothing else in the break can spend it.
/// </summary>
public readonly record struct TradeRequest(int Id, TradeKind Kind, int From, int To, int Amount, int ExpiresAt)
{
    /// <summary>A pass: the held weapon (out of the sender's loadout until the request ends). Amount = the fee.</summary>
    public WeaponSlot Weapon { get; init; }
}

/// <summary>A weapon-pass preview: the fee the sender pays, and why it can't be sent (null = it can).</summary>
public readonly record struct PassPreview(int Fee, string? Blocked);

/// <summary>A gift preview for the sender's panel: the tax, what arrives, and why it can't be sent (null = it can).</summary>
public readonly record struct GiftPreview(int Amount, int Tax, int Receives, string? Blocked);

/// <summary>
/// The Exchange (M5 Issue 6, coop.md "Sharing and trading", Q-044): in the break after an Exchange branch, a player can
/// gift currency to a teammate. The sender sees the tax first; the receiver accepts or declines in their own panel;
/// requests expire, and every pending one ends with nothing moved when the break ends. Tax maths is integer (per-mille),
/// so it is exact for every rate in range (QA G08).
/// </summary>
public sealed partial class World
{
    private bool _exchangeOpen;
    private readonly List<TradeRequest> _trades = [];
    private int _nextTradeId;

    /// <summary>True in a break where trading is open (the Exchange branch was won and 2+ players are still in).</summary>
    public bool ExchangeOpen => InBreak && _exchangeOpen;

    /// <summary>Pending requests, oldest first.</summary>
    public IReadOnlyList<TradeRequest> Trades => _trades;

    private ExchangeDef Exchange => _content.Shop.Exchange;

    /// <summary>The tax on moving <paramref name="amount"/>: ceil(rate × amount), so any taxed move costs at least 1.</summary>
    public int TradeTax(int amount)
    {
        if (amount <= 0) return 0;
        long pm = Exchange.TaxPerMille;
        return (int)((amount * pm + 999) / 1000);
    }

    /// <summary>Currency held in this player's pending outgoing requests (already out of their wallet).</summary>
    public int HeldCurrency(int slot)
    {
        int held = 0;
        foreach (TradeRequest t in _trades)
            if (t.From == slot) held += t.Amount;
        return held;
    }

    /// <summary>The weapon at <paramref name="index"/>'s current shop price (Evolved: by its level, as selling, Q-109).</summary>
    private int ShopPriceOf(int slot, int index)
    {
        WeaponSlot w = _loadout[slot][index];
        return WeaponPrice(IsEvolved(w.Weapon) ? Math.Min(4, w.Tier + ShopRules.EvolvedSellTierOffset) : w.Tier);
    }

    /// <summary>The pass fee: max(ceil(passFeeRate × price), tax(sell value)), so passing never beats sell-then-gift (coop.md §4).</summary>
    public int PassFee(int slot, int index)
    {
        if (index < 0 || index >= _loadout[slot].Count) return 0;
        long pm = (int)MathF.Round(Exchange.PassFeeRate * 1000f);
        int byPrice = (int)((ShopPriceOf(slot, index) * pm + 999) / 1000);
        return Math.Max(byPrice, TradeTax(SellValue(slot, index)));
    }

    /// <summary>What passing weapon <paramref name="index"/> from <paramref name="from"/> to <paramref name="to"/> would cost, or why not.</summary>
    public PassPreview PreviewPass(int from, int to, int index)
    {
        if (index < 0 || index >= _loadout[from].Count) return new PassPreview(0, "pick one of your weapons");
        int fee = PassFee(from, index);
        return new PassPreview(fee, PassBlocked(from, to, index, fee));
    }

    private string? PassBlocked(int from, int to, int index, int fee)
    {
        if (QueueBlocked(from, to) is string why) return why;
        if (_loadout[from].Count == 1) return "you need at least one weapon";
        if (fee > _currency[from]) return Fmt($"the fee is {fee}");
        return ReceiverBlocked(to, _content.WeaponList[_loadout[from][index].Weapon].Id);
    }

    /// <summary>Why <paramref name="to"/> can't take this weapon now (null = they can): no free slot, or their character can't use it.</summary>
    private string? ReceiverBlocked(int to, string weaponId)
    {
        if (WhyCannotHold(to, weaponId) is string cant) return Fmt($"P{to + 1}: {cant}");
        if (_loadout[to].Count >= _weaponSlots[to]) return Fmt($"P{to + 1}'s weapon slots are full");
        return null;
    }

    /// <summary><c>action/pass</c>: offer weapon <paramref name="index"/> to <paramref name="to"/>; the weapon and the fee are held.</summary>
    public ActionResult SendPass(int from, int to, int index)
    {
        PassPreview pv = PreviewPass(from, to, index);
        if (pv.Blocked is string why) return ActionResult.Fail(why);
        WeaponSlot weapon = _loadout[from][index];
        _loadout[from].RemoveAt(index); // held: can't be sold, fused or fed while the request waits
        RefreshCountModifiers(from);
        _currency[from] -= pv.Fee;
        var t = new TradeRequest(_nextTradeId++, TradeKind.Pass, from, to, pv.Fee, Tick + (int)MathF.Round(Exchange.RequestSeconds * SimConstants.TickRate)) { Weapon = weapon };
        _trades.Add(t);
        _events.Add(new SimEvent(SimEventType.Trade, from, t.Id, 0f, 0f, pv.Fee, to, Flags: (int)TradeEvent.Sent));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(from)} offers {PlayerName(to)} {_content.WeaponList[weapon.Weapon].Id} T{weapon.Tier} (fee {pv.Fee})"));
        return ActionResult.Done;
    }

    /// <summary>What a gift of <paramref name="amount"/> from <paramref name="from"/> to <paramref name="to"/> would do.</summary>
    public GiftPreview PreviewGift(int from, int to, int amount)
    {
        int tax = TradeTax(amount);
        return new GiftPreview(amount, tax, Math.Max(0, amount - tax), GiftBlocked(from, to, amount));
    }

    private string? GiftBlocked(int from, int to, int amount)
    {
        if (!ExchangeOpen) return "trading is only at the Exchange";
        if (to == from) return "pick a teammate";
        if (to is < 0 or >= SimConstants.MaxPlayers || !InRun(to) || !InRun(from)) return "no such player";
        if (amount < Exchange.MinAmount) return Fmt($"at least {Exchange.MinAmount}");
        if (amount > _currency[from]) return "not enough money";
        return QueueBlocked(from, to);
    }

    private string? QueueBlocked(int from, int to)
    {
        if (!ExchangeOpen) return "trading is only at the Exchange";
        if (to == from) return "pick a teammate";
        if (to is < 0 or >= SimConstants.MaxPlayers || !InRun(to) || !InRun(from)) return "no such player";
        int outgoing = _pool?.Initiator == from ? 1 : 0;
        foreach (TradeRequest t in _trades) if (t.From == from) outgoing++;
        if (outgoing >= Exchange.MaxOutgoing) return "you already have a request waiting";
        if (IncomingCount(to) >= Exchange.MaxIncoming) return "they have too many requests waiting";
        return null;
    }

    /// <summary><c>action/gift</c>: send a gift request; the amount is held until it's answered.</summary>
    public ActionResult SendGift(int from, int to, int amount)
    {
        if (GiftBlocked(from, to, amount) is string why) return ActionResult.Fail(why);
        _currency[from] -= amount; // held, not spent: comes back if nothing moves
        var t = new TradeRequest(_nextTradeId++, TradeKind.Gift, from, to, amount, Tick + (int)MathF.Round(Exchange.RequestSeconds * SimConstants.TickRate));
        _trades.Add(t);
        _events.Add(new SimEvent(SimEventType.Trade, from, t.Id, 0f, 0f, amount, to, Flags: (int)TradeEvent.Sent));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(from)} offers {PlayerName(to)} a gift of {amount} (tax {TradeTax(amount)})"));
        return ActionResult.Done;
    }

    /// <summary><c>action/trade-answer</c>: the receiver accepts (<paramref name="accept"/>) or declines request <paramref name="id"/>.</summary>
    public ActionResult AnswerTrade(int slot, int id, bool accept)
    {
        int i = _trades.FindIndex(t => t.Id == id);
        if (i < 0) return ActionResult.Fail("that request is gone");
        TradeRequest t = _trades[i];
        if (t.To != slot) return ActionResult.Fail("not your request");
        if (accept && t.Kind == TradeKind.Pass && ReceiverBlocked(slot, _content.WeaponList[t.Weapon.Weapon].Id) is string cant)
            return ActionResult.Fail(cant); // re-checked at confirm: free a slot, then take it (or say no)
        _trades.RemoveAt(i);
        if (!accept)
        {
            Refund(t, TradeEvent.Declined);
            return ActionResult.Done;
        }
        if (t.Kind == TradeKind.Pass)
        {
            _spent[t.From] += t.Amount;
            WeaponSlot w = t.Weapon;
            // Tier and Evolved points travel; per-weapon state resets (coop.md "Pass a weapon"). Fills follow the receiver.
            _loadout[slot].Add(new WeaponSlot { Weapon = w.Weapon, Tier = w.Tier, EvolvedPoints = w.EvolvedPoints, AimX = 0f, AimY = 1f, LockTarget = -1, PartLock = -1 });
            RefreshCountModifiers(slot);
            _events.Add(new SimEvent(SimEventType.Trade, t.From, t.Id, 0f, 0f, 0f, t.To, Flags: (int)TradeEvent.Accepted));
            if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(slot)} takes {PlayerName(t.From)}'s {_content.WeaponList[w.Weapon].Id} T{w.Tier}"));
            return ActionResult.Done;
        }
        int tax = TradeTax(t.Amount);
        _spent[t.From] += t.Amount;
        AddCurrency(t.To, t.Amount - tax);
        _events.Add(new SimEvent(SimEventType.Trade, t.From, t.Id, 0f, 0f, t.Amount - tax, t.To, Flags: (int)TradeEvent.Accepted));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(t.To)} accepts {PlayerName(t.From)}'s gift: {t.Amount} − tax {tax} = {t.Amount - tax}"));
        return ActionResult.Done;
    }

    /// <summary><c>action/trade-cancel</c>: the sender withdraws request <paramref name="id"/>.</summary>
    public ActionResult CancelTrade(int slot, int id)
    {
        int i = _trades.FindIndex(t => t.Id == id);
        if (i < 0) return ActionResult.Fail("that request is gone");
        TradeRequest t = _trades[i];
        if (t.From != slot) return ActionResult.Fail("not your request");
        _trades.RemoveAt(i);
        Refund(t, TradeEvent.Cancelled);
        return ActionResult.Done;
    }

    private void Refund(in TradeRequest t, TradeEvent why)
    {
        _currency[t.From] += t.Amount;
        if (t.Kind == TradeKind.Pass) // the held weapon comes back (at the end of the loadout)
        {
            _loadout[t.From].Add(t.Weapon);
            RefreshCountModifiers(t.From);
        }
        _events.Add(new SimEvent(SimEventType.Trade, t.From, t.Id, 0f, 0f, 0f, t.To, Flags: (int)why));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(t.From)}'s gift to {PlayerName(t.To)}: {why.ToString().ToLowerInvariant()}, nothing moved"));
    }

    /// <summary>Break tick: requests past their expiry end with nothing moved (commands run before this, so an answer on
    /// the expiry tick wins, QA G18).</summary>
    private void TickTrades()
    {
        TickPool();
        for (int i = 0; i < _trades.Count; i++)
        {
            if (Tick < _trades[i].ExpiresAt) continue;
            TradeRequest t = _trades[i];
            _trades.RemoveAt(i--);
            Refund(t, TradeEvent.Expired);
        }
    }

    /// <summary>The break ends (everyone ready or the hard cap) or the run ends: every pending request ends, nothing moved.</summary>
    private void CloseExchange()
    {
        EndPool(TradeEvent.Expired, -1);
        foreach (TradeRequest t in _trades) Refund(t, TradeEvent.Expired);
        _trades.Clear();
        _exchangeOpen = false;
    }

    /// <summary>The Exchange reward opens trading for this break when at least 2 players are still in (QA G11: else a
    /// normal shop).</summary>
    private void OpenExchange()
    {
        _exchangeOpen = PlayersInRun >= 2;
        _trades.Clear();
    }

    private void MixExchangeHash(ref ulong h)
    {
        StateHash.Mix(ref h, _exchangeOpen ? 1 : 0);
        StateHash.Mix(ref h, _nextTradeId);
        MixPoolHash(ref h);
        StateHash.Mix(ref h, _trades.Count);
        foreach (TradeRequest t in _trades)
        {
            StateHash.Mix(ref h, t.Id);
            StateHash.Mix(ref h, (int)t.Kind);
            StateHash.Mix(ref h, t.From);
            StateHash.Mix(ref h, t.To);
            StateHash.Mix(ref h, t.Amount);
            StateHash.Mix(ref h, t.ExpiresAt);
            StateHash.Mix(ref h, t.Weapon.Weapon);
            StateHash.Mix(ref h, t.Weapon.Tier);
            StateHash.Mix(ref h, t.Weapon.EvolvedPoints);
        }
    }
}

/// <summary>What happened to a request (<see cref="SimEventType.Trade"/> event flags).</summary>
public enum TradeEvent
{
    Sent,
    Accepted,
    Declined,
    Cancelled,
    Expired,
}
