using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Client.Ui.Kit;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui.Mockups;

// §4–§5: the break frame every break page shares: backdrop, quadrants (solver), player frames with the header (shape, money,
// the one READY), tabs, the strip (GAP: BuildStrip: weapons, or body + strains, or nothing), hints and the shared strip.
public sealed partial class MockupPages
{
    /// <summary>What the strip above the hints shows (S.4): your weapons where they matter, body + strain rings where a mutation or craft does.</summary>
    private enum StripKind { None, Weapons, Body }

    /// <summary>One player's break panel: the regions a section draws into.</summary>
    private sealed record BreakPanel(int P, Rect2 Frame, Rect2 Section, Rect2 Strip, Rect2 Hints, SizeClass Size, Rect2? Banner = null)
    {
        public bool Large => Size == SizeClass.L;
        public bool Small => Size == SizeClass.S;
    }

    private static readonly string[] SectionIds = ["PICKS", "SHOP", "BUILD", "TRADE"];

    /// <summary>The READY page: no tab is current, the header's READY button has the focus (S-a: the only READY).</summary>
    private const string ReadySec = "READY";

    /// <summary>Options for <see cref="BreakFrame"/>. <c>TabKeys</c>: LB / RB at the ends of the 1P tab row (off while a paged modal has them).</summary>
    private sealed record BreakOpts(bool Exchange = false, bool Prep = false, bool TabKeys = true, Func<int, string>? SectionOf = null,
        Func<int, FrameState>? StateOf = null, string Strip = "", bool[]? Ready = null, Func<int, bool>? BannerOf = null, Func<int, StripKind>? StripOf = null);

    /// <summary>
    /// Draw the break frame for <paramref name="n"/> players (§4: 1P panel x 26–1254 at full width; 2P halves under a 36 px
    /// strip; 3–4P quadrants of 596 × 352 around the centre strip / the 3P shared quadrant) and return each player's regions.
    /// </summary>
    private List<BreakPanel> BreakFrame(UiCanvas c, int n, string section, BreakOpts o)
    {
        if (o.Prep) Grid(c);
        else Arena(c, n, true);
        QuadrantLayout q = Quad(n);
        bool[] ready = o.Ready ?? [false, false, false, false];
        if (q.Strip is RectF s) ReadyBar(c, R(s), ready, n, o.Strip.Length > 0 ? o.Strip : D.S("run.next"));
        var panels = new List<BreakPanel>();
        for (int i = 0; i < n; i++)
        {
            Rect2 fr = n == 1 ? new Rect2(26, 14, 1228, 772) : R(q.Panels[i].Rect);
            SizeClass size = n == 1 ? SizeClass.L : q.Panels[i].Size;
            panels.Add(BreakPlayer(c, i, fr, size, o.StateOf?.Invoke(i) ?? FrameState.Active, o.SectionOf?.Invoke(i) ?? section, o));
        }
        if (q.SharedQuadrant is RectF sq) SharedQuadrant(c, R(sq), ready, n);
        return panels;
    }

