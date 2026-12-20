using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §2 character select and §3 the in-wave HUD.
public sealed partial class MockupPages
{
    // ------------------------------------------------------------------ §2 character select

    private void SelectPage(UiCanvas c, int sub, int n)
    {
        Grid(c);
        // Top strip: title · ReadyBar centre · difficulty chip + run setup right.
        float th = MathF.Max(48, Line(TTitle));
        Ui.TextMid(c, new Vector2(X0, Top), th, "SELECT SUBJECTS", TTitle, Ui.Txt, Ui.Bold, 360);
        string setup = "≡ Run setup";
        float sw = Ui.Width(setup, TMin, Ui.Bold), dw = ChipWidth("NORMAL", G.Diamond);
        Ui.TextMid(c, new Vector2(X1 - sw, Top), th, setup, TMin, Ui.Txt2, Ui.Bold);
        Chip(c, new Vector2(X1 - sw - S3 - dw, Top + (th - ChipH) / 2), ChipKind.Difficulty, "NORMAL", G.Diamond);
        bool[] ready = [true, false, false, false];
        float rbx = 410, rbw = X1 - sw - S3 - dw - S4 - rbx;
        ReadyBar(c, new Rect2(rbx, Top + (th - ReadyBarH) / 2, rbw, ReadyBarH), ready, n, n == 4 ? D.S("select.waiting") : "waiting on ● P1");
        float ry = Top + th + 16;
        c.DrawLine(new Vector2(X0, ry), new Vector2(X1, ry), Ui.Rule, 1);
        // Roster: 7 tiles of 120 (6 subjects + Random), or 20 of 96 in two rows (:2). GAP: RosterTile.
        List<JsonArrayRow> roster = Rows("select.roster");
        int count = sub == 0 ? roster.Count : 20;
        float tile = sub == 0 ? 120 : 96, gap = sub == 0 ? 12 : 8;
        int perRow = sub == 0 ? count : 10;
        float rowW = perRow * tile + (perRow - 1) * gap, rx0 = (Ui.W - rowW) / 2, rty = ry + 16;
        int[] focus = n == 1 ? [2] : [0, 1, 3, 4];
        var tiles = new List<Rect2>();
        for (int i = 0; i < count; i++)
        {
            var r = new Rect2(rx0 + (i % perRow) * (tile + gap), rty + (i / perRow) * (tile + gap), tile, tile);
            tiles.Add(r);
            JsonArrayRow e = roster[i % roster.Count];
            string name = sub == 0 ? e[0] : $"Subj {i + 1:00}"; // :2 = 20 dummy tiles (launch-size roster)
            bool locked = e[2] == "true";
            Dashed(c, r, Ui.LineIdle);
            int textLines = sub == 0 && e[1].Length > 0 ? 2 : 1;
            float sil = MathF.Max(16, tile - S1 * 3 - Line(TMin) * textLines);
            Ui.BodySlot(c, new Vector2(r.Position.X + (tile - Ui.BodySlotWidth(sil)) / 2, r.Position.Y + S1), sil, null);
            if (locked) Ui.Draw(c, G.Lock, new Vector2(r.End.X - IconMin - S1, r.Position.Y + S1), IconMin, Ui.Txt);
            float ny = r.End.Y - Line(TMin) * textLines - S1;
            Ui.Text(c, new Vector2(r.Position.X + S1, ny), name, TMin, locked ? Ui.Txt2 : Ui.Txt, Ui.Bold, tile - 2 * S1, HorizontalAlignment.Center);
            if (textLines == 2) Ui.Text(c, new Vector2(r.Position.X + S1, ny + Line(TMin)), e[1], TMin, Ui.Txt2, null, tile - 2 * S1, HorizontalAlignment.Center);
        }
        if (Ui.Fits("GAP: RosterTile", TMin, rx0 - X0 - S2, Ui.Bold)) Ui.Text(c, new Vector2(X0, rty), "GAP: RosterTile", TMin, Ui.Txt2, Ui.Bold, rx0 - X0 - S2);
        else Ui.Text(c, new Vector2(X1 - Ui.Width("GAP: RosterTile", TMin, Ui.Bold), rty - Line(TMin) - 6), "GAP: RosterTile", TMin, Ui.Txt2, Ui.Bold);
        for (int p = 0; p < n; p++) Bracket(c, tiles[Math.Min(focus[p], tiles.Count - 1)], p);
        // Columns: 4 × 295 at x 38 / 341 / 644 / 947 (y 320–776).
        float cy = MathF.Max(sub == 0 ? 320 : 0, tiles[^1].End.Y + 24);
        for (int i = 0; i < 4; i++)
        {
            Rect2 col = Column(i, cy, Bottom);
            if (i >= n) { PlayerFrame(c, col, i, FrameState.Empty, "", T, i == 2); continue; }
            SelectColumn(c, col, i, n);
        }
    }

