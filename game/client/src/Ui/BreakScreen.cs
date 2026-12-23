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
/// The between-wave break (ui-ux.md §5, Approved 2026-11-06): one panel per player (1P full screen, 2P halves, 3–4P
/// quadrants), four tabbed sections PICKS · SHOP · BUILD · READY (LB/RB), cards on a d-pad grid, and detail modals
/// instead of scrolling text (Y; View/C = BUILD › Breakdown). Destructive actions (replace, combine, fuse, sell) need a hold.
/// Every number comes from a sim query; the sim decides every outcome and a rejection shows its reason.
/// </summary>
public sealed partial class BreakScreen
{
    private enum Modal { None, Detail, Sheet, Replace, Craft }
    private enum Kind { PickCard, PickReroll, ShopCard, ShopReroll, Tile, Craft, Breakdown, Ready, TradeTo, TradeAmount, TradeSend, TradeIn, TradeOut, ChargeBuy, TradeMode, TradePick }
    private readonly record struct Item(Kind Kind, int Index, int Row, int Col, Rect2 Rect);
    private enum CraftKind { Combine, Fuse, Blocked, Hint, Feed }
    /// <summary>A BUILD craft row. <paramref name="Short"/>: shorter forms, longest first, for a row too narrow for
    /// <paramref name="Text"/> (no "…": playtest 2026-11-16 F5); Details always shows the full text.</summary>
    private readonly record struct CraftEntry(CraftKind Kind, int A, int B, string Text, string? Blocked, string[]? Short = null);
    private readonly record struct Line(string Text, int Size, Color Color, bool Caps = false, string Icon = G.None, Color? IconColor = null, string? Slot = null, bool Bold = false, bool Break = false, string? Tag = null, int PipHave = 0, int PipOf = 0);

    private sealed class Panel
    {
        public readonly MenuEdges E = new();
        public int Section;
        public readonly (int Row, int Col)[] Focus = new (int, int)[MaxSections];
        /// <summary>The TRADE gift composer (M5 Issue 6): receiver slot (-1 = first teammate) and amount.</summary>
        public int GiftTo = -1, GiftAmount = 20;
        /// <summary>The composer's kind (0 gift, 1 pass, 2 pool) and its pick (loadout weapon / shop card).</summary>
        public int TradeMode, PassWeapon, PoolCard;
        public Modal Modal;
        public int Page, Pages = 1;
        public Item Target;
        public int CraftA = -1, CraftB = -1;
        public bool CraftFuse, SheetFromDetail;
        /// <summary>Hold View: Explain (numbered labels over this panel, round 3); Pinned = a scripted Explain that stays.</summary>
        public bool Explain, ExplainPinned;
        /// <summary>Moved: any press since this break opened. ExplainUsed: Explain was held once this session. Until either,
        /// the tip line teaches Explain (review 2026-12-13 U3).</summary>
        public bool Moved, ExplainUsed;
        /// <summary>The craft modal is a shop fuse-in (Q-109): <see cref="CraftA"/> = the shop card, <see cref="CraftB"/> = the held partner.</summary>
        public bool ShopFuse;
        /// <summary>The header READY chip has focus (§19.4: ready from any section; ↑ from the top row, ↓ back).</summary>
        public bool Chip;
        /// <summary>The request banner has focus (ui-ux §22.5: ↑ from the top row; ↑ again = the ready chip).</summary>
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
    private const int TradeSection = 4, MaxSections = 16;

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
    private const double RevealSeconds = 0.4, RevealSecondsReduced = 0.15;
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

    // ---- Pause › BUILDS (pause-menu §3): a separate instance shows every player's Build sheet, read-only, in a wave too.
    private bool _sheetsOnly;

    /// <summary>The pause's BUILDS page is up.</summary>
    public bool SheetsOnly => _sheetsOnly;

    /// <summary>Open every active player's Build sheet in their panel (break geometry for the player count).</summary>
    public void ShowSheets(World w, int layer)
    {
        _w = w;
        _sheetsOnly = true;
        _layer.Layer = layer;
        foreach (Panel s in _p)
        {
            s.Modal = Modal.Sheet;
            s.SheetFromDetail = false;
            s.Page = 0;
            s.E.Reset(); // the A that opened BUILDS must be released first
        }
        _layer.Visible = true;
        _canvas.QueueRedraw();
    }

    /// <summary>Per frame on BUILDS: each player pages their own sheet (LB/RB). Returns 1 when anyone's B closes it, 2 on Start / Esc (resume).</summary>
    public int UpdateSheets(World w, double delta, Func<int, MenuButtons> buttons)
    {
        _time += delta;
        _w = w;
        int result = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Panel s = _p[p];
            s.E.Update(buttons(p), (float)delta);
            if (s.E.Pressed(Btn.Start)) result = 2;
            else if (s.E.Pressed(Btn.B) && result == 0) result = 1;
            else if (s.E.Pressed(Btn.LB)) s.Page = Math.Max(0, s.Page - 1);
            else if (s.E.Pressed(Btn.RB)) s.Page = Math.Min(s.Pages - 1, s.Page + 1);
        }
        if (result != 0) HideSheets();
        else _canvas.QueueRedraw();
        return result;
    }

