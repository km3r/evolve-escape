using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Client.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §4 PICKS and §5 SHOP, BUILD + fusion, Breakdown, TRADE, READY, PREP: all four players on the same tab, each in a
// different state (§5.0), so one sheet compares the states. Simplify pass (S.4): one question per screen, each fact once.
public sealed partial class MockupPages
{
    /// <summary>A section's hints. LB RB only at 2P+ (the 1P tab row has them), and never at the cost of View on BUILD, its only way to the Breakdown (§5.2 risk).</summary>
    private (string, string)[] SectionHints(BreakPanel bp, string section)
    {
        List<(string, string)> h = section switch
        {
            "PICKS" => [("A", "Pick"), ("Y", "Details"), ("View", "Breakdown")],
            "SHOP" => [("A", "Buy"), ("X", "Lock"), ("Y", "Details"), ("View", "Breakdown")],
            "BUILD" => [("hold X", "Sell " + D.S($"crafts.sell.{bp.P}")), .. bp.P < 2 ? new[] { ("A", "Preview") } : [], ("Y", "Details"), ("View", "Breakdown")],
            "TRADE" => [("A", "Open"), ("Y", "Details"), ("View", "Breakdown")],
            _ => [("A", "Ready"), ("", "↓ Checklist"), ("View", "Breakdown")],
        };
        if (bp.Large) return [.. h];
        (string, string)[] all = [.. h, ("LB", ""), ("RB", "Tabs")];
        if (section != "BUILD" || HintsFit(all, bp.Hints.Size.X, Kb(bp.P))) return all;
        if (!HintsFit([.. h], bp.Hints.Size.X, Kb(bp.P))) h.RemoveAll(i => i.Item2 == "Details");
        return [.. h];
    }

    /// <summary>Whether every hint fits with the tight gaps (the kit's bar would drop View first).</summary>
    private static bool HintsFit((string Key, string Label)[] hints, float room, bool kb)
    {
        float Width((string Key, string Label) h)
        {
            bool hold = h.Key.StartsWith("hold ", StringComparison.Ordinal);
            return (hold ? Ui.Width("hold", TMin) + S1 : 0) + Ui.ButtonWidth(hold ? h.Key[5..] : h.Key, kb, 26) + 6 + Ui.Width(h.Label, TMin) + Evolve.Ui.Kit.HintBarLayout.TightGap;
        }
        return hints.Sum(Width) <= room;
    }

    private void Hints(UiCanvas c, BreakPanel bp, (string, string)[] hints) => HintBar(c, bp.Hints, hints, Kb(bp.P));

    /// <summary>The card height a section gets: 260 at 1–2P; in a quadrant what the button row leaves, up to <paramref name="small"/>.</summary>
    private static float CardH(BreakPanel bp, float small = 150) =>
        bp.Small ? MathF.Max(60, MathF.Min(small, bp.Section.Size.Y - BtnH(bp) - S1)) : 260;

    /// <summary>The button row under the cards (Reroll, the charge buy).</summary>
    private static float BtnH(BreakPanel bp) => bp.Small ? MathF.Max(32, Line(TMin) + 8) : MathF.Max(40, Line(TLabel) + 9);

    /// <summary>The top of the button row under cards of height <paramref name="h"/>.</summary>
    private static float BtnY(BreakPanel bp, float h) => bp.Section.Position.Y + h + (bp.Small ? S1 : S4);

    /// <summary>1–2P: the two focus lines under the buttons (what it does, then what changes). Returns their bottom.</summary>
    private static float FocusLines(UiCanvas c, BreakPanel bp, float y, string does, string change)
    {
        Rect2 s = bp.Section;
        if (does.Length > 0) { Ui.Text(c, new Vector2(s.Position.X, y), does, TBody, Ui.Txt, null, s.Size.X); y += Line(TBody) + S1; }
        if (change.Length > 0) { Ui.Text(c, new Vector2(s.Position.X, y), change, TBody, Ui.Txt, Ui.Bold, s.Size.X); y += Line(TBody); }
        return y;
    }

    /// <summary>3–4P: the one focus line, in the button row after <paramref name="x"/>.</summary>
    private static void FocusLine(UiCanvas c, BreakPanel bp, float x, float y, string line) =>
        Ui.TextMid(c, new Vector2(x + S2, y), BtnH(bp), line, TMin, Ui.Txt, Ui.Bold, bp.Section.End.X - x - S2);

    // ------------------------------------------------------------------ §4 PICKS

    private void PicksPage(UiCanvas c, int sub, int n)
    {
        // Your build shows on mutation picks only, as body + strains (S-d): a stat pick doesn't need it.
        List<BreakPanel> panels = BreakFrame(c, n, "PICKS", new BreakOpts(Exchange: n > 1, StripOf: p => p is 1 or 2 ? StripKind.Body : StripKind.None));
        foreach (BreakPanel bp in panels)
        {
            switch (bp.P)
            {
                case 0: StatPicks(c, bp); break;
                case 1: MutationPicks(c, bp); ReplaceConfirm(c, bp, sub == 1); break;
                case 2: MutationPicks(c, bp); Hints(c, bp, SectionHints(bp, "PICKS")); break;
                default:
                    EmptyState(c, bp.Section, D.S("picks.none"), CardH(bp));
                    Hints(c, bp, [("View", "Breakdown"), ("LB", ""), ("RB", "Tabs")]);
                    break;
            }
        }
    }

