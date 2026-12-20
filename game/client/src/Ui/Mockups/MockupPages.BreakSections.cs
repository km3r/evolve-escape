using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Client.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §4 PICKS and §5 SHOP, BUILD + fusion, Breakdown, TRADE, READY, PREP: all four players on the same tab, each in a
// different state (§5.0), so one sheet compares the states.
public sealed partial class MockupPages
{
    private (string, string)[] SectionHints(BreakPanel bp, string section) => section switch
    {
        "PICKS" => [("A", "Pick"), ("Y", "Details"), ("View", "Breakdown"), ("LB", ""), ("RB", bp.Large ? "Section" : "Tabs")],
        "SHOP" => [("A", "Buy"), ("X", "Lock"), ("Y", "Details"), ("View", "Breakdown"), ("LB", ""), ("RB", bp.Large ? "Section" : "Tabs")],
        "BUILD" => [("hold X", "Sell"), ("A", "Preview"), ("Y", "Details"), ("View", "Breakdown"), ("LB", ""), ("RB", bp.Large ? "Section" : "Tabs")],
        "TRADE" => [("A", "Open"), ("Y", "Details"), ("View", "Breakdown"), ("LB", ""), ("RB", "Tabs")],
        _ => [("A", "Ready"), ("LS", "Checklist"), ("Y", "Breakdown"), ("LB", ""), ("RB", bp.Large ? "Section" : "Tabs")],
    };

    private void Hints(UiCanvas c, BreakPanel bp, (string, string)[] hints) => HintBar(c, bp.Hints, hints, Kb(bp.P));

    /// <summary>The card height a section gets: the spec's size at 1P, the quadrant's at 3–4P, in between for the 2P halves.</summary>
    /// <remarks>At 3–4P the card takes what the quadrant leaves after the button row (the spec's 128, less when the kit's
    /// header and tabs are taller than the spec's 30 / 28 px budget: a finding for N2).</remarks>
    private static float CardH(BreakPanel bp, float large, float medium = 200, float small = 128) =>
        bp.Large ? large : bp.Small ? MathF.Max(60, MathF.Min(small, bp.Section.Size.Y - BtnH(bp) - S1)) : medium;

    /// <summary>The button row under the cards (Reroll, the charge buy).</summary>
    private static float BtnH(BreakPanel bp) => bp.Small ? MathF.Max(32, Line(TMin) + 8) : MathF.Max(40, Line(TLabel) + 10);

    /// <summary>A card's detail line only when it fits on one line at this width (never "…").</summary>
    private static string? FitDetail(string? s, float cardW) => s is { Length: > 0 } && Ui.Fits(s, TMin, cardW - 2 * S3) ? s : null;

    // ------------------------------------------------------------------ §4 PICKS

