using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;
using GS = Evolve.Ui.GameSettings;

namespace Evolve.Client.Ui;

/// <summary>
/// The break frame (mockups.md "Simplify pass" S.4, Approved 2026-12-22): one frame per player from the kit, a header with
/// shape, money and the one READY, the tabs, the request / nudge banner, the strip above the hints (weapons, or body and
/// strains, or nothing), the hint bar, and at 2P+ the shared strip. Every rectangle here is in design pixels, not panel-local.
/// </summary>
public sealed partial class BreakScreen
{
    /// <summary>What the strip above the hints shows: your weapons where they matter, body + strain rings where a mutation or craft does.</summary>
    private enum StripKind { None, Weapons, Body }

    private static readonly string[] ShapeMarks = ["●", "▲", "■", "◆"]; // a player's shape inside a line of text

    /// <summary>One player's regions at this player count, text size and section.</summary>
    private sealed class Lay
    {
        public int N;
        public Rect2 Frame, Ready, Tabs, Section, Strip, Hints;
        public Rect2? Banner;
        public StripKind Kind;
        public float Head;
        public bool Large => N == 1;
        public bool Small => N >= 3;

        /// <summary>The card height a section gets: 260 at 1–2P; in a quadrant what the button row leaves.</summary>
        public float CardH => Small ? MathF.Max(60, MathF.Min(230, Section.Size.Y - BtnH - S1)) : 260;
        /// <summary>The button row under the cards (Reroll, the charge buy).</summary>
        public float BtnH => Small ? MathF.Max(32, Line(TMin) + 8) : MathF.Max(40, Line(TLabel) + 9);
        public float BtnY => Section.Position.Y + CardH + (Small ? S1 : S4);
        /// <summary>The first line under the button row (1–2P).</summary>
        public float FocusY => BtnY + BtnH + 20;
        /// <summary>A modal inside the panel: from under the header to the hints.</summary>
        public Rect2 Modal
        {
            get
            {
                Vector2 p = Frame.Position + new Vector2(8, Head + 4);
                return new Rect2(p, new Vector2(Frame.Size.X - 16, Hints.Position.Y - S1 - p.Y));
            }
        }
    }

    /// <summary>
    /// Q-182: at 3–4P text renders at most at 115%. The break lays out and draws inside this scope; the saved setting and
    /// every other screen keep the chosen size.
    /// </summary>
    private readonly struct TextCap : IDisposable
    {
        private readonly float _was;
        public TextCap(int players)
        {
            _was = Ui.TextScale;
            float capped = GS.EffectiveTextScale(_was, players);
            if (capped != _was) Ui.TextScale = capped;
        }
        public void Dispose() => Ui.TextScale = _was;
    }

    private static QuadrantLayout Quad(int n) => QuadrantSolver.Solve(n, Ui.W, Ui.H, Theme.Size("safe.menu", 0.03f), Ui.TextScale);

    private static Rect2 R(RectF r) => new(r.X, r.Y, r.W, r.H);

    private static StripKind StripFor(World w, int p, int section) =>
        w.IsPrepBreak ? StripKind.None : section switch
        {
            0 => w.CurrentOffer(p) is { Kind: PickKind.Mutation } ? StripKind.Body : StripKind.None, // a stat pick doesn't need your build (S-d)
            1 or TradeSection => StripKind.Weapons,
            2 => w.Setup.PlayerCount >= 3 ? StripKind.None : StripKind.Body, // a quarter's BUILD shows the body itself
            _ => StripKind.None,
        };

