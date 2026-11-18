using System;
using System.Collections.Generic;
using System.Globalization;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// M5 Issues 6–7: the Exchange TRADE section (ui-ux §22.3, greybox). Rows: requests waiting for you (Ⓐ take, Ⓧ no), the
/// composer (kind ◀ GIFT · PASS · POOL ▶; then To + Amount for a gift, To + Weapon for a pass, Card + Ask each for a
/// pool; Send), then your outgoing request (Ⓧ cancel). Every number and reason comes from the sim's previews. Requests
/// also show in the §22.5 banner in every section.
/// </summary>
public sealed partial class BreakScreen
{
    private static readonly string[] TradeModes = ["GIFT", "PASS", "POOL"];
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The composer's receiver: the chosen teammate, else the first one still in.</summary>
    private static int GiftReceiver(World w, int p, Panel s)
    {
        if (s.GiftTo >= 0 && s.GiftTo != p && w.IsActive(s.GiftTo) && !w.HasLeft(s.GiftTo)) return s.GiftTo;
        for (int q = 0; q < SimConstants.MaxPlayers; q++)
            if (q != p && w.IsActive(q) && !w.HasLeft(q)) return q;
        return -1;
    }

    private static int Wrap(int v, int n) => n <= 0 ? 0 : ((v % n) + n) % n;

    private static void TradeAdjust(World w, int p, Panel s, Kind kind, int dx)
    {
        switch (kind)
        {
            case Kind.TradeMode:
                s.TradeMode = Wrap(s.TradeMode + dx, TradeModes.Length);
                return;
            case Kind.TradeTo:
                int to = GiftReceiver(w, p, s);
                for (int i = 1; i < SimConstants.MaxPlayers; i++)
                {
                    int q = Wrap(to + dx * i, SimConstants.MaxPlayers);
                    if (q != p && w.IsActive(q) && !w.HasLeft(q)) { s.GiftTo = q; break; }
                }
                return;
            case Kind.TradePick when s.TradeMode == 1:
                s.PassWeapon = Wrap(s.PassWeapon + dx, w.WeaponCount(p));
                return;
            case Kind.TradePick:
                ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
                for (int i = 1; i <= offers.Length; i++)
                {
                    int c = Wrap(s.PoolCard + dx * i, offers.Length);
                    if (offers[c] != null) { s.PoolCard = c; break; }
                }
                return;
        }
        int min = w.Content.Shop.Exchange.MinAmount, step = Math.Max(1, min);
        s.GiftAmount = Math.Clamp(s.GiftAmount + dx * step, min, Math.Max(min, s.TradeMode == 2 ? 999 : w.Currency(p)));
    }

    /// <summary>The composer rows for the current kind (Items builds their rects).</summary>
    private static Kind[] ComposerRows(Panel s) => s.TradeMode switch
    {
        1 => [Kind.TradeMode, Kind.TradeTo, Kind.TradePick, Kind.TradeSend],
        2 => [Kind.TradeMode, Kind.TradePick, Kind.TradeAmount, Kind.TradeSend],
        _ => [Kind.TradeMode, Kind.TradeTo, Kind.TradeAmount, Kind.TradeSend],
    };

    /// <summary>A pool asks the same amount of every teammate still in (greybox; the spec allows per-teammate asks).</summary>
    private static string PoolAsks(World w, int p, Panel s)
    {
        var asks = new int[SimConstants.MaxPlayers];
        for (int q = 0; q < SimConstants.MaxPlayers; q++)
            if (q != p && w.IsActive(q) && !w.HasLeft(q)) asks[q] = s.GiftAmount;
        return string.Join(",", asks);
    }

    private static BreakCommand SendCommand(World w, int p, Panel s) => s.TradeMode switch
    {
        1 => new BreakCommand(p, "action/pass", s.PassWeapon.ToString(Inv), GiftReceiver(w, p, s)),
        2 => new BreakCommand(p, "action/pool", PoolAsks(w, p, s), s.PoolCard),
        _ => new BreakCommand(p, "action/gift", s.GiftAmount.ToString(Inv), GiftReceiver(w, p, s)),
    };