    private void StatPicks(UiCanvas c, BreakPanel bp)
    {
        List<JsonArrayRow> cards = Rows("picks.p1.cards");
        float h = CardH(bp), y = BtnY(bp, h);
        Rect2[] cols = CardRow(bp.Section, 3, h);
        for (int i = 0; i < 3; i++)
            Card(c, cols[i], CardKind.Stat, i == 0 ? CardState.Focus : CardState.None, cards[i][0], 0, nameLines: bp.Size == Evolve.Ui.Kit.SizeClass.M ? 2 : 1, value: cards[i][1]);
        float x = Reroll(c, bp, y);
        List<string> ch = D.Strs("picks.p1.change");
        void Delta(Rect2 r) => StatDelta(c, r, DeltaVariant.Inline, ch[0], ch[1], ch[2], "", int.Parse(ch[3]));
        if (bp.Small) Delta(new Rect2(x + S2, y + (BtnH(bp) - Line(TMin)) / 2, bp.Section.End.X - x - S2, Line(TMin)));
        else
        {
            float fy = FocusLines(c, bp, y + BtnH(bp) + 20, D.S("picks.p1.desc"), "");
            Delta(new Rect2(bp.Section.Position.X, fy, bp.Section.Size.X, Line(TMin)));
        }
        Hints(c, bp, SectionHints(bp, "PICKS"));
    }

    /// <summary>"↻ Reroll ◎4" (the glyph and the price at 3–4P); returns the button's right edge. The next price shows after you reroll.</summary>
    private float Reroll(UiCanvas c, BreakPanel bp, float y)
    {
        Rect2 s = bp.Section;
        string label = bp.Small ? "↻ ◎4" : D.S("shop.reroll");
        float w = Ui.Width(label, TLabel, Ui.Bold) + 2 * S3 + 1;
        ListRow(c, new Rect2(s.Position.X, y, w, BtnH(bp)), label);
        return s.Position.X + w;
    }

    private void MutationPicks(UiCanvas c, BreakPanel bp)
    {
        bool p3 = bp.P == 2; // P2's cards sit under the replace confirm
        List<JsonArrayRow> cards = Rows(p3 ? "picks.p3.cards" : "picks.p2.cards");
        float h = CardH(bp), y = BtnY(bp, h);
        Rect2[] cols = CardRow(bp.Section, 3, h);
        bool shown = true;
        for (int i = 0; i < 3; i++)
        {
            JsonArrayRow k = cards[i];
            bool all = Card(c, cols[i], k[1] == "implant" ? CardKind.Implant : CardKind.Serum, !p3 ? CardState.Dimmed : i == 0 ? CardState.Focus : CardState.None, k[0], 0, k[5],
                nameLines: bp.Small ? 1 : 2, value: k[4], detail: k[3].Length > 0 ? $"{k[2]}\n{k[3]}" : k[2], detailShort: k[6]);
            if (i == 0) shown = all;
        }
        float x = Reroll(c, bp, y);
        if (bp.Small && p3 && !shown) FocusLine(c, bp, x, y, $"{cards[0][2]} · {cards[0][3]}"); // only when the card has no room for it
    }

    /// <summary>
    /// P2's implant replace confirm (§4): an in-panel modal with the irreversible hold: what you lose, then what you gain.
    /// One page while both fit; else the losses stay on page 1.
    /// </summary>
    private void ReplaceConfirm(UiCanvas c, BreakPanel bp, bool full)
    {
        Rect2 r = PanelModal(c, bp, BtnY(bp, CardH(bp)) + BtnH(bp) + S4, full);
        float hold = HoldH, w = r.Size.X - 2 * S4, room = r.Size.Y - Line(TLabel) - S2 * 2 - S3 - hold - S2;
        float Need(string s, Font? f) => Ui.Layout(s, TBody, w, 999, f).Height;
        bool one = Need(D.S("picks.p2.losses"), Ui.Bold) + S2 + Need(D.S("picks.p2.gains"), null) <= room;
        Rect2 b = Modal(c, r, D.S("picks.p2.title"), 0, one ? 1 : 2, false);
        float y = b.Position.Y + TextBlock(c, new Rect2(b.Position, new Vector2(w, room)), D.S("picks.p2.losses"), TBody, Ui.Txt, Ui.Bold) + S2;
        if (one) TextBlock(c, new Rect2(b.Position.X, y, w, room), D.S("picks.p2.gains"), TBody, Ui.Txt);
        HoldButton(c, new Rect2(b.Position.X, b.End.Y - hold, w, hold), "Replace " + D.S("picks.p2.from"), 0.4f, false, true, true, Kb(1));
        Hints(c, bp, one ? [("B", "Back")] : [("B", "Back"), ("LB", ""), ("RB", "Page")]);
    }

