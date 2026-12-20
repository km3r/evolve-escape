using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Client.Ui.Kit;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §4–§5: the break frame every break page shares: backdrop, quadrants (solver), player frames with the header, tabs,
// the 1P rail (GAP: BuildRail), the 2P–4P strip (GAP: BuildStrip), the tip line (GAP: TipLine), hints and the shared strip.
public sealed partial class MockupPages
{
    /// <summary>One player's break panel: the regions a section draws into.</summary>
    private sealed record BreakPanel(int P, Rect2 Frame, Rect2 Section, Rect2? Rail, Rect2 Tip, Rect2 Strip, Rect2 Hints, SizeClass Size, Rect2? Banner = null)
    {
        public bool Large => Size == SizeClass.L;
        public bool Small => Size == SizeClass.S;
    }

    private static readonly string[] SectionIds = ["PICKS", "SHOP", "BUILD", "TRADE", "READY"];

    /// <summary>Options for <see cref="BreakFrame"/>.</summary>
    private sealed record BreakOpts(bool Exchange = false, bool Prep = false, bool TwoTabRows = false, Func<int, string>? SectionOf = null,
        Func<int, FrameState>? StateOf = null, string Strip = "", bool[]? Ready = null, bool RailWeapons = true, Func<int, bool>? BannerOf = null);

    /// <summary>
    /// Draw the break frame for <paramref name="n"/> players (§4: 1P panel x 26–1254 with the rail; 2P halves under a 36 px
    /// strip; 3–4P quadrants of 596 × 352 around the centre strip / the 3P shared quadrant) and return each player's regions.
    /// </summary>
    private List<BreakPanel> BreakFrame(UiCanvas c, int n, string section, BreakOpts o)
    {
        if (o.Prep) Grid(c);
        else Arena(c, n, true);
        QuadrantLayout q = Quad(n);
        bool[] ready = o.Ready ?? [false, false, false, false];
        string next = o.Prep ? D.S("prep.line") : D.S("run.nextShort") + " · ◈ " + D.S("run.difficulty");
        if (q.Strip is RectF s) ReadyBar(c, R(s), ready, n, o.Strip.Length > 0 ? o.Strip : next);
        var panels = new List<BreakPanel>();
        for (int i = 0; i < n; i++)
        {
            int p = i;
            Rect2 fr = n == 1 ? new Rect2(26, 14, 1228, 772) : R(q.Panels[i].Rect);
            SizeClass size = n == 1 ? SizeClass.L : q.Panels[i].Size;
            FrameState st = o.StateOf?.Invoke(p) ?? FrameState.Active;
            string sec = o.SectionOf?.Invoke(p) ?? section;
            panels.Add(BreakPlayer(c, p, fr, size, st, sec, o, n));
        }
        if (q.SharedQuadrant is RectF sq) SharedQuadrant(c, R(sq), ready, n);
        return panels;
    }