    private string OfferName(World w, ShopOffer o) =>
        o.Kind == ShopOfferKind.Weapon ? $"{w.Content.Weapon(o.Id).Display} T{o.Tier}" : w.Content.Item(o.Id).Display;

    /// <summary>The composer's preview line, or why it can't go (sim numbers).</summary>
    private string ComposerLine(World w, int p, Panel s)
    {
        int to = GiftReceiver(w, p, s);
        switch (s.TradeMode)
        {
            case 1:
                if (to < 0) return "No teammate to trade with";
                if (s.PassWeapon >= w.WeaponCount(p)) s.PassWeapon = 0;
                PassPreview pv = w.PreviewPass(p, to, s.PassWeapon);
                return pv.Blocked is string pw ? $"Can't send: {pw}"
                    : string.Create(Inv, $"Fee {pv.Fee} (you pay) · {w.Currency(p)} → {w.Currency(p) - pv.Fee} · P{to + 1} takes it on yes");
            case 2:
                if (w.ShopOffers(p)[Math.Clamp(s.PoolCard, 0, w.ShopOffers(p).Length - 1)] is not ShopOffer o) return "Pick one of your shop cards";
                int teammates = 0;
                for (int q = 0; q < SimConstants.MaxPlayers; q++) if (q != p && w.IsActive(q) && !w.HasLeft(q)) teammates++;
                int own = o.Price - s.GiftAmount * teammates;
                return own < 0 ? "The asks are more than the price"
                    : string.Create(Inv, $"{OfferName(w, o)} {o.Price} · you {own} · each teammate {s.GiftAmount} + tax {w.TradeTax(s.GiftAmount)}");
            default:
                if (to < 0) return "No teammate to trade with";
                GiftPreview g = w.PreviewGift(p, to, s.GiftAmount);
                return g.Blocked is string why ? $"Can't send: {why}"
                    : string.Create(Inv, $"You pay {g.Amount} · tax {g.Tax} · P{to + 1} gets {g.Receives} · {w.Currency(p)} → {w.Currency(p) - g.Amount}");
        }
    }