    // ------------------------------------------------------------------ §5.1 SHOP

    private void ShopPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "SHOP", new BreakOpts(Exchange: n > 1, StripOf: p => p == 1 && n > 2 ? StripKind.None : StripKind.Weapons)); // P2's Details covers a quadrant
        foreach (BreakPanel bp in panels) ShopSection(c, bp, n);
    }

    private void ShopSection(UiCanvas c, BreakPanel bp, int n)
    {
        Rect2 s = bp.Section;
        int p = bp.P, focus = D.I($"shop.focus.{p}.card"), money = int.Parse(D.S($"cast.{p}.money").Replace(",", ""));
        bool detail = p == 1; // P2 reads an offer's Details
        List<JsonNode> offers = D.A("shop.offers");
        List<string> ribbons = D.Strs($"shop.{(bp.Large ? "ribbons" : "ribbonsShort")}.{p}");
        float h = CardH(bp), y = BtnY(bp, h), bh = BtnH(bp);
        Rect2[] cols = CardRow(s, 4, h);
        for (int i = 0; i < 4; i++)
        {
            JsonNode o = offers[i];
            string kind = MockData.S(o["kind"]);
            int price = p == 2 ? D.I($"shop.pricesP3.{i}") : MockData.I(o["price"]);
            CardState st = detail ? CardState.Dimmed : i == focus ? CardState.Focus : CardState.None;
            if (MockData.B(o["locked"])) st |= CardState.Locked;
            if (price > money) st |= CardState.CantAfford;
            Card(c, cols[i], kind == "item" ? CardKind.Item : Mode(kind), st, MockData.S(o["name"]), price, ribbons[i], nameLines: bp.Small ? 1 : 2, shortName: MockData.S(o["short"]),
                detail: MockData.S(o["does"]) is { Length: > 0 } d ? d : null, detailShort: MockData.S(o["doesShort"]), element: bp.Small ? null : ElementTag(o), need: price - money);
        }
        float x = Reroll(c, bp, y) + S2;
        string charge = D.S(n == 1 ? "shop.charge1" : bp.Small ? "shop.chargeShort" : "shop.charge");
        float cw = Ui.Width(charge, TLabel, Ui.Bold) + 2 * S3 + 1;
        ListRow(c, new Rect2(x, y, cw, bh), charge);
        x += cw;
        if (detail) { OfferDetail(c, bp, y + bh + S4); return; }
        string change = D.S($"shop.focus.{p}.change");
        if (!bp.Small) FocusLines(c, bp, y + bh + 20, D.S($"shop.focus.{p}.does"), change);
        else if (p != 3) FocusLine(c, bp, x, y, change);
        else Toast(c, new Rect2(s.Position.X, y + (bh - ToastH) / 2, s.Size.X, ToastH), D.S("shop.toast"), 3); // after a blocked press: over the buttons, never the cards
        Hints(c, bp, SectionHints(bp, "SHOP"));
    }

    /// <summary>P2's Details on an offer, page 1 of 2 (◀▶ = the next offer): what it does, then "With your build" rows in words (S.3: also the reaction help).</summary>
    private void OfferDetail(UiCanvas c, BreakPanel bp, float bottom)
    {
        Rect2 b = Modal(c, PanelModal(c, bp, bottom), D.S("shop.detail.title"), 0, 2, false);
        float x = b.Position.X, w = b.Size.X, y = b.Position.Y;
        y += TextBlock(c, new Rect2(x, y, w, Line(TBody) * 3), D.S("shop.detail.body"), TBody, Ui.Txt) + S2;
        y += Caps(c, new Vector2(x, y), "With your build", w) + S1;
        foreach (string row in D.Strs("shop.detail.withBuild")) y += TextBlock(c, new Rect2(x, y, w, MathF.Min(Line(TMin) * 2 + 2, b.End.Y - y)), row, TMin, Ui.Txt) + S1;
        Hints(c, bp, [("B", "Close"), ("", "◀▶ Next offer"), ("LB", ""), ("RB", "Page")]);
    }

    // ------------------------------------------------------------------ §5.2 BUILD + fusion

    private void BuildPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "BUILD", new BreakOpts(Exchange: n > 1, StripOf: _ => StripKind.Body));
        foreach (BreakPanel bp in panels) BuildSection(c, bp);
    }

    private void BuildSection(UiCanvas c, BreakPanel bp)
    {
        Rect2 s = bp.Section;
        int p = bp.P;
        float x = s.Position.X, w = s.Size.X, gap = bp.Large ? S3 : S1;
        // A quadrant at 115% packs tighter, so the third craft row still shows.
        bool tight = bp.Small && Ui.TextScale > 1.01f;
        float bracket = bp.Large ? 32 : tight ? 12 : 14; // room for the craft bracket's lines above the tiles
        int focus = p == 0 ? 1 : p == 1 ? -1 : 0, target = p == 0 ? 2 : -1;
        var tiles = new Rect2(x, s.Position.Y + bracket, w, bp.Large ? MathF.Max(86, TileMin(292).Y) : tight ? 38 : 44);
        if (bp.Small) // a quadrant: one-line cells, so the whole craft list fits under them (the kit tile needs 81 px)
        {
            List<JsonNode> ws = D.A($"weapons.{p}");
            Rect2[] cells = CardRow(tiles, 4, tiles.Size.Y, gap);
            for (int i = 0; i < 4; i++)
            {
                if (i >= ws.Count) { Dashed(c, cells[i], Ui.LineIdle); continue; }
                WeaponCell(c, cells[i], ws[i], TMin, i == focus);
                if (i == target) for (int k = 0; k < 2; k++) Ui.Frame(c, cells[i].Grow(1 + k * 3), Ui.Txt2, 1, RSm + k * 3);
            }
        }
        else WeaponTiles(c, p, tiles, gap, focus, target);
        float y = tiles.End.Y + (bp.Large ? S4 : tight ? S1 : S2);
        if (p == 0)
        {
            CraftBracket(c, tiles, 1, 2, gap);
            float rh = bp.Large ? MathF.Max(38, Line(TLabel) + 8) : tight ? Line(TMin) + 4 : MathF.Max(32, Line(TMin) + 8);
            foreach ((string group, string path) in new[] { ("Ready now", "crafts.ready"), ("One step away", "crafts.oneStep") })
            {
                float head = bp.Large ? Line(TMin) + 2 : 0; // a quadrant has no room for the group words: "needs …" says it
                foreach (JsonArrayRow row in Rows(path))
                {
                    if (y + head + rh > s.End.Y + 0.5f) break;
                    if (head > 0) { Caps(c, new Vector2(x, y), group, w); y += head; head = 0; }
                    ListRow(c, new Rect2(x, y, w, rh), row[0], row[1]);
                    y += rh + (tight ? 2 : S1);
                }
                if (bp.Large) y += S2;
            }
        }
        else if (p == 1) { FusionPreview(c, bp); return; }
        else EmptyState(c, new Rect2(x, tiles.End.Y + (bp.Large ? S4 : S2), w, 0), bp.Small ? D.S("crafts.none") : $"{D.S("crafts.none")} {D.S("crafts.noneMore")}", MathF.Min(s.End.Y - y, bp.Small ? 64 : 120));
        Hints(c, bp, SectionHints(bp, "BUILD"));
    }

    /// <summary>The craft bracket (GAP: CraftBracket): lines joining two tiles above them; the READY NOW row has the words.</summary>
    private static void CraftBracket(CanvasItem c, Rect2 tiles, int a, int b, float gap)
    {
        Rect2[] cols = CardRow(tiles, 4, tiles.Size.Y, gap);
        float x0 = cols[a].GetCenter().X, x1 = cols[b].GetCenter().X, y = tiles.Position.Y - 5, top = y - (gap > S1 ? 16 : 8);
        c.DrawPolyline([new(x0, y), new(x0, top), new(x1, top), new(x1, y)], Ui.ChainBlue, FrameW);
    }

    /// <summary>P2's fusion craft preview: a modal with the irreversible hold (hazard edge: new on the fuse preview). The title is the result.</summary>
    private void FusionPreview(UiCanvas c, BreakPanel bp)
    {
        Rect2 b = Modal(c, PanelModal(c, bp, 0), D.S("crafts.fusion.title"), 0, 1, false);
        float y = b.Position.Y, hold = HoldH;
        foreach (string line in D.Strs("crafts.fusion.lines")) { Ui.Text(c, new Vector2(b.Position.X, y), line, TBody, Ui.Txt, null, b.Size.X); y += Line(TBody) + 2; }
        HoldButton(c, new Rect2(b.Position.X, b.End.Y - hold, b.Size.X, hold), "Fuse", 0.5f, false, true, true, Kb(1));
        Hints(c, bp, [("B", "Back")]); // the hold button has its own glyph
    }

    // ------------------------------------------------------------------ §5.2 Breakdown

    /// <summary>The Breakdown's pages at 2–4P, in order (1P: Body + Strains + Stats, then Weapons + serums + items).</summary>
    private enum BdPage { Body, Strains, Weapons, Stats }

    private void BreakdownPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "BUILD", new BreakOpts(Exchange: n > 1, TabKeys: false));
        // One page per player, so one sheet has them all; :2 = P1 on Strains, and the others a page they didn't show.
        BdPage[] pages = sub == 0 ? [BdPage.Body, BdPage.Stats, BdPage.Weapons, BdPage.Body] : [BdPage.Strains, BdPage.Body, BdPage.Body, BdPage.Weapons];
        foreach (BreakPanel bp in panels)
        {
            var r = bp.Large ? new Rect2(X0, bp.Section.Position.Y - S2, X1 - X0, 716 - bp.Section.Position.Y + S2) : PanelModal(c, bp, 0);
            if (bp.Large) BreakdownWide(c, r, bp.P, sub); else BreakdownQuad(c, r, bp.P, pages[bp.P]);
            Hints(c, bp, [("B", "Back"), ("LB", ""), ("RB", "Page")]);
        }
    }

    private string BreakdownTitle(int p) => $"{D.S("breakdown.title")} · {Name(p)} · Lv {D.I($"cast.{p}.level")}";

    /// <summary>1P (and Pause › BUILDS at 1P): 2 pages, two columns each. Page 1: figure + slots over strains, stats with sources; page 2: weapons, serums and items.</summary>
    private void BreakdownWide(UiCanvas c, Rect2 r, int p, int page)
    {
        Rect2 b = Modal(c, r, BreakdownTitle(p), page, 2, false);
        float lw = MathF.Floor(b.Size.X * 0.56f), rx = b.Position.X + lw + S5;
        var left = new Rect2(b.Position + new Vector2(0, S1), new Vector2(lw, b.Size.Y - S1));
        var right = new Rect2(rx, b.Position.Y + S1, b.End.X - rx, b.Size.Y - S1);
        c.DrawLine(new Vector2(rx - S3, right.Position.Y), new Vector2(rx - S3, right.End.Y), Ui.Rule, 1);
        if (page == 0)
        {
            float bodyH = Big ? 200 : 220;
            BdBody(c, new Rect2(left.Position, new Vector2(lw, bodyH)), p, !Big); // at 130% what each implant does is on Ⓨ, so the strains fit
            float y = left.Position.Y + bodyH + S3;
            y += Caps(c, new Vector2(left.Position.X, y), "Strains", lw) + S1;
            BdStrains(c, new Rect2(left.Position.X, y, lw, left.End.Y - y), p);
            y = right.Position.Y + Caps(c, right.Position, "Stats", right.Size.X) + S1;
            BdStats(c, new Rect2(right.Position.X, y, right.Size.X, right.End.Y - y), p);
            return;
        }
        float wy = left.Position.Y + Caps(c, left.Position, "Weapons", lw) + S1;
        BdWeapons(c, new Rect2(left.Position.X, wy, lw, left.End.Y - wy), p);
        float iy = right.Position.Y + Caps(c, right.Position, "Serums", right.Size.X) + S1;
        iy = BdNamed(c, new Rect2(right.Position.X, iy, right.Size.X, right.End.Y - iy), "serums") + S3;
        iy += Caps(c, new Vector2(right.Position.X, iy), "Items", right.Size.X) + S1;
        BdNamed(c, new Rect2(right.Position.X, iy, right.Size.X, right.End.Y - iy), "items");
    }

    /// <summary>2–4P: one page of four in a player's panel; the frame already says whose it is, so the title is the page's name.</summary>
    private void BreakdownQuad(UiCanvas c, Rect2 r, int p, BdPage page)
    {
        Rect2 b = Modal(c, r, page.ToString().ToUpperInvariant(), (int)page, 4, false);
        switch (page)
        {
            case BdPage.Body: BdBody(c, b, p, false); break;
            case BdPage.Strains: BdStrains(c, b, p); break;
            case BdPage.Weapons:
            {
                float y = BdWeapons(c, b, p) + S1;
                if (p == 2 && y + Line(TMin) <= b.End.Y) Ui.Text(c, new Vector2(b.Position.X, y), "Items: " + string.Join(" · ", Rows("items").Take(2).Select(i => i[0])), TMin, Ui.Txt, null, b.Size.X);
                break;
            }
            default: BdStats(c, b, p); break;
        }
    }

    /// <summary>The body figure (GAP: BodyFigure; draws with BreakScreen.Figure) with a callout per filled slot; empty slots are dashed on the figure and listed once.</summary>
    private void BdBody(UiCanvas c, Rect2 b, int p, bool does)
    {
        float fh = MathF.Min(b.Size.Y - S2, 220), fw = fh * 0.55f, x = b.Position.X + S2;
        var slots = (D.N($"implants.{p}") as JsonObject)?.Select(kv => (Slot: kv.Key, Name: MockData.S(kv.Value))).ToList() ?? [];
        bool Has(string slot) => slots.Any(i => i.Slot == slot && i.Name.Length > 0);
        BreakScreen.Figure(c, new Rect2(x, b.Position.Y + S1, fw, fh), Has("HEAD"), Has("ARMS"), Has("TORSO"), Has("LEGS"));
        float cx = x + fw + S5, w = b.End.X - cx, y = b.Position.Y + S1, sw = slots.Max(i => Ui.Width(i.Slot, TMin, Ui.Bold)) + S3;
        if (!slots.Any(i => i.Name.Length > 0)) { Ui.Text(c, new Vector2(cx, y), D.S("breakdown.noImplants"), TBody, Ui.Txt2, Ui.Bold, w); return; }
        foreach ((string slot, string name) in slots.Where(i => i.Name.Length > 0))
        {
            Ui.Text(c, new Vector2(cx, y), slot, TMin, Ui.Txt2, Ui.Bold);
            Ui.Text(c, new Vector2(cx + sw, y), name, TMin, Ui.Txt, Ui.Bold, w - sw);
            y += Line(TMin);
            if (does && D.N("implantDoes")?[name] is JsonNode d) { Ui.Text(c, new Vector2(cx + sw, y), MockData.S(d), TMin, Ui.Txt2, null, w - sw); y += Line(TMin); }
            y += S1;
        }
        string free = string.Join(" · ", slots.Where(i => i.Name.Length == 0).Select(i => i.Slot));
        if (free.Length > 0) Ui.Text(c, new Vector2(cx, y), "Free: " + free, TMin, Ui.Txt2, null, w);
    }

    /// <summary>Each strain: ring and pips, name and count, what its set does and the next step; strains with no set text, or no room, share the last line.</summary>
    private void BdStrains(UiCanvas c, Rect2 b, int p)
    {
        float x = b.Position.X, y = b.Position.Y, tx = x + IconMin * 2 + S4;
        var rest = new List<string>();
        bool full = false;
        foreach (JsonArrayRow s in Rows($"strains.{p}"))
        {
            List<string> set = D.Strs($"breakdown.sets.{s[0]}");
            if (set.Count == 0 || full) { rest.Add($"{s[0]} {s[1]}"); continue; }
            string head = $"{(s[2] == "true" ? "★ " : "")}{s[0]} {s[1]}";
            string body = string.Join(" ", set.Where(t => t.Length > 0));
            Ui.Block k = Ui.Layout($"{head} · {body}", TMin, b.End.X - tx, 999);
            if (y + k.Height + S1 + Line(TMin) > b.End.Y) { full = true; rest.Add($"{s[0]} {s[1]}"); continue; }
            StrainMark(c, s[0], int.Parse(s[1]), false, new Vector2(x, y + (Line(TMin) - IconMin) / 2), IconMin);
            y += Ui.Draw(c, new Vector2(tx, y), k, Ui.Txt, b.End.X - tx) + S1;
        }
        if (rest.Count > 0 && y + Line(TMin) <= b.End.Y) Ui.Text(c, new Vector2(tx, y), string.Join(" · ", rest) + (full ? "" : " · no set yet"), TMin, Ui.Txt2, null, b.End.X - tx);
    }

    /// <summary>The stats that changed: name and value left, what they come from right.</summary>
    private void BdStats(UiCanvas c, Rect2 b, int p)
    {
        float y = b.Position.Y, vx = b.Position.X + Ui.Width("Attack speed", TMin) + S3;
        foreach (JsonArrayRow s in Rows($"breakdown.stats.{Math.Min(p, 1)}"))
        {
            float sx = vx + Ui.Width("+18%", TMin, Ui.Bold) + S3;
            Ui.Text(c, new Vector2(b.Position.X, y), s[0], TMin, Ui.Txt, null, vx - b.Position.X - S2);
            Ui.Text(c, new Vector2(vx, y), s[1], TMin, Ui.Txt, Ui.Bold);
            Ui.Text(c, new Vector2(sx, y), s[2], TMin, Ui.Txt2, null, b.End.X - sx, HorizontalAlignment.Right);
            y += Line(TMin) + S1;
            c.DrawLine(new Vector2(b.Position.X, y - 2), new Vector2(b.End.X, y - 2), Ui.LineSep, 1);
        }
        if (y + S1 + Line(TMin) <= b.End.Y) Ui.Text(c, new Vector2(b.Position.X, y + S1), D.S("breakdown.statsRest"), TMin, Ui.Txt2, null, b.Size.X);
    }

    /// <summary>Each weapon: mode, name and tier, element mark, then what it does or where its element comes from. Returns the bottom.</summary>
    private float BdWeapons(UiCanvas c, Rect2 b, int p)
    {
        float x = b.Position.X, y = b.Position.Y, tx = x + IconMin + S2;
        List<string> notes = D.Strs($"breakdown.weapons.{p}");
        List<JsonNode> ws = D.A($"weapons.{p}");
        for (int i = 0; i < ws.Count; i++)
        {
            JsonNode w = ws[i];
            CardKind m = Mode(MockData.S(w["mode"]));
            float my = y + (Line(TMin) - IconMin) / 2;
            Ui.Draw(c, m == CardKind.Aimed ? G.Aimed : m == CardKind.Hybrid ? G.Hybrid : G.Auto, new Vector2(x, my), IconMin, Ui.Txt2);
            float nw = Ui.Text(c, new Vector2(tx, y), $"{MockData.S(w["name"])} {TierWord(w)}", TMin, Ui.Txt, Ui.Bold, b.End.X - tx - IconMin - S2);
            if (ElementTag(w) is string el) ElementMark(c, el, new Vector2(tx + nw + S2, my), IconMin, MockData.B(w["filled"]));
            y += Line(TMin);
            if (i < notes.Count) { Ui.Text(c, new Vector2(tx, y), notes[i], TMin, Ui.Txt2, null, b.End.X - tx); y += Line(TMin); }
            y += S2;
        }
        return y;
    }

    /// <summary>Serums or items: the name, then what it does under it. Returns the bottom.</summary>
    private float BdNamed(UiCanvas c, Rect2 b, string path)
    {
        float y = b.Position.Y;
        foreach (JsonArrayRow r in Rows(path))
        {
            Ui.Text(c, new Vector2(b.Position.X, y), r[0], TMin, Ui.Txt, Ui.Bold, b.Size.X);
            y += Line(TMin);
            if (r[1].Length > 0) { Ui.Text(c, new Vector2(b.Position.X, y), r[1], TMin, Ui.Txt2, null, b.Size.X); y += Line(TMin); }
            y += S1;
        }
        return y;
    }

    // ------------------------------------------------------------------ §5.3 TRADE

    private void TradePage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "TRADE", new BreakOpts(Exchange: true, BannerOf: p => p == 2, StripOf: _ => StripKind.Weapons));
        foreach (BreakPanel bp in panels) TradeSection(c, bp, n);
    }

    private void TradeSection(UiCanvas c, BreakPanel bp, int n)
    {
        Rect2 s = bp.Section;
        int p = bp.P;
        // Action cards (GAP: Card(Action)): the name and one line; blocked = the reason in its place.
        float ch = bp.Small ? MathF.Min(96, s.Size.Y) : 110, y = s.Position.Y + ch + S2;
        Rect2[] cols = CardRow(s, 3, ch);
        List<JsonArrayRow> cards = Rows("trade.cards");
        int name = cards.All(k => Ui.FitsAt(k[0], Ui.Scaled(TLabel), cols[0].Size.X - 2 * S3, Ui.Bold)) ? TLabel : TMin; // one size for the three names
        for (int i = 0; i < 3; i++)
        {
            Rect2 r = cols[i];
            bool blocked = p == 3 && i < 2, focus = p == 0 ? i == 2 : i == (p == 3 ? 2 : 0);
            Ui.Box(c, r, Ui.CardItem, focus ? Ui.Focus : Ui.CardLine, focus ? FocusW : Hair, RMd);
            float w = r.Size.X - 2 * S3, ty = r.Position.Y + (ch - Line(TLabel) - Line(TMin) - S1) / 2;
            Ui.Text(c, new Vector2(r.Position.X + S3, ty), cards[i][0], name, blocked ? Ui.Txt2 : Ui.Txt, Ui.Bold, w);
            string line = !blocked ? cards[i][1] : Ui.First(w, TMin, null, D.S("trade.blocked"), D.S("trade.blockedShort"));
            Ui.Text(c, new Vector2(r.Position.X + S3, ty + Line(TLabel) + S1), line, TMin, blocked ? Ui.Txt : Ui.Txt2, null, w);
        }
        float rh = MathF.Max(32, Line(TMin) + 10);
        if (p == 1)
        {
            var row = new Rect2(s.Position.X, y, s.Size.X, rh);
            ListRow(c, row, Ui.Fits(D.S("trade.pool"), TLabel, s.Size.X * 0.75f, Ui.Bold) ? D.S("trade.pool") : D.S("trade.poolShort"), "Ⓧ Cancel");
            Meter(c, new Rect2(row.Position.X + 2, row.End.Y - 4, (row.Size.X - 4) * 0.55f, 3), 0.55f, Ui.Txt2);
        }
        if (bp.Banner is Rect2 br) RequestBanner(c, br, p);
        if (p == 0) Composer(c, bp, n);
        else Hints(c, bp, SectionHints(bp, "TRADE"));
    }

    /// <summary>The request banner (GAP: Banner with inline actions, expiry bar, and "1 of n" when more than one waits; today's Banner is text only).</summary>
    private void RequestBanner(UiCanvas c, Rect2 r, int p)
    {
        float bw = Ui.ButtonWidth("A", Kb(p), (int)IconMin) + Ui.ButtonWidth("X", Kb(p), (int)IconMin);
        float aw = Ui.Width("Take", TMin) + Ui.Width("No", TMin) + bw + S2 * 4;
        float textRoom = r.Size.X - aw - S2 * 4 - IconMin;
        string text = Ui.Fits(D.S("trade.banner"), TMin, textRoom, Ui.Bold) ? D.S("trade.banner") : D.S("trade.bannerShort");
        Banner(c, r, "", Ui.PlayerColor(p), G.Link);
        Ui.TextMid(c, new Vector2(r.Position.X + S2 * 2 + IconMin, r.Position.Y), r.Size.Y, text, TMin, Ui.Txt, Ui.Bold, textRoom);
        float ax = r.End.X - aw - S1;
        float mid = r.Position.Y + (r.Size.Y - IconMin) / 2;
        ax += Ui.Button(c, new Vector2(ax, mid), "A", Kb(p), (int)IconMin) + S1;
        ax += Ui.TextMid(c, new Vector2(ax, r.Position.Y), r.Size.Y, "Take", TMin, Ui.Txt) + S2;
        ax += Ui.Button(c, new Vector2(ax, mid), "X", Kb(p), (int)IconMin) + S1;
        ax += Ui.TextMid(c, new Vector2(ax, r.Position.Y), r.Size.Y, "No", TMin, Ui.Txt);
        c.DrawRect(new Rect2(r.Position.X + 2, r.End.Y - 4, (r.Size.X - 4) * 0.7f, 2), Ui.Txt2);
    }

    /// <summary>P1's Pass a weapon composer: steppers for the weapon and the receiver, the fee, and the consent rule as the last line.</summary>
    private void Composer(UiCanvas c, BreakPanel bp, int n)
    {
        string pair = n == 2 ? "Pair" : ""; // at 2P the only partner is P2, whose slots are full
        float bottom = bp.Frame.Position.Y + FrameHeader + S1 + Line(TLabel) + S5 + S1 + 2 * (StepperH + S2) + 2 * Line(TMin) + S5; // 2P: as tall as what's in it
        Rect2 b = Modal(c, PanelModal(c, bp, bottom), D.S("trade.composer.title"), 0, 1, false);
        float x = b.Position.X, w = b.Size.X, y = b.Position.Y + S1, sh = StepperH;
        string weapon = D.S("trade.composer.weapon");
        Stepper(c, new Rect2(x, y, w, sh), "Weapon", Ui.FitsAt(weapon, Ui.Scaled(TLabel), w * 0.5f - 44, Ui.Bold) ? weapon : D.S("trade.composer.weaponShort"), StepperState.Focus);
        y += sh + S2;
        Stepper(c, new Rect2(x, y, w, sh), "To", D.S("trade.composer.to" + pair), StepperState.Normal);
        y += sh + S2;
        Ui.Text(c, new Vector2(x, y), D.S("trade.composer.fee"), TMin, Ui.Txt, Ui.Bold, w);
        Ui.Text(c, new Vector2(x, y + Line(TMin)), D.S("trade.composer.result" + pair), TMin, Ui.Txt, null, w);
        Hints(c, bp, [("A", "Send"), ("B", "Back")]);
    }

    // ------------------------------------------------------------------ §5.4 READY

    private void ReadyPage(UiCanvas c, int sub, int n)
    {
        bool team = n == 4;
        var o = new BreakOpts(Exchange: n > 1, Ready: team ? [true, true, false, true] : null, Strip: team ? D.S("ready.waiting") : "",
            SectionOf: p => team && p == 0 ? "SHOP" : ReadySec,
            StateOf: p => !team ? FrameState.Active : p == 2 ? FrameState.Nudged : FrameState.Ready,
            BannerOf: p => team && p == 2, StripOf: p => team && p == 0 ? StripKind.Weapons : StripKind.None);
        foreach (BreakPanel bp in BreakFrame(c, n, ReadySec, o))
        {
            if (team && bp.P == 0) { ShopSection(c, bp, n); continue; } // ready, still shopping (G05)
            if (bp.Banner is Rect2 br) Banner(c, br, D.S("ready.nudge"), Ui.PlayerColor(bp.P));
            ReadySection(c, bp, team && bp.P != 2);
        }
    }

    /// <summary>The checklist under the header's READY (C2 (b)): each warning jumps to the tab that fixes it.</summary>
    private void ReadySection(UiCanvas c, BreakPanel bp, bool isReady)
    {
        Rect2 s = bp.Section;
        float y = s.Position.Y;
        if (bp.Large) { Ui.TextMid(c, s.Position, 44, D.S("run.next"), TTitle, Ui.Txt, Ui.Bold, s.Size.X); y += 60; } // at 2P+ the shared strip has it
        float rh = bp.Large ? MathF.Max(44, Line(TLabel) + 12) : MathF.Max(36, Line(TLabel) + 6);
        List<JsonArrayRow> rows = Rows($"ready.checklist.{bp.P}");
        foreach (JsonArrayRow row in rows)
        {
            ListRow(c, new Rect2(s.Position.X, y, s.Size.X, rh), row[0], "→ " + row[1]);
            y += rh + (bp.Large ? S2 : S1);
        }
        if (rows.Count == 0) Ui.Text(c, new Vector2(s.Position.X, y), D.S("ready.none"), TBody, Ui.Txt2, null, s.Size.X);
        Hints(c, bp, isReady ? [("B", "Not ready"), ("View", "Breakdown"), ("LB", ""), ("RB", "Tabs")] : SectionHints(bp, ReadySec));
    }

    // ------------------------------------------------------------------ §5.5 PREP

    private void PrepPage(UiCanvas c, int sub, int n)
    {
        foreach (BreakPanel bp in BreakFrame(c, n, "PICKS", new BreakOpts(Prep: true, Strip: D.S("prep.line"))))
        {
            List<JsonArrayRow> cards = Rows("prep.cards");
            Rect2[] cols = CardRow(bp.Section, 3, bp.Small ? MathF.Min(260, bp.Section.Size.Y) : 260);
            for (int i = 0; i < 3; i++)
                Card(c, cols[i], CardKind.Implant, i == bp.P % 3 ? CardState.Focus : CardState.None, cards[i][0], 0, nameLines: bp.Small ? 1 : 2, value: cards[i][1], detail: cards[i][2]);
            Hints(c, bp, [("A", "Pick"), ("Y", "Details")]);
        }
    }
}