    private BreakPanel BreakPlayer(UiCanvas c, int p, Rect2 fr, SizeClass size, FrameState st, string section, BreakOpts o)
    {
        bool large = size == SizeClass.L, isReady = st == FrameState.Ready;
        // Header: shape + Pn left; money and the READY button right (S.4: no name, Lv, XP, next wave or difficulty). The kit's
        // Ready header would say READY a second time, so a ready frame draws as Active with a ✓ in the button.
        float hh = large ? MathF.Max(52, FrameHeader) : FrameHeader;
        Rect2 body = PlayerFrame(c, fr, p, isReady ? FrameState.Active : st, "", T, Kb(p), hh);
        float rh = MathF.Min(36, hh - 8), rw = MathF.Max(large ? 132 : 108, Ui.Width("READY", TLabel, Ui.Bold) + IconMin + S2 * 3);
        var btn = new Rect2(fr.End.X - S3 - rw, fr.Position.Y + (hh - rh) / 2, rw, rh);
        ReadyButton(c, btn, isReady, section == ReadySec);
        if (!o.Prep) // nothing to spend yet before W1
        {
            string money = D.S($"cast.{p}.money");
            float mw = Ui.Width(money, TLabel, Ui.Bold), mx = btn.Position.X - S4 - mw;
            Ui.TextMid(c, new Vector2(mx, fr.Position.Y), hh, money, TLabel, Ui.Txt, Ui.Bold);
            Ui.Draw(c, G.Money, new Vector2(mx - S1 - IconMin, fr.Position.Y + (hh - IconMin) / 2), IconMin, Ui.Txt2);
        }
        else if (large)
        {
            float lx = fr.Position.X + S3 + IconMin + S2 + Ui.Width($"P{p + 1}", TLabel, Ui.Bold) + S4;
            Ui.TextMid(c, new Vector2(lx, fr.Position.Y), hh, D.S("prep.line"), TMin, Ui.Txt2, null, btn.Position.X - S4 - lx);
        }
        // Regions, from the bottom up: hints, strip, section; from the top: banner, tabs.
        StripKind strip = o.StripOf?.Invoke(p) ?? StripKind.None;
        float x = large ? X0 : body.Position.X, w = large ? X1 - X0 : body.Size.X;
        float bottom = large ? 768 : body.End.Y;
        var hints = new Rect2(x, bottom - HintH, w, HintH);
        float stripH = large ? 48 : MathF.Max(28, Line(TMin) + 6);
        var stripR = new Rect2(x, large ? hints.Position.Y - 22 - stripH : hints.Position.Y - S1 - stripH, w, stripH);
        float end = strip == StripKind.None ? hints.Position.Y : stripR.Position.Y - (large && strip == StripKind.Weapons ? Line(TMin) + 2 : 0);
        float bannerH = o.BannerOf?.Invoke(p) == true ? MathF.Max(32, Line(TMin) + 10) : 0;
        Rect2? banner = bannerH > 0 ? new Rect2(x, body.Position.Y - S1, w, bannerH) : null;
        var tabs = new Rect2(x, (large ? fr.Position.Y + 66 : body.Position.Y) + bannerH, w, TabsH);
        if (o.Prep) Ui.TextMid(c, tabs.Position, tabs.Size.Y, D.S("prep.label"), TMin, Ui.Txt2, Ui.Bold, w); // the start label takes the tab row
        else if (large && o.TabKeys)
        {
            // 1P: LB and RB sit at the ends of the row they move along, and leave the hint bar.
            float bw = Ui.ButtonWidth("LB", Kb(p), 26), by = tabs.Position.Y + (tabs.Size.Y - 26) / 2;
            Ui.Button(c, new Vector2(x, by), "LB", Kb(p));
            Ui.Button(c, new Vector2(x + w - bw, by), "RB", Kb(p));
            BreakTabs(c, new Rect2(x + bw + S3, tabs.Position.Y, w - 2 * (bw + S3), tabs.Size.Y), p, section, o);
        }
        else BreakTabs(c, tabs, p, section, o);
        float top = large ? MathF.Max(128, tabs.End.Y + S3) : tabs.End.Y + S1;
        var sectionR = new Rect2(x, top, w, end - S1 - top);
        if (strip != StripKind.None) BuildStrip(c, stripR, p, strip, large, section == "SHOP" ? D.I($"shop.focus.{p}.touches") : -1);
        return new BreakPanel(p, fr, sectionR, stripR, hints, size, banner);
    }