    private void DrawTrade(Xf t, World w, int p, Lay l, List<Item> items, Item? cur, Panel s)
    {
        CanvasItem c = t.C;
        int fs = l.N >= 3 ? 22 : 24;
        int to = GiftReceiver(w, p, s);
        float lastY = l.BodyY;
        foreach (Item it in items)
        {
            Rect2 r = t.R(it.Rect);
            bool on = cur is Item f && f.Kind == it.Kind && f.Index == it.Index;
            Ui.Box(c, r, new Color("#20262f"), on ? Colors.White : null, on ? 2 : 0, 6);
            float x = r.Position.X + 12, maxW = r.End.X - x - 12;
            string? text = null;
            Color col = Ui.Txt;
            switch (it.Kind)
            {
                case Kind.TradeIn:
                    if (IncomingText(w, p, it.Index) is (string inText, int from, int expires, float total))
                    {
                        Ui.Draw(c, Ui.Shape(from), new Vector2(x, r.Position.Y + (r.Size.Y - 20) / 2), 20, Ui.PlayerColor(from));
                        Ui.TextMid(c, new Vector2(x + 28, r.Position.Y), r.Size.Y, inText, fs, Ui.Txt, Ui.Bold, maxW - 28);
                        Bar(c, r, expires, total, w);
                    }
                    break;
                case Kind.TradeMode: text = $"◀ {TradeModes[s.TradeMode]} ▶"; break;
                case Kind.TradeTo:
                    Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "To", fs, Ui.Txt2);
                    if (to >= 0)
                    {
                        float tx = x + Ui.Width("To", fs) + 14;
                        Ui.TextMid(c, new Vector2(tx, r.Position.Y), r.Size.Y, "◀", fs, Ui.Txt2);
                        Ui.Draw(c, Ui.Shape(to), new Vector2(tx + 26, r.Position.Y + (r.Size.Y - 20) / 2), 20, Ui.PlayerColor(to));
                        Ui.TextMid(c, new Vector2(tx + 52, r.Position.Y), r.Size.Y, $"P{to + 1} ▶", fs, Ui.Txt, Ui.Bold);
                    }
                    break;
                case Kind.TradeAmount:
                    text = s.TradeMode == 2 ? string.Create(Inv, $"Ask each ◀ {s.GiftAmount} ▶") : string.Create(Inv, $"Amount ◀ {s.GiftAmount} ▶ · Ⓧ all/min");
                    break;
                case Kind.TradePick when s.TradeMode == 1:
                    text = w.WeaponCount(p) > 0 ? $"Weapon ◀ {TileName(w, p, Math.Clamp(s.PassWeapon, 0, w.WeaponCount(p) - 1))} ▶" : "No weapon";
                    break;
                case Kind.TradePick:
                    ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
                    text = offers.Length > 0 && offers[Math.Clamp(s.PoolCard, 0, offers.Length - 1)] is ShopOffer o
                        ? string.Create(Inv, $"Card ◀ {OfferName(w, o)} · {o.Price} ▶") : "No shop cards";
                    break;
                case Kind.TradeSend:
                    text = s.TradeMode switch { 1 => "SEND PASS", 2 => "ASK THE TEAM", _ => "SEND GIFT" };
                    col = ComposerLine(w, p, s).StartsWith("Can't", StringComparison.Ordinal) ? Ui.Off : Ui.Txt;
                    break;
                case Kind.TradeOut:
                    if (it.Index < 0 && w.PendingPool is TradePool pool)
                    {
                        int asked = 0, paid = 0;
                        for (int q = 0; q < SimConstants.MaxPlayers; q++)
                            if (pool.Asks[q] > 0) { asked++; if ((pool.PaidMask & (1 << q)) != 0) paid++; }
                        text = string.Create(Inv, $"POOL {pool.Price} · {paid}/{asked} said yes · Ⓧ Cancel");
                        Bar(c, r, pool.ExpiresAt, w.Content.Shop.Exchange.RequestSeconds * SimConstants.TickRate, w);
                    }
                    else if (FindTrade(w, it.Index) is TradeRequest mine)
                    {
                        text = mine.Kind == TradeKind.Pass
                            ? string.Create(Inv, $"OUT pass {w.Content.WeaponList[mine.Weapon.Weapon].Display} → P{mine.To + 1} · Ⓧ Cancel")
                            : string.Create(Inv, $"OUT gift {mine.Amount} → P{mine.To + 1} · waiting · Ⓧ Cancel");
                        Bar(c, r, mine.ExpiresAt, w.Content.Shop.Exchange.RequestSeconds * SimConstants.TickRate, w);
                    }
                    col = Ui.Txt2;
                    break;
            }
            if (text != null) Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, text, fs, col, Ui.Bold, maxW);
            lastY = it.Rect.End.Y;
        }
        string hint = s.TradeMode switch
        {
            1 => "The weapon and fee are held; nothing moves until they say yes.",
            2 => "Each yes pays its share + tax; nothing moves until all say yes.",
            _ => "Gifts are taxed; nothing moves until they say yes.",
        };
        Summary(t, l, [ComposerLine(w, p, s), hint], false, lastY + 10, beside: false);
    }

    private static TradeRequest? FindTrade(World w, int id)
    {
        foreach (TradeRequest t in w.Trades)
            if (t.Id == id) return t;
        return null;
    }

    private static void Bar(CanvasItem c, Rect2 r, int expiresAt, float total, World w)
    {
        float left = Math.Clamp((expiresAt - w.Tick) / MathF.Max(1f, total), 0f, 1f);
        c.DrawRect(new Rect2(r.Position.X + 4, r.End.Y - 5, (r.Size.X - 8) * left, 4), Ui.Txt2);
    }

    /// <summary>An incoming request's line (id −1 = the pool): text, sender, expiry, window.</summary>
    private (string Text, int From, int ExpiresAt, float Total)? IncomingText(World w, int p, int id)
    {
        float window = w.Content.Shop.Exchange.RequestSeconds * SimConstants.TickRate;
        if (id < 0)
        {
            if (w.PendingPool is not TradePool b || b.Asks[p] <= 0 || (b.PaidMask & (1 << p)) != 0) return null;
            string card = w.ShopOffers(b.Initiator)[b.Card] is ShopOffer o ? OfferName(w, o) : b.CardId;
            return (string.Create(Inv, $"P{b.Initiator + 1} asks {b.Asks[p]} for {card} · you pay {w.PoolCost(b.Asks[p])} · Ⓐ Yes · Ⓧ No"), b.Initiator, b.ExpiresAt, window);
        }
        if (FindTrade(w, id) is not TradeRequest t || t.To != p) return null;
        string text = t.Kind == TradeKind.Pass
            ? string.Create(Inv, $"P{t.From + 1} passes you {w.Content.WeaponList[t.Weapon.Weapon].Display} T{t.Weapon.Tier} · Ⓐ Take · Ⓧ No")
            : string.Create(Inv, $"P{t.From + 1} gifts you {t.Amount - w.TradeTax(t.Amount)} (after tax) · Ⓐ Take · Ⓧ No");
        return (text, t.From, t.ExpiresAt, window);
    }

    /// <summary>A request waiting on this player (ui-ux §22.5): a charge purchase, then a pool ask, then the oldest trade.</summary>
    private readonly record struct Request(string Text, BreakCommand Accept, BreakCommand Decline, int ExpiresAt, float TotalTicks);

    private Request? RequestFor(World w, int p)
    {
        if (w.PendingChargeBuy is ChargePurchase b && b.Initiator != p && b.Shares[p] >= 0 && (b.ConfirmedMask & (1 << p)) == 0)
            return new Request(string.Create(Inv, $"✚ P{b.Initiator + 1}: +1 revive charge · you pay {b.Shares[p]} · Ⓐ Yes · Ⓧ No"),
                new BreakCommand(p, "action/charge-answer", "accept"), new BreakCommand(p, "action/charge-answer", "decline"),
                b.ExpiresAt, w.Content.Shop.ReviveCharge.ConfirmSeconds * SimConstants.TickRate);
        if (IncomingText(w, p, -1) is (string pt, _, int pe, float pw))
            return new Request("✉ " + pt, new BreakCommand(p, "action/pool-answer", "accept"), new BreakCommand(p, "action/pool-answer", "decline"), pe, pw);
        int waiting = 0;
        TradeRequest? first = null;
        foreach (TradeRequest t in w.Trades)
            if (t.To == p) { waiting++; first ??= t; }
        if (first is not TradeRequest g || IncomingText(w, p, g.Id) is not (string gt, _, int ge, float gw)) return null;
        string more = waiting > 1 ? string.Create(Inv, $" · 1 of {waiting}") : "";
        return new Request("✉ " + gt + more, new BreakCommand(p, "action/trade-answer", "accept", g.Id), new BreakCommand(p, "action/trade-answer", "decline", g.Id), ge, gw);
    }

    private void RequestBanner(Xf t, Lay l, Color pc, Request r, bool focus, World w)
    {
        CanvasItem c = t.C;
        var box = t.R(l.Pad, l.NudgeY, l.Panel.Size.X - 2 * l.Pad, l.NudgeH);
        Ui.Box(c, box, new Color("#191b22"), focus ? Colors.White : pc, focus ? 3 : 2, 5);
        Ui.TextMid(c, box.Position + new Vector2(12, 0), box.Size.Y - 4, r.Text, l.N >= 3 ? 22 : 24, Ui.Txt, Ui.Bold, box.Size.X - 24);
        float left = Math.Clamp((r.ExpiresAt - w.Tick) / MathF.Max(1f, r.TotalTicks), 0f, 1f);
        c.DrawRect(new Rect2(box.Position + new Vector2(2, box.Size.Y - 6), new Vector2((box.Size.X - 4) * left, 4)), pc);
    }

    /// <summary>The SHOP's team revive-charge button (ui-ux §22.2, greybox): your share, or the pending answers.</summary>
    private void ChargeButton(Xf t, World w, int p, Lay l, Rect2 local, bool focus, bool dim)
    {
        CanvasItem c = t.C;
        Rect2 r = t.R(local);
        ChargeOffer o = w.ChargeOfferNow;
        string text;
        bool off = false;
        if (w.PendingChargeBuy is ChargePurchase b)
        {
            int payers = 0, yes = 0;
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
                if (b.Shares[q] >= 0) { payers++; if ((b.ConfirmedMask & (1 << q)) != 0) yes++; }
            text = string.Create(Inv, $"WAITING · {yes}/{payers} said yes");
        }
        else
        {
            int mine = o.Shares.Length > p && o.Shares[p] >= 0 ? o.Shares[p] : o.Price;
            text = o.Blocked is string why ? $"✚ {why}"
                : w.Setup.PlayerCount == 1 ? string.Create(Inv, $"✚ +1 SECOND WIND · {o.Price}")
                : string.Create(Inv, $"✚ +1 CHARGE · you pay {mine}");
            off = o.Blocked != null;
        }
        Ui.Box(c, r, new Color("#20262f"), focus ? Colors.White : new Color("#3a4250"), focus ? 3 : 1, 6);
        Ui.TextMid(c, r.Position + new Vector2(10, 0), r.Size.Y, text, l.N >= 3 ? 20 : 22, off || dim ? Ui.Txt2 : Ui.Txt, Ui.Bold, r.Size.X - 16);
    }

    /// <summary>Outcome toasts in the involved panels (ui-ux §22.3 "Outcomes"), from this tick's trade events.</summary>
    private void TradeToasts(World w)
    {
        foreach (SimEvent e in w.Events)
        {
            if (e.Type != SimEventType.Trade) continue;
            int from = e.Owner, to = e.Weapon;
            if (e.EntityId < 0) // the pool
            {
                string? pool = (TradeEvent)e.Flags switch
                {
                    TradeEvent.Sent => string.Create(Inv, $"✉ P{from + 1} asks the team to pool · TRADE"),
                    TradeEvent.Accepted => string.Create(Inv, $"Pool funded · P{from + 1} bought it"),
                    TradeEvent.Declined => string.Create(Inv, $"P{to + 1} said no · nothing paid"),
                    _ => "Pool cancelled · nothing paid",
                };
                for (int q = 0; q < SimConstants.MaxPlayers; q++) if (w.IsActive(q) && (q != from || (TradeEvent)e.Flags != TradeEvent.Sent)) Toast(q, pool);
                continue;
            }
            switch ((TradeEvent)e.Flags)
            {
                case TradeEvent.Sent: if (to >= 0) Toast(to, string.Create(Inv, $"✉ P{from + 1} sent you a request · TRADE")); break;
                case TradeEvent.Accepted: Toast(from, string.Create(Inv, $"P{to + 1} said yes")); if (to >= 0 && e.Amount > 0) Toast(to, string.Create(Inv, $"+{e.Amount:0} from P{from + 1}")); break;
                case TradeEvent.Declined: Toast(from, string.Create(Inv, $"P{to + 1} said no · nothing sent")); break;
                case TradeEvent.Expired: Toast(from, "No answer · nothing sent"); break;
                case TradeEvent.Cancelled: if (to >= 0) Toast(to, string.Create(Inv, $"P{from + 1} cancelled the request")); break;
            }
        }
        foreach (SimEvent e in w.Events)
        {
            if (e.Type != SimEventType.ChargeBuy) continue;
            string? text = (TradeEvent)e.Flags switch
            {
                TradeEvent.Accepted => string.Create(Inv, $"✚ revive charge bought · ✚ ×{w.ReviveCharges}"),
                TradeEvent.Declined => string.Create(Inv, $"P{e.EntityId + 1} said no · nothing paid"),
                TradeEvent.Cancelled or TradeEvent.Expired => "revive charge cancelled · nothing paid",
                _ => null,
            };
            if (text == null) continue;
            for (int q = 0; q < SimConstants.MaxPlayers; q++) if (w.IsActive(q)) Toast(q, text);
        }
    }
}
