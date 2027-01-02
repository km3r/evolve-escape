using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// SHOP, built like BUILD: offers are names with a price (and a weapon's picture), and one box explains the
/// one you're on: what it does, what buying it changes, and the buttons. Under the box: reroll and the team's revive on
/// the left, your own weapons as small pictures on the right (the ones an offer touches are outlined). A half
/// or the whole screen has room for taller tiles and more words, and your weapons get a row of their own with names.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>The shop's places: the tiles' height, the box, the button row, the box's text size, and (1–2P) the row your weapons have.</summary>
    private readonly record struct ShopPage(float TileH, Rect2 Box, Rect2 Foot, int Text, Rect2 Held = default);

    private static ShopPage ShopPageFor(World w, int p, Lay l)
    {
        Rect2 sec = l.Section;
        if (l.Roomy)
        {
            float held = Line(TMin) + S1 + (l.Large ? 116 : 104 + NamesH(w, p, Cells(sec, w.SlotsShown(p), 1)[0].Size.X));
            ShopPage q = LargePage(sec, sec.Size.Y - held - S4, l.Large ? 4 : 5, true, l.Large ? TBody : TMin);
            return q with { Held = new Rect2(sec.Position.X, q.Foot.End.Y + S4, sec.Size.X, held) };
        }
        float foot = MathF.Max(38, Line(TMin) + 6), room = sec.Size.Y - foot - 2 * S2;
        // Two lines of words; a banner or large text over a short panel leaves one.
        float box = room - BoxH(2) >= 74 ? BoxH(2) : BoxH(1);
        float tile = MathF.Min(120, room - box);
        float y = sec.Position.Y + tile + S2;
        return new(tile, new Rect2(sec.Position.X, y, sec.Size.X, room - tile), new Rect2(sec.Position.X, sec.End.Y - foot, sec.Size.X, foot), TMin);
    }

    /// <summary>1–2P: tiles, box and button row in <paramref name="room"/>, top down. The box gets <paramref name="lines"/> lines where the tiles keep a height that shows a picture.</summary>
    private static ShopPage LargePage(Rect2 sec, float room, int lines, bool buttons, int text)
    {
        float foot = buttons ? MathF.Max(44, Line(TLabel) + 12) : 0, left = room - S3 - (buttons ? foot + S3 : 0);
        while (lines > 2 && left - BoxH(lines, text) < 170) lines--;
        float box = BoxH(lines, text), tile = MathF.Min(230, left - box), y = sec.Position.Y + tile + S3;
        return new(tile, new Rect2(sec.Position.X, y, sec.Size.X, box), new Rect2(sec.Position.X, y + box + (buttons ? S3 : 0), sec.Size.X, foot), text);
    }

    /// <summary>The height of the strip your weapons' names need under pictures this wide (2P).</summary>
    private static float NamesH(World w, int p, float cell) =>
        Enumerable.Range(0, w.WeaponCount(p)).Select(i => TileName(w.Content.WeaponList[w.WeaponAt(p, i).Weapon], cell)?.Height + S1 ?? 0).DefaultIfEmpty(0).Max();

    /// <summary>The box's height with a title, <paramref name="lines"/> lines of words and the buttons, with air between them.</summary>
    private static float BoxH(int lines) => BoxH(lines, TMin);
    private static float BoxH(int lines, int text) => S2 + S1 + Line(TLabel) + 2 + (lines + 1) * Line(text) + S1 + (lines > 1 ? 2 * S1 : 0) + (text > TMin ? (lines - 1) * S1 : 0);

    private static Rect2 FootButton(ShopPage q, float x, string label) => new(x, q.Foot.Position.Y, Ui.Width(label, TLabel, Ui.Bold) + 2 * S3 + 1, q.Foot.Size.Y);

    /// <summary>The revive button: its price for you, or who has said yes. The box has the words.</summary>
    private static string ReviveText(World w, int p)
    {
        if (w.PendingChargeBuy is ChargePurchase b) return Answers(b) is var a ? $"✚ {a.Yes}/{a.Of}" : "";
        ChargeOffer o = w.ChargeOfferNow;
        return $"✚ ◎{(o.Shares.Length > p && o.Shares[p] >= 0 ? o.Shares[p] : o.Price)}";
    }

    private static (int Yes, int Of) Answers(ChargePurchase b)
    {
        int[] payers = [.. Enumerable.Range(0, b.Shares.Length).Where(q => b.Shares[q] >= 0)];
        return (payers.Count(q => (b.ConfirmedMask & (1 << q)) != 0), payers.Length);
    }

    private static void ShopPageItems(List<Item> items, World w, int p, Lay l)
    {
        ShopPage q = ShopPageFor(w, p, l);
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
        Rect2[] tiles = Cells(l.Section, offers.Length, q.TileH, l.Large ? S3 : S2);
        for (int i = 0; i < offers.Length; i++)
            if (offers[i] != null) items.Add(new Item(Kind.ShopCard, i, 0, i, tiles[i]));
        Rect2 reroll = FootButton(q, q.Foot.Position.X, RerollText(l, w.ShopRerollCost(p)));
        items.Add(new Item(Kind.ShopReroll, 0, 1, 0, reroll));
        if (w.ChargeOfferNow.Offered) items.Add(new Item(Kind.ChargeBuy, 0, 1, 1, FootButton(q, reroll.End.X + S2, ReviveText(w, p))));
    }

    // ================================================================== drawing

    private void DrawShopPage(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur, bool kb)
    {
        ShopPage q = ShopPageFor(w, p, l);
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
        Rect2[] tiles = Cells(l.Section, offers.Length, q.TileH, l.Large ? S3 : S2);
        for (int i = 0; i < offers.Length; i++)
        {
            if (offers[i] is ShopOffer o) OfferTile(c, w, p, tiles[i], o, i, cur is { Kind: Kind.ShopCard } f && f.Index == i);
            else
            {
                Dashed(c, tiles[i], Ui.LineIdle);
                Ui.TextMid(c, tiles[i].Position, tiles[i].Size.Y, "SOLD", TMin, Ui.Off, Ui.Bold, tiles[i].Size.X, HorizontalAlignment.Center);
            }
        }
        float x = q.Foot.Position.X;
        foreach (Item it in items)
        {
            if (it.Kind == Kind.ShopReroll) ListRow(c, it.Rect, RerollText(l, w.ShopRerollCost(p)), focus: On(cur, it), disabled: w.WhyCannotRerollShop(p) != null);
            else if (it.Kind == Kind.ChargeBuy) ListRow(c, it.Rect, ReviveText(w, p), focus: On(cur, it), disabled: w.PendingChargeBuy == null && w.ChargeOfferNow.Blocked != null);
            else continue;
            x = MathF.Max(x, it.Rect.End.X);
        }
        if (l.Roomy) HeldTiles(c, w, p, q.Held, cur, l.Large);
        else HeldRow(c, w, p, q.Foot, x + S5, cur);
        Ui.Box(c, q.Box, Ui.Tile, null, 0, RSm);
        switch (cur)
        {
            case { Kind: Kind.ShopCard } on when offers[on.Index] is ShopOffer o:
                if (o.Kind == ShopOfferKind.Item) ItemOfferBox(c, w, p, q, o, on, kb);
                else WeaponOfferBox(c, w, p, q, o, on, kb);
                break;
            case { Kind: Kind.ShopReroll } on:
                SayBox(c, p, q, "New offers", "", "Locked ones stay.", w.WhyCannotRerollShop(p) is string no ? new([Cap(no)], Can: false) : new(["Reroll"]), "", kb, TipKey(w, p, on));
                break;
            case { Kind: Kind.ChargeBuy }: ReviveBox(c, w, p, q, kb); break;
        }
    }

    /// <summary>Your weapons, small, at the right end of the bottom row; the ones the offer combines with, fuses with or feeds are outlined.</summary>
    private static void HeldRow(CanvasItem c, World w, int p, Rect2 foot, float from, Item? cur)
    {
        int slots = w.SlotsShown(p);
        float cw = MathF.Min(foot.Size.Y * BuildModels.WeaponAspect, (foot.End.X - from - (slots - 1) * S1) / slots), x = foot.End.X - slots * cw - (slots - 1) * S1;
        HashSet<int> touched = OutlineFor(w, p, cur);
        if (x - S2 - Ui.Width("Yours", TMin) >= from) Ui.TextMid(c, new Vector2(x - S2 - Ui.Width("Yours", TMin), foot.Position.Y), foot.Size.Y, "Yours", TMin, Ui.Txt2);
        for (int i = 0; i < slots; i++, x += cw + S1)
        {
            var r = new Rect2(x, foot.Position.Y, cw, foot.Size.Y);
            if (i >= w.WeaponCount(p)) { Dashed(c, r, Ui.LineIdle); continue; }
            bool on = touched.Contains(i);
            Ui.Box(c, r, Ui.Tile, on ? Ui.Txt : null, on ? FrameW : 0, RSm);
            WeaponPicture(c, w.Content.WeaponList[w.WeaponAt(p, i).Weapon], r.Grow(-3));
        }
    }

    /// <summary>1–2P: your weapons as BUILD shows them (picture, name, tier, element), in a row of their own; the ones the offer goes into are outlined.</summary>
    private void HeldTiles(CanvasItem c, World w, int p, Rect2 r, Item? cur, bool large)
    {
        float head = Caps(c, r.Position, "Your weapons", r.Size.X) + S1;
        HashSet<int> touched = OutlineFor(w, p, cur);
        Rect2[] cells = Cells(new Rect2(r.Position.X, r.Position.Y + head, r.Size.X, r.Size.Y - head), w.SlotsShown(p), r.Size.Y - head, large ? S3 : S2);
        float names = large ? 0 : NamesH(w, p, cells[0].Size.X); // 1P has the name on the picture's last line
        for (int i = 0; i < cells.Length; i++)
        {
            if (i >= w.WeaponCount(p)) { Dashed(c, cells[i], Ui.LineIdle); continue; }
            PictureTile(c, w, p, cells[i], i, false, false, large, names);
            if (touched.Contains(i)) Ui.Frame(c, cells[i].Grow(2), Ui.Txt, FrameW, RSm + 2);
        }
    }

    /// <summary>A weapon's picture as large as <paramref name="r"/> takes. No model yet: as much of its name as fits.</summary>
    private static void WeaponPicture(CanvasItem c, WeaponDef wd, Rect2 r, bool faded = false)
    {
        float pw = MathF.Min(r.Size.X, r.Size.Y * BuildModels.WeaponAspect);
        var size = new Vector2(pw, pw / BuildModels.WeaponAspect);
        if (BuildModels.Weapon(wd.Id, c, size.Y) is Texture2D pic) c.DrawTextureRect(pic, new Rect2(r.Position + (r.Size - size) / 2, size), false);
        else if (r.Size.Y >= Line(TMin) && Ui.FirstAt(r.Size.X, Ui.Scaled(TMin), Ui.Bold, wd.ShortDisplay, wd.ShortDisplay.Split(' ')[0], wd.ShortDisplay[..2]) is { Length: > 0 } name)
            Ui.TextMid(c, r.Position, r.Size.Y, name, TMin, Ui.Txt, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
        if (faded) c.DrawRect(r, Ui.Tile with { A = 0.7f });
    }

    /// <summary>
    /// An offer: its name and price, and a weapon's picture and tier. A tag says when it goes into a weapon you hold, or
    /// FULL (over a faded picture) when you have no place for it.
    /// </summary>
    private static void OfferTile(CanvasItem c, World w, int p, Rect2 r, ShopOffer o, int index, bool focus)
    {
        bool item = o.Kind == ShopOfferKind.Item, poor = o.Price > w.Currency(p);
        Ui.Box(c, r, item ? Ui.CardItem : Ui.Tile, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RSm);
        bool large = r.Size.Y >= 150, wide = large && r.Size.X >= 190; // 1–2P, 1P
        int num = wide ? TNum : r.Size.Y >= 100 ? TLabel : TMin, words = wide ? TLabel : TMin; // a short tile gives the room to the picture
        float line = Line(num), foot = r.End.Y - S1 - line, pad = wide ? S3 : S2;
        Rect2 top = new(r.Position.X + S1, r.Position.Y + S1, r.Size.X - 2 * S1, foot - r.Position.Y - S1);
        // The price, bottom right; one you can't pay is grey with ⊘ for its coin.
        string price = o.Price.ToString(CultureInfo.InvariantCulture);
        float px = r.End.X - pad - Ui.Width(price, num, Ui.Bold), left = IconMin; // left: what the bottom row has at its other end
        if (item)
        {
            string name = w.Content.Item(o.Id).Display;
            Ui.Block b = Ui.Layout(name, words, r.Size.X - 2 * pad, top.Size.Y, Ui.Bold, 2, lineK: 1.06f);
            if (!b.Fits) b = Ui.Layout(BuildSheet.ShortName(name), words, r.Size.X - 2 * pad, top.Size.Y, Ui.Bold, 2);
            Ui.Draw(c, new Vector2(r.Position.X + pad, top.Position.Y), b, Ui.Txt, r.Size.X - 2 * pad);
            // Its picture, as big as the room under the name allows; the lock sits beside it.
            // It stops short of the coin (a three-digit price in a narrow tile).
            float room = px - IconMin - 2 * S1 - r.Position.X - pad - (o.Locked ? IconMin + S1 : 0);
            float side = large ? Math.Clamp(foot - top.Position.Y - b.Height - S2, IconMin, 96) : MathF.Min(room, Math.Clamp(r.End.Y - S1 - top.Position.Y - b.Lines.Count * Line(TMin) * 1.06f, IconMin, IconMin * 2f));
            // 1–2P: in the middle, where a weapon has its picture.
            float under = top.Position.Y + b.Height;
            Ui.Draw(c, Ui.PictureOf(w.Content.Item(o.Id)), large ? new Vector2(r.GetCenter().X - side / 2, (under + foot - side) / 2) : new Vector2(r.Position.X + pad, r.End.Y - S1 - side), side, Ui.Txt2);
            if (o.Locked) Ui.Draw(c, G.Lock, new Vector2(r.Position.X + pad + (large ? 0 : side + S1), foot + (line - IconMin) / 2), IconMin, Ui.Txt);
        }
        else
        {
            WeaponDef wd = w.Content.Weapon(o.Id);
            WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
            bool fits = pv.CannotHold == null && w.CanPlaceWeapon(p, o.Id, o.Tier);
            string tag = !fits ? pv.CannotHold == null ? "FULL" : "" : Combines(w, p, o, pv) ? $"→ T{o.Tier + 1}" : w.ShopFusePartner(p, index) >= 0 ? "FUSE" : w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id)) >= 0 ? "FEED" : "";
            float tw = tag.Length > 0 ? Ui.Width(tag, TMin, Ui.Bold) + S2 : 0;
            // The name first (new players don't know the shapes yet, user 2026-12-29), then the picture with the tag beside it.
            float width = r.Size.X - 2 * pad, one = Line(words);
            string name = Ui.FirstAt(width, Ui.Scaled(words), Ui.Bold, wd.Display, wd.ShortDisplay);
            Ui.Block nb = Ui.Layout(name.Length > 0 ? name : wd.ShortDisplay, words, width, top.Size.Y, Ui.Bold, name.Length > 0 ? 1 : 2, lineK: 1.06f);
            if (!nb.Fits) nb = Ui.Layout(wd.ShortDisplay.Split(' ')[0], words, width, top.Size.Y, Ui.Bold, 1);
            Ui.Draw(c, new Vector2(r.Position.X + pad, top.Position.Y), nb, fits ? Ui.Txt : Ui.Txt2, width);
            var art = new Rect2(top.Position.X, top.Position.Y + MathF.Max(one, nb.Height), top.Size.X, foot - top.Position.Y - MathF.Max(one, nb.Height));
            bool roomy = art.Size.Y >= one - 2; // a short tile (large text, a banner): no picture, and the tag takes the tier's place
            // Five offers, large text and a three-digit price: the tag shrinks to its sign (with no free slot it's the grey name).
            if (!roomy && tag.Length > 0 && r.Position.X + S1 + tw + 2 > px)
            {
                tag = tag switch { "FUSE" => "⛓", "FEED" => "⬢", "FULL" => "", _ => "→" };
                tw = tag.Length > 0 ? Ui.Width(tag, TMin, Ui.Bold) + S2 : 0;
            }
            float lockW = o.Locked && roomy ? IconMin + S1 : 0;
            if (roomy && BuildModels.HasWeapon(wd.Id)) WeaponPicture(c, wd, new Rect2(art.Position.X + lockW, art.Position.Y, art.Size.X - tw - lockW - (tw > 0 ? S1 : 0), art.Size.Y), faded: !fits);
            if (o.Locked) Ui.Draw(c, G.Lock, roomy ? new Vector2(r.Position.X + pad, art.Position.Y + (art.Size.Y - IconMin) / 2) : new Vector2(r.End.X - S1 - IconMin, r.Position.Y + S1), IconMin, Ui.Txt);
            if (tag.Length > 0)
            {
                var tr = roomy ? new Rect2(r.End.X - pad - tw, art.Position.Y + (art.Size.Y - one + 2) / 2, tw, one - 2) : new Rect2(r.Position.X + S1, foot + (line - one + 2) / 2, tw, one - 2);
                Ui.Box(c, tr, fits ? Ui.ChainBlue : Ui.ButtonBg, null, 0, RSm);
                if (tag == "⛓") Ui.Draw(c, G.Chain, tr.GetCenter() - new Vector2(IconMin, IconMin) / 2, IconMin, Ui.Ink);
                else Ui.TextMid(c, tr.Position, tr.Size.Y, tag, TMin, fits ? Ui.Ink : Ui.Txt, Ui.Bold, tr.Size.X, HorizontalAlignment.Center);
            }
            if (roomy || tag.Length == 0) Ui.TextMid(c, new Vector2(r.Position.X + pad, foot), line, $"T{o.Tier}", words, Ui.Txt2, Ui.Bold);
            left = roomy || tag.Length == 0 ? Ui.Width($"T{o.Tier}", words, Ui.Bold) : tw - pad + S1;
        }
        Ui.TextMid(c, new Vector2(px, foot), line, price, num, poor ? Ui.Txt2 : Ui.Txt, Ui.Bold);
        // Five offers and a three-digit price: the number does without its coin.
        if (px - S1 - IconMin >= r.Position.X + pad + left + 2) 
        {
            var mark = new Vector2(px - S1 - IconMin, foot + (line - IconMin) / 2);
            if (poor) Ui.Draw(c, G.Ban, mark, IconMin, Ui.Txt2);
            else PriceMark(c, mark, o.Price, o.Normal, Ui.Txt2, Ui.Txt);
        }
    }

    /// <summary>The fit probe: every panel's quarter shop with the focus on this row and column (the offers, then the buttons).</summary>
    internal void ProbeShop(int row, int col)
    {
        ProbeState(1, false);
        foreach (Panel s in _p) s.Focus[1] = (row, col);
    }

    // ================================================================== the box

    /// <summary>The box's last line: what Ⓐ does (<paramref name="Words"/>, longest first), in blue when it goes into a weapon you hold; or, with ⊘, why it can't. <paramref name="Wait"/>: nothing to press, nothing wrong.</summary>
    private readonly record struct Act(string[] Words, bool Can = true, bool Blue = false, bool Wait = false);

    /// <summary>One more fact in the box, longest form first. <paramref name="Keep"/>: it holds a line even when what the thing does could use it.</summary>
    private readonly record struct Say(string[] Forms, Color? Color = null, bool Keep = false);

    /// <summary>A name with one fact beside it (<paramref name="mark"/>: that fact's element or strain), what it does, then the buttons. <paramref name="x"/>: what Ⓧ does ("" nothing). <paramref name="more"/>: more facts, most needed first, while there's room.</summary>
    private void SayBox(CanvasItem c, int p, ShopPage q, string name, string right, string does, Act act, string x, bool kb, string? tip = null, IReadOnlyList<Say>? more = null, string? mark = null, string? brief = null)
    {
        Rect2 b = BoxInner(q.Box);
        int size = q.Text;
        float line = Line(size), y = BoxTitle(c, b, right, name), foot = b.End.Y - line, end = b.End.X;
        if (mark != null) Ui.TagMark(c, mark, new Vector2(b.End.X - Ui.Width(right, TMin) - S2 - IconMin, b.Position.Y + (Line(TLabel) - IconMin) / 2), IconMin);
        float gap = foot - y >= 2 * line + 2 * S1 - 0.5f ? S1 : 0; // air under the title and between facts, where there's room
        y += gap;
        Say[] facts = [.. (more ?? []).Where(m => m.Forms.Any(f => f.Length > 0))];
        // A fact that must show keeps a line, while the words have one of their own.
        float kept = foot - y >= 2 * line - 0.5f && facts.Any(m => m.Keep && m.Forms.Any(f => f.Length > 0 && Ui.FitsAt(f, Ui.Scaled(size), b.Size.X))) ? line + gap : 0;
        if (does.Length > 0)
        {
            float room = foot - y - kept + 0.5f;
            Ui.Block say = SentenceBlock(does, size, b.Size.X, room);
            // Not even its first sentence fits beside a fact: what the thing does goes first.
            if (!say.Fits && brief == null && kept > 0) say = SentenceBlock(does, size, b.Size.X, room += kept);
            // One line left (a banner over large text): the short form, else where to read it.
            if (!say.Fits && brief != null) say = Ui.Layout(brief, size, b.Size.X, room);
            if (!say.Fits) say = Ui.Layout($"{(kb ? "Tab" : "Ⓨ")} says what it does", size, b.Size.X, room);
            y += Ui.Draw(c, new Vector2(b.Position.X, y), say, Ui.Txt2, b.Size.X) + gap;
        }
        foreach (Say m in facts)
            foreach (string f in m.Forms.Where(f => f.Length > 0))
            {
                Ui.Block say = Ui.Layout(f, size, b.Size.X, foot - y - (m.Keep ? 0 : gap) + 0.5f); // one that needn't show never crowds the buttons
                if (!say.Fits) continue;
                y += Ui.Draw(c, new Vector2(b.Position.X, y), say, m.Color ?? Ui.Txt, b.Size.X) + gap;
                break;
            }
        if (tip != null && TipsOn(p) && y + line <= foot + 0.5f && Tips.TryGetValue(tip, out string? text) && Ui.FitsAt(text, Ui.Scaled(size), b.Size.X - IconMin - S2))
        {
            Mark(c, new Vector2(b.Position.X, y + (line - IconMin) / 2), "?");
            Ui.Text(c, new Vector2(b.Position.X + IconMin + S2, y), text, size, Ui.ChainBlue);
        }
        if (x.Length > 0)
        {
            end -= Ui.Width(x, size);
            Ui.TextMid(c, new Vector2(end, foot), line, x, size, Ui.Txt2);
            end -= Ui.ButtonWidth("X", kb, (int)IconMin) + S1;
            Ui.Button(c, new Vector2(end, foot + (line - IconMin) / 2), "X", kb, (int)IconMin);
            Tap(kb, end, b.End.X, foot, line, "X");
            end -= S3;
        }
        float ax = b.Position.X;
        if (act.Words.Length == 0) return;
        if (act.Can) ax += Ui.Button(c, new Vector2(ax, foot + (line - IconMin) / 2), "A", kb, (int)IconMin) + S2;
        else if (!act.Wait) { Ui.Draw(c, G.Ban, new Vector2(ax, foot + (line - IconMin) / 2), IconMin, Ui.Txt2); ax += IconMin + S2; }
        ax += Ui.TextMid(c, new Vector2(ax, foot), line, Ui.First(end - ax, size, Ui.Bold, act.Words), size, act.Blue ? Ui.ChainBlue : act.Can ? Ui.Txt : Ui.Txt2, Ui.Bold, end - ax);
        if (act.Can) Tap(kb, b.Position.X, ax, foot, line, "A");
    }

    /// <summary>What a card with a swung price would cost anyone else (The Gambler); nothing for a normal price.</summary>
    private static string[] NormalPrice(ShopOffer o) => o.Normal == 0 || o.Normal == o.Price ? [] : [$"◎{o.Price}, normally ◎{o.Normal}", $"normally ◎{o.Normal}"];

    private static string LockWords(ShopOffer o) => o.Locked ? "Unlock" : "Lock";

    private static Act NeedMore(World w, int p, int price) => new([$"Need ◎{price - w.Currency(p)} more"], Can: false);

    /// <summary>"⬆ Max HP 100 → 105": every stat change reads like this, the sign as a mark and never colour alone.</summary>
    private static string ChangeOf(StatChange x) => $"{(x.After < x.Before ? "⬇" : "⬆")} {x.Stat.Display} {BreakSections.Format(x.Stat, x.Before)} → {BreakSections.Format(x.Stat, x.After)}";

    /// <summary>Whether its stat changes are all it does, so "0 → 1 Armor" says it and the description would only repeat it.</summary>
    private static bool OnlyStats(ItemDef d) => PlainStats(d.Modifiers) && d.Effects.Length == 0 && d.CountModifiers.Length == 0 && d.Links.Length == 0 && d.Aura == null && d.PriceRisePerCopy == 0 && !d.RevealsRecipes;
    private static bool OnlyStats(MutationDef d) => PlainStats(d.Modifiers) && d.Effects.Length == 0 && d.CountModifiers.Length == 0 && d.Fill == null && d.Aura == null;
    private static bool PlainStats(ModifierDef[] mods) => mods.Length > 0 && mods.All(m => m.Filter == null && m.When == null);

    /// <summary>"⬇ Move speed 0% → -4% · ⬆ Armor 0 → 2": what changes, losses first.</summary>
    private static string Changes(IReadOnlyList<StatChange> changes) =>
        string.Join(" · ", Ordered(changes).Select(ChangeOf));

    private void ItemOfferBox(CanvasItem c, World w, int p, ShopPage box, ShopOffer o, Item cur, bool kb)
    {
        ItemDef item = w.Content.Item(o.Id);
        int have = w.Items(p).Count(x => x == o.Id);
        SayBox(c, p, box, item.Display, have > 0 ? $"you have {have}" : "", OnlyStats(item) ? Changes(w.PreviewStats(p, item.Modifiers)) : item.Description, o.Price > w.Currency(p) ? NeedMore(w, p, o.Price) : new(["Buy"]), LockWords(o), kb, TipKey(w, p, cur), [new(NormalPrice(o), Keep: true)], brief: item.Short);
    }

    private void WeaponOfferBox(CanvasItem c, World w, int p, ShopPage box, ShopOffer o, Item cur, bool kb)
    {
        WeaponDef wd = w.Content.Weapon(o.Id);
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        string mode = wd.Tags.Contains(EngineTags.ModeHybrid) ? "Auto + aimed" : wd.Tags.Contains(EngineTags.ModeAimed) ? "Aimed" : "Auto";
        string[] change = WeaponChange(w, p, o, cur.Index);
        bool full = w.WeaponCount(p) >= w.WeaponSlotCount(p), combines = Combines(w, p, o, pv);
        int fuse = w.ShopFusePartner(p, cur.Index), feed = w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id));
        string right = $"{mode} · ≈ {pv.Dps:0} DPS";
        string[] more = [];
        Act act;
        if (pv.CannotHold is string no) act = new([Cap(no)], Can: false);
        else if (!w.CanPlaceWeapon(p, o.Id, o.Tier)) act = new(["No free slot · sell one in BUILD", "No free slot"], Can: false);
        else if (o.Price > w.Currency(p)) act = NeedMore(w, p, o.Price);
        else if (fuse >= 0) act = new(["See the fusion"], Blue: true);
        else if (combines) act = new(full ? [$"Buy → T{o.Tier + 1}"] : [$"Buy, combine in BUILD → T{o.Tier + 1}", "Buy a pair"], Blue: true);
        else if (feed >= 0) act = new(full ? ["Buy and feed"] : ["Buy, feed in BUILD", "Buy to feed"], Blue: true);
        else act = new(["Buy"]);
        // One more fact: what it changes for a weapon you hold, a partner it can't fuse with yet, or your best of its kind.
        string mine(int i) => w.Content.WeaponList[w.WeaponAt(p, i).Weapon].ShortDisplay;
        int later = pv.Partners.Where(f => f.OwnedIndex >= 0 && !IsEvolved(w, w.WeaponAt(p, f.OwnedIndex).Weapon)).Select(f => f.OwnedIndex).DefaultIfEmpty(-1).First();
        if (combines) more = [$"Your {wd.ShortDisplay}: {change[0].Replace(" (est.)", "", StringComparison.Ordinal)}"];
        else if (fuse >= 0) more = [$"With your {mine(fuse)}: {change[0].Replace(" (est.)", "", StringComparison.Ordinal)}", $"Fuses with your {mine(fuse)}"];
        else if (feed >= 0) more = [$"Feeds your {change[0]}"];
        else if (later >= 0) more = [$"Fuses with your {mine(later)} at T{w.Content.Shop.FusionMinTier}", $"Fuses with your {mine(later)}"];
        else if (pv.BestSameMode.Length > 0) more = [$"vs your {pv.BestSameMode}: ≈ {pv.BestSameModeDps:0} DPS"];
        SayBox(c, p, box, $"{wd.Display} T{o.Tier}", right, WeaponWords(w, wd), act, LockWords(o), kb, TipKey(w, p, cur), [new(more, Keep: true), new(NormalPrice(o))], mark: wd.Tags.FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal)));
    }

    private void ReviveBox(CanvasItem c, World w, int p, ShopPage box, bool kb)
    {
        ChargeOffer o = w.ChargeOfferNow;
        string have = $"team has {w.ReviveCharges}", does = "Revives a teammate mid-wave. Everyone pays.";
        if (w.PendingChargeBuy is ChargePurchase b)
        {
            (int yes, int of) = Answers(b);
            bool mine = b.Initiator == p, asked = !mine && b.Shares[p] >= 0 && (b.ConfirmedMask & (1 << p)) == 0;
            SayBox(c, p, box, "Team revive", have, does, asked ? new([$"Pay ◎{b.Shares[p]}"]) : new([$"{yes} of {of} said yes"], Can: false, Wait: true), mine ? "Cancel" : "", kb);
            return;
        }
        int share = o.Shares.Length > p && o.Shares[p] >= 0 ? o.Shares[p] : o.Price;
        SayBox(c, p, box, "Team revive", have, does, o.Blocked is string why ? new([Cap(why)], Can: false) : new([$"Ask the team · ◎{share}"]), "", kb);
    }
}
