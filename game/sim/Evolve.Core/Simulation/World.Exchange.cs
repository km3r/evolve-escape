using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>What an Exchange request moves (M5 Issue 6 gifts; pools and weapon passes arrive in Issue 7).</summary>
public enum TradeKind
{
    Gift,
}

/// <summary>
/// One pending Exchange request (coop.md §4 handshake). The sender's money is held (taken from the wallet at send and
/// given back if nothing moves), so nothing else in the break can spend it.
/// </summary>
public readonly record struct TradeRequest(int Id, TradeKind Kind, int From, int To, int Amount, int ExpiresAt);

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
        if (to is < 0 or >= SimConstants.MaxPlayers || !_active[to] || !_active[from]) return "no such player";
        if (amount < Exchange.MinAmount) return Fmt($"at least {Exchange.MinAmount}");
        if (amount > _currency[from]) return "not enough money";
        int outgoing = 0, incoming = 0;
        foreach (TradeRequest t in _trades)
        {
            if (t.From == from) outgoing++;
            if (t.To == to) incoming++;
        }
        if (outgoing >= Exchange.MaxOutgoing) return "you already have a request waiting";
        if (incoming >= Exchange.MaxIncoming) return "they have too many requests waiting";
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
        _trades.RemoveAt(i);
        if (!accept)
        {
            Refund(t, TradeEvent.Declined);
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
        _events.Add(new SimEvent(SimEventType.Trade, t.From, t.Id, 0f, 0f, 0f, t.To, Flags: (int)why));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(t.From)}'s gift to {PlayerName(t.To)}: {why.ToString().ToLowerInvariant()}, nothing moved"));
    }

    /// <summary>Break tick: requests past their expiry end with nothing moved (commands run before this, so an answer on
    /// the expiry tick wins, QA G18).</summary>
    private void TickTrades()
    {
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
        StateHash.Mix(ref h, _trades.Count);
        foreach (TradeRequest t in _trades)
        {
            StateHash.Mix(ref h, t.Id);
            StateHash.Mix(ref h, (int)t.Kind);
            StateHash.Mix(ref h, t.From);
            StateHash.Mix(ref h, t.To);
            StateHash.Mix(ref h, t.Amount);
            StateHash.Mix(ref h, t.ExpiresAt);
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
