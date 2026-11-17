using System;
using System.Collections.Generic;
using System.Globalization;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// M5 Issue 6: the Exchange TRADE section (ui-ux §22.3, greybox). Gifts only for now (pools and weapon passes: Issue 7).
/// Rows: requests waiting for you (Ⓐ take, Ⓧ no), the gift composer (To ◀▶, Amount ◀▶ with Ⓧ all/min, Send), then your
/// outgoing request (Ⓧ cancel). Every number and reason comes from the sim (<see cref="World.PreviewGift"/>).
/// Not yet: the request banner in every section (§22.5) — the tab badge ✉n and a toast stand in for it.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>The composer's receiver: the chosen teammate, else the first active one.</summary>
    private static int GiftReceiver(World w, int p, Panel s)
    {
        if (s.GiftTo >= 0 && s.GiftTo != p && w.IsActive(s.GiftTo)) return s.GiftTo;
        for (int q = 0; q < SimConstants.MaxPlayers; q++)
            if (q != p && w.IsActive(q)) return q;
        return -1;
    }

    private static void TradeAdjust(World w, int p, Panel s, Kind kind, int dx)
    {
        if (kind == Kind.TradeTo)
        {
            int to = GiftReceiver(w, p, s);
            for (int i = 1; i < SimConstants.MaxPlayers; i++)
            {
                int q = ((to + dx * i) % SimConstants.MaxPlayers + SimConstants.MaxPlayers) % SimConstants.MaxPlayers;
                if (q != p && w.IsActive(q)) { s.GiftTo = q; break; }
            }
            return;
        }
        int min = w.Content.Shop.Exchange.MinAmount, step = Math.Max(1, min);
        s.GiftAmount = Math.Clamp(s.GiftAmount + dx * step, min, Math.Max(min, w.Currency(p)));
    }

    private void DrawTrade(Xf t, World w, int p, Lay l, List<Item> items, Item? cur, Panel s)
    {
        CanvasItem c = t.C;
        int fs = l.N >= 3 ? 22 : 24;
        int to = GiftReceiver(w, p, s);
        GiftPreview preview = w.PreviewGift(p, to, s.GiftAmount);
        var inv = CultureInfo.InvariantCulture;
        float lastY = l.BodyY;
        foreach (Item it in items)
        {
            Rect2 r = t.R(it.Rect);
            bool on = cur is Item f && f.Kind == it.Kind && f.Index == it.Index;
            Ui.Box(c, r, new Color("#20262f"), on ? Colors.White : null, on ? 2 : 0, 6);
            float x = r.Position.X + 12;
            switch (it.Kind)
            {
                case Kind.TradeIn when FindTrade(w, it.Index) is TradeRequest req:
                    Ui.Draw(c, Ui.Shape(req.From), new Vector2(x, r.Position.Y + (r.Size.Y - 20) / 2), 20, Ui.PlayerColor(req.From));
                    int gets = req.Amount - w.TradeTax(req.Amount);
                    Ui.TextMid(c, new Vector2(x + 28, r.Position.Y), r.Size.Y,
                        string.Create(inv, $"P{req.From + 1} gifts you {gets} (after tax) · Ⓐ Take · Ⓧ No"), fs, Ui.Txt, Ui.Bold, r.End.X - x - 40);
                    ExpiryBar(c, r, req, w);
                    break;
                case Kind.TradeTo:
                    Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "GIFT to", fs, Ui.Txt2);
                    if (to >= 0)
                    {
                        float tx = x + Ui.Width("GIFT to", fs) + 14;
                        Ui.TextMid(c, new Vector2(tx, r.Position.Y), r.Size.Y, "◀", fs, Ui.Txt2);
                        Ui.Draw(c, Ui.Shape(to), new Vector2(tx + 26, r.Position.Y + (r.Size.Y - 20) / 2), 20, Ui.PlayerColor(to));
                        Ui.TextMid(c, new Vector2(tx + 52, r.Position.Y), r.Size.Y, $"P{to + 1} ▶", fs, Ui.Txt, Ui.Bold);
                    }
                    break;
                case Kind.TradeAmount:
                    Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y,
                        string.Create(inv, $"Amount ◀ {s.GiftAmount} ▶ · Ⓧ all/min"), fs, Ui.Txt, Ui.Bold, r.End.X - x - 12);
                    break;
                case Kind.TradeSend:
                    bool blocked = preview.Blocked != null;
                    Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "SEND GIFT", fs, blocked ? Ui.Off : Ui.Txt, Ui.Bold);
                    break;
                case Kind.TradeOut when FindTrade(w, it.Index) is TradeRequest mine:
                    Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y,
                        string.Create(inv, $"OUT gift {mine.Amount} → P{mine.To + 1} · waiting · Ⓧ Cancel"), fs, Ui.Txt2, null, r.End.X - x - 12);
                    ExpiryBar(c, r, mine, w);
                    break;
            }
            lastY = it.Rect.End.Y;
        }
        // The preview line (sim numbers): what you pay, the tax, what arrives; or why it can't go.
        string line = to < 0 ? "No teammate to trade with"
            : preview.Blocked is string why ? $"Can't send: {why}"
            : string.Create(inv, $"You pay {preview.Amount} · tax {preview.Tax} · P{to + 1} gets {preview.Receives} · {w.Currency(p)} → {w.Currency(p) - preview.Amount}");
        Summary(t, l, [line, "Gifts are taxed; nothing moves until they say yes."], false, lastY + 10, beside: false);
    }

    private static TradeRequest? FindTrade(World w, int id)
    {
        foreach (TradeRequest t in w.Trades)
            if (t.Id == id) return t;
        return null;
    }

    private static void ExpiryBar(CanvasItem c, Rect2 r, TradeRequest t, World w)
    {
        float total = w.Content.Shop.Exchange.RequestSeconds * SimConstants.TickRate;
        float left = Math.Clamp((t.ExpiresAt - w.Tick) / MathF.Max(1f, total), 0f, 1f);
        c.DrawRect(new Rect2(r.Position.X + 4, r.End.Y - 5, (r.Size.X - 8) * left, 4), Ui.Txt2);
    }

    /// <summary>A request waiting on this player (ui-ux §22.5): a charge purchase first, else the oldest gift.</summary>
    private readonly record struct Request(string Text, BreakCommand Accept, BreakCommand Decline, int ExpiresAt, float TotalTicks);

    private static Request? RequestFor(World w, int p)
    {
        var inv = CultureInfo.InvariantCulture;
        if (w.PendingChargeBuy is ChargePurchase b && b.Initiator != p && b.Shares[p] >= 0 && (b.ConfirmedMask & (1 << p)) == 0)
            return new Request(string.Create(inv, $"✚ P{b.Initiator + 1}: +1 revive charge · you pay {b.Shares[p]} · Ⓐ Yes · Ⓧ No"),
                new BreakCommand(p, "action/charge-answer", "accept"), new BreakCommand(p, "action/charge-answer", "decline"),
                b.ExpiresAt, w.Content.Shop.ReviveCharge.ConfirmSeconds * SimConstants.TickRate);
        int waiting = 0;
        TradeRequest? first = null;
        foreach (TradeRequest t in w.Trades)
            if (t.To == p) { waiting++; first ??= t; }
        if (first is not TradeRequest g) return null;
        string more = waiting > 1 ? string.Create(inv, $" · 1 of {waiting}") : "";
        return new Request(string.Create(inv, $"✉ P{g.From + 1} gifts you {g.Amount - w.TradeTax(g.Amount)} (after tax) · Ⓐ Take · Ⓧ No{more}"),
            new BreakCommand(p, "action/trade-answer", "accept", g.Id), new BreakCommand(p, "action/trade-answer", "decline", g.Id),
            g.ExpiresAt, w.Content.Shop.Exchange.RequestSeconds * SimConstants.TickRate);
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
        var inv = CultureInfo.InvariantCulture;
        string text;
        bool off = false;
        if (w.PendingChargeBuy is ChargePurchase b)
        {
            int payers = 0, yes = 0;
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
                if (b.Shares[q] >= 0) { payers++; if ((b.ConfirmedMask & (1 << q)) != 0) yes++; }
            text = string.Create(inv, $"WAITING · {yes}/{payers} said yes");
        }
        else
        {
            int mine = o.Shares.Length > p && o.Shares[p] >= 0 ? o.Shares[p] : o.Price;
            text = o.Blocked is string why ? $"✚ {why}"
                : w.Setup.PlayerCount == 1 ? string.Create(inv, $"✚ +1 SECOND WIND · {o.Price}")
                : string.Create(inv, $"✚ +1 CHARGE · you pay {mine}");
            off = o.Blocked != null;
        }
        Ui.Box(c, r, new Color("#20262f"), focus ? Colors.White : new Color("#3a4250"), focus ? 3 : 1, 6);
        Ui.TextMid(c, r.Position + new Vector2(10, 0), r.Size.Y, text, l.N >= 3 ? 20 : 22, off || dim ? Ui.Txt2 : Ui.Txt, Ui.Bold, r.Size.X - 16);
    }

    /// <summary>Outcome toasts in both panels (ui-ux §22.3 "Outcomes"), from this tick's trade events.</summary>
    private void TradeToasts(World w)
    {
        foreach (SimEvent e in w.Events)
        {
            if (e.Type != SimEventType.Trade) continue;
            int from = e.Owner, to = e.Weapon;
            var inv = CultureInfo.InvariantCulture;
            switch ((TradeEvent)e.Flags)
            {
                case TradeEvent.Sent: if (to >= 0) Toast(to, string.Create(inv, $"✉ P{from + 1} sent you a gift · TRADE")); break;
                case TradeEvent.Accepted: Toast(from, string.Create(inv, $"P{to + 1} took {e.Amount:0}")); if (to >= 0) Toast(to, string.Create(inv, $"+{e.Amount:0} from P{from + 1}")); break;
                case TradeEvent.Declined: Toast(from, string.Create(inv, $"P{to + 1} said no · nothing sent")); break;
                case TradeEvent.Expired: Toast(from, "No answer · nothing sent"); break;
                case TradeEvent.Cancelled: if (to >= 0) Toast(to, string.Create(inv, $"P{from + 1} cancelled the gift")); break;
            }
        }
        foreach (SimEvent e in w.Events)
        {
            if (e.Type != SimEventType.ChargeBuy) continue;
            string? text = (TradeEvent)e.Flags switch
            {
                TradeEvent.Accepted => string.Create(CultureInfo.InvariantCulture, $"✚ revive charge bought · ✚ ×{w.ReviveCharges}"),
                TradeEvent.Declined => string.Create(CultureInfo.InvariantCulture, $"P{e.EntityId + 1} said no · nothing paid"),
                TradeEvent.Cancelled or TradeEvent.Expired => "revive charge cancelled · nothing paid",
                _ => null,
            };
            if (text == null) continue;
            for (int q = 0; q < SimConstants.MaxPlayers; q++) if (w.IsActive(q)) Toast(q, text);
        }
    }
}
