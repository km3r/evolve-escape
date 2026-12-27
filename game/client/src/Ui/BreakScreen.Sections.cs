using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// The break's section bodies (mockups.md S.4): PICKS, SHOP and the READY checklist. One question per screen and
/// each fact once; what a card leaves out is in its Details (Y) or the Breakdown (View). BUILD is in BreakScreen.Build.cs, TRADE in BreakScreen.Trade.cs.
/// </summary>
public sealed partial class BreakScreen
{
    // ================================================================== the focus grid

    private List<Item> Items(World w, int p, int section, Lay l)
    {
        var items = new List<Item>();
        Rect2 sec = l.Section;
        switch (section)
        {
            case 0:
                if (w.CurrentOffer(p) is not PickOffer offer) break;
                Rect2[] picks = Cells(sec, offer.Cards.Count, PickCardH(w, p, l));
                for (int i = 0; i < picks.Length; i++) items.Add(new Item(Kind.PickCard, i, 0, i, picks[i]));
                // Before W1 there's no money, so no reroll to offer (S.4 PREP).
                if (!w.IsPrepBreak || w.Currency(p) >= w.RerollCost(p, offer.Kind)) items.Add(new Item(Kind.PickReroll, 0, 1, 0, Button(l, sec.Position.X, RerollText(l, w.RerollCost(p, offer.Kind)))));
                break;
            case 1:
                ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
                Rect2[] cards = ShopCells(l, offers.Length);
                for (int i = 0; i < offers.Length; i++)
                    if (offers[i] != null) items.Add(new Item(Kind.ShopCard, i, 0, i, cards[i]));
                Rect2 reroll = Button(l, sec.Position.X, RerollText(l, w.ShopRerollCost(p)));
                items.Add(new Item(Kind.ShopReroll, 0, 1, 0, reroll));
                if (w.ChargeOfferNow.Offered) // the team revive charge, right of Reroll (M5 Issue 3)
                    items.Add(new Item(Kind.ChargeBuy, 0, 1, 1, Button(l, reroll.End.X + S2, ChargeText(w, p, l).Text)));
                if (l.N == 2) // the strip's weapons sell from here too, as before
                    foreach (Item it in StripCells(l, w.SlotsShown(p)).Take(w.WeaponCount(p)).Select((r, i) => new Item(Kind.Tile, i, 2, i, r))) items.Add(it);
                break;
            case 2: BuildItems(items, w, p, l); break;
            case ReadySection:
            {
                items.Add(new Item(Kind.Ready, 0, 0, 0, l.Ready));
                float y = sec.Position.Y + (l.Large ? 60 : 0), rh = CheckH(l);
                List<Check> checks = Checks(w, p);
                for (int i = 0; i < checks.Count; i++) items.Add(new Item(Kind.Check, i, i + 1, 0, new Rect2(sec.Position.X, y + i * (rh + (l.Large ? S2 : S1)), sec.Size.X, rh)));
                break;
            }
            case TradeSection: TradeItems(items, w, p, l); break;
        }
        return items;
    }

    /// <summary>A button in the row under the cards, as wide as its words.</summary>
    private static Rect2 Button(Lay l, float x, string label) => new(x, l.BtnY, MathF.Min(Ui.Width(label, TLabel, Ui.Bold) + 2 * S3 + 1, l.Section.End.X - x), l.BtnH);

    /// <summary>"↻ Reroll ◎4" (the glyph and the price at 3–4P). The next price shows after you reroll.</summary>
    private static string RerollText(Lay l, int cost) => l.Small ? $"↻ ◎{cost}" : $"↻ Reroll ◎{cost}";

    /// <summary>PREP at 3–4P has no button row, so its cards take the height; when a card can't hold its words, two lines under the cards do.</summary>
    private static float PickCardH(World w, int p, Lay l) =>
        !(w.IsPrepBreak && l.Small) ? l.CardH : MathF.Min(260, l.Section.Size.Y) - (PrepLines(w, p, l) ? Line(TMin) * 2 + S2 : 0);

    /// <summary>Whether a starting card says more than fits on it, so the focused one's words go under the cards.</summary>
    private static bool PrepLines(World w, int p, Lay l)
    {
        if (w.CurrentOffer(p) is not { Kind: PickKind.Mutation } offer) return false;
        float cw = Cells(l.Section, offer.Cards.Count, 1)[0].Size.X - 2 * S3;
        return offer.Cards.Any(k => !Ui.Layout(w.Content.Mutation(k.Id).Description, TMin, cw, Line(TMin) * 3 + 1, null, 3).Fits);
    }