    private void PicksPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "PICKS", new BreakOpts(Exchange: n > 1));
        foreach (BreakPanel bp in panels)
        {
            switch (bp.P)
            {
                case 0: StatPicks(c, bp); break;
                case 1: MutationPicks(c, bp, 1, false); ReplaceConfirm(c, bp, sub == 1); break;
                case 2: MutationPicks(c, bp, 2); break;
                default: NoPicks(c, bp); break;
            }
        }
    }

    private void StatPicks(UiCanvas c, BreakPanel bp)
    {
        Rect2 s = bp.Section;
        List<JsonArrayRow> cards = Rows("picks.p1.cards");
        float h = CardH(bp, 260);
        Rect2[] cols = CardRow(new Rect2(s.Position, new Vector2(bp.Large ? 3 * 252 + 24 : s.Size.X, h)), 3, h);
        for (int i = 0; i < 3; i++)
            Card(c, cols[i], CardKind.Stat, i == 0 ? CardState.Focus : CardState.None, cards[i][0], 0, nameLines: bp.Small ? 1 : 2, value: $"{cards[i][1]} · {cards[i][2]}");
        float y = s.Position.Y + h + (bp.Large ? 16 : S1);
        PicksFooter(c, bp, y, D.S("picks.p1.label"), D.S("picks.p1.desc"), true);
        Hints(c, bp, SectionHints(bp, "PICKS"));
    }

    /// <summary>The Reroll row and the summary under the cards (round 3 U16: the stat change stays in the rail).</summary>
    private void PicksFooter(UiCanvas c, BreakPanel bp, float y, string label, string desc, bool reroll)
    {
        Rect2 s = bp.Section;
        float bh = BtnH(bp);
        if (bp.Large)
        {
            ListRow(c, new Rect2(s.Position.X, y, 360, bh), "↻ Reroll ◎4 · then ◎6", disabled: !reroll, reason: reroll ? "" : "no offer");
            y += bh + 16;
            Caps(c, new Vector2(s.Position.X, y), label, s.Size.X);
            y += Line(TMin) + S1;
            TextBlock(c, new Rect2(s.Position.X, y, s.Size.X, Line(TBody) * 2), desc, TBody, Ui.Txt);
            return;
        }
        float rw = MathF.Min(120, s.Size.X * 0.22f);
        ListRow(c, new Rect2(s.Position.X, y, rw, bh), "↻ ◎4", disabled: !reroll);
        Ui.TextMid(c, new Vector2(s.Position.X + rw + S2, y), bh, label, TMin, Ui.Txt, Ui.Bold, s.Size.X - rw - S2);
    }

    private void MutationPicks(UiCanvas c, BreakPanel bp, int p, bool hints = true)
    {
        Rect2 s = bp.Section;
        List<JsonArrayRow> cards = Rows("picks.p3.cards");
        float h = CardH(bp, 260);
        Rect2[] cols = CardRow(new Rect2(s.Position, new Vector2(bp.Large ? 3 * 252 + 24 : s.Size.X, h)), 3, h);
        for (int i = 0; i < 3; i++)
        {
            CardKind k = cards[i][1] == "implant" ? CardKind.Implant : CardKind.Serum;
            Card(c, cols[i], k, i == 0 && p == 2 ? CardState.Focus : CardState.None, cards[i][0], 0, nameLines: bp.Small ? 1 : 2,
                value: k == CardKind.Implant ? "TORSO" : "", detail: k == CardKind.Implant ? null : FitDetail(cards[i][3].Length > 0 ? cards[i][3] : cards[i][2], cols[i].Size.X));
        }
        PicksFooter(c, bp, s.Position.Y + h + (bp.Large ? 16 : S1), D.S("picks.p3.label"), "", true);
        if (hints) Hints(c, bp, SectionHints(bp, "PICKS"));
    }

    /// <summary>P2's implant replace confirm (§4): an in-panel modal with the irreversible hold; losses stay on page 1.</summary>
    private void ReplaceConfirm(UiCanvas c, BreakPanel bp, bool fullSize)
    {
        Rect2 f = bp.Frame;
        var r = fullSize ? new Rect2(f.Position + new Vector2(S2, FrameHeader + S2), new Vector2(f.Size.X - 2 * S2, bp.Hints.Position.Y - f.Position.Y - FrameHeader - S3))
                         : new Rect2(f.Position + new Vector2(8, 42), new Vector2(MathF.Min(580, f.Size.X - 16), MathF.Min(272, bp.Hints.Position.Y - f.Position.Y - 46)));
        Rect2 b = Modal(c, r, D.S("picks.p2.title"), 0, 2, false);
        float y = b.Position.Y, x = b.Position.X, w = b.Size.X;
        float hold = MathF.Max(48, HoldH);
        y += TextBlock(c, new Rect2(x, y, w, Line(TBody) * 2), D.S("picks.p2.losses"), TBody, Ui.Txt, Ui.Bold) + S1;
        if (y + Line(TBody) * 2 < b.End.Y - hold - S2) y += TextBlock(c, new Rect2(x, y, w, Line(TBody) * 2), D.S("picks.p2.gains"), TBody, Ui.Txt2) + S2;
        if (fullSize && y + DeltaH(DeltaVariant.Row) * 2 < b.End.Y - hold - S2)
        {
            StatDelta(c, new Rect2(x, y, w, DeltaH(DeltaVariant.Row)), DeltaVariant.Row, "Volt strain", "2", "1", "−1", -1);
            y += DeltaH(DeltaVariant.Row) + 2;
            StatDelta(c, new Rect2(x, y, w, DeltaH(DeltaVariant.Row)), DeltaVariant.Row, "Myo strain", "2", "3", "+1", 1);
        }
        HoldButton(c, new Rect2(x, b.End.Y - hold, w, hold), "Replace Synapse Relay", 0.4f, false, true, true, Kb(1));
        Hints(c, bp, [("hold A", "Replace"), ("B", "Back"), ("LB", ""), ("RB", "Page")]);
    }

    private void NoPicks(UiCanvas c, BreakPanel bp)
    {
        float h = CardH(bp, 260, 200, 128);
        EmptyState(c, bp.Section, "No picks waiting", h);
        PicksFooter(c, bp, bp.Section.Position.Y + h + (bp.Large ? 16 : S1), "Next pick at Lv 22", "", false);
        Hints(c, bp, [("LB", ""), ("RB", "Tabs"), ("View", "Breakdown")]);
    }

    // ------------------------------------------------------------------ §5.1 SHOP

    private void ShopPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "SHOP", new BreakOpts(Exchange: n > 1));
        foreach (BreakPanel bp in panels) ShopSection(c, bp);
    }

    private void ShopSection(UiCanvas c, BreakPanel bp)
    {
        Rect2 s = bp.Section;
        int p = bp.P;
        List<JsonNode> offers = D.A("shop.offers");
        int[] p3Prices = [137, 41, 210, 99];
        float h = CardH(bp, 230);
        Rect2[] cols = CardRow(new Rect2(s.Position, new Vector2(bp.Large ? 4 * 188 + 36 : s.Size.X, h)), 4, h);
        int lines = bp.Small ? 1 : 2;
        for (int i = 0; i < 4; i++)
        {
            JsonNode o = offers[i];
            string kind = MockData.S(o["kind"]), note = MockData.S(o["note"]);
            CardKind k = kind == "item" ? CardKind.Item : Mode(kind);
            int price = p == 2 ? p3Prices[i] : MockData.I(o["price"]);
            CardState st = CardState.None;
            if (p == 0 && i == 0) st |= CardState.Focus;
            if (note == "locked") st |= CardState.Locked;
            if (p == 2 && price > 96) st |= CardState.CantAfford;
            if (p == 2 && i == 1) st |= CardState.Focus;
            if (p == 1) st |= CardState.Dimmed;
            string ribbon = MockData.S(o[bp.Large ? "ribbon" : "ribbonShort"]);
            Card(c, cols[i], k, st, MockData.S(o["name"]), price, ribbon, nameLines: lines, shortName: MockData.S(o["short"]),
                detail: note == "permanent" && bp.Large ? "permanent" : null);
        }
        float y = s.Position.Y + h + (bp.Large ? 16 : S1), bh = BtnH(bp);
        if (bp.Large)
        {
            ListRow(c, new Rect2(s.Position.X, y, 300, bh), D.S("shop.reroll"));
            ListRow(c, new Rect2(s.Position.X + 312, y, 340, bh), D.S("shop.charge"));
            y += bh + 16;
            foreach (string line in D.Strs("shop.summary")) { Ui.Text(c, new Vector2(s.Position.X, y), line, TBody, line.StartsWith("vs", StringComparison.Ordinal) ? Ui.Txt2 : Ui.Txt, Ui.Bold, s.Size.X); y += Line(TBody); }
        }
        else
        {
            float rw = MathF.Min(110, s.Size.X * 0.2f), cw = MathF.Min(150, s.Size.X * 0.27f);
            ListRow(c, new Rect2(s.Position.X, y, rw, bh), "↻ ◎4");
            ListRow(c, new Rect2(s.Position.X + rw + S1, y, cw, bh), "⚕ +1 ◎20");
            string line = p switch { 0 => D.S("shop.summaryShort"), 2 => "⊘ 3 of 4: need more ◎", _ => "" };
            if (line.Length > 0) Ui.TextMid(c, new Vector2(s.Position.X + rw + cw + S2 * 2, y), bh, line, TMin, Ui.Txt, Ui.Bold, s.Size.X - rw - cw - S2 * 2);
        }
        if (p == 1) // detail modal, page 1 of 2 with ◀▶ neighbours
        {
            var mr = new Rect2(s.Position.X - S1, s.Position.Y - S1, s.Size.X + 2 * S1, MathF.Min(s.Size.Y + S1, h + bh + S2));
            Rect2 mb = Modal(c, mr, D.S("shop.detail.title").Split(" · ")[0], 0, 2, false);
            TextBlock(c, mb, D.S("shop.detail.body"), TBody, Ui.Txt);
            Hints(c, bp, [("B", "Close"), ("LB", ""), ("RB", "Page"), ("", "◀▶ Neighbour")]);
            return;
        }
        if (p == 3) Toast(c, new Rect2(s.Position.X + S3, s.Position.Y + h - ToastH - S2, s.Size.X - 2 * S3, ToastH), D.S("shop.toast"), 3);
        Hints(c, bp, SectionHints(bp, "SHOP"));
    }

    // ------------------------------------------------------------------ §5.2 BUILD + fusion

    private void BuildPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "BUILD", new BreakOpts(Exchange: n > 1, RailWeapons: false));
        foreach (BreakPanel bp in panels) BuildSection(c, bp);
    }

    private void BuildSection(UiCanvas c, BreakPanel bp)
    {
        Rect2 s = bp.Section;
        int p = bp.P;
        float x = s.Position.X, w = s.Size.X, y = s.Position.Y;
        float bracketH = Line(TMin) + S2;
        float th = MathF.Max(bp.Large ? 86 : 62, TileMin(137).Y); // the kit tile needs 81 px at 100% (spec: 62 at 3–4P)
        var tilesR = new Rect2(x, y + bracketH, bp.Large ? 4 * 194 + 24 : w, th);
        WeaponTiles(c, p, tilesR, bp.Large ? 8 : S1, focus: p == 0 ? 1 : -1, target: p == 0 ? 2 : -1, shortNames: bp.Small);
        if (p == 0) CraftBracket(c, tilesR, 1, 2, bp.Large ? 8 : S1, "⛓ FUSE READY · Cryo Minefield");
        y = tilesR.End.Y + (bp.Large ? 16 : S2);
        if (p == 3)
        {
            EmptyState(c, new Rect2(x, y, w, s.End.Y - y), "No combines or fusions yet", MathF.Min(s.End.Y - y, bp.Large ? 120 : Line(TBody) + 16));
            Hints(c, bp, SectionHints(bp, "BUILD"));
            return;
        }
        float rh = bp.Large ? MathF.Max(38, Line(TLabel) + 8) : MathF.Max(32, Line(TMin) + 8);
        int max = bp.Large ? 7 : 3;
        var rows = new List<(string Group, string Text)>();
        if (p == 0)
        {
            rows.AddRange(D.Strs("crafts.ready").Select(t => ("READY NOW", t)));
            rows.AddRange(D.Strs("crafts.oneStep").Select(t => ("ONE STEP AWAY", t)));
            rows.AddRange(D.Strs("crafts.hints").Select(t => ("HINTS", t)));
        }
        else if (p == 1) rows.Add(("READY NOW", "COMBINE Acid Sprayer ×2 → T3"));
        else rows.AddRange(D.Strs("crafts.hints").Take(2).Select(t => ("HINTS", t)));
        string group = "";
        int shown = 0;
        float bottom = s.End.Y - (bp.Large ? Line(TBody) * 2 + S3 : 0) - (bp.Small ? rh + S1 : 0);
        foreach ((string g, string t) in rows)
        {
            if (shown >= max) break;
            if (g != group && bp.Large) { if (y + Line(TMin) + rh > bottom) break; Caps(c, new Vector2(x, y), g, w); y += Line(TMin); group = g; }
            if (y + rh > bottom) break;
            string text = bp.Large ? t : $"{(g == "HINTS" ? "?" : "⛓")} {t}";
            ListRow(c, new Rect2(x, y, w, rh), text, focus: false);
            y += rh + S1;
            shown++;
        }
        if (bp.Large)
        {
            if (y + rh <= bottom) { ListRow(c, new Rect2(x, y, 300, rh), "▸ Breakdown"); y += rh + S1; }
            float fy = s.End.Y - Line(TBody) * 2;
            List<string> focus = D.Strs("crafts.focus");
            Ui.Text(c, new Vector2(x, fy), focus[0], TBody, Ui.Txt, Ui.Bold, w);
            Ui.Text(c, new Vector2(x, fy + Line(TBody)), focus[1], TBody, Ui.Txt2, null, w);
        }
        else
        {
            // 3–4P body row: focusable, "A Breakdown" (P3 has focus on it).
            var br = new Rect2(x, s.End.Y - rh, w, rh);
            ListRow(c, br, "▸ " + BodyRowText(p, w), "Ⓐ Breakdown", focus: p == 2);
        }
        if (p == 1) FusionPreview(c, bp);
        else Hints(c, bp, SectionHints(bp, "BUILD"));
    }

    /// <summary>The body row text, longest implant names dropping to their longest word when tight (round 3 U1).</summary>
    private string BodyRowText(int p, float w)
    {
        var names = (D.N($"implants.{p}") as JsonObject)?.Select(kv => MockData.S(kv.Value)).Where(v => v.Length > 0).ToList() ?? [];
        string full = names.Count == 0 ? "Body: no implants" : string.Join(" · ", names);
        if (Ui.Fits(full, TLabel, w * 0.55f, Ui.Bold)) return full;
        string shortForm = string.Join(" · ", names.Select(v => v.Split(' ', '-').OrderByDescending(x => x.Length).First()));
        return Ui.Fits(shortForm, TLabel, w * 0.55f, Ui.Bold) ? shortForm : $"Body {names.Count}/4";
    }

    /// <summary>The craft bracket (GAP: CraftBracket): joins two tiles above them with a label.</summary>
    private static void CraftBracket(CanvasItem c, Rect2 tiles, int a, int b, float gap, string label)
    {
        Rect2[] cols = [.. Evolve.Ui.Kit.QuadrantSolver.Columns(new Evolve.Ui.Kit.RectF(tiles.Position.X, tiles.Position.Y, tiles.Size.X, tiles.Size.Y), 4, gap).Select(R)];
        float x0 = cols[a].GetCenter().X, x1 = cols[b].GetCenter().X, y = tiles.Position.Y - 6, top = y - Line(TMin) + 6;
        Color col = Ui.ChainBlue;
        c.DrawLine(new Vector2(x0, y), new Vector2(x0, top + Line(TMin) / 2), col, 2);
        c.DrawLine(new Vector2(x1, y), new Vector2(x1, top + Line(TMin) / 2), col, 2);
        float lw = Ui.Width(label, TMin, Ui.Bold) + S2 * 2;
        float lx = (x0 + x1 - lw) / 2;
        c.DrawLine(new Vector2(x0, top + Line(TMin) / 2), new Vector2(lx, top + Line(TMin) / 2), col, 2);
        c.DrawLine(new Vector2(lx + lw, top + Line(TMin) / 2), new Vector2(x1, top + Line(TMin) / 2), col, 2);
        Ui.Text(c, new Vector2(lx + S2, top - Line(TMin) / 2 + 2), label, TMin, Ui.Txt, Ui.Bold, lw);
        Dashed(c, new Rect2(x0 - 6, top - Line(TMin) / 2, x1 - x0 + 12, y - top + Line(TMin) / 2 + 4), GapLine);
        string gl = "GAP: CraftBracket";
        if (Ui.Fits(gl, TMin, x0 - 16 - tiles.Position.X, Ui.Bold) && x0 - 16 - Ui.Width(gl, TMin, Ui.Bold) < lx)
            Ui.Text(c, new Vector2(tiles.Position.X, top - Line(TMin) / 2 + 2), gl, TMin, Ui.Txt2, Ui.Bold, x0 - 16 - tiles.Position.X);
    }

    /// <summary>P2's fusion craft preview: a modal with the irreversible hold (hazard edge: new on the fuse preview).</summary>
    private void FusionPreview(UiCanvas c, BreakPanel bp)
    {
        Rect2 f = bp.Frame;
        var r = new Rect2(f.Position + new Vector2(8, FrameHeader + 4), new Vector2(f.Size.X - 16, bp.Hints.Position.Y - f.Position.Y - FrameHeader - 8));
        Rect2 b = Modal(c, r, D.S("crafts.fusion.title"), 0, 1, false);
        float x = b.Position.X, w = b.Size.X, y = b.Position.Y, hold = MathF.Max(48, HoldH);
        y += TextBlock(c, new Rect2(x, y, w, Line(TBody)), D.S("crafts.fusion.result"), TBody, Ui.Txt, Ui.Bold) + S1;
        foreach (string line in D.Strs("crafts.fusion.lines"))
        {
            if (y + Line(TMin) > b.End.Y - hold - S1) break;
            y += TextBlock(c, new Rect2(x, y, w, MathF.Min(Line(TMin) * 2, b.End.Y - hold - S1 - y)), line, TMin, line.StartsWith("Irreversible", StringComparison.Ordinal) ? Ui.Txt : Ui.Txt2) + 2;
        }
        HoldButton(c, new Rect2(x, b.End.Y - hold, w, hold), "Fuse", 0.5f, false, true, true, Kb(1));
        Hints(c, bp, [("hold A", "Fuse"), ("B", "Back")]);
    }

    // ------------------------------------------------------------------ §5.2 Breakdown

    private void BreakdownPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "BUILD", new BreakOpts(Exchange: n > 1, RailWeapons: false));
        // Page per player (1-based of pages): 1P P1 1/2; 4P P1 1/6 · P2 3/6 · P3 2/6 · P4 6/6 (U12: real content runs to 6). :2 = one page on.
        int[] page4 = [0, 2, 1, 5];
        foreach (BreakPanel bp in panels)
        {
            int pages = n == 1 ? 2 : 6;
            int page = Math.Min(pages - 1, (n == 1 ? 0 : page4[bp.P]) + sub);
            if (n > 1 && bp.P == 3 && sub == 1) page = 0;
            BreakdownModal(c, bp, page, pages);
        }
    }

    private void BreakdownModal(UiCanvas c, BreakPanel bp, int page, int pages)
    {
        Rect2 r = bp.Large ? new Rect2(X0, bp.Section.Position.Y - S2, 800, bp.Tip.Position.Y - bp.Section.Position.Y) :
            new Rect2(bp.Frame.Position + new Vector2(8, FrameHeader + 4), new Vector2(bp.Frame.Size.X - 16, bp.Hints.Position.Y - bp.Frame.Position.Y - FrameHeader - 8));
        int kind = pages == 2 ? page : page switch { 0 => 0, 1 => 1, 5 => 3, _ => 2 };
        JsonNode? pg = D.N($"breakdown.pages.{kind}");
        Rect2 b = Modal(c, r, bp.Large ? MockData.S(pg?["title"]) : MockData.S(pg?["title"]).Replace("BUILD › Breakdown · ", "BREAKDOWN · "), page, pages, false);
        float x = b.Position.X, w = b.Size.X, y = b.Position.Y;
        if (kind == 0)
        {
            // Page 1: the body figure with 4 callouts (GAP: BodyFigure; legacy draw: BreakScreen.Figure), strains with set text, serums.
            float fh = MathF.Min(b.Size.Y - S2, bp.Large ? 260 : 150), fw = fh * 0.55f;
            var fig = new Rect2(x + (bp.Large ? 160 : 8), y, fw, fh);
            var imp = D.N($"implants.{bp.P}") as JsonObject;
            bool Has(string slot) => MockData.S(imp?[slot]).Length > 0;
            BreakScreen.Figure(c, fig, Has("HEAD"), Has("ARMS"), Has("TORSO"), Has("LEGS"));
            Legacy(c, new Rect2(x, y, w, 1), "legacy draw: body figure");
            float cx = fig.End.X + S4, cw = x + w - cx, cy = y + ChipH + S1;
            foreach ((string slot, JsonNode? v) in imp ?? [])
            {
                if (cy + Line(TMin) > b.End.Y) break;
                string nm = MockData.S(v);
                float sw = Ui.Text(c, new Vector2(cx, cy), slot, TMin, Ui.Txt, Ui.Bold) + S2;
                Ui.Text(c, new Vector2(cx + sw, cy), nm.Length > 0 ? nm : "empty", TMin, nm.Length > 0 ? Ui.Txt : Ui.Txt2, null, cw - sw);
                cy += Line(TMin) + (bp.Large ? S2 : 0);
            }
            if (bp.Large)
            {
                cy += S3;
                foreach (JsonArrayRow s in Rows($"strains.{bp.P}").Take(4))
                {
                    if (cy + IconMin > b.End.Y) break;
                    float mw = StrainMark(c, s[0], int.Parse(s[1]), s[2] == "true", new Vector2(cx, cy), IconMin) + S2;
                    Ui.Text(c, new Vector2(cx + mw, cy), s[2] == "true" ? $"{s[0]} {s[1]} · set ON" : $"{s[0]} {s[1]}", TMin, Ui.Txt, null, cw - mw);
                    cy += IconMin + S1;
                }
                if (cy + Line(TMin) <= b.End.Y) TextBlock(c, new Rect2(cx, cy, cw, MathF.Min(Line(TMin) * 2, b.End.Y - cy)), "Serums: " + string.Join(" · ", D.Strs("serums")), TMin, Ui.Txt2);
            }
        }
        else
        {
            foreach (JsonNode line in pg?["lines"]?.AsArray().Where(l => l != null).Select(l => l!) ?? [])
            {
                string t = MockData.S(line);
                if (y + Line(TMin) > b.End.Y) break;
                if (kind == 2 && t.Contains(" · "))
                {
                    // A stat with its sources: the value left, the sources right (text.2), a rule under the row.
                    string[] parts = t.Split(" · ", 2);
                    float sw = MathF.Min(Ui.Width(parts[1], TMin), w * 0.6f);
                    Ui.Text(c, new Vector2(x, y), parts[0], TMin, Ui.Txt, Ui.Bold, w - sw - S2);
                    Ui.Text(c, new Vector2(x + w - sw, y), parts[1], TMin, Ui.Txt2, null, sw, HorizontalAlignment.Right);
                    c.DrawLine(new Vector2(x, y + Line(TMin) + 1), new Vector2(x + w, y + Line(TMin) + 1), Ui.LineSep, 1);
                    y += Line(TMin) + S1;
                    continue;
                }
                y += TextBlock(c, new Rect2(x, y, w, MathF.Min(Line(TMin) * 2, b.End.Y - y)), t, bp.Large ? TBody : TMin, Ui.Txt) + 2;
            }
        }
        Hints(c, bp, [("B", "Back"), ("LB", ""), ("RB", "Page")]);
    }

    // ------------------------------------------------------------------ §5.3 TRADE

    private void TradePage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "TRADE", new BreakOpts(Exchange: true, TwoTabRows: sub == 1, BannerOf: p => p == 2));
        foreach (BreakPanel bp in panels) TradeSection(c, bp);
    }

    private void TradeSection(UiCanvas c, BreakPanel bp)
    {
        Rect2 s = bp.Section;
        int p = bp.P;
        float x = s.Position.X, w = s.Size.X, y = s.Position.Y;
        // Action cards (GAP: Card(Action)): GIFT ◎ · POOL A BUY · PASS A WEAPON; blocked = reason as the last line.
        float ch = bp.Small ? 96 : 140;
        Rect2[] cols = CardRow(new Rect2(x, y, w, ch), 3, ch, S2);
        List<JsonArrayRow> cards = Rows("trade.cards");
        bool label = ch >= Line(TMin) * 3 + Line(TLabel) + S2;
        for (int i = 0; i < 3; i++)
        {
            // The label row only where it leaves room for two text lines; the dashed frame still marks the gap.
            Rect2 a = label ? Gap(c, cols[i], "Card(Action)") : new Rect2(cols[i].Position + new Vector2(S2, S1), cols[i].Size - new Vector2(2 * S2, 2 * S1));
            if (!label) Dashed(c, cols[i], GapLine);
            if (p == 0 && i == 2) FocusFrame(c, cols[i]);
            Ui.Text(c, a.Position, cards[i][0], TLabel, Ui.Txt, Ui.Bold, a.Size.X);
            bool blocked = p == 3 && i < 2;
            string last = blocked ? D.S(label ? "trade.blocked" : "trade.blockedShort") : cards[i][label ? 1 : 2];
            if (a.Size.Y >= Line(TLabel) + Line(TMin)) TextBlock(c, new Rect2(a.Position.X, a.Position.Y + Line(TLabel), a.Size.X, a.Size.Y - Line(TLabel)), last, TMin, blocked ? Ui.Txt : Ui.Txt2);
        }
        y += ch + S2;
        float rh = MathF.Max(32, Line(TMin) + 10);
        if (p == 1)
        {
            var row = new Rect2(x, y, w, rh);
            string pool = Ui.Fits(D.S("trade.pool"), TLabel, w * 0.6f - 2 * S3, Ui.Bold) ? D.S("trade.pool") : D.S("trade.poolShort");
            ListRow(c, row, pool, "Ⓧ Cancel");
            Meter(c, new Rect2(x + 2, row.End.Y - 4, (w - 4) * 0.55f, 3), 0.55f, Ui.Txt2);
            y += rh + S1;
        }
        if (y + Line(TMin) <= s.End.Y) Ui.Text(c, new Vector2(x, y), D.S("trade.summary"), TMin, Ui.Txt2, null, w);
        if (bp.Banner is Rect2 br) RequestBanner(c, br, p);
        if (p == 0) { Composer(c, bp); return; }
        Hints(c, bp, SectionHints(bp, "TRADE"));
    }

    /// <summary>The request banner (GAP: Banner with inline actions, expiry bar and "1 of n"; today's Banner is text only).</summary>
    private void RequestBanner(UiCanvas c, Rect2 r, int p)
    {
        float bw = Ui.ButtonWidth("A", Kb(p), (int)IconMin) + Ui.ButtonWidth("X", Kb(p), (int)IconMin);
        float aw = Ui.Width("Take", TMin) + Ui.Width("No", TMin) + Ui.Width("1 of 2", TMin, Ui.Bold) + bw + S2 * 5;
        float textRoom = r.Size.X - aw - S2 * 4 - IconMin;
        string text = Ui.Fits(D.S("trade.banner"), TMin, textRoom, Ui.Bold) ? D.S("trade.banner") : D.S("trade.bannerShort");
        Ui.Box(c, r, Ui.SlotBg, Ui.PlayerColor(p), FrameW, RSm);
        Banner(c, new Rect2(r.Position, new Vector2(r.Size.X - aw - S2, r.Size.Y)), text, Ui.PlayerColor(p), G.Link);
        float ax = r.End.X - aw - S1;
        float mid = r.Position.Y + (r.Size.Y - IconMin) / 2;
        ax += Ui.Button(c, new Vector2(ax, mid), "A", Kb(p), (int)IconMin) + S1;
        ax += Ui.TextMid(c, new Vector2(ax, r.Position.Y), r.Size.Y, "Take", TMin, Ui.Txt) + S2;
        ax += Ui.Button(c, new Vector2(ax, mid), "X", Kb(p), (int)IconMin) + S1;
        ax += Ui.TextMid(c, new Vector2(ax, r.Position.Y), r.Size.Y, "No", TMin, Ui.Txt) + S2;
        Ui.TextMid(c, new Vector2(ax, r.Position.Y), r.Size.Y, "1 of 2", TMin, Ui.Txt2, Ui.Bold);
        c.DrawRect(new Rect2(r.Position.X + 2, r.End.Y - 4, (r.Size.X - 4) * 0.7f, 2), Ui.Txt2);
        Dashed(c, r.Grow(2), GapLine);
    }

    /// <summary>P1's Pass a weapon composer: steppers for the weapon and the receiver, fee and result lines.</summary>
    private void Composer(UiCanvas c, BreakPanel bp)
    {
        Rect2 f = bp.Frame;
        var r = new Rect2(f.Position + new Vector2(8, FrameHeader + 4), new Vector2(MathF.Min(f.Size.X - 16, bp.Large ? 800 : 9999), bp.Hints.Position.Y - f.Position.Y - FrameHeader - 8));
        Rect2 b = Modal(c, r, D.S("trade.composer.title"), 0, 1, false);
        float x = b.Position.X, w = b.Size.X, y = b.Position.Y, sh = StepperH;
        Stepper(c, new Rect2(x, y, w, sh), "Weapon", bp.Small ? "Mines T1" : D.S("trade.composer.weapon"), StepperState.Focus);
        y += sh + S1;
        if (y + sh <= b.End.Y) { Stepper(c, new Rect2(x, y, w, sh), "To", D.S("trade.composer.to"), StepperState.Wrap); y += sh + S1; }
        if (y + Line(TMin) <= b.End.Y) { Ui.Text(c, new Vector2(x, y), D.S("trade.composer.fee"), TMin, Ui.Txt, Ui.Bold, w); y += Line(TMin); }
        if (y + Line(TMin) <= b.End.Y) Ui.Text(c, new Vector2(x, y), D.S("trade.composer.result"), TMin, Ui.Txt2, null, w);
        Hints(c, bp, [("A", "Send"), ("B", "Back"), ("X", "All ↔ min")]);
    }

    // ------------------------------------------------------------------ §5.4 READY

    private void ReadyPage(UiCanvas c, int sub, int n)
    {
        bool[] ready = n == 4 ? [true, true, false, true] : [false, false, false, false];
        var o = new BreakOpts(Exchange: n > 1, Ready: ready, Strip: n == 4 ? D.S("ready.waiting") : "",
            SectionOf: p => n == 4 && p == 0 ? "SHOP" : "READY",
            StateOf: p => n == 4 ? (p == 2 ? FrameState.Nudged : FrameState.Ready) : FrameState.Active,
            BannerOf: p => n == 4 && p == 2);
        List<BreakPanel> panels = BreakFrame(c, n, "READY", o);
        foreach (BreakPanel bp in panels)
        {
            if (n == 4 && bp.P == 0) { ShopSection(c, bp); continue; } // ready, still shopping (G05)
            bool isReady = n == 4 && bp.P != 2;
            ReadySection(c, bp, isReady, sub == 1);
            if (bp.Banner is Rect2 br) Banner(c, br, D.S("ready.nudge"), Ui.PlayerColor(bp.P));
        }
    }

    private void ReadySection(UiCanvas c, BreakPanel bp, bool isReady, bool optionA)
    {
        Rect2 s = bp.Section;
        float x = s.Position.X, w = bp.Large ? 800 : s.Size.X, y = s.Position.Y;
        float bh = bp.Large ? 96 : MathF.Max(48, Line(TLabel) + 16);
        var btn = new Rect2(x, y, w, bh);
        Ui.Box(c, btn, Ui.ButtonBg, isReady ? Ui.LineIdle : Ui.Focus, isReady ? Hair : FocusW, RMd);
        string label = isReady ? "✔ READY · Ⓑ not ready" : "READY";
        Ui.TextMid(c, btn.Position, bh, label, bp.Large ? TTitle : TLabel, Ui.Txt, Ui.Bold, w, HorizontalAlignment.Center);
        y += bh + (bp.Large ? 16 : S2);
        if (!isReady)
        {
            if (optionA)
                Ui.Text(c, new Vector2(x, y), D.S("ready.summary"), bp.Large ? TBody : TMin, Ui.Txt2, null, w);
            else
            {
                float rh = bp.Large ? MathF.Max(44, Line(TLabel) + 12) : MathF.Max(30, Line(TMin) + 6);
                foreach (JsonArrayRow row in Rows("ready.checklist"))
                {
                    if (y + rh > s.End.Y + 0.5f) break;
                    if (bp.Large) ListRow(c, new Rect2(x, y, w, rh), "⚠ " + row[0], "→ " + row[1]);
                    else
                    {
                        Ui.Box(c, new Rect2(x, y, w, rh), Ui.ButtonBg, Ui.LineIdle, Hair, RSm);
                        string target = "→ " + row[1];
                        float tw = Ui.Width(target, TMin, Ui.Bold);
                        Ui.TextMid(c, new Vector2(x + S2, y), rh, row[0], TMin, Ui.Txt, null, w - tw - S2 * 3);
                        Ui.TextMid(c, new Vector2(x + w - tw - S2, y), rh, target, TMin, Ui.Txt2, Ui.Bold);
                    }
                    y += rh + S1;
                }
            }
        }
        else Ui.Text(c, new Vector2(x, y), "Waiting on the team. Ⓑ to change something.", bp.Large ? TBody : TMin, Ui.Txt2, null, w);
        Hints(c, bp, isReady ? [("B", "Not ready"), ("Y", "Breakdown"), ("LB", ""), ("RB", "Tabs")] : SectionHints(bp, "READY"));
    }

    // ------------------------------------------------------------------ §5.5 PREP

    private void PrepPage(UiCanvas c, int sub, int n)
    {
        List<BreakPanel> panels = BreakFrame(c, n, "PICKS", new BreakOpts(Prep: true, Strip: D.S("prep.line")));
        foreach (BreakPanel bp in panels)
        {
            Rect2 s = bp.Section;
            List<JsonArrayRow> cards = Rows("prep.cards");
            float h = CardH(bp, 260);
            Rect2[] cols = CardRow(new Rect2(s.Position, new Vector2(bp.Large ? 3 * 252 + 24 : s.Size.X, h)), 3, h);
            for (int i = 0; i < 3; i++)
                Card(c, cols[i], CardKind.Implant, i == bp.P % 3 ? CardState.Focus : CardState.None, cards[i][0], 0, nameLines: bp.Small ? 1 : 2,
                    value: cards[i][1].Split(" · ")[0], detail: cards[i][1]);
            float y = s.Position.Y + h + (bp.Large ? 16 : S1);
            if (bp.Large) { Caps(c, new Vector2(s.Position.X, y), D.S("prep.label"), s.Size.X); TextBlock(c, new Rect2(s.Position.X, y + Line(TMin) + S1, s.Size.X, Line(TBody) * 2), "Pick your starting implant. SHOP and BUILD open after W1.", TBody, Ui.Txt); }
            else Ui.Text(c, new Vector2(s.Position.X, y + S1), D.S("prep.label"), TMin, Ui.Txt, Ui.Bold, s.Size.X);
            Hints(c, bp, [("A", "Pick"), ("Y", "Details"), ("LB", ""), ("RB", "Tabs")]);
        }
    }
}
