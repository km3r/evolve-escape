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
/// The break's section bodies (mockups.md S.4): PICKS, SHOP, BUILD and the READY checklist. One question per screen and
/// each fact once; what a card leaves out is in its Details (Y) or the Breakdown (View). TRADE is in BreakScreen.Trade.cs.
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
            case 2 when l.Small: QuarterItems(items, w, p, l); break;
            case 2:
            {
                BuildTab bt = BuildLayout(w, p, l);
                for (int i = 0; i < w.WeaponCount(p); i++) items.Add(new Item(Kind.Tile, i, 0, i, bt.Tiles[i]));
                Rect2 list = new(sec.Position.X, bt.ListY, sec.Size.X, l.BtnH);
                for (int i = 0; i < bt.Count; i++) // crafts outside the window stay reachable: moving onto one scrolls the window
                    items.Add(new Item(Kind.Craft, i, i + 1, 0, bt.Rows.Where(r => r.Entry == i).Select(r => (Rect2?)r.Rect).FirstOrDefault() ?? list));
                break;
            }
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
            if (shown || offer.Kind != PickKind.Mutation) return;
            Ui.Block b = SentenceBlock(w.Content.Mutation(card.Id).Description, TMin, l.Section.Size.X, l.Section.End.Y - ci.Rect.End.Y - S1);
            Ui.Draw(c, new Vector2(l.Section.Position.X, ci.Rect.End.Y + S1), b, Ui.Txt, l.Section.Size.X);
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
        else FocusLines(c, l, l.FocusY, shown ? "" : does, replaces);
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
        return Card(c, r, implant ? CardKind.Implant : CardKind.Serum, st, m.Display, 0, ribbon, nameLines: NameLines(l, r.Size.X, m.Display), value: implant ? Ui.SlotWord(m.Slot) : "", detail: WithTradeOff(m.Description), detailLines: l.Small ? 5 : 3);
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

    // ================================================================== BUILD

    private enum CraftKind { Combine, Fuse, Blocked, Feed }

    /// <summary>A craft row: ready now, or one step away (<see cref="Blocked"/> says what's missing). <paramref name="Short"/>: shorter forms, longest first.</summary>
    private readonly record struct CraftEntry(CraftKind Kind, int A, int B, string Text, string Value, string? Blocked = null, string[]? Short = null)
    {
        public bool Ready => Kind != CraftKind.Blocked;
    }

    /// <summary>
    /// The craft list: ready now, then one step away. With any craft to show, the best weapon still missing its copy is one
    /// step away too. What a weapon fuses with (the old HINTS rows) is in its Details.
    /// </summary>
    private static List<CraftEntry> Crafts(World w, int p)
    {
        var now = new List<CraftEntry>();
        var blocked = new List<CraftEntry>();
        ContentSet c = w.Content;
        int n = w.WeaponCount(p);
        WeaponDef Def(int i) => c.WeaponList[w.WeaponAt(p, i).Weapon];
        for (int i = 0; i < n; i++)
        {
            int partner = w.CombinePartner(p, i);
            if (partner <= i) continue;
            CombinePreview cp = w.PreviewCombine(p, i);
            string name = Def(i).ShortDisplay;
            if (cp.Blocked == null) now.Add(new CraftEntry(CraftKind.Combine, i, partner, $"Combine 2× {name} T{cp.FromTier} → T{cp.ToTier}", "free", null, [$"{name} T{cp.FromTier} → T{cp.ToTier}"]));
            else blocked.Add(new CraftEntry(CraftKind.Blocked, i, partner, $"{name} T{cp.ToTier} · {cp.Blocked}", "", cp.Blocked, [$"{name} T{cp.ToTier}"]));
        }
        for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
                if (w.PreviewFuse(p, a, b) is FusePreview f)
                {
                    WeaponDef res = c.Weapon(f.ResultId);
                    string pair = $"{Def(a).ShortDisplay} + {Def(b).ShortDisplay}";
                    if (f.Blocked == null)
                        now.Add(new CraftEntry(CraftKind.Fuse, a, b, $"⛓ Fuse {pair} → {res.Display}", $"◎{f.Fee}", null, [$"⛓ {pair} → {res.Display}", $"⛓ {pair} → {res.ShortDisplay}", $"⛓ Fuse → {res.Display}"]));
                    else
                        blocked.Add(new CraftEntry(CraftKind.Blocked, a, b, $"⛓ {pair} → {res.Display} · {f.Blocked}", "", f.Blocked, [$"⛓ {res.Display} · {f.Blocked}", $"⛓ {res.ShortDisplay} · {f.Blocked.Split(':')[0]}", $"⛓ {res.ShortDisplay}"]));
                }
        for (int i = 0; i < n; i++)
            if (w.FeedCopyFor(p, i) is int copy && copy >= 0) // Q-109: a held parent copy can feed its Evolved weapon
                now.Add(new CraftEntry(CraftKind.Feed, i, copy, $"Feed {FeedWords(w, w.WeaponAt(p, i), w.WeaponAt(p, copy).Tier)}", "free", null, [FeedWords(w, w.WeaponAt(p, i), w.WeaponAt(p, copy).Tier)]));
        if (now.Count + blocked.Count > 0)
        {
            int best = -1;
            for (int i = 0; i < n; i++)
                if (!IsEvolved(w, w.WeaponAt(p, i).Weapon) && w.CombinePartner(p, i) < 0 && w.PreviewCombine(p, i) is var cp && cp.ToTier > cp.FromTier && (best < 0 || w.WeaponAt(p, i).Tier > w.WeaponAt(p, best).Tier))
                    best = i;
            if (best >= 0)
            {
                string name = Def(best).ShortDisplay;
                int t = w.WeaponAt(p, best).Tier;
                blocked.Add(new CraftEntry(CraftKind.Blocked, best, -1, $"{name} T{t + 1} · needs another {name} T{t}", "", $"Needs another {name} T{t}", [$"{name} T{t + 1} · needs a copy"]));
            }
        }
        return [.. now, .. blocked];
    }

    /// <summary>The first ready combine or fusion a held weapon is part of (A on its tile previews it), or −1. Feeding has no preview.</summary>
    private static int TileCraft(World w, int p, int tile) => Crafts(w, p).FindIndex(x => x.Kind is CraftKind.Combine or CraftKind.Fuse && (x.A == tile || x.B == tile));

    private readonly record struct CraftRow(string? Header, int Entry, Rect2 Rect);

    /// <summary>The BUILD tab's geometry: tiles under room for the bracket, then the craft rows in view (a window that follows the focus); <paramref name="End"/> is under them (or the empty state).</summary>
    private readonly record struct BuildTab(Rect2[] Tiles, List<CraftRow> Rows, int Count, float ListY, float End);

    private BuildTab BuildLayout(World w, int p, Lay l)
    {
        Rect2 s = l.Section;
        // A quadrant packs tighter: at most three craft rows, then your serums and items.
        float bracket = l.Large ? 32 : l.Small ? 12 : 14;
        float tileH = l.Large ? MathF.Max(86, TileMin(292).Y) : l.Small ? 38 : TileMin(140).Y + Line(TLabel);
        Rect2[] tiles = Cells(new Rect2(s.Position.X, s.Position.Y + bracket, s.Size.X, tileH), w.SlotsShown(p), tileH, TileGap(l));
        float listY = tiles[0].End.Y + (l.Large ? S4 : l.Small ? S1 : S2);
        float rh = l.Large ? MathF.Max(38, Line(TLabel) + 8) : l.Small ? Line(TMin) + 4 : MathF.Max(32, Line(TMin) + 8);
        List<CraftEntry> crafts = Crafts(w, p);
        if (crafts.Count == 0) return new BuildTab(tiles, [], 0, listY, MathF.Min(s.End.Y, listY + (l.Small ? rh : 120)));
        int focus = Math.Min(_p[p].Focus[2].Row - 1, crafts.Count - 1);
        for (int first = 0; ; first++)
        {
            var rows = new List<CraftRow>();
            float y = listY;
            bool? group = null;
            for (int i = first; i < crafts.Count; i++)
            {
                // 1P: the group's name over it; "needs …" says it where there's no room.
                float head = l.Large && group != crafts[i].Ready ? Line(TMin) + 2 : 0, skip = head > 0 && group != null ? S2 : 0;
                if (y + skip + head + rh > s.End.Y + 0.5f || l.Small && rows.Count == 3) break;
                y += skip;
                if (head > 0) { rows.Add(new CraftRow(crafts[i].Ready ? "Ready now" : "One step away", -1, new Rect2(s.Position.X, y, s.Size.X, head))); y += head; }
                group = crafts[i].Ready;
                rows.Add(new CraftRow(null, i, new Rect2(s.Position.X, y, s.Size.X, rh)));
                y += rh + (l.Small ? 2 : S1);
            }
            if (first >= crafts.Count - 1 || rows.Count == 0 || focus <= rows[^1].Entry) return new BuildTab(tiles, rows, crafts.Count, listY, rows.Count > 0 ? rows[^1].Rect.End.Y : listY);
        }
    }

    private static float TileGap(Lay l) => l.Large ? S3 : S1;

    private void DrawBuild(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur, float stripX)
    {
        BuildTab bt = BuildLayout(w, p, l);
        List<CraftEntry> crafts = Crafts(w, p);
        // The craft in focus, or the focused weapon's: its other weapons get the target outline.
        int craft = cur switch { { Kind: Kind.Craft } k => k.Index, { Kind: Kind.Tile } t => TileCraft(w, p, t.Index), _ => -1 };
        var target = new HashSet<int>();
        if (craft >= 0 && craft < crafts.Count) { target.Add(crafts[craft].A); target.Add(crafts[craft].B); }
        for (int i = 0; i < bt.Tiles.Length; i++)
        {
            Rect2 r = bt.Tiles[i];
            bool focus = cur is { Kind: Kind.Tile } f && f.Index == i;
            if (i >= w.WeaponCount(p))
            {
                if (l.Large) Tile(c, r, TileState.Empty);
                else Dashed(c, r, Ui.LineIdle);
            }
            else if (l.Small) WeaponCell(c, w, p, r, i, TMin, focus, !focus && target.Contains(i));
            else WeaponTile(c, w, p, l, r, i, focus, !focus && target.Contains(i));
        }
        int hidden = crafts.Count - bt.Rows.Count(r => r.Header == null);
        string more = hidden > 0 ? $"▲▼ +{hidden} more" : "";
        if (hidden > 0) Ui.TextMid(c, l.Strip.Position, l.Strip.Size.Y, more, TMin, Ui.Txt2, null, l.Strip.Size.X, HorizontalAlignment.Right);
        if (OwnedRect(w, p, l, bt) is Rect2 own) OwnedList(c, w, p, l, own);
        else OwnedCounts(c, w, p, l.Strip, stripX, l.Strip.End.X - (hidden > 0 ? Ui.Width(more, TMin) + S4 : 0));
        if (crafts.Count == 0)
        {
            const string none = "Nothing to combine yet.";
            EmptyState(c, new Rect2(l.Section.Position.X, bt.ListY, l.Section.Size.X, bt.End - bt.ListY),
                l.Small ? [none] : [none + " A second copy of a weapon you own combines.", none]);
            return;
        }
        // The bracket joins the two weapons of that craft, else of the first ready one; the row below has the words.
        CraftEntry joined = craft >= 0 && craft < crafts.Count && crafts[craft].Ready ? crafts[craft] : crafts[0];
        if (joined.Ready && joined.B >= 0)
        {
            Rect2 a = bt.Tiles[Math.Min(joined.A, joined.B)], b = bt.Tiles[Math.Max(joined.A, joined.B)];
            float x0 = a.GetCenter().X, x1 = b.GetCenter().X, y = a.Position.Y - 5, top = y - (l.Large ? 16 : 8);
            c.DrawPolyline([new(x0, y), new(x0, top), new(x1, top), new(x1, y)], Ui.ChainBlue, FrameW);
        }
        foreach (CraftRow row in bt.Rows)
        {
            if (row.Header != null) { Caps(c, row.Rect.Position, row.Header, row.Rect.Size.X); continue; }
            CraftEntry e = crafts[row.Entry];
            float room = row.Rect.Size.X - 2 * S3 - (e.Value.Length > 0 ? Ui.Width(e.Value, TLabel, Ui.Bold) + S3 : 0);
            ListRow(c, row.Rect, Ui.First(room, TLabel, Ui.Bold, [e.Text, .. e.Short ?? []]), e.Value, cur is { Kind: Kind.Craft } f && f.Index == row.Entry);
        }
    }

    // ------------------------------------------------------------------ what you own

    /// <summary>What a player holds of one kind, duplicates grouped ("Adrenal Serum ×2"). <paramref name="brief"/>: My build's short names.</summary>
    private static List<string> OwnedNames(World w, int p, bool serums, bool brief)
    {
        List<(string Name, int Count)> own = serums
            ? [.. w.Mutations(p).ToArray().Where(id => w.Content.Mutation(id).Kind == MutationKind.Serum).GroupBy(x => x).Select(g => (w.Content.Mutation(g.Key).Display, g.Count()))]
            : [.. w.Items(p).ToArray().GroupBy(x => x).Select(g => (w.Content.Item(g.Key).Display, g.Count()))];
        string Name(string full) => brief && BuildSheet.ShortName(full) is var s && own.Count(o => BuildSheet.ShortName(o.Name) == s) == 1 ? s : full;
        return [.. own.Select(o => Name(o.Name) + (o.Count > 1 ? $" ×{o.Count}" : ""))];
    }

    private static (int Serums, int Items) OwnedCount(World w, int p) => (w.Mutations(p).ToArray().Count(id => w.Content.Mutation(id).Kind == MutationKind.Serum), w.Items(p).Count);

    /// <summary>
    /// Where BUILD lists your serums and items: what the crafts leave (1P: rows of chips; 2P+: "Serums: …" and
    /// "Items: …", one line each in a quadrant; 1–2P keep the help line under it free). Null when you own nothing or it doesn't fit; the strip then has the counts.
    /// </summary>
    private static Rect2? OwnedRect(World w, int p, Lay l, BuildTab bt)
    {
        (int serums, int items) = OwnedCount(w, p);
        if (serums + items == 0) return null;
        float line = Line(TMin), y = bt.End + (l.Small ? S1 : S5), end = l.Section.End.Y - (l.Small ? 0 : line + S1);
        float need = l.Large ? line + S1 + ChipH : line * (Math.Min(serums, 1) + Math.Min(items, 1)) + (l.Small ? 0 : S2);
        return y + need > end + 0.5f ? null : new Rect2(l.Section.Position.X, y, l.Section.Size.X, l.Small ? need : end - y);
    }

    /// <summary>Every serum and item you hold, by name (playtest 2026-12-24: "no way to see acquired serums/items"). What each does is in View.</summary>
    private static void OwnedList(CanvasItem c, World w, int p, Lay l, Rect2 r)
    {
        if (!l.Large)
        {
            float line = Line(TMin), y0 = r.Position.Y, x0 = Ui.Width("Serums: ", TMin);
            float gap = l.Small ? 0 : S2; // between the two kinds
            int lines = (int)((r.Size.Y - gap + 0.5f) / line);
            foreach (bool serum in new[] { true, false })
            {
                List<string> brief = OwnedNames(w, p, serum, true);
                if (brief.Count == 0) continue;
                int max = serum && w.Items(p).Count > 0 ? lines - 1 : lines; // the items keep a line
                List<(string Names, string More)> rows = OwnedLines(serum ? brief : OwnedNames(w, p, serum, false), brief, r.Size.X - x0, max);
                Ui.Text(c, new Vector2(r.Position.X, y0), serum ? "Serums:" : "Items:", TMin, Ui.Txt2);
                foreach ((string names, string more) in rows)
                {
                    float at = r.Position.X + x0;
                    at += Ui.Text(c, new Vector2(at, y0), names, TMin, Ui.Txt);
                    Ui.Text(c, new Vector2(at, y0), more, TMin, Ui.Txt2);
                    y0 += line;
                }
                lines -= rows.Count;
                y0 += gap;
            }
            return;
        }
        List<(string Text, string Glyph)> chips = [.. OwnedNames(w, p, true, false).Select(n => (n, G.Serum)), .. OwnedNames(w, p, false, false).Select(n => (n, G.Item))];
        float x = r.Position.X, y = r.Position.Y + Line(TMin) + S1;
        Caps(c, r.Position, "Your serums and items", r.Size.X);
        for (int i = 0; i < chips.Count; i++)
        {
            float cw = ChipWidth(chips[i].Text, chips[i].Glyph);
            string more = $"+{chips.Count - i} more in View";
            bool last = y + 2 * ChipH + S1 > r.End.Y; // the last row keeps room for the "+n more" words
            if (x + cw > r.End.X && !last) { x = r.Position.X; y += ChipH + S1; }
            else if (last && i < chips.Count - 1 && x + cw + S2 + Ui.Width(more, TMin) > r.End.X || x + cw > r.End.X)
            {
                Ui.Text(c, new Vector2(x, y), more, TMin, Ui.Txt2);
                return;
            }
            x += Chip(c, new Vector2(x, y), ChipKind.Status, chips[i].Text, chips[i].Glyph) + S2;
        }
    }

    /// <summary>The names on at most <paramref name="max"/> lines: whole if they all fit, else short, and then as many as fit with "+n more" after the last.</summary>
    private static List<(string Names, string More)> OwnedLines(List<string> full, List<string> brief, float room, int max)
    {
        float sep = Ui.Width(", ", TMin);
        foreach (List<string> names in new[] { full, brief })
        {
            float[] wide = [.. names.Select(n => Ui.Width(n, TMin) + sep)];
            for (int k = names.Count; k >= 0; k--)
            {
                string more = k == names.Count ? "" : $"{(k > 0 ? "  " : "")}+{names.Count - k} more";
                var rows = new List<string>();
                float x = 0;
                for (int i = 0, from = 0; i < k; i++)
                {
                    if (x + wide[i] > room && i > from) { rows.Add(string.Join(", ", names[from..i]) + ","); from = i; x = 0; }
                    x += wide[i];
                    if (i == k - 1) rows.Add(string.Join(", ", names[from..k]));
                }
                if (rows.Count == 0) rows.Add("");
                if (rows.Count <= max && x + Ui.Width(more, TMin) <= room) return [.. rows.Select((n, i) => (n, i == rows.Count - 1 ? more : ""))];
                if (names == full && full != brief) break; // whole names don't all fit
            }
        }
        return [];
    }

    /// <summary>No room for the names: how many you own, right-aligned in the strip between <paramref name="x"/> and <paramref name="end"/> (words, else glyphs; View has the names).</summary>
    private static void OwnedCounts(CanvasItem c, World w, int p, Rect2 strip, float x, float end)
    {
        (int serums, int items) = OwnedCount(w, p);
        var parts = new List<(string Glyph, string N, string Word)>();
        if (serums > 0) parts.Add((G.Serum, $"{serums}", serums == 1 ? "serum" : "serums"));
        if (items > 0) parts.Add((G.Item, $"{items}", items == 1 ? "item" : "items"));
        string words = string.Join(" · ", parts.Select(o => $"{o.N} {o.Word}"));
        if (words.Length == 0) return;
        if (Ui.FitsAt(words, TMin, end - x))
        {
            Ui.TextMid(c, new Vector2(x, strip.Position.Y), strip.Size.Y, words, TMin, Ui.Txt2, null, end - x, HorizontalAlignment.Right);
            return;
        }
        float need = parts.Sum(o => IconMin + S1 + Ui.Width(o.N, TMin)) + S3 * (parts.Count - 1);
        if (need > end - x) return;
        float gx = end - need;
        foreach ((string glyph, string n, _) in parts)
        {
            Ui.Draw(c, glyph, new Vector2(gx, strip.Position.Y + (strip.Size.Y - IconMin) / 2), IconMin, Ui.Txt2);
            Ui.TextMid(c, new Vector2(gx + IconMin + S1, strip.Position.Y), strip.Size.Y, n, TMin, Ui.Txt2);
            gx += IconMin + S1 + Ui.Width(n, TMin) + S3;
        }
    }

    /// <summary>1–2P: a held weapon's tile. The kit's tile where the name fits a line; a narrow one (2P) wraps the name over the tier row.</summary>
    private void WeaponTile(CanvasItem c, World w, int p, Lay l, Rect2 r, int index, bool focus, bool target)
    {
        WeaponSlot ws = w.WeaponAt(p, index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        string[] tags = w.EffectiveTags(p, ws.Weapon);
        (string? elem, bool filled) = ElementOf(w, p, ws.Weapon);
        bool evolved = IsEvolved(w, ws.Weapon);
        TileState st = focus ? TileState.Focus : target ? TileState.Target : TileState.Filled;
        if (l.Large)
        {
            float room = r.Size.X - 2 * S2 - IconMin * 2 - 8;
            CardKind mode = tags.Contains(EngineTags.ModeHybrid) ? CardKind.Hybrid : tags.Contains(EngineTags.ModeAimed) ? CardKind.Aimed : CardKind.Auto;
            Tile(c, r, st, Ui.First(room, TLabel, Ui.Bold, wd.Display, wd.ShortDisplay), mode, ws.Tier, evolved, filled ? null : elem);
            if (filled) Ui.Element(c, elem, new Vector2(r.End.X - S2 - IconMin, r.Position.Y + S2 + (Line(TLabel) - IconMin) / 2), IconMin, true); // striped: a mutation gave it
        }
        else
        {
            Ui.Box(c, r, Ui.Tile, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RSm);
            if (target) for (int k = 0; k < 2; k++) Ui.Frame(c, r.Grow(1 + k * 3), Ui.Txt2, 1, RSm + k * 3);
            float x = r.Position.X + S2, width = r.Size.X - 2 * S2, y = r.End.Y - S2 - Line(TMin);
            Ui.Block name = Ui.Layout(wd.ShortDisplay, TLabel, width, Line(TLabel) * 2 + 2, Ui.Bold, 2);
            Ui.Draw(c, new Vector2(x, r.Position.Y + S2), name, Ui.Txt, width);
            Ui.Draw(c, Ui.ModeIcon(tags), new Vector2(x, y + (Line(TMin) - IconMin) / 2), IconMin, Ui.Txt2);
            Ui.Text(c, new Vector2(x + IconMin + S1, y), TierWord(w, ws), TMin, Ui.Txt, Ui.Bold);
            if (elem != null) Ui.Element(c, elem, new Vector2(r.End.X - S2 - IconMin, y + (Line(TMin) - IconMin) / 2), IconMin, filled);
        }
        if (evolved) Ui.Frame(c, r.Grow(-3), Ui.Txt2, 1, RSm); // the Evolved double frame (design-system §7)
        if (focus) SellBar(c, r, p);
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