    private static Rect2[] ShopCells(Lay l, int offers) => Cells(l.Section, offers, l.CardH, offers > 4 && l.Small ? S2 : 12);

    private static bool On(Item? cur, Item it) => cur is Item f && f.Kind == it.Kind && f.Index == it.Index;

    // ================================================================== shared pieces

    /// <summary>1–2P: the lines under the buttons, what it does (wrapped to two lines) then what changes. Returns their bottom.</summary>
    private static float FocusLines(CanvasItem c, Lay l, float y, string does, string change)
    {
        Rect2 s = l.Section;
        float end = s.End.Y;
        if (does.Length > 0)
        {
            Ui.Block b = SentenceBlock(does, TBody, s.Size.X, MathF.Min(Line(TBody) * 3 + 2, end - y - (change.Length > 0 ? Line(TBody) + S1 : 0)));
            y += Ui.Draw(c, new Vector2(s.Position.X, y), b, Ui.Txt, s.Size.X) + S1;
        }
        if (change.Length > 0) { Ui.Text(c, new Vector2(s.Position.X, y), change, TBody, Ui.Txt, Ui.Bold, s.Size.X); y += Line(TBody); }
        return y;
    }

    /// <summary>3–4P: the one focus line, in the button row after <paramref name="x"/>: the first form that fits.</summary>
    private static void FocusLine(CanvasItem c, Lay l, float x, params string[] forms)
    {
        float room = l.Section.End.X - x - S2;
        string line = forms.FirstOrDefault(f => f.Length > 0 && Ui.Fits(f, TMin, room, Ui.Bold)) ?? "";
        if (line.Length > 0) Ui.TextMid(c, new Vector2(x + S2, l.BtnY), l.BtnH, line, TMin, Ui.Txt, Ui.Bold, room);
    }

    private static string[] Sentences(string s) => [.. s.Split(". ", StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimEnd('.').Trim()).Where(x => x.Length > 0)];

    /// <summary>The whole text, or as many of its first sentences as fit (Details has it all); never cut inside one.</summary>
    private static Ui.Block SentenceBlock(string text, int size, float width, float h)
    {
        Ui.Block b = Ui.Layout(text, size, width, h);
        string[] parts = Sentences(text);
        for (int k = parts.Length - 1; k >= 1 && !b.Fits; k--) b = Ui.Layout(string.Join(". ", parts.Take(k)) + ".", size, width, h);
        return b;
    }

    /// <summary>The forms of a description for one line: all of it, then fewer sentences, then where to read it.</summary>
    private string[] LineForms(int p, string text)
    {
        string[] parts = Sentences(text);
        return [text, .. Enumerable.Range(1, Math.Max(0, parts.Length - 1)).Reverse().Select(k => string.Join(". ", parts.Take(k)) + "."), $"{(Ui.IsKeyboard(DeviceOf(p)) ? "Tab" : "Ⓨ")} says what it does"];
    }

    /// <summary>What a card does, its trade-off on its own "▼" line (the kit draws it apart): "+20% damage" / "▼ −10 max HP".</summary>
    private static string WithTradeOff(string text)
    {
        string[] parts = Sentences(text);
        bool Loss(string s) => s.StartsWith('-') || s.Contains(" deal -", StringComparison.Ordinal);
        string[] losses = [.. parts.Where(Loss)], rest = [.. parts.Where(s => !Loss(s))];
        if (losses.Length == 0 || rest.Length == 0) return text;
        return string.Join(". ", rest) + (rest.Length > 1 ? "." : "") + "\n▼ " + string.Join(" · ", losses).Replace('-', '−');
    }

    /// <summary>1 when a form of the name fits one line in <paramref name="cardW"/>, else 2 (a quadrant's cards).</summary>
    private static int NameLines(Lay l, float cardW, params string?[] forms) =>
        !l.Small || !forms.Any(f => f != null && Ui.Layout(f, TLabel, cardW - 2 * S3, Line(TLabel) + 1, Ui.Bold, 1).Fits) ? 2 : 1;

