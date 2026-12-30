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
/// shape, tabs, money and the one READY, the request / nudge banner, the strip of your weapons above the hints (TRADE),
/// the hint bar, and at 2P+ the shared strip. Every rectangle here is in design pixels, not panel-local.
/// </summary>
public sealed partial class BreakScreen
{
    private static readonly string[] ShapeMarks = ["●", "▲", "■", "◆"]; // a player's shape inside a line of text

    /// <summary>One player's regions at this player count, text size and section.</summary>
    private sealed class Lay
    {
        public int N;
        public Rect2 Frame, Ready, Tabs, Section, Strip, Hints;
        public Rect2? Banner;
        /// <summary>Your weapons above the hints: TRADE only, the other sections show what you hold themselves.</summary>
        public bool Weapons;
        public float Head;
        public bool Large => N == 1;
        public bool Small => N >= 3;
        /// <summary>A half or the whole screen: PICKS and SHOP have room for pictures, more words and your weapons' names.</summary>
        public bool Roomy => N <= 2;
        /// <summary>The top bar's text size.</summary>
        public int HeadText => Large ? TLabel : TMin;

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

    private Lay LayoutFor(World w, int p)
    {
        int n = w.Setup.PlayerCount;
        bool large = n == 1;
        var l = new Lay { N = n, Frame = large ? new Rect2(26, 14, 1228, 772) : R(Quad(n).Panels[p].Rect), Weapons = !w.IsPrepBreak && _p[p].Section == TradeSection };
        Rect2 fr = l.Frame;
        l.Head = large ? MathF.Max(52, FrameHeader) : FrameHeader;
        float rh = MathF.Min(36, l.Head - 8), rw = large ? MathF.Max(132, Ui.Width("READY", TLabel, Ui.Bold) + IconMin + S2 * 3) : Ui.Width("READY", TMin, Ui.Bold) + IconMin + S2 * 2 + S1;
        l.Ready = new Rect2(fr.End.X - S3 - rw, fr.Position.Y + (l.Head - rh) / 2, rw, rh);
        float x = fr.Position.X + S3, width = fr.Size.X - 2 * S3, top = fr.Position.Y + l.Head + S2;
        float hintH = l.Small ? 0 : MathF.Max(32, Line(TMin) + 8); // 3–4P: one shared help line, not a row per panel
        l.Hints = new Rect2(x, (large ? 768 : fr.End.Y - S2) - hintH, width, hintH);
        float stripH = large ? 48 : MathF.Max(28, Line(TMin) + 6);
        l.Strip = new Rect2(x, l.Hints.Position.Y - (large ? 22 : S1) - stripH, width, stripH);
        float end = !l.Weapons ? l.Hints.Position.Y : l.Strip.Position.Y - (large ? Line(TMin) + 2 : 0);
        float bannerH = n > 1 && (NudgeFor(w, p) != null || RequestFor(w, p) != null) ? MathF.Max(32, Line(TMin) + 10) : 0;
        if (bannerH > 0) l.Banner = new Rect2(x, top - S1, width, bannerH);
        l.Tabs = HeaderTabs(w, p, l);
        float sy = top + bannerH + (large ? S2 : 0);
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

    /// <summary>"Waiting on ▲ P2 · 0:12" (the nudge; the player waited on also sees it large, NudgeBanner), or "" when nobody is waited on.</summary>
    private static string Waiting(World w)
    {
        int notReady = -1, count = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p) && !w.IsReady(p)) { notReady = p; count++; }
        if (count != 1 || w.Setup.PlayerCount < 2) return "";
        int left = (int)MathF.Ceiling(w.Run!.Value.NudgeTicksLeft / (float)SimConstants.TickRate); // rounded as the banner rounds it
        string t = left > 0 ? $" · {left / 60}:{left % 60:00}" : "";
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
        Spot(kb, l.Ready, ReadySpot);
        if (l.Banner is Rect2 br)
        {
            if (RequestFor(w, p) is Request req) RequestBanner(c, br, p, req, s.Banner && s.Modal == Modal.None, w, kb);
            else NudgeBanner(c, br, nudge ?? 0f, Ui.PlayerColor(p), w.Content.Run(w.Run!.Value.Id).BreakNudgeSeconds);
        }
        TabRow(c, w, p, l, s, kb);
        List<Item> items = Items(w, p, s.Section, l);
        Item? cur = items.Count > 0 && !s.Banner ? Focused(s, items) : null; // the request banner holds the focus
        ItemSpots(kb, items); // before the section draws its keys over them
        bool dim = s.Modal != Modal.None;
        if (l.Weapons) BuildStrip(c, w, p, l);
        switch (s.Section)
        {
            case 0: DrawPickPage(c, w, p, l, items, cur, kb); break;
            case 1: DrawShopPage(c, w, p, l, items, cur, kb); break;
            case 2: DrawBuild(c, w, p, l, cur, kb); break;
            case ReadySection: DrawReady(c, w, p, l, items, cur); break;
            case TradeSection: DrawTrade(c, w, p, l, items, cur); break;
            default: // an add-on section draws through its plug-in
                if (UiHost.Registry.BreakSections.Get(SectionId(s.Section)) is IBreakSectionView view) view.Draw(c, l.Section, w, p);
                break;
        }
        if (!dim && !s.Explain) TipLine(c, w, p, l, cur);
        Hints(c, w, p, l, s, cur, kb);
        if (dim)
        {
            if (kb) _mouse.Cover(new Rect2(l.Frame.Position, new Vector2(l.Frame.Size.X, l.Hints.Position.Y - l.Frame.Position.Y)));
            DrawModal(c, w, p, l, s, kb);
        }
        else if (s.Explain) Explain(c, w, p, l, s, kb);
        if (_time < s.ToastUntil)
        {
            // Over the button row, never the cards (S.4); a section with no button row: along its bottom edge.
            float y = !dim && l.Roomy && s.Section is 0 or 1 ? (s.Section == 0 && w.CurrentOffer(p) is PickOffer on ? PickPageFor(w, l, on) : ShopPageFor(w, p, l)).Foot.Position.Y
                : !dim && l.Small && s.Section is 0 or 1 ? l.Section.End.Y - ToastH : l.Hints.Position.Y - S1 - ToastH;
            Kit.Kit.Toast(c, new Rect2(l.Section.Position.X, y, l.Section.Size.X, ToastH), s.Toast, p);
        }
    }