    private BreakPanel BreakPlayer(UiCanvas c, int p, Rect2 fr, SizeClass size, FrameState st, string section, BreakOpts o, int n)
    {
        bool large = size == SizeClass.L;
        // Header extras (right to left): READY chip, ◎ money, the next-wave line (1P); Lv + XP after the name.
        float hh = FrameHeader;
        float right = fr.End.X - S3, extras = 0;
        bool readyState = st == FrameState.Ready;
        float readyW = readyState ? Ui.Width("READY", TMin, Ui.Bold) + IconMin + S2 + S3 : MathF.Max(large ? 132 : 108, Ui.Width("READY", TLabel, Ui.Bold) + IconMin + S3 * 2);
        extras += readyW + S3;
        string money = D.S($"cast.{p}.money");
        float mw = Ui.Width(money, TLabel, Ui.Bold) + IconMin + S1;
        extras += mw + S3;
        string next = o.Prep ? D.S("prep.line") : D.S("run.next");
        float nw = large ? Ui.Width(next, TMin) + S3 : 0;
        extras += nw;
        string lv = $"Lv {D.I($"cast.{p}.level")}";
        float lvW = Ui.Width(lv, TMin) + S1 + 56 + S3;
        float left = fr.Position.X + S3 + IconMin + S2 + Ui.Width($"P{p + 1}", TLabel, Ui.Bold) + S2;
        float room = fr.End.X - S3 - extras - S3 - left; // between "Pn" and the right-hand extras
        // Reflow: name + Lv + XP meter, else name + Lv, else the name's first word + Lv, else Lv alone (never "…").
        string name = FitName(Name(p), room - lvW, TLabel);
        bool meter = name.Length > 0 || room >= lvW;
        if (name.Length == 0) { name = FitName(Name(p), room - Ui.Width(lv, TMin) - S3, TLabel); meter = false; }
        Rect2 body = PlayerFrame(c, fr, p, st, name, T, Kb(p));
        float lx = left + (name.Length > 0 ? Ui.Width(name, TLabel) + S3 : 0);
        if (lx + Ui.Width(lv, TMin) <= left + room)
        {
            Ui.TextMid(c, new Vector2(lx, fr.Position.Y), hh, lv, TMin, Ui.Txt2);
            if (meter && lx + lvW <= left + room + S3) Meter(c, new Rect2(lx + Ui.Width(lv, TMin) + S1, fr.Position.Y + hh / 2 - 3, 56, 6), D.F($"cast.{p}.xp"), Ui.PlayerColor(p));
        }
        // Right: READY chip (unless the frame already says READY), money, next line.
        float rx = right;
        if (!readyState)
        {
            var rr = new Rect2(rx - readyW, fr.Position.Y + (hh - MathF.Min(36, hh - 4)) / 2, readyW, MathF.Min(36, hh - 4));
            Ui.Box(c, rr, Ui.ButtonBg, Ui.LineIdle, Hair, RSm);
            Ui.Frame(c, new Rect2(rr.Position + new Vector2(S2, (rr.Size.Y - 16) / 2), new Vector2(16, 16)), Ui.Txt2, 1.5f, 2);
            Ui.TextMid(c, rr.Position + new Vector2(S2 + 16 + S2, 0), rr.Size.Y, "READY", TLabel, Ui.Txt, Ui.Bold, rr.Size.X - S2 * 3 - 16);
        }
        rx -= readyW + S3;
        Ui.TextMid(c, new Vector2(rx - Ui.Width(money, TLabel, Ui.Bold), fr.Position.Y), hh, money, TLabel, Ui.Txt, Ui.Bold);
        Ui.Draw(c, G.Coin, new Vector2(rx - mw, fr.Position.Y + (hh - IconMin) / 2), IconMin, Ui.Txt2);
        rx -= mw + S3;
        if (large) Ui.TextMid(c, new Vector2(rx - nw + S3, fr.Position.Y), hh, next, TMin, Ui.Txt2);
        // Regions.
        float hintsH = HintH, tipH = Line(TMin), stripH = MathF.Max(28, Line(TMin) + 6);
        Rect2 hints, tip, strip, tabs;
        Rect2? rail = null, banner = null;
        float tabsH = TabsH * (o.TwoTabRows ? 2 : 1);
        float bannerH = o.BannerOf?.Invoke(p) == true ? MathF.Max(32, Line(TMin) + 10) : 0;
        if (large)
        {
            hints = new Rect2(X0, 768 - hintsH, X1 - X0, hintsH);
            tip = new Rect2(X0, hints.Position.Y - S3 - tipH, 800, tipH);
            if (bannerH > 0) banner = new Rect2(X0, body.Position.Y + S1, 800, bannerH);
            tabs = new Rect2(X0, body.Position.Y + S2 + bannerH, 800, tabsH);
            rail = new Rect2(862, tabs.Position.Y + TabsH / 2, X1 - 862, tip.End.Y - tabs.Position.Y - TabsH / 2);
            strip = new Rect2(X0, tip.Position.Y, 0, 0);
        }
        else
        {
            hints = new Rect2(body.Position.X, body.End.Y - hintsH, body.Size.X, hintsH);
            strip = new Rect2(body.Position.X, hints.Position.Y - S1 - stripH, body.Size.X, stripH);
            tip = new Rect2(body.Position.X, strip.Position.Y - S1 - tipH, body.Size.X, tipH);
            if (bannerH > 0) banner = new Rect2(body.Position.X, body.Position.Y - S1, body.Size.X, bannerH);
            tabs = new Rect2(body.Position.X, body.Position.Y + (bannerH > 0 ? bannerH : 0), body.Size.X, tabsH);
        }
        BreakTabs(c, tabs, p, section, o, n);
        var sectionR = new Rect2(tabs.Position.X, tabs.End.Y + (large ? S4 : S1), tabs.Size.X, tip.Position.Y - tabs.End.Y - (large ? S4 + S2 : S1 * 2));
        var panel = new BreakPanel(p, fr, sectionR, rail, tip, strip, hints, size, banner);
        if (rail is Rect2 rr2) BuildRail(c, rr2, p, o.RailWeapons, section);
        else if (strip.Size.Y > 0) BuildStrip(c, strip, p, n);
        TipLine(c, tip, section);
        return panel;
    }