    /// <summary>"Armor 0 → 2 ▲", losses first, as many as fit on the line. Returns whether any changed.</summary>
    private static bool Deltas(CanvasItem c, Rect2 r, IReadOnlyList<StatChange> changes)
    {
        float x = r.Position.X;
        bool any = false;
        foreach (StatChange ch in Ordered(changes))
        {
            string before = BreakSections.FormatBonus(ch.Stat, ch.Before), after = BreakSections.FormatBonus(ch.Stat, ch.After);
            int sign = ch.After > ch.Before ? 1 : -1;
            float width = Ui.Width($"{ch.Stat.Display} {before} → {after} ▲", TMin, sign < 0 ? Ui.Bold : null);
            if (any && x + width > r.End.X) break;
            StatDelta(c, new Rect2(x, r.Position.Y, MathF.Max(8, r.End.X - x), r.Size.Y), DeltaVariant.Inline, ch.Stat.Display, before, after, "", sign);
            x += width + S5;
            any = true;
        }
        return any;
    }

    // ================================================================== PICKS

    private void DrawPicks(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur, bool dim)
    {
        if (w.CurrentOffer(p) is not PickOffer offer)
        {
            string next = $"next at Lv {w.Level(p) + 1}";
            if (w.IsPrepBreak) EmptyState(c, new Rect2(l.Section.Position, new Vector2(l.Section.Size.X, l.CardH)), "Starting picks done");
            else EmptyState(c, new Rect2(l.Section.Position, new Vector2(l.Section.Size.X, l.CardH)), $"No picks waiting · {next}", "No picks waiting");
            return;
        }
        bool shown = true;
        float x = l.Section.Position.X;
        foreach (Item it in items)
        {
            if (it.Kind == Kind.PickCard)
            {
                bool all = PickCard(c, w, p, l, offer, it, On(cur, it), dim);
                if (On(cur, it)) shown = all;
                continue;
            }
            int cost = w.RerollCost(p, offer.Kind);
            ListRow(c, it.Rect, RerollText(l, cost), focus: On(cur, it), disabled: w.Currency(p) < cost);
            x = it.Rect.End.X;
        }
        if (dim || cur is not { Kind: Kind.PickCard } ci) return;
        PickCard card = offer.Cards[ci.Index];
        if (w.IsPrepBreak && l.Small)
        {
            if (offer.Kind != PickKind.Mutation) return;
            MutationDef start = w.Content.Mutation(card.Id);
            float y = ci.Rect.End.Y + S1;
            if (!shown) y += Ui.Draw(c, new Vector2(l.Section.Position.X, y), SentenceBlock(start.Description, TMin, l.Section.Size.X, l.Section.End.Y - y), Ui.Txt, l.Section.Size.X);
            // Then its strain, where a line is left.
            if (StrainLines(w, p, start).FirstOrDefault() is not { Tag: string tag } say || y + Line(TMin) > l.Section.End.Y + 0.5f || !Ui.Fits(say.Text, TMin, l.Section.Size.X - Indent(say), Ui.Bold)) return;
            Ui.TagMark(c, tag, new Vector2(l.Section.Position.X, y + (Line(TMin) - IconMin) / 2), IconMin);
            Ui.Text(c, new Vector2(l.Section.Position.X + Indent(say), y), say.Text, TMin, Ui.Txt, Ui.Bold, l.Section.Size.X - Indent(say));
            return;
        }
        var (added, removed) = w.OfferModifiers(p, ci.Index);
        IReadOnlyList<StatChange> changes = w.PreviewStats(p, added, removed);
        if (offer.Kind == PickKind.Stat)
        {
            // What the stat does, then now → after (3–4P: the change only).
            if (l.Small) Deltas(c, new Rect2(x + S2, l.BtnY + (l.BtnH - Line(TMin)) / 2, l.Section.End.X - x - S2, Line(TMin)), changes);
            else Deltas(c, new Rect2(l.Section.Position.X, FocusLines(c, l, l.FocusY, StatWords(w, card.Id), ""), l.Section.Size.X, Line(TMin)), changes);
            return;
        }
        // A mutation or bonus item: only what its card had no room for, and what taking it replaces.
        string does = offer.Kind == PickKind.Item ? w.Content.Item(card.Id).Description : w.Content.Mutation(card.Id).Description;
        string replaces = w.ReplacedBy(p, card.Id) is string old ? $"Replaces {w.Content.Mutation(old).Display}"
            : offer.Kind == PickKind.Mutation && w.Content.Mutation(card.Id).UpgradeOf is string mk1 ? $"Upgrades your {w.Content.Mutation(mk1).Display}: nothing is lost" : "";
        if (l.Small) FocusLine(c, l, x, shown ? [replaces] : LineForms(p, does));
        else if (offer.Kind == PickKind.Item) FocusLines(c, l, l.FocusY, shown ? "" : does, replaces);
        else
        {
            // 1–2P: the mutation in focus, under the cards: what its card had no room for, what it replaces, then its strain and sets.
            PickInfo q = PickInfoFor(w, p, l, ci.Index, shown);
            if (q.Rows.Count == 0) return;
            Ui.Box(c, q.Box, Ui.Tile, null, 0, RSm);
            foreach ((Line ln, Ui.Block b, float ry) in q.Rows)
            {
                float rx = q.Box.Position.X + S3, iy = ry + (Line(q.Size) - IconMin) / 2;
                if (ln.Tag != null) Ui.TagMark(c, ln.Tag, new Vector2(rx, iy), IconMin);
                else if (ln.Icon != G.None) Ui.Draw(c, ln.Icon, new Vector2(rx, iy), IconMin, ln.IconColor ?? ln.Color);
                Ui.Draw(c, new Vector2(rx + Indent(ln), ry), b, ln.Color, q.Box.Size.X - 2 * S3 - Indent(ln));
            }
        }
    }