    /// <summary>One player's select column (§2): header, portrait, name + role, stat mods, rule, Tips stepper, weapon, leans, hints.</summary>
    private void SelectColumn(UiCanvas c, Rect2 col, int p, int n)
    {
        // 4P: P1 ready as Baseline · P2 browsing Bulwark · P3 on locked Sightline · P4 in Details (page 2) of Cryo Failure. 1P: browsing Triage.
        string ch = n == 1 ? "Triage" : new[] { "Baseline", "Bulwark", "Sightline", "Cryo Failure" }[p];
        bool readyP = n > 1 && p == 0, locked = ch == "Sightline";
        Rect2 body = PlayerFrame(c, col, p, readyP ? FrameState.Ready : FrameState.Active, D.S($"cast.{p}.device"), T, Kb(p));
        string k = $"select.chars.{ch}";
        float x = body.Position.X, w = body.Size.X, y = body.Position.Y;
        float hintTop = body.End.Y - HintH;
        // Portrait 128 (GAP: Portrait) with name, role and weapon to its right.
        float ps = MathF.Min(128, (hintTop - y) * 0.36f);
        Rect2 portrait = new(x, y, ps, ps);
        if (locked)
        {
            Dashed(c, portrait, Ui.LineIdle);
            Ui.BodySlot(c, portrait.Position + new Vector2((ps - Ui.BodySlotWidth(ps * 0.7f)) / 2, ps * 0.15f), ps * 0.7f, null);
            Ui.Draw(c, G.Lock, portrait.Position + new Vector2(S1, S1), IconMin, Ui.Txt);
        }
        else GapInline(c, portrait, "Portrait");
        float rx = x + ps + S2, rw = w - ps - S2, ty = y;
        Ui.Block nb = Ui.Layout(ch, TNum, rw, Line(TNum) * 2 + 1, Ui.Bold, 2);
        Ui.Draw(c, new Vector2(rx, ty), nb, locked ? Ui.Txt2 : Ui.Txt, rw);
        ty += nb.Height + S1;
        string role = Rows("select.roster").FirstOrDefault(r => r[0] == ch)?[1] ?? "";
        if (role.Length > 0) { Chip(c, new Vector2(rx, ty), ChipKind.Family, role, maxW: rw); ty += ChipH + S1; }
        string weapon = D.S(k + ".weapon");
        if (ty + Line(TMin) <= y + ps + 2)
        {
            bool aimed = weapon.Contains("AIMED");
            Ui.Draw(c, aimed ? G.Aimed : G.Auto, new Vector2(rx, ty + (Line(TMin) - IconMin) / 2), IconMin, Ui.Txt2);
            Ui.Text(c, new Vector2(rx + IconMin + S1, ty), FitName(weapon.Split(" · ")[0], rw - IconMin - S1, TMin), TMin, Ui.Txt2, null, rw - IconMin - S1);
        }
        y += ps + S2;
        // Locked: the goal line (type.min, was 20 px: floor fix) instead of the stat lines.
        if (locked)
        {
            y += TextBlock(c, new Rect2(x, y, w, Line(TMin) * 2), D.S(k + ".goal"), TMin, Ui.Txt) + S1;
            Meter(c, new Rect2(x, y, w, 8), 0.5f, Ui.PlayerColor(p));
            y += 8 + S2;
        }
        else
        {
            List<JsonArrayRow> stats = Rows(k + ".stats");
            int show = Big ? 1 : 3;
            foreach (JsonArrayRow s in stats.Take(show))
            {
                StatDelta(c, new Rect2(x, y, w, DeltaH(Evolve.Client.Ui.Kit.DeltaVariant.Inline)), Evolve.Client.Ui.Kit.DeltaVariant.Inline, s[0], s[1], s[2], "", int.Parse(s[3]));
                y += Line(TMin);
            }
            if (stats.Count > show) { Ui.Text(c, new Vector2(x, y), $"+{stats.Count - show} more → Info", TMin, Ui.Txt2, null, w); y += Line(TMin); }
            c.DrawLine(new Vector2(x, y + S1), new Vector2(x + w, y + S1), Ui.Rule, 1);
            y += S2;
            y += TextBlock(c, new Rect2(x, y, w, Line(TMin) * 2), Big ? "Rule → Ⓨ Info" : D.S(k + ".rule"), TMin, Ui.Txt) + S1;
        }
        // Tips row as a Stepper (was a sentence at 20 px: floor fix + kit port).
        float sh = StepperH;
        if (y + sh <= hintTop - Line(TMin) - S1)
        {
            Stepper(c, new Rect2(x, y, w, sh), "Tips", n == 1 || p == 1 ? "ON" : "OFF", StepperState.Wrap);
            y += sh + S1;
        }
        // Leans (GAP: StrainMark; legacy draw).
        string leans = D.S(k + ".leans");
        if (y + Line(TMin) <= hintTop)
        {
            string strain = leans.Contains("Cryo") ? "Cryo" : leans.Contains("Graft") ? "Graft" : leans.Contains("Neural") ? "Neural" : leans.Contains("Carapace") ? "Carapace" : "";
            float lx = x;
            if (strain.Length > 0) lx += StrainMark(c, strain, 0, false, new Vector2(x, y + (Line(TMin) - IconMin) / 2), IconMin, false) + S1;
            Ui.Text(c, new Vector2(lx, y), leans.Replace("◯ ", ""), TMin, Ui.Txt2, null, x + w - lx);
        }
        (string, string)[] hints = readyP ? [("B", "Not ready"), ("Y", "Info")] : locked ? [("Y", "How to unlock"), ("X", "Ctrl")] : [("A", "Ready"), ("Y", "Info"), ("X", "Ctrl"), ("View", "Tips")];
        bool modal = n == 4 && p == 3;
        if (!modal) HintBar(c, new Rect2(x, hintTop, w, HintH), hints, Kb(p));
        // P4: the Details modal in its own column, page 2 of 3.
        if (modal)
        {
            var mr = new Rect2(col.Position.X + S1, body.Position.Y - S1, col.Size.X - 2 * S1, body.End.Y - body.Position.Y - HintH - S1);
            Rect2 mb = Modal(c, mr, "CRYO FAILURE", 1, 3, false);
            List<string> det = D.Strs(k + ".details");
            float my = mb.Position.Y;
            my += Caps(c, new Vector2(mb.Position.X, my), det.ElementAtOrDefault(0) ?? "", mb.Size.X) + S1;
            TextBlock(c, new Rect2(mb.Position.X, my, mb.Size.X, mb.End.Y - my), det.ElementAtOrDefault(1) ?? "", TBody, Ui.Txt);
            HintBar(c, new Rect2(x, hintTop, w, HintH), [("B", "Close"), ("LB", ""), ("RB", "Page")], Kb(p));
        }
    }