    /// <summary>The header's READY button: "☐ READY" / "✓ READY"; focus = the checklist is open under it (C2, S-a).</summary>
    private static void ReadyButton(CanvasItem c, Rect2 r, bool ready, bool focus)
    {
        Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RMd);
        var box = new Rect2(r.Position.X + S2, r.Position.Y + (r.Size.Y - IconMin) / 2, IconMin, IconMin);
        if (ready) Ui.Draw(c, G.Check, box.Position, IconMin, Ui.Txt);
        else Ui.Frame(c, box.Grow(-3), Ui.Txt2, 1.5f, 2);
        Ui.TextMid(c, new Vector2(box.End.X + S1, r.Position.Y), r.Size.Y, "READY", TLabel, Ui.Txt, Ui.Bold, r.End.X - box.End.X - S2);
    }

    /// <summary>
    /// The tabs (§4): PICKS ⇧n · SHOP · BUILD ⛓n · TRADE n (Exchange breaks); no badge = nothing waiting. C3 (a): when the
    /// words don't fit, non-current tabs show glyph + badge and the current one glyph + word.
    /// </summary>
    private void BreakTabs(UiCanvas c, Rect2 r, int p, string section, BreakOpts o)
    {
        int picks = D.I($"cast.{p}.picks");
        var ids = SectionIds.Where(id => id != "TRADE" || o.Exchange).ToList();
        string Badge(string id) => id switch
        {
            "PICKS" => picks > 0 ? $"⇧{picks}" : "",
            "BUILD" => p == 0 ? "⛓2" : p == 1 ? "⛓1" : "",
            "TRADE" => p == 2 ? "1" : "", // ✉ falls back to a colour emoji in the font: an atlas glyph is a §13.3 gap
            _ => "",
        };
        string Glyph(string id) => id switch { "PICKS" => G.Stat, "SHOP" => G.Money, "BUILD" => G.Chain, "TRADE" => G.Link, _ => G.None };
        TabState State(string id) => id == section ? TabState.Current : TabState.Available;
        Color owner = Ui.PlayerColor(p);
        float tw = r.Size.X / ids.Count;
        if (ids.All(id => Ui.FitsAt(Badge(id).Length > 0 ? $"{id} {Badge(id)}" : id, TMin, tw - 4, Ui.Bold)))
        {
            Tabs(c, r, [.. ids.Select(id => new TabItem(id, Badge(id), State(id)))], owner);
            return;
        }
        Tabs(c, r, [.. ids.Select(id => new TabItem(id == section ? id : "", "", State(id)))], owner);
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            if (id == section) continue;
            string g = Glyph(id), b = Badge(id);
            float w = IconMin + (b.Length > 0 ? S1 + Ui.Width(b, TMin, Ui.Bold) : 0);
            float x = r.Position.X + i * tw + (tw - w) / 2;
            Ui.Draw(c, g, new Vector2(x, r.Position.Y + (r.Size.Y - IconMin) / 2), IconMin, Ui.Txt2);
            if (b.Length > 0) Ui.TextMid(c, new Vector2(x + IconMin + S1, r.Position.Y), r.Size.Y, b, TMin, Ui.Txt2, Ui.Bold);
        }
    }

    /// <summary>
    /// The strip (GAP: BuildStrip), one component for every count: the four weapons (1P: a caps label above, cells aligned
    /// under the cards), or the body figure + strain rings with pips, no words. The held weapon the shop's focused offer
    /// touches gets the craft-target outline.
    /// </summary>
    private void BuildStrip(UiCanvas c, Rect2 r, int p, StripKind kind, bool large, int touched = -1)
    {
        float h = r.Size.Y;
        if (kind == StripKind.Body)
        {
            var occ = D.N($"implants.{p}") is JsonObject o ? o.Where(kv => MockData.S(kv.Value).Length > 0).Select(kv => "slot:" + kv.Key.ToLowerInvariant()).ToList() : [];
            float s = large ? IconCard : IconMin, x = r.Position.X + S1;
            x += Ui.BodySlot(c, new Vector2(x, r.Position.Y), h, null, occ) + S4;
            foreach (JsonArrayRow st in Rows($"strains.{p}")) x += StrainMark(c, st[0], int.Parse(st[1]), false, new Vector2(x, r.Position.Y + (h - s) / 2), s) + S4;
            return;
        }
        if (large) Caps(c, new Vector2(r.Position.X, r.Position.Y - Line(TMin) - 2), D.S("shop.strip"), r.Size.X);
        List<JsonNode> ws = D.A($"weapons.{p}");
        Rect2[] cells = CardRow(r, 4, h, large ? 12 : S1); // 1P: aligned under the cards
        for (int i = 0; i < 4; i++)
        {
            if (i >= ws.Count) { Dashed(c, cells[i], Ui.LineIdle); continue; }
            WeaponCell(c, cells[i], ws[i], large ? TLabel : TMin);
            if (i == touched) Ui.Frame(c, cells[i].Grow(2), Ui.Txt, FrameW, RSm + 2);
        }
    }

    /// <summary>A held weapon on one line: "Cryo GL T3" and its element mark (the strip; the BUILD tiles of a quadrant).</summary>
    private static void WeaponCell(UiCanvas c, Rect2 r, JsonNode w, int size, bool focus = false)
    {
        Ui.Box(c, r, Ui.Tile, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RSm);
        bool large = size > TMin;
        float h = r.Size.Y, pad = large ? S3 : S1 + 1, ew = ElementTag(w) != null ? IconMin + (large ? S2 : 2) : 0;
        float x = r.Position.X + pad, room = r.End.X - pad - ew - x;
        string sn = MockData.S(w["short"]), full = $"{sn} {TierWord(w)}";
        Ui.TextMid(c, new Vector2(x, r.Position.Y), h, Ui.Fits(full, TMin, room, Ui.Bold) ? full : FitName(sn, room, TMin, Ui.Bold), size, Ui.Txt, Ui.Bold, room);
        if (ElementTag(w) is string el) ElementMark(c, el, new Vector2(r.End.X - pad - IconMin, r.Position.Y + (h - IconMin) / 2), IconMin, MockData.B(w["filled"]));
    }

    /// <summary>"T3", or "E2" for an Evolved weapon.</summary>
    private static string TierWord(JsonNode w) => $"{(MockData.B(w["evolved"]) ? "E" : "T")}{MockData.I(w["tier"])}";

    /// <summary>The 3P shared quadrant: the next wave and who is ready, nothing else.</summary>
    private void SharedQuadrant(UiCanvas c, Rect2 r, bool[] ready, int n)
    {
        PanelFrame(c, r);
        float x = r.Position.X + S4, w = r.Size.X - 2 * S4, h = Line(TTitle) + S4 + ReadyBarH * 1.3f, y = r.Position.Y + (r.Size.Y - h) / 2;
        Ui.Text(c, new Vector2(x, y), D.S("run.next"), TTitle, Ui.Txt, Ui.Bold, w, HorizontalAlignment.Center);
        float marks = n * (IconMin * 2 + S3) + 3 * S3;
        ReadyBar(c, new Rect2(x + (w - marks) / 2, y + Line(TTitle) + S4, marks, ReadyBarH * 1.3f), ready, n, "");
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

    /// <summary>
    /// A modal's rect inside one player's panel, from under the header: to the hints in a quadrant (or when
    /// <paramref name="full"/>), else to <paramref name="bottom"/>. Draws the solid plate under it, so nothing shows through.
    /// </summary>
    private static Rect2 PanelModal(UiCanvas c, BreakPanel bp, float bottom, bool full = false)
    {
        Vector2 p = bp.Frame.Position + new Vector2(8, FrameHeader + 4);
        float end = bp.Small || full ? bp.Hints.Position.Y - S1 : bottom;
        var r = new Rect2(p, new Vector2(bp.Frame.Size.X - 16, end - p.Y));
        return Solid(c, r);
    }

    /// <summary>An opaque plate for a modal at <paramref name="r"/>, so what's under it doesn't show through; returns <paramref name="r"/>.</summary>
    private static Rect2 Solid(UiCanvas c, Rect2 r)
    {
        Ui.Box(c, r, Ui.ModalBg with { A = 1f }, null, 0, RLg);
        return r;
    }
}