    private static float Indent(Line ln) => ln.Tag != null || ln.Icon != G.None ? IconMin + S2 : 0;

    /// <summary>The box under the picks (1–2P): its rows and their text size.</summary>
    private readonly record struct PickInfo(Rect2 Box, int Size, List<(Line L, Ui.Block Text, float Y)> Rows);

    /// <summary>
    /// The box for one mutation card. It leaves the help line its row while everything fits above it; short of room the text
    /// steps down, then it takes that row too. A line that still has no room is left to "About this".
    /// </summary>
    private static PickInfo PickInfoFor(World w, int p, Lay l, int index, bool shown)
    {
        string id = w.CurrentOffer(p)!.Cards[index].Id;
        MutationDef m = w.Content.Mutation(id);
        var lines = new List<Line>();
        if (!shown) lines.Add(new(m.Description, Ui.Txt));
        if (w.ReplacedBy(p, id) is string old) lines.Add(new($"Replaces {w.Content.Mutation(old).Display}", Ui.Txt, Icon: G.Ban, Bold: true));
        else if (m.UpgradeOf is string mk1) lines.Add(new($"Upgrades your {w.Content.Mutation(mk1).Display}: nothing is lost", Ui.Txt, Bold: true));
        lines.AddRange(StrainLines(w, p, m));
        if (l.Large) // 1P has the room for the rest of "About this": your stats, and what it does with your build
        {
            var (added, removed) = w.OfferModifiers(p, index);
            string stats = string.Join(" · ", Ordered(w.PreviewStats(p, added, removed)).Select(Delta)), build = string.Join(" · ", BuildWords(w, p, index).Distinct().Select(Cap));
            if (stats.Length > 0) lines.Add(new(stats, Ui.Txt));
            if (build.Length > 0) lines.Add(new("With your build: " + build, Ui.Txt));
        }
        float top = w.IsPrepBreak ? l.BtnY : l.FocusY - S2, end = l.Section.End.Y, tip = Line(TMin) + S2, width = l.Section.Size.X - 2 * S3; // the prep break has no button row
        PickInfo best = default;
        foreach ((int size, float bottom) in new[] { (TBody, end - tip), (TMin, end - tip), (TMin, end) })
        {
            var rows = new List<(Line, Ui.Block, float)>();
            float y = top + S2;
            foreach (Line ln in lines)
            {
                Ui.Block b = Ui.Layout(ln.Text, size, width - Indent(ln), bottom - S2 - y, ln.Bold ? Ui.Bold : null);
                if (!b.Fits) break;
                rows.Add((ln, b, y));
                y += b.Height + S1;
            }
            best = new(new Rect2(l.Section.Position.X, top, l.Section.Size.X, y - S1 + S2 - top), size, rows);
            if (rows.Count == lines.Count) break;
        }
        return best;
    }

