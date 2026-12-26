using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// The Exchange's TRADE section (mockups.md §5.3, S.4; flow ui-ux §22.3): three action cards (gift, pool a buy, pass a
/// weapon), each opening a composer with two steppers; your outgoing request under them (X cancels). A request waiting on
/// you is the banner over the tabs, in every section (↑ reaches it). Every number and reason comes from the sim's
/// previews, and nothing moves until the receiver says yes.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>The composer kind of each action card: gift, pool, pass.</summary>
    private static readonly int[] CardMode = [0, 2, 1];
    private static readonly string[] CardName = ["GIFT ◎", "POOL A BUY", "PASS A WEAPON"];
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
                FitAsk(w, p, s);
                return;
        }
        int min = w.Content.Shop.Exchange.MinAmount, step = Math.Max(1, min);
        s.GiftAmount = Math.Clamp(s.GiftAmount + dx * step, min, Math.Max(min, s.TradeMode == 2 ? 999 : w.Currency(p)));
    }

    /// <summary>A pool's ask starts no higher than an equal share of the card's price, so it can be sent as it opens.</summary>
    private static void FitAsk(World w, int p, Panel s)
    {
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
        if (s.TradeMode != 2 || offers.Length == 0 || offers[Math.Clamp(s.PoolCard, 0, offers.Length - 1)] is not ShopOffer o) return;
        int mates = Enumerable.Range(0, SimConstants.MaxPlayers).Count(q => q != p && w.IsActive(q) && !w.HasLeft(q)), min = Math.Max(1, w.Content.Shop.Exchange.MinAmount);
        if (mates > 0 && s.GiftAmount * mates > o.Price) s.GiftAmount = Math.Max(min, o.Price / mates / min * min);
    }

    /// <summary>The composer's two steppers for the current kind.</summary>
    private static Kind[] ComposerRows(Panel s) => s.TradeMode switch
    {
        1 => [Kind.TradePick, Kind.TradeTo],
        2 => [Kind.TradePick, Kind.TradeAmount],
        _ => [Kind.TradeTo, Kind.TradeAmount],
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

    private static TradeRequest? FindTrade(World w, int id)
    {
        foreach (TradeRequest t in w.Trades)
            if (t.Id == id) return t;
        return null;
    }

    private static string OfferName(World w, ShopOffer o, bool full = true) =>
        o.Kind == ShopOfferKind.Weapon ? $"{(full ? w.Content.Weapon(o.Id).Display : w.Content.Weapon(o.Id).ShortDisplay)} T{o.Tier}" : w.Content.Item(o.Id).Display;

    private static string PlayerMark(int p) => $"{ShapeMarks[p]} P{p + 1}";

    private static string WeaponWord(World w, WeaponSlot ws, bool full) =>
        $"{(full ? w.Content.WeaponList[ws.Weapon].Display : w.Content.WeaponList[ws.Weapon].ShortDisplay)} {TierWord(w, ws)}";

    // ================================================================== requests

    /// <summary>Requests waiting on this player: a charge purchase, a pool ask, and trades.</summary>
    private static int Incoming(World w, int p)
    {
        int n = w.PendingPool is TradePool b && b.Asks[p] > 0 && (b.PaidMask & (1 << p)) == 0 ? 1 : 0;
        foreach (TradeRequest t in w.Trades) if (t.To == p) n++;
        return n;
    }

    /// <summary>A request waiting on this player (ui-ux §22.5): its words (longest first), the answers, and its window.</summary>
    private readonly record struct Request(int Id, string[] Text, string Yes, BreakCommand Accept, BreakCommand Decline, int ExpiresAt, float TotalTicks);

    /// <summary>The request the banner shows: a charge purchase, then a pool ask, then the oldest trade.</summary>
    private static Request? RequestFor(World w, int p)
    {
        if (w.PendingChargeBuy is ChargePurchase b && b.Initiator != p && b.Shares[p] >= 0 && (b.ConfirmedMask & (1 << p)) == 0)
            return new Request(int.MinValue, [$"{PlayerMark(b.Initiator)} buys +1 revive · you pay ◎{b.Shares[p]}", $"{PlayerMark(b.Initiator)}: +1 revive · ◎{b.Shares[p]}"], "Yes",
                new BreakCommand(p, "action/charge-answer", "accept"), new BreakCommand(p, "action/charge-answer", "decline"),
                b.ExpiresAt, w.Content.Shop.ReviveCharge.ConfirmSeconds * SimConstants.TickRate);
        if (TradeAsk(w, p, -1) is Request pool) return pool;
        foreach (TradeRequest t in w.Trades)
            if (TradeAsk(w, p, t.Id) is Request r) return r;
        return null;
    }

    /// <summary>One incoming request (id −1 = the pool), or null when it isn't waiting on this player.</summary>
    private static Request? TradeAsk(World w, int p, int id)
    {
        float window = w.Content.Shop.Exchange.RequestSeconds * SimConstants.TickRate;
        if (id < 0)
        {
            if (w.PendingPool is not TradePool b || b.Asks[p] <= 0 || (b.PaidMask & (1 << p)) != 0) return null;
            string card = w.ShopOffers(b.Initiator)[b.Card] is ShopOffer o ? OfferName(w, o) : b.CardId, few = w.ShopOffers(b.Initiator)[b.Card] is ShopOffer s ? OfferName(w, s, false) : card;
            string who = PlayerMark(b.Initiator), pay = $"you pay ◎{w.PoolCost(b.Asks[p])}";
            return new Request(-1, [$"{who} asks ◎{b.Asks[p]} for {card} · {pay}", $"{who} pools {card} · {pay}", $"{who} pools {few} · {pay}", $"{who} pools {few} · ◎{w.PoolCost(b.Asks[p])}", $"{who} pools · {pay}"], "Yes",
                new BreakCommand(p, "action/pool-answer", "accept"), new BreakCommand(p, "action/pool-answer", "decline"), b.ExpiresAt, window);
        }
        if (FindTrade(w, id) is not TradeRequest t || t.To != p) return null;
        string from = PlayerMark(t.From);
        string[] text = t.Kind == TradeKind.Pass
            ? [$"{from} passes you {WeaponWord(w, t.Weapon, true)}", $"{from} passes you {WeaponWord(w, t.Weapon, false)}", $"{from}: {WeaponWord(w, t.Weapon, false)}"]
            : [$"{from} gifts you ◎{t.Amount - w.TradeTax(t.Amount)} (after tax)", $"{from} gifts you ◎{t.Amount - w.TradeTax(t.Amount)}"];
        return new Request(id, text, "Take", new BreakCommand(p, "action/trade-answer", "accept", t.Id), new BreakCommand(p, "action/trade-answer", "decline", t.Id), t.ExpiresAt, window);
    }

    /// <summary>The request over the tabs: who and what, its answers with the focus on it (else how to get there), and the time left.</summary>
    private static void RequestBanner(CanvasItem c, Rect2 r, int p, Request q, bool focus, World w, bool kb)
    {
        (string Key, string Word)[] acts = focus ? [("A", q.Yes), ("X", "No")] : [("", "↑ Answer")];
        float Need((string Key, string Word) a) => (a.Key.Length > 0 ? Ui.ButtonWidth(a.Key, kb, (int)IconMin) + S1 : 0) + Ui.Width(a.Word, TMin) + S2;
        float aw = acts.Sum(Need);
        int waiting = Incoming(w, p) + (q.Id == int.MinValue ? 1 : 0);
        string more = waiting > 1 ? $" · 1 of {waiting}" : "";
        float room = r.Size.X - aw - S2 * 3 - IconMin;
        Banner(c, r, "", focus ? Ui.Focus : Ui.PlayerColor(p), G.Link);
        if (focus) Ui.Frame(c, r, Ui.Focus, FocusW, RSm);
        Ui.TextMid(c, new Vector2(r.Position.X + S2 * 2 + IconMin, r.Position.Y), r.Size.Y, Ui.First(room, TMin, Ui.Bold, [.. q.Text.Select(t => t + more), q.Text[^1]]), TMin, Ui.Txt, Ui.Bold, room);
        float x = r.End.X - aw, mid = r.Position.Y + (r.Size.Y - IconMin) / 2;
        foreach ((string key, string word) in acts)
        {
            if (key.Length > 0) x += Ui.Button(c, new Vector2(x, mid), key, kb, (int)IconMin) + S1;
            x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, word, TMin, Ui.Txt) + S2;
        }
        TimeLeft(c, r, q.ExpiresAt, q.TotalTicks, w);
    }

    private static void TimeLeft(CanvasItem c, Rect2 r, int expiresAt, float total, World w) =>
        Meter(c, new Rect2(r.Position.X + 3, r.End.Y - 5, r.Size.X - 6, 3), Math.Clamp((expiresAt - w.Tick) / MathF.Max(1f, total), 0f, 1f), Ui.Txt2);

    // ================================================================== the section

    private static float TradeRowH => MathF.Max(32, Line(TMin) + 10);

    /// <summary>The action cards, then your outgoing request, then any request behind the one in the banner.</summary>
    private static void TradeItems(List<Item> items, World w, int p, Lay l)
    {
        if (!w.ExchangeOpen) return;
        Rect2 s = l.Section;
        float ch = MathF.Min(l.Small ? 96 : 110, s.Size.Y), y = s.Position.Y + ch + S2, rh = TradeRowH;
        Rect2[] cards = Cells(s, 3, ch);
        for (int i = 0; i < 3; i++) items.Add(new Item(Kind.TradeCard, i, 0, i, cards[i]));
        var rows = new List<(Kind Kind, int Id)>();
        foreach (TradeRequest t in w.Trades) if (t.From == p) rows.Add((Kind.TradeOut, t.Id));
        if (w.PendingPool?.Initiator == p) rows.Add((Kind.TradeOut, -1));
        int shown = RequestFor(w, p)?.Id ?? 0;
        foreach (TradeRequest t in w.Trades) if (t.To == p && t.Id != shown) rows.Add((Kind.TradeIn, t.Id));
        for (int i = 0; i < rows.Count && y + rh <= s.End.Y; i++, y += rh + S1) items.Add(new Item(rows[i].Kind, rows[i].Id, i + 1, 0, new Rect2(s.Position.X, y, s.Size.X, rh)));
    }

    private void DrawTrade(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur)
    {
        float cw = items.Count > 0 ? items[0].Rect.Size.X - 2 * S3 : 0;
        int name = CardName.All(k => Ui.FitsAt(k, Ui.Scaled(TLabel), cw, Ui.Bold)) ? TLabel : TMin; // one size for the three names
        foreach (Item it in items)
        {
            Rect2 r = it.Rect;
            switch (it.Kind)
            {
                case Kind.TradeCard:
                {
                    bool focus = On(cur, it);
                    string[]? blocked = CardBlocked(w, p, CardMode[it.Index]);
                    Ui.Box(c, r, Ui.CardItem, focus ? Ui.Focus : Ui.CardLine, focus ? FocusW : Hair, RMd);
                    float ty = r.Position.Y + (r.Size.Y - Line(TLabel) - Line(TMin) - S1) / 2;
                    Ui.Text(c, new Vector2(r.Position.X + S3, ty), CardName[it.Index], name, blocked != null ? Ui.Txt2 : Ui.Txt, Ui.Bold, cw);
                    Ui.Text(c, new Vector2(r.Position.X + S3, ty + Line(TLabel) + S1), Ui.First(cw, TMin, null, blocked ?? CardLine(w, p, CardMode[it.Index])), TMin, blocked != null ? Ui.Txt : Ui.Txt2, null, cw);
                    break;
                }
                case Kind.TradeOut:
                {
                    string cancel = Ui.IsKeyboard(DeviceOf(p)) ? "Cancel" : "Ⓧ Cancel";
                    float room = r.Size.X - 3 * S3 - Ui.Width(cancel, TLabel, Ui.Bold);
                    ListRow(c, r, Ui.First(room, TLabel, Ui.Bold, OutgoingText(w, it.Index)), cancel, On(cur, it));
                    int expires = it.Index < 0 ? w.PendingPool?.ExpiresAt ?? w.Tick : FindTrade(w, it.Index)?.ExpiresAt ?? w.Tick;
                    TimeLeft(c, r, expires, w.Content.Shop.Exchange.RequestSeconds * SimConstants.TickRate, w);
                    break;
                }
                case Kind.TradeIn when TradeAsk(w, p, it.Index) is Request q:
                    ListRow(c, r, Ui.First(r.Size.X - 2 * S3, TLabel, Ui.Bold, q.Text), "", On(cur, it));
                    TimeLeft(c, r, q.ExpiresAt, q.TotalTicks, w);
                    break;
            }
        }
    }

    /// <summary>"POOL Marksman Carbine · ◎30 + ● ◎11 ✓ + ■ ☐ = ◎41 / 62", "PASS Mines T2 → ■ P3", "GIFT ◎20 → ▲ P2".</summary>
    private static string[] OutgoingText(World w, int id)
    {
        if (id >= 0)
        {
            if (FindTrade(w, id) is not TradeRequest t) return [""];
            return t.Kind == TradeKind.Pass
                ? [$"PASS {WeaponWord(w, t.Weapon, true)} → {PlayerMark(t.To)}", $"PASS {WeaponWord(w, t.Weapon, false)} → {PlayerMark(t.To)}", $"PASS → {PlayerMark(t.To)}"]
                : [$"GIFT ◎{t.Amount} → {PlayerMark(t.To)}"];
        }
        if (w.PendingPool is not TradePool b) return [""];
        int sum = b.OwnPart;
        string parts = $"◎{b.OwnPart}";
        for (int q = 0; q < SimConstants.MaxPlayers; q++)
        {
            if (b.Asks[q] <= 0) continue;
            bool paid = (b.PaidMask & (1 << q)) != 0;
            if (paid) sum += b.Asks[q];
            parts += $" + {ShapeMarks[q]} {(paid ? $"◎{b.Asks[q]} ✓" : "☐")}";
        }
        ShopOffer? o = w.ShopOffers(b.Initiator)[b.Card];
        string full = o is ShopOffer x ? OfferName(w, x) : b.CardId, few = o is ShopOffer y ? OfferName(w, y, false) : full, total = $"◎{sum} / {b.Price}";
        return [$"POOL {full} · {parts} = {total}", $"POOL {few} · {parts} = {total}", $"POOL {few} · {total}", $"POOL · {total}"];
    }

    /// <summary>A card's one line: the tax, what a pool is, the fee.</summary>
    private static string[] CardLine(World w, int p, int mode) => mode switch
    {
        0 => [string.Create(Inv, $"{w.Content.Shop.Exchange.TaxRate * 100:0.#}% tax")],
        1 when GiftReceiver(w, p, new Panel()) is int to && to >= 0 && w.WeaponCount(p) > 0 => [$"fee ◎{w.PreviewPass(p, to, 0).Fee}"],
        1 => ["for a fee"],
        _ => ["chip in for a card", "chip in"],
    };

    /// <summary>Why a card can't do anything right now, short enough for it (null = it can): checked against every teammate and weapon.</summary>
    private static string[]? CardBlocked(World w, int p, int mode)
    {
        string money = $"◎{Money(w.Currency(p))}";
        if (mode == 2)
        {
            if (w.PendingPool != null || AnyOutgoing(w, p)) return ["one request at a time", "one at a time"];
            foreach (ShopOffer? o in w.ShopOffers(p)) if (o != null) return null;
            return ["no shop cards left", "no cards left"];
        }
        string? why = "no teammate";
        for (int q = 0; q < SimConstants.MaxPlayers; q++)
        {
            if (q == p || !w.IsActive(q) || w.HasLeft(q)) continue;
            for (int i = 0; i < (mode == 1 ? Math.Max(1, w.WeaponCount(p)) : 1); i++)
            {
                why = mode == 1 ? w.PreviewPass(p, q, i).Blocked : w.PreviewGift(p, q, w.Content.Shop.Exchange.MinAmount).Blocked;
                if (why == null) return null;
            }
        }
        if (why!.Contains("already have", StringComparison.Ordinal)) return ["one request at a time", "one at a time"];
        if (why.Contains("money", StringComparison.Ordinal)) return [$"{money}: too low to gift", $"{money}: too low"];
        if (why.StartsWith("the fee", StringComparison.Ordinal)) return [$"{money}: under the fee", $"{money}: too low"];
        if (why.Contains("loadout", StringComparison.Ordinal)) return ["no free slot on the team", "no free slot"];
        if (why.Contains("at least one weapon", StringComparison.Ordinal)) return ["your only weapon", "only weapon"];
        return [Cap(why), "not now"];
    }

    private static bool AnyOutgoing(World w, int p)
    {
        foreach (TradeRequest t in w.Trades) if (t.From == p) return true;
        return w.PendingPool?.Initiator == p;
    }

    /// <summary>Details (Y) on an action card: its rules.</summary>
    private static ModalText TradeRules(World w, int p, int card)
    {
        string tax = string.Create(Inv, $"{w.Content.Shop.Exchange.TaxRate * 100:0.#}%");
        string[] rules = CardMode[card] switch
        {
            0 => ["Send coins to a teammate.", $"The gift is taxed {tax}: they get what's left.", "Your coins are held until they answer. Nothing moves until they say yes."],
            1 => ["Hand one of your weapons to a teammate with a free slot.", "You pay the fee. The weapon and the fee are held until they answer.", "Nothing moves until they say yes, and you always keep one weapon."],
            _ => ["Ask your teammates to help pay for one of your shop cards.", $"Everyone pays the same share, plus {tax} tax on it. You pay the rest.", "The card is locked while you wait. Nothing is paid until everyone says yes."],
        };
        var lines = rules.Select(r => new Line(r, Ui.Txt)).ToList();
        lines.Add(new Line($"A request ends by itself after {w.Content.Shop.Exchange.RequestSeconds:0} seconds.", Ui.Txt2));
        return new([CardName[card]], lines);
    }

    // ================================================================== the composer

    private void HandleCompose(World w, int p, Panel s)
    {
        MenuEdges e = s.E;
        Kind[] rows = ComposerRows(s);
        s.ComposeRow = Math.Clamp(s.ComposeRow + e.StepY, 0, rows.Length - 1);
        if (e.StepX != 0) TradeAdjust(w, p, s, rows[s.ComposeRow], e.StepX);
        int min = w.Content.Shop.Exchange.MinAmount;
        if (rows[s.ComposeRow] == Kind.TradeAmount && e.Pressed(Btn.X)) s.GiftAmount = s.GiftAmount >= w.Currency(p) ? min : Math.Max(min, w.Currency(p)); // all ↔ minimum
        if (e.Pressed(Btn.A) && Send(p, SendCommand(w, p, s)).Ok)
        {
            s.Modal = Modal.None;
            Toast(p, "Sent · waiting for an answer");
        }
    }

    /// <summary>Two steppers, what it costs (or why it can't go), and that they have to say yes.</summary>
    private static void DrawComposer(CanvasItem c, World w, int p, Lay l, Panel s, bool kb)
    {
        float sh = StepperH, need = S1 + Line(TLabel) + S5 + S1 + 2 * (sh + S2) + 2 * Line(TMin) + S5;
        Rect2 max = l.Large ? new Rect2(l.Section.Position, l.Section.Size) : l.Modal;
        var box = new Rect2(max.Position, new Vector2(max.Size.X, l.Small ? max.Size.Y : MathF.Min(need, max.Size.Y)));
        Ui.Box(c, box, Ui.ModalBg with { A = 1f }, null, 0, RLg);
        Rect2 b = Modal_(c, box, CardName[Array.IndexOf(CardMode, s.TradeMode)], 0, 1);
        float x = b.Position.X, wd = b.Size.X, y = b.Position.Y + S1;
        Kind[] rows = ComposerRows(s);
        for (int i = 0; i < rows.Length; i++, y += sh + S2)
        {
            (string label, string[] value) = StepperText(w, p, s, rows[i]);
            Stepper(c, new Rect2(x, y, wd, sh), label, value.FirstOrDefault(v => Ui.FitsAt(v, Ui.Scaled(TLabel), wd * 0.5f - 44, Ui.Bold)) ?? value[^1], i == s.ComposeRow ? StepperState.Focus : StepperState.Normal);
        }
        (string[] cost, string[] consent, bool blocked) = ComposerText(w, p, s);
        Ui.Text(c, new Vector2(x, y), Ui.First(wd, TMin, Ui.Bold, cost), TMin, Ui.Txt, Ui.Bold, wd);
        if (!blocked) Ui.Text(c, new Vector2(x, y + Line(TMin)), Ui.First(wd, TMin, null, consent), TMin, Ui.Txt, null, wd);
        if (!l.Small) return;
        // 3–4P: no help row under the panel, so the composer has its own buttons.
        List<(string Key, string Label)> keys = [("A", "Send")];
        if (ComposerRows(s)[Math.Min(s.ComposeRow, 1)] == Kind.TradeAmount) keys.Add(("X", "All / min"));
        HintBar(c, new Rect2(x, box.End.Y - S2 - HintH, wd, HintH), keys, kb);
    }

    private static (string Label, string[] Value) StepperText(World w, int p, Panel s, Kind row)
    {
        switch (row)
        {
            case Kind.TradeTo: return ("To", [GiftReceiver(w, p, s) is int to && to >= 0 ? PlayerMark(to) : "nobody"]);
            case Kind.TradeAmount: return (s.TradeMode == 2 ? "Ask each" : "Amount", [$"◎{Money(s.GiftAmount)}"]);
        }
        if (s.TradeMode == 1)
        {
            if (w.WeaponCount(p) == 0) return ("Weapon", ["none"]);
            WeaponSlot ws = w.WeaponAt(p, Math.Clamp(s.PassWeapon, 0, w.WeaponCount(p) - 1));
            return ("Weapon", [WeaponWord(w, ws, true), WeaponWord(w, ws, false)]);
        }
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
        return ("Card", offers.Length > 0 && offers[Math.Clamp(s.PoolCard, 0, offers.Length - 1)] is ShopOffer o ? [OfferName(w, o), OfferName(w, o, false)] : ["pick one"]);
    }

    /// <summary>The composer's two lines from the sim's previews: the cost (or the reason it can't go, alone) and the consent rule.</summary>
    private static (string[] Cost, string[] Consent, bool Blocked) ComposerText(World w, int p, Panel s)
    {
        int to = GiftReceiver(w, p, s), money = w.Currency(p);
        if (s.TradeMode != 2 && to < 0) return (["No teammate to trade with"], [], true);
        switch (s.TradeMode)
        {
            case 1:
                if (s.PassWeapon >= w.WeaponCount(p)) s.PassWeapon = 0;
                PassPreview pv = w.PreviewPass(p, to, s.PassWeapon);
                if (pv.Blocked is string why) return ([Cap(why)], [], true);
                return ([$"Fee ◎{pv.Fee} · ◎{Money(money)} → ◎{Money(money - pv.Fee)}"],
                    [$"{PlayerMark(to)} has to say yes · weapons {w.WeaponCount(to)} → {w.WeaponCount(to) + 1}", $"{PlayerMark(to)} has to say yes"], false);
            case 2:
                if (w.ShopOffers(p).Length == 0 || w.ShopOffers(p)[Math.Clamp(s.PoolCard, 0, w.ShopOffers(p).Length - 1)] is not ShopOffer o) return (["Pick one of your shop cards"], [], true);
                int mates = 0;
                for (int q = 0; q < SimConstants.MaxPlayers; q++) if (q != p && w.IsActive(q) && !w.HasLeft(q)) mates++;
                int own = o.Price - s.GiftAmount * mates, tax = w.TradeTax(s.GiftAmount);
                if (own < 0) return (["The asks are more than the price"], [], true);
                if (own > money) return ([$"Your part is ◎{own} · you have ◎{Money(money)}"], [], true);
                return ([$"◎{o.Price} · your part ◎{own} · each pays ◎{s.GiftAmount} + tax ◎{tax}", $"Your part ◎{own} · each ◎{s.GiftAmount} + ◎{tax} tax", $"Your part ◎{own}"], ["Everyone has to say yes"], false);
            default:
                GiftPreview g = w.PreviewGift(p, to, s.GiftAmount);
                if (g.Blocked is string no) return ([Cap(no)], [], true);
                return ([$"Tax ◎{g.Tax} · ◎{Money(money)} → ◎{Money(money - g.Amount)}"], [$"{PlayerMark(to)} has to say yes · gets ◎{g.Receives}"], false);
        }
    }

    // ================================================================== the revive charge

    /// <summary>The team revive-charge button's words: the price (your share), who has said yes, or why it can't be bought.</summary>
    private static (string Text, bool Off) ChargeText(World w, int p, Lay l)
    {
        if (w.PendingChargeBuy is ChargePurchase b)
        {
            int payers = 0, yes = 0;
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
                if (b.Shares[q] >= 0) { payers++; if ((b.ConfirmedMask & (1 << q)) != 0) yes++; }
            return ($"{(l.Small ? "+1 rev" : "+1 revive")} · {yes}/{payers} yes", false);
        }
        ChargeOffer o = w.ChargeOfferNow;
        if (o.Blocked is string why) return ($"{(w.Setup.PlayerCount == 1 ? "+1 second wind" : l.Small ? "+1 rev" : "+1 revive")} · {(w.Setup.PlayerCount == 1 && why.Contains("afford", StringComparison.Ordinal) ? $"◎{o.Price}" : why)}", true);
        if (w.Setup.PlayerCount == 1) return ($"+1 second wind ◎{o.Price}", false);
        int mine = o.Shares.Length > p && o.Shares[p] >= 0 ? o.Shares[p] : o.Price;
        bool even = o.Shares.Where(x => x >= 0).Distinct().Count() == 1; // the split follows what each of you has
        return (l.Small ? $"+1 rev ◎{mine}" : even ? $"+1 revive ◎{mine} each" : $"+1 revive · you ◎{mine}", false);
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
                    TradeEvent.Sent => string.Create(Inv, $"P{from + 1} asks the team to pool · TRADE"),
                    TradeEvent.Accepted => string.Create(Inv, $"Pool funded · P{from + 1} bought it"),
                    TradeEvent.Declined => string.Create(Inv, $"P{to + 1} said no · nothing paid"),
                    _ => "Pool cancelled · nothing paid",
                };
                for (int q = 0; q < SimConstants.MaxPlayers; q++) if (w.IsActive(q) && (q != from || (TradeEvent)e.Flags != TradeEvent.Sent)) Toast(q, pool);
                continue;
            }
            switch ((TradeEvent)e.Flags)
            {
                case TradeEvent.Sent: if (to >= 0) Toast(to, string.Create(Inv, $"P{from + 1} sent you a request · TRADE")); break;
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
