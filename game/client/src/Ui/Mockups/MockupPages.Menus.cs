using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §1 title and main menu, §9 the Lab, §10 Settings, §11 Help: shared screens driven by any device (Q-105).
public sealed partial class MockupPages
{
    private static bool Big => Ui.TextScale > 1.2f;

    // ------------------------------------------------------------------ §1 title

    private void TitlePage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        // GAP: token type.wordmark (96 px; display is 48): the slot is drawn, the word at type.display inside it.
        float ww = 560, wh = 132;
        var wm = new Rect2((Ui.W - ww) / 2, 236 - wh / 2, ww, wh);
        Rect2 inner = Gap(c, wm, "token type.wordmark (96 px)");
        Ui.TextMid(c, inner.Position, inner.Size.Y, D.S("menu.wordmark"), TDisplay, Ui.Txt, Ui.Bold, inner.Size.X, HorizontalAlignment.Center);
        float cw = ChipWidth(D.S("menu.badge"));
        Chip(c, new Vector2((Ui.W - cw) / 2, wm.End.Y + S3), ChipKind.Status, D.S("menu.badge"));
        Ui.TextMid(c, new Vector2(0, 520), Line(TTitle), D.S("menu.press"), TTitle, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
        Ui.Text(c, new Vector2(0, 572), D.S("menu.sub"), TMin, Ui.Txt2, null, Ui.W, HorizontalAlignment.Center);
        float vw = Ui.Width(D.S("menu.version"), TMin);
        Ui.Text(c, new Vector2(X1 - vw, Bottom - Line(TMin)), D.S("menu.version"), TMin, Ui.Off);
    }

    // ------------------------------------------------------------------ §1 main menu

