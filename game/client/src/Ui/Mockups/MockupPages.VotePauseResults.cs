using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Client.Ui.Kit;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §6 the choice-point vote, §7 pause / disconnect / playtest cards, §8 results.
public sealed partial class MockupPages
{
    /// <summary>Corner ticks (design-system §4) around a shared surface (C1 (a): shared frames only).</summary>
    private static void Ticks(CanvasItem c, Rect2 r, Color col)
    {
        float k = 8, o = 3;
        Vector2[] corners = [r.Position + new Vector2(-o, -o), new Vector2(r.End.X + o, r.Position.Y - o), new Vector2(r.Position.X - o, r.End.Y + o), r.End + new Vector2(o, o)];
        int[] sx = [1, -1, 1, -1], sy = [1, 1, -1, -1];
        for (int i = 0; i < 4; i++)
        {
            c.DrawLine(corners[i], corners[i] + new Vector2(k * sx[i], 0), col, 1);
            c.DrawLine(corners[i], corners[i] + new Vector2(0, k * sy[i]), col, 1);
        }
    }

    // ------------------------------------------------------------------ §6 vote

    private void VotePage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, true);
        bool last = sub == 1;
        // Top strip: title and timer only; who voted for what is on the cards and in the player row.
        float th = MathF.Max(56, Line(TTitle) + 8);
        Ui.TextMid(c, new Vector2(X0, Top), th, D.S(last ? "vote.lastCall.title" : "vote.title"), TTitle, Ui.Txt, Ui.Bold, 700);
        if (n > 1)
        {
            string timer = D.S(last ? "vote.lastCall.timer" : "vote.timer");
            float tw = Ui.Width(timer, TNum, Ui.Bold);
            Ui.TextMid(c, new Vector2(X1 - tw, Top), th, timer, TNum, Ui.Txt, Ui.Bold);
            Meter(c, new Rect2(X1 - tw - S2 - 120, Top + th / 2 - 4, 120, 8), last ? 0.25f : 0.45f, Ui.Txt);
        }
        // The board: 3 branch cards (the Card(Branch) gap) with the votes band (the VotesBand gap) and the brackets.
        float cardW = 360, gap = 24, x0 = (Ui.W - 3 * cardW - 2 * gap) / 2, y0 = 104, y1 = n == 1 ? 680 : 600;
        var board = new Rect2(x0 - 12, y0 - 12, 3 * cardW + 2 * gap + 24, y1 - y0 + 24);
        Ticks(c, board, Ui.Txt2);
        List<JsonNode> br = D.A("vote.branches");
        int[] votes = n == 1 ? [0] : [0, last ? 1 : -1, 0, -1];
        int[] looking = n == 1 ? [0] : [0, 1, 0, -1];
        for (int i = 0; i < 3; i++)
        {
            bool lifted = looking.Contains(i);
            var r = new Rect2(x0 + i * (cardW + gap), y0 - (lifted ? 8 : 0), cardW, y1 - y0);
            Ui.Box(c, r, Ui.Card, n == 1 && i == 0 ? Ui.Focus : Ui.CardLine, n == 1 && i == 0 ? FocusW : Hair, RMd);
            BranchCard(c, new Rect2(r.Position + new Vector2(S4, S4), r.Size - new Vector2(2 * S4, 2 * S4)), br[i]);
            // Votes band.
            float bh = MathF.Max(48, Line(TMin) + 24);
            var band = new Rect2(r.Position.X + 8, r.End.Y - bh - 8, r.Size.X - 16, bh);
            Ui.Box(c, band, Ui.SlotBg, null, 0, RSm);
            float px = band.Position.X + S2;
            for (int p = 0; p < n; p++)
                if (votes[p] == i) { Ui.Draw(c, Ui.Shape(p), new Vector2(px, band.Position.Y + (bh - 32) / 2), 32, Ui.PlayerColor(p)); px += 32 + S1; }
            string lead = n == 1 ? (i == 0 ? "✓ YOUR VOTE" : "") : i == 0 ? "▸ LEADING" : "";
            if (lead.Length > 0) Ui.TextMid(c, new Vector2(px + S2, band.Position.Y), bh, lead, TMin, Ui.Txt, Ui.Bold, band.End.X - px - S3);
            for (int p = 0; p < n; p++) if (looking[p] == i) Bracket(c, r, p);
        }
        if (n == 1)
        {
            HintRow(c, [("A", "Move vote"), ("B", "Clear")], false); // P1 has voted here
            return;
        }
        // Player row: 4 × 295 × 136 at the select column x.
        List<string> states = D.Strs(last ? "vote.lastCall.states" : "vote.states");
        for (int p = 0; p < 4; p++)
        {
            Rect2 b = PlayerFrame(c, Column(p, 640, Bottom), p, last && p == 3 ? FrameState.Nudged : FrameState.Active, "", T, Kb(p));
            Ui.Text(c, b.Position, states[p], TBody, Ui.Txt, Ui.Bold, b.Size.X);
            HintBar(c, new Rect2(b.Position.X, b.End.Y - HintH, b.Size.X, HintH), votes[p] >= 0 ? [("A", "Move vote"), ("B", "Clear")] : [("A", "Vote"), ("B", "Later")], Kb(p));
        }
    }

    /// <summary>A branch: wave, goal, modifier (if any), reward and what it does. The limits show in Pause › THIS WAVE once the wave starts.</summary>
    private static void BranchCard(CanvasItem c, Rect2 a, JsonNode b)
    {
        float x = a.Position.X, w = a.Size.X, y = a.Position.Y;
        Ui.Text(c, new Vector2(x, y), $"{MockData.S(b["glyph"])} {MockData.S(b["type"])}", TNum, Ui.Txt, Ui.Bold, w);
        y += Line(TNum) + S2;
        y += TextBlock(c, new Rect2(x, y, w, Line(TBody) * 2), MockData.S(b["goal"]), TBody, Ui.Txt) + S3;
        if (MockData.S(b["modifier"]) is { Length: > 0 } mod) Chip(c, new Vector2(x, y), ChipKind.Status, mod, maxW: w);
        y += ChipH + S5; // the reward starts on the same line of every card, chip or not
        Ui.Text(c, new Vector2(x, y), MockData.S(b["reward"]), TLabel, Ui.Txt, Ui.Bold, w);
        y += Line(TLabel) + S2;
        TextBlock(c, new Rect2(x, y, w, Line(TBody) * 3), MockData.S(b["text"]), TBody, Ui.Txt2);
    }

    // ------------------------------------------------------------------ §7 pause

    private int Opener(int n) => n == 1 ? 0 : 1;

    private void PausePage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, false);
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        int op = Opener(n);
        // C4 (b): the wide card with the THIS WAVE pane; at 130% it grows to y 24–776 (pause-menu §9).
        var card = Big ? new Rect2(160, 24, 960, 752) : new Rect2(160, 64, 960, 672);
        Ui.Box(c, card, Ui.ModalBg, Ui.PlayerColor(op), FocusW, RLg);
        Ticks(c, card, Ui.Txt2);
        float x = card.Position.X + 32, y = card.Position.Y + 24, w = card.Size.X - 64;
        float th = Line(TTitle);
        Ui.Text(c, new Vector2(x, y), "PAUSED", TTitle, Ui.Txt, Ui.Bold, 300);
        string by = $"by {(op == 0 ? "●" : "▲")} P{op + 1}";
        float bw = Ui.Width(by, TBody, Ui.Bold);
        Ui.Text(c, new Vector2(x + w - bw, y + (th - Line(TBody)) / 2), by, TBody, Ui.Txt, Ui.Bold);
        Ui.Text(c, new Vector2(x + 180, y + (th - Line(TMin)) / 2), D.S("run.line"), TMin, Ui.Txt2, null, w - 180 - bw - S4);
        y += th + S4;
        // Rows (x 192–592): RESUME · BUILDS · NOTE (TEMP) · HELP · SETTINGS · PLAYERS (2P+) · rule · RESTART · ABANDON.
        List<string> rows = D.Strs("pause.rows").Where(r => n > 1 || r != "PLAYERS").ToList();
        float rh = MathF.Max(48, Line(TLabel) + 16), pitch = rh + 8, ry = y;
        float rowsW = 400;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] == "RESTART RUN") { c.DrawLine(new Vector2(x, ry + 4), new Vector2(x + rowsW, ry + 4), Ui.Rule, 1); ry += 16; }
            var r = new Rect2(x, ry, rowsW, rh);
            ListRow(c, r, rows[i], focus: i == 0);
            if (i == 0) Ui.Draw(c, Ui.Shape(op), r.Position - new Vector2(IconMin * 0.5f, IconMin * 0.5f), IconMin, Ui.PlayerColor(op));
            if (rows[i] == "NOTE") Chip(c, new Vector2(r.End.X - S3 - ChipWidth("TEMP"), r.Position.Y + (rh - ChipH) / 2), ChipKind.Status, "TEMP");
            ry += pitch;
        }
        // THIS WAVE pane (x 624–1088).
        var pane = new Rect2(x + rowsW + 32, y, card.End.X - 32 - (x + rowsW + 32), ry - y - 8);
        Ui.Box(c, pane, Ui.Panel, Ui.LineFrame, Hair, RMd);
        float px = pane.Position.X + S4, pw = pane.Size.X - 2 * S4, py = pane.Position.Y + S3;
        py += Caps(c, new Vector2(px, py), "THIS WAVE", pw) + S1;
        List<string> wave = D.Strs("pause.wave");
        for (int i = 0; i < wave.Count; i++)
        {
            float lh = Line(i == 0 ? TBody : TMin) * 2;
            if (py + Line(TMin) > pane.End.Y - Line(TMin) - S3) { Ui.Text(c, new Vector2(px, pane.End.Y - Line(TMin) - S2), "Ⓨ More (page 2)", TMin, Ui.Txt2, Ui.Bold, pw); break; }
            py += TextBlock(c, new Rect2(px, py, pw, MathF.Min(lh, pane.End.Y - py)), wave[i], i == 0 ? TBody : TMin, i == 0 ? Ui.Txt : Ui.Txt2) + S2;
        }
        // No help line: only NOTE, RESTART and ABANDON have one, and the focus is on RESUME.
        HintRow(c, [("A", "Select"), ("B", "Resume"), ("View", "Tips")], Kb(op), x, x + w, card.End.Y - 16);
    }

    private void PauseBuildsPage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, false);
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        if (n == 1)
        {
            // 1P: the break's sheet with the header's height added; its title has the name.
            BreakdownWide(c, Solid(c, new Rect2(X0, Top, X1 - X0, Bottom - HintH - S3 - Top)), 0, "strain:Cryo");
            HintRow(c, [("B", "Back")], Kb(0));
            return;
        }
        QuadrantLayout q = Quad(n);
        (BdPage Page, string Focus)[] pages = [(BdPage.Body, "strain:Cryo"), (BdPage.Body, "strain:Myo"), (BdPage.Weapons, "weapon:0")];
        for (int p = 0; p < n; p++)
        {
            Rect2 fr = R(q.Panels[p].Rect);
            bool gone = n == 4 && p == 3;
            Rect2 body = PlayerFrame(c, fr, p, gone ? FrameState.Disconnected : FrameState.Active, Name(p), T, Kb(p), words: gone ? D.S("pause.gone") : null);
            if (gone) continue;
            var h = new Rect2(body.Position.X, body.End.Y - HintH, body.Size.X, HintH);
            Vector2 at = fr.Position + new Vector2(8, FrameHeader + 4);
            var at2 = new Rect2(at, new Vector2(fr.Size.X - 16, h.Position.Y - S1 - at.Y));
            if (n == 2)
            {
                // At 130% the stats are a second page: P1 is on it, so both show.
                bool stats = Big && p == 0, paged = BreakdownHalf(c, at2, p, stats ? "stat:Max HP" : pages[p].Focus, stats);
                HintBar(c, h, paged ? [("B", "Back"), ("LB", ""), ("RB", "Page")] : [("B", "Back")], Kb(p));
                continue;
            }
            bool more = BreakdownQuad(c, at2, p, pages[p].Page, pages[p].Focus);
            HintBar(c, h, more ? [("B", "Back"), ("Y", "More"), ("LB", ""), ("RB", "Page")] : [("B", "Back"), ("LB", ""), ("RB", "Page")], Kb(p));
        }
        if (q.Strip is RectF s)
        {
            Ui.Box(c, R(s), Ui.Strip, Ui.LineFrame, Hair, RSm);
            Ui.TextMid(c, R(s).Position, s.H, D.S("pause.builds"), TMin, Ui.Txt, Ui.Bold, s.W, HorizontalAlignment.Center);
        }
    }

    /// <summary>Draw a page as the backdrop under a scrim and a modal, with the fit probe off (what's behind the scrim isn't read).</summary>
    private static void Behind(Action draw)
    {
        FitProbe? probe = Ui.Probe;
        Ui.Probe = null;
        try { draw(); }
        finally { Ui.Probe = probe; }
    }

    private void PauseConfirmPage(UiCanvas c, int sub, int n)
    {
        Behind(() => PausePage(c, 0, n));
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        int op = Opener(n);
        var r = new Rect2(320, 216, 640, 368);
        Rect2 b = Modal(c, r, D.S("pause.confirm.title"), 0, 1, true);
        Ticks(c, r, Ui.Txt2);
        float y = b.Position.Y, hold = MathF.Max(56, HoldH);
        y += TextBlock(c, new Rect2(b.Position.X, y, b.Size.X, Line(TBody) * 3), D.S("pause.confirm.body"), TBody, Ui.Txt) + S3;
        string status = n == 1 ? "● P1: abandoning in 2 · Ⓑ cancels" : D.S("pause.confirm.status");
        HoldButton(c, new Rect2(b.Position.X, b.End.Y - hold - Line(TMin) - S2, b.Size.X, hold), "Abandon run", 0.6f, false, true, true, Kb(op));
        Ui.Text(c, new Vector2(b.Position.X, b.End.Y - Line(TMin)), status, TMin, Ui.Txt2, Ui.Bold, b.Size.X);
    }

    private void DisconnectPage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, false);
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        int who = n == 1 ? 0 : 1;
        var r = new Rect2(290, 232, 700, 336);
        Ui.Box(c, r, Ui.ModalBg, Ui.Txt2, FrameW, RLg);
        Ticks(c, r, Ui.Txt2);
        Hazard(c, new Rect2(r.Position + new Vector2(FrameW, FrameW), new Vector2(r.Size.X - 2 * FrameW, 12)));
        float x = r.Position.X + 32, w = r.Size.X - 64, y = r.Position.Y + 32;
        Ui.Draw(c, Ui.Shape(who), new Vector2(x, y), 44, Ui.PlayerColor(who));
        Ui.Text(c, new Vector2(x + 44 + S3, y + (44 - Line(TNum)) / 2), D.S("pause.disconnect.title"), TNum, Ui.Txt, Ui.Bold, w - 44 - S3);
        y += 44 + S4;
        string body = n == 1 ? "● P1's controller dropped. Reconnect it to carry on: the game waits." : D.S("pause.disconnect.body");
        y += TextBlock(c, new Rect2(x, y, w, Line(TBody) * 3), body, TBody, Ui.Txt) + S3;
        float hold = MathF.Max(56, HoldH);
        if (n > 1) HoldButton(c, new Rect2(x, r.End.Y - 24 - hold, w, hold), D.S("pause.disconnect.hold"), 0f, false, true, false, false);
        else Ui.Text(c, new Vector2(x, r.End.Y - 24 - Line(TMin)), "Any other device can open the pause menu meanwhile.", TMin, Ui.Txt2, null, w);
    }

    private void PlaytestNotePage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, false);
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        int op = Opener(n);
        if (sub == 0)
        {
            var r = new Rect2(240, 96, 800, 608);
            Rect2 b = Modal(c, r, D.S("pause.note.title") + (n > 1 ? " · by ▲ P2" : ""), 0, 1, true);
            float x = b.Position.X, w = b.Size.X, y = b.Position.Y;
            y += Caps(c, new Vector2(x, y), "TAGS", w) + S1;
            float cx = x;
            foreach (string t in D.Strs("pause.note.tags")) { cx += Chip(c, new Vector2(cx, y), t == "UI" ? ChipKind.Count : ChipKind.Status, t) + S2; }
            y += ChipH + S4;
            Stepper(c, new Rect2(x, y, w, StepperH), "Fun right now", "★★★☆☆", StepperState.Normal);
            y += StepperH + S3;
            var field = new Rect2(x, y, w, MathF.Max(Line(TBody) * 3 + 16, b.End.Y - y - HintH - S4 - Line(TMin) - S2));
            Ui.Box(c, field, Ui.SlotBg, Ui.Focus, FocusW, RSm);
            TextBlock(c, field.Grow(-S2), D.S("pause.note.text"), TBody, Ui.Txt);
            Ui.Text(c, new Vector2(x, field.End.Y + S1), "Saved with a screenshot and the run context (wave, build, seed).", TMin, Ui.Txt2, null, w);
            HintBar(c, new Rect2(x, b.End.Y - HintH, w, HintH), [("A", "Type"), ("X", "Tag"), ("Y", "Save"), ("B", "Cancel")], Kb(op));
            return;
        }
        // Pulse survey: one column per player.
        var sr = new Rect2(80, 120, 1120, 560);
        Rect2 sb = Modal(c, sr, D.S("pause.survey.title"), 0, 1, true);
        Rect2[] cols = [.. QuadrantSolver.Columns(new RectF(sb.Position.X, sb.Position.Y, sb.Size.X, sb.Size.Y), Math.Max(1, n), S3).Select(R)];
        List<string> qs = D.Strs("pause.survey.q");
        for (int p = 0; p < n; p++)
        {
            Rect2 col = cols[p];
            Rect2 body = PlayerFrame(c, col, p, p == 0 ? FrameState.Ready : FrameState.Active, Short(p), T, Kb(p));
            float y = body.Position.Y;
            for (int i = 0; i < qs.Count && y + StepperH <= body.End.Y - HintH; i++)
            {
                Stepper(c, new Rect2(body.Position.X, y, body.Size.X, StepperH), qs[i], p == 0 || i == 0 ? "4 / 5" : "—", i == 0 && p == 1 ? StepperState.Focus : StepperState.Normal);
                y += StepperH + S2;
            }
            HintBar(c, new Rect2(body.Position.X, body.End.Y - HintH, body.Size.X, HintH), p == 0 ? [("B", "Change")] : [("A", "Send"), ("LS", "Rate")], Kb(p));
        }
    }

    // ------------------------------------------------------------------ §8 results

    private void ResultsPage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        bool loss = sub == 1;
        // Header: outcome + run track (the RunTrack gap).
        string head = loss ? D.S("results.loss") : D.S("results.win");
        Ui.Text(c, new Vector2(X0, Top), head, TTitle, Ui.Txt, Ui.Bold, X1 - X0);
        float ty = Top + Line(TTitle) + S1;
        float trackH = MathF.Max(36, Line(TMin) + 10);
        var tr = new Rect2(X0, ty, X1 - X0, trackH);
        float tx = tr.Position.X, rowY = ty;
        foreach (JsonArrayRow e in Rows(loss ? "results.trackLoss" : "results.track"))
        {
            string s = $"{e[0]} {e[1]}{e[2]}".Trim();
            float w = Ui.Width(s, TMin, Ui.Bold) + S5;
            if (tx + w - S5 > tr.End.X) { tx = tr.Position.X; rowY += Line(TMin); } // wraps to 2 rows at 130% (§8 risk)
            Ui.TextMid(c, new Vector2(tx, rowY), trackH, s, TMin, e[2] == "✗" ? Ui.Txt2 : Ui.Txt, Ui.Bold);
            tx += w;
        }
        float bodyTop = MathF.Max(124, rowY + trackH + S3);
        float exitY = 688;
        if (n == 1) ResultsSolo(c, bodyTop, exitY - S4);
        else ResultsTeam(c, bodyTop, exitY - S4, loss);
        // Exit bar: RETRY · CHARACTER SELECT · MENU (shared focus with the last mover's shape).
        List<string> exits = D.Strs("results.exit");
        float bh = MathF.Max(56, Line(TLabel) + 20);
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect2(X0 + i * 422, exitY, 360, bh);
            bool off = loss && i == 0;
            ListRow(c, r, exits[i], focus: off ? false : i == (loss ? 1 : 0), disabled: off, reason: off ? "◆ P4 left" : "");
            if (!off && i == (loss ? 1 : 0)) Ui.Draw(c, Ui.Shape(n == 1 ? 0 : 2), r.Position - new Vector2(IconMin * 0.5f, IconMin * 0.5f), IconMin, Ui.PlayerColor(n == 1 ? 0 : 2));
        }
        HintRow(c, n == 1 ? [("A", "Select"), ("Y", "Build"), ("X", "Research")] : [("A", "Select")], false, bottom: 792);
    }

    private void ResultsSolo(UiCanvas c, float top, float bottom)
    {
        // Build (x 38–806): the weapons and strain rings; implants, serums and items are behind Ⓨ Build.
        float x = X0, w = 768, y = top;
        y += Caps(c, new Vector2(x, y), "Your build", w) + S2;
        float tw = (w - S2) / 2, th = MathF.Max(92, TileMin(tw).Y);
        ResultTiles(c, 0, new Vector2(x, y), tw, th, S2);
        y += 2 * th + S2 + S4;
        foreach (JsonArrayRow s in Rows("strains.0")) x += StrainMark(c, s[0], int.Parse(s[1]), false, new Vector2(x, y), IconCard) + S5;
        // Research (x 830–1242) and three run stats; the lines behind them are Ⓧ Research and page 2 of Ⓨ Build.
        float rx = 830, rw = X1 - 830, ry = top;
        Chip(c, new Vector2(rx, ry), ChipKind.Research, "RESEARCH DATA", G.Chip);
        ry += ChipH + S1;
        Ui.Text(c, new Vector2(rx, ry), D.S("results.researchTotal"), TDisplay, Ui.Txt, Ui.Bold, rw);
        ry += Line(TDisplay) + S1;
        ry += TextBlock(c, new Rect2(rx, ry, rw, Line(TMin) * 2), D.S("results.next"), TMin, Ui.Txt, Ui.Bold) + S2;
        ry += TextBlock(c, new Rect2(rx, ry, rw, Line(TMin) * 2), D.S("results.challenge"), TMin, Ui.Txt) + S5;
        List<JsonArrayRow> stats = [.. Rows("results.stats").Take(3)];
        var box = new Rect2(rx, ry, rw, (Line(TMin) + S1) * (stats.Count + 1) + S3 * 2);
        Ui.Box(c, box, Ui.Panel, Ui.LineFrame, Hair, RMd);
        float yy = box.Position.Y + S3, bx = rx + S3, bw = rw - 2 * S3;
        yy += Caps(c, new Vector2(bx, yy), "Run stats", bw) + S1;
        foreach (JsonArrayRow s in stats)
        {
            Ui.Text(c, new Vector2(bx, yy), s[0], TMin, Ui.Txt2, null, bw - 140);
            Ui.Text(c, new Vector2(bx, yy), s[1], TMin, Ui.Txt, Ui.Bold, bw, HorizontalAlignment.Right);
            yy += Line(TMin) + S1;
        }
    }

    /// <summary>A player's weapons as tiles, 2 × 2; a slot they didn't fill draws nothing.</summary>
    private void ResultTiles(UiCanvas c, int p, Vector2 at, float tw, float th, float gap)
    {
        List<JsonNode> ws = D.A($"weapons.{p}");
        for (int i = 0; i < ws.Count; i++)
        {
            var r = new Rect2(at + new Vector2((i % 2) * (tw + gap), (i / 2) * (th + gap)), new Vector2(tw, th));
            JsonNode w = ws[i];
            // The full name where it fits, else the short one; the element mark at the right of the tier row, so it never takes the name's room.
            string full = MockData.S(w["name"]), nm = MockData.S(w["short"]);
            float room = tw - 2 * S2 - IconMin - S1;
            bool evolved = MockData.B(w["evolved"]);
            Tile(c, r, TileState.Filled, Ui.Fits(full, TLabel, room, Ui.Bold) ? full : FitName(nm, room, TLabel, Ui.Bold), Mode(MockData.S(w["mode"])), MockData.I(w["tier"]), evolved);
            if (evolved) Ui.Frame(c, r.Grow(-3), Ui.Txt2, 1, RSm);
            if (ElementTag(w) is string el) ElementMark(c, el, new Vector2(r.End.X - S2 - IconMin, r.Position.Y + S2 + Line(TLabel) + S1 + (Line(TMin) - IconMin) / 2), IconMin, MockData.B(w["filled"]));
        }
    }

    private void ResultsTeam(UiCanvas c, float top, float bottom, bool loss)
    {
        // Research band (2 rows), then 4 columns with frozen builds.
        float bandH = MathF.Max(Line(TMin) * 2 + S3, 68);
        var band = new Rect2(X0, top, X1 - X0, bandH);
        Ui.Box(c, band, Ui.Strip, Ui.LineFrame, Hair, RSm);
        float cw = Chip(c, new Vector2(X0 + S3, top + (bandH - ChipH) / 2), ChipKind.Research, D.S(loss ? "results.researchLoss" : "results.researchTotal"), G.Chip);
        float bx = X0 + S3 + cw + S4, by = top + (bandH - Line(TMin) * 2) / 2;
        Ui.Text(c, new Vector2(bx, by), D.S(loss ? "results.kept" : "results.next"), TMin, Ui.Txt, Ui.Bold, band.End.X - S3 - bx);
        Ui.Text(c, new Vector2(bx, by + Line(TMin)), D.S(loss ? "results.challengeLoss" : "results.challenge"), TMin, Ui.Txt2, null, band.End.X - S3 - bx);
        float cy = top + bandH + S3;
        for (int p = 0; p < 4; p++)
        {
            Rect2 col = Column(p, cy, bottom);
            bool left = loss && p == 3;
            Rect2 b = PlayerFrame(c, col, p, left ? FrameState.Disconnected : FrameState.Active, Short(p), T, Kb(p), words: left ? D.S("results.left") : null);
            float x = b.Position.X, y = b.Position.Y + (left ? Line(TBody) + S2 : 0), tw = (b.Size.X - S1) / 2, th = TileMin(tw).Y;
            ResultTiles(c, p, new Vector2(x, y), tw, th, S1);
            y += 2 * th + S1 + S3;
            // Strains: the top 3 + "+n" (§8 risk: 6 rings don't fit a 295 px column).
            List<JsonArrayRow> st = Rows($"strains.{p}");
            foreach (JsonArrayRow s in st.Take(3)) x += StrainMark(c, s[0], int.Parse(s[1]), false, new Vector2(x, y), IconMin) + S2;
            if (st.Count > 3) Ui.TextMid(c, new Vector2(x, y), IconMin, $"+{st.Count - 3}", TMin, Ui.Txt2, Ui.Bold);
            HintBar(c, new Rect2(b.Position.X, b.End.Y - HintH, b.Size.X, HintH), left ? [] : [("Y", "Build"), ("X", "Research")], Kb(p));
        }
    }

    private void ResultsUnlockPage(UiCanvas c, int sub, int n)
    {
        Behind(() => ResultsPage(c, 0, n));
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        var r = new Rect2(340, 250, 600, 300);
        Rect2 b = Modal(c, r, D.S("results.unlock.title"), 0, 1, true);
        Ticks(c, r, Ui.Txt2);
        float ps = MathF.Min(128, b.Size.Y - HintH - S2);
        GapInline(c, new Rect2(b.Position, new Vector2(ps, ps)), "Portrait");
        float x = b.Position.X + ps + S4, w = b.End.X - x, y = b.Position.Y;
        Ui.Text(c, new Vector2(x, y), D.S("results.unlock.name"), TNum, Ui.Txt, Ui.Bold, w);
        y += Line(TNum);
        Ui.Text(c, new Vector2(x, y), n == 1 ? "completed by ● P1 · Cold Storage" : D.S("results.unlock.by"), TMin, Ui.Txt2, Ui.Bold, w);
        y += Line(TMin) + S1;
        TextBlock(c, new Rect2(x, y, w, b.End.Y - HintH - S2 - y), D.S("results.unlock.body"), TBody, Ui.Txt);
        HintBar(c, new Rect2(b.Position.X, b.End.Y - HintH, b.Size.X, HintH), [("A", "OK")], false);
    }
}