    /// <summary>What a mutation on offer does with what you hold: pairings (its strain and sets have their own lines), then the weapons it changes.</summary>
    private static IEnumerable<string> BuildWords(World w, int p, int index)
    {
        MutationDef m = w.Content.Mutation(w.CurrentOffer(p)!.Cards[index].Id);
        return [.. Ui.Ranked(w.PickPairings(p, index)).Where(x => x.Kind is not PairingKind.Strain and not PairingKind.SetBonus).Select(Ui.PairWords), .. AffectedWeapons(w, p, m.Modifiers, m.Fill?.Element, m.Fill?.Filter)];
    }

    /// <summary>A mutation's strain: how many you have before and after picking it, then what each set gives.</summary>
    private static IEnumerable<Line> StrainLines(World w, int p, MutationDef m)
    {
        if (w.Content.StrainForTag(m.Strain) is not StrainDef st) yield break;
        int now = w.StrainCount(p, m.Strain), next = now + 1 - (w.ReplacedBy(p, m.Id) is string old && w.Content.Mutation(old).Strain == m.Strain ? 1 : 0);
        yield return new($"{st.Display} strain: you have {now}, {next} after this pick", Ui.Txt, Bold: true, Tag: st.Tag);
        foreach (SetBonusDef set in st.Sets.OrderBy(x => x.Count))
            yield return new($"{set.Count}-set, {SetState(set.Count, now, next)}: {set.Description}", next >= set.Count ? Ui.Txt : Ui.Txt2, Icon: G.Star, IconColor: next >= set.Count ? Ui.StrainColor(st.Tag) : Ui.Off);
    }

    /// <summary>What a stat does, where its name doesn't say it. TBD: only Armor and Luck have words; the other stats have none in the data yet.</summary>
    private static string StatWords(World w, string id)
    {
        if (id == w.Content.Stats.ByRole(StatRole.Armor)?.Id) return $"Armor cuts damage by armor ÷ (armor + {w.Content.Stats.DamageRules.ArmorConstant:0}).";
        if (id == w.Content.Stats.ByRole(StatRole.Luck)?.Id) return "Better level-up cards, higher weapon tiers and rarer items in your shop, and more heal drops from your kills.";
        return "";
    }

    /// <summary>One offer card; returns whether it shows all of what it does.</summary>
    private static bool PickCard(CanvasItem c, World w, int p, Lay l, PickOffer offer, Item it, bool focus, bool dim)
    {
        PickCard card = offer.Cards[it.Index];
        Rect2 r = it.Rect;
        CardState st = dim ? CardState.Dimmed : focus ? CardState.Focus : CardState.None;
        if (offer.Kind == PickKind.Stat)
        {
            string name = w.Content.Stats.Contains(card.Id) ? w.Content.Stats.Get(card.Id).Display : card.Id;
            return Card(c, r, CardKind.Stat, st, name, 0, nameLines: NameLines(l, r.Size.X, name), value: BreakSections.Describe(w.Content, card).Split(' ')[0]);
        }
        if (offer.Kind == PickKind.Item)
        {
            ItemDef item = w.Content.Item(card.Id);
            return Card(c, r, CardKind.Item, st, item.Display, 0, nameLines: NameLines(l, r.Size.X, item.Display), shortName: l.Small ? BuildSheet.ShortName(item.Display) : null, value: "", detail: WithTradeOff(item.Description), detailShort: item.Short, detailLines: l.Small ? 5 : 3);
        }
        MutationDef m = w.Content.Mutation(card.Id);
        bool implant = m.Kind == MutationKind.Implant;
        string ribbon = w.PickPairings(p, it.Index).Where(x => x.Kind == PairingKind.SetBonus).Select(x => $"★ {x.Name} {x.Count}: set ON").LastOrDefault() ?? (m.UpgradeOf != null ? "▲ Upgrade" : "");
        return Card(c, r, implant ? CardKind.Implant : CardKind.Serum, st, m.Display, 0, ribbon, nameLines: NameLines(l, r.Size.X, m.Display), value: implant ? Ui.SlotWord(m.Slot) : "", detail: WithTradeOff(m.Description), detailLines: l.Large ? 3 : l.Small ? 5 : 7,
            strain: w.Content.StrainForTag(m.Strain) is StrainDef sd ? (sd.Tag, sd.Display) : null);
    }