    private Lay LayoutFor(World w, int p)
    {
        int n = w.Setup.PlayerCount;
        bool large = n == 1;
        var l = new Lay { N = n, Frame = large ? new Rect2(26, 14, 1228, 772) : R(Quad(n).Panels[p].Rect), Kind = StripFor(w, p, _p[p].Section) };
        Rect2 fr = l.Frame;
        l.Head = large ? MathF.Max(52, FrameHeader) : FrameHeader;
        float rh = MathF.Min(36, l.Head - 8), rw = l.Small ? Ui.Width("READY", TMin, Ui.Bold) + IconMin + S2 * 2 + S1 : MathF.Max(large ? 132 : 108, Ui.Width("READY", TLabel, Ui.Bold) + IconMin + S2 * 3);
        l.Ready = new Rect2(fr.End.X - S3 - rw, fr.Position.Y + (l.Head - rh) / 2, rw, rh);
        float x = fr.Position.X + S3, width = fr.Size.X - 2 * S3, top = fr.Position.Y + l.Head + S2;
        float hintH = l.Small ? 0 : MathF.Max(32, Line(TMin) + 8); // 3–4P: one shared help line, not a row per panel
        l.Hints = new Rect2(x, (large ? 768 : fr.End.Y - S2) - hintH, width, hintH);
        float stripH = large ? 48 : MathF.Max(28, Line(TMin) + 6);
        l.Strip = new Rect2(x, l.Hints.Position.Y - (large ? 22 : S1) - stripH, width, stripH);
        float end = l.Kind == StripKind.None ? l.Hints.Position.Y : l.Strip.Position.Y - (large && l.Kind == StripKind.Weapons ? Line(TMin) + 2 : 0);
        float bannerH = n > 1 && (NudgeFor(w, p) != null || RequestFor(w, p) != null) ? MathF.Max(32, Line(TMin) + 10) : 0;
        if (bannerH > 0) l.Banner = new Rect2(x, top - S1, width, bannerH);
        if (l.Small) // 3–4P: the tabs are in the header
        {
            l.Tabs = QuarterTabs(w, p, l);
            l.Section = new Rect2(x, top + bannerH, width, end - S1 - top - bannerH);
            return l;
        }
        l.Tabs = new Rect2(x, (large ? fr.Position.Y + 66 : top) + bannerH, width, TabsH);
        float sy = large ? MathF.Max(128, l.Tabs.End.Y + S3) : l.Tabs.End.Y + S1;
        l.Section = new Rect2(x, sy, width, end - S1 - sy);
        return l;
    }

    /// <summary><paramref name="k"/> equal cells across <paramref name="area"/> at height <paramref name="h"/>.</summary>
    private static Rect2[] Cells(Rect2 area, int k, float h, float gap = 12) =>
        [.. QuadrantSolver.Columns(new RectF(area.Position.X, area.Position.Y, area.Size.X, h), Math.Max(1, k), gap).Select(r => new Rect2(r.X, r.Y, r.W, h))];

    // ================================================================== drawing: the whole screen