    public void HideSheets()
    {
        _sheetsOnly = false;
        foreach (Panel s in _p) { s.Modal = Modal.None; s.Page = 0; }
        _layer.Visible = false;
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
            s.Chip = false;
            Array.Clear(s.Focus);
        }
        _canvas.QueueRedraw();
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
        if (inBreak && !_wasInBreak) OpenBreak(w);
        _wasInBreak = inBreak;
        if (!inBreak)
        {
            if (_layer.Visible) _canvas.QueueRedraw(); // the reveal fade
            return;
        }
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
            s.Chip = false; // READY from the last break must not carry over (playtest 2026-11-16 F8)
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
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Panel s = _p[p];
            Lay l = LayoutFor(w, p);
            for (int section = 0; section < 4; section++)
            {
                s.Section = section;
                foreach (Item it in Items(w, p, section, l))
                {
                    s.Modal = Modal.Detail;
                    s.Target = it;
                    ModalContent(w, p, s, l);
                    s.Modal = Modal.Sheet;
                    ModalContent(w, p, s, l);
                    checks += 2;
                }
            }
            foreach (CraftEntry c in Crafts(w, p).Where(x => x.Kind is CraftKind.Combine or CraftKind.Fuse))
            {
                (s.CraftA, s.CraftB, s.CraftFuse, s.Modal) = (c.A, c.B, c.Kind == CraftKind.Fuse, Modal.Craft);
                ModalContent(w, p, s, l);
                checks++;
            }
            s.Modal = Modal.None;
            // Scripted presses: shop, details, page, close, buy the first card, then ready.
            s.Section = 1;
            foreach (Btn b in new[] { Btn.Y, Btn.RB, Btn.B, Btn.A, Btn.RB, Btn.RB, Btn.A })
            {
                s.E.Inject(b);
                s.E.Update(default, 1f / 60f);
                Handle(w, p, s);
                checks++;
            }
        }
        return checks;
    }

    // ================================================================== input

    private void Handle(World w, int p, Panel s)
    {
        MenuEdges e = s.E;
        if (s.Modal != Modal.None)
        {
            HandleModal(w, p, s);
            return;
        }
        if (e.StepX != 0 || e.StepY != 0 || e.Pressed(Btn.A) || e.Pressed(Btn.B) || e.Pressed(Btn.X) || e.Pressed(Btn.Y) || e.Pressed(Btn.LB) || e.Pressed(Btn.RB))
            s.Moved = true;
        if (e.Pressed(Btn.LB)) { s.Chip = false; Section(w, p, s, -1); }
        if (e.Pressed(Btn.RB)) { s.Chip = false; Section(w, p, s, +1); }
        // View: tap = BUILD › Breakdown, hold = Explain while held (round 3). A scripted tap has no hold, so it opens at once.
        if (!s.ExplainPinned)
        {
            if (e.Held(Btn.View) && e.HeldFor(Btn.View) >= ExplainHold) s.Explain = s.ExplainUsed = true;
            if (e.Pressed(Btn.View) && !e.Held(Btn.View) || e.Released(Btn.View) && !s.Explain) Open(s, Modal.Sheet, default);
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
                else if (e.StepY < 0) { s.Banner = false; s.Chip = true; }
                else if (e.StepY > 0 || e.Pressed(Btn.B)) s.Banner = false;
                return;
            }
        }
        if (s.Chip)
        {
            // The READY chip: A readies from any section (user 2026-11-13); ↓ goes back to the section's focus.
            if (e.Pressed(Btn.A)) Confirm(w, p, s, new Item(Kind.Ready, 0, 0, 0, default));
            else if (e.Pressed(Btn.B) && w.IsReady(p)) Send(p, new BreakCommand(p, Ready, Index: 0));
            else if (e.StepY > 0 || e.Pressed(Btn.B)) s.Chip = false;
            return;
        }
        if (items.Count == 0)
        {
            if (e.StepY != 0) s.Chip = true;
            else if (e.Pressed(Btn.B) && w.IsReady(p)) Send(p, new BreakCommand(p, Ready, Index: 0));
            return;
        }
        Item cur = Focused(s, items);
        int dx = e.StepX, dy = e.StepY;
        if (dx != 0 && cur.Kind is Kind.TradeTo or Kind.TradeAmount or Kind.TradeMode or Kind.TradePick) { TradeAdjust(w, p, s, cur.Kind, dx); dx = 0; } // ←→ change the value
        if (dy < 0 && cur.Kind != Kind.Ready && !items.Exists(i => i.Row < cur.Row)) // ↑ from the top row: the request banner, else the ready chip
        {
            if (RequestFor(w, p) != null) s.Banner = true;
            else s.Chip = true;
            return;
        }
        if (dx != 0 || dy != 0) cur = Move(items, cur, dx, dy);
        s.Focus[s.Section] = (cur.Row, cur.Col);

        if (e.Pressed(Btn.Y))
        {
            if (cur.Kind == Kind.Ready) Open(s, Modal.Sheet, cur);
            else if (cur.Kind is not Kind.PickReroll and not Kind.ShopReroll) Open(s, Modal.Detail, cur);
        }
        else if (e.Pressed(Btn.A)) Confirm(w, p, s, cur);
        else if (e.Pressed(Btn.B))
        {
            if (w.IsReady(p)) Send(p, new BreakCommand(p, Ready, Index: 0));
        }
        else if (cur.Kind == Kind.ShopCard && e.Pressed(Btn.X)) Send(p, new BreakCommand(p, "action/lock", Index: cur.Index));
        else if (cur.Kind == Kind.ChargeBuy && e.Pressed(Btn.X) && w.PendingChargeBuy is ChargePurchase mine && mine.Initiator == p)
            Send(p, new BreakCommand(p, "action/charge-cancel"));
        else if (cur.Kind == Kind.TradeIn && e.Pressed(Btn.X))
            Send(p, cur.Index < 0 ? new BreakCommand(p, "action/pool-answer", "decline") : new BreakCommand(p, "action/trade-answer", "decline", cur.Index));
        else if (cur.Kind == Kind.TradeOut && e.Pressed(Btn.X))
            Send(p, cur.Index < 0 ? new BreakCommand(p, "action/pool-cancel") : new BreakCommand(p, "action/trade-cancel", Index: cur.Index));
        else if (cur.Kind == Kind.TradeAmount && e.Pressed(Btn.X)) s.GiftAmount = s.GiftAmount >= w.Currency(p) ? w.Content.Shop.Exchange.MinAmount : w.Currency(p); // all ↔ minimum
        else if (cur.Kind == Kind.Ready && e.Pressed(Btn.X) && w.VoteSlot >= 0)
        {
            if (w.Setup.PlayerCount == 1) BoardOpen(w); // solo: X reopens the board
            else if (w.VoteOf(p) >= 0) Send(p, new BreakCommand(p, "action/vote", Index: -1)); // 2P+: clear → the last call opens for you
        }
        else if (cur.Kind == Kind.Tile && e.HeldFor(Btn.X) >= MenuEdges.HoldSeconds) Sell(w, p, s, cur.Index);
    }

    private void Sell(World w, int p, Panel s, int index)
    {
        if (Send(p, new BreakCommand(p, "action/sell", Index: index)).Ok) s.E.Reset(); // one sell per hold
    }

    private void Section(World w, int p, Panel s, int dir)
    {
        // No wrap: RB always ends on READY (§5.3); disabled sections are skipped (the prep break: picks and READY, §19.7).
        s.Section = SectionIndex(UiHost.Sections.Step(SectionId(s.Section), dir, new BreakView(w), p));
    }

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
            case Kind.TradeSend:
                if (Send(p, SendCommand(w, p, s)).Ok) Toast(p, "Sent · waiting for an answer");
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
            case Kind.Tile: Open(s, Modal.Detail, cur); break;
            case Kind.Breakdown: Open(s, Modal.Sheet, cur); break;
            case Kind.Craft:
                CraftEntry c = Crafts(w, p)[cur.Index];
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
        // Back is layered: the build sheet returns to the detail it was opened from; anything else closes (§5.4).
        if (e.Pressed(Btn.B) || (e.Pressed(Btn.Y) && s.Modal is Modal.Detail or Modal.Sheet))
        {
            s.Modal = s.Modal == Modal.Sheet && s.SheetFromDetail ? Modal.Detail : Modal.None;
            s.SheetFromDetail = false;
            s.Page = 0;
            return;
        }
        if (e.Pressed(Btn.LB)) s.Page = Math.Max(0, s.Page - 1);
        if (e.Pressed(Btn.RB)) s.Page = Math.Min(s.Pages - 1, s.Page + 1);
        switch (s.Modal)
        {
            case Modal.Detail:
                if (e.Pressed(Btn.View)) { s.Modal = Modal.Sheet; s.SheetFromDetail = true; s.Page = 0; return; }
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
                    if (t.Kind != Kind.Tile) Confirm(w, p, s, t);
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
                if (e.HeldFor(Btn.A) >= MenuEdges.HoldSeconds)
                {
                    if (s.ShopFuse) Send(p, new BreakCommand(p, "action/buy-fuse", s.CraftB.ToString(CultureInfo.InvariantCulture), s.CraftA));
                    else if (s.CraftFuse) Send(p, new BreakCommand(p, "action/fuse", s.CraftB.ToString(CultureInfo.InvariantCulture), s.CraftA));
                    else Send(p, new BreakCommand(p, "action/combine", Index: s.CraftA));
                    s.ShopFuse = false;
                    s.Modal = Modal.None;
                    s.E.Reset();
                }
                break;
        }
    }

    private static void Open(Panel s, Modal m, Item target)
    {
        s.Modal = m;
        s.Target = target;
        s.Page = 0;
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

    // ================================================================== layout

    /// <summary>Panel geometry for one player at this player count (ui-ux §5.2, §5.11), in design pixels.</summary>
    private sealed class Lay
    {
        public int N;
        public Rect2 Panel, Frame;
        public float Pad = 12, HeaderY, HeaderH, NudgeY, NudgeH, TabsY, TabsH, BodyY, BodyW;
        public Vector2 Card, Pick;
        public float CardGap, PickGap, RowY, RowH, RerollW, SummaryY, SummaryLine;
        public int SummaryLines;
        public float TileY, TileH, TileW, CraftY, CraftH, HintY, HintH;
        public bool BuildColumn, BuildStrip, ShopTiles, Nudge;
        /// <summary>3–4P: the build strip's height above the hints on this tab (0 elsewhere; round 3).</summary>
        public float Strip;
        /// <summary>This player's tip line shows (Tips on, and at 3–4P room for it).</summary>
        public bool Tips;
        public Rect2 Modal;
        public int Fs, NameFs, PriceFs, HeaderFs;
    }

    private Lay LayoutFor(World w, int p)
    {
        int n = w.Setup.PlayerCount;
        bool nudge = NudgeFor(w, p) != null || RequestFor(w, p) != null;
        var l = new Lay { N = n, Nudge = nudge };
        if (n == 1)
        {
            l.Frame = new Rect2(26, 14, 1228, 772);
            l.Panel = new Rect2(38, 24, 1204, 752);
            l.Pad = 0;
            l.HeaderY = 0; l.HeaderH = 48; l.HeaderFs = 26;
            l.NudgeH = 0;
            l.TabsY = 52; l.TabsH = 36;
            l.BodyY = 108; l.BodyW = 800;
            l.Card = new Vector2(191, 230); l.CardGap = 12;
            l.Pick = new Vector2(258, 260); l.PickGap = 13;
            l.RowH = 44; l.RerollW = 300;
            l.SummaryLine = 30; l.SummaryLines = 2;
            l.TileH = 88; l.TileW = 194; l.TileY = 592;
            l.CraftH = 40; l.HintY = 700; l.HintH = 52;
            l.BuildColumn = true; l.ShopTiles = false; // round 3: the build rail shows the weapons in every tab
            l.Modal = new Rect2(8, 96, 784, 592);
            l.Fs = 24; l.NameFs = 26; l.PriceFs = 30;
        }
        else if (n == 2)
        {
            l.Panel = new Rect2(p == 0 ? 38 : 646, 68, 596, 708);
            l.HeaderY = 6; l.HeaderH = 44; l.HeaderFs = 24;
            l.NudgeY = 52; l.NudgeH = nudge ? 34 : 0;
            l.TabsY = nudge ? 92 : 56; l.TabsH = 36;
            l.BodyY = l.TabsY + 44; l.BodyW = 572;
            l.Card = new Vector2(137, 200); l.CardGap = 8;
            l.Pick = new Vector2(185, 200); l.PickGap = 8;
            l.RowH = 40; l.RerollW = 300;
            l.SummaryLine = 28; l.SummaryLines = 2;
            l.TileH = 64; l.TileW = 137; l.TileY = 514;
            l.CraftH = 34; l.HintY = 660; l.HintH = 40;
            l.BuildStrip = true;
            float top = nudge ? 90 : 48;
            l.Modal = new Rect2(8, top, 580, 656 - top);
            l.Fs = 22; l.NameFs = 24; l.PriceFs = 28;
        }
        else
        {
            Vector2[] q = [new(38, 24), new(646, 24), new(38, 424), new(646, 424)];
            l.Panel = new Rect2(q[p], new Vector2(596, 352));
            l.HeaderY = 4; l.HeaderH = 38; l.HeaderFs = 22;
            l.NudgeY = 46; l.NudgeH = nudge ? 28 : 0;
            l.TabsY = nudge ? 78 : 46; l.TabsH = 30;
            l.BodyY = l.TabsY + 38; l.BodyW = 572;
            l.Card = new Vector2(137, nudge ? 124 : 136); l.CardGap = 8;
            l.Pick = new Vector2(186, nudge ? 124 : 136); l.PickGap = 7;
            l.RowH = 32; l.RerollW = 96;
            l.SummaryLine = 26; l.SummaryLines = 1;
            l.TileH = 64; l.TileW = 137; l.TileY = l.BodyY;
            l.CraftH = 32; l.HintY = 318; l.HintH = 30;
            l.Modal = new Rect2(8, 42, 580, 272);
            l.Fs = 22; l.NameFs = 22; l.PriceFs = 24;
            // Bigger text sizes: the cards grow by what the tier / price rows grow, so names keep their 2 lines (§20.7.4, F5).
            float grow = Ui.Pitch(54) - 54;
            l.Card.Y += grow;
            l.Pick.Y += grow;
            // Tips on (round 3): the tip line fits between the reroll row (a tighter gap above it) and a thinner build
            // strip; the cards keep their size. With the nudge banner up there's no room, so the tip waits for it to go.
            l.Tips = TipsOn(p) && !nudge;
        }
        if (n < 3) l.Tips = TipsOn(p);
        // The Special shop's 5th card (M3 Issue 10): the row keeps its width, cards get narrower.
        int offerCount = w.ShopOffers(p).Length;
        if (offerCount > 4) l.Card.X = MathF.Floor((l.BodyW - (offerCount - 1) * l.CardGap) / offerCount);
        float cardsBottom = l.BodyY + MathF.Max(l.Card.Y, 0);
        l.RowY = cardsBottom + (n >= 3 && l.Tips ? 4 : 10);
        l.SummaryY = l.RowY + l.RowH + 8;
        if (n >= 3) l.SummaryY = l.RowY; // 3–4P: the summary sits beside the reroll button
        l.CraftY = l.BodyY + l.TileH + 8;
        l.Strip = StripH(l, _p[p].Section) + (l.N >= 3 && l.Tips ? TipH : 0); // the tip line sits above the strip
        return l;
    }

    private List<Item> Items(World w, int p, int section, Lay l)
    {
        var items = new List<Item>();
        float x0 = l.Pad;
        switch (section)
        {
            case 0:
                if (w.CurrentOffer(p) is not PickOffer offer) break;
                for (int i = 0; i < offer.Cards.Count; i++)
                    items.Add(new Item(Kind.PickCard, i, 0, i, new Rect2(x0 + i * (l.Pick.X + l.PickGap), l.BodyY, l.Pick)));
                items.Add(new Item(Kind.PickReroll, 0, 1, 0, new Rect2(x0, l.BodyY + l.Pick.Y + 10, l.RerollW, l.RowH)));
                break;
            case 1:
                ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
                for (int i = 0; i < offers.Length; i++)
                    if (offers[i] != null) items.Add(new Item(Kind.ShopCard, i, 0, i, new Rect2(x0 + i * (l.Card.X + l.CardGap), l.BodyY, l.Card)));
                items.Add(new Item(Kind.ShopReroll, 0, 1, 0, new Rect2(x0, l.RowY, l.RerollW, l.RowH)));
                if (w.ChargeOfferNow.Offered) // M5 Issue 3 (ui-ux §22.2): the team revive charge, right of Reroll
                    items.Add(new Item(Kind.ChargeBuy, 0, 1, 1, new Rect2(x0 + l.RerollW + 10, l.RowY, l.N >= 3 ? 250 : 262, l.RowH)));
                if (l.ShopTiles || l.BuildStrip)
                    for (int i = 0; i < w.WeaponCount(p); i++)
                        items.Add(new Item(Kind.Tile, i, 2, i, TileRect(l, i)));
                break;
            case 2:
            {
                BuildTab bt = BuildLayout(w, p, l);
                for (int i = 0; i < w.WeaponCount(p); i++)
                    items.Add(new Item(Kind.Tile, i, 0, i, new Rect2(x0 + i * (l.TileW + 8), bt.TileY, l.TileW, bt.TileH)));
                int craftRow = 1;
                foreach (CraftRow cr in bt.Rows)
                    if (cr.Header == null) items.Add(new Item(Kind.Craft, cr.Entry, craftRow++, 0, cr.Rect));
                if (bt.Breakdown is Rect2 bd) items.Add(new Item(Kind.Breakdown, 0, craftRow, 0, bd));
                else if (l.N >= 3) items.Add(new Item(Kind.Breakdown, 0, craftRow, 0, StripRect(l, 2))); // 3–4P: the body row opens it
                break;
            }
            case 3:
                items.Add(new Item(Kind.Ready, 0, 0, 0, new Rect2(x0, l.BodyY, l.BodyW, l.N >= 3 ? 64 : 84)));
                break;
            case TradeSection:
                if (!w.ExchangeOpen) break;
                float rh = l.N >= 3 ? 34 : 40, width = l.N == 1 ? l.BodyW : l.Panel.Size.X - 2 * l.Pad, y = l.BodyY;
                int row = 0;
                if (w.PendingPool is TradePool ask && ask.Asks[p] > 0 && (ask.PaidMask & (1 << p)) == 0)
                { items.Add(new Item(Kind.TradeIn, -1, row++, 0, new Rect2(x0, y, width, rh))); y += rh + 6; } // a pool ask (id −1)
                foreach (TradeRequest t in w.Trades) // requests waiting for you first: they're the time-limited ones
                    if (t.To == p) { items.Add(new Item(Kind.TradeIn, t.Id, row++, 0, new Rect2(x0, y, width, rh))); y += rh + 6; }
                foreach (Kind k in ComposerRows(_p[p]))
                {
                    items.Add(new Item(k, 0, row++, 0, new Rect2(x0, y, k == Kind.TradeSend ? MathF.Min(width, 260) : width, rh)));
                    y += rh + 6;
                }
                foreach (TradeRequest t in w.Trades)
                    if (t.From == p) { items.Add(new Item(Kind.TradeOut, t.Id, row++, 0, new Rect2(x0, y, width, rh))); y += rh + 6; }
                if (w.PendingPool?.Initiator == p) { items.Add(new Item(Kind.TradeOut, -1, row++, 0, new Rect2(x0, y, width, rh))); y += rh + 6; }
                break;
        }
        return items;
    }

    private static Rect2 TileRect(Lay l, int i)
    {
        float x = l.Pad + i * (l.TileW + 8);
        return new Rect2(x, l.TileY, l.TileW, l.TileH);
    }

    /// <summary>A BUILD-tab craft row, or a group header (<see cref="Header"/> set, <see cref="Entry"/> −1).</summary>
    private readonly record struct CraftRow(string? Header, int Entry, Rect2 Rect);

    /// <summary>The BUILD tab's geometry (build legibility round 3): room for the craft bracket, the weapon tiles, crafts
    /// grouped READY NOW / ONE STEP AWAY / HINTS (headers at 1–2P only), crafts that don't fit, and the ▸ Breakdown row (1–2P).</summary>
    private readonly record struct BuildTab(float TileY, float TileH, List<CraftRow> Rows, int Hidden, float ListY, Rect2? Breakdown, bool MoreInline);

    private static string CraftGroup(CraftKind k) => k switch
    {
        CraftKind.Combine or CraftKind.Fuse or CraftKind.Feed => "READY NOW",
        CraftKind.Blocked => "ONE STEP AWAY",
        _ => "HINTS",
    };

    private BuildTab BuildLayout(World w, int p, Lay l)
    {
        float bracket = l.N >= 3 ? 20 : 28;
        float tileY = l.BodyY + bracket, tileH = l.N >= 3 ? 64 : l.TileH;
        float listY = tileY + tileH + 10, y = listY;
        float bdH = l.N == 1 ? 44 : 38;
        // 1–2P: the tile summary sits at a fixed line (1P 540, 2P 470); the list and the Breakdown row end above it.
        float limit = l.N == 1 ? 540 - bdH - 12 : l.N == 2 ? 470 - bdH - 12 : l.HintY - 4 - l.Strip;
        float hh = l.N >= 3 ? 0 : Ui.Pitch(20) + 6;
        List<CraftEntry> crafts = Crafts(w, p);
        var rows = new List<CraftRow>();
        string? last = null;
        int hidden = 0;
        if (crafts.Count == 0) y += Ui.Pitch(22) * 2 + 12; // the empty-state lines
        for (int i = 0; i < crafts.Count; i++)
        {
            string g = CraftGroup(crafts[i].Kind);
            float need = (g != last ? hh : 0) + l.CraftH;
            if (y + need > limit) { hidden = crafts.Count - i; break; }
            if (g != last && hh > 0) { rows.Add(new CraftRow(g, -1, new Rect2(l.Pad, y, l.BodyW, hh))); y += hh; }
            last = g;
            rows.Add(new CraftRow(null, i, new Rect2(l.Pad, y, l.BodyW, l.CraftH)));
            y += l.CraftH + 4;
        }
        bool moreInline = hidden > 0 && rows.Count > 0 && y + Ui.Pitch(20) > limit; // no line left: "+n" goes in the last row
        if (hidden > 0 && !moreInline) y += Ui.Pitch(20) + 4;
        Rect2? bd = l.N <= 2 ? new Rect2(l.Pad, y + 6, l.BodyW, bdH) : null;
        return new BuildTab(tileY, tileH, rows, hidden, listY, bd, moreInline);
    }

    /// <summary>The craft list (§5.8): possible now → blocked → hints.</summary>
    private List<CraftEntry> Crafts(World w, int p)
    {
        var now = new List<CraftEntry>();
        var blocked = new List<CraftEntry>();
        var hints = new List<CraftEntry>();
        ContentSet c = w.Content;
        int n = w.WeaponCount(p);
        for (int i = 0; i < n; i++)
        {
            int partner = w.CombinePartner(p, i);
            if (partner <= i) continue;
            CombinePreview cp = w.PreviewCombine(p, i);
            WeaponDef wdef = c.WeaponList[w.WeaponAt(p, i).Weapon];
            string name = wdef.Display;
            string text = $"COMBINE 2× {name} T{cp.FromTier} → T{cp.ToTier} · free";
            string[] shortText = [$"COMBINE {wdef.ShortDisplay} → T{cp.ToTier} · free", $"COMBINE → T{cp.ToTier}"];
            (cp.Blocked == null ? now : blocked).Add(new CraftEntry(cp.Blocked == null ? CraftKind.Combine : CraftKind.Blocked, i, partner, text, cp.Blocked, shortText));
        }
        for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
                if (w.PreviewFuse(p, a, b) is FusePreview f)
                {
                    WeaponDef wa = c.WeaponList[w.WeaponAt(p, a).Weapon], wb = c.WeaponList[w.WeaponAt(p, b).Weapon];
                    string pa = wa.Display, pb = wb.Display;
                    string text = $"FUSE {pa} T{w.WeaponAt(p, a).Tier} + {pb} T{w.WeaponAt(p, b).Tier} → {c.Weapon(f.ResultId).Display} E{w.FusedLevel(w.WeaponAt(p, a).Tier, w.WeaponAt(p, b).Tier)} · fee {f.Fee}";
                    string result = c.Weapon(f.ResultId).Display;
                    int lv = w.FusedLevel(w.WeaponAt(p, a).Tier, w.WeaponAt(p, b).Tier);
                    string[] shortText = [$"FUSE {wa.ShortDisplay} + {wb.ShortDisplay} → {result} · fee {f.Fee}", $"FUSE → {result} E{lv} · fee {f.Fee}", $"FUSE → {result}"];
                    (f.Blocked == null ? now : blocked).Add(new CraftEntry(f.Blocked == null ? CraftKind.Fuse : CraftKind.Blocked, a, b, text, f.Blocked, shortText));
                }
        for (int i = 0; i < n; i++)
        {
            int copy = w.FeedCopyFor(p, i); // Q-109: a held parent copy can feed its Evolved weapon
            if (copy < 0) continue;
            WeaponSlot e = w.WeaponAt(p, i), cs = w.WeaponAt(p, copy);
            int after = w.EvolvedLevelFor(e.EvolvedPoints + w.FeedPoints(cs.Tier));
            string ed = c.WeaponList[e.Weapon].Display;
            now.Add(new CraftEntry(CraftKind.Feed, i, copy, $"FEED {c.WeaponList[cs.Weapon].Display} T{cs.Tier} → {ed} E{e.Tier}→E{after} · free", null,
                [$"FEED → {ed} E{e.Tier}→E{after} · free", $"FEED → E{after}"]));
        }
        IReadOnlyCollection<string> known = KnownRecipes(w, p);
        for (int i = 0; i < n; i++)
        {
            string id = c.WeaponList[w.WeaponAt(p, i).Weapon].Id;
            foreach (FusionPartner fp in w.PreviewWeapon(p, id, w.WeaponAt(p, i).Tier, i).Partners)
            {
                if (fp.OwnedIndex >= 0) continue;
                string hint = known.Contains(fp.Recipe.Id)
                    ? $"{c.Weapon(id).Display} + {c.Weapon(fp.PartnerId).Display} → {c.Weapon(fp.Recipe.Result).Display}"
                    : $"{c.Weapon(id).Display}: fuses with {RecipeHints.Describe(c.Weapon(fp.PartnerId))}";
                if (!hints.Any(h => h.Text == hint)) hints.Add(new CraftEntry(CraftKind.Hint, i, -1, hint, null));
            }
        }
        return [.. now, .. blocked, .. hints];
    }

    private IReadOnlyCollection<string> KnownRecipes(World w, int p)
    {
        if (!w.RevealsRecipes(p)) return Discovered;
        var all = new HashSet<string>(Discovered, StringComparer.Ordinal);
        foreach (RecipeDef r in w.Content.RecipeList) if (w.RecipeAvailable(r)) all.Add(r.Id); // the Recipe Scanner never reveals a recipe with a locked parent
        return all;
    }

    // ================================================================== drawing

    private void Paint(UiCanvas c)
    {
        if (_w is not World w) return;
        float cover = _sheetsOnly ? 0f : CoverAlpha;
        if (!(w.InBreak || _sheetsOnly))
        {
            if (cover > 0f) c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), PrepBackdrop with { A = cover }); // the reveal (§23.1)
            return;
        }
        // The prep break hides the stage completely (Issue 29, §23.1); later breaks dim the frozen arena (any aspect).
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), cover > 0f ? PrepBackdrop with { A = cover } : Ui.ScrimBreak);
        if (_sheetsOnly)
        {
            c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.Surface0 with { A = 0.9f }); // nothing of the break or HUD under the sheets
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (w.IsActive(p)) PanelDraw(c, w, p);
            return;
        }
        if (BoardShown(w))
        {
            c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.ScrimFaint);
            BoardPaint(c, w);
            return;
        }
        int n = w.Setup.PlayerCount;
        if (n >= 2) SharedStrip(c, w, n);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p)) PanelDraw(c, w, p);
        if (n == 3) SharedQuadrant(c, w);
    }

    private void SharedStrip(CanvasItem c, World w, int n)
    {
        Rect2 r = n == 2 ? new Rect2(38, 24, 1204, 36) : new Rect2(38, 382, 1204, 36);
        if (n == 3) return; // 3P: the shared quadrant carries it
        Ui.Box(c, r, Ui.Strip, Ui.LineFrame, 1, 5);
        RunView run = w.Run!.Value;
        float x = r.Position.X + 14;
        if (w.VoteSlot >= 0)
        {
            x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "vote ", 22, Ui.Txt2);
            Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, Tally(w), 22, Ui.Txt, Ui.Bold, r.GetCenter().X - 100 - x);
        }
        else
        {
            x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "next ", 22, Ui.Txt2);
            Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, NextWaveName(w), 22, Ui.Txt, Ui.Bold, r.GetCenter().X - 100 - DifficultyRoom(w) - x); // clear of the ready list
        }
        // §20.2: the difficulty word, right end before the ready list.
        string diffWord = ObjectiveHud.DifficultyWord(w);
        if (diffWord.Length > 0)
            Ui.TextMid(c, new Vector2(r.GetCenter().X - 100 - DifficultyRoom(w), r.Position.Y), r.Size.Y, diffWord, 22, Ui.Txt2, null, DifficultyRoom(w) - 8, HorizontalAlignment.Right);
        ReadyList(c, w, new Vector2(r.GetCenter().X - 90, r.Position.Y), r.Size.Y);
        string waiting = Waiting(w);
        if (waiting.Length > 0) Ui.TextMid(c, new Vector2(r.End.X - 380, r.Position.Y), r.Size.Y, waiting, 22, Ui.Txt, null, 366, HorizontalAlignment.Right);
    }

    /// <summary>Room the difficulty word takes in the 2P+ shared strip (0 with none).</summary>
    private static float DifficultyRoom(World w) => ObjectiveHud.DifficultyWord(w) is { Length: > 0 } d ? Ui.Width(d, 22) + 20 : 0f;

    private void SharedQuadrant(CanvasItem c, World w)
    {
        var r = new Rect2(646, 424, 596, 352);
        Ui.Box(c, r, Ui.Panel, Ui.LineFrame, 1, 6);
        RunView run = w.Run!.Value;
        Ui.Text(c, r.Position + new Vector2(16, 14), "NEXT", 22, Ui.Txt2, Ui.Bold);
        Ui.Text(c, r.Position + new Vector2(16, 14), ObjectiveHud.DifficultyWord(w), 22, Ui.Txt2, null, 564, HorizontalAlignment.Right); // §20.2: its title row
        if (w.VoteSlot >= 0) Ui.Text(c, r.Position + new Vector2(16, 42), Tally(w), 22, Ui.Txt, Ui.Bold, 564);
        else Ui.Text(c, r.Position + new Vector2(16, 42), NextWaveName(w), 28, Ui.Txt, Ui.Bold, 564);
        if (w.SpecialShopOpen) Ui.Text(c, r.Position + new Vector2(16, 248), "★◎ SPECIAL SHOP this break", 22, Ui.Txt, Ui.Bold);
        Ui.Text(c, r.Position + new Vector2(16, 100), "READY", 22, Ui.Txt2, Ui.Bold);
        for (int p = 0; p < 3; p++)
        {
            Vector2 at = r.Position + new Vector2(16 + p * 120, 132);
            Ui.Draw(c, Ui.Shape(p), at, 34, Ui.PlayerColor(p));
            Ui.Draw(c, w.IsReady(p) ? G.Check : G.None, at + new Vector2(42, 2), 30, Ui.Txt);
            if (!w.IsReady(p)) Ui.Frame(c, new Rect2(at + new Vector2(46, 6), new Vector2(22, 22)), Ui.Txt2, 2f, 2); // not ready: a hollow box, not "…" (§19.6)
        }
        string waiting = Waiting(w);
        if (waiting.Length > 0) Ui.Text(c, r.Position + new Vector2(16, 196), waiting, 26, Ui.Txt, null, 564);
        float gx = r.Position.X + 16 + Ui.Text(c, r.Position + new Vector2(16, 300), "Team glance", 22, Ui.Txt2) + 16;
        for (int p = 0; p < 3; p++)
        {
            int sets = w.ActiveSetBonuses(p).Count;
            int evolved = Enumerable.Range(0, w.WeaponCount(p)).Count(i => IsEvolved(w, w.WeaponAt(p, i).Weapon));
            Ui.Draw(c, Ui.Shape(p), new Vector2(gx, r.Position.Y + 300), 22, Ui.PlayerColor(p));
            gx += 28 + Ui.Text(c, new Vector2(gx + 28, r.Position.Y + 298), $"★{sets} ▣{evolved}", 22, Ui.Txt) + 24;
        }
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

    private static void ReadyList(CanvasItem c, World w, Vector2 pos, float h)
    {
        float x = pos.X;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Ui.Draw(c, Ui.Shape(p), new Vector2(x, pos.Y + (h - 20) / 2), 20, Ui.PlayerColor(p));
            x += 24;
            if (w.IsReady(p)) Ui.Draw(c, G.Check, new Vector2(x, pos.Y + (h - 20) / 2), 20, Ui.Txt);
            else Ui.Frame(c, new Rect2(x + 1, pos.Y + (h - 18) / 2, 18, 18), Ui.Txt2, 2f, 2); // not ready (§19.6)
            x += 34;
        }
    }

    /// <summary>"waiting on ▲ P2 · 0:12" (the nudge), or "" when nobody is waited on.</summary>
    private static string Waiting(World w)
    {
        int notReady = -1, count = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p) && !w.IsReady(p)) { notReady = p; count++; }
        if (count != 1 || w.Setup.PlayerCount < 2) return "";
        int left = w.Run!.Value.NudgeTicksLeft;
        string t = left > 0 ? $" · {left / SimConstants.TickRate / 60}:{left / SimConstants.TickRate % 60:00}" : "";
        return $"waiting on P{notReady + 1}{t}";
    }

    /// <summary>The nudge for this player (the last one not ready, 2P+): seconds left (0 = run out), or null.</summary>
    private static float? NudgeFor(World w, int p)
    {
        if (w.Setup.PlayerCount < 2 || w.IsReady(p) || w.Run is not RunView run || run.NudgeTicksLeft < 0) return null;
        for (int o = 0; o < SimConstants.MaxPlayers; o++)
            if (o != p && w.IsActive(o) && !w.IsReady(o)) return null;
        return run.NudgeTicksLeft / (float)SimConstants.TickRate;
    }

    private void PanelDraw(CanvasItem c, World w, int p)
    {
        Panel s = _p[p];
        Lay l = LayoutFor(w, p);
        Color pc = Ui.PlayerColor(p);
        bool kb = Ui.IsKeyboard(DeviceOf(p));
        float? nudge = NudgeFor(w, p);
        // Frame: 2 px in the player's colour; at the nudge's 0 it pulses gently (60↔100%, 1 Hz, no flash).
        // Reduced motion (§20.7.3): a static 3 px frame instead of the pulse; flash reduction halves the swing (A11y.Pulse).
        float pulse = nudge is 0f ? A11y.Pulse(_time, 0.4f) : 1f;
        float fw = nudge is 0f && A11y.ReducedMotion ? 3 : 2;
        if (l.N == 1)
        {
            Ui.Box(c, l.Frame, Ui.Panel, pc with { A = pulse }, fw, 8);
        }
        else Ui.Box(c, l.Panel, Ui.Panel, pc with { A = pulse }, fw, 6);

        Vector2 o = l.Panel.Position;
        var t = new Xf(c, o);
        Header(t, w, p, l);
        if (_sheetsOnly)
        {
            // Pause › BUILDS: the header and the sheet only (no sections, no ready or nudge state; read-only).
            Hints(t, w, p, l, s, null, kb);
            DrawModal(t, w, p, l, s, kb);
            return;
        }
        if (l.NudgeH > 0 && RequestFor(w, p) is Request req) RequestBanner(t, l, pc, req, s.Banner && s.Modal == Modal.None, w);
        else if (nudge is float left && l.NudgeH > 0) NudgeBanner(t, l, pc, left, w);
        Tabs(t, w, p, l, s.Section, pc);
        List<Item> items = Items(w, p, s.Section, l);
        Item? cur = items.Count > 0 && !s.Chip ? Focused(s, items) : null; // the READY chip holds the focus
        bool dim = s.Modal != Modal.None;
        switch (s.Section)
        {
            case 0: DrawPicks(t, w, p, l, items, cur, dim); break;
            case 1: DrawShop(t, w, p, l, items, cur, dim); break;
            case 2: DrawLoadout(t, w, p, l, items, cur, dim, s); break;
            case 3: DrawReady(t, w, p, l, items, cur); break;
            case TradeSection: DrawTrade(t, w, p, l, items, cur, s); break;
            default: // an add-on section draws through its plug-in
                if (UiHost.Registry.BreakSections.Get(SectionId(s.Section)) is IBreakSectionView view)
                    view.Draw(t.C, new Rect2(t.P(l.Pad, l.BodyY), new Vector2(l.BodyW, l.HintY - l.BodyY)), w, p);
                break;
        }
        if (l.BuildColumn) BuildColumn(t, w, p, s, cur);
        if (StripH(l, s.Section) > 0) QuadStrip(t, w, p, l, cur);
        if (l.BuildStrip && s.Section != 2 && s.Section != 1) BuildStrip(t, w, p, l);
        else if (l.BuildStrip && s.Section == 1) BuildStripLines(t, w, p, l);
        if (s.Modal == Modal.None && !s.Explain && l.Tips) TipLine(t, w, p, l, cur);
        Hints(t, w, p, l, s, cur, kb);
        if (s.Modal != Modal.None) DrawModal(t, w, p, l, s, kb);
        else if (s.Explain) Explain(t, w, p, l, s);
        if (_time < s.ToastUntil)
        {
            float tw = MathF.Min(Ui.Width(s.Toast, 22) + 28, l.Panel.Size.X - 24);
            var tr = new Rect2(t.O + new Vector2((l.Panel.Size.X - tw) / 2, l.HintY - 44), new Vector2(tw, 36));
            Ui.Box(c, tr, Ui.Tooltip, Ui.Txt2, 1, 5);
            Ui.TextMid(c, tr.Position + new Vector2(14, 0), 36, s.Toast, 22, Ui.Txt, null, tw - 28);
        }
    }

    /// <summary>Draw helpers in panel-local coordinates.</summary>
    private readonly struct Xf(CanvasItem c, Vector2 o)
    {
        public readonly CanvasItem C = c;
        public readonly Vector2 O = o;
        public Vector2 P(float x, float y) => O + new Vector2(x, y);
        public Rect2 R(Rect2 r) => new(O + r.Position, r.Size);
        public Rect2 R(float x, float y, float w, float h) => new(O + new Vector2(x, y), new Vector2(w, h));
    }

    /// <summary>
    /// Header (§5.3): right block first (ready chip, currency), then the left block fitted into what's left: shape, name
    /// (trimmed), level, XP bar (1–2P) or mini loadout + body map (3–4P), and at 1P the next wave if it still fits.
    /// </summary>
    private void Header(Xf t, World w, int p, Lay l)
    {
        CanvasItem c = t.C;
        Color pc = Ui.PlayerColor(p);
        float y = l.HeaderY, h = l.HeaderH, x = l.Pad;
        int fs = l.HeaderFs;
        // Right: the ready chip, then the currency to its left.
        float right = l.Panel.Size.X - l.Pad;
        bool ready = w.IsReady(p);
        float cw = _sheetsOnly ? 0 : Ui.Width("READY", 20, Ui.Bold) + 40; // Pause › BUILDS: no ready chip (nothing to ready mid-run)
        var chipR = t.R(right - cw, y + (h - 30) / 2, cw, 30);
        bool chipFocus = _p[p].Chip && _p[p].Modal == Modal.None;
        if (!_sheetsOnly)
        {
            Ui.Box(c, chipR, Colors.Transparent, chipFocus ? Ui.Focus : ready ? pc : Ui.LineOff, chipFocus ? 3 : 2, 5);
            if (chipFocus) Ui.Draw(c, Ui.Shape(p), chipR.Position + new Vector2(-9, -11), 18, pc);
            if (ready) Ui.Draw(c, G.Check, chipR.Position + new Vector2(6, 6), 18, Ui.Txt);
            else Ui.Frame(c, new Rect2(chipR.Position + new Vector2(8, 8), new Vector2(14, 14)), Ui.Txt2, 1.5f, 2);
            Ui.TextMid(c, chipR.Position + new Vector2(28, 0), 30, "READY", 20, ready ? Ui.Txt : Ui.Txt2, Ui.Bold);
        }
        string cur = w.Currency(p).ToString(CultureInfo.InvariantCulture);
        float cwid = Ui.Width(cur, l.PriceFs - 2, Ui.Bold);
        float coinX = chipR.Position.X - 12 - cwid;
        Ui.TextMid(c, new Vector2(coinX, chipR.Position.Y - 4), 38, cur, l.PriceFs - 2, Ui.Txt, Ui.Bold);
        Ui.Draw(c, G.Coin, new Vector2(coinX - 24, chipR.Position.Y + 5), 20, Ui.Txt);
        float rightStart = coinX - 24 - t.O.X - 14; // panel-local x where the right block begins

        // Left: what's fixed, then the name gets the rest.
        string lv = $"Lv {w.Level(p)}";
        float lvW = Ui.Width(lv, 22) + 8;
        float minisW = 0; // round 3: the 3–4P build strip shows the weapons and body, so the header has no mini loadout
        float xpW = l.N <= 2 ? 82 : 0;
        string ch = w.Character(p)?.Display ?? "Subject";
        if (ch.Contains('"')) ch = ch.Split('"')[1]; // Subject 01 "Baseline" -> Baseline
        float nameMax = rightStart - (x + fs + 8) - 12 - lvW - xpW - minisW;
        if (nameMax < 70 && xpW > 0) { nameMax += xpW; xpW = 0; } // the XP bar goes before the name gets too short
        Ui.Draw(c, Ui.Shape(p), t.P(x, y + (h - fs) / 2), fs, pc);
        x += fs + 8;
        // The character name drops before anything is cut (shape + "P1" stay; §20.7.4 corner panel rule).
        string who = Ui.First(MathF.Max(40, nameMax), fs, Ui.Bold, $"P{p + 1} {ch}", $"P{p + 1}");
        x += Ui.TextMid(c, t.P(x, y), h, who, fs, Ui.Txt, Ui.Bold, MathF.Max(40, nameMax)) + 12;
        x += Ui.TextMid(c, t.P(x, y), h, lv, 22, Ui.Txt2) + 8;
        if (xpW > 0)
        {
            Ui.Bar(c, t.R(x, y + h / 2 - 4, 70, 8), w.Xp(p) / MathF.Max(1f, w.XpToNext(p)), Ui.Txt2);
            x += xpW;
        }
        if (l.N == 1)
        {
            // The next wave sits right-aligned before the currency, only when it fits.
            RunView run = w.Run!.Value;
            string difficulty = ObjectiveHud.DifficultyWord(w);
            string next = $"next: {NextWaveName(w)}" + (difficulty.Length > 0 ? $" · {difficulty}" : "");
            float nw = Ui.Width(next, 22);
            if (rightStart - x - 16 >= nw) Ui.TextMid(c, new Vector2(t.O.X + rightStart - nw, chipR.Position.Y - 4), 38, next, 22, Ui.Txt2);
        }
    }

    private void NudgeBanner(Xf t, Lay l, Color pc, float left, World w)
    {
        CanvasItem c = t.C;
        var r = t.R(l.Pad, l.NudgeY, l.Panel.Size.X - 2 * l.Pad, l.NudgeH);
        float pulse = left <= 0f ? (A11y.ReducedMotion ? 1f : 1f - A11y.Pulse(_time, 0.4f)) / 0.4f : 0f; // 0–1 (static white with reduced motion)
        Ui.Box(c, r, Ui.SlotBg, pc.Lerp(Ui.White, pulse * 0.4f), 2, 5);
        string text = left > 0f ? $"Everyone else is ready · {(int)left / 60}:{(int)left % 60:00}" : "everyone else is ready and waiting on you";
        Ui.TextMid(c, r.Position + new Vector2(12, 0), r.Size.Y, text, 22, Ui.Txt, Ui.Bold, r.Size.X - 24);
        float total = w.Content.Run(w.Run!.Value.Id).BreakNudgeSeconds;
        c.DrawRect(new Rect2(r.Position + new Vector2(2, r.Size.Y - 6), new Vector2((r.Size.X - 4) * Math.Clamp(left / total, 0f, 1f), 4)), pc);
    }

    private void Tabs(Xf t, World w, int p, Lay l, int on, Color pc)
    {
        CanvasItem c = t.C;
        float width = l.N == 1 ? l.BodyW : l.Panel.Size.X - 2 * l.Pad;
        int[] order = SectionOrder(w, p);
        float tw = width / order.Length;
        c.DrawLine(t.P(l.Pad, l.TabsY + l.TabsH), t.P(l.Pad + width, l.TabsY + l.TabsH), Ui.Rule, 1);
        int fs = l.N >= 3 || order.Length > 4 ? 20 : 22;
        for (int pos = 0; pos < order.Length; pos++)
        {
            int i = order[pos];
            string badge = i switch
            {
                0 => w.PendingPicks(p).Count > 0 || w.CurrentOffer(p) != null ? $" ⇧{Math.Max(1, w.PendingPicks(p).Count)}" : " ✓",
                1 => w.SpecialShopOpen ? " ★" : "", // the Special shop this break (UI review)
                2 => Crafts(w, p).Count(x => x.Kind is CraftKind.Combine or CraftKind.Fuse) is int k && k > 0 ? $" ⛓{k}" : "",
                3 => w.IsReady(p) ? " ✓" : "",
                TradeSection => w.Trades.Count(x => x.To == p) is int inbox && inbox > 0 ? $" ✉{inbox}" : "",
                _ => "",
            };
            var r = t.R(l.Pad + pos * tw, l.TabsY, tw, l.TabsH);
            bool shut = !SectionEnabled(w, p, i); // e.g. the shop opens after wave 1 (§19.7)
            if (shut) badge = "";
            Ui.TextMid(c, r.Position, r.Size.Y, (UiHost.Sections.Get(SectionId(i))?.Label ?? SectionId(i)) + badge, fs, shut ? Ui.Off : i == on ? Ui.Txt : Ui.Txt2, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
            if (i == on) c.DrawRect(new Rect2(r.Position.X + 6, r.End.Y - 3, r.Size.X - 12, 3), pc);
        }
    }

    // ---------------------------------------------------------------- sections

    private void DrawPicks(Xf t, World w, int p, Lay l, List<Item> items, Item? cur, bool dim)
    {
        CanvasItem c = t.C;
        if (w.CurrentOffer(p) is not PickOffer offer)
        {
            Ui.Text(c, t.P(l.Pad, l.BodyY + 10), "No picks waiting", l.NameFs, Ui.Txt2);
            Ui.Text(c, t.P(l.Pad, l.BodyY + 48), "Level-ups queue here between waves.", 22, Ui.Off);
            return;
        }
        Color a = dim ? Ui.White with { A = 0.4f } : Ui.White;
        int waiting = w.PendingPicks(p).Count;
        foreach (Item it in items)
        {
            bool focus = cur is Item f && f.Kind == it.Kind && f.Index == it.Index;
            if (it.Kind == Kind.PickCard) PickCard(t, w, p, l, offer, it, focus, dim);
            else RerollButton(t, l, it.Rect, w.RerollCost(p, offer.Kind), w.Currency(p) >= w.RerollCost(p, offer.Kind) ? null : "need more", focus, dim, p);
        }
        // Summary: the focused card's top change (a loss always wins).
        if (cur is Item ci && ci.Kind == Kind.PickCard)
        {
            var (added, removed) = w.OfferModifiers(p, ci.Index);
            IReadOnlyList<StatChange> ch = w.PreviewStats(p, added, removed);
            string kind = offer.Kind switch { PickKind.Stat => "STAT", PickKind.Item => "BONUS ITEM", _ => "MUTATION" };
            string head = offer.Kind == PickKind.Item ? $"{kind} · free · {waiting} waiting" : $"{kind} for Lv {offer.Level} · {waiting} waiting"; // the level that earned it (review U17: "LEVEL 1" read as wrong next to "Lv 4")
            if (w.IsPrepBreak) // §19.7: "START · IMPLANT · 1 of 2"
                head = $"START · {(w.Content.Mutation(offer.Cards[0].Id).Kind == Evolve.Core.Content.MutationKind.Implant ? "IMPLANT" : "SERUM")} · {3 - waiting} of 2 · before wave 1";
            var lines = new List<string> { head };
            if (offer.Kind == PickKind.Mutation && SetLine(w, p, offer.Cards[ci.Index].Id) is string setLine) lines.Add(setLine); // G5
            if (!l.BuildColumn) lines.AddRange(TopChanges(ch, 1)); // 1P: the rail's CHANGES has it (review U16)
            if (Ui.PairLine(w.PickPairings(p, ci.Index)) is { Length: > 0 } pl) lines.Add(pl);
            Summary(t, l, lines, dim, l.N >= 3 ? ci.Rect.End.Y + 10 : ci.Rect.End.Y + l.RowH + 18);
        }
    }

    private void PickCard(Xf t, World w, int p, Lay l, PickOffer offer, Item it, bool focus, bool dim)
    {
        CanvasItem c = t.C;
        PickCard card = offer.Cards[it.Index];
        Rect2 r = t.R(it.Rect);
        bool small = l.N >= 3;
        if (offer.Kind == PickKind.Stat)
        {
            CardFrame(c, r, G.Stat, "STAT", null, focus, dim, p, Ui.Card, false);
            float y = r.Position.Y + 38;
            string desc = BreakSections.Describe(w.Content, card);
            string valuePart = desc.Split("  ")[0];
            float statBottom = r.End.Y - (small ? 8 : 34) - Ui.Pitch(26);
            y += Ui.Draw(c, new Vector2(r.Position.X + 10, y), Ui.Layout(valuePart, l.NameFs, r.Size.X - 20, statBottom - y, Ui.Bold, small ? 2 : 3), Ui.Txt, r.Size.X - 20);
            string roman = card.Tier switch { 1 => "I", 2 => "II", _ => "III" };
            Ui.Text(c, new Vector2(r.Position.X + 10, y + 2), $"tier {roman} {new string('▮', card.Tier)}", 22, Ui.Txt2);
            if (!small && w.Content.Stats.Contains(card.Id))
            {
                StatDef st = w.Content.Stats.Get(card.Id);
                var (added, removed) = w.OfferModifiers(p, it.Index);
                StatChange? sc = w.PreviewStats(p, added, removed).Where(x => x.Stat.Id == st.Id).Cast<StatChange?>().FirstOrDefault();
                if (sc is StatChange s2) Ui.Text(c, new Vector2(r.Position.X + 10, r.End.Y - 34), $"{BreakSections.Format(st, s2.Before)} → {BreakSections.Format(st, s2.After)}", 22, Ui.Txt);
            }
            return;
        }
        if (offer.Kind == PickKind.Item)
        {
            // Bonus item pick (M3 Issue 9): name and description; ui-ux §12 refines the card.
            ItemDef item = w.Content.Item(card.Id);
            CardFrame(c, r, G.Item, small ? "" : "ITEM", null, focus, dim, p, Ui.Card, false);
            float iy = r.Position.Y + 38;
            iy += Ui.Draw(c, new Vector2(r.Position.X + 10, iy), Ui.Layout(item.Display, l.NameFs, r.Size.X - 20, 2 * Ui.Pitch(l.NameFs + 4), Ui.Bold, 2), Ui.Txt, r.Size.X - 20);
            IReadOnlyList<Pairing> imarks = w.PickPairings(p, it.Index);
            float ibottom = imarks.Count > 0 ? r.End.Y - MarkSize(l) - 12 : r.End.Y - 8;
            if (!small) MoreOrText(c, new Vector2(r.Position.X + 10, iy + 4), item.Description, r.Size.X - 20, ibottom - iy - 4);
            if (imarks.Count > 0 && r.End.Y - MarkSize(l) - 8 >= iy) Ui.PairMarks(c, imarks, new Vector2(r.Position.X + 10, r.End.Y - MarkSize(l) - 8), MarkSize(l), MaxMarks(l), r.Size.X - 20);
            return;
        }
        MutationDef m = w.Content.Mutation(card.Id);
        bool implant = m.Kind == MutationKind.Implant;
        // C3 / §19.2: serum and implant cards differ in shape, not only the word (serum: round pill; implant: square with a band).
        CardFrame(c, r, implant ? G.Implant : G.Serum, implant ? (small ? "IMPLANT" : $"IMPLANT · {Ui.SlotWord(m.Slot)}") : "SERUM", null, focus, dim, p, Ui.Card, false,
                  mutation: implant ? 2 : 1);
        if (implant) Ui.BodySlot(c, r.Position + new Vector2(r.Size.X - 30, 6), 26, m.Slot);
        float yy = r.Position.Y + 38;
        string ribText = w.ReplacedBy(p, card.Id) is string was ? $"⚠ replaces {w.Content.Mutation(was).Display}" : implant ? "→" : m.Exclusive != null ? "exclusive" : "";
        IReadOnlyList<Pairing> mmarks = w.PickPairings(p, it.Index);
        // At 3P/4P the other marks sit in the ribbon (MarkRibbon), so they need its room too (3P 130%: the chip ran into them).
        bool markRib = small && ribText.Length == 0 && mmarks.Any(x => x.Kind is not (PairingKind.Strain or PairingKind.SetBonus));
        float mutBottom = r.End.Y - (ribText.Length > 0 ? Ui.Pitch(l.Fs) + 14 : markRib ? Ui.Pitch(20) + 16 : 4);
        yy += Ui.Draw(c, new Vector2(r.Position.X + 10, yy), Ui.Layout(m.Display, l.NameFs, r.Size.X - 20, mutBottom - Ui.Pitch(28) - yy, Ui.Bold, 2), Ui.Txt, r.Size.X - 20);
        StrainDef? strain = w.Content.StrainForTag(m.Strain);
        string? old = w.ReplacedBy(p, card.Id);
        int now = strain != null ? w.StrainCount(p, m.Strain) : 0;
        int next = now + 1 - (old != null && w.Content.Mutation(old).Strain == m.Strain ? 1 : 0);
        bool completes = strain != null && strain.Sets.Any(s => now < s.Count && next >= s.Count);
        // ui-ux §21.2: the strain chip, then "Cryo 1→2" (the name drops on narrow cards), bar pips toward the next set, ★ when one completes.
        if (strain != null)
        {
            float sx = r.Position.X + 10, chipH = 22;
            sx += Ui.TagMark(c, strain.Tag, new Vector2(sx, yy + 2), chipH) + 6;
            string words = (small ? "" : strain.Display + " ") + $"{now}→{next}";
            if (Ui.Width(words, 22, completes ? Ui.Bold : Ui.Body) > r.End.X - sx - 40) words = $"{now}→{next}";
            sx += Ui.Text(c, new Vector2(sx, yy + 2), words, 22, completes ? Ui.Txt : Ui.Txt2, completes ? Ui.Bold : null, r.End.X - sx - 8) + 6;
            if (mmarks.FirstOrDefault(x => x.Kind == PairingKind.Strain) is { Of: > 0 } sp && r.End.X - sx >= sp.Of * 9 + 4)
                sx += Ui.Pips(c, new Vector2(sx, yy + 2), chipH, sp.Count, sp.Of, Ui.StrainColor(strain.Tag)) + 6;
            if (completes && r.End.X - sx - 8 >= 24 + Ui.Width("SET", 20, Ui.Bold)) // G5: say it, not only ★
            {
                Ui.Draw(c, G.Star, new Vector2(sx, yy + 2), 22, Ui.StrainColor(strain.Tag));
                Ui.TextMid(c, new Vector2(sx + 24, yy + 2), 22, "SET", 20, Ui.StrainColor(strain.Tag), Ui.Bold);
            }
            else if (completes && r.End.X - sx >= 24) Ui.Draw(c, G.Star, new Vector2(sx, yy + 2), 22, Ui.StrainColor(strain.Tag));
        }
        yy += Ui.Pitch(28);
        // The other marks (fits N of your weapons, reactions from a fill): above the ribbon, or in it at 3P/4P.
        List<Pairing> rest = mmarks.Where(x => x.Kind is not (PairingKind.Strain or PairingKind.SetBonus)).ToList();
        if (rest.Count > 0 && !small)
        {
            float my = mutBottom - MarkSize(l) - 4;
            if (my >= yy) { Ui.PairMarks(c, rest, new Vector2(r.Position.X + 10, my), MarkSize(l), MaxMarks(l), r.Size.X - 20); mutBottom = my - 2; }
        }
        if (!small && mutBottom - yy >= Ui.MinPx) MoreOrText(c, new Vector2(r.Position.X + 10, yy), m.Description, r.Size.X - 20, mutBottom - yy);
        string rib = old != null
            ? Ui.First(r.Size.X - 20, l.Fs, Ui.Bold, $"⚠ replaces {w.Content.Mutation(old).Display}", "⚠ replaces", "⚠")
            : implant ? $"→ empty {Ui.SlotWord(m.Slot).ToLowerInvariant()}" : m.Exclusive != null ? "exclusive" : "";
        if (small && old == null && rest.Count > 0) MarkRibbon(c, r, rest);
        else if (rib.Length > 0) Ribbon(c, r, rib, l.Fs, old != null);
    }

    /// <summary>
    /// A card's description in the room left (wrapping, then down to 18 px); if it still doesn't fit, a pointer to the
    /// Details modal instead of a cut-off line (§20.7.4 rule 2, playtest 2026-11-16 F5).
    /// </summary>
    private static void MoreOrText(CanvasItem c, Vector2 pos, string text, float w, float h)
    {
        if (h < Ui.MinPx || text.Length == 0) return;
        Ui.Block b = Ui.Layout(text, 22, w, h);
        if (b.Fits) Ui.Draw(c, pos, b, Ui.Txt2, w);
        else Ui.Text(c, pos, "more → Details", 20, Ui.Txt2, null, w);
    }

    private void DrawShop(Xf t, World w, int p, Lay l, List<Item> items, Item? cur, bool dim)
    {
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(p);
        for (int i = 0; i < offers.Length; i++)
        {
            Rect2 rr = t.R(new Rect2(l.Pad + i * (l.Card.X + l.CardGap), l.BodyY, l.Card));
            if (offers[i] is not ShopOffer o)
            {
                Ui.Box(t.C, rr, Colors.Transparent, Ui.Rule, 1, 8);
                Ui.TextMid(t.C, rr.Position, rr.Size.Y, "SOLD", 22, Ui.Off, Ui.Bold, rr.Size.X, HorizontalAlignment.Center);
                continue;
            }
            bool focus = cur is Item f && f.Kind == Kind.ShopCard && f.Index == i;
            ShopCard(t, w, p, l, o, i, rr, focus, dim);
        }
        Item reroll = items.First(x => x.Kind == Kind.ShopReroll);
        string? why = w.WhyCannotRerollShop(p);
        RerollButton(t, l, reroll.Rect, w.ShopRerollCost(p), why, cur is Item cr && cr.Kind == Kind.ShopReroll, dim, p);
        bool charge = false;
        foreach (Item ch in items)
            if (ch.Kind == Kind.ChargeBuy) { ChargeButton(t, w, p, l, ch.Rect, cur is Item cc && cc.Kind == Kind.ChargeBuy, dim); charge = true; }
        if (l.ShopTiles || l.BuildStrip)
            for (int i = 0; i < w.SlotsShown(p); i++)
                WeaponTile(t, w, p, TileRect(l, i), i, cur is Item ct && ct.Kind == Kind.Tile && ct.Index == i, dim, OutlineFor(w, p, cur), l);
        // Summary for the focused card.
        if (cur is Item ci && ci.Kind == Kind.ShopCard && offers[ci.Index] is ShopOffer fo)
        {
            float y = l.N >= 3 ? l.RowY + (charge ? l.RowH + 4 : 0) : l.SummaryY;
            Summary(t, l, ShopSummary(w, p, fo, ci.Index, l.BuildColumn, brief: l.N >= 3), dim, y, beside: !charge);
        }
        else if (cur is Item ct2 && ct2.Kind == Kind.Tile)
            Summary(t, l, [$"{TileName(w, p, ct2.Index)} · hold {(Ui.IsKeyboard(DeviceOf(p)) ? "L" : "X")} sells for {w.SellValue(p, ct2.Index)}"], dim, l.N >= 3 ? l.RowY : l.SummaryY);
    }

    private List<string> ShopSummary(World w, int p, ShopOffer o, int index, bool rail = false, bool brief = false)
    {
        var lines = new List<string>();
        if (o.Kind == ShopOfferKind.Item)
        {
            ItemDef it = w.Content.Item(o.Id);
            // 3P/4P has one line here: the short text, whole, beats the full one cut off (Details has it all).
            lines.Add($"{it.Display}: {(brief && it.Short is { Length: > 0 } few ? few : it.Description)}");
            List<string> ch = TopChanges(w.PreviewStats(p, it.Modifiers), 1);
            if (ch.Count > 0 && !rail) lines.Add(ch[0]); // 1P: the rail's CHANGES has it (review U16)
            if (Ui.PairLine(w.ShopPairings(p, index)) is { Length: > 0 } ip) lines.Add(ip);
            return lines;
        }
        WeaponDef wd = w.Content.Weapon(o.Id);
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        lines.Add($"{wd.Display} T{o.Tier} · {Ui.Reach(w.Content, wd.Tags)} · {Ui.ModeWord(wd.Tags).ToLowerInvariant()} {Delivery(wd)} · ≈ {pv.Dps:0} DPS (est.)");
        if (w.BuyCombinesInto(p, index) is int twin && twin >= 0) lines.Add($"→ combines into your {wd.Display} T{o.Tier} → T{o.Tier + 1} (free)");
        else if (pv.CannotHold is string ch) lines.Add(ch);
        else if (w.WeaponCount(p) >= w.WeaponSlotCount(p)) lines.Add("Weapons full · sell first (hold X on a weapon)");
        else if (pv.TwinIndex >= 0) lines.Add($"twin: you hold {wd.Display} T{o.Tier} → combine to T{o.Tier + 1} in BUILD");
        else if (pv.Partners.FirstOrDefault(x => x.OwnedIndex >= 0) is { Recipe: not null } fp)
            lines.Add($"⛓ + your {w.Content.Weapon(fp.PartnerId).Display} → {w.Content.Weapon(fp.Recipe.Result).Display}");
        else if (pv.BestSameMode.Length > 0) lines.Add($"vs your {pv.BestSameMode} ≈ {pv.BestSameModeDps:0} DPS");
        // ui-ux §21.4: the marks in words (fusion and twin already have their own line above).
        if (Ui.PairLine(w.ShopPairings(p, index).Where(x => x.Kind is not (PairingKind.Fuse or PairingKind.Twin or PairingKind.Feed))) is { Length: > 0 } pl) lines.Add(pl);
        return lines;
    }

    private void ShopCard(Xf t, World w, int p, Lay l, ShopOffer o, int index, Rect2 r, bool focus, bool dim)
    {
        CanvasItem c = t.C;
        bool afford = w.Currency(p) >= o.Price;
        bool small = l.N >= 3;
        string rib;
        bool ribStrong = true;
        string? elem = null;
        bool disabled = false;
        IReadOnlyList<Pairing> marks = w.ShopPairings(p, index); // ui-ux §21.4
        float contentBottom = r.Position.Y + 36;
        bool stateRib = false;
        if (o.Kind == ShopOfferKind.Item)
        {
            ItemDef it = w.Content.Item(o.Id);
            CardFrame(c, r, G.Item, "ITEM", null, focus, dim, p, Ui.CardItem, !afford);
            rib = !afford ? Need(r, o.Price - w.Currency(p)) : it.Unique ? "unique" : "permanent";
            ribStrong = !afford;
            disabled = !afford;
            contentBottom = Name(c, r, it.Display, it.Display, l, null);
            // What it does, on the card: the full text where it fits, else the short one; selecting it shows the full text below.
            float room = (marks.Count > 0 ? MarkRowY(r, l) : r.End.Y - Ui.Pitch(small ? 54 : 64)) - contentBottom - 4, wide = r.Size.X - 20;
            foreach (string text in new[] { it.Description, it.Short ?? "" })
            {
                if (text.Length == 0 || room < Ui.MinPx) continue;
                Ui.Block does = Ui.Layout(text, 22, wide, room);
                if (!does.Fits) continue;
                Ui.Draw(c, new Vector2(r.Position.X + 10, contentBottom + 2), does, Ui.Txt2, wide);
                contentBottom += room;
                break;
            }
            stateRib = !afford;
        }
        else
        {
            WeaponDef wd = w.Content.Weapon(o.Id);
            elem = wd.Tags.FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal));
            bool full = w.WeaponCount(p) >= w.WeaponSlotCount(p);
            int twin = w.BuyCombinesInto(p, index);
            WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
            disabled = !afford || (full && twin < 0) || pv.CannotHold != null;
            CardFrame(c, r, Ui.ModeIcon(wd.Tags), Ui.ModeWord(wd.Tags), elem, focus, dim, p, Ui.Card, disabled, aimed: wd.Tags.Contains(EngineTags.ModeAimed));
            float ny = Name(c, r, wd.Display, wd.ShortDisplay, l, o.Tier);
            contentBottom = ny;
            float famRoom = marks.Count > 0 && !small ? MarkRowY(r, l) : r.End.Y - Ui.Pitch(64);
            if (!small && ny + Ui.Pitch(24) <= famRoom && ReachLine(c, w, wd, new Vector2(r.Position.X + 10, ny + 2), r.Size.X - 20)) // C3
                contentBottom = ny + Ui.Pitch(24);
            rib = full && twin < 0 ? "⊘ FULL"
                : !afford ? Need(r, o.Price - w.Currency(p))
                : twin >= 0 ? (small ? "→ T" + (o.Tier + 1) : $"→ combines to T{o.Tier + 1}")
                : w.ShopFusePartner(p, index) >= 0 ? (small ? "⛓ FUSE" : "⛓ FUSE IN") // Q-109: A previews, hold A buys + fuses
                : w.FeedTargetFor(p, w.Content.WeaponIndex(o.Id)) is int fe && fe >= 0 ? $"▲ FEEDS E{w.WeaponAt(p, fe).Tier}"
                : pv.TwinIndex >= 0 ? "twin ×2"
                : pv.Partners.Any(x => x.OwnedIndex >= 0) ? "⛓ FUSES"
                : ""; // §21.2: the old "★n" (n of your mutations/items apply) is now the ○–○ / boosted-by marks
            ribStrong = rib.Length > 0;
            stateRib = (full && twin < 0) || !afford;
        }
        // Price (struck when short), bottom right above the ribbon.
        string price = o.Price.ToString(CultureInfo.InvariantCulture);
        float pw = Ui.Width(price, l.PriceFs, Ui.Bold);
        float py = r.End.Y - Ui.Pitch(small ? 54 : 64);
        Vector2 pp = new(r.End.X - 10 - pw, py);
        Ui.Text(c, pp, price, l.PriceFs, afford ? Ui.Txt : Ui.Txt2, Ui.Bold);
        Ui.Draw(c, G.Coin, pp + new Vector2(-22, l.PriceFs * 0.25f), 18, afford ? Ui.Txt : Ui.Txt2);
        if (!afford) c.DrawLine(pp + new Vector2(-2, l.PriceFs * 0.6f), pp + new Vector2(pw + 2, l.PriceFs * 0.6f), Ui.Txt2, 2);
        if (o.Locked) Ui.Draw(c, G.Lock, new Vector2(r.End.X - (elem != null ? 50 : 28), r.Position.Y + 8), 18, Ui.Txt);
        if (small && !stateRib && marks.Count > 0) MarkRibbon(c, r, marks); // 3P/4P: the ribbon is the mark row (its action icon first)
        else if (small && marks.Count > 0)
        {
            // 3P/4P with a state to say (need N, full): the state stays (short form "⊘ 20", as on narrow cards), the strongest mark after it.
            if (!afford && rib.StartsWith("⊘ need ", StringComparison.Ordinal)) rib = "⊘ " + rib[7..];
            Ribbon(c, r, rib, 20, ribStrong);
            Pairing top = Ui.Ranked(marks).First();
            float tw = Ui.Width(rib, 20, ribStrong ? Ui.Bold : Ui.Body), mw = Ui.PairMarkWidth(top, 22);
            if (r.Position.X + 10 + tw + 8 + mw <= r.End.X - 10)
                Ui.PairMark(c, top, new Vector2(r.End.X - 10 - mw, r.End.Y - Ui.Pitch(20) - 14 + 3), 22);
        }
        else
        {
            if (!small && marks.Count > 0 && MarkRowY(r, l) >= contentBottom) Ui.PairMarks(c, marks, new Vector2(r.Position.X + 10, MarkRowY(r, l)), MarkSize(l), MaxMarks(l), r.Size.X - 20);
            if (rib.Length > 0) Ribbon(c, r, rib, small ? 20 : l.Fs, ribStrong);
        }
        if (dim || disabled) Ui.Box(c, r, Ui.Dim with { A = dim ? 0.55f : 0.35f }, null, 0, 8);
    }

    /// <summary>
    /// The reach + family line (C3; ui-ux §19.2(b), F5 2026-11-16): the first that fits on one line at the live text size,
    /// never cut with "…": "RANGED · Bio", "RANGED" + the family tag glyph, "RANGED" alone, or nothing. True if drawn.
    /// </summary>
    private static bool ReachLine(CanvasItem c, World w, WeaponDef wd, Vector2 pos, float room)
    {
        string reach = Ui.Reach(w.Content, wd.Tags), words = $"{reach} · {Ui.FamilyWord(w.Content, wd.Tags)}";
        if (Ui.Width(words, 20, Ui.Bold) <= room)
        {
            Ui.Text(c, pos, words, 20, Ui.Txt2, Ui.Bold, room);
            return true;
        }
        float rw = Ui.Width(reach, 20, Ui.Bold);
        if (rw > room) return false;
        Ui.Text(c, pos, reach, 20, Ui.Txt2, Ui.Bold, room);
        string? fam = wd.Tags.FirstOrDefault(x => x.StartsWith("family:", StringComparison.Ordinal));
        if (fam != null && rw + 6 + Ui.TagMarkWidth(fam, 22) <= room)
            Ui.TagMark(c, fam, pos + new Vector2(rw + 6, (Ui.LineH(20) - 22) / 2), 22, Ui.Txt2);
        return true;
    }

    /// <summary>ui-ux §21.4: marks are 26 px at 1P, 22 px at 2P–4P; 5 then "+n" at 1P, 3 at 2P–4P.</summary>
    private static float MarkSize(Lay l) => l.N <= 1 ? 26 : 22;

    private static int MaxMarks(Lay l) => l.N <= 1 ? 5 : 3;

    /// <summary>The mark row's top: directly above the tier / price row.</summary>
    private static float MarkRowY(Rect2 r, Lay l) => r.End.Y - Ui.Pitch(l.N >= 3 ? 54 : 64) - MarkSize(l) - 6;

    /// <summary>3P/4P: the ribbon line with the card's marks in place of words.</summary>
    private static void MarkRibbon(CanvasItem c, Rect2 r, IReadOnlyList<Pairing> marks)
    {
        float y = r.End.Y - Ui.Pitch(20) - 14;
        c.DrawLine(new Vector2(r.Position.X + 8, y), new Vector2(r.End.X - 8, y), Ui.LineSep, 1);
        Ui.PairMarks(c, marks, new Vector2(r.Position.X + 10, y + 3), 22, 3, r.Size.X - 20);
    }

    private static float Name(CanvasItem c, Rect2 r, string name, string shortName, Lay l, int? tier)
    {
        float y = r.Position.Y + 36, room = r.Size.X - 20;
        // Two lines above the tier / price row, stepping down to the 22 px floor (narrow cards, big text); then, on 3P/4P
        // cards, two lines at a tighter pitch from 3 px higher (the badge row's text ends above it); then the
        // semi-condensed face; then the short name (§20.7.4, F5; design-system §3.1, N1 Issue 20).
        float rowTop = r.End.Y - Ui.Pitch(l.N >= 3 ? 54 : 64);
        Ui.Block b = Ui.Layout(name, l.NameFs, room, rowTop - y, Ui.Bold, 2);
        if (!b.Fits && l.N >= 3)
        {
            Ui.Block tight = Ui.Layout(name, l.NameFs, room, rowTop - y + 3, Ui.Bold, 2, lineK: 1.08f);
            if (tight.Fits) { b = tight; y -= 3; }
        }
        if (!b.Fits && shortName != name) b = Ui.Layout(shortName, l.NameFs, room, rowTop - y, Ui.Bold, 2); // the weapon's short field (reflow step 3)
        y += Ui.Draw(c, new Vector2(r.Position.X + 10, y), b, Ui.Txt, room);
        if (tier is int t) Ui.Text(c, new Vector2(r.Position.X + 10, rowTop), $"T{t}", l.Fs, Ui.Txt2);
        return y;
    }

    private void CardFrame(CanvasItem c, Rect2 r, string icon, string word, string? element, bool focus, bool dim, int p, Color fill, bool disabled, bool aimed = false, int mutation = 0)
    {
        // mutation 1 = serum (pill corners, thin line), 2 = implant (square corners, thick line, a solid top band).
        int radius = mutation == 1 ? 16 : mutation == 2 || aimed ? 2 : 8;
        Ui.Box(c, r, fill, focus ? Ui.Focus : Ui.CardLine, focus ? 3 : mutation == 2 ? 2 : 1, radius);
        if (mutation == 2) c.DrawRect(new Rect2(r.Position + new Vector2(2, 2), new Vector2(r.Size.X - 4, 32)), Ui.Header);
        if (aimed)
        {
            // Notched corners for aimed cards (shape, not colour: §2 mode badge).
            float k = 10;
            foreach (Vector2 corner in new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) })
            {
                Vector2 dx = new(corner.X < r.GetCenter().X ? k : -k, 0), dy = new(0, corner.Y < r.GetCenter().Y ? k : -k);
                c.DrawColoredPolygon([corner, corner + dx, corner + dy], Ui.Notch);
                c.DrawLine(corner + dx, corner + dy, focus ? Ui.Focus : Ui.CardLine, focus ? 3 : 1);
            }
        }
        Ui.Draw(c, icon, r.Position + new Vector2(9, 8), 22, Ui.Txt);
        float wordRoom = r.Size.X - 36 - (element != null ? 34 : 8);
        bool wordFits = word.Length > 0 && Ui.Width(word, 20, Ui.Bold) <= wordRoom;
        if (wordFits) Ui.Text(c, r.Position + new Vector2(36, 7), word, 20, Ui.Txt2, Ui.Bold); // narrow cards: the badge alone
        if (element != null)
        {
            Ui.Element(c, element, new Vector2(r.End.X - 30, r.Position.Y + 7), 22);
            // N1 Issue 24 (§16.2 F1): glyph + verb ("Burn") when the top row has room after the mode word.
            string verb = Ui.ElementVerb(element);
            float vw = verb.Length > 0 ? Ui.Width(verb, 20) : 0f;
            float used = wordFits ? Ui.Width(word, 20, Ui.Bold) + 8 : 0f;
            if (vw > 0f && used + vw <= wordRoom) Ui.Text(c, new Vector2(r.End.X - 36 - vw, r.Position.Y + 7), verb, 20, Ui.Txt2);
        }
        if (focus) Ui.Draw(c, Ui.Shape(p), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(p));
    }

    /// <summary>"⊘ need 11", or "⊘ 11" on a narrow card (the 5-card Special shop) so the amount never clips.</summary>
    private static string Need(Rect2 card, int amount) => card.Size.X < 130 ? $"⊘ {amount}" : $"⊘ need {amount}";

    private static void Ribbon(CanvasItem c, Rect2 r, string text, int fs, bool strong)
    {
        float y = r.End.Y - Ui.Pitch(fs) - 14; // no divider: it ran through the price above (BUG-0013)
        Ui.Text(c, new Vector2(r.Position.X + 10, y + 5), text, fs, strong ? Ui.Txt : Ui.Txt2, strong ? Ui.Bold : null, r.Size.X - 20);
    }

    private void RerollButton(Xf t, Lay l, Rect2 local, int cost, string? why, bool focus, bool dim, int p)
    {
        CanvasItem c = t.C;
        Rect2 r = t.R(local);
        Ui.Box(c, r, Ui.ButtonBg, focus ? Ui.Focus : Ui.LineIdle, focus ? 3 : 1, 6);
        float x = r.Position.X + 10;
        Ui.Draw(c, G.Reroll, new Vector2(x, r.Position.Y + (r.Size.Y - 22) / 2), 22, Ui.Txt);
        x += 28;
        if (l.N >= 3)
        {
            Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, cost.ToString(CultureInfo.InvariantCulture), 22, why == null ? Ui.Txt : Ui.Txt2, Ui.Bold);
        }
        else
        {
            x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, $"Reroll {cost}", l.Fs, why == null ? Ui.Txt : Ui.Txt2, Ui.Bold) + 10;
            if (why != null) Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "· " + why, 20, Ui.Txt2, null, r.End.X - x - 6);
        }
        if (focus) Ui.Draw(c, Ui.Shape(p), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(p));
        if (dim) Ui.Box(c, r, Ui.Dim with { A = 0.55f }, null, 0, 6);
    }

    /// <summary>Owned tiles a focused offer combines with, fuses with or duplicates (outlined: §5.7 compare).</summary>
    private HashSet<int> OutlineFor(World w, int p, Item? cur)
    {
        var set = new HashSet<int>();
        if (cur is not Item c || c.Kind != Kind.ShopCard || w.ShopOffers(p)[c.Index] is not ShopOffer { Kind: ShopOfferKind.Weapon } o) return set;
        WeaponPreview pv = w.PreviewWeapon(p, o.Id, o.Tier);
        if (pv.TwinIndex >= 0) set.Add(pv.TwinIndex);
        foreach (FusionPartner fp in pv.Partners) if (fp.OwnedIndex >= 0) set.Add(fp.OwnedIndex);
        return set;
    }

    private void WeaponTile(Xf t, World w, int p, Rect2 local, int index, bool focus, bool dim, HashSet<int> outlined, Lay l, bool emptyOk = false)
    {
        CanvasItem c = t.C;
        Rect2 r = t.R(local);
        if (index >= w.WeaponCount(p))
        {
            DashedBox(c, r);
            Ui.TextMid(c, r.Position, r.Size.Y, "— empty", 20, Ui.Off, null, r.Size.X, HorizontalAlignment.Center);
            return;
        }
        WeaponSlot ws = w.WeaponAt(p, index);
        WeaponDef wd = w.Content.WeaponList[ws.Weapon];
        string[] tags = w.EffectiveTags(p, ws.Weapon);
        bool evolved = IsEvolved(w, ws.Weapon);
        Ui.Box(c, r, Ui.Tile, focus ? Ui.Focus : outlined.Contains(index) ? Ui.PlayerColor(p) : Ui.CardLine, focus ? 3 : outlined.Contains(index) ? 2 : 1, 6);
        if (evolved) Ui.Frame(c, new Rect2(r.Position + new Vector2(4, 4), r.Size - new Vector2(8, 8)), Ui.Txt2, 1, 4);
        Ui.Draw(c, Ui.ModeIcon(tags), r.Position + new Vector2(8, 7), 20, Ui.Txt);
        string? elem = tags.FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal));
        bool filled = elem != null && !wd.Tags.Contains(elem);
        // Row 1: mode + name; row 2: tier, then the element. A name too long for row 1 wraps into row 2 beside the
        // tier, which moves right (F5: tiles cut "Tesla Coil" to "Tesla…").
        string tier = evolved ? (ws.Tier >= w.EvolvedMaxLevel ? $"E{ws.Tier} · max" : $"E{ws.Tier} · {ws.EvolvedPoints}/{w.NextLevelPoints(ws.Tier + 1)}") : $"T{ws.Tier}";
        float row2 = r.Size.Y > 60 ? 36 : 32, nameW = r.Size.X - 40, tierW = Ui.Width(tier, 20) + (elem != null ? 26 : 0);
        string name = wd.ShortDisplay;
        Ui.Block one = Ui.Layout(name, 22, nameW, Ui.LineH(22), Ui.Bold, 1);
        if (one.Fits)
        {
            Ui.Draw(c, r.Position + new Vector2(32, 5), one, Ui.Txt, nameW);
            float tw = Ui.Text(c, r.Position + new Vector2(10, row2), tier, 20, Ui.Txt2);
            if (elem != null) Ui.Element(c, elem, new Vector2(r.Position.X + 16 + tw, r.Position.Y + row2 + 1), 20, filled);
            float rowEnd = r.Position.X + 16 + tw + (elem != null ? 20 : 0); // a long tier (22 px floor) can reach the family mark: then it yields
            if (l.N <= 2 && r.Size.Y > 60 && tags.FirstOrDefault(x => x.StartsWith("family:", StringComparison.Ordinal)) is string fam // ui-ux §21.5
                && rowEnd + 6 <= r.End.X - Ui.TagMarkWidth(fam, 22) - 8)
                Ui.TagMark(c, fam, new Vector2(r.End.X - Ui.TagMarkWidth(fam, 22) - 8, r.End.Y - 30), 22, Ui.Txt2);
        }
        else
        {
            float restW = r.Size.X - 32 - 10 - tierW - 6;
            Ui.Block two = Ui.Layout(name, 22, nameW, 2 * Ui.LineH(20), Ui.Bold, 2, restW);
            if (two.Fits && restW > 0) // restW <= 0 (a long Evolved tier) would make Layout ignore the tier row
            {
                Ui.Draw(c, r.Position + new Vector2(32, 5), two with { Pitch = row2 - 3 }, Ui.Txt, nameW, restW: restW); // line 2 on the tier row
                float tx = r.End.X - 10 - tierW;
                float tw = Ui.Text(c, new Vector2(tx, r.Position.Y + row2), tier, 20, Ui.Txt2);
                if (elem != null) Ui.Element(c, elem, new Vector2(tx + tw + 6, r.Position.Y + row2 + 1), 20, filled);
            }
            else WrappedTile(c, r, name, tier, evolved ? $"E{ws.Tier}" : tier, elem, filled, row2);
        }
        if (focus)
        {
            Ui.Draw(c, Ui.Shape(p), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(p));
            float hold = _p[p].E.HeldFor(Btn.X) / MenuEdges.HoldSeconds;
            if (hold > 0f) c.DrawRect(new Rect2(r.Position.X + 4, r.End.Y - 6, (r.Size.X - 8) * MathF.Min(1f, hold), 4), Ui.White);
        }
        if (dim) Ui.Box(c, r, Ui.Dim with { A = 0.55f }, null, 0, 6);
    }

    /// <summary>
    /// A narrow tile (2P–4P) whose name won't wrap beside the tier (2P "Cryo Gre…", 2026-11-17). Tried in order, the
    /// first where both name lines fit whole: the element on row 1's right end (the name's second line then starts under
    /// the mode icon), or kept after the tier; with the full tier, then an Evolved tier without its points ("E2": the
    /// points stay in Details and the loadout). Nothing fits: the last try is drawn and the self-test's trim check fails.
    /// </summary>
    private static void WrappedTile(CanvasItem c, Rect2 r, string name, string tier, string shortTier, string? elem, bool filled, float row2)
    {
        string[] tiers = tier == shortTier ? [tier] : [tier, shortTier];
        bool[] tops = elem != null ? [true, false] : [false];
        foreach (string t in tiers)
            foreach (bool top in tops)
            {
                float tierW = Ui.Width(t, 20) + (elem != null && !top ? 26 : 0);
                float w1 = r.Size.X - 42 - (top ? 26 : 0), w2 = r.Size.X - 20 - tierW - 6;
                Ui.Block? split = SplitName(name, w1, w2);
                if (split == null && !(t == tiers[^1] && top == tops[^1])) continue;
                Ui.Block two = split ?? Ui.Layout(name, 22, w1, 2 * Ui.LineH(20), Ui.Bold, 2, w2);
                Ui.Draw(c, r.Position + new Vector2(32, 5), two with { Lines = two.Lines.Take(1).ToList() }, Ui.Txt, w1);
                if (two.Lines.Count > 1) Ui.Draw(c, r.Position + new Vector2(10, row2 - 1), two with { Lines = two.Lines.Skip(1).ToList() }, Ui.Txt, w2);
                float tx = r.End.X - 10 - tierW;
                float tw = Ui.Text(c, new Vector2(tx, r.Position.Y + row2), t, 20, Ui.Txt2);
                if (elem != null) Ui.Element(c, elem, top ? new Vector2(r.End.X - 28, r.Position.Y + 6) : new Vector2(tx + tw + 6, r.Position.Y + row2 + 1), 20, filled);
                return;
            }
    }

    /// <summary>Split a name at a word break into two whole lines, <paramref name="w1"/> and <paramref name="w2"/> wide,
    /// at the scaled size or smaller (down to Ui.MinPx); null when no split fits.</summary>
    private static Ui.Block? SplitName(string name, float w1, float w2)
    {
        string[] words = name.Split(' ');
        if (words.Length < 2 || w1 <= 0 || w2 <= 0) return null;
        foreach (Font f in new[] { Ui.Bold, Ui.NarrowOf(Ui.Bold)! }) // the semi-condensed face last (reflow step 2b)
            for (int px = Ui.Scaled(22); px >= Ui.FloorPx(22); px--)
            {
                float W(string x) => f.GetStringSize(x, HorizontalAlignment.Left, -1, px).X;
                for (int k = words.Length - 1; k >= 1; k--)
                {
                    string l1 = string.Join(' ', words[..k]), l2 = string.Join(' ', words[k..]);
                    if (W(l1) <= w1 && W(l2) <= w2) return new Ui.Block([l1, l2], px, Ui.PitchPx(px), true, f);
                }
            }
        return null;
    }

    private static void DashedBox(CanvasItem c, Rect2 r)
    {
        Color col = Ui.White with { A = 0.3f };
        c.DrawDashedLine(r.Position, new Vector2(r.End.X, r.Position.Y), col, 1, 5);
        c.DrawDashedLine(new Vector2(r.End.X, r.Position.Y), r.End, col, 1, 5);
        c.DrawDashedLine(r.End, new Vector2(r.Position.X, r.End.Y), col, 1, 5);
        c.DrawDashedLine(new Vector2(r.Position.X, r.End.Y), r.Position, col, 1, 5);
    }

    private string TileName(World w, int p, int i)
    {
        WeaponSlot ws = w.WeaponAt(p, i);
        return $"{w.Content.WeaponList[ws.Weapon].Display} {(IsEvolved(w, ws.Weapon) ? "Evolved" : "T" + ws.Tier)}";
    }

    private void DrawLoadout(Xf t, World w, int p, Lay l, List<Item> items, Item? cur, bool dim, Panel s)
    {
        CanvasItem c = t.C;
        int slots = w.SlotsShown(p);
        BuildTab bt = BuildLayout(w, p, l);
        var outlined = new HashSet<int>();
        List<CraftEntry> crafts = Crafts(w, p);
        if (cur is Item ce && ce.Kind == Kind.Craft && ce.Index < crafts.Count)
        {
            outlined.Add(crafts[ce.Index].A);
            if (crafts[ce.Index].B >= 0) outlined.Add(crafts[ce.Index].B);
        }
        for (int i = 0; i < slots; i++)
            WeaponTile(t, w, p, new Rect2(l.Pad + i * (l.TileW + 8), bt.TileY, l.TileW, bt.TileH), i,
                cur is Item f && f.Kind == Kind.Tile && f.Index == i, dim, outlined, l);
        CraftBracket(t, w, p, l, bt, crafts, cur);
        if (crafts.Count == 0)
        {
            Ui.Text(c, t.P(l.Pad, bt.ListY + 2), "No combines or fusions yet", 22, Ui.Txt2, null, l.BodyW);
            Ui.Text(c, t.P(l.Pad, bt.ListY + 2 + Ui.Pitch(22)), "Buy a twin to combine; recipe hints show here.", 22, Ui.Off, null, l.BodyW);
        }
        foreach (CraftRow hr in bt.Rows)
            if (hr.Header != null)
                Ui.TextMid(c, t.P(hr.Rect.Position.X + 4, hr.Rect.Position.Y), hr.Rect.Size.Y, hr.Header, 20,
                    hr.Header == "READY NOW" ? Ui.ChainBlue : Ui.Txt2, Ui.Bold);
        foreach (Item it in items.Where(x => x.Kind == Kind.Craft))
        {
            CraftEntry ce2 = crafts[it.Index];
            Rect2 r = t.R(it.Rect);
            bool focus = cur is Item f && f.Kind == Kind.Craft && f.Index == it.Index;
            bool possible = ce2.Kind is CraftKind.Combine or CraftKind.Fuse or CraftKind.Feed;
            Ui.Box(c, r, ce2.Kind == CraftKind.Hint ? Colors.Transparent : Ui.Card, focus ? Ui.Focus : possible ? Ui.ChainBlue with { A = 0.6f } : Ui.CardLine, focus ? 3 : 1, 5);
            float x = r.Position.X + 10;
            Ui.Draw(c, ce2.Kind == CraftKind.Hint ? G.Chain : possible ? (ce2.Kind == CraftKind.Combine ? G.Stat : G.Chain) : G.Ban, new Vector2(x, r.Position.Y + (r.Size.Y - 18) / 2), 18, possible ? Ui.ChainBlue : Ui.Txt2);
            string[] forms = [ce2.Text, .. ce2.Short ?? []];
            if (ce2.Kind == CraftKind.Blocked) forms = [.. forms.Select(s => $"{s} · {ce2.Blocked}"), .. forms];
            float tail = 0;
            if (bt.MoreInline && it.Rect == bt.Rows[^1].Rect)
            {
                // 3–4P with no line left for "+n more": the count sits at the end of the last row.
                string more = $"+{bt.Hidden} · {(Ui.IsKeyboard(DeviceOf(p)) ? "Tab" : "Y")}";
                tail = Ui.Width(more, 20) + 16;
                Ui.TextMid(c, new Vector2(r.End.X - tail + 4, r.Position.Y), r.Size.Y, more, 20, Ui.Off);
            }
            Ui.TextMid(c, new Vector2(x + 26, r.Position.Y), r.Size.Y, Ui.First(r.Size.X - 46 - tail, 22, possible ? Ui.Bold : Ui.Body, forms), 22, possible ? Ui.Txt : Ui.Txt2, possible ? Ui.Bold : null, r.Size.X - 46 - tail);
            if (focus) Ui.Draw(c, Ui.Shape(p), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(p));
            if (dim) Ui.Box(c, r, Ui.Dim with { A = 0.55f }, null, 0, 5);
        }
        if (bt.Hidden > 0 && !bt.MoreInline)
        {
            float hy = bt.Rows.Count > 0 ? bt.Rows[^1].Rect.End.Y + 4 : bt.ListY;
            Ui.Text(c, t.P(l.Pad, hy), $"+{bt.Hidden} more in {(Ui.IsKeyboard(DeviceOf(p)) ? "Tab" : "Y")} details", 20, Ui.Off, null, l.BodyW);
        }
        if (l.N <= 2 && items.FirstOrDefault(x => x.Kind == Kind.Breakdown) is { Kind: Kind.Breakdown } bi) // 3–4P: QuadStrip draws it
        {
            Rect2 r = t.R(bi.Rect);
            bool focus = cur is Item f && f.Kind == Kind.Breakdown;
            Ui.Box(c, r, Ui.Card, focus ? Ui.Focus : Ui.CardLine, focus ? 3 : 1, 6);
            float x = r.Position.X + 14;
            x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "▸ Breakdown", 22, Ui.Txt, Ui.Bold) + 14;
            string key = Ui.IsKeyboard(DeviceOf(p)) ? "Enter · Tab" : "A · View";
            float kw = Ui.Width(key, 20) + 14;
            string what = Ui.First(r.End.X - kw - x - 8, 20, Ui.Body, "body and implants · strains · every stat and where it comes from", "implants · strains · stat sources", "implants · strains · stats", "");
            Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, what, 20, Ui.Txt2, null, r.End.X - kw - x - 8);
            Ui.TextMid(c, new Vector2(r.End.X - kw, r.Position.Y), r.Size.Y, key, 20, Ui.Txt2, null, kw - 10);
            if (focus) Ui.Draw(c, Ui.Shape(p), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(p));
            if (dim) Ui.Box(c, r, Ui.Dim with { A = 0.55f }, null, 0, 6);
        }
        if (cur is Item ct && ct.Kind == Kind.Tile && ct.Index < w.WeaponCount(p) && l.N <= 2)
            Summary(t, l, [$"{TileName(w, p, ct.Index)} · {ElementSource(w, p, w.WeaponAt(p, ct.Index).Weapon)}", // review 2026-12-13 U7
                $"sell for {w.SellValue(p, ct.Index)} (hold {(Ui.IsKeyboard(DeviceOf(p)) ? "L" : "X")})"], dim, l.N == 1 ? 540 : 470);
    }

    /// <summary>
    /// The craft bracket (round 3): a line joining the two weapon tiles of a craft that's possible now, above the tiles,
    /// with "⛓ FUSE READY · Coilgun" / "COMBINE READY → T3" / "FEED READY → E2". The focused craft's pair wins, else
    /// the first possible one.
    /// </summary>
    private void CraftBracket(Xf t, World w, int p, Lay l, BuildTab bt, List<CraftEntry> crafts, Item? cur)
    {
        CraftEntry? pick = null;
        if (cur is Item ci && ci.Kind == Kind.Craft && ci.Index < crafts.Count && crafts[ci.Index].Kind is CraftKind.Combine or CraftKind.Fuse or CraftKind.Feed)
            pick = crafts[ci.Index];
        pick ??= crafts.Where(x => x.Kind is CraftKind.Combine or CraftKind.Fuse or CraftKind.Feed).Cast<CraftEntry?>().FirstOrDefault();
        if (pick is not CraftEntry ce || ce.B < 0) return;
        float Mid(int i) => l.Pad + i * (l.TileW + 8) + l.TileW / 2;
        float xa = Mid(Math.Min(ce.A, ce.B)), xb = Mid(Math.Max(ce.A, ce.B));
        float top = l.BodyY + (l.N >= 3 ? 7 : 10), bottom = bt.TileY - 1;
        Color col = Ui.ChainBlue;
        t.C.DrawPolyline([t.P(xa, bottom), t.P(xa, top), t.P(xb, top), t.P(xb, bottom)], col, 2.5f);
        ContentSet c = w.Content;
        string label = ce.Kind switch
        {
            CraftKind.Fuse when w.PreviewFuse(p, ce.A, ce.B) is FusePreview fp => $"⛓ FUSE READY · {c.Weapon(fp.ResultId).Display}",
            CraftKind.Combine => $"COMBINE READY → T{w.PreviewCombine(p, ce.A).ToTier}",
            CraftKind.Feed => "FEED READY",
            _ => "⛓ READY",
        };
        int fs = l.N >= 3 ? 18 : 20;
        float lw = MathF.Min(Ui.Width(label, fs, Ui.Bold) + 16, xb - xa + l.TileW - 16); // may run over the tiles' halves, never past them
        float lx = (xa + xb - lw) / 2;
        var lr = t.R(lx, top - Ui.Pitch(fs) / 2 - 2, lw, Ui.Pitch(fs) + 4);
        t.C.DrawRect(lr, Ui.Panel);
        Ui.TextMid(t.C, lr.Position, lr.Size.Y, Ui.First(lw - 8, fs, Ui.Bold, label, label.Split(" · ")[0], "⛓"), fs, col, Ui.Bold, lw, HorizontalAlignment.Center);
    }

    private void DrawReady(Xf t, World w, int p, Lay l, List<Item> items, Item? cur)
    {
        CanvasItem c = t.C;
        Item it = items[0];
        Rect2 r = t.R(it.Rect);
        bool ready = w.IsReady(p);
        Ui.Box(c, r, ready ? Ui.PlayerColor(p) with { A = 0.25f } : Ui.ButtonBg, Ui.White, 3, 8);
        RunView run = w.Run!.Value;
        string label = ready ? "READY" : $"READY FOR WAVE {w.NextSlot + 1}";
        if (!ready && w.IsPrepBreak && (w.CurrentOffer(p) != null || w.PendingPicks(p).Count > 0))
            label = $"Ready · {Math.Max(1, w.PendingPicks(p).Count)} starting pick(s) carry over";
        if (!ready && w.VoteSlot >= 0 && w.VoteOf(p) < 0)
            label = w.Setup.PlayerCount == 1 ? $"Ready · no vote · plays {DefaultName(w)}" : "Ready · no vote yet";
        float x = r.Position.X + 20;
        if (ready) { Ui.Draw(c, G.Check, new Vector2(x, r.Position.Y + (r.Size.Y - 30) / 2), 30, Ui.Txt); x += 42; }
        x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, label, l.N >= 3 ? 26 : 32, Ui.Txt, Ui.Bold) + 18;
        if (ready) Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, $"· {(Ui.IsKeyboard(DeviceOf(p)) ? "Bksp" : "B")} not ready", 22, Ui.Txt2);
        Ui.Draw(c, Ui.Shape(p), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(p));
        int locked = 0;
        foreach (ShopOffer? o in w.ShopOffers(p)) if (o is ShopOffer { Locked: true }) locked++;
        int picks = w.PendingPicks(p).Count + (w.CurrentOffer(p) != null ? 0 : 0);
        var parts = new List<string> { $"{w.Currency(p)} unspent" };
        if (w.CurrentOffer(p) != null || picks > 0) parts.Add($"{Math.Max(1, picks)} pick waiting (carries over)");
        if (locked > 0) parts.Add($"{locked} card{(locked == 1 ? "" : "s")} locked");
        string vote = VoteRow(w, p, Ui.IsKeyboard(DeviceOf(p)));
        Summary(t, l, [string.Join(" · ", parts), vote.Length > 0 ? vote : ready ? "You can keep shopping; you stay ready." : ""], false, it.Rect.End.Y + 14, beside: false);
    }

    /// <summary>
    /// The lines under the cards (§5.3): wrapped, never cut mid-sentence while there is room. 1–2P: up to 3 lines;
    /// 3–4P: one line beside the reroll button plus one full-width line. The first line is bold; a final overflow ends in "…".
    /// </summary>
    private void Summary(Xf t, Lay l, List<string> lines, bool dim, float y, bool beside = true)
    {
        CanvasItem c = t.C;
        bool small = l.N >= 3;
        float x0 = l.Pad + (small && beside ? l.RerollW + 10 : 0);
        float full = l.N == 1 ? l.BodyW : l.Panel.Size.X - 2 * l.Pad;
        int maxRows = small ? 2 : 3;
        var rows = new List<(string Text, bool Bold, float X, float W)>();
        float RowW(int k) => small && k > 0 ? full : full - (x0 - l.Pad);
        int RowsFor(string s, int size, Font f, int from) => SummaryRows(s, size, f, RowW(from), RowW(from + 1));
        for (int li = 0; li < lines.Count && rows.Count < maxRows; li++)
        {
            if (string.IsNullOrEmpty(lines[li])) continue;
            bool bold = li == 0;
            int size = bold ? l.Fs : 22;
            string[] forms = lines[li].Split(Forms);
            string rest = forms.FirstOrDefault(f => RowsFor(f, size, bold ? Ui.Bold : Ui.Body, rows.Count) <= maxRows - rows.Count) ?? forms[^1];
            while (rest.Length > 0 && rows.Count < maxRows)
            {
                float rx = small && rows.Count > 0 ? l.Pad : x0;
                float rw = small && rows.Count > 0 ? full : full - (x0 - l.Pad);
                if (rows.Count == maxRows - 1)
                {
                    rows.Add((Ui.PairLineFit(rest, size, rw, bold ? Ui.Bold : Ui.Body), bold, rx, rw)); // last row: what's left (a pair list ends "+N")
                    break;
                }
                string first = FirstLine(rest, size, rw, bold ? Ui.Bold : Ui.Body);
                rows.Add((first, bold, rx, rw));
                rest = rest[first.Length..].TrimStart();
            }
        }
        for (int i = 0; i < rows.Count; i++)
        {
            float yy = y + i * l.SummaryLine + (small ? (l.RowH - l.SummaryLine) / 2 : 0);
            if (yy + l.SummaryLine > l.HintY - 2 - l.Strip) break;
            (string text, bool bold, float rx, float rw) = rows[i];
            Ui.Text(c, t.P(rx, yy), text, bold ? l.Fs : 22, dim ? Ui.Txt2 : bold ? Ui.Txt : Ui.Txt2, bold ? Ui.Bold : null, rw);
        }
    }

    /// <summary>Separates a summary line's shorter forms, longest first (G5: the set line).</summary>
    private const char Forms = '\u001F';

    /// <summary>Rows <paramref name="s"/> takes in <see cref="Summary"/> from row <paramref name="from"/> (int.MaxValue when a word alone overflows).</summary>
    private int SummaryRows(string s, int size, Font f, float firstW, float restW)
    {
        int n = 0;
        while (s.Length > 0)
        {
            string first = FirstLine(s, size, n == 0 ? firstW : restW, f);
            if (!Ui.Fits(first, size, n == 0 ? firstW : restW, f)) return int.MaxValue;
            s = s[first.Length..].TrimStart();
            n++;
        }
        return n;
    }

    /// <summary>The longest run of whole words from the start of <paramref name="s"/> that fits <paramref name="width"/>.</summary>
    private static string FirstLine(string s, int size, float width, Font f)
    {
        string line = "";
        foreach (string word in s.Split(' '))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Ui.Width(next, size, f) > width) break;
            line = next;
        }
        return line;
    }

    private static List<string> TopChanges(IReadOnlyList<StatChange> changes, int max)
    {
        // Losses first, then by relative size; ▲/▼ + signed delta (never colour alone).
        return changes.Where(c => c.Changed)
            .OrderBy(c => c.After < c.Before ? 0 : 1)
            .ThenByDescending(c => MathF.Abs(c.After - c.Before) / MathF.Max(0.01f, MathF.Abs(c.Before) + 1f))
            .Take(max).Select(Delta).ToList();
    }

    private static string Delta(StatChange c)
    {
        bool up = c.After > c.Before;
        float d = c.After - c.Before;
        string ds = c.Stat.Format == StatFormat.Percent ? (d * 100f).ToString("+0.#;-0.#", CultureInfo.InvariantCulture) + "%" : d.ToString("+0.##;-0.##", CultureInfo.InvariantCulture);
        return $"{(up ? "▲" : "▼")} {c.Stat.Display} {BreakSections.Format(c.Stat, c.Before)} → {BreakSections.Format(c.Stat, c.After)} ({ds})";
    }

    // ---------------------------------------------------------------- build column / strip

    private static HashSet<string> Occupied(World w, int p)
    {
        var occ = new HashSet<string>(StringComparer.Ordinal);
        foreach (string s in Ui.BodySlots) if (w.ImplantIn(p, s) != null) occ.Add(s);
        return occ;
    }

    private static IReadOnlyList<StatChange>? FocusedChanges(World w, int p, Panel s, Item? cur)
    {
        if (cur is not Item it) return null;
        if (it.Kind == Kind.PickCard && w.CurrentOffer(p) != null)
        {
            var (a, r) = w.OfferModifiers(p, it.Index);
            return w.PreviewStats(p, a, r);
        }
        if (it.Kind == Kind.ShopCard && w.ShopOffers(p)[it.Index] is ShopOffer { Kind: ShopOfferKind.Item } o)
            return w.PreviewStats(p, w.Content.Item(o.Id).Modifiers);
        return null;
    }

    private readonly record struct StrainRow(StrainDef Strain, int Count, int Sets, SetBonusDef? Next);

    /// <summary>A set's state in words (G5), <paramref name="now"/> before a pick and <paramref name="next"/> after it (equal outside a pick).</summary>
    private static string SetState(int count, int now, int next) =>
        now >= count && next >= count ? "active"
        : next >= count ? "turns on with this pick"
        : now >= count ? "turns off with this pick"
        : now == next ? $"{count - now} more"
        : $"{count - next} more after this";

    /// <summary>
    /// The pick summary's set line for a mutation card (G5): a set this pick turns on or off, else the next set and how
    /// many more it needs. Shorter forms follow after <see cref="Forms"/>; null for a mutation with no strain.
    /// </summary>
    private static string? SetLine(World w, int p, string mutationId)
    {
        MutationDef m = w.Content.Mutation(mutationId);
        if (w.Content.StrainForTag(m.Strain) is not StrainDef st) return null;
        string? old = w.ReplacedBy(p, mutationId);
        int now = w.StrainCount(p, m.Strain), next = now + 1 - (old != null && w.Content.Mutation(old).Strain == m.Strain ? 1 : 0);
        if (old != null && w.Content.Mutation(old).Strain is string os && os != m.Strain && w.Content.StrainForTag(os) is StrainDef ost
            && ost.Sets.OrderByDescending(x => x.Count).FirstOrDefault(x => w.StrainCount(p, os) >= x.Count && w.StrainCount(p, os) - 1 < x.Count) is SetBonusDef lost)
            return string.Join(Forms, $"⚠ {ost.Display} {lost.Count}-set turns off: {lost.Description.TrimEnd('.')}", $"⚠ {ost.Display} {lost.Count}-set turns off (Y: Details)", $"⚠ {ost.Display} set off");
        if (st.Sets.OrderBy(x => x.Count).FirstOrDefault(x => now < x.Count && next >= x.Count) is SetBonusDef on)
            return string.Join(Forms, $"★ {st.Display} {on.Count}-set turns on: {on.Description.TrimEnd('.')}", $"★ {st.Display} {on.Count}-set turns on (Y: Details)", $"★ {st.Display} set on");
        if (st.Sets.OrderBy(x => x.Count).FirstOrDefault(x => next < x.Count) is SetBonusDef nx)
            return string.Join(Forms, $"{st.Display} {now} → {next} · {nx.Count}-set at {nx.Count}, {nx.Count - next} more: {nx.Description.TrimEnd('.')}", $"{st.Display} {now} → {next} · {nx.Count}-set in {nx.Count - next} more", $"{st.Display} {now} → {next}");
        return $"{st.Display} {now} → {next} · every set active";
    }

    /// <summary>The player's strains (count, active sets, the next set), in registry order.</summary>
    private static List<StrainRow> StrainRows(World w, int p)
    {
        var rows = new List<StrainRow>();
        foreach (StrainDef s in w.Content.StrainList)
        {
            int n = w.StrainCount(p, s.Tag);
            if (n == 0) continue;
            int sets = w.ActiveSetBonuses(p).Count(k => k.StartsWith(s.Id + "#", StringComparison.Ordinal));
            rows.Add(new StrainRow(s, n, sets, s.Sets.OrderBy(x => x.Count).FirstOrDefault(x => x.Count > n)));
        }
        return rows;
    }

    private void BuildStrip(Xf t, World w, int p, Lay l)
    {
        for (int i = 0; i < w.SlotsShown(p); i++) WeaponTile(t, w, p, TileRect(l, i), i, false, false, [], l);
        BuildStripLines(t, w, p, l);
    }

    private void BuildStripLines(Xf t, World w, int p, Lay l)
    {
        CanvasItem c = t.C;
        float x = l.Pad, y = l.TileY + l.TileH + 8;
        // Every body slot, empty ones dimmed, so the four slots read as four (review U15).
        foreach (string slot in Ui.BodySlots)
        {
            x += Ui.BodySlot(c, t.P(x, y), 28, slot) + 4;
            if (w.ImplantIn(p, slot) is string id)
            {
                string name = w.Content.Mutation(id).Display;
                x += Ui.Text(c, t.P(x, y + 3), name.Length > 12 ? name.Split(' ')[0] : name, 22, Ui.Txt) + 14;
            }
            else x += Ui.Text(c, t.P(x, y + 3), "empty", 22, Ui.Off) + 14;
        }
        List<StrainRow> strains = StrainRows(w, p);
        if (strains.Count == 0) Ui.Text(c, t.P(l.Pad, y + 36), "No strains yet", 22, Ui.Off, null, l.Panel.Size.X - 2 * l.Pad);
        float sx = l.Pad;
        foreach (StrainRow sr in strains)
        {
            // Ring + pips toward its biggest set, as at 1P (review U14; was "3★★").
            int of = sr.Strain.Sets.Length > 0 ? sr.Strain.Sets.Max(z => z.Count) : sr.Count;
            float need = Ui.TagMarkWidth(sr.Strain.Tag, 22) + 6 + PipsWidth(22, of) + 18;
            if (sx + need > l.Panel.Size.X - l.Pad) break;
            sx += Ui.TagMark(c, sr.Strain.Tag, t.P(sx, y + 37), 22) + 6;
            sx += Ui.Pips(c, t.P(sx, y + 37), 22, Math.Min(sr.Count, of), of, Ui.Txt) + 18;
        }
    }

    // ---------------------------------------------------------------- hints

    private void Hints(Xf t, World w, int p, Lay l, Panel s, Item? cur, bool kb)
    {
        CanvasItem c = t.C;
        var items = new List<(string, string)>();
        bool small = l.N >= 3;
        switch (s.Modal)
        {
            case Modal.Replace: items.Add(("hold A", "Replace")); items.Add(("B", "Keep " + ReplaceOld(w, p, s))); break;
            case Modal.Craft: items.Add(("hold A", s.CraftFuse ? "Fuse" : "Combine")); items.Add(("B", "Back")); break;
            case Modal.Sheet: items.Add(("B", _sheetsOnly ? "Close" : "Back")); items.Add(("LB", "")); items.Add(("RB", "Page")); break;
            case Modal.Detail:
                if (s.Target.Kind == Kind.ShopCard) { items.Add(("A", "Buy")); items.Add(("X", "Lock")); }
                else if (s.Target.Kind == Kind.PickCard) items.Add(("A", "Pick"));
                else if (s.Target.Kind == Kind.Tile) items.Add(("hold X", $"Sell +{w.SellValue(p, s.Target.Index)}"));
                items.Add(("B", "Close"));
                if (s.Pages > 1) { items.Add(("LB", "")); items.Add(("RB", "Page")); }
                items.Add(("View", "Breakdown"));
                break;
            default:
                if (s.Chip) { items.Add(w.IsReady(p) ? ("B", "Not ready") : ("A", "Ready")); items.Add(("↓", "Back")); break; }
                if (cur is Item it)
                    switch (it.Kind)
                    {
                        case Kind.PickCard: items.Add(("A", "Pick")); items.Add(("Y", "Details")); break;
                        case Kind.PickReroll: case Kind.ShopReroll: items.Add(("A", "Reroll")); break;
                        case Kind.ShopCard: items.Add(("A", "Buy")); items.Add(("X", "Lock")); items.Add(("Y", "Details")); break;
                        case Kind.Tile: items.Add(("hold X", "Sell")); items.Add(("Y", "Details")); break;
                        case Kind.Craft: items.Add(("A", "Preview")); break;
                        case Kind.Breakdown: items.Add(("A", small ? "Breakdown" : "Open")); break;
                        case Kind.ChargeBuy: items.Add(w.PendingChargeBuy is ChargePurchase cp && cp.Initiator == p ? ("X", "Cancel") : ("A", "Buy")); break;
                        case Kind.TradeIn: items.Add(("A", "Take")); items.Add(("X", "No")); break;
                        case Kind.TradeOut: items.Add(("X", "Cancel")); break;
                        case Kind.TradeTo: case Kind.TradeAmount: case Kind.TradeMode: case Kind.TradePick: items.Add(("←→", "Change")); break;
                        case Kind.TradeSend: items.Add(("A", "Send")); break;
                        case Kind.Ready: items.Add(w.IsReady(p) ? ("B", "Not ready") : ("A", "Ready")); items.Add(("Y", "Build")); break;
                    }
                if (!small || cur is not { Kind: Kind.Breakdown }) items.Add(("View", "Breakdown")); // 3–4P too (review U2); Ui.Hints drops it first when short
                items.Add(("LB", ""));
                items.Add(("RB", small ? "Tabs" : "Section")); // Ui.Hints drops the label first when short
                break;
        }
        var r = t.R(l.Pad, l.HintY, l.Panel.Size.X - 2 * l.Pad, l.HintH);
        c.DrawLine(r.Position, new Vector2(r.End.X, r.Position.Y), Ui.Rule, 1);
        // LB + RB render as one pair: "LB RB Section".
        var merged = new List<(string, string)>();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Item1 == "LB" && i + 1 < items.Count && items[i + 1].Item1 == "RB")
            {
                merged.Add(("LB", ""));
                merged.Add(("RB", items[i + 1].Item2));
                i++;
            }
            else merged.Add(items[i]);
        }
        Ui.Hints(c, r.Position + new Vector2(0, 2), r.Size.Y - 2, merged.Select(m => (m.Item1, m.Item2)), kb, small ? 20 : 22, r.End.X);
    }

    private static string ReplaceOld(World w, int p, Panel s)
    {
        if (w.CurrentOffer(p) is not PickOffer o || s.Target.Index >= o.Cards.Count) return "";
        return w.ReplacedBy(p, o.Cards[s.Target.Index].Id) is string old ? w.Content.Mutation(old).Display : "";
    }

    // ---------------------------------------------------------------- modals

    private void DrawModal(Xf t, World w, int p, Lay l, Panel s, bool kb)
    {
        if (s.Modal == Modal.Sheet) { DrawBreakdown(t, w, p, l, s); return; } // BUILD › Breakdown (round 3)
        CanvasItem c = t.C;
        Rect2 slot = l.Modal;
        if (l.N <= 2)
        {
            // §19.4 (user: "weapon detail popup a little too big"): narrower, and only as tall as its text (240–456 px).
            float mw = l.N == 1 ? 600 : 548;
            slot = new Rect2(slot.Position.X + (l.N == 1 ? (slot.Size.X - mw) / 2 : 16), slot.Position.Y + (l.N == 1 ? 36 : 0), mw, MathF.Min(slot.Size.Y, 456));
        }
        Rect2 r = t.R(slot);
        (string title, string icon, string? price, string? element, List<Line> lines, bool hold) = ModalContent(w, p, s, l);
        float x = r.Position.X + 16, y = r.Position.Y + 12;
        int tfs = l.N == 1 ? 28 : 24;
        if (icon != G.None) { Ui.Draw(c, icon, new Vector2(x, y + 2), tfs - 2, Ui.Txt); x += tfs + 6; }
        float dotsW = 0;
        // Paginate: wrap each line, fill pages to the modal height; page 1 holds what decides (lines come in that order).
        float top = y + tfs + 14, bottom = r.End.Y - (hold ? 26 : 12);
        var pages = new List<List<(Line L, string Text)>> { new() };
        float yy = top;
        foreach (Line ln in lines)
        {
            if (ln.Break && pages[^1].Count > 0) { pages.Add([]); yy = top; continue; }
            if (ln.Break) continue;
            int size = ln.Caps ? 20 : ln.Size;
            float indent = ln.Tag != null ? Ui.TagMarkWidth(ln.Tag, 20) + 8 : ln.Icon != G.None || ln.Slot != null ? 30 : 0;
            foreach (string part in Ui.Wrap(ln.Text, size, r.Size.X - 32 - indent, 8, ln.Bold || ln.Caps ? Ui.Bold : Ui.Body))
            {
                float h = size + (ln.Caps ? 14 : 8);
                if (yy + h > bottom && pages[^1].Count > 0) { pages.Add([]); yy = top; }
                pages[^1].Add((ln, part));
                yy += h;
            }
        }
        s.Pages = pages.Count;
        s.Page = Math.Clamp(s.Page, 0, s.Pages - 1);
        if (l.N <= 2 && pages.Count == 1)
        {
            float used = yy - r.Position.Y + (hold ? 26 : 12) + 8;
            r = new Rect2(r.Position, new Vector2(r.Size.X, Math.Clamp(used, 240f, r.Size.Y)));
        }
        Ui.Box(c, r, Ui.ModalBg, Ui.PlayerColor(p), 2, 6);
        if (s.Pages > 1)
        {
            string dots = string.Join(" ", Enumerable.Range(0, s.Pages).Select(i => i == s.Page ? "●" : "○"));
            dotsW = Ui.Width(dots, 18) + 16;
            Ui.Text(c, new Vector2(r.End.X - dotsW, y + 6), dots, 18, Ui.Txt2);
        }
        float priceW = 0;
        if (price != null)
        {
            priceW = Ui.Width(price, tfs, Ui.Bold) + 30;
            Ui.Text(c, new Vector2(r.End.X - dotsW - priceW, y), price, tfs, Ui.Txt, Ui.Bold);
            Ui.Draw(c, G.Coin, new Vector2(r.End.X - dotsW - priceW - 24, y + 4), 20, Ui.Txt);
            priceW += 26;
        }
        if (element != null) { Ui.Element(c, element, new Vector2(r.End.X - dotsW - priceW - 30, y + 2), 24); priceW += 34; }
        Ui.Text(c, new Vector2(x, y), title, tfs, Ui.Txt, Ui.Bold, r.End.X - dotsW - priceW - x - 8);
        yy = top;
        foreach ((Line ln, string text) in pages[s.Page])
        {
            int size = ln.Caps ? 20 : ln.Size;
            float lx = r.Position.X + 16;
            if (ln.Caps) { yy += 6; Ui.Text(c, new Vector2(lx, yy), text, 20, Ui.TxtCaps, Ui.Bold); yy += size + 8; continue; }
            if (ln.Icon != G.None) Ui.Draw(c, ln.Icon, new Vector2(lx, yy + (size - 20) / 2f + 2), 20, ln.IconColor ?? ln.Color);
            if (ln.Slot != null) Ui.BodySlot(c, new Vector2(lx + (ln.Icon != G.None ? 0 : 0), yy), size + 2, ln.Slot);
            if (ln.Tag != null) Ui.TagMark(c, ln.Tag, new Vector2(lx, yy + (size - 20) / 2f + 2), 20, ln.IconColor);
            float indent = ln.Tag != null ? Ui.TagMarkWidth(ln.Tag, 20) + 8 : ln.Icon != G.None || ln.Slot != null ? 30 : 0;
            Ui.Text(c, new Vector2(lx + indent, yy), text, size, ln.Color, ln.Bold ? Ui.Bold : null, r.Size.X - 32 - indent);
            yy += size + 8;
        }
        if (s.Modal == Modal.Detail && l.N <= 2)
        {
            Ui.Text(c, new Vector2(r.Position.X - 22, r.GetCenter().Y - 14), "◀", 24, Ui.Txt2);
            Ui.Text(c, new Vector2(r.End.X + 4, r.GetCenter().Y - 14), "▶", 24, Ui.Txt2);
        }
        if (hold)
        {
            float k = s.E.HeldFor(Btn.A) / MenuEdges.HoldSeconds;
            Ui.Bar(c, new Rect2(r.Position.X + 16, r.End.Y - 20, r.Size.X - 32, 8), k, Ui.White);
        }
    }

    private (string Title, string Icon, string? Price, string? Element, List<Line> Lines, bool Hold) ModalContent(World w, int p, Panel s, Lay l)
    {
        int fs = l.N == 1 ? 24 : 22;
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        switch (s.Modal)
        {
            case Modal.Sheet: return ("BUILD SHEET", G.None, null, null, SheetLines(w, p, s, fs, l), false);
            case Modal.Replace:
            {
                PickOffer o = w.CurrentOffer(p)!;
                MutationDef nu = w.Content.Mutation(o.Cards[s.Target.Index].Id);
                string oldId = w.ReplacedBy(p, nu.Id)!;
                MutationDef old = w.Content.Mutation(oldId);
                string S(MutationDef m) => w.Content.StrainForTag(m.Strain)?.Display ?? "";
                lines.Add(new($"{old.Display} ({S(old)}) → {nu.Display} ({S(nu)})", fs, tx, Bold: true, Slot: nu.Slot));
                lines.Add(new($"You lose: {old.Display}: {old.Description}", fs, tx));
                foreach (string loss in w.ReplaceLosses(p, oldId).Skip(1)) lines.Add(new(Cap(loss), fs, tx, Icon: G.Ban));
                int now = w.StrainCount(p, nu.Strain);
                int next = now + 1 - (old.Strain == nu.Strain ? 1 : 0);
                StrainDef? st = w.Content.StrainForTag(nu.Strain);
                SetBonusDef? gained = st?.Sets.FirstOrDefault(x => now < x.Count && next >= x.Count);
                lines.Add(new($"You gain: {S(nu)} {now} → {next}{(gained != null ? $" · {S(nu)} {gained.Count}-set turns on: {gained.Description}" : "")}", fs, t2));
                var (a, rm) = w.OfferModifiers(p, s.Target.Index);
                foreach (string d in TopChanges(w.PreviewStats(p, a, rm), 6)) lines.Add(new(d, fs, d.StartsWith('▼') ? tx : t2));
                return ($"REPLACE {Ui.SlotWord(nu.Slot)} IMPLANT?", G.Implant, null, null, lines, true);
            }
            case Modal.Craft:
                return CraftContent(w, p, s, fs);
            case Modal.Detail:
                break;
        }
        Item it = s.Target;
        switch (it.Kind)
        {
            case Kind.ShopCard when w.ShopOffers(p)[it.Index] is ShopOffer o:
                if (o.Kind == ShopOfferKind.Item)
                {
                    ItemDef item = w.Content.Item(o.Id);
                    lines.Add(new(item.Description, fs, tx));
                    lines.Add(new(item.Unique ? "Permanent · unique (offered once)" : "Permanent · stacks if bought again", fs, t2));
                    List<string> ch = TopChanges(w.PreviewStats(p, item.Modifiers), 8);
                    if (ch.Count > 0) lines.Add(new("STATS", fs, t2, Caps: true));
                    foreach (string d in ch) lines.Add(new(d, fs, tx));
                    return (item.Display.ToUpperInvariant(), G.Item, o.Price.ToString(CultureInfo.InvariantCulture), null, lines, false);
                }
                return WeaponContent(w, p, o.Id, o.Tier, -1, o.Price, it.Index, fs, l);
            case Kind.Tile when it.Index < w.WeaponCount(p):
            {
                WeaponSlot ws = w.WeaponAt(p, it.Index);
                return WeaponContent(w, p, w.Content.WeaponList[ws.Weapon].Id, ws.Tier, it.Index, null, -1, fs, l);
            }
            case Kind.PickCard when w.CurrentOffer(p) is PickOffer po:
            {
                PickCard card = po.Cards[it.Index];
                var (a, rm) = w.OfferModifiers(p, it.Index);
                IReadOnlyList<StatChange> ch = w.PreviewStats(p, a, rm);
                if (po.Kind == PickKind.Stat)
                {
                    lines.Add(new(BreakSections.Describe(w.Content, card), fs, tx, Bold: true));
                    foreach (string d in TopChanges(ch, 8)) lines.Add(new(d, fs, tx));
                    if (card.Id == w.Content.Stats.ByRole(StatRole.Armor)?.Id)
                        lines.Add(new($"Armor cuts damage by armor ÷ (armor + {w.Content.Stats.DamageRules.ArmorConstant:0}).", fs, t2));
                    if (card.Id == w.Content.Stats.ByRole(StatRole.Luck)?.Id)
                        lines.Add(new("Better level-up cards, higher weapon tiers and rarer items in your shop, and more heal drops from your kills.", fs, t2));
                    return ("STAT", G.Stat, null, null, lines, false);
                }
                if (po.Kind == PickKind.Item)
                {
                    ItemDef item = w.Content.Item(card.Id);
                    lines.Add(new(item.Display, fs, tx, Bold: true));
                    lines.Add(new(item.Description, fs, tx));
                    foreach (string d in TopChanges(ch, 8)) lines.Add(new(d, fs, tx));
                    return ("BONUS ITEM", G.Item, null, null, lines, false);
                }
                MutationDef m = w.Content.Mutation(card.Id);
                bool implant = m.Kind == MutationKind.Implant;
                lines.Add(new(m.Description, fs, tx));
                if (implant) lines.Add(new($"{Ui.SlotWord(m.Slot)} implant · passive · a visible kit piece", fs, t2, Slot: m.Slot));
                else lines.Add(new("Serum · stacks with copies", fs, t2, Icon: G.Serum));
                StrainDef? st = w.Content.StrainForTag(m.Strain);
                string? old = w.ReplacedBy(p, m.Id);
                if (old != null)
                {
                    lines.Add(new($"Replaces {w.Content.Mutation(old).Display}:", fs, tx, Icon: G.Ban));
                    foreach (string loss in w.ReplaceLosses(p, old).Skip(1)) lines.Add(new(Cap(loss), fs, tx));
                }
                if (st != null)
                {
                    int now = w.StrainCount(p, m.Strain), next = now + 1 - (old != null && w.Content.Mutation(old).Strain == m.Strain ? 1 : 0);
                    lines.Add(new($"{st.Display} strain: you have {now}, {next} after this pick", fs, tx, Bold: true, Tag: st.Tag));
                    foreach (SetBonusDef set in st.Sets.OrderBy(x => x.Count))
                        lines.Add(new($"{set.Count}-set, {SetState(set.Count, now, next)}: {set.Description}", fs, next >= set.Count ? tx : t2, Icon: G.Star, IconColor: next >= set.Count ? Ui.StrainColor(st.Tag) : Ui.Off));
                }
                List<string> deltas = TopChanges(ch, 8);
                if (deltas.Count > 0) lines.Add(new("STATS", fs, t2, Caps: true));
                foreach (string d in deltas) lines.Add(new(d, fs, tx));
                return (m.Display.ToUpperInvariant(), implant ? G.Implant : G.Serum, null, null, lines, false);
            }
            case Kind.Craft:
            {
                List<CraftEntry> crafts = Crafts(w, p);
                if (it.Index < crafts.Count) lines.Add(new(crafts[it.Index].Kind == CraftKind.Blocked ? $"{crafts[it.Index].Text} · {crafts[it.Index].Blocked}" : crafts[it.Index].Text, fs, tx));
                return ("CRAFT", G.Chain, null, null, lines, false);
            }
        }
        return ("", G.None, null, null, lines, false);
    }

    private (string, string, string?, string?, List<Line>, bool) WeaponContent(World w, int p, string id, int tier, int owned, int? price, int offerIndex, int fs, Lay l)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        WeaponDef wd = w.Content.Weapon(id);
        WeaponPreview pv = w.PreviewWeapon(p, id, tier, owned);
        string[] tags = owned >= 0 ? w.EffectiveTags(p, w.WeaponAt(p, owned).Weapon) : wd.Tags;
        string? elem = tags.FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal));
        bool evolved = Ui.IsEvolved(wd.Tags);
        if (wd.Description.Length > 0) lines.Add(new(wd.Description, fs, tx));
        lines.Add(new($"{Ui.Reach(w.Content, wd.Tags)} · {Delivery(wd)} · {wd.Stats.AttacksPerSecond:0.##}/s · range {wd.Stats.Range:0.#} m", fs, t2));
        if (Ui.FamilyLine(w.Content, wd.Tags) is { Length: > 0 } fam) lines.Add(new(fam, fs, t2)); // C3: what the family means
        string idle = Math.Abs(pv.IdleDps - pv.Dps) > 0.5f ? $" · idle ≈ {pv.IdleDps:0}" : "";
        string best = pv.BestSameMode.Length > 0 ? $" · your best {Ui.ModeWord(tags).ToLowerInvariant()}: {pv.BestSameMode} ≈ {pv.BestSameModeDps:0}" : "";
        lines.Add(new($"≈ {pv.Dps:0} DPS with your stats (est.){idle}{best}", fs, tx));
        if (owned < 0)
        {
            int n = w.WeaponCount(p), max = w.WeaponSlotCount(p);
            if (pv.CannotHold is string why) lines.Add(new(why, fs, tx, Icon: G.Ban));
            else if (offerIndex >= 0 && w.BuyCombinesInto(p, offerIndex) >= 0) lines.Add(new($"Weapons full: buying combines into your {wd.Display} T{tier} → T{tier + 1} (free)", fs, tx, Bold: true));
            else if (n >= max) lines.Add(new("Weapons full · sell first (hold X on a weapon)", fs, tx, Icon: G.Ban));
            else
            {
                if (pv.TwinIndex >= 0) lines.Add(new($"You hold {wd.Display} T{tier} → combine to T{tier + 1} in BUILD (free)", fs, tx, Bold: true));
                lines.Add(new($"▲ Weapons {n}/{max} → {n + 1}/{max}", fs, tx));
            }
        }
        else
        {
            lines.Add(new($"Sell value +{w.SellValue(p, owned)}{(evolved ? " (as T3)" : "")}{(w.WeaponCount(p) == 1 ? " · your only weapon: can't sell" : "")}", fs, tx));
            if (elem != null && !wd.Tags.Contains(elem)) lines.Add(new($"Element: {ElementSource(w, p, w.WeaponAt(p, owned).Weapon)} (striped hex)", fs, t2));
        }
        if (pv.Links.Count > 0)
        {
            lines.Add(new("WITH YOUR BUILD", fs, t2, Caps: true));
            foreach (BuildLink link in pv.Links)
                lines.Add(new(link.Applies ? link.Display : $"{link.Display} · {link.Reason}", fs, link.Applies ? tx : t2, Icon: link.Applies ? G.Check : G.Ban));
        }
        if (pv.Partners.Count > 0 && !evolved)
        {
            lines.Add(new("FUSES WITH", fs, t2, Caps: true));
            IReadOnlyCollection<string> known = KnownRecipes(w, p);
            foreach (FusionPartner fp in pv.Partners)
            {
                WeaponDef res = w.Content.Weapon(fp.Recipe.Result), partner = w.Content.Weapon(fp.PartnerId);
                if (fp.OwnedIndex >= 0)
                {
                    // Q-085: owning both parents names the result.
                    lines.Add(new($"your {partner.Display} T{w.WeaponAt(p, fp.OwnedIndex).Tier} → {res.Display.ToUpperInvariant()} · {Ui.ModeWord(res.Tags)} · EVOLVED", fs, tx, Icon: G.Chain, Bold: true));
                    lines.Add(new($"needs both T{w.Content.Shop.FusionMinTier}+ · fee {w.FusionFee(p)}", fs, t2));
                }
                else if (known.Contains(fp.Recipe.Id)) lines.Add(new($"{partner.Display} → {res.Display}", fs, t2, Icon: G.Chain));
                else lines.Add(new($"{RecipeHints.Describe(partner)}", fs, t2, Icon: G.Chain));
            }
        }
        lines.Add(new("TAGS", fs, t2, Caps: true));
        lines.Add(new(string.Join(" · ", tags.Where(x => !x.StartsWith("tier:", StringComparison.Ordinal))), 20, t2));
        string title = $"{Ui.ModeWord(tags)} · {wd.Display.ToUpperInvariant()} · {(evolved ? "E" + tier : "T" + tier)}";
        return (title, Ui.ModeIcon(tags), price?.ToString(CultureInfo.InvariantCulture), elem, lines, false);
    }

    private (string, string, string?, string?, List<Line>, bool) CraftContent(World w, int p, Panel s, int fs)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        if (s.ShopFuse && w.ShopOffers(p)[s.CraftA] is ShopOffer so && s.CraftB < w.WeaponCount(p))
        {
            // Q-109 fuse-in: buy the card and fuse it straight into the held partner (no free slot needed).
            WeaponSlot held = w.WeaponAt(p, s.CraftB);
            string heldId = w.Content.WeaponList[held.Weapon].Id;
            RecipeDef? rec = w.RecipeFor(so.Id, heldId);
            WeaponDef rw = w.Content.Weapon(rec!.Result);
            int lv = w.FusedLevel(so.Tier, held.Tier), fee = w.FusionFee(p);
            lines.Add(new($"→ {Ui.ModeWord(rw.Tags)} · {rw.Display.ToUpperInvariant()} · E{lv}", fs + 2, tx, Bold: true, Icon: Ui.ModeIcon(rw.Tags)));
            if (rw.Description.Length > 0) lines.Add(new(rw.Description, fs, tx));
            lines.Add(new($"{w.Content.Weapon(so.Id).Display} T{so.Tier} (shop) + your {w.Content.WeaponList[held.Weapon].Display} T{held.Tier}", fs, tx));
            lines.Add(new($"≈ {w.EstimateDps(p, rw.Id, lv):0} DPS (est.) · no free slot needed", fs, tx));
            lines.Add(new($"{so.Price} + fee {fee} = {so.Price + fee} · you have {w.Currency(p)}", fs + 2, tx, Bold: true, Icon: G.Coin));
            if (w.Currency(p) < so.Price + fee) lines.Add(new($"need {so.Price + fee - w.Currency(p)} more", fs, tx, Icon: G.Ban));
            lines.Add(new("Irreversible · Evolved weapons never fuse again; feed a parent copy to level it up", fs, t2));
            return ($"FUSE IN · {rw.Display.ToUpperInvariant()}", G.Chain, null, null, lines, true);
        }
        if (!s.CraftFuse)
        {
            CombinePreview cp = w.PreviewCombine(p, s.CraftA);
            string name = w.Content.WeaponList[w.WeaponAt(p, s.CraftA).Weapon].Display;
            lines.Add(new($"{name} T{cp.FromTier} → T{cp.ToTier}", fs + 2, tx, Bold: true));
            lines.Add(new($"▲ Damage ×{cp.DamageRatio:0.##}", fs, tx));
            lines.Add(new($"▲ Frees 1 slot: weapons {w.WeaponCount(p)}/{w.WeaponSlotCount(p)} → {w.WeaponCount(p) - 1}/{w.WeaponSlotCount(p)}", fs, tx));
            lines.Add(new($"Sell value {cp.SellBefore} → {cp.SellAfter} · free", fs, t2));
            if (cp.Blocked != null) lines.Add(new(cp.Blocked, fs, tx, Icon: G.Ban));
            return ($"COMBINE · 2× {name}", G.Stat, null, null, lines, true);
        }
        FusePreview f = w.PreviewFuse(p, s.CraftA, s.CraftB)!;
        WeaponDef res = w.Content.Weapon(f.ResultId);
        string pa = w.Content.WeaponList[w.WeaponAt(p, s.CraftA).Weapon].Display, pb = w.Content.WeaponList[w.WeaponAt(p, s.CraftB).Weapon].Display;
        string? elem = res.Tags.FirstOrDefault(x => x.StartsWith("element:", StringComparison.Ordinal));
        int fusedLevel = w.FusedLevel(w.WeaponAt(p, s.CraftA).Tier, w.WeaponAt(p, s.CraftB).Tier);
        lines.Add(new($"→ {Ui.ModeWord(res.Tags)} · {res.Display.ToUpperInvariant()} · E{fusedLevel}", fs + 2, tx, Bold: true, Icon: Ui.ModeIcon(res.Tags)));
        if (res.Description.Length > 0) lines.Add(new(res.Description, fs, tx));
        lines.Add(new(string.Join(" · ", res.Tags.Where(x => !x.StartsWith("tier:", StringComparison.Ordinal) && !x.StartsWith("mode:", StringComparison.Ordinal)).Select(x => x[(x.IndexOf(':') + 1)..])), fs, t2));
        float dps = w.EstimateDps(p, f.ResultId, fusedLevel);
        float bestParent = MathF.Max(w.EstimateDps(p, w.Content.WeaponList[w.WeaponAt(p, s.CraftA).Weapon].Id, w.WeaponAt(p, s.CraftA).Tier), w.EstimateDps(p, w.Content.WeaponList[w.WeaponAt(p, s.CraftB).Weapon].Id, w.WeaponAt(p, s.CraftB).Tier));
        lines.Add(new($"≈ {dps:0} DPS (est.) · ×{dps / MathF.Max(1f, bestParent):0.#} your stronger parent", fs, tx));
        if (f.Links.Count > 0) lines.Add(new("Your build: " + string.Join(" · ", f.Links.Select(x => x.Display + (x.Applies ? " ✓" : " ✗"))), fs, t2));
        if (f.TagsDropped.Count > 0) lines.Add(new("Drops " + string.Join(", ", f.TagsDropped), fs, t2));
        lines.Add(new($"Weapons {w.WeaponCount(p)}/{w.WeaponSlotCount(p)} → {w.WeaponCount(p) - 1}/{w.WeaponSlotCount(p)} · fee {f.Fee}", fs, tx));
        lines.Add(new($"{w.Currency(p)} → {f.CurrencyAfter}", fs + 2, tx, Bold: true, Icon: G.Coin));
        if (f.Blocked != null) lines.Add(new(f.Blocked, fs, tx, Icon: G.Ban));
        lines.Add(new("Can't be undone · Evolved weapons never fuse again; feed a parent copy to level it up", fs, t2));
        return ($"FUSE · {pa} + {pb}", G.Chain, null, elem, lines, true);
    }

    private List<Line> SheetLines(World w, int p, Panel s, int fs, Lay l)
    {
        var lines = new List<Line>();
        Color tx = Ui.Txt, t2 = Ui.Txt2;
        lines.Add(new("WEAPONS", fs, t2, Caps: true));
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            WeaponSlot ws = w.WeaponAt(p, i);
            string[] tags = w.EffectiveTags(p, ws.Weapon);
            lines.Add(new($"{TileName(w, p, i)} · {Ui.ModeWord(tags).ToLowerInvariant()}{(w.WeaponElement(p, ws.Weapon) is ElementDef e ? " · " + Ui.ElementWords(e) : "")}", fs, tx, Icon: Ui.ModeIcon(tags)));
        }
        lines.Add(new("IMPLANTS", fs, t2, Caps: true));
        foreach (string slot in Ui.BodySlots)
        {
            string? id = w.ImplantIn(p, slot);
            lines.Add(id != null
                ? new($"{w.Content.Mutation(id).Display} · {w.Content.StrainForTag(w.Content.Mutation(id).Strain)?.Display}: {w.Content.Mutation(id).Description}", fs, tx, Slot: slot)
                : new("— empty", fs, Ui.Off, Slot: slot));
        }
        lines.Add(new("STRAINS", fs, t2, Caps: true));
        List<StrainRow> strains = StrainRows(w, p);
        if (strains.Count == 0) lines.Add(new("None yet", fs, Ui.Off));
        foreach (StrainRow st in strains) // G5: every set, active or how many more
        {
            lines.Add(new($"{st.Strain.Display} {st.Count}", fs, tx, Bold: true, Tag: st.Strain.Tag));
            foreach (SetBonusDef set in st.Strain.Sets.OrderBy(x => x.Count))
                lines.Add(new($"{set.Count}-set, {SetState(set.Count, st.Count, st.Count)}: {set.Description}", fs, st.Count >= set.Count ? tx : t2, Icon: G.Star, IconColor: st.Count >= set.Count ? Ui.StrainColor(st.Strain.Tag) : Ui.Off));
        }
        IReadOnlyList<string> items = w.Items(p);
        if (items.Count > 0)
        {
            lines.Add(new("ITEMS", fs, t2, Caps: true));
            foreach (var g in items.GroupBy(x => x)) lines.Add(new($"{w.Content.Item(g.Key).Display}{(g.Count() > 1 ? " ×" + g.Count() : "")}", fs, tx));
        }
        lines.Add(new("", fs, tx, Break: true));
        // Stats pages: the registry in its groups; rows the focused card changes show before → after.
        IReadOnlyList<StatChange>? changes = s.Target.Rect.Size != Vector2.Zero ? FocusedChanges(w, p, s, s.Target) : null;
        foreach (var group in w.Content.Stats.All.Where(x => x.Group.Length > 0 || true).GroupBy(x => x.Group.Length > 0 ? x.Group : "Other"))
        {
            lines.Add(new(group.Key.ToUpperInvariant(), fs, t2, Caps: true));
            foreach (StatDef st in group.OrderBy(x => x.Order))
            {
                StatChange? ch = changes?.Where(c => c.Stat.Id == st.Id && c.Changed).Cast<StatChange?>().FirstOrDefault();
                string value = ch is StatChange sc ? $"{BreakSections.Format(st, sc.Before)} → {BreakSections.Format(st, sc.After)} {(sc.After > sc.Before ? "▲" : "▼")}" : BreakSections.Format(st, w.PlayerStat(p, st).Value);
                lines.Add(new($"{st.Display}   {value}", fs, ch != null ? tx : t2, Bold: ch != null));
            }
        }
        return lines;
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string Delivery(WeaponDef wd) =>
        wd.Tags.FirstOrDefault(x => x.StartsWith("delivery:", StringComparison.Ordinal))?[9..] ?? "projectile";

    private static string Family(WeaponDef wd) =>
        string.Join("+", wd.Tags.Where(x => x.StartsWith("family:", StringComparison.Ordinal)).Select(x => x[7..]));

    private static bool IsEvolved(World w, int weapon) => Ui.IsEvolved(w.Content.WeaponList[weapon].Tags);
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