    /// <summary>
    /// The tabs (§4): PICKS ⇧n · SHOP · BUILD ⛓n · TRADE ✉n (Exchange breaks) · READY. C3 (a): when the words don't fit,
    /// non-current tabs show glyph + badge and the current one glyph + word; <see cref="BreakOpts.TwoTabRows"/> = alt (b).
    /// </summary>
    private void BreakTabs(UiCanvas c, Rect2 r, int p, string section, BreakOpts o, int n)
    {
        int picks = D.I($"cast.{p}.picks");
        var ids = SectionIds.Where(id => id != "TRADE" || o.Exchange).ToList();
        string Badge(string id) => id switch
        {
            "PICKS" => picks > 0 ? $"⇧{picks}" : "✓",
            "BUILD" => p == 0 ? "⛓2" : p == 1 ? "⛓1" : "",
            "TRADE" => p == 2 ? "1" : "", // ✉ falls back to a colour emoji in the font: an atlas glyph is a §13.3 gap
            _ => "",
        };
        string Glyph(string id) => id switch { "SHOP" => G.Coin, "BUILD" => G.Chain, "TRADE" => G.Link, "READY" => G.Check, _ => G.None };
        TabState State(string id) => id == section ? TabState.Current : o.Prep && id is "SHOP" or "BUILD" ? TabState.Disabled : TabState.Available;
        Color owner = Ui.PlayerColor(p);
        if (o.TwoTabRows)
        {
            int half = (ids.Count + 1) / 2;
            float h = r.Size.Y / 2;
            Tabs(c, new Rect2(r.Position, new Vector2(r.Size.X, h)), [.. ids.Take(half).Select(id => new TabItem(id, Badge(id), State(id)))], owner);
            Tabs(c, new Rect2(r.Position + new Vector2(0, h), new Vector2(r.Size.X * (ids.Count - half) / half, h)), [.. ids.Skip(half).Select(id => new TabItem(id, Badge(id), State(id)))], owner);
            return;
        }
        float tw = r.Size.X / ids.Count;
        bool fits = ids.All(id => Ui.FitsAt(Badge(id).Length > 0 ? $"{id} {Badge(id)}" : id, Ui.Scaled(TMin), tw - 4, Ui.Bold));
        if (fits)
        {
            Tabs(c, r, [.. ids.Select(id => new TabItem(id, Badge(id), State(id)))], owner);
            return;
        }
        // C3 (a): glyph + badge for the others, glyph + word for the current tab.
        Tabs(c, r, [.. ids.Select(id => new TabItem(id == section ? id : "", "", State(id)))], owner);
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            if (id == section) continue;
            string g = Glyph(id), b = Badge(id);
            float w = (g.Length > 0 ? IconMin : 0) + (b.Length > 0 ? S1 + Ui.Width(b, TMin, Ui.Bold) : 0);
            float x = r.Position.X + i * tw + (tw - w) / 2, mid = r.Position.Y + r.Size.Y / 2;
            Color col = State(id) == TabState.Disabled ? Ui.Off : Ui.Txt2;
            if (g.Length > 0) { Ui.Draw(c, g, new Vector2(x, mid - IconMin / 2), IconMin, col); x += IconMin + S1; }
            if (b.Length > 0) Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, b, TMin, col, Ui.Bold);
        }
    }

    /// <summary>The tip line (GAP: TipLine; round-3 Tips): one hint about the focused thing, with the View hold to label everything.</summary>
    private static void TipLine(UiCanvas c, Rect2 r, string section)
    {
        string tip = section switch
        {
            "PICKS" => "Tip: hold View to label every part of this screen.",
            "SHOP" => "Tip: ★3 = this buy completes a 3-set.",
            "BUILD" => "Tip: ⛓ joins two weapons that fuse.",
            "TRADE" => "Tip: nothing moves until the receiver says yes.",
            _ => "Tip: ready with money left? It carries over.",
        };
        Dashed(c, r.Grow(1), GapLine);
        float gw = Ui.Width("GAP: TipLine", TMin, Ui.Bold) + S2;
        if (r.Size.X > gw * 2.5f) Ui.Text(c, new Vector2(r.End.X - gw + S1, r.Position.Y), "GAP: TipLine", TMin, Ui.Txt2, Ui.Bold, gw);
        else gw = 0;
        Ui.Text(c, r.Position + new Vector2(S1, 0), tip, TMin, Ui.Txt2, null, r.Size.X - gw - S2);
    }

    /// <summary>The 1P rail (GAP: BuildRail; round 3): body + implants, weapons with element marks, the ready-craft line, strains, CHANGES, items, View Breakdown.</summary>
    private void BuildRail(UiCanvas c, Rect2 r, int p, bool weapons, string section)
    {
        Ui.Box(c, r, Ui.Panel, null, 0, RMd);
        Rect2 a = Gap(c, r, "BuildRail");
        float x = a.Position.X, w = a.Size.X, y = a.Position.Y + S1, end = a.End.Y;
        bool Room(float h) => y + h <= end - Line(TMin) - S2;
        // Body + implants.
        Caps(c, new Vector2(x, y), "YOUR BUILD", w);
        Ui.Text(c, new Vector2(x, y), "Implants 3/4", TMin, Ui.Txt2, null, w, HorizontalAlignment.Right);
        y += Line(TMin) + S1;
        var imp = D.N($"implants.{p}") as JsonObject;
        var occ = imp?.Where(kv => MockData.S(kv.Value).Length > 0).Select(kv => "slot:" + kv.Key.ToLowerInvariant()).ToList() ?? [];
        float fig = Line(TMin) * 4;
        if (Room(fig))
        {
            Ui.BodySlot(c, new Vector2(x, y), fig, null, occ);
            float ix = x + Ui.BodySlotWidth(fig) + S3;
            int i = 0;
            foreach ((string slot, JsonNode? v) in imp ?? [])
            {
                string nm = MockData.S(v);
                float sw = Ui.Text(c, new Vector2(ix, y + i * Line(TMin)), slot, TMin, Ui.Txt, Ui.Bold) + S2;
                Ui.Text(c, new Vector2(ix + sw, y + i * Line(TMin)), nm.Length > 0 ? nm : "empty", TMin, nm.Length > 0 ? Ui.Txt : Ui.Txt2, null, a.End.X - ix - sw);
                i++;
            }
            y += fig + S2;
        }
        // Weapons with element marks (not on BUILD: the tiles are the weapons).
        if (weapons && Room(Line(TMin) * 5))
        {
            Caps(c, new Vector2(x, y), "WEAPONS", w);
            Ui.Text(c, new Vector2(x, y), "4 of 4", TMin, Ui.Txt2, null, w, HorizontalAlignment.Right);
            y += Line(TMin);
            foreach (JsonNode wp in D.A($"weapons.{p}"))
            {
                CardKind m = Mode(MockData.S(wp["mode"]));
                Ui.Draw(c, m == CardKind.Aimed ? G.Aimed : m == CardKind.Hybrid ? G.Hybrid : G.Auto, new Vector2(x, y + (Line(TMin) - IconMin) / 2), IconMin, Ui.Txt2);
                string tier = MockData.B(wp["evolved"]) ? $"E{MockData.I(wp["tier"])}" : $"T{MockData.I(wp["tier"])}";
                float ew = ElementTag(wp) != null ? IconMin + S1 : 0;
                string label = $"{MockData.S(wp["name"])} {tier}";
                if (!Ui.Fits(label, TMin, w - IconMin - S1 - ew)) label = $"{MockData.S(wp["short"])} {tier}";
                Ui.Text(c, new Vector2(x + IconMin + S1, y), label, TMin, Ui.Txt, null, w - IconMin - S1 - ew);
                if (ElementTag(wp) is string el) ElementMark(c, el, new Vector2(a.End.X - IconMin, y + (Line(TMin) - IconMin) / 2), IconMin, MockData.B(wp["filled"]));
                y += Line(TMin);
            }
            y += S1;
        }
        // Ready craft line.
        if (Room(Line(TMin)))
        {
            Ui.Draw(c, G.Chain, new Vector2(x, y + (Line(TMin) - IconMin) / 2), IconMin, Ui.Txt);
            Ui.Text(c, new Vector2(x + IconMin + S1, y), "FUSE READY · Cryo Minefield", TMin, Ui.Txt, Ui.Bold, w - IconMin - S1);
            y += Line(TMin) + S2;
        }
        // Strains (legacy marks).
        if (Room(Line(TMin) + IconMin + S2))
        {
            Caps(c, new Vector2(x, y), "STRAINS", w);
            y += Line(TMin);
            float sx = x;
            foreach (JsonArrayRow s in Rows($"strains.{p}"))
            {
                float need = IconMin * 2 + S3;
                if (sx + need > a.End.X) break;
                sx += StrainMark(c, s[0], int.Parse(s[1]), s[2] == "true", new Vector2(sx, y), IconMin, false) + S1;
                sx += Ui.Text(c, new Vector2(sx, y), s[1], TMin, Ui.Txt, Ui.Bold) + S3;
            }
            y += IconMin + S2;
        }
        // CHANGES (what the focused thing does to the build).
        if (Room(Line(TMin) + DeltaH(DeltaVariant.Row) * 2))
        {
            Caps(c, new Vector2(x, y), "CHANGES", w);
            y += Line(TMin);
            foreach (JsonArrayRow ch in Rows("changes"))
            {
                if (!Room(DeltaH(DeltaVariant.Row))) break;
                StatDelta(c, new Rect2(x, y, w, DeltaH(DeltaVariant.Row)), DeltaVariant.Row, ch[0], ch[1], ch[2], "", int.Parse(ch[3]));
                y += DeltaH(DeltaVariant.Row) + 2;
            }
            y += S1;
        }
        if (Room(Line(TMin)))
        {
            float iw = Caps(c, new Vector2(x, y), "ITEMS", w) > 0 ? Ui.Width("ITEMS", TMin, Ui.Bold) + S2 : 0;
            List<string> items = D.Strs("items");
            int k = items.Count;
            while (k > 0 && !Ui.Fits(string.Join(" · ", items.Take(k)) + (k < items.Count ? $" +{items.Count - k}" : ""), TMin, w - iw)) k--;
            Ui.Text(c, new Vector2(x + iw, y), string.Join(" · ", items.Take(k)) + (k < items.Count ? $" +{items.Count - k}" : ""), TMin, Ui.Txt2, null, w - iw);
        }
        HintBar(c, new Rect2(x, end - Line(TMin) - S1, w, Line(TMin) + S1), [("View", "Breakdown")], Kb(p));
    }

    /// <summary>The 2P–4P strip (GAP: BuildStrip; round 3): mini figure, the 4 weapons, strain rings.</summary>
    private void BuildStrip(UiCanvas c, Rect2 r, int p, int n)
    {
        Dashed(c, r, GapLine);
        float x = r.Position.X + S1, h = r.Size.Y - 4, y = r.Position.Y + 2;
        var occ = D.N($"implants.{p}") is JsonObject o ? o.Where(kv => MockData.S(kv.Value).Length > 0).Select(kv => "slot:" + kv.Key.ToLowerInvariant()).ToList() : [];
        x += Ui.BodySlot(c, new Vector2(x, y), h, null, occ) + S2;
        List<JsonNode> ws = D.A($"weapons.{p}");
        float strainsW = Math.Min(3, Rows($"strains.{p}").Count) * (IconMin + S1) + (Rows($"strains.{p}").Count > 3 ? Ui.Width("+3", TMin, Ui.Bold) : 0);
        float slotW = (r.End.X - x - strainsW - S2) / 4;
        for (int i = 0; i < 4; i++)
        {
            var sr = new Rect2(x + i * slotW, y, slotW - S1, h);
            if (i >= ws.Count) { Ui.Frame(c, sr, Ui.LineIdle, 1, RSm); continue; }
            JsonNode w = ws[i];
            Ui.Box(c, sr, Ui.Tile, Ui.LineIdle, Hair, RSm);
            CardKind m = Mode(MockData.S(w["mode"]));
            Ui.Draw(c, m == CardKind.Aimed ? G.Aimed : m == CardKind.Hybrid ? G.Hybrid : G.Auto, sr.Position + new Vector2(2, (h - IconMin) / 2), IconMin, Ui.Txt2);
            float ew = ElementTag(w) != null ? IconMin : 0;
            string label = $"{MockData.S(w["short"])}";
            Ui.TextMid(c, sr.Position + new Vector2(IconMin + 3, 0), h, FitName(label, sr.Size.X - IconMin - 5 - ew, TMin, Ui.Bold), TMin, Ui.Txt, Ui.Bold, sr.Size.X - IconMin - 5 - ew);
            if (ElementTag(w) is string el) ElementMark(c, el, new Vector2(sr.End.X - IconMin - 1, sr.Position.Y + (h - IconMin) / 2), IconMin, MockData.B(w["filled"]));
        }
        float sx = r.End.X - strainsW - S1;
        foreach (JsonArrayRow s in Rows($"strains.{p}").Take(3)) sx += StrainMark(c, s[0], 0, false, new Vector2(sx, y + (h - IconMin) / 2), IconMin, false) + S1;
        if (Rows($"strains.{p}").Count > 3) Ui.TextMid(c, new Vector2(sx, y), h, $"+{Rows($"strains.{p}").Count - 3}", TMin, Ui.Txt2, Ui.Bold);
    }

    /// <summary>The 3P shared quadrant: ReadyBar large + next wave + team glance (★ sets, Evolved per player) + ✉ pending.</summary>
    private void SharedQuadrant(UiCanvas c, Rect2 r, bool[] ready, int n)
    {
        PanelFrame(c, r);
        float x = r.Position.X + S3, w = r.Size.X - 2 * S3, y = r.Position.Y + S3;
        y += Caps(c, new Vector2(x, y), "SHARED · NEXT WAVE", w) + S1;
        ReadyBar(c, new Rect2(x, y, w, ReadyBarH * 1.3f), ready, n, D.S("run.nextShort") + " · ◈ " + D.S("run.difficulty"));
        y += ReadyBarH * 1.3f + S3;
        y += Caps(c, new Vector2(x, y), "TEAM", w) + S1;
        for (int p = 0; p < n && y + Line(TMin) <= r.End.Y - Line(TMin) - S2; p++)
        {
            Ui.Draw(c, Ui.Shape(p), new Vector2(x, y + (Line(TMin) - IconMin) / 2), IconMin, Ui.PlayerColor(p));
            string ev = string.Join(" · ", D.A($"weapons.{p}").Where(wp => MockData.B(wp["evolved"])).Select(wp => "◆ " + MockData.S(wp["short"])));
            string sets = string.Join(" ", Rows($"strains.{p}").Where(s => s[2] == "true").Select(s => $"★{s[0]}"));
            Ui.Text(c, new Vector2(x + IconMin + S2, y), string.Join(" · ", new[] { sets, ev }.Where(t => t.Length > 0)) is { Length: > 0 } t ? t : "no sets yet", TMin, Ui.Txt, null, w - IconMin - S2);
            y += Line(TMin);
        }
        Ui.Text(c, new Vector2(x, r.End.Y - S3 - Line(TMin)), "✉ 1 request pending (■ P3)", TMin, Ui.Txt2, Ui.Bold, w);
    }

    /// <summary><paramref name="k"/> equal cards across <paramref name="area"/> at height <paramref name="h"/>.</summary>
    private static Rect2[] CardRow(Rect2 area, int k, float h, float gap = 12) =>
        [.. QuadrantSolver.Columns(new RectF(area.Position.X, area.Position.Y, area.Size.X, h), k, gap).Select(r => new Rect2(r.X, r.Y, r.W, h))];

    /// <summary>A section's empty state: words in the middle of the section (P4 "No picks waiting").</summary>
    private static void EmptyState(UiCanvas c, Rect2 r, string text, float h)
    {
        var box = new Rect2(r.Position.X, r.Position.Y, r.Size.X, h);
        Dashed(c, box, Ui.LineIdle);
        Ui.TextMid(c, box.Position, h, text, TBody, Ui.Txt2, Ui.Bold, box.Size.X, HorizontalAlignment.Center);
    }
}