    private void Paint(UiCanvas c)
    {
        if (_w is not World w) return;
        using var cap = new TextCap(w.Setup.PlayerCount);
        float cover = CoverAlpha;
        var all = new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000);
        if (!w.InBreak)
        {
            if (cover > 0f) c.DrawRect(all, PrepBackdrop with { A = cover }); // the reveal (§23.1)
            return;
        }
        // The prep break hides the stage completely (Issue 29, §23.1); later breaks dim the frozen arena (any aspect).
        if (cover >= 1f) Backdrop(c, new Vector2(Ui.W, Ui.H));
        else c.DrawRect(all, cover > 0f ? PrepBackdrop with { A = cover } : Ui.ScrimBreak);
        if (BoardShown(w))
        {
            c.DrawRect(all, Ui.ScrimFaint);
            BoardPaint(c, w);
            return;
        }
        int n = w.Setup.PlayerCount;
        var ready = new bool[SimConstants.MaxPlayers];
        for (int p = 0; p < ready.Length; p++) ready[p] = w.IsActive(p) && w.IsReady(p);
        QuadrantLayout q = Quad(n);
        if (q.Strip is RectF line && n == 4) SharedLine(c, w, R(line));
        else if (q.Strip is RectF s) ReadyBar(c, R(s), ready, n, StripLead(w, R(s).Size.X - 2 * S3 - n * (IconMin * 2 + S3) - S3));
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p)) PanelDraw(c, w, p);
        if (q.SharedQuadrant is RectF sq) SharedQuadrant(c, w, R(sq), ready, n);
    }

    /// <summary>The shared strip's one line: who the team waits on, the vote so far, or the next wave (the prep break: where you start).</summary>
    private static string StripLead(World w, float room)
    {
        if (Waiting(w) is { Length: > 0 } waiting) return waiting;
        if (w.IsPrepBreak) return PrepLine(w);
        if (w.VoteSlot >= 0) return Ui.First(room, TMin, Ui.Bold, "Vote: " + Tally(w), Tally(w), "Next: your vote");
        return NextLine(w);
    }

    private static string NextLine(World w) => NextWaveName(w) is { Length: > 0 } next ? "Next: " + next : "";

    /// <summary>"CONTAINMENT · CELLBLOCK A · ◈ NORMAL": where the run starts and how hard it is (the prep break).</summary>
    private static string PrepLine(World w)
    {
        RunSlot first = w.SlotAt(Math.Max(0, w.NextSlot));
        var parts = new List<string>();
        if (first.BiomeId is string b)
        {
            BiomeDef biome = w.Content.Biome(b);
            parts.Add(biome.Display.ToUpperInvariant());
            if (biome.Arena is string a) parts.Add(w.Content.Arena(a).Display.ToUpperInvariant());
        }
        else parts.Add(NextWaveName(w));
        if (ObjectiveHud.DifficultyWord(w) is { Length: > 0 } d) parts.Add(d);
        return string.Join(" · ", parts.Where(x => x.Length > 0));
    }

    /// <summary>The 3P shared quadrant: the next wave (or the votes), who is ready, and what the buttons do.</summary>
    private void SharedQuadrant(CanvasItem c, World w, Rect2 r, bool[] ready, int n)
    {
        PanelFrame(c, r);
        float x = r.Position.X + S4, width = r.Size.X - 2 * S4;
        Ui.Block lead = Ui.Layout(StripLead(w, float.MaxValue), TTitle, width, Line(TTitle) * 2 + 2, Ui.Bold, 2);
        List<List<(string Key, string Label)>> help = HelpRows(w, width, 4);
        float helpH = Line(TMin) + S2, h = lead.Height + S4 + ReadyBarH * 1.3f + S5 + help.Count * helpH, y = r.Position.Y + (r.Size.Y - h) / 2;
        Ui.Draw(c, new Vector2(x, y), lead, Ui.Txt, width, HorizontalAlignment.Center);
        float marks = n * (IconMin * 2 + S3) + 3 * S3;
        ReadyBar(c, new Rect2(x + (width - marks) / 2, y + lead.Height + S4, marks, ReadyBarH * 1.3f), ready, n, "");
        y += lead.Height + S4 + ReadyBarH * 1.3f + S5;
        foreach (List<(string Key, string Label)> row in help) { HelpRow(c, w, row, x + (width - RowWidth(w, row)) / 2, y, helpH); y += helpH; }
    }

    private static string NextWaveName(World w)
    {
        // One numbering scheme with the HUD (UI review): "W4 · ⬡ HOLD", "♜ BOSS · Lockdown AI", "W5 · your vote".
        RunView run = w.Run!.Value;
        int index = w.NextSlot; // the prep break leads into wave 1 (Q-110)
        if (index >= run.WaveCount) return "";
        RunSlot next = w.SlotAt(index);
        string label = next.BiomeId != null ? ObjectiveHud.SlotLabel(w, index) : $"WAVE {index + 1}/{run.WaveCount}";
        if (next.IsChoice) return $"{label} · your vote";
        CompiledWave cw = w.Content.Wave(w.WaveIdAt(index));
        if (next.Role != null) return $"♜ {label} · {cw.Def.Display}";
        return $"{label} · {cw.Type.Icon} {cw.Type.Display.ToUpperInvariant()}";
    }

    /// <summary>"Waiting on ▲ P2 · 0:12" (the nudge; its countdown shows only here), or "" when nobody is waited on.</summary>
    private static string Waiting(World w)
    {
        int notReady = -1, count = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p) && !w.IsReady(p)) { notReady = p; count++; }
        if (count != 1 || w.Setup.PlayerCount < 2) return "";
        int left = w.Run!.Value.NudgeTicksLeft;
        string t = left > 0 ? $" · {left / SimConstants.TickRate / 60}:{left / SimConstants.TickRate % 60:00}" : "";
        return $"Waiting on {ShapeMarks[notReady]} P{notReady + 1}{t}";
    }

    /// <summary>The nudge for this player (the last one not ready, 2P+): seconds left (0 = run out), or null.</summary>
    private static float? NudgeFor(World w, int p)
    {
        if (w.Setup.PlayerCount < 2 || w.IsReady(p) || w.Run is not RunView run || run.NudgeTicksLeft < 0) return null;
        for (int o = 0; o < SimConstants.MaxPlayers; o++)
            if (o != p && w.IsActive(o) && !w.IsReady(o)) return null;
        return run.NudgeTicksLeft / (float)SimConstants.TickRate;
    }

    // ================================================================== one player's panel

    private void PanelDraw(CanvasItem c, World w, int p)
    {
        Panel s = _p[p];
        Lay l = LayoutFor(w, p);
        bool kb = Ui.IsKeyboard(DeviceOf(p));
        float? nudge = NudgeFor(w, p);
        // At the nudge's 0 the frame pulses (the kit: a static 3 px frame with reduced motion).
        PlayerFrame(c, l.Frame, p, nudge is 0f ? FrameState.Nudged : FrameState.Active, "", _time, kb, l.Head);
        Header(c, w, p, l);
        if (l.Banner is Rect2 br)
        {
            if (RequestFor(w, p) is Request req) RequestBanner(c, br, p, req, s.Banner && s.Modal == Modal.None, w, kb);
            else Banner(c, br, "Everyone else is ready", Ui.PlayerColor(p));
        }
        TabRow(c, w, p, l, s, kb);
        List<Item> items = Items(w, p, s.Section, l);
        Item? cur = items.Count > 0 && !s.Banner ? Focused(s, items) : null; // the request banner holds the focus
        bool dim = s.Modal != Modal.None;
        float stripX = l.Kind != StripKind.None ? BuildStrip(c, w, p, l, items, cur) : l.Strip.Position.X;
        switch (s.Section)
        {
            case 0: DrawPicks(c, w, p, l, items, cur, dim); break;
            case 1: DrawShop(c, w, p, l, items, cur, dim); break;
            case 2 when l.Small: DrawQuarter(c, w, p, l, cur, kb); break;
            case 2: DrawBuild(c, w, p, l, items, cur, stripX); break;
            case ReadySection: DrawReady(c, w, p, l, items, cur); break;
            case TradeSection: DrawTrade(c, w, p, l, items, cur); break;
            default: // an add-on section draws through its plug-in
                if (UiHost.Registry.BreakSections.Get(SectionId(s.Section)) is IBreakSectionView view) view.Draw(c, l.Section, w, p);
                break;
        }
        if (!dim && !s.Explain) TipLine(c, w, p, l, cur);
        Hints(c, w, p, l, s, cur, kb);
        if (dim) DrawModal(c, w, p, l, s, kb);
        else if (s.Explain) Explain(c, w, p, l, s);
        if (_time < s.ToastUntil)
        {
            // Over the button row, never the cards (S.4); a section with no button row: along its bottom edge.
            float y = !dim && s.Section is 0 or 1 ? l.BtnY + (l.BtnH - ToastH) / 2 : l.Hints.Position.Y - S1 - ToastH;
            Kit.Kit.Toast(c, new Rect2(l.Section.Position.X, y, l.Section.Size.X, ToastH), s.Toast, p);
        }
    }

    /// <summary>The header's right end: money and READY (S.4: no name, level, XP, next wave or difficulty; those are in the Breakdown's title, the strip and pause).</summary>
    private void Header(CanvasItem c, World w, int p, Lay l)
    {
        Rect2 fr = l.Frame;
        float right = fr.End.X - S3;
        ReadyButton(c, l.Ready, w.IsReady(p), _p[p] is { Section: ReadySection, Modal: Modal.None, Banner: false } && _p[p].Focus[ReadySection].Row == 0, l.Small ? TMin : TLabel);
        right = l.Ready.Position.X - S4;
        if (!w.IsPrepBreak) // nothing to spend yet before W1
        {
            string money = Money(w.Currency(p));
            int size = l.Small ? TMin : TLabel;
            if (l.Small) right += S4 - S3;
            float mx = right - Ui.Width(money, size, Ui.Bold);
            Ui.TextMid(c, new Vector2(mx, fr.Position.Y), l.Head, money, size, Ui.Txt, Ui.Bold);
            Ui.Draw(c, G.Coin, new Vector2(mx - S1 - IconMin, fr.Position.Y + (l.Head - IconMin) / 2), IconMin, Ui.Txt2);
        }
        else if (l.Large)
        {
            float lx = fr.Position.X + S3 + IconMin + S2 + Ui.Width($"P{p + 1}", TLabel, Ui.Bold) + S4;
            Ui.TextMid(c, new Vector2(lx, fr.Position.Y), l.Head, PrepLine(w), TMin, Ui.Txt2, null, right - lx);
        }
    }

    private static string Money(int v) => v.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>The one READY (S-a): "☐ READY" / "✓ READY"; with the focus, the checklist is open under it.</summary>
    private static void ReadyButton(CanvasItem c, Rect2 r, bool ready, bool focus, int size)
    {
        Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RMd);
        var box = new Rect2(r.Position.X + S2, r.Position.Y + (r.Size.Y - IconMin) / 2, IconMin, IconMin);
        if (ready) Ui.Draw(c, G.Check, box.Position, IconMin, Ui.Txt);
        else Ui.Frame(c, box.Grow(-3), Ui.Txt2, 1.5f, 2);
        Ui.TextMid(c, new Vector2(box.End.X + S1, r.Position.Y), r.Size.Y, "READY", size, Ui.Txt, Ui.Bold, r.End.X - box.End.X - S1);
    }

    /// <summary>The tab row: the start label in the prep break; at 1P LB and RB sit at its ends (off while a modal has them for its pages).</summary>
    private void TabRow(CanvasItem c, World w, int p, Lay l, Panel s, bool kb)
    {
        if (l.Small) { QuarterTabRow(c, w, p, l, s.Section); return; }
        Rect2 r = l.Tabs;
        if (w.IsPrepBreak)
        {
            Ui.TextMid(c, r.Position, r.Size.Y, PrepLabel(w, p), TMin, Ui.Txt2, Ui.Bold, r.Size.X);
            return;
        }
        if (l.Large)
        {
            float bw = Ui.ButtonWidth("LB", kb, 26), rbw = Ui.ButtonWidth("RB", kb, 26), by = r.Position.Y + (r.Size.Y - 26) / 2;
            if (s.Modal == Modal.None)
            {
                Ui.Button(c, new Vector2(r.Position.X, by), "LB", kb);
                Ui.Button(c, new Vector2(r.End.X - rbw, by), "RB", kb);
            }
            r = new Rect2(r.Position.X + bw + S3, r.Position.Y, r.Size.X - bw - rbw - 2 * S3, r.Size.Y);
        }
        SectionTabs(c, w, p, r, s.Section);
    }

    /// <summary>"STARTING IMPLANT · 1 of 2".</summary>
    private static string PrepLabel(World w, int p)
    {
        if (w.CurrentOffer(p) is not PickOffer o) return "STARTING PICKS DONE";
        string what = o.Kind == PickKind.Mutation ? w.Content.Mutation(o.Cards[0].Id).Kind == MutationKind.Implant ? "IMPLANT" : "SERUM" : "PICK";
        return $"STARTING {what} · {Math.Clamp(3 - w.PendingPicks(p).Count, 1, 2)} of 2";
    }

    /// <summary>The tabs a player moves along: every shown section but READY, which is the header's button (S-a).</summary>
    private static List<int> TabOrder(World w, int p) => [.. SectionOrder(w, p).Where(i => i != ReadySection)];

    /// <summary>
    /// PICKS ⇧n · SHOP · BUILD ⛓n · TRADE n; no badge = nothing waiting (SHOP ★ = the Special shop). When the words don't fit,
    /// the other tabs show glyph + badge and the current one its word (C3 (a)).
    /// </summary>
    private void SectionTabs(CanvasItem c, World w, int p, Rect2 r, int on)
    {
        List<int> ids = TabOrder(w, p);
        string Badge(int i) => TabBadge(w, p, i);
        string Label(int i) => UiHost.Sections.Get(SectionId(i))?.Label ?? SectionId(i);
        TabState State(int i) => i == on ? TabState.Current : SectionEnabled(w, p, i) ? TabState.Available : TabState.Disabled;
        Color owner = Ui.PlayerColor(p);
        float tw = r.Size.X / Math.Max(1, ids.Count);
        if (ids.All(i => Ui.FitsAt(Badge(i).Length > 0 ? $"{Label(i)} {Badge(i)}" : Label(i), TMin, tw - 4, Ui.Bold)))
        {
            Tabs(c, r, [.. ids.Select(i => new TabItem(Label(i), Badge(i), State(i)))], owner);
            return;
        }
        Tabs(c, r, [.. ids.Select(i => new TabItem(i == on ? Label(i) : "", "", State(i)))], owner);
        for (int k = 0; k < ids.Count; k++)
        {
            int i = ids[k];
            if (i == on) continue;
            string g = Ui.IconByName(UiHost.Sections.Get(SectionId(i))?.Glyph), b = Badge(i);
            if (g.Length == 0) g = G.Stat;
            float width = IconMin + (b.Length > 0 ? S1 + Ui.Width(b, TMin, Ui.Bold) : 0), x = r.Position.X + k * tw + (tw - width) / 2;
            Ui.Draw(c, g, new Vector2(x, r.Position.Y + (r.Size.Y - IconMin) / 2), IconMin, SectionEnabled(w, p, i) ? Ui.Txt2 : Ui.Off);
            if (b.Length > 0) Ui.TextMid(c, new Vector2(x + IconMin + S1, r.Position.Y), r.Size.Y, b, TMin, Ui.Txt2, Ui.Bold);
        }
    }

    /// <summary>What waits in a tab, as a badge ("" = nothing).</summary>
    private static string TabBadge(World w, int p, int section) => !SectionEnabled(w, p, section) ? "" : section switch
    {
        0 => w.PendingPicks(p).Count > 0 || w.CurrentOffer(p) != null ? $"⇧{Math.Max(1, w.PendingPicks(p).Count)}" : "",
        1 => w.SpecialShopOpen ? "★" : "",
        2 => Crafts(w, p).Count(x => x.Ready) is int k && k > 0 ? $"⛓{k}" : "",
        TradeSection => Incoming(w, p) is int inbox && inbox > 0 ? inbox.ToString(CultureInfo.InvariantCulture) : "",
        _ => "",
    };

    // ================================================================== the strip

    /// <summary>
    /// One component at every count: your weapons on one line each (1P: a caps label above, cells aligned under the cards;
    /// the ones the focused offer touches are outlined), or your body and strain rings with pips, no words. Returns where the free part of the strip starts.
    /// </summary>
    private float BuildStrip(CanvasItem c, World w, int p, Lay l, List<Item> items, Item? cur)
    {
        Rect2 r = l.Strip;
        if (l.Kind == StripKind.Body)
        {
            float h = r.Size.Y, s = l.Large ? IconCard : IconMin, x = r.Position.X + S1;
            x += Ui.BodySlot(c, r.Position + new Vector2(S1, 0), h, null, Occupied(w, p)) + S4;
            foreach (StrainRow st in StrainRows(w, p))
            {
                int of = st.Strain.Sets.Length > 0 ? st.Strain.Sets.Max(z => z.Count) : st.Count;
                float need = s + S1 + PipsWidth(s, of);
                if (x + need > r.End.X) break;
                Ui.TagMark(c, st.Strain.Tag, new Vector2(x, r.Position.Y + (h - s) / 2), s);
                Ui.Pips(c, new Vector2(x + s + S1, r.Position.Y + (h - s) / 2), s, Math.Min(st.Count, of), of, Ui.Txt);
                x += need + S4;
            }
            return x;
        }
        if (l.Large) Caps(c, new Vector2(r.Position.X, r.Position.Y - Line(TMin) - 2), "Your weapons", r.Size.X);
        HashSet<int> touched = OutlineFor(w, p, cur);
        int slots = w.SlotsShown(p);
        Rect2[] cells = StripCells(l, slots);
        for (int i = 0; i < slots; i++)
        {
            if (i >= w.WeaponCount(p)) { Dashed(c, cells[i], Ui.LineIdle); continue; }
            bool focus = cur is { Kind: Kind.Tile } f && f.Index == i;
            WeaponCell(c, w, p, cells[i], i, l.Large ? TLabel : TMin, focus);
            if (touched.Contains(i) && !focus) Ui.Frame(c, cells[i].Grow(2), Ui.Txt, FrameW, RSm + 2);
        }
        return r.End.X;
    }

    /// <summary>The width <see cref="Ui.Pips"/> draws for <paramref name="of"/> pips at height <paramref name="h"/>.</summary>
    private static float PipsWidth(float h, int of) => of <= 0 ? 0 : of * MathF.Max(4f, h * 0.24f) + (of - 1) * MathF.Max(2f, h * 0.12f);

    private static Rect2[] StripCells(Lay l, int slots) => Cells(l.Strip, slots, l.Strip.Size.Y, l.Large ? 12 : S1);

    /// <summary>"T3", or "E2" for an Evolved weapon.</summary>
    private static string TierWord(World w, WeaponSlot ws) => $"{(IsEvolved(w, ws.Weapon) ? "E" : "T")}{ws.Tier}";

    /// <summary>A held weapon on one line: "Cryo GL T3" and its element (striped = a mutation gave it).</summary>
    private void WeaponCell(CanvasItem c, World w, int p, Rect2 r, int index, int size, bool focus, bool target = false)
    {
        WeaponSlot ws = w.WeaponAt(p, index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        (string? elem, bool filled) = ElementOf(w, p, ws.Weapon);
        Ui.Box(c, r, Ui.Tile, focus ? Ui.Focus : Ui.LineIdle, focus ? FocusW : Hair, RSm);
        if (target) for (int k = 0; k < 2; k++) Ui.Frame(c, r.Grow(1 + k * 3), Ui.Txt2, 1, RSm + k * 3);
        bool large = size > TMin;
        float h = r.Size.Y, pad = large ? S3 : S1 + 1, ew = elem != null ? IconMin + (large ? S2 : 2) : 0, room = r.Size.X - 2 * pad - ew;
        string tier = TierWord(w, ws), word = wd.ShortDisplay.Split(' ')[0];
        // Reflow: the name and tier, then its first word and tier (never "…"; the Breakdown and BUILD have the full name).
        string shown = Ui.First(room, size, Ui.Bold, $"{wd.ShortDisplay} {tier}", $"{word} {tier}", word);
        Ui.TextMid(c, r.Position + new Vector2(pad, 0), h, shown, size, Ui.Txt, Ui.Bold, room);
        if (elem != null) Ui.Element(c, elem, new Vector2(r.End.X - pad - IconMin, r.Position.Y + (h - IconMin) / 2), IconMin, filled);
        if (focus) SellBar(c, r, p);
    }

    private static (string? Tag, bool Filled) ElementOf(World w, int p, int weapon)
    {
        string? elem = w.EffectiveTags(p, weapon).FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal));
        return (elem, elem != null && !w.Content.WeaponList[weapon].Tags.Contains(elem));
    }

    /// <summary>The hold-to-sell fill along a focused weapon's bottom edge.</summary>
    private void SellBar(CanvasItem c, Rect2 r, int p)
    {
        float hold = _p[p].E.HeldFor(Btn.X) / MenuEdges.HoldSeconds;
        if (hold > 0f) c.DrawRect(new Rect2(r.Position.X + S1, r.End.Y - 6, (r.Size.X - 2 * S1) * MathF.Min(1f, hold), 4), Ui.Txt);
    }

    private static void Dashed(CanvasItem c, Rect2 r, Color col)
    {
        Vector2 a = r.Position, b = new(r.End.X, r.Position.Y), d = new(r.Position.X, r.End.Y), e = r.End;
        foreach ((Vector2 from, Vector2 to) in new[] { (a, b), (b, e), (e, d), (d, a) }) c.DrawDashedLine(from, to, col, 1.5f, 6f);
    }

    /// <summary>A section's empty state: words in a dashed box.</summary>
    private static void EmptyState(CanvasItem c, Rect2 r, params string[] forms)
    {
        Dashed(c, r, Ui.LineIdle);
        Ui.TextMid(c, r.Position, r.Size.Y, Ui.First(r.Size.X - 2 * S3, TBody, Ui.Bold, forms), TBody, Ui.Txt2, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
    }

    // ================================================================== hints

    /// <summary>
    /// The hint bar for what's focused. LB RB only at 2P+ (the 1P tab row has them), and never at the cost of View on BUILD:
    /// it's the only way to the Breakdown there.
    /// </summary>
    private void Hints(CanvasItem c, World w, int p, Lay l, Panel s, Item? cur, bool kb)
    {
        if (l.Small) return; // the shared line between the panels has them
        var h = new List<(string Key, string Label)>();
        bool paged = s.Pages > 1;
        switch (s.Modal)
        {
            case Modal.Replace: case Modal.Craft: h.Add(("B", "Back")); break; // the hold button has its own glyph
            case Modal.Compose:
                h.Add(("A", "Send"));
                if (ComposerRows(s)[Math.Min(s.ComposeRow, 1)] == Kind.TradeAmount) h.Add(("X", "All / min"));
                h.Add(("B", "Back"));
                paged = false;
                break;
            case Modal.Sheet: h.Add(("B", "Back")); break;
            case Modal.Detail:
                if (!l.Small)
                {
                    if (s.Target.Kind == Kind.ShopCard) { h.Add(("A", "Buy")); h.Add(("X", "Lock")); }
                    else if (s.Target.Kind == Kind.PickCard) h.Add(("A", "Pick"));
                    else if (s.Target.Kind == Kind.Tile) h.Add(("hold X", $"Sell ◎{w.SellValue(p, s.Target.Index)}"));
                }
                h.Add(("B", "Close"));
                if (s.Target.Kind is Kind.ShopCard or Kind.PickCard) h.Add(("", "◀▶ Next offer"));
                break;
            default:
                SectionHints(h, w, p, l, s, cur);
                paged = false;
                break;
        }
        if (s.Modal is Modal.Replace or Modal.Craft or Modal.Sheet or Modal.Detail && paged) { h.Add(("LB", "")); h.Add(("RB", "Page")); }
        HintBar(c, l.Hints, h, kb);
    }

    private void SectionHints(List<(string Key, string Label)> h, World w, int p, Lay l, Panel s, Item? cur)
    {
        bool kb = Ui.IsKeyboard(DeviceOf(p));
        if (s.Banner) { h.Add(("A", "Yes")); h.Add(("X", "No")); h.Add(("", "↓ Back")); return; }
        if (cur is Item it)
            switch (it.Kind)
            {
                case Kind.PickCard: h.Add(("A", "Pick")); h.Add(("Y", "About this")); break;
                case Kind.PickReroll: case Kind.ShopReroll: h.Add(("A", "Reroll")); break;
                case Kind.ShopCard:
                    h.Add(("A", w.ShopFusePartner(p, it.Index) >= 0 ? "Preview" : "Buy"));
                    h.Add(("X", "Lock"));
                    h.Add(("Y", "About this"));
                    break;
                case Kind.Tile:
                    h.Add(("hold X", $"Sell ◎{w.SellValue(p, it.Index)}"));
                    if (s.Section == 2 && TileCraft(w, p, it.Index) >= 0) h.Add(("A", "Preview"));
                    h.Add(("Y", "About this"));
                    break;
                case Kind.Craft:
                    List<CraftEntry> crafts = Crafts(w, p);
                    if (it.Index < crafts.Count && crafts[it.Index].Ready) h.Add(("A", crafts[it.Index].Kind == CraftKind.Feed ? "Feed" : "Preview"));
                    h.Add(("Y", "About this"));
                    break;
                case Kind.ChargeBuy: h.Add(w.PendingChargeBuy is ChargePurchase cp && cp.Initiator == p ? ("X", "Cancel") : ("A", "Buy")); break;
                case Kind.TradeCard: h.Add(("A", "Open")); h.Add(("Y", "About this")); break;
                case Kind.TradeOut: h.Add(("X", "Cancel")); break;
                case Kind.Ready:
                    h.Add(w.IsReady(p) ? ("B", "Not ready") : ("A", "Ready"));
                    if (w.VoteSlot >= 0 && (w.Setup.PlayerCount == 1 || w.VoteOf(p) >= 0)) h.Add(("X", w.Setup.PlayerCount == 1 ? "Vote" : "Clear vote"));
                    if (!w.IsReady(p) && Checks(w, p).Count > 0) h.Add(("", "↓ Checklist"));
                    break;
                case Kind.Check: h.Add(("A", "Go")); break;
            }
        if (!w.IsPrepBreak) h.Add(("View", "My build"));
        if (l.Large || w.IsPrepBreak) return;
        (string, string)[] all = [.. h, ("LB", ""), ("RB", "Tabs")];
        if (s.Section != 2 || HintsFit(all, l.Hints.Size.X, kb)) { h.Add(("LB", "")); h.Add(("RB", "Tabs")); return; }
        if (!HintsFit([.. h], l.Hints.Size.X, kb)) h.RemoveAll(i => i.Label == "About this");
    }

    /// <summary>Whether every hint fits with the tight gaps (the kit's bar would drop View first).</summary>
    private static bool HintsFit((string Key, string Label)[] hints, float room, bool kb)
    {
        float Width((string Key, string Label) h)
        {
            bool hold = h.Key.StartsWith("hold ", StringComparison.Ordinal);
            return (hold ? Ui.Width("hold", TMin) + S1 : 0) + Ui.ButtonWidth(hold ? h.Key[5..] : h.Key, kb, 26) + 6 + Ui.Width(h.Label, TMin) + HintBarLayout.TightGap;
        }
        return hints.Sum(Width) <= room;
    }
}
