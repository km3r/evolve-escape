using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// PICKS, built like the shop beside it (BreakScreen.Shop.cs): each card is a tile (a
/// stat's number, an implant's picture, a serum's or item's name), and one box says what the one you're on does and what
/// taking it changes. Under the box: reroll, and with a mutation on offer your body slots and strains.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>Whether there's a reroll to offer: the prep break has no money, and a bonus item can't be rerolled.</summary>
    private static bool CanReroll(World w, PickOffer offer) => !w.IsPrepBreak && offer.Kind != PickKind.Item;

    /// <summary>The quarter's places. With no reroll there's no bottom row: the box takes it.</summary>
    private static ShopPage PickPageFor(World w, Lay l, PickOffer offer)
    {
        Rect2 sec = l.Section;
        if (l.Roomy) return LargePage(sec, sec.Size.Y, offer.Kind == PickKind.Mutation ? l.Large ? 7 : 9 : offer.Kind == PickKind.Stat ? 2 : 3, CanReroll(w, offer), l.Large ? TBody : TMin);
        float foot = !CanReroll(w, offer) ? 0 : MathF.Max(38, Line(TMin) + 6), room = sec.Size.Y - S2 - (foot > 0 ? foot + S2 : 0);
        // As many lines of words as leave the tiles room for a name on two lines and a mark under it.
        float least = 1.8f * Line(TMin) + IconMin + S2;
        int lines = offer.Kind == PickKind.Stat ? 2 : 3; // a stat is one sentence: its number gets the room
        while (lines > 1 && room - BoxH(lines) < least) lines--;
        float tile = MathF.Min(140, room - BoxH(lines));
        return new(tile, new Rect2(sec.Position.X, sec.Position.Y + tile + S2, sec.Size.X, room - tile), new Rect2(sec.Position.X, sec.End.Y - foot, sec.Size.X, foot), TMin);
    }

    private static void PickPageItems(List<Item> items, World w, int p, Lay l, PickOffer offer)
    {
        ShopPage q = PickPageFor(w, l, offer);
        Rect2[] tiles = Cells(l.Section, offer.Cards.Count, q.TileH, l.Large ? S3 : S2);
        for (int i = 0; i < tiles.Length; i++) items.Add(new Item(Kind.PickCard, i, 0, i, tiles[i]));
        if (CanReroll(w, offer)) items.Add(new Item(Kind.PickReroll, 0, 1, 0, FootButton(q, q.Foot.Position.X, RerollText(l, w.RerollCost(p, offer.Kind)))));
    }

    // ================================================================== drawing

    private void DrawPickPage(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur, bool kb)
    {
        if (w.CurrentOffer(p) is not PickOffer offer)
        {
            if (w.IsPrepBreak) EmptyState(c, l.Section, "Starting picks done");
            else EmptyState(c, l.Section, $"No picks waiting · next at Lv {w.Level(p) + 1}", "No picks waiting");
            return;
        }
        ShopPage q = PickPageFor(w, l, offer);
        int cost = w.RerollCost(p, offer.Kind);
        bool poor = w.Currency(p) < cost;
        foreach (Item it in items)
            if (it.Kind == Kind.PickCard) PickTile(c, w, p, it.Rect, offer, it.Index, On(cur, it));
            else
            {
                ListRow(c, it.Rect, RerollText(l, cost), focus: On(cur, it), disabled: poor);
                if (offer.Kind == PickKind.Mutation) HeldStrains(c, w, p, q.Foot, it.Rect.End.X + S5);
            }
        Ui.Box(c, q.Box, Ui.Tile, null, 0, RSm);
        if (cur is { Kind: Kind.PickReroll } r) SayBox(c, p, q, "New cards", "", "", poor ? NeedMore(w, p, cost) : new(["Reroll"]), "", kb, TipKey(w, p, r));
        else if (cur is { Kind: Kind.PickCard } on)
            switch (offer.Kind)
            {
                case PickKind.Stat: StatPickBox(c, w, p, q, offer, on, kb); break;
                case PickKind.Item: ItemPickBox(c, w, p, q, offer, on, kb); break;
                default: MutationPickBox(c, w, p, q, offer, on, kb, l.Roomy); break;
            }
    }

    /// <summary>Your body slots and how far each strain is, at the right end of the bottom row.</summary>
    private static void HeldStrains(CanvasItem c, World w, int p, Rect2 foot, float from)
    {
        float s = IconMin, h = MathF.Min(foot.Size.Y, 34), body = Ui.BodySlotWidth(h), width = body, y = foot.Position.Y + (foot.Size.Y - s) / 2;
        var rows = new List<(StrainDef Strain, int Have, int Of, float W)>();
        foreach (StrainRow st in StrainRows(w, p))
        {
            int of = st.Strain.Sets.Length > 0 ? st.Strain.Sets.Max(z => z.Count) : st.Count;
            float sw = s + S1 + PipsWidth(s, of);
            if (foot.End.X - from < width + S4 + sw) break;
            rows.Add((st.Strain, Math.Min(st.Count, of), of, sw));
            width += S4 + sw;
        }
        float x = foot.End.X - width, yours = Ui.Width("Yours", TMin);
        if (x - S2 - yours >= from) Ui.TextMid(c, new Vector2(x - S2 - yours, foot.Position.Y), foot.Size.Y, "Yours", TMin, Ui.Txt2);
        Ui.BodySlot(c, new Vector2(x, foot.Position.Y + (foot.Size.Y - h) / 2), h, null, Occupied(w, p));
        x += body + S4;
        foreach ((StrainDef st, int have, int of, float sw) in rows)
        {
            Ui.TagMark(c, st.Tag, new Vector2(x, y), s);
            Ui.Pips(c, new Vector2(x + s + S1, y), s, have, of, Ui.Txt);
            x += sw + S4;
        }
    }

    /// <summary>A card: a stat's name and number; a mutation's or item's name, with an implant's picture, its strain's mark, and a tag for what it does to what you hold.</summary>
    private static void PickTile(CanvasItem c, World w, int p, Rect2 r, PickOffer offer, int index, bool focus)
    {
        PickCard card = offer.Cards[index];
        Ui.Box(c, r, Ui.CardItem, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RSm);
        bool large = r.Size.Y >= 150, wide = large && r.Size.X >= 220; // 1–2P, 1P
        int words = wide ? TLabel : TMin;
        float pad = wide ? S3 : S2, icon = wide ? IconCard : IconMin, line = Line(words);
        Rect2 b = r.GrowIndividual(-pad, large ? -S2 : -S1 - 2, -pad, large ? -S2 : -S1 - 2);
        if (offer.Kind == PickKind.Stat)
        {
            // Its name, then its picture beside its number (a narrow card: the picture over the number's row, or the number alone).
            string stat = w.Content.Stats.Contains(card.Id) ? w.Content.Stats.Get(card.Id).Display : card.Id, value = BreakSections.Describe(w.Content, card).Split(' ')[0];
            Ui.Block nb = Ui.Layout(stat, words, b.Size.X, 2 * line, Ui.Bold, 2, lineK: 1.06f);
            float top = b.Position.Y + Ui.Draw(c, b.Position, nb, Ui.Txt, b.Size.X), left = b.End.Y - top;
            int size = new[] { large ? 84 : 49, 49, TTitle, TLabel }.FirstOrDefault(s => Line(s) <= left + 2 && Ui.FitsAt(value, Ui.Scaled(s), b.Size.X, Ui.Bold), TMin);
            string picture = w.Content.Stats.Contains(card.Id) ? Ui.PictureOf(w.Content.Stats.Get(card.Id)) : G.Stat;
            float gap = large ? S4 : S2, side = MathF.Min(left, large ? 84 : 44);
            while (size > TMin && Ui.Width(value, size, Ui.Bold) + gap + side > b.Size.X) size--;
            float vw = Ui.Width(value, size, Ui.Bold), from = b.Position.X + (b.Size.X - vw - gap - side) / 2;
            if (side < IconMin || from < b.Position.X - 0.5f) { Ui.TextMid(c, new Vector2(b.Position.X, top), left, value, size, Ui.Txt, Ui.Bold, b.Size.X, HorizontalAlignment.Center); return; }
            Ui.Draw(c, picture, new Vector2(from, top + (left - side) / 2), side, Ui.Txt2);
            Ui.TextMid(c, new Vector2(from + side + gap, top), left, value, size, Ui.Txt, Ui.Bold);
            return;
        }
        bool item = offer.Kind == PickKind.Item;
        MutationDef? m = item ? null : w.Content.Mutation(card.Id);
        string name = item ? w.Content.Item(card.Id).Display : m!.Display;
        // Bottom left its strain's mark, bottom right the tag; a swap that costs you a set is a swap even when it turns another on (the box says both).
        bool swap = m != null && w.ReplacedBy(p, m.Id) != null, set = m != null && w.PickPairings(p, index).Any(x => x.Kind == PairingKind.SetBonus) && LostSet(w, p, m) == null;
        string tag = set ? "★ SET" : m?.UpgradeOf != null ? "UPGRADE" : swap ? "SWAP" : "";
        float tw = tag.Length > 0 ? Ui.Width(tag, TMin, Ui.Bold) + S2 : 0, th = tag.Length > 0 ? Line(TMin) - 2 : 0;
        Rect2 text = b;
        if (large) // 1–2P: the picture has the middle, under the name
        {
            float under = b.Position.Y + (Ui.FitsAt(name, Ui.Scaled(words), b.Size.X, Ui.Bold) ? line : 2 * line * 1.06f) + S1, high = b.End.Y - icon - S1 - under;
            Vector2 mid = new(b.GetCenter().X, under + high / 2);
            if (m?.Slot is string on && BuildModels.Weapon(BuildModels.KitPiece(m.Strain, on), c, high, alone: true) is Texture2D piece)
            {
                float tall = MathF.Min(high, b.Size.X / BuildModels.WeaponAspect);
                var size = new Vector2(tall * BuildModels.WeaponAspect, tall);
                c.DrawTextureRect(piece, new Rect2(mid - size / 2, size), false);
            }
            else if (item || m!.Glyph != null)
            {
                float side = MathF.Min(high, 96);
                Ui.Draw(c, item ? Ui.PictureOf(w.Content.Item(card.Id)) : Ui.PictureOf(m!), mid - new Vector2(side, side) / 2, side, item ? Ui.Txt2 : Ui.StrainColor(m!.Strain));
            }
        }
        else if (m?.Slot is string slot && BuildModels.KitPiece(m.Strain, slot) is var kit && BuildModels.HasWeapon(kit))
        {
            // The piece on the right, over the tag, as large as leaves every word of the name whole.
            float need = name.Split(' ').Max(x => Ui.Width(x, words, Ui.Bold)) + 1, high = b.Size.Y - th, room = MathF.Min(b.Size.X * 0.42f, b.Size.X - need - S1), pw = MathF.Min(room, high * BuildModels.WeaponAspect), ph = pw / BuildModels.WeaponAspect;
            if (pw >= 40 && BuildModels.Weapon(kit, c, ph, alone: true) is Texture2D pic)
            {
                c.DrawTextureRect(pic, new Rect2(b.End.X - (room + pw) / 2, b.Position.Y + (high - ph) / 2, pw, ph), false);
                text = b with { Size = new Vector2(b.Size.X - room - S1, b.Size.Y) };
            }
        }
        else if (item || m is { Kind: MutationKind.Serum, Glyph: not null })
        {
            // An item's or serum's own pictogram, where an implant shows its piece.
            float need = name.Split(' ').Max(x => Ui.Width(x, words, Ui.Bold)) + 1, side = MathF.Min(MathF.Min(b.Size.Y - th, b.Size.X - need - S1), IconMin * 2.4f);
            if (side >= IconMin)
            {
                Ui.Draw(c, item ? Ui.PictureOf(w.Content.Item(card.Id)) : Ui.PictureOf(m!), new Vector2(b.End.X - side, b.Position.Y + (b.Size.Y - th - side) / 2), side, item ? Ui.Txt2 : Ui.StrainColor(m!.Strain));
                text = b with { Size = new Vector2(b.Size.X - side - S1, b.Size.Y) };
            }
        }
        // The name: on one line, else two that end above the mark and stay left of the tag.
        Ui.Block n = Ui.Layout(name, words, text.Size.X, text.Size.Y - MathF.Max(icon, th), Ui.Bold, 1);
        float beside = MathF.Min(text.Size.X, b.Size.X - (tw > 0 ? tw + S1 : 0));
        if (!n.Fits) n = Ui.Layout(name, words, beside, text.Size.Y - icon, Ui.Bold, 2, lineK: 1.06f);
        if (!n.Fits) n = Ui.Layout(BuildSheet.ShortName(name), words, text.Size.X, text.Size.Y - icon, Ui.Bold, 2, lineK: 1.06f);
        Ui.Draw(c, text.Position, n, Ui.Txt, text.Size.X);
        var mark = new Vector2(b.Position.X, b.End.Y - icon);
        if (m != null) Ui.TagMark(c, m.Strain, mark, icon);
        if (tag.Length == 0) return;
        bool good = tag != "SWAP"; // blue adds to what you hold; a swap costs you a piece
        var tr = new Rect2(b.End.X - tw, b.End.Y - th, tw, th);
        Ui.Box(c, tr, good ? Ui.ChainBlue : Ui.ButtonBg, null, 0, RSm);
        Ui.TextMid(c, tr.Position, tr.Size.Y, tag, TMin, good ? Ui.Ink : Ui.Txt, Ui.Bold, tr.Size.X, HorizontalAlignment.Center);
    }

    // ================================================================== the box

    /// <summary>The set bonus you'd lose with the implant this one replaces, or null.</summary>
    private static (StrainDef Strain, SetBonusDef Set)? LostSet(World w, int p, MutationDef m)
    {
        if (w.ReplacedBy(p, m.Id) is not string old || w.Content.Mutation(old).Strain is not string from || from == m.Strain || w.Content.StrainForTag(from) is not StrainDef st) return null;
        return st.Sets.FirstOrDefault(x => x.Count == w.StrainCount(p, from)) is SetBonusDef set ? (st, set) : null;
    }

    /// <summary>"Helps Sledge, Flare Pistol · hurts Security SMG · Shock: Bone Saw" (the ones that gain an element).</summary>
    private static string WeaponsWords(IEnumerable<string> rows)
    {
        string[] all = [.. rows.Distinct()];
        string Of(char mark, string word) => all.Where(x => x[0] == mark).Select(x => x[2..]).ToArray() is { Length: > 0 } names ? $"{word} {string.Join(", ", names)}" : "";
        IEnumerable<string> gains = all.Select(x => x.Split(" becomes ")).Where(x => x.Length == 2).GroupBy(x => x[1], x => x[0]).Select(g => $"{g.Key}: {string.Join(", ", g)}");
        return Cap(string.Join(" · ", gains.Prepend(Of('⬇', "hurts")).Prepend(Of('⬆', "helps")).Where(x => x.Length > 0)));
    }

    private static string ChangeWords(World w, int p, int index)
    {
        var (added, removed) = w.OfferModifiers(p, index);
        return Changes(w.PreviewStats(p, added, removed));
    }

    private void StatPickBox(CanvasItem c, World w, int p, ShopPage box, PickOffer offer, Item cur, bool kb)
    {
        string id = offer.Cards[cur.Index].Id;
        string none = w.PickPairings(p, cur.Index).Where(x => x.Kind == PairingKind.FitsNone).Select(Ui.PairWords).FirstOrDefault() ?? "";
        SayBox(c, p, box, ChangeWords(w, p, cur.Index), "", StatWords(w, id), new(["Take"]), "", kb, TipKey(w, p, cur), [new([none.Length > 0 ? Cap(none) : ""], Ui.Txt2)]);
    }

    private void ItemPickBox(CanvasItem c, World w, int p, ShopPage box, PickOffer offer, Item cur, bool kb)
    {
        ItemDef item = w.Content.Item(offer.Cards[cur.Index].Id);
        int have = w.Items(p).Count(x => x == item.Id);
        SayBox(c, p, box, item.Display, have > 0 ? $"you have {have}" : "free", OnlyStats(item) ? ChangeWords(w, p, cur.Index) : item.Description, new(["Take"]), "", kb, TipKey(w, p, cur), brief: item.Short);
    }

    private void MutationPickBox(CanvasItem c, World w, int p, ShopPage box, PickOffer offer, Item cur, bool kb, bool roomy)
    {
        MutationDef m = w.Content.Mutation(offer.Cards[cur.Index].Id);
        string? old = w.ReplacedBy(p, m.Id);
        MutationDef? gone = old != null ? w.Content.Mutation(old) : null;
        StrainDef? st = w.Content.StrainForTag(m.Strain);
        int now = w.StrainCount(p, m.Strain), next = now + (gone?.Strain == m.Strain ? 0 : 1);
        string right = st == null ? "" : next == now ? $"{st.Display} {now}" : $"{st.Display} {now} → {next}";
        var also = new List<Say>();
        // A set bonus this turns off or on comes first, then what it does with your weapons.
        SetBonusDef[] sets = [.. (st?.Sets ?? []).OrderBy(x => x.Count)];
        string off = LostSet(w, p, m) is var (lost, bonus) ? $"⬇ {lost.Display} {bonus.Count}-set off" : "";
        SetBonusDef? starts = sets.LastOrDefault(x => now < x.Count && next >= x.Count);
        string on = starts != null ? $"★ {st!.Display} {starts.Count}-set on" : "";
        if (off.Length > 0 && on.Length > 0) also.Add(new([$"{off} · {on}"], Keep: true));
        else if (off.Length > 0) also.Add(new([off], Keep: true));
        else if (starts != null) also.Add(new([$"★ {starts.Count}-set · {starts.Description}", on], Ui.ChainBlue, Keep: true));
        List<string> weapons = AffectedWeapons(w, p, m.Modifiers, m.Fill?.Element, m.Fill?.Filter);
        string[] build = weapons.Count > 0 ? [WeaponsWords(weapons)] : [.. BuildWords(w, p, cur.Index).Distinct().Select(Cap)];
        if (roomy && OnlyStats(m) == false && ChangeWords(w, p, cur.Index) is { Length: > 0 } changes) also.Add(new([changes]));
        if (build.Length > 0) also.Add(new([string.Join(" · ", build), build[0]]));
        if (roomy) // there's room for what every set of the strain gives
            foreach (SetBonusDef set in sets.Where(x => x != starts))
                also.Add(new([$"★ {set.Count}-set{SetState(set.Count, now, next)}: {set.Description}"], next >= set.Count ? Ui.Txt : Ui.Txt2));
        Act act = m.UpgradeOf is string mk1 ? new([$"Upgrade your {w.Content.Mutation(mk1).Display}", "Upgrade"], Blue: true)
            : gone != null ? new([$"Replace {gone.Display}", "Replace"])
            : new(m.Slot is string slot ? [$"Equip on {Ui.SlotWord(slot).ToLowerInvariant()}", "Equip"] : ["Take"]);
        SayBox(c, p, box, m.Display, right, OnlyStats(m) && gone == null ? ChangeWords(w, p, cur.Index) : m.Description, act, "", kb, TipKey(w, p, cur), also, mark: m.Strain);
    }

    /// <summary>The fit probe: every panel's quarter picks with the focus on this row and column (the cards, then reroll).</summary>
    internal void ProbePicks(int row, int col)
    {
        ProbeState(0, false);
        foreach (Panel s in _p) s.Focus[0] = (row, col);
    }
}
