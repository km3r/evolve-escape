using System;
using System.Collections.Generic;
using System.Globalization;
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
    }
}
