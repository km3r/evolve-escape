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
        // Top strip: title · per-player states · timer.
        float th = MathF.Max(56, Line(TTitle) + 8);
        Ui.TextMid(c, new Vector2(X0, Top), th, last ? "LAST CALL" : "CHOOSE THE NEXT WAVE", TTitle, Ui.Txt, Ui.Bold, 460);
        float tx = X1;
        if (n > 1)
        {
            string timer = last ? "0:08" : D.S("vote.timer");
            float tw = Ui.Width(timer, TNum, Ui.Bold);
            Ui.TextMid(c, new Vector2(X1 - tw, Top), th, timer, TNum, Ui.Txt, Ui.Bold);
            Meter(c, new Rect2(X1 - tw - S2 - 120, Top + th / 2 - 4, 120, 8), last ? 0.25f : 0.45f, Ui.Txt);
            tx = X1 - tw - S2 - 120 - S4;
            List<string> states = D.Strs("vote.states");
            for (int p = n - 1; p >= 0; p--)
            {
                string st = last && p == 3 ? "◌ P4" : states[p].Split(' ')[0];
                float w = Ui.Width(st, TMin, Ui.Bold) + IconMin + S1;
                tx -= w;
                Ui.Draw(c, Ui.Shape(p), new Vector2(tx, Top + (th - IconMin) / 2), IconMin, Ui.PlayerColor(p));
                Ui.TextMid(c, new Vector2(tx + IconMin + S1, Top), th, st, TMin, Ui.Txt, Ui.Bold);
                tx -= S3;
            }
        }
        string subTitle = last ? D.S("vote.lastCall").Replace("LAST CALL · ", "") : "W5 of Containment";
        if (Ui.Fits(subTitle, TMin, tx - X0 - 480)) Ui.Text(c, new Vector2(X0 + 470, Top + (th - Line(TMin)) / 2), subTitle, TMin, Ui.Txt2, null, tx - X0 - 480);
        // The board: 3 branch cards (GAP: Card(Branch)) with the votes band (GAP: VotesBand) and the brackets.
        float cardW = 360, gap = 24, x0 = (Ui.W - 3 * cardW - 2 * gap) / 2, y0 = 104, y1 = n == 1 ? 680 : 600;
        var board = new Rect2(x0 - 12, y0 - 12, 3 * cardW + 2 * gap + 24, y1 - y0 + 24);
        Ticks(c, board, Ui.Txt2);
        List<JsonNode> br = D.A("vote.branches");
        int[] votes = n == 1 ? [0] : [0, last ? 0 : -1, 0, -1];
        int[] looking = n == 1 ? [0] : [0, 1, 0, -1];
        for (int i = 0; i < 3; i++)
        {
            bool lifted = looking.Contains(i);
            var r = new Rect2(x0 + i * (cardW + gap), y0 - (lifted ? 8 : 0), cardW, y1 - y0);
            Ui.Box(c, r, Ui.Card, n == 1 && i == 0 ? Ui.Focus : Ui.CardLine, n == 1 && i == 0 ? FocusW : Hair, RMd);
            Rect2 a = Gap(c, r.Grow(-4), "Card(Branch)");
            BranchCard(c, a, br[i], n);
            // Votes band.
            float bh = MathF.Max(48, Line(TMin) + 24);
            var band = new Rect2(r.Position.X + 8, r.End.Y - bh - 8, r.Size.X - 16, bh);
            Ui.Box(c, band, Ui.SlotBg, null, 0, RSm);
            Dashed(c, band, GapLine);
            float px = band.Position.X + S2;
            for (int p = 0; p < n; p++)
                if (votes[p] == i) { Ui.Draw(c, Ui.Shape(p), new Vector2(px, band.Position.Y + (bh - 32) / 2), 32, Ui.PlayerColor(p)); px += 32 + S1; }
            string lead = n == 1 ? (i == 0 ? "✓ YOUR VOTE" : "") : i == 0 ? "▸ LEADING" : "";
            if (lead.Length > 0) Ui.TextMid(c, new Vector2(px + S2, band.Position.Y), bh, lead, TMin, Ui.Txt, Ui.Bold, band.End.X - px - S3);
            else Ui.TextMid(c, new Vector2(band.End.X - 160, band.Position.Y), bh, "GAP: VotesBand", TMin, Ui.Txt2, Ui.Bold, 156, HorizontalAlignment.Right);
            for (int p = 0; p < n; p++) if (looking[p] == i) Bracket(c, r, p);
        }
        if (n == 1)
        {
            HintRow(c, [("A", "Vote"), ("B", "Later")], false);
            return;
        }
        // Player row: 4 × 295 × 136 at the select column x.
        List<string> st2 = D.Strs("vote.states");
        for (int p = 0; p < 4; p++)
        {
            Rect2 col = Column(p, 640, Bottom);
            FrameState fs = last && p == 3 ? FrameState.Nudged : FrameState.Active;
            Rect2 b = PlayerFrame(c, col, p, fs, Short(p), T, Kb(p));
            string line = last && p == 3 ? "» later · waiting on you" : last && p == 1 ? "✓ Lockdown" : st2[p];
            Ui.Text(c, b.Position, line, TBody, Ui.Txt, Ui.Bold, b.Size.X);
            bool voted = line.StartsWith('✓');
            HintBar(c, new Rect2(b.Position.X, b.End.Y - HintH, b.Size.X, HintH), voted ? [("A", "Move vote"), ("B", "Clear")] : [("A", "Vote"), ("B", "Later")], Kb(p));
        }
    }

    private static void BranchCard(CanvasItem c, Rect2 a, JsonNode b, int n)
    {
        float x = a.Position.X, w = a.Size.X, y = a.Position.Y, end = a.End.Y - MathF.Max(48, Line(TMin) + 24) - S3;
        bool Room(float h) => y + h <= end;
        Ui.Text(c, new Vector2(x, y), $"{MockData.S(b["glyph"])} {MockData.S(b["type"])}", TNum, Ui.Txt, Ui.Bold, w);
        y += Line(TNum) + S1;
        y += TextBlock(c, new Rect2(x, y, w, Line(TBody) * 2), MockData.S(b["goal"]), TBody, Ui.Txt) + S2;
        if (Room(ChipH)) { Chip(c, new Vector2(x, y), ChipKind.Status, MockData.S(b["modifier"]), maxW: w); y += ChipH + S2; }
        if (Room(Line(TMin))) { Ui.Text(c, new Vector2(x, y), MockData.S(b["limits"]), TMin, Ui.Txt2, Ui.Bold, w); y += Line(TMin) + S2; }
        if (Room(Line(TLabel))) { Caps(c, new Vector2(x, y), "REWARD", w); y += Line(TMin); Ui.Text(c, new Vector2(x, y), MockData.S(b["reward"]), TLabel, Ui.Txt, Ui.Bold, w); y += Line(TLabel) + S2; }
        // At 130% the how-to and arena lines drop first, then the card text goes to 2 lines (§12.7).
        if (Room(Line(TBody) * 2)) y += TextBlock(c, new Rect2(x, y, w, Line(TBody) * (Ui.TextScale > 1.2f ? 2 : 3)), MockData.S(b["text"]), TBody, Ui.Txt2) + S2;
        if (Room(Line(TMin)) && Ui.TextScale <= 1.2f) { Ui.Text(c, new Vector2(x, y), MockData.S(b["rule"]), TMin, Ui.Txt2, null, w); y += Line(TMin); }
        if (Room(Line(TMin)) && Ui.TextScale <= 1.2f) Ui.Text(c, new Vector2(x, y), "Arena: " + MockData.S(b["arena"]), TMin, Ui.Txt2, null, w);
    }

    // ------------------------------------------------------------------ §7 pause

    private int Opener(int n) => n == 1 ? 0 : 1;

    private void PausePage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, false);
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        if (sub == 1) { NarrowPause(c, n); return; }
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
        HelpLine(c, D.S("pause.help"), card.End.Y - 24 - HintH - S2, x, x + w);
        HintRow(c, [("A", "Select"), ("B", "Resume"), ("LS", "Move"), ("View", "Tips")], Kb(op), x, x + w, card.End.Y - 16);
    }

    /// <summary>C4 alt (a): today's narrow card, 9 rows with NOTE at 2P+ (WAVE is a row).</summary>
    private void NarrowPause(UiCanvas c, int n)
    {
        int op = Opener(n);
        List<string> rows = D.Strs("pause.todayRows").Where(r => n > 1 || r != "PLAYERS").ToList();
        float rh = MathF.Max(44, Line(TLabel) + 12), pitch = rh + 6;
        float h = Line(TTitle) + S4 + rows.Count * pitch + Line(TBody) + HintH + 64;
        var card = new Rect2(400, MathF.Max(8, (Ui.H - h) / 2), 480, h);
        Ui.Box(c, card, Ui.ModalBg, Ui.PlayerColor(op), FocusW, RLg);
        float x = card.Position.X + 24, w = card.Size.X - 48, y = card.Position.Y + 16;
        Ui.Text(c, new Vector2(x, y), "PAUSED", TTitle, Ui.Txt, Ui.Bold, w);
        Ui.Text(c, new Vector2(x, y + (Line(TTitle) - Line(TMin)) / 2), $"by {(op == 0 ? "●" : "▲")} P{op + 1}", TMin, Ui.Txt2, Ui.Bold, w, HorizontalAlignment.Right);
        y += Line(TTitle) + S4;
        for (int i = 0; i < rows.Count; i++) { ListRow(c, new Rect2(x, y, w, rh), rows[i], focus: i == 0); y += pitch; }
        Ui.Text(c, new Vector2(x, y), "Back to the wave.", TMin, Ui.Txt2, null, w);
        HintRow(c, [("A", "Select"), ("B", "Resume")], Kb(op), x, x + w, card.End.Y - 12);
    }

    private void PauseBuildsPage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, false);
        c.DrawRect(new Rect2(-3000, -3000, 7280, 6800), Ui.ScrimModal);
        QuadrantLayout q = Quad(n);
        for (int p = 0; p < n; p++)
        {
            Rect2 fr = n == 1 ? new Rect2(240, 24, 800, 752) : R(q.Panels[p].Rect);
            bool gone = n == 4 && p == 3;
            Rect2 body = PlayerFrame(c, fr, p, gone ? FrameState.Disconnected : FrameState.Active, Name(p), T, Kb(p));
            var hints = new Rect2(body.Position.X, body.End.Y - HintH, body.Size.X, HintH);
            if (gone) { Ui.Text(c, body.Position + new Vector2(0, Line(TBody) * 2), "DISCONNECTED · build kept", TBody, Ui.Txt2, Ui.Bold, body.Size.X); continue; }
            var bp = new BreakPanel(p, fr, body, null, hints, hints, hints, n == 1 ? SizeClass.M : q.Panels[p].Size);
            BreakdownModal(c, bp, n == 1 ? 0 : p % 3, n == 1 ? 2 : 6);
        }
        if (q.Strip is RectF s) ReadyBar(c, R(s), [false, false, false, false], n, "BUILDS · paused by ▲ P2 · each player pages their own (LB / RB)");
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
        // Header: outcome + run track (GAP: RunTrack).
        string head = loss ? D.S("results.loss") : D.S("results.win");
        Ui.Text(c, new Vector2(X0, Top), head, TTitle, Ui.Txt, Ui.Bold, X1 - X0);
        float ty = Top + Line(TTitle) + S1;
        float trackH = MathF.Max(36, Line(TMin) + 10);
        string note = loss ? "waves 4 / 5 · lost in W5" : D.S("results.trackNote");
        float nw = Ui.Width(note, TMin, Ui.Bold);
        var tr = new Rect2(X0, ty, X1 - X0 - nw - S3, trackH);
        Dashed(c, tr, GapLine);
        float tx = tr.Position.X + S2, rowY = ty;
        foreach (JsonArrayRow e in Rows("results.track").Take(loss ? 7 : 9))
        {
            string s = $"{e[0]} {e[1]}{e[2]}".Trim();
            float w = Ui.Width(s, TMin, Ui.Bold) + S3;
            if (tx + w > tr.End.X) { tx = tr.Position.X + S2; rowY += Line(TMin); } // wraps to 2 rows at 130% (§8 risk)
            Ui.TextMid(c, new Vector2(tx, rowY), trackH, s, TMin, e[2] == "✗" ? Ui.Txt2 : Ui.Txt, Ui.Bold);
            tx += w;
        }
        Ui.TextMid(c, new Vector2(X1 - nw, ty), trackH, note, TMin, Ui.Txt2, Ui.Bold);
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
        HintRow(c, n == 1 ? [("A", "Select"), ("LS", "Move")] : [("A", "Select"), ("LS", "Move"), ("Y", "Build"), ("X", "Research")], false, bottom: 792);
    }

    private void ResultsSolo(UiCanvas c, float top, float bottom)
    {
        // Build (x 38–806): 4 tiles, implant rows, strains, serums and items.
        float x = X0, w = 768, y = top;
        y += Caps(c, new Vector2(x, y), "YOUR BUILD · BASELINE SUBJECT 07", w) + S1;
        float th = TileMin(186).Y;
        WeaponTiles(c, 0, new Rect2(x, y, w, th), 8);
        y += th + S3;
        foreach ((string slot, JsonNode? v) in (D.N("implants.0") as JsonObject) ?? [])
        {
            if (y + Line(TBody) > bottom - Line(TMin) * 3) break;
            Ui.BodySlot(c, new Vector2(x, y + 2), Line(TBody) - 4, "slot:" + slot.ToLowerInvariant());
            Ui.Text(c, new Vector2(x + 26, y), slot, TBody, Ui.Txt, Ui.Bold);
            string nm = MockData.S(v);
            Ui.Text(c, new Vector2(x + 120, y), nm.Length > 0 ? nm : "empty", TBody, nm.Length > 0 ? Ui.Txt : Ui.Txt2, null, w - 120);
            y += Line(TBody);
        }
        y += S2;
        float sx = x;
        foreach (JsonArrayRow s in Rows("strains.0"))
        {
            float need = IconMin * 2 + Ui.Width(s[0], TMin) + S4;
            if (sx + need > x + w) break;
            sx += StrainMark(c, s[0], int.Parse(s[1]), s[2] == "true", new Vector2(sx, y), IconMin) + S1;
            sx += Ui.Text(c, new Vector2(sx, y), s[0], TMin, Ui.Txt) + S3;
        }
        y += MathF.Max(IconMin, Line(TMin)) + S2;
        if (y + Line(TMin) * 2 <= bottom)
        {
            Ui.Text(c, new Vector2(x, y), "Serums: " + string.Join(" · ", D.Strs("serums")), TMin, Ui.Txt2, null, w);
            Ui.Text(c, new Vector2(x, y + Line(TMin)), "Items: " + string.Join(" · ", D.Strs("items")), TMin, Ui.Txt2, null, w);
        }
        // Research (x 830–1242) + RUN STATS (C5 (b), sample numbers).
        float rx = 830, rw = X1 - 830, ry = top;
        Chip(c, new Vector2(rx, ry), ChipKind.Research, "RESEARCH DATA", G.Chip);
        ry += ChipH + S1;
        Ui.Text(c, new Vector2(rx, ry), D.S("results.researchTotal"), TDisplay, Ui.Txt, Ui.Bold, rw);
        ry += Line(TDisplay);
        foreach (JsonArrayRow l in Rows("results.research"))
        {
            if (ry + Line(TMin) > bottom) break;
            Ui.Text(c, new Vector2(rx, ry), l[0], TMin, Ui.Txt2, null, rw - 60);
            Ui.Text(c, new Vector2(rx, ry), l[1], TMin, Ui.Txt, Ui.Bold, rw, HorizontalAlignment.Right);
            ry += Line(TMin);
        }
        foreach (string k in new[] { "results.researchLine", "results.next", "results.challenge" })
        {
            if (ry + Line(TMin) > bottom) break;
            Ui.Text(c, new Vector2(rx, ry), D.S(k).Replace(" 🔓", ""), TMin, Ui.Txt, Ui.Bold, rw);
            ry += Line(TMin);
        }
        ry += S3;
        float statsH = Line(TMin) * (D.A("results.stats").Count + 1) + S3 * 2;
        if (ry + Line(TMin) * 3 <= bottom)
        {
            var box = new Rect2(rx, ry, rw, MathF.Min(statsH, bottom - ry));
            Ui.Box(c, box, Ui.Panel, Ui.LineFrame, Hair, RMd);
            float yy = box.Position.Y + S2, bx = box.Position.X + S3, bw = box.Size.X - 2 * S3;
            Caps(c, new Vector2(bx, yy), "RUN STATS · SAMPLE (C5)", bw);
            yy += Line(TMin);
            foreach (JsonArrayRow s in Rows("results.stats"))
            {
                if (yy + Line(TMin) > box.End.Y) break;
                Ui.Text(c, new Vector2(bx, yy), s[0], TMin, Ui.Txt2, null, bw - 120);
                Ui.Text(c, new Vector2(bx, yy), s[1], TMin, Ui.Txt, Ui.Bold, bw, HorizontalAlignment.Right);
                yy += Line(TMin);
            }
        }
    }

    private void ResultsTeam(UiCanvas c, float top, float bottom, bool loss)
    {
        // Research band (2 rows), then 4 columns with frozen builds.
        float bandH = Line(TMin) * 2 + S3;
        var band = new Rect2(X0, top, X1 - X0, bandH);
        Ui.Box(c, band, Ui.Strip, Ui.LineFrame, Hair, RSm);
        float cw = Chip(c, new Vector2(X0 + S3, top + S1), ChipKind.Research, loss ? "+38" : D.S("results.researchTotal"), G.Chip);
        Ui.Text(c, new Vector2(X0 + S3 + cw + S3, top + S1), loss ? "Total 64 → 102 · research is kept win or lose" : D.S("results.researchLine") + " · " + D.S("results.next").Replace(" 🔓", ""), TMin, Ui.Txt, Ui.Bold, band.Size.X - cw - S3 * 3);
        Ui.Text(c, new Vector2(X0 + S3, top + S1 + Line(TMin)), loss ? "Challenge Cold Storage 1 / 2" : D.S("results.challenge") + " · Ⓧ Research for the breakdown", TMin, Ui.Txt2, null, band.Size.X - 2 * S3);
        float cy = top + bandH + S3;
        for (int p = 0; p < 4; p++)
        {
            Rect2 col = Column(p, cy, bottom);
            bool left = loss && p == 3;
            Rect2 b = PlayerFrame(c, col, p, left ? FrameState.Disconnected : FrameState.Active, Short(p), T, Kb(p));
            float x = b.Position.X, w = b.Size.X, y = b.Position.Y;
            if (left)
            {
                // The kit has no "left" frame state: Disconnected (greyed) plus the words; N2 adds the variant.
                Ui.Box(c, new Rect2(x, y, w, Line(TBody) * 2), Ui.Panel with { A = 1f }, null, 0, 0);
                Ui.Text(c, new Vector2(x, y), "LEFT · " + D.S("results.left"), TBody, Ui.Txt2, Ui.Bold, w);
                y += Line(TBody) + S1;
            }
            // Tiles 2 × 2.
            List<JsonNode> ws = D.A($"weapons.{p}");
            float tw = (w - S1) / 2, th = TileMin(tw).Y;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect2(x + (i % 2) * (tw + S1), y + (i / 2) * (th + S1), tw, th);
                if (i >= ws.Count) { Tile(c, r, TileState.Empty); continue; }
                JsonNode wp = ws[i];
                // Reflow: the short name with the element mark, else without the mark, else the short name's first word.
                string nm = MockData.S(wp["short"]), el = ElementTag(wp) ?? "";
                float room = tw - 2 * S2 - IconMin - S1;
                string? mark = el.Length > 0 ? el : null;
                if (mark != null && !Ui.Fits(nm, TLabel, room - IconMin - S1, Ui.Bold)) mark = null;
                if (!Ui.Fits(nm, TLabel, room, Ui.Bold)) nm = FitName(nm, room, TLabel, Ui.Bold);
                Tile(c, r, TileState.Filled, nm, Mode(MockData.S(wp["mode"])), MockData.I(wp["tier"]), MockData.B(wp["evolved"]), mark);
            }
            y += 2 * th + S1 + S2;
            var occ = (D.N($"implants.{p}") as JsonObject)?.Where(kv => MockData.S(kv.Value).Length > 0).Select(kv => "slot:" + kv.Key.ToLowerInvariant()).ToList() ?? [];
            float fh = Line(TMin) * 2;
            if (y + fh <= b.End.Y - HintH)
            {
                float fx = x + Ui.BodySlot(c, new Vector2(x, y), fh, null, occ) + S2;
                // Strains: the top 3 + "+n" (§8 risk: 6 rings don't fit a 295 px column).
                List<JsonArrayRow> st = Rows($"strains.{p}");
                foreach (JsonArrayRow s in st.Take(3)) fx += StrainMark(c, s[0], 0, s[2] == "true", new Vector2(fx, y + (fh - IconMin) / 2), IconMin, false) + S1;
                if (st.Count > 3) Ui.TextMid(c, new Vector2(fx, y), fh, $"+{st.Count - 3}", TMin, Ui.Txt2, Ui.Bold);
                y += fh + S1;
            }
            if (y + Line(TMin) <= b.End.Y - HintH) Ui.Text(c, new Vector2(x, y), $"Lv {D.I($"cast.{p}.level")} · implants {occ.Count}/4", TMin, Ui.Txt2, null, w);
            HintBar(c, new Rect2(x, b.End.Y - HintH, w, HintH), [("Y", "Build"), ("X", "Research")], Kb(p));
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