    // ================================================================== SHOP

    private void DrawShop(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur, bool dim)
    {
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
        Rect2[] cells = ShopCells(l, offers.Length);
        bool shown = true;
        for (int i = 0; i < offers.Length; i++)
        {
            if (offers[i] is not ShopOffer o)
            {
                Dashed(c, cells[i], Ui.LineIdle);
                Ui.TextMid(c, cells[i].Position, cells[i].Size.Y, "SOLD", TMin, Ui.Txt2, Ui.Bold, cells[i].Size.X, HorizontalAlignment.Center);
                continue;
            }
            bool focus = cur is { Kind: Kind.ShopCard } f && f.Index == i, all = ShopCard(c, w, p, l, o, i, cells[i], focus, dim);
            if (focus) shown = all;
        }
        float x = l.Section.Position.X;
        foreach (Item it in items)
        {
            if (it.Kind == Kind.ShopReroll) ListRow(c, it.Rect, RerollText(l, w.ShopRerollCost(p)), focus: On(cur, it), disabled: w.WhyCannotRerollShop(p) != null);
            else if (it.Kind == Kind.ChargeBuy)
            {
                (string text, bool off) = ChargeText(w, p, l);
                ListRow(c, it.Rect, text, focus: On(cur, it), disabled: off);
            }
            else continue;
            x = MathF.Max(x, it.Rect.End.X);
        }
        if (dim) return;
        if (cur is { Kind: Kind.ShopReroll } && w.WhyCannotRerollShop(p) is string why)
        {
            if (l.Small) FocusLine(c, l, x, Cap(why));
            else FocusLines(c, l, l.FocusY, "", Cap(why));
            return;
        }
        if (cur is not { Kind: Kind.ShopCard } ci || offers[ci.Index] is not ShopOffer fo) return;
        if (fo.Kind == ShopOfferKind.Item)
        {
            ItemDef item = w.Content.Item(fo.Id);
            IReadOnlyList<StatChange> changes = w.PreviewStats(p, item.Modifiers);
            if (l.Small) FocusLine(c, l, x, [item.Description, .. item.Short is { Length: > 0 } few ? new[] { few } : [], .. LineForms(p, item.Description)[1..]]);
            else Deltas(c, new Rect2(l.Section.Position.X, FocusLines(c, l, l.FocusY, shown ? "" : item.Description, ""), l.Section.Size.X, Line(TMin)), changes);
            return;
        }
        string[] change = WeaponChange(w, p, fo, ci.Index);
        if (l.Small) FocusLine(c, l, x, change);
        else FocusLines(c, l, l.FocusY, WeaponWords(w, w.Content.Weapon(fo.Id)), Ui.First(l.Section.Size.X, TBody, Ui.Bold, change));
    }

    /// <summary>What a weapon does; one with no text of its own: how it reaches, how it's delivered, how fast.</summary>
    private static string WeaponWords(World w, WeaponDef wd)
    {
        if (wd.Description.Length > 0) return wd.Description;
        string reach = Ui.Reach(w.Content, wd.Tags).ToLowerInvariant();
        return FormattableString.Invariant($"{Cap(reach)} {Delivery(wd)} · {wd.Stats.AttacksPerSecond:0.##} attacks per second · reaches {wd.Stats.Range:0.#} m");
    }

