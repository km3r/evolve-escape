using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Ui.Break;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The between-wave break (mockups.md "Simplify pass", Approved 2026-12-22): one panel per player (1P full screen, 2P
/// halves, 3–4P quadrants), tabs PICKS · SHOP · BUILD (· TRADE) on LB/RB and one READY in the header (RB past the last tab,
/// or ↑ from the top row), cards on a d-pad grid, and detail modals instead of scrolling text (Y; View = the Breakdown).
/// Destructive actions (replace, combine, fuse, sell) need a hold. Every number comes from a sim query; the sim decides
/// every outcome and a rejection shows its reason. This file: state, input and actions. The frame is in
/// BreakScreen.Frame.cs, the section bodies in .Sections.cs and .Trade.cs, the modals in .Modals.cs.
/// </summary>
public sealed partial class BreakScreen
{
    private enum Modal { None, Detail, Sheet, Replace, Craft, Compose }
    private enum Kind { PickCard, PickReroll, ShopCard, ShopReroll, Tile, Craft, Ready, Check, ChargeBuy, TradeCard, TradeIn, TradeOut, TradeTo, TradeAmount, TradePick, Slot, OwnedButton, Owned }
    private readonly record struct Item(Kind Kind, int Index, int Row, int Col, Rect2 Rect);
    /// <summary>A line of a modal: text, or a caps header, with an optional mark in front (an icon, a body slot or a strain ring).</summary>
    private readonly record struct Line(string Text, Color Color, bool Caps = false, string Icon = G.None, Color? IconColor = null, string? Slot = null, bool Bold = false, string? Tag = null);

    private sealed class Panel
    {
        public readonly MenuEdges E = new();
        public int Section;
        public readonly (int Row, int Col)[] Focus = new (int, int)[MaxSections];
        /// <summary>The TRADE gift composer (M5 Issue 6): receiver slot (-1 = first teammate) and amount.</summary>
        public int GiftTo = -1, GiftAmount = 20;
        /// <summary>The composer's kind (0 gift, 1 pass, 2 pool) and its pick (loadout weapon / shop card).</summary>
        public int TradeMode, PassWeapon, PoolCard;
        /// <summary>The composer's focused row.</summary>
        public int ComposeRow;
        /// <summary>The tab READY was reached from: LB, B or ↓ go back to it.</summary>
        public int Prev = 1;
        /// <summary>The Breakdown (View): its own focus and page.</summary>
        public readonly BuildSheet Sheet = new();
        public Modal Modal;
        public int Page, Pages = 1;
        public Item Target;
        public int CraftA = -1, CraftB = -1;
        public bool CraftFuse, SheetFromDetail;
        /// <summary>3–4P BUILD: the craft preview feeds a weapon, which of the weapon's ready crafts it shows, and the list you're in (0 serums, 1 items).</summary>
        public bool CraftFeed;
        public int Deed, OwnedList;
        /// <summary>Hold View: Explain (numbered labels over this panel, round 3); Pinned = a scripted Explain that stays.</summary>
        public bool Explain, ExplainPinned;
        /// <summary>Moved: any press since this break opened. ExplainUsed: Explain was held once this session. Until either,
        /// the tip line teaches Explain (review 2026-12-13 U3).</summary>
        public bool Moved, ExplainUsed;
        /// <summary>The craft modal is a shop fuse-in (Q-109): <see cref="CraftA"/> = the shop card, <see cref="CraftB"/> = the held partner.</summary>
        public bool ShopFuse;
        /// <summary>The request banner has focus (ui-ux §22.5: ↑ from the top row; ↑ again = READY).</summary>
        public bool Banner;
        public string Toast = "";
        public double ToastUntil;
        public readonly Queue<string> Script = new();
        public double ScriptWait;
    }

    private const string Ready = "action/ready";
    /// <summary>
    /// The sections are the break section registry (design-system §10, N1 Issue 21): order, labels, when each is shown
    /// (TRADE only at the Exchange, ui-ux §22.3) and enabled (SHOP and BUILD dimmed in the prep break, §19.7), and the
    /// opening focus come from <c>presentation/break-sections.json</c> and its conditions. The core bodies keep their
    /// indices (0 picks, 1 shop, 2 BUILD (section/loadout), 3 ready, 4 trade); an add-on section gets an index after them and draws
    /// through its plug-in (<see cref="IBreakSectionView"/>).
    /// </summary>
    private static readonly List<string> SectionIds = [Evolve.Ui.Break.SectionIds.Picks, Evolve.Ui.Break.SectionIds.Shop, Evolve.Ui.Break.SectionIds.Loadout, Evolve.Ui.Break.SectionIds.Ready, Evolve.Ui.Break.SectionIds.Trade];
    private const int ReadySection = 3, TradeSection = 4, MaxSections = 16;

    private static int SectionIndex(string? id)
    {
        if (id == null) return 1;
        int i = SectionIds.IndexOf(id);
        if (i >= 0) return i;
        if (SectionIds.Count >= MaxSections) return 1;
        SectionIds.Add(id); // an add-on section: the next free index
        return SectionIds.Count - 1;
    }

    private static string SectionId(int index) => index >= 0 && index < SectionIds.Count ? SectionIds[index] : Evolve.Ui.Break.SectionIds.Shop;

    /// <summary>The read-only run view the section conditions read (ADR-0006 §7).</summary>
    private sealed class BreakView(World w) : IBreakView
    {
        public bool IsPrepBreak => w.IsPrepBreak;
        public bool ExchangeOpen => w.ExchangeOpen;
        public bool HasOffer(int slot) => w.CurrentOffer(slot) != null;
        public bool Flag(string name) => false;
    }

    private static int[] SectionOrder(World w, int p) => [.. UiHost.Sections.Shown(new BreakView(w), p).Select(d => SectionIndex(d.Id))];

    private static bool SectionEnabled(World w, int p, int index) => UiHost.Sections.Get(SectionId(index)) is not BreakSectionDef d || UiHost.Sections.Enabled(d, new BreakView(w), p);

    /// <summary>Where focus opens (and goes after the last pick): picks if one waits, the prep break's READY, else the shop.</summary>
    private static int OpenSection(World w, int p) => SectionIndex(UiHost.Sections.OpenFirst(new BreakView(w), p));

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly Panel[] _p = [new(), new(), new(), new()];
    private World? _w;
    private Func<BreakCommand, ActionResult>? _act;
    private bool _wasInBreak;
    private double _time;
    /// <summary>
    /// N1 Issue 29 (ui-ux §23): a run's stage never shows before its picks. From a run's first frame until the sim leaves
    /// the prep break an opaque backdrop covers the world (the arena builds and warms up under it); then it fades out.
    /// </summary>
    private bool _covering;
    private double _revealAt = -1;
    private const double RevealSeconds = 0.4, RevealSecondsReduced = 0.15, FadeInSeconds = 0.3;
    private double _openedAt = -1;
    /// <summary>The prep backdrop (ui-ux §23.1: <c>color.surface.0</c>, fully opaque) until the N1 token file exists.</summary>
    public static readonly Color PrepBackdrop = Ui.Surface0;

    /// <summary>How much of the prep backdrop shows: 1 through the prep break, falling to 0 over the reveal (Issue 29 probe).</summary>
    public float CoverAlpha
    {
        get
        {
            if (_covering) return 1f;
            if (_revealAt < 0) return 0f;
            double dur = A11y.ReducedMotion ? RevealSecondsReduced : RevealSeconds;
            return (float)Math.Clamp(1.0 - (_time - _revealAt) / dur, 0.0, 1.0);
        }
    }

    /// <summary>The device in each slot, for button glyphs (keyboard keys vs pad buttons).</summary>
    public Func<int, DeviceId?> DeviceOf { get; set; } = _ => null;

    /// <summary>Recipes this profile has discovered (hints show exact partners for these).</summary>
    public HashSet<string> Discovered { get; } = new(StringComparer.Ordinal);

    public BreakScreen(Node parent)
    {
        _layer = new CanvasLayer { Layer = 3, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
    }

    public bool Visible => _layer.Visible && !(_w is World vw && !vw.InBreak && CoverAlpha > 0f); // the reveal fade isn't a menu

    /// <summary>Seconds after a wave ends before the panels open (the wave-end banner plays first, ui-ux §11.3).</summary>
    public double OpenDelay { get; set; } = ObjectiveHud.BannerSeconds;

    private bool _breakSeen;
    private double _breakAt;

    /// <summary>
    /// Queue scripted presses for a slot, run once the break opens (agents' screenshots, the self-test):
    /// "RB RB Y right hold:A wait:0.5" (buttons: up down left right A B X Y LB RB View; hold:A = a completed hold).
    /// </summary>
    public void Script(int slot, string keys)
    {
        foreach (string k in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries)) _p[slot].Script.Enqueue(k);
    }

    /// <summary>Text-fit probe (self-test): hide the panels again.</summary>
    internal void ProbeHide() => _layer.Visible = false;

    /// <summary>Text-fit probe (self-test): every player on <paramref name="section"/>, or the build sheet open.</summary>
    internal void ProbeState(int section, bool sheet)
    {
        foreach (Panel s in _p)
        {
            s.Section = section;
            s.Modal = sheet ? Modal.Sheet : Modal.None;
            s.Page = 0;
            s.Banner = false;
            s.Sheet.Reset();
            Array.Clear(s.Focus);
        }
        _canvas.QueueRedraw();
    }

    /// <summary>The fit probe: every panel shows modal <paramref name="modal"/> (0 Details, 1 craft preview, 2 replace, 3–5 the trade composers) where it has something to open it on.</summary>
    internal void ProbeModal(World w, int modal)
    {
        (int section, Kind kind, Modal m) = modal switch
        {
            0 => (1, Kind.ShopCard, Modal.Detail), 1 => (2, Kind.Craft, Modal.Craft), 2 => (0, Kind.PickCard, Modal.Replace), _ => (TradeSection, Kind.TradeCard, Modal.Compose),
        };
        ProbeState(section, false);
        using var cap = new TextCap(w.Setup.PlayerCount);
        for (int p = 0; p < w.Setup.PlayerCount; p++)
        {
            Panel s = _p[p];
            Lay l = LayoutFor(w, p);
            foreach (Item it in Items(w, p, section, l))
            {
                if (m == Modal.Craft && l.Small) // 3–4P: from the weapon's own tile
                {
                    if (it.Kind != Kind.Tile || Deeds(w, p, it.Index) is not { Count: > 0 } deeds || !deeds[0].Ready || deeds[0].Kind == CraftKind.Feed) continue;
                    s.Deed = 0;
                    SetDeed(s, deeds[0]);
                    Open(s, m, it);
                    break;
                }
                if (it.Kind != kind || m == Modal.Compose && it.Index != modal - 3) continue;
                if (m == Modal.Replace && (w.CurrentOffer(p) is not { Kind: PickKind.Mutation } o || w.ReplacedBy(p, o.Cards[it.Index].Id) == null)) continue;
                if (m == Modal.Compose) { s.TradeMode = CardMode[it.Index]; s.ComposeRow = 0; FitAsk(w, p, s); }
                if (m == Modal.Craft)
                {
                    if (Crafts(w, p)[it.Index] is not { Kind: CraftKind.Combine or CraftKind.Fuse } craft) continue; // as the live press does
                    (s.CraftA, s.CraftB, s.CraftFuse, s.ShopFuse) = (craft.A, craft.B, craft.Kind == CraftKind.Fuse, false);
                }
                Open(s, m, it);
                break;
            }
        }
    }

    public void Update(World w, double delta, Func<int, MenuButtons> buttons, Func<BreakCommand, ActionResult> act)
    {
        _time += delta;
        if (!ReferenceEquals(_w, w))
        {
            // A new world: a run starts covered (Issue 29), even one a scenario starts past its prep break.
            _covering = w.Run != null;
            _revealAt = -1;
        }
        _w = w;
        _act = act;
        if (_covering && !(w.InBreak && w.IsPrepBreak))
        {
            _covering = false; // the sim left the prep break this tick: the reveal starts now (presentation only)
            _revealAt = _time;
        }
        if (w.InBreak && !_breakSeen) { _breakSeen = true; _breakAt = _time; }
        if (!w.InBreak) _breakSeen = false;
        // The prep break (before W1) has no wave-end banner to wait for: its picks open on the first frame, so a new run
        // doesn't show the stage and then pop the menu over it (playtest 2026-11-16 F7).
        bool inBreak = w.InBreak && (w.IsPrepBreak || _time - _breakAt >= OpenDelay);
        _layer.Visible = inBreak || CoverAlpha > 0f;
        if (!inBreak && _wasInBreak) BuildModels.Release();
        if (inBreak && !_wasInBreak)
        {
            OpenBreak(w);
            if (w.Setup.PlayerCount >= 3) BuildModels.Warm(w);
            _openedAt = w.IsPrepBreak ? -1 : _time;
        }
        // After a wave the panels fade in over the arena instead of popping up (playtest 2026-12-24: "wave end jarring").
        float shown = !inBreak || _openedAt < 0 ? 1f : (float)Math.Clamp((_time - _openedAt) / (A11y.ReducedMotion ? RevealSecondsReduced : FadeInSeconds), 0.0, 1.0);
        _canvas.Modulate = _canvas.Modulate with { A = shown }; // fades everything, whatever its colour
        _wasInBreak = inBreak;
        if (!inBreak)
        {
            if (_layer.Visible) _canvas.QueueRedraw(); // the reveal fade
            return;
        }
        BuildModels.WarmStep();
        bool board = BoardShown(w);
        if (!board && _boardWasShown) foreach (Panel ps in _p) ps.E.Reset(); // the last call's press must not act in the panels
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Panel s = _p[p];
            RunScript(s, delta);
            s.E.Update(buttons(p), (float)delta);
            if (board) BoardHandle(w, p);
            else Handle(w, p, s);
        }
        if (board) BoardTick(w);
        TradeToasts(w); // M5 Issue 6: gift outcomes in both panels
        _boardWasShown = board;
        _canvas.QueueRedraw();
    }

    private bool _boardWasShown;

    private void OpenBreak(World w)
    {
        BoardReset();
        if (w.VoteSlot >= 0) BoardOpen(w); // a choice break starts on the shared board (§12.1)
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            Panel s = _p[p];
            s.E.Reset(); // the press that ended the wave must not act here
            s.Modal = Modal.None;
            s.Banner = false; // focus from the last break must not carry over (playtest 2026-11-16 F8)
            s.Prev = 1;
            Array.Clear(s.Focus);
            s.Section = OpenSection(w, p); // opening focus: picks if one waits, else the shop (§5.3); data: break-sections.json openFirst
            s.Toast = "";
            s.Moved = false;
        }
    }

    private static void RunScript(Panel s, double dt)
    {
        if (s.Script.Count == 0) return;
        if (s.ScriptWait > 0) { s.ScriptWait -= dt; return; }
        string k = s.Script.Dequeue();
        if (k == "explain") { s.Explain = s.ExplainPinned = true; s.ScriptWait = 0.15; return; } // screenshots: Explain stays up
        if (k.StartsWith("wait:", StringComparison.Ordinal))
        {
            s.ScriptWait = double.Parse(k[5..], CultureInfo.InvariantCulture);
            return;
        }
        bool hold = k.StartsWith("hold:", StringComparison.Ordinal);
        string name = hold ? k[5..] : k;
        Btn b = name.ToLowerInvariant() switch
        {
            "up" => Btn.Up, "down" => Btn.Down, "left" => Btn.Left, "right" => Btn.Right, "a" => Btn.A, "b" => Btn.B,
            "x" => Btn.X, "y" => Btn.Y, "lb" => Btn.LB, "rb" => Btn.RB, "view" => Btn.View, _ => Btn.Start,
        };
        if (hold) s.E.InjectHold(b);
        else s.E.Inject(b);
        s.ScriptWait = 0.15;
    }

    /// <summary>
    /// Headless check (engine self-test): for every active player, every section's items, every detail modal, the
    /// build sheet and every craft preview build without error, and scripted presses (sections, modals, a buy) act
    /// through <paramref name="act"/>. Drawing is not exercised (no frames run in the self-test). Returns the checks made.
    /// </summary>
    public int Exercise(World w, Func<BreakCommand, ActionResult> act)
    {
        _w = w;
        _act = act;
        int checks = 0;
        using var cap = new TextCap(w.Setup.PlayerCount);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Panel s = _p[p];
            Lay l = LayoutFor(w, p);
            for (int section = 0; section <= (w.ExchangeOpen ? TradeSection : ReadySection); section++)
            {
                s.Section = section;
                foreach (Item it in Items(w, p, section, l))
                {
                    s.Modal = Modal.Detail;
                    s.Target = it;
                    ModalContent(w, p, s);
                    checks++;
                }
            }
            for (int list = 0; list < 2 && l.Small; list++) // 3–4P: every serum and item
            {
                (s.Section, s.Focus[2], s.OwnedList) = (2, (ListRow0, 0), list);
                foreach (Item it in Items(w, p, 2, l))
                {
                    s.Target = it;
                    ModalContent(w, p, s);
                    checks++;
                }
                Array.Clear(s.Focus);
            }
            foreach (CraftEntry c in Crafts(w, p).Where(x => x.Kind is CraftKind.Combine or CraftKind.Fuse))
            {
                (s.CraftA, s.CraftB, s.CraftFuse, s.Modal) = (c.A, c.B, c.Kind == CraftKind.Fuse, Modal.Craft);
                ModalContent(w, p, s);
                checks++;
            }
            s.Modal = Modal.None;
            // Scripted presses: shop, details, page, close, buy the first card, the Breakdown and back, then past the last tab
            // to READY, its checklist and back up, and ready.
            s.Section = 1;
            Btn[] tabs = [.. Enumerable.Repeat(Btn.RB, TabOrder(w, p).Count(i => i != 0 && SectionEnabled(w, p, i)))];
            foreach (Btn b in (Btn[])[Btn.Y, Btn.RB, Btn.B, Btn.A, Btn.B, Btn.View, Btn.B, .. tabs, Btn.Down, Btn.Up, Btn.A])
            {
                s.E.Inject(b);
                s.E.Update(default, 1f / 60f);
                Handle(w, p, s);
                checks++;
            }
            if (s.Section == ReadySection) checks++;
        }
        return checks;
    }

    // ================================================================== input

    private void Handle(World w, int p, Panel s)
    {
        using var cap = new TextCap(w.Setup.PlayerCount);
        MenuEdges e = s.E;
        if (s.Modal != Modal.None)
        {
            HandleModal(w, p, s);
            return;
        }
        if (e.StepX != 0 || e.StepY != 0 || e.Pressed(Btn.A) || e.Pressed(Btn.B) || e.Pressed(Btn.X) || e.Pressed(Btn.Y) || e.Pressed(Btn.LB) || e.Pressed(Btn.RB))
            s.Moved = true;
        if (e.Pressed(Btn.LB)) Section(w, p, s, -1);
        if (e.Pressed(Btn.RB)) Section(w, p, s, +1);
        // View: tap = the Breakdown, hold = Explain while held (round 3). A scripted tap has no hold, so it opens at once.
        if (!s.ExplainPinned)
        {
            if (e.Held(Btn.View) && e.HeldFor(Btn.View) >= ExplainHold) s.Explain = s.ExplainUsed = true;
            if (ViewTap(e) && !s.Explain) Open(s, Modal.Sheet, default);
            if (!e.Held(Btn.View)) s.Explain = false;
        }
        else if (e.Pressed(Btn.B)) s.Explain = s.ExplainPinned = false;

        List<Item> items = Items(w, p, s.Section, LayoutFor(w, p));
        if (s.Banner)
        {
            if (RequestFor(w, p) is not Request rq) s.Banner = false;
            else
            {
                if (e.Pressed(Btn.A)) Send(p, rq.Accept);
                else if (e.Pressed(Btn.X)) Send(p, rq.Decline);
                else if (e.StepY < 0) { s.Banner = false; GoReady(s); }
                else if (e.StepY > 0 || e.Pressed(Btn.B)) s.Banner = false;
                return;
            }
        }
        if (items.Count == 0)
        {
            if (e.StepY != 0) Up(w, p, s);
            else if (e.Pressed(Btn.B) && w.IsReady(p)) Send(p, new BreakCommand(p, Ready, Index: 0));
            return;
        }
        Item cur = Focused(s, items);
        int dx = e.StepX, dy = e.StepY;
        if (w.Setup.PlayerCount >= 3 && s.Section == 2)
        {
            if (dx != 0 || dy != 0)
            {
                if (MoveQuarter(s, items, cur, dx, dx != 0 ? 0 : dy) is not Item to) { Up(w, p, s); return; }
                cur = to;
                dx = dy = 0;
            }
            else if (e.Pressed(Btn.B) && cur.Kind == Kind.Owned) { s.Focus[2] = (ButtonRow, s.OwnedList); return; } // out of the list first
        }
        if (dy < 0 && cur.Kind != Kind.Ready && !items.Exists(i => i.Row < cur.Row)) { Up(w, p, s); return; }
        if (dy > 0 && cur.Kind == Kind.Ready && items.Count == 1) { LeaveReady(w, p, s); return; } // no checklist: ↓ goes back down
        if (dx != 0 || dy != 0) cur = Move(items, cur, dx, dy);
        s.Focus[s.Section] = (cur.Row, cur.Col);

        if (e.Pressed(Btn.Y))
        {
            if (cur.Kind == Kind.Ready) Open(s, Modal.Sheet, cur);
            else if (cur.Kind == Kind.OwnedButton) EnterList(w, p, s, cur.Index);
            else if (cur.Kind is not Kind.PickReroll and not Kind.ShopReroll && !EmptySlot(w, p, cur)) Open(s, Modal.Detail, cur);
        }
        else if (e.Pressed(Btn.A)) Confirm(w, p, s, cur);
        else if (e.Pressed(Btn.B))
        {
            if (w.IsReady(p)) Send(p, new BreakCommand(p, Ready, Index: 0));
            else if (s.Section == ReadySection) LeaveReady(w, p, s);
        }
        else if (cur.Kind == Kind.ShopCard && e.Pressed(Btn.X)) Send(p, new BreakCommand(p, "action/lock", Index: cur.Index));
        else if (cur.Kind == Kind.ChargeBuy && e.Pressed(Btn.X) && w.PendingChargeBuy is ChargePurchase mine && mine.Initiator == p)
            Send(p, new BreakCommand(p, "action/charge-cancel"));
        else if (cur.Kind == Kind.TradeIn && e.Pressed(Btn.X))
            Send(p, cur.Index < 0 ? new BreakCommand(p, "action/pool-answer", "decline") : new BreakCommand(p, "action/trade-answer", "decline", cur.Index));
        else if (cur.Kind == Kind.TradeOut && e.Pressed(Btn.X))
            Send(p, cur.Index < 0 ? new BreakCommand(p, "action/pool-cancel") : new BreakCommand(p, "action/trade-cancel", Index: cur.Index));
        else if (cur.Kind is Kind.Ready or Kind.Check && e.Pressed(Btn.X)) ChangeVote(w, p);
        else if (cur.Kind == Kind.Tile && e.HeldFor(Btn.X) >= MenuEdges.HoldSeconds) Sell(w, p, s, cur.Index);
    }

    private void Sell(World w, int p, Panel s, int index)
    {
        if (Send(p, new BreakCommand(p, "action/sell", Index: index)).Ok) s.E.Reset(); // one sell per hold
    }

    /// <summary>LB / RB: the next enabled tab, no wrap. RB past the last one lands on READY; LB there goes back to where you came from (S-a).</summary>
    private void Section(World w, int p, Panel s, int dir)
    {
        if (s.Section == ReadySection) { if (dir < 0) LeaveReady(w, p, s); return; }
        int to = SectionIndex(UiHost.Sections.Step(SectionId(s.Section), dir, new BreakView(w), p));
        if (to == ReadySection) { GoReady(s); return; }
        s.Section = to;
        s.Banner = to == TradeSection && RequestFor(w, p) != null; // a request waits: that's what you came for
    }

    /// <summary>↑ from the top row (or from an empty section): the request banner if one waits, else READY.</summary>
    private void Up(World w, int p, Panel s)
    {
        if (RequestFor(w, p) != null) s.Banner = true;
        else GoReady(s);
    }

    /// <summary>Focus on the header's READY, with the checklist under it.</summary>
    private static void GoReady(Panel s)
    {
        if (s.Section != ReadySection) s.Prev = s.Section;
        s.Section = ReadySection;
        s.Focus[ReadySection] = (0, 0);
    }

    private static void LeaveReady(World w, int p, Panel s)
    {
        List<int> tabs = TabOrder(w, p);
        s.Section = tabs.Contains(s.Prev) && SectionEnabled(w, p, s.Prev) ? s.Prev : tabs.LastOrDefault(i => SectionEnabled(w, p, i));
    }

    /// <summary>Solo: the board again. 2P+: your vote comes off, and the last call opens for you.</summary>
    private void ChangeVote(World w, int p)
    {
        if (w.VoteSlot < 0) return;
        if (w.Setup.PlayerCount == 1) BoardOpen(w);
        else if (w.VoteOf(p) >= 0) Send(p, new BreakCommand(p, "action/vote", Index: -1));
    }

    /// <summary>View was tapped (a scripted press has no hold, so it counts at once).</summary>
    private static bool ViewTap(MenuEdges e) => e.Pressed(Btn.View) && !e.Held(Btn.View) || e.Released(Btn.View);

    private void Confirm(World w, int p, Panel s, Item cur)
    {
        switch (cur.Kind)
        {
            case Kind.PickCard:
                if (w.CurrentOffer(p) is PickOffer offer && offer.Kind == PickKind.Mutation && w.ReplacedBy(p, offer.Cards[cur.Index].Id) != null)
                    Open(s, Modal.Replace, cur);
                else Send(p, new BreakCommand(p, "action/pick", Index: cur.Index));
                if (w.CurrentOffer(p) == null && s.Modal == Modal.None) s.Section = OpenSection(w, p); // last pick: on to the shop (prep break: READY)
                break;
            case Kind.PickReroll: Send(p, new BreakCommand(p, "action/reroll-pick")); break;
            case Kind.TradeCard:
                s.TradeMode = CardMode[cur.Index];
                s.ComposeRow = 0;
                FitAsk(w, p, s);
                Open(s, Modal.Compose, cur);
                break;
            case Kind.Check:
                Check k = Checks(w, p)[cur.Index];
                if (k.Section == VoteCheck) ChangeVote(w, p);
                else
                {
                    s.Section = k.Section;
                    s.Banner = k.Section == TradeSection && RequestFor(w, p) != null;
                }
                break;
            case Kind.TradeIn:
                Send(p, cur.Index < 0 ? new BreakCommand(p, "action/pool-answer", "accept") : new BreakCommand(p, "action/trade-answer", "accept", cur.Index));
                break;
            case Kind.ChargeBuy:
                if (w.PendingChargeBuy is ChargePurchase pending)
                {
                    if (pending.Initiator != p && pending.Shares[p] >= 0 && (pending.ConfirmedMask & (1 << p)) == 0) Send(p, new BreakCommand(p, "action/charge-answer", "accept"));
                }
                else if (Send(p, new BreakCommand(p, "action/charge-buy")).Ok && w.Setup.PlayerCount > 1) Toast(p, "Asked the team · waiting");
                break;
            case Kind.ShopCard when w.ShopFusePartner(p, cur.Index) is int held && held >= 0:
                (s.CraftA, s.CraftB, s.CraftFuse, s.ShopFuse) = (cur.Index, held, true, true); // Q-109 fuse-in: preview, hold A
                Open(s, Modal.Craft, cur);
                break;
            case Kind.ShopCard: Send(p, new BreakCommand(p, "action/buy", Index: cur.Index)); break;
            case Kind.ShopReroll:
                if (w.WhyCannotRerollShop(p) is string why) Toast(p, why);
                else Send(p, new BreakCommand(p, "action/reroll-shop"));
                break;
            case Kind.Tile when s.Section == 2 && w.Setup.PlayerCount >= 3: TileAct(w, p, s, cur); break;
            case Kind.OwnedButton: EnterList(w, p, s, cur.Index); break;
            case Kind.Slot: case Kind.Owned: if (!EmptySlot(w, p, cur)) Open(s, Modal.Detail, cur); break;
            case Kind.Tile when s.Section != 2 || TileCraft(w, p, cur.Index) < 0: Open(s, Modal.Detail, cur); break;
            case Kind.Tile: case Kind.Craft: // a weapon in a ready craft previews it, as its row does
                CraftEntry c = Crafts(w, p)[cur.Kind == Kind.Tile ? TileCraft(w, p, cur.Index) : cur.Index];
                if (c.Kind == CraftKind.Feed) Send(p, new BreakCommand(p, "action/combine", "feed", c.B)); // Q-109: free, at once
                else if (c.Kind is CraftKind.Combine or CraftKind.Fuse)
                {
                    s.CraftA = c.A;
                    s.CraftB = c.B;
                    s.CraftFuse = c.Kind == CraftKind.Fuse;
                    s.ShopFuse = false;
                    Open(s, Modal.Craft, cur);
                }
                else Toast(p, c.Blocked ?? c.Text);
                break;
            case Kind.Ready:
                if (w.IsReady(p)) Send(p, new BreakCommand(p, Ready, Index: 0));
                else if (w.Setup.PlayerCount == 1 && w.VoteSlot >= 0 && w.VoteOf(p) < 0 && !_soloReadyAsked)
                {
                    _soloReadyAsked = true; // once per break: the first A opens the board in ready mode (§12.5)
                    BoardOpen(w, readyMode: true);
                }
                else Send(p, new BreakCommand(p, Ready));
                break;
        }
    }

    private void HandleModal(World w, int p, Panel s)
    {
        MenuEdges e = s.E;
        // Back is layered: the Breakdown returns to the detail it was opened from; anything else closes (§5.4).
        if (e.Pressed(Btn.B) || e.Pressed(Btn.Y) && s.Modal == Modal.Detail || ViewTap(e) && s.Modal == Modal.Sheet)
        {
            s.Modal = s.Modal == Modal.Sheet && s.SheetFromDetail ? Modal.Detail : Modal.None;
            s.SheetFromDetail = false;
            s.Page = 0;
            return;
        }
        if (s.Modal == Modal.Sheet) { s.Sheet.Update(e); return; }
        if (s.Modal == Modal.Compose) { HandleCompose(w, p, s); return; }
        if (e.Pressed(Btn.LB)) s.Page = Math.Max(0, s.Page - 1);
        if (e.Pressed(Btn.RB)) s.Page = Math.Min(s.Pages - 1, s.Page + 1);
        switch (s.Modal)
        {
            case Modal.Detail:
                if (ViewTap(e)) { Open(s, Modal.Sheet, s.Target); s.SheetFromDetail = true; return; }
                if (e.StepX != 0)
                {
                    // Neighbour: the next card or tile in the same row; the modal stays open and swaps content.
                    List<Item> items = Items(w, p, s.Section, LayoutFor(w, p));
                    List<Item> row = items.Where(i => i.Row == s.Target.Row && i.Kind == s.Target.Kind).OrderBy(i => i.Col).ToList();
                    int at = row.FindIndex(i => i.Index == s.Target.Index);
                    if (at >= 0 && at + e.StepX >= 0 && at + e.StepX < row.Count)
                    {
                        s.Target = row[at + e.StepX];
                        s.Focus[s.Section] = (s.Target.Row, s.Target.Col);
                        s.Page = 0;
                    }
                }
                if (s.Target.Kind == Kind.ShopCard && e.Pressed(Btn.X)) Send(p, new BreakCommand(p, "action/lock", Index: s.Target.Index));
                if (s.Target.Kind == Kind.Tile && e.HeldFor(Btn.X) >= MenuEdges.HoldSeconds) { Sell(w, p, s, s.Target.Index); s.Modal = Modal.None; }
                if (e.Pressed(Btn.A))
                {
                    Item t = s.Target;
                    s.Modal = Modal.None;
                    if (t.Kind is Kind.Slot or Kind.Owned) break; // nothing more to do with it
                    if (t.Kind != Kind.Tile || s.Section == 2 && (w.Setup.PlayerCount >= 3 ? Deeds(w, p, t.Index).Exists(d => d.Ready) : TileCraft(w, p, t.Index) >= 0)) Confirm(w, p, s, t);
                }
                break;
            case Modal.Replace:
                if (e.HeldFor(Btn.A) >= MenuEdges.HoldSeconds)
                {
                    if (Send(p, new BreakCommand(p, "action/pick", "replace", s.Target.Index)).Ok && w.CurrentOffer(p) == null) s.Section = OpenSection(w, p);
                    s.Modal = Modal.None;
                    s.E.Reset();
                }
                break;
            case Modal.Craft:
                if (e.StepX != 0 && w.Setup.PlayerCount >= 3 && !s.ShopFuse && s.Target.Kind == Kind.Tile) StepDeed(w, p, s, e.StepX);
                if (e.HeldFor(Btn.A) >= MenuEdges.HoldSeconds)
                {
                    if (s.ShopFuse) Send(p, new BreakCommand(p, "action/buy-fuse", s.CraftB.ToString(CultureInfo.InvariantCulture), s.CraftA));
                    else if (s.CraftFeed && w.Setup.PlayerCount >= 3) Send(p, new BreakCommand(p, "action/combine", "feed", s.CraftB));
                    else if (s.CraftFuse) Send(p, new BreakCommand(p, "action/fuse", s.CraftB.ToString(CultureInfo.InvariantCulture), s.CraftA));
                    else Send(p, new BreakCommand(p, "action/combine", Index: s.CraftA));
                    s.ShopFuse = false;
                    s.Modal = Modal.None;
                    s.E.Reset();
                }
                break;
        }
    }

    /// <summary>A body slot with nothing in it: there's nothing more to say about it.</summary>
    private static bool EmptySlot(World w, int p, Item it) => it.Kind == Kind.Slot && w.ImplantIn(p, Ui.BodySlots[it.Index]) == null;

    private static void Open(Panel s, Modal m, Item target)
    {
        s.Modal = m;
        s.Target = target;
        s.Page = 0;
        if (m == Modal.Sheet) s.Sheet.Reset();
    }

    private ActionResult Send(int p, BreakCommand c)
    {
        ActionResult r = _act!(c);
        if (!r.Ok) Toast(p, r.Reason ?? "can't");
        return r;
    }

    private void Toast(int p, string text)
    {
        _p[p].Toast = text;
        _p[p].ToastUntil = _time + 2.0;
    }

    private static Item Focused(Panel s, List<Item> items)
    {
        (int row, int col) = s.Focus[s.Section];
        List<Item> inRow = items.Where(i => i.Row == row).ToList();
        if (inRow.Count == 0) inRow = items.Where(i => i.Row == items.Min(x => x.Row)).ToList();
        return inRow.OrderBy(i => Math.Abs(i.Col - col)).First();
    }

    /// <summary>D-pad on the grid: ← → inside a row, ↑ ↓ to the nearest item of the next row that has one. No wrap.</summary>
    private static Item Move(List<Item> items, Item cur, int dx, int dy)
    {
        if (dx != 0)
        {
            Item? next = items.Where(i => i.Row == cur.Row && Math.Sign(i.Col - cur.Col) == dx).OrderBy(i => Math.Abs(i.Col - cur.Col)).Cast<Item?>().FirstOrDefault();
            if (next is Item n) cur = n;
        }
        if (dy != 0)
        {
            var rows = items.Select(i => i.Row).Distinct().Where(r => Math.Sign(r - cur.Row) == dy).OrderBy(r => Math.Abs(r - cur.Row)).ToList();
            if (rows.Count > 0)
            {
                float cx = cur.Rect.GetCenter().X;
                cur = items.Where(i => i.Row == rows[0]).OrderBy(i => Math.Abs(i.Rect.GetCenter().X - cx)).First();
            }
        }
        return cur;
    }
}

internal static class WorldUiExtensions
{
    /// <summary>Weapon tiles to draw: the character's slot count (4 in the slice).</summary>
    public static int SlotsShown(this World w, int p) => Math.Max(w.WeaponSlotCount(p), w.WeaponCount(p));
}

/// <summary>
/// A break section an add-on draws (design-system §10): registered in <c>UiRegistry.BreakSections</c> under its ID, with
/// an entry in <c>presentation/break-sections.json</c>. It gets the section body rectangle in design pixels.
/// </summary>
public interface IBreakSectionView
{
    void Draw(CanvasItem c, Rect2 body, World w, int slot);
}