    private void MenuPage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        // Version, device chips (GAP: DeviceChip), toast.
        string ver = D.S("menu.version");
        Ui.Text(c, new Vector2(X1 - Ui.Width(ver, TMin), Top), ver, TMin, Ui.Off);
        List<string> devices = D.Strs("menu.devices").Take(n == 1 ? 1 : 4).ToList();
        float chipH = MathF.Max(32, Line(TMin) + 6), y = 56;
        float x = X1;
        for (int i = devices.Count - 1; i >= 0; i--)
        {
            bool kbd = devices[i] == "Keyboard";
            float bw = Ui.ButtonWidth(kbd ? "B" : "A", kbd, (int)IconMin);
            float w = Ui.Width(devices[i], TMin, Ui.Bold) + bw + 3 * S2;
            x -= w;
            var r = new Rect2(x, y, w, chipH);
            Dashed(c, r, i == 2 && n > 1 ? Ui.Txt : Ui.LineIdle); // the newest (PS pad) framed for 2 s
            Ui.Button(c, r.Position + new Vector2(S2, (chipH - IconMin) / 2), kbd ? "B" : "A", kbd, (int)IconMin);
            Ui.TextMid(c, r.Position + new Vector2(S2 * 2 + bw, 0), chipH, devices[i], TMin, Ui.Txt, Ui.Bold);
            x -= S2;
        }
        Ui.Text(c, new Vector2(x - Ui.Width("GAP: DeviceChip", TMin, Ui.Bold) - S2, y + (chipH - Line(TMin)) / 2), "GAP: DeviceChip", TMin, Ui.Txt2, Ui.Bold);
        if (n > 1) Toast(c, new Rect2(440, 96, 400, ToastH), D.S("menu.toast"));
        // Wordmark (GAP: token type.wordmark) + WORKING TITLE. At 130% the wordmark steps down and the rows start higher (§1 risk).
        var wm = new Rect2(80, 136, 420, Big ? 92 : 108);
        Rect2 inner = Gap(c, wm, "token type.wordmark");
        Ui.TextMid(c, inner.Position, inner.Size.Y, D.S("menu.wordmark"), TDisplay, Ui.Txt, Ui.Bold, inner.Size.X);
        Chip(c, new Vector2(80, Big ? 236 : 252), ChipKind.Status, D.S("menu.badge"));
        // Rows: PLAY (focus) · LAB (🔓 2 + NEW) · PLAYTEST (TEMP) · HELP · SETTINGS · QUIT.
        float rh = MathF.Max(52, Line(TLabel) + 20), pitch = rh + 8, ry = Big ? 300 : 328;
        List<string> rows = D.Strs("menu.rows");
        for (int i = 0; i < rows.Count; i++)
        {
            var r = new Rect2(64, ry + pitch * i, 360, rh);
            ListRow(c, r, rows[i], focus: i == 0);
            float cx = r.End.X - S3;
            if (rows[i] == "LAB")
            {
                cx -= ChipWidth("NEW");
                Chip(c, new Vector2(cx, r.Position.Y + (rh - ChipH) / 2), ChipKind.Status, "NEW");
                cx -= ChipWidth("2", G.Unlock) + S1;
                Chip(c, new Vector2(cx, r.Position.Y + (rh - ChipH) / 2), ChipKind.Count, "2", G.Unlock);
            }
            else if (rows[i] == "PLAYTEST")
            {
                cx -= ChipWidth("TEMP");
                Chip(c, new Vector2(cx, r.Position.Y + (rh - ChipH) / 2), ChipKind.Status, "TEMP");
            }
        }
        // Right area (x 560–1242): grid backdrop only (C6 (a)).
        HelpLine(c, D.S("menu.help"));
        HintRow(c, [("A", "Select"), ("LS", "Move")], false);
    }

    // ------------------------------------------------------------------ §1 playtest (light)

    private void PlaytestPage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        float top = TitleRow(c, "PLAYTEST", "temporary · dev builds only");
        float hTitle = Ui.Width("PLAYTEST", TTitle, Ui.Bold);
        Chip(c, new Vector2(X0 + hTitle + S3, Top + (MathF.Max(48, Line(TTitle)) - ChipH) / 2), ChipKind.Status, "TEMP");
        List<string> rows = D.Strs("menu.playtest.rows");
        float rh = MathF.Max(44, Line(TLabel) + 12), pitch = rh + 6;
        for (int i = 0; i < rows.Count; i++) ListRow(c, new Rect2(X0, top + pitch * i, 360, rh), rows[i], focus: i == 1);
        var pane = new Rect2(430, top, X1 - 430, 704 - top - S3);
        PanelFrame(c, pane);
        float px = pane.Position.X + S4, pw = pane.Size.X - 2 * S4, py = pane.Position.Y + S3;
        py += Caps(c, new Vector2(px, py), "TRY", pw) + S1;
        py += TextBlock(c, new Rect2(px, py, pw, Line(TBody) * 3), D.S("menu.playtest.try"), TBody, Ui.Txt) + S4;
        py += Caps(c, new Vector2(px, py), "WATCH FOR", pw) + S1;
        TextBlock(c, new Rect2(px, py, pw, Line(TBody) * 4), D.S("menu.playtest.watch"), TBody, Ui.Txt);
        HelpLine(c, "Each scenario goes through select, then starts its run with its console lines.");
        HintRow(c, [("A", "Start"), ("LS", "Move"), ("B", "Back")], false);
    }

    // ------------------------------------------------------------------ §9 the Lab

    private void LabPage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        // Title row with the research total right (Chip(Research) + words).
        float th = MathF.Max(48, Line(TTitle));
        Ui.TextMid(c, new Vector2(X0, Top), th, "THE LAB", TTitle, Ui.Txt, Ui.Bold);
        string rd = D.S("lab.research");
        float tw = Ui.Width("research data", TBody, Ui.Bold);
        Ui.TextMid(c, new Vector2(X1 - tw, Top), th, "research data", TBody, Ui.Txt2, Ui.Bold);
        float cw = ChipWidth(rd, G.Chip);
        Chip(c, new Vector2(X1 - tw - S2 - cw, Top + (th - ChipH) / 2), ChipKind.Research, rd, G.Chip);
        float ry = Top + th + 16;
        c.DrawLine(new Vector2(X0, ry), new Vector2(X1, ry), Ui.Rule, 1);
        // Tabs (x 38–758).
        var tabs = D.A("lab.tabs").Select((t, i) => new TabItem(MockData.S(t[0]), MockData.S(t[1]), i == (sub == 0 ? 0 : 4) ? TabState.Current : TabState.Available)).ToList();
        float tabY = ry + 12;
        Tabs(c, new Rect2(X0, tabY, 720, MathF.Max(44, TabsH)), tabs, Ui.Txt);
        float cy0 = tabY + MathF.Max(44, TabsH) + S4;
        // Cards 3 × 2 of 232 × 236 (GAP: Card(Subject) / Card(Challenge)).
        float ch = MathF.Min(236, (700 - cy0 - S4) / 2);
        for (int i = 0; i < 6; i++)
        {
            var r = new Rect2(X0 + (i % 3) * 244, cy0 + (i / 3) * (ch + 12), 232, ch);
            if (sub == 0) SubjectCard(c, r, i);
            else if (i < D.A("lab.challenges").Count) ChallengeCard(c, r, i);
        }
        if (sub == 0) PageDots(c, new Vector2(X0, 700 - 14), 0, 2);
        // Pane (x 782–1242, y 100–700), shared surface: corner ticks (C1 (a)).
        var pane = new Rect2(782, tabY, X1 - 782, 700 - tabY);
        PanelFrame(c, pane);
        float px = pane.Position.X + S4, pw = pane.Size.X - 2 * S4, py = pane.Position.Y + S3;
        if (sub == 0)
        {
            py += Ui.Text(c, new Vector2(px, py), D.S("lab.pane.name"), TNum, Ui.Txt, Ui.Bold, pw) > 0 ? Line(TNum) : 0;
            py += Caps(c, new Vector2(px, py), D.S("lab.pane.kind"), pw) + S2;
            float ps = MathF.Min(128, pane.End.Y - py - 260);
            if (ps > 40) { GapInline(c, new Rect2(px, py, ps, ps), "Portrait"); py += ps + S2; }
            py += TextBlock(c, new Rect2(px, py, pw, Line(TBody) * 4), D.S("lab.pane.body"), TBody, Ui.Txt) + S3;
            Ui.Draw(c, G.Chip, new Vector2(px, py + (Line(TBody) - IconMin) / 2), IconMin, Ui.Txt);
            Ui.Text(c, new Vector2(px + IconMin + S1, py), D.S("lab.pane.cost").Replace("{rd} ", ""), TBody, Ui.Txt, Ui.Bold, pw - IconMin - S1);
            HoldButton(c, new Rect2(px, pane.End.Y - S4 - MathF.Max(56, HoldH), pw, MathF.Max(56, HoldH)), "Unlock Overclocked", 0.6f, false, false, true, false);
        }
        else
        {
            List<JsonArrayRow> ch2 = Rows("lab.challenges");
            py += Ui.Text(c, new Vector2(px, py), ch2[0][0], TNum, Ui.Txt, Ui.Bold, pw) > 0 ? Line(TNum) : 0;
            py += Caps(c, new Vector2(px, py), "CHALLENGE · " + ch2[0][1], pw) + S2;
            py += TextBlock(c, new Rect2(px, py, pw, Line(TBody) * 3), ch2[0][3] + ". Completing it unlocks Cryo Failure.", TBody, Ui.Txt) + S3;
            Meter(c, new Rect2(px, py, pw, 10), D.F("lab.challenges.0.2"), Ui.Txt);
            py += 10 + S3;
            Ui.Text(c, new Vector2(px, py), "Progress is kept between runs.", TBody, Ui.Txt2, null, pw);
        }
        HelpLine(c, D.S("lab.footer"), 732);
        HintRow(c, sub == 0 ? [("hold A", "Unlock"), ("LS", "Move"), ("LB", ""), ("RB", "Tab"), ("Y", "More"), ("B", "Back")] : [("LS", "Move"), ("LB", ""), ("RB", "Tab"), ("Y", "More"), ("B", "Back")], false);
    }

    private void SubjectCard(CanvasItem c, Rect2 r, int i)
    {
        string p = $"lab.subjects.{i}";
        string state = D.S(p + ".state");
        Rect2 a = Gap(c, r, "Card(Subject)");
        if (i == 0) FocusFrame(c, r);
        float x = a.Position.X, w = a.Size.X, y = a.Position.Y;
        Ui.Text(c, new Vector2(x, y), D.S(p + ".name"), TLabel, state == "challenge" ? Ui.Txt2 : Ui.Txt, Ui.Bold, w);
        y += Line(TLabel);
        Chip(c, new Vector2(x, y), ChipKind.Family, D.S(p + ".role"), maxW: w);
        y += ChipH + S1;
        float sil = MathF.Min(64, a.End.Y - y - Line(TNum) - S1);
        if (sil > 24) { Ui.BodySlot(c, new Vector2(x + (w - Ui.BodySlotWidth(sil)) / 2, y), sil, null); y += sil + S1; }
        string cost = D.S(p + ".cost");
        int have = int.TryParse(D.S("lab.research"), out int h) ? h : 0;
        (string text, string glyph) = state switch
        {
            "afford" => (cost, G.Unlock),
            "challenge" => (cost, G.Lock),
            "unlocked" => ("UNLOCKED", G.Check),
            _ => ($"need {(int.TryParse(cost, out int ci) ? ci - have : 0)}", G.Ban),
        };
        float by = a.End.Y - Line(TNum), gx = x;
        Ui.Draw(c, glyph, new Vector2(gx, by + (Line(TNum) - IconMin) / 2), IconMin, Ui.Txt);
        gx += IconMin + S1;
        if (state == "afford") { Ui.Draw(c, G.Chip, new Vector2(gx, by + (Line(TNum) - IconMin) / 2), IconMin, Ui.Txt); gx += IconMin + S1; }
        Ui.Text(c, new Vector2(gx, by), text, state == "unlocked" ? TMin : TNum, state == "short" ? Ui.Txt2 : Ui.Txt, Ui.Bold, x + w - gx);
        if (state == "unlocked") Chip(c, new Vector2(a.End.X - ChipWidth("NEW"), by), ChipKind.Status, "NEW");
    }

    private void ChallengeCard(CanvasItem c, Rect2 r, int i)
    {
        JsonArrayRow row = Rows("lab.challenges")[i];
        Rect2 a = Gap(c, r, "Card(Challenge)");
        if (i == 0) FocusFrame(c, r);
        float x = a.Position.X, w = a.Size.X, y = a.Position.Y;
        Ui.Text(c, new Vector2(x, y), row[0], TLabel, Ui.Txt, Ui.Bold, w);
        y += Line(TLabel);
        y += TextBlock(c, new Rect2(x, y, w, Line(TMin) * 2), row[3], TMin, Ui.Txt2) + S2;
        float share = D.F($"lab.challenges.{i}.2");
        Meter(c, new Rect2(x, a.End.Y - Line(TMin) - 14, w, 8), share, Ui.Txt);
        Ui.Text(c, new Vector2(x, a.End.Y - Line(TMin)), share >= 1 ? "✓ COMPLETE" : row[1], TMin, Ui.Txt, Ui.Bold, w);
    }

    // ------------------------------------------------------------------ §10 Settings

    private void SettingsPage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        float th = MathF.Max(48, Line(TTitle));
        Ui.TextMid(c, new Vector2(X0, Top), th, "SETTINGS", TTitle, Ui.Txt, Ui.Bold, 250);
        var tabs = D.Strs("settings.tabs").Select((t, i) => new TabItem(t, "", i == (sub == 0 ? 0 : 2) ? TabState.Current : TabState.Available)).ToList();
        Tabs(c, new Rect2(300, Top + (th - TabsH) / 2, 460, TabsH), tabs, Ui.Txt);
        float ry = Top + th + 16;
        c.DrawLine(new Vector2(X0, ry), new Vector2(X1, ry), Ui.Rule, 1);
        float y = ry + 12;
        bool a11y = sub == 1;
        float rx0 = a11y ? X0 : 160, rx1 = a11y ? 720 : 1120;
        float rh = Big ? 64 : MathF.Max(48, StepperH), pitch = rh + 8;
        if (!a11y)
        {
            int ri = 0;
            foreach (System.Text.Json.Nodes.JsonNode g in D.A("settings.general"))
            {
                y += Caps(c, new Vector2(rx0, y), MockData.S(g["group"]), rx1 - rx0) + S1;
                foreach (System.Text.Json.Nodes.JsonNode row in g["rows"]!.AsArray().Where(x => x != null).Select(x => x!))
                {
                    string label = MockData.S(row[0]), value = MockData.S(row[1]);
                    var r = new Rect2(rx0, y, rx1 - rx0, rh);
                    Stepper(c, r, label, value, ri == 0 ? StepperState.Focus : value == "Fullscreen" ? StepperState.AtMax : StepperState.Normal);
                    if (value.EndsWith('%')) PercentPips(c, r, value);
                    y += pitch;
                    ri++;
                }
            }
            HoldButton(c, new Rect2(rx0, y, 420, MathF.Max(48, HoldH)), "Reset all settings", 0f, false, true, false, false);
            HelpLine(c, "Display mode: Fullscreen, Windowed or Borderless. Applies live; saved when you leave.", 696);
        }
        else
        {
            List<JsonArrayRow> rows = Rows("settings.a11y");
            y += Caps(c, new Vector2(rx0, y), "ACCESSIBILITY", rx1 - rx0) + S1;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = new Rect2(rx0, y, rx1 - rx0, rh);
                Stepper(c, r, rows[i][0], rows[i][1], i == 3 ? StepperState.AtMax : StepperState.Normal);
                if (rows[i][1].EndsWith('%') && i == 0) PercentPips(c, r, rows[i][1]);
                y += pitch;
            }
            TextBlock(c, new Rect2(rx0, y + S2, rx1 - rx0, Line(TMin) * 3), D.S("settings.comingLater"), TMin, Ui.Txt2);
            // Preview pane (C7 (b)): a sample card, a hint bar and a body line at the focused text size, plus the motion samples.
            var pane = new Rect2(752, ry + 12, X1 - 752, 680 - ry - 12);
            PanelFrame(c, pane);
            float px = pane.Position.X + S4, pw = pane.Size.X - 2 * S4, py = pane.Position.Y + S3;
            py += Caps(c, new Vector2(px, py), "PREVIEW · TEXT SIZE 130%", pw) + S2;
            Vector2 cs = CardMin(200, 2);
            if (py + cs.Y < pane.End.Y - 120) { Card(c, new Rect2(px, py, 200, cs.Y), CardKind.Aimed, CardState.None, "Cryo Grenade Launcher", 142, shortName: "Cryo GL"); py += cs.Y + S3; }
            HintBar(c, new Rect2(px, py, pw, HintH), [("A", "Buy"), ("Y", "Details"), ("B", "Back")], false);
            py += HintH + S2;
            Ui.TextAt(c, new Vector2(px, py), D.S("settings.preview"), (int)MathF.Round(TBody * 1.3f), Ui.Txt, null, pw);
            py += Ui.PitchPx((int)MathF.Round(TBody * 1.3f)) + S3;
            if (py + Line(TMin) * 2 < pane.End.Y)
                TextBlock(c, new Rect2(px, py, pw, pane.End.Y - py - S2), "Flash and motion rows show a looping sample here (the token twins: pulse, flash, cut).", TMin, Ui.Txt2);
            HelpLine(c, D.S("settings.help"), 696);
        }
        HintRow(c, [("B", "Back"), ("LS", "Move"), ("LB", ""), ("RB", "Tab"), ("", "◀▶ Change")], false);
    }

    /// <summary>The 10-pip meter a percent row adds under its value.</summary>
    private static void PercentPips(CanvasItem c, Rect2 row, string value)
    {
        float share = float.TryParse(value.TrimEnd('%'), out float v) ? v / 100f : 0f;
        float w = MathF.Min(200, row.Size.X * 0.3f), x0 = row.End.X - w - S2 - (row.Size.X * 0.5f > 0 ? MathF.Min(row.Size.X * 0.5f, 200) : 0) - S3;
        for (int i = 0; i < 10; i++)
        {
            var r = new Rect2(x0 + i * (w / 10), row.Position.Y + row.Size.Y / 2 - 5, w / 10 - 3, 10);
            if (i < MathF.Round(share * 10)) c.DrawRect(r, Ui.Txt);
            else Ui.Frame(c, r, Ui.Txt2, 1, 1);
        }
    }

    // ------------------------------------------------------------------ §11 Help

    private void HelpPage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        float top = TitleRow(c, "HELP", "from help.json + the registries");
        // Topic list (x 38–318): group labels + ListRow × 14 (34 px rows; 44 at 130%).
        List<JsonArrayRow> topics = Rows("help.topics");
        float rh = MathF.Max(34, Line(TLabel) + 4), y = top;
        string focus = sub == 0 ? "Combine & fusion" : "Controller › In a wave";
        foreach (JsonArrayRow t in topics)
        {
            if (t[0].Length > 0) { y += Caps(c, new Vector2(X0, y + S1), t[0], 280, Ui.Off) + S1; continue; }
            ListRow(c, new Rect2(X0, y, 280, rh), t[1], focus: t[1] == focus);
            y += rh + 2;
        }
        // Pane (x 350–1242).
        float px = 350, pw = X1 - 350, py = top;
        if (sub == 0)
        {
            Ui.Text(c, new Vector2(px, py), D.S("help.page.title"), TNum, Ui.Txt, Ui.Bold, pw - 80);
            Ui.Text(c, new Vector2(X1 - 80, py), D.S("help.page.pages"), TNum, Ui.Txt2, Ui.Bold, 80, HorizontalAlignment.Right);
            py += Line(TNum) + S3;
            int max = Big ? 3 : 5;
            foreach (JsonArrayRow b in Rows("help.page.blocks").Take(max))
            {
                Ui.Draw(c, b[0], new Vector2(px, py), IconWave, Ui.Txt);
                Ui.Text(c, new Vector2(px + IconWave + S3, py), b[1], TNum, Ui.Txt, Ui.Bold, pw - IconWave - S3);
                float h = TextBlock(c, new Rect2(px + IconWave + S3, py + Line(TNum), pw - IconWave - S3, Line(TLabel) * 2), b[2], TLabel, Ui.Txt2);
                py += Line(TNum) + h + S4;
            }
        }
        else
        {
            Ui.Text(c, new Vector2(px, py), D.S("help.controls.title"), TNum, Ui.Txt, Ui.Bold, pw);
            Legacy(c, new Rect2(px, py, pw, 10), "legacy draw: font pad glyphs");
            py += Line(TNum) + S3;
            float row = MathF.Max(44, Line(TLabel) + 10);
            foreach (JsonArrayRow r in Rows("help.controls.rows"))
            {
                Ui.Button(c, new Vector2(px, py + (row - 36) / 2), r[0], false, 36);
                Ui.TextMid(c, new Vector2(px + 96, py), row, r[1], TLabel, Ui.Txt, null, pw - 96);
                py += row;
            }
            Ui.Text(c, new Vector2(px, py + S2), "GAP: pad.* / key.* glyphs in the atlas (Issue 20): these are today's font glyphs.", TMin, Ui.Txt2, Ui.Bold, pw);
        }
        HintRow(c, [("B", "Back"), ("LS", "Topic"), ("", "◀▶ Page")], false);
    }

    // ------------------------------------------------------------------ fixture rows

    /// <summary>A fixture row (a JSON array of scalars) read as strings.</summary>
    private sealed class JsonArrayRow(List<string> cells)
    {
        public string this[int i] => i < cells.Count ? cells[i] : "";
    }

    private List<JsonArrayRow> Rows(string path) =>
        [.. D.A(path).Select(r => new JsonArrayRow(r is System.Text.Json.Nodes.JsonArray a ? [.. a.Select(MockData.S)] : [MockData.S(r)]))];
}