    /// <summary>What buying the weapon changes: "≈ 22 → 33 DPS (est.)" when it goes into one you hold, else beside your best of its kind. Longest first.</summary>
    private static string[] WeaponChange(World w, int p, ShopOffer o, int index)
    {
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        if (pv.CannotHold is string no) return [Cap(no)];
        if (pv.TwinIndex >= 0 && Combines(w, p, o, pv)) return [$"≈ {pv.Dps:0} → {w.PreviewWeapon(p, o.Id, o.Tier + 1).Dps:0} DPS (est.)"];
        if (w.ShopFusePartner(p, index) is int held && held >= 0)
        {
            WeaponSlot h = w.WeaponAt(p, held);
            WeaponDef hd = w.Content.WeaponList[h.Weapon];
            if (w.RecipeFor(o.Id, hd.Id) is RecipeDef rec)
                return [$"≈ {w.PreviewWeapon(p, hd.Id, h.Tier, held).Dps:0} → {w.PreviewWeapon(p, rec.Result, w.FusedLevel(o.Tier, h.Tier)).Dps:0} DPS (est.)"];
        }
        if (w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id)) is int fe && fe >= 0)
        {
            WeaponSlot e = w.WeaponAt(p, fe);
            return [FeedWords(w, e, o.Tier)];
        }
        string mine = $"≈ {pv.Dps:0} DPS (est.)";
        return pv.BestSameMode.Length > 0 ? [$"≈ {pv.Dps:0} DPS · your {pv.BestSameMode} ≈ {pv.BestSameModeDps:0} (est.)", mine] : [mine];
    }

    /// <summary>"Minigun E1 → E2", or how far feeding gets it: "Minigun E1 · 2 of 3 to E2".</summary>
    private static string FeedWords(World w, WeaponSlot evolved, int copyTier)
    {
        string name = w.Content.WeaponList[evolved.Weapon].ShortDisplay;
        int points = evolved.EvolvedPoints + w.FeedPoints(copyTier), after = w.EvolvedLevelFor(points);
        return after > evolved.Tier ? $"{name} E{evolved.Tier} → E{after}" : $"{name} E{evolved.Tier} · {points} of {w.NextLevelPoints(evolved.Tier + 1)} to E{evolved.Tier + 1}";
    }

    /// <summary>Whether the offer's twin can still go up a tier.</summary>
    private static bool Combines(World w, int p, ShopOffer o, WeaponPreview pv) => pv.TwinIndex >= 0 && w.PreviewCombine(p, pv.TwinIndex) is var cp && cp.ToTier > cp.FromTier;

    private bool ShopCard(CanvasItem c, World w, int p, Lay l, ShopOffer o, int index, Rect2 r, bool focus, bool dim)
    {
        int money = w.Currency(p);
        CardState st = dim ? CardState.Dimmed : focus ? CardState.Focus : CardState.None;
        if (o.Locked) st |= CardState.Locked;
        if (o.Price > money) st |= CardState.CantAfford;
        if (o.Kind == ShopOfferKind.Item)
        {
            ItemDef item = w.Content.Item(o.Id);
            return Card(c, r, CardKind.Item, st, item.Display, o.Price, nameLines: NameLines(l, r.Size.X, item.Display), shortName: l.Small ? BuildSheet.ShortName(item.Display) : null, detail: WithTradeOff(item.Description), detailShort: item.Short, need: o.Price - money, detailLines: l.Small ? 5 : 3);
        }
        WeaponDef wd = w.Content.Weapon(o.Id);
        string full = $"{wd.Display} T{o.Tier}", few = $"{wd.ShortDisplay} T{o.Tier}";
        string? elem = l.Small ? null : wd.Tags.FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal));
        CardKind kind = wd.Tags.Contains(EngineTags.ModeHybrid) ? CardKind.Hybrid : wd.Tags.Contains(EngineTags.ModeAimed) ? CardKind.Aimed : CardKind.Auto;
        return Card(c, r, kind, st, wd.Display, o.Price, ShopRibbon(w, p, o, index, l.Small || r.Size.X < 240), nameLines: NameLines(l, r.Size.X, full, few), shortName: wd.ShortDisplay, element: elem, need: o.Price - money, tier: o.Tier);
    }

    /// <summary>
    /// The one ribbon, in words: what stops you, or what the card completes; first match wins (S.3). A price you can't pay is
    /// the card's own chip. FULL only when nothing you hold could take it (combine, feed or fuse).
    /// </summary>
    private static string ShopRibbon(World w, int p, ShopOffer o, int index, bool small)
    {
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        if (pv.CannotHold != null) return "can't hold it";
        if (!w.CanPlaceWeapon(p, o.Id, o.Tier)) return small ? "FULL" : "FULL · sell one first";
        if (Combines(w, p, o, pv)) return small ? $"→ T{o.Tier + 1}" : $"→ combines to T{o.Tier + 1}";
        int partner = w.ShopFusePartner(p, index);
        if (partner < 0) partner = pv.Partners.Where(x => x.OwnedIndex >= 0 && !IsEvolved(w, w.WeaponAt(p, x.OwnedIndex).Weapon)).Select(x => x.OwnedIndex).DefaultIfEmpty(-1).First();
        if (partner >= 0) return Held("⛓ fuses with ", "⛓ ", partner);
        if (w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id)) is int fe && fe >= 0) return Held("▲ feeds ", "▲ ", fe);
        return "";
        string Held(string words, string mark, int i)
        {
            string name = w.Content.WeaponList[w.WeaponAt(p, i).Weapon].ShortDisplay;
            return small ? mark + name.Split(' ')[0] : words + name;
        }
    }

    /// <summary>Owned weapons a focused offer combines with, fuses with or feeds (outlined in the strip).</summary>
    private static HashSet<int> OutlineFor(World w, int p, Item? cur)
    {
        var set = new HashSet<int>();
        if (cur is not { Kind: Kind.ShopCard } c || w.ShopOffers(p)[c.Index] is not ShopOffer { Kind: ShopOfferKind.Weapon } o) return set;
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        if (Combines(w, p, o, pv)) set.Add(pv.TwinIndex);
        foreach (FusionPartner fp in pv.Partners) if (fp.OwnedIndex >= 0) set.Add(fp.OwnedIndex);
        if (w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id)) is int fe && fe >= 0) set.Add(fe);
        return set;
    }

    // ================================================================== READY

    /// <summary>A checklist row: what you might have forgotten and the section that fixes it (−1 = the vote).</summary>
    private readonly record struct Check(string Text, string To, int Section);

    private const int VoteCheck = -1;

    private static float CheckH(Lay l) => l.Large ? MathF.Max(44, Line(TLabel) + 12) : MathF.Max(36, Line(TLabel) + 6);

    /// <summary>The warnings: money that would buy a card on offer, picks waiting, requests waiting on you, and a vote not cast (or yours, to change).</summary>
    private static List<Check> Checks(World w, int p)
    {
        var list = new List<Check>();
        int money = w.Currency(p), picks = w.CurrentOffer(p) != null ? Math.Max(1, w.PendingPicks(p).Count) : w.PendingPicks(p).Count;
        if (SectionEnabled(w, p, 1))
            foreach (ShopOffer? o in w.ShopOffers(p))
                if (o is ShopOffer x && x.Price <= money) { list.Add(new Check($"◎ {Money(money)} unspent", "SHOP", 1)); break; }
        if (picks > 0) list.Add(new Check(picks == 1 ? "1 pick waiting (carries over)" : $"{picks} picks waiting (carry over)", "PICKS", 0));
        if (w.ExchangeOpen && Incoming(w, p) is int inbox && inbox > 0) list.Add(new Check(inbox == 1 ? "1 request waiting on you" : $"{inbox} requests waiting on you", "TRADE", TradeSection));
        if (w.VoteSlot >= 0)
        {
            bool solo = w.Setup.PlayerCount == 1;
            if (w.VoteOf(p) is int v && v >= 0)
            {
                WaveTypeDef t = w.Content.Wave(w.BranchAt(w.VoteSlot, v).Wave).Type;
                list.Add(new Check($"Your vote: {t.Icon} {t.Display.ToUpperInvariant()}", solo ? "CHANGE" : "CLEAR", VoteCheck));
            }
            else list.Add(solo ? new Check($"No vote · plays {DefaultName(w)}", "VOTE", VoteCheck) : new Check("No vote yet · you'll get a last call", "", VoteCheck));
        }
        return list;
    }

    /// <summary>The checklist under the header's READY (C2 (b)): each warning jumps to the tab that fixes it.</summary>
    private static void DrawReady(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur)
    {
        Rect2 s = l.Section;
        float y = s.Position.Y;
        if (l.Large) // at 2P+ the shared strip has it
        {
            Ui.TextMid(c, s.Position, 44, NextLine(w), TTitle, Ui.Txt, Ui.Bold, s.Size.X);
            y += 60;
        }
        List<Check> checks = Checks(w, p);
        foreach (Item it in items)
        {
            if (it.Kind != Kind.Check) continue;
            Check k = checks[it.Index];
            ListRow(c, it.Rect, k.Text, k.To.Length > 0 ? "→ " + k.To : "", On(cur, it));
        }
        if (checks.Count == 0) Ui.Text(c, new Vector2(s.Position.X, y), "Nothing left to do.", TBody, Ui.Txt2, null, s.Size.X);
    }
}