    // ------------------------------------------------------------------ §3 in-wave HUD

    private void HudPage(UiCanvas c, int sub, int n)
    {
        Arena(c, n, false);
        _gapLine = Ui.Txt2;
        try { HudBody(c, sub, n); }
        finally { _gapLine = null; }
    }

    private void HudBody(UiCanvas c, int sub, int n)
    {
        float k = Ui.TextScale - 1f;
        float pw = MathF.Round(236 + k * 153), ph = MathF.Round(80 + k * 40);
        Rect2[] corners = [new(64, 40, pw, ph), new(1216 - pw, 40, pw, ph), new(64, 760 - ph, pw, ph), new(1216 - pw, 760 - ph, pw, ph)];
        for (int p = 0; p < n; p++) HudPanel(c, corners[p], p, n, sub);
        // 1P: the build strip under the panel (GAP: BuildStrip; Auto = on) + second-wind pip.
        if (n == 1)
        {
            var bs = new Rect2(64, corners[0].End.Y + 8, MathF.Max(pw, 300), 36 + Line(TMin));
            Rect2 a = Gap(c, bs, "BuildStrip (in-wave, 1P)");
            BuildStripSketch(c, new Rect2(a.Position.X, a.Position.Y, a.Size.X, 36), 0, 36);
        }
        // Objective line + limit track (or the boss block) centred at y 40.
        if (sub == 1) BossBlock(c, n);
        else if (sub == 0) ObjectiveBlock(c, n);
        if (sub == 2)
        {
            float iw = Ui.Width(D.S("hud.intro"), TTitle, Ui.Bold) + 2 * S5;
            Ui.Box(c, new Rect2((Ui.W - iw) / 2, 300 - S2, iw, Line(TTitle) + 2 * S2), Ui.ScrimHud, null, 0, RMd);
            Ui.TextMid(c, new Vector2(0, 300), Line(TTitle), D.S("hud.intro"), TTitle, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
            List<string> recap = D.Strs("hud.recap");
            for (int p = 0; p < n; p++)
            {
                Rect2 cr = corners[p];
                float cyy = p < 2 ? cr.End.Y + 8 + (n == 1 ? 36 + Line(TMin) + 8 : 0) : cr.Position.Y - 8 - ChipH;
                Chip(c, new Vector2(cr.Position.X, cyy), ChipKind.Status, recap[p]);
            }
        }
        if (sub != 2) WorldWidgets(c, n);
        // Edge pointer to an open vent at the right edge (GAP: EdgePointer).
        if (sub == 0)
        {
            var ep = new Rect2(1216 - 64, 380, 64, 44);
            Dashed(c, ep, GapLine);
            Color hostile = Theme.C(UiTokens.HudHostile);
            Ui.Frame(c, new Rect2(ep.Position + new Vector2(6, 16), new Vector2(40, 24)), hostile, 2, RSm);
            c.DrawColoredPolygon([new(ep.End.X - 4, ep.Position.Y + 28), new(ep.End.X - 14, ep.Position.Y + 20), new(ep.End.X - 14, ep.Position.Y + 36)], hostile);
        }
        string legend = "Dashed = GAP for N2: HudPanel · ObjectiveLine · world widgets · EdgePointer" + (n == 1 ? " · BuildStrip" : "") + (sub == 2 ? "" : " · limit rail = legacy draw");
        var lr = new Rect2(330, 772 - Line(TMin) * 2 - S1, 620, Line(TMin) * 2 + S1);
        Ui.Box(c, lr, Ui.ScrimHud, null, 0, RSm);
        TextBlock(c, lr, legend, TMin, Ui.Txt2);
    }

    /// <summary>A corner panel (GAP: HudPanel): plate, 4 px owner bar, shape + name, HP meter + number, coin, ⇧n, XP line; states normal · low · OUT/REVIVING.</summary>
    private void HudPanel(UiCanvas c, Rect2 r, int p, int n, int sub)
    {
        int hp = D.I($"hud.hp.{p}.0"), max = D.I($"hud.hp.{p}.1");
        bool @out = n > 1 && p == 1, low = n > 1 && p == 2;
        Color pc = Ui.PlayerColor(p);
        Ui.Box(c, r, Ui.Panel with { A = 0.78f }, null, 0, RMd);
        c.DrawRect(new Rect2(r.Position, new Vector2(4, r.Size.Y)), @out ? Ui.LineIdle : pc);
        Dashed(c, r.Grow(3), GapLine);
        float x = r.Position.X + 12, w = r.Size.X - 20, y = r.Position.Y + 6;
        float lh = Line(TMin);
        Ui.Draw(c, Ui.Shape(p), new Vector2(x, y + (lh - IconMin) / 2), IconMin, @out ? Ui.Txt2 : pc);
        float nx = x + IconMin + S1;
        nx += Ui.Text(c, new Vector2(nx, y), $"P{p + 1}", TMin, Ui.Txt, Ui.Bold) + S1;
        string money = D.S($"cast.{p}.money");
        float mw = Ui.Width(money, TMin, Ui.Bold);
        string lvl = D.I($"cast.{p}.picks") is int pk && pk > 0 ? $"⇧{pk}" : "";
        float lw = lvl.Length > 0 ? Ui.Width(lvl, TMin, Ui.Bold) + S2 : 0;
        Ui.Text(c, new Vector2(r.End.X - 8 - mw, y), money, TMin, Ui.Txt, Ui.Bold);
        Ui.Draw(c, G.Coin, new Vector2(r.End.X - 8 - mw - S1 - IconMin, y + (lh - IconMin) / 2), IconMin, Ui.Txt2);
        if (lw > 0) Ui.Text(c, new Vector2(r.End.X - 8 - mw - S1 - IconMin - lw, y), lvl, TMin, Ui.Txt, Ui.Bold);
        float nameRoom = r.End.X - 8 - mw - S1 - IconMin - lw - S2 - nx;
        string nm = FitName(Short(p), nameRoom, TMin);
        if (nm.Length > 0) Ui.Text(c, new Vector2(nx, y), nm, TMin, Ui.Txt2, null, nameRoom);
        y += lh + 2;
        float rowH = Line(TLabel);
        if (@out)
        {
            float ow = Ui.TextMid(c, new Vector2(x, y), rowH, "OUT", TLabel, Ui.Txt, Ui.Bold) + S2;
            float rw2 = Ui.TextMid(c, new Vector2(x + ow, y), rowH, "REVIVING", TMin, Ui.Txt2, Ui.Bold) + S2;
            Meter(c, new Rect2(x + ow + rw2, y + rowH / 2 - 4, MathF.Max(8, r.End.X - 8 - x - ow - rw2), 8), 0.6f, Ui.PlayerColor(2));
        }
        else
        {
            string hpText = $"{hp}";
            float hw = Ui.Width(hpText, TLabel, Ui.Bold);
            Ui.TextMid(c, new Vector2(x, y), rowH, hpText, TLabel, Ui.Txt, Ui.Bold);
            Ui.TextMid(c, new Vector2(x + hw + 2, y), rowH, $"/{max}", TMin, Ui.Txt2);
            float bx = x + hw + 2 + Ui.Width($"/{max}", TMin) + S2;
            Meter(c, new Rect2(bx, y + rowH / 2 - 5, r.End.X - 8 - bx, 10), max > 0 ? (float)hp / max : 0, low ? Ui.Txt : Ui.Txt, 0, false);
            if (low) Ui.Frame(c, r, Ui.Txt.Lerp(pc, 0.5f), FocusW, RMd); // low HP: the pulse (frozen here); hatched with reduced motion
        }
        c.DrawRect(new Rect2(r.Position.X + 4, r.End.Y - 3, (r.Size.X - 4) * D.F($"cast.{p}.xp"), 3), pc);
        // P4: an H1 contextual hint above its bottom panel (cap 2 lines).
        if (n == 4 && p == 3 && sub == 0)
        {
            float hw2 = r.Size.X + 40;
            var hr = new Rect2(r.End.X - hw2, r.Position.Y - 8 - Line(TBody) * 2, hw2, Line(TBody) * 2);
            Ui.Box(c, hr, Ui.Tooltip with { A = 0.85f }, null, 0, RSm);
            Ui.Element(c, "element:" + D.S("hud.hintElements.0"), hr.Position + new Vector2(S2, S1), IconMin);
            Ui.Element(c, "element:" + D.S("hud.hintElements.1"), hr.Position + new Vector2(S2 + IconMin + 2, S1), IconMin);
            TextBlock(c, new Rect2(hr.Position + new Vector2(S2 * 2 + IconMin * 2, 0), hr.Size - new Vector2(S2 * 3 + IconMin * 2, 0)), D.S("hud.hint"), TBody, Ui.Txt);
        }
    }

    /// <summary>The objective line (GAP: ObjectiveLine) over the limit track (legacy draw: <c>ObjectiveHud.Track</c>).</summary>
    private void ObjectiveBlock(UiCanvas c, int n)
    {
        float w = 512, x = (Ui.W - w) / 2, y = 40;
        float h = Line(TMin) + Line(TLabel) + 32 + 8;
        var box = new Rect2(x, y, w, MathF.Max(112, h + Line(TMin)));
        Ui.Box(c, box, Ui.ScrimHud, null, 0, RSm);
        Rect2 a = Gap(c, box, "ObjectiveLine + LimitTrack");
        float yy = a.Position.Y;
        Ui.Text(c, new Vector2(x, yy), D.S("hud.row0"), TMin, Ui.Txt2, Ui.Bold, w, HorizontalAlignment.Center);
        yy += Line(TMin);
        string row1 = D.S("hud.row1");
        float r1w = Ui.Width(row1, TLabel, Ui.Bold) + S3 + 5 * 14;
        float cx = x + (w - r1w) / 2;
        cx += Ui.Text(c, new Vector2(cx, yy), row1, TLabel, Ui.Txt, Ui.Bold, w - 80) + S3;
        for (int i = 0; i < 5; i++)
        {
            var pip = new Rect2(cx + i * 14, yy + Line(TLabel) / 2 - 5, 10, 10);
            if (i < 2) c.DrawRect(pip, Ui.Txt); else Ui.Frame(c, pip, Ui.Txt2, 1.5f, 1);
        }
        if (n > 1) Chip(c, new Vector2(box.End.X + S2, yy), ChipKind.Count, "×1", G.Flag);
        yy += Line(TLabel) + 4;
        var rail = new Rect2(x + 40, yy + 6, w - 200, 10);
        ObjectiveHud.Track(c, rail, new WaveLimitView(1260, 2400, 1680, 1200, 120, 2160, 4, 3, 60), true);
        Chip(c, new Vector2(rail.End.X + S3, yy), ChipKind.Status, D.S("hud.chip"));
        Legacy(c, new Rect2(x, box.End.Y + 2, w, 1), "legacy draw: limit rail");
    }

    /// <summary>The boss block (GAP: BossBlock): name, phase, sync row, zone map, limit track, fail chip. Caps at 576 px at 130% (§3 risk).</summary>
    private void BossBlock(UiCanvas c, int n)
    {
        float w = Big ? 576 : 590, x = (Ui.W - w) / 2, y = 40;
        float h = MathF.Max(120, Line(TMin) * 2 + Line(TLabel) + 40);
        var box = new Rect2(x, y, w, h);
        Ui.Box(c, box, Ui.ScrimHud, null, 0, RSm);
        Rect2 a = Gap(c, box, "BossBlock");
        float yy = a.Position.Y;
        string head = $"{D.S("hud.boss.name")} · {D.S("hud.boss.phase")}";
        Ui.Text(c, new Vector2(x, yy), head, TLabel, Ui.Txt, Ui.Bold, w, HorizontalAlignment.Center);
        yy += Line(TLabel);
        // Sync row + zone map (3 zones; 1 synced).
        string sync = D.S("hud.boss.sync");
        float sw = Ui.Width(sync, TMin, Ui.Bold), zx = x + (w - sw - S3 - 3 * 28) / 2;
        for (int i = 0; i < 3; i++)
        {
            var z = new Rect2(zx + i * 28, yy + 3, 22, 20);
            if (i == 0) c.DrawRect(z, Theme.C(UiTokens.HudZone)); else Ui.Frame(c, z, Theme.C(UiTokens.HudZone), 1.5f, 2);
        }
        Ui.Text(c, new Vector2(zx + 3 * 28 + S3, yy), sync, TMin, Ui.Txt, Ui.Bold);
        yy += Line(TMin) + 4;
        var rail = new Rect2(x + 40, yy + 6, w - 290, 10);
        ObjectiveHud.Track(c, rail, new WaveLimitView(1500, 2400, -1, -1, 0, 2160, 0, 0, 0), false);
        Chip(c, new Vector2(rail.End.X + S3, yy), ChipKind.Status, D.S("hud.boss.fail"));
    }

    /// <summary>In-world widgets drawn in 2D at fixed points (GAP: world widgets): HP bars, revive marker + arc, aim laser + reticle, AUTO ring.</summary>
    private void WorldWidgets(UiCanvas c, int n)
    {
        Vector2[] at = n == 1 ? [new(640, 385)] : [new(575, 345), new(705, 345), new(575, 420), new(705, 420)];
        // HP bars 42 × 8 above P1 and P3 (P3 pulsing low).
        void HpBar(Vector2 p, float share, bool low)
        {
            var r = new Rect2(p + new Vector2(-21, -52), new Vector2(42, 8));
            Meter(c, r, share, Ui.Txt);
            if (low) Ui.Frame(c, r.Grow(2), Ui.Txt, 1.5f, 2);
            Dashed(c, r.Grow(5), GapLine);
        }
        HpBar(at[0], 0.7f, false);
        // P1 aim: live laser + tip reticle.
        Vector2 tip = at[0] + new Vector2(170, -110);
        c.DrawLine(at[0] + new Vector2(14, -10), tip, Ui.PlayerColor(0) with { A = 0.85f }, 2);
        c.DrawArc(tip, 10, 0, Mathf.Tau, 24, Ui.PlayerColor(0), 2, true);
        Dashed(c, new Rect2(tip - new Vector2(16, 16), new Vector2(32, 32)), GapLine);
        if (n == 1) return;
        HpBar(at[2], 0.2f, true);
        // P2 out: revive marker + channel arc at 60% with P3's shape on the ring.
        Vector2 m = at[1];
        c.DrawArc(m, 26, 0, Mathf.Tau, 32, Ui.PlayerColor(1) with { A = 0.6f }, 2, true);
        c.DrawArc(m, 32, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * 0.6f, 32, Ui.PlayerColor(2), 4, true);
        Ui.Draw(c, Ui.Shape(2), m + new Vector2(32, -40), IconMin, Ui.PlayerColor(2));
        Ui.Text(c, m + new Vector2(-60, 34), "REVIVING", TMin, Ui.Txt, Ui.Bold, 120, HorizontalAlignment.Center);
        Dashed(c, new Rect2(m - new Vector2(60, 44), new Vector2(120, 108)), GapLine);
        // P4 idle: the AUTO ring + lock brackets on its target.
        Vector2 q = at[3];
        c.DrawArc(q, 30, 0, Mathf.Tau, 32, Ui.PlayerColor(3), 2, true);
        Ui.Text(c, q + new Vector2(34, -12), "AUTO", TMin, Ui.Txt, Ui.Bold);
        Bracket(c, new Rect2(1030, 310, 52, 52), 3);
        Dashed(c, new Rect2(q - new Vector2(36, 36), new Vector2(150, 72)), GapLine);
    }

    /// <summary>A build strip sketch (GAP: BuildStrip): the body map, then strain marks with pips.</summary>
    private void BuildStripSketch(CanvasItem c, Rect2 r, int p, float h)
    {
        var occ = D.N($"implants.{p}") is System.Text.Json.Nodes.JsonObject o
            ? o.Where(kv => MockData.S(kv.Value).Length > 0).Select(kv => "slot:" + kv.Key.ToLowerInvariant()).ToList() : [];
        float x = r.Position.X;
        x += Ui.BodySlot(c, new Vector2(x, r.Position.Y + (r.Size.Y - h) / 2), h, null, occ) + S2;
        float s = MathF.Min(IconMin, r.Size.Y);
        foreach (JsonArrayRow st in Rows($"strains.{p}"))
        {
            float need = s * 2 + S2;
            if (x + need > r.End.X) { Ui.Text(c, new Vector2(x, r.Position.Y + (r.Size.Y - Line(TMin)) / 2), "+", TMin, Ui.Txt2); break; }
            x += StrainMark(c, st[0], int.Parse(st[1]), false, new Vector2(x, r.Position.Y + (r.Size.Y - s) / 2), s, true) + S2;
        }
    }
}