    /// <summary>The team waits for this player: how long is left, as a number and a bar that runs down.</summary>
    private static void NudgeBanner(CanvasItem c, Rect2 r, float left, Color col, float total)
    {
        Banner(c, r, "Everyone else is ready", col);
        int s = (int)MathF.Ceiling(left);
        string time = $"{s / 60}:{s % 60:00}";
        Ui.TextMid(c, new Vector2(r.End.X - S2 - Ui.Width(time, TLabel, Ui.Bold), r.Position.Y), r.Size.Y, time, TLabel, Ui.Txt, Ui.Bold);
        Meter(c, new Rect2(r.Position.X + 3, r.End.Y - 6, r.Size.X - 6, 4), Math.Clamp(left / MathF.Max(1f, total), 0f, 1f), col);
    }

    /// <summary>The header's right end: money and READY (S.4: no name, level, XP, next wave or difficulty; those are in the Breakdown's title, the strip and pause).</summary>
    private void Header(CanvasItem c, World w, int p, Lay l)
    {
        Rect2 fr = l.Frame;
        float right = fr.End.X - S3;
        ReadyButton(c, l.Ready, w.IsReady(p), _p[p] is { Section: ReadySection, Modal: Modal.None, Banner: false } && _p[p].Focus[ReadySection].Row == 0, l.HeadText);
        right = l.Ready.Position.X - (l.Large ? S4 : S3);
        if (!w.IsPrepBreak) // nothing to spend yet before W1
        {
            string money = Money(w.Currency(p));
            int size = l.HeadText;
            float mx = right - Ui.Width(money, size, Ui.Bold);
            Ui.TextMid(c, new Vector2(mx, fr.Position.Y), l.Head, money, size, Ui.Txt, Ui.Bold);
            Ui.Draw(c, G.Coin, new Vector2(mx - S1 - IconMin, fr.Position.Y + (l.Head - IconMin) / 2), IconMin, Ui.Txt2);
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

    /// <summary>"STARTING IMPLANT · 1 of 2".</summary>
    private string PrepLabel(World w, int p)
    {
        if (w.CurrentOffer(p) is not PickOffer o) return "STARTING PICKS DONE";
        string what = o.Kind == PickKind.Mutation ? w.Content.Mutation(o.Cards[0].Id).Kind == MutationKind.Implant ? "IMPLANT" : "SERUM" : "PICK";
        int of = Math.Max(_p[p].PrepPicks, w.PendingPicks(p).Count);
        return $"STARTING {what} · {of - w.PendingPicks(p).Count + 1} of {of}";
    }

    /// <summary>The tabs a player moves along: every shown section but READY, which is the header's button (S-a).</summary>
    private static List<int> TabOrder(World w, int p) => [.. SectionOrder(w, p).Where(i => i != ReadySection)];

    /// <summary>What waits in a tab, as a badge ("" = nothing).</summary>
    private static string TabBadge(World w, int p, int section) => !SectionEnabled(w, p, section) ? "" : section switch
    {
        0 => w.PendingPicks(p).Count > 0 || w.CurrentOffer(p) != null ? $"⇧{Math.Max(1, w.PendingPicks(p).Count)}" : "",
        1 => w.SpecialShopOpen ? "★" : "",
        2 => ReadyCrafts(w, p) is int k && k > 0 ? $"⛓{k}" : "",
        TradeSection => Incoming(w, p) is int inbox && inbox > 0 ? inbox.ToString(CultureInfo.InvariantCulture) : "",
        _ => "",
    };

    // ================================================================== the strip

    /// <summary>Your weapons on one line each, at every count.</summary>
    private static void BuildStrip(CanvasItem c, World w, int p, Lay l)
    {
        Rect2 r = l.Strip;
        if (l.Large) Caps(c, new Vector2(r.Position.X, r.Position.Y - Line(TMin) - 2), "Your weapons", r.Size.X);
        int slots = w.SlotsShown(p);
        Rect2[] cells = StripCells(l, slots);
        for (int i = 0; i < slots; i++)
        {
            if (i >= w.WeaponCount(p)) { Dashed(c, cells[i], Ui.LineIdle); continue; }
            WeaponCell(c, w, p, cells[i], i, l.Large ? TLabel : TMin);
        }
    }

    /// <summary>The width <see cref="Ui.Pips"/> draws for <paramref name="of"/> pips at height <paramref name="h"/>.</summary>
    private static float PipsWidth(float h, int of) => of <= 0 ? 0 : of * MathF.Max(4f, h * 0.24f) + (of - 1) * MathF.Max(2f, h * 0.12f);

    private static Rect2[] StripCells(Lay l, int slots) => Cells(l.Strip, slots, l.Strip.Size.Y, l.Large ? 12 : S1);

    /// <summary>"T3", or "E2" for an Evolved weapon.</summary>
    private static string TierWord(World w, WeaponSlot ws) => $"{(IsEvolved(w, ws.Weapon) ? "E" : "T")}{ws.Tier}";

    /// <summary>A held weapon on one line: "Cryo GL T3" and its element (striped = a mutation gave it).</summary>
    private static void WeaponCell(CanvasItem c, World w, int p, Rect2 r, int index, int size)
    {
        WeaponSlot ws = w.WeaponAt(p, index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        (string? elem, bool filled) = ElementOf(w, p, ws.Weapon);
        Ui.Box(c, r, Ui.Tile, Ui.LineIdle, Hair, RSm);
        bool large = size > TMin;
        float h = r.Size.Y, pad = large ? S3 : S1 + 1, ew = elem != null ? IconMin + (large ? S2 : 2) : 0, room = r.Size.X - 2 * pad - ew;
        string tier = TierWord(w, ws), word = wd.ShortDisplay.Split(' ')[0];
        // Reflow: the name and tier, then its first word and tier (never "…"; the Breakdown and BUILD have the full name).
        string shown = Ui.First(room, size, Ui.Bold, $"{wd.ShortDisplay} {tier}", $"{word} {tier}", word);
        Ui.TextMid(c, r.Position + new Vector2(pad, 0), h, shown, size, Ui.Txt, Ui.Bold, room);
        if (elem != null) Ui.Element(c, elem, new Vector2(r.End.X - pad - IconMin, r.Position.Y + (h - IconMin) / 2), IconMin, filled);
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
    /// The hint bar for what's focused. LB RB only at 2P+ (the 1P tab row has them).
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
        if (s.Banner) { h.Add(("A", "Yes")); h.Add(("X", "No")); h.Add(("", "↓ Back")); return; }
        if (cur is Item it)
            switch (it.Kind)
            {
                case Kind.PickCard: case Kind.ShopCard: case Kind.Tile: h.Add(("Y", "About this")); break; // the box says what A and X do
                case Kind.Slot when !EmptySlot(w, p, it): case Kind.Owned: h.Add(("Y", "About this")); break;
                case Kind.TradeCard: h.Add(("A", "Open")); h.Add(("Y", "About this")); break;
                case Kind.TradeOut: h.Add(("X", "Cancel")); break;
                case Kind.TradeIn: h.Add(("A", "Yes")); h.Add(("X", "No")); break;
                case Kind.Ready:
                    h.Add(w.IsReady(p) ? ("B", "Not ready") : ("A", "Ready"));
                    if (w.VoteSlot >= 0 && (w.Setup.PlayerCount == 1 || w.VoteOf(p) >= 0)) h.Add(("X", w.Setup.PlayerCount == 1 ? "Vote" : "Clear vote"));
                    if (!w.IsReady(p) && Checks(w, p).Count > 0) h.Add(("", "↓ Checklist"));
                    break;
                case Kind.Check: h.Add(("A", "Go")); break;
            }
        if (!w.IsPrepBreak) h.Add(("View", "My build"));
        if (l.Large || w.IsPrepBreak) return;
        h.Add(("LB", ""));
        h.Add(("RB", "Tabs"));
    }
}
