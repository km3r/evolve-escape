using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Evolve.Ui.Router;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;
using ChipKind = Evolve.Client.Ui.Kit.ChipKind;

namespace Evolve.Client.Ui;

/// <summary>What the pause menu asks Main to do this frame.</summary>
public enum PauseAction { None, Abandon, Restart, Help, Settings, Builds, Leave, Note }

/// <summary>
/// The in-run pause menu (`docs/design/ui/pause-menu.md`; look: mockups.md §7, C4 (b), approved 2026-12-22): the rows on
/// the left, what this wave asks (or what the break leads into) on the right. Any joined, connected player's Start / Esc opens it in waves
/// and the break; the whole game stops (Main stops stepping the sim, freezes UI timers and presentation). One shared
/// focus that any joined player drives (Q-130). Resuming in a wave runs a 1 s READY count first (Q-131); in the break the
/// menu just closes. RESTART / ABANDON open a confirm card (§6) whose destructive button needs a hold (or two presses);
/// at 2P+ that starts a 2 s countdown any joined player's B cancels (Q-133). The disconnect overlay draws on top.
/// </summary>
public sealed class PauseMenu
{
    public const double ReadySeconds = 1.0, CountdownSeconds = 2.0;
    // The items are rows in presentation/pause.json (design-system §9 lists as data, N1 Issue 21): their IDs are actions
    // (action/resume, action/builds, …) or screens (screen/help, screen/settings), with shownWhen conditions (cond/notes-enabled,
    // cond/multiplayer). This replaces the Item enum; a row nothing answers is skipped and reported.
    private static RowDef Row(string id) => UiHost.PauseRows.Get(id) ?? new RowDef(id, 0, id, "", "", "", false);
    private readonly FlagView _rowView = new();

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly MenuMouse _mouse = new();
    private bool _keyboardOnly; // everyone who can press something here is on the keyboard
    private readonly Dictionary<DeviceId, MenuEdges> _edges = new();
    private readonly List<string> _items = [];
    private bool _inWave;
    private List<string> _waveWords = [];
    private int _wordsPage, _wordsPages = 1; // THIS WAVE turns with Ⓨ when it doesn't fit (130%)
    private World? _world;
    private string? _sub; // HELP / SETTINGS: Main shows the main menu's page; the card waits under it
    private bool _open;
    private double _readyLeft, _time;
    private int _focus, _opener = -1, _mover = -1, _players = 1;
    private string _reason = "";
    private DeviceId? _last;
    private string _runLine = "";

    // The confirm card (§6).
    private string? _confirm;
    private int _cardFocus; // 0 CANCEL, 1 the destructive button
    private DeviceId? _holdBy;
    private double _tapAt = -1, _countLeft;
    private int _countBy = -1;
    private (string Headline, string Breakdown, bool Scored) _preview;
    private PauseAction _pending;
    private int _leaveSlot = -1;

    /// <summary>Playtest tools: show NOTE (docs/tech/playtest-tools.md). Set by Main.</summary>
    public bool NotesEnabled { get; set; }

    // For the self-test (RunMouseCheck).
    internal MenuMouse Mouse => _mouse;
    internal string? Card => _confirm;
    internal int RowOf(string id) => _items.IndexOf(id);

    /// <summary>The player who chose NOTE (their device answers the card).</summary>
    public int ActingSlot => _mover;

    /// <summary>The player to continue without, when <see cref="Take"/> returned <see cref="PauseAction.Leave"/>.</summary>
    public int LeaveSlot { get; private set; } = -1;

    public PauseMenu(Node parent)
    {
        _layer = new CanvasLayer { Layer = 5, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(c => _mouse.Paint(() => Paint(c)));
        _layer.AddChild(_canvas);
    }

    /// <summary>The research preview for the confirm card: a sim query, never UI math (§6). Set by Main.</summary>
    public Func<(string Headline, string Breakdown, bool Scored)>? Preview { get; set; }

    /// <summary>Why RESTART can't be used now ("P2 is disconnected"), or null. Set by Main.</summary>
    public Func<string?>? RestartBlocked { get; set; }

    /// <summary>
    /// Break tips per device (build legibility round 3): View on the card toggles them for the player who pressed it, the
    /// same button as on character select. Set by Main (the profile's per-device setting).
    /// </summary>
    public Func<DeviceId?, bool> TipsOn { get; set; } = _ => true;
    public Action<DeviceId?, bool> SetTips { get; set; } = (_, _) => { };
    private string _tipsNote = "";
    private double _tipsNoteUntil = -1;

    /// <summary>The card is up (the sim, UI timers and presentation are frozen).</summary>
    public bool IsOpen => _open;

    /// <summary>The sim must not step: the card is up or the READY count runs.</summary>
    public bool Holding => _open || _readyLeft > 0;

    /// <summary>HELP or SETTINGS is open over the card: Main drives that page; the card neither reads input nor draws.</summary>
    public bool SubPage => _sub != null;

    /// <summary>The page closed: B returns to the card (focus on its item), Start / Esc resumes.</summary>
    public void SubPageClosed(bool resume, bool inWave)
    {
        if (_sub is string i) _focus = Math.Max(0, _items.IndexOf(i));
        _sub = null;
        foreach (MenuEdges e in _edges.Values) e.Reset(); // the B / Start that closed the page must be released first
        if (resume) Close(inWave);
    }

    /// <summary>The action chosen this frame (consumed on read).</summary>
    public PauseAction Take()
    {
        PauseAction a = _pending;
        _pending = PauseAction.None;
        return a;
    }

    /// <summary>
    /// Per frame while a run is playing. <paramref name="canOpen"/>: a wave or break is running (no results, no run end).
    /// <paramref name="overlayUp"/>: the disconnect overlay holds the game; input here waits, a READY count goes back to
    /// the card, and a hold or countdown cancels (G06). Returns <see cref="Holding"/>.
    /// </summary>
    public bool Update(double delta, SlotRouter router, bool keyboardSuppressed, bool canOpen, bool inWave, World world, bool overlayUp)
    {
        _time += delta;
        _inWave = inWave;
        _world = world;
        _players = Math.Max(1, world.Setup.PlayerCount);
        if (_items.Count == 0) Items(world);
        // Edges for every joined, connected device, in the fixed order (keyboard, then pads by index; §18.2).
        var devices = new List<(DeviceId Device, int Slot)>();
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
            if (router.DeviceInSlot(s) is DeviceId d && router.IsConnected(s)) devices.Add((d, s));
        devices.Sort((a, b) => Order(a.Device).CompareTo(Order(b.Device)));
        foreach (DeviceId gone in _edges.Keys.Where(k => !devices.Any(x => x.Device == k)).ToArray()) _edges.Remove(gone);
        _keyboardOnly = devices.Count > 0 && devices.All(x => x.Device.Kind == DeviceKind.KeyboardMouse);
        int keySlot = devices.Where(x => x.Device.Kind == DeviceKind.KeyboardMouse).Select(x => x.Slot).DefaultIfEmpty(-1).First();
        _mouse.Update(_canvas, _open && _sub == null && keySlot >= 0 && !overlayUp && !keyboardSuppressed);
        if (_mouse.Active && _mouse.Over is int spot && spot >= 0) PointAt(spot, keySlot);
        foreach ((DeviceId d, _) in devices)
        {
            if (!_edges.TryGetValue(d, out MenuEdges? e)) _edges[d] = e = new MenuEdges(); // new: primed, so a held Start waits
            if (overlayUp) e.Reset(); // nothing counts under the overlay; held buttons must be released after it
            else
            {
                MenuButtons held = MenuButtons.Read(d, keyboardSuppressed);
                if (d.Kind == DeviceKind.KeyboardMouse) _mouse.Press(ref held);
                e.Update(held, (float)delta);
            }
        }
        _runLine = RunLine(world);

        if (overlayUp)
        {
            if (_readyLeft > 0) { _readyLeft = 0; _open = true; } // unplugged during READY: back to paused (§8)
            CancelHold();
            Redraw();
            return Holding;
        }
        if (!_open && _readyLeft <= 0)
        {
            if (canOpen)
                foreach ((DeviceId d, int slot) in devices)
                    if (_edges[d].Pressed(Btn.Start)) { OpenBy(slot, d); break; }
            Redraw();
            return Holding;
        }
        if (_readyLeft > 0)
        {
            foreach ((DeviceId d, int slot) in devices)
                if (_edges[d].Pressed(Btn.Start)) { OpenBy(slot, d); break; } // Start during READY reopens (§8)
            if (!_open) _readyLeft = Math.Max(0, _readyLeft - delta);
            Redraw();
            return Holding;
        }
        if (_sub != null) { Redraw(); return Holding; }
        if (_confirm != null) UpdateCard(delta, devices, inWave);
        else UpdateRoot(devices, inWave);
        Redraw();
        return Holding;
    }

    // What the mouse can point at: the rows from 0, then the confirm cards' buttons and the leave card's two arrows.
    internal const int CancelSpot = 100, ActSpot = 101;
    private const int PrevSpot = 102, NextSpot = 103;

    /// <summary>The mouse points at a row or a card's button: the shared focus goes there.</summary>
    private void PointAt(int spot, int slot)
    {
        if (_countLeft > 0) return; // only Back acts
        (_last, _mover) = (DeviceId.KeyboardMouse, slot);
        if (_confirm == null) { if (spot < _items.Count) _focus = spot; return; }
        int to = spot == ActSpot ? 1 : 0;
        if (spot is not (CancelSpot or ActSpot) || to == _cardFocus) return;
        _cardFocus = to;
        CancelHold();
    }

    private void UpdateRoot(List<(DeviceId Device, int Slot)> devices, bool inWave)
    {
        // The first device with input this frame acts; the rest of this frame's input is dropped (§18.2).
        foreach ((DeviceId d, int slot) in devices)
        {
            MenuEdges e = _edges[d];
            int dy = e.StepY;
            bool a = e.Pressed(Btn.A), back = e.Pressed(Btn.B) || e.Pressed(Btn.Start), view = e.Pressed(Btn.View), more = e.Pressed(Btn.Y) && _wordsPages > 1;
            if (dy == 0 && !a && !back && !view && !more) continue;
            _last = d;
            _mover = slot;
            if (more) _wordsPage++;
            else if (view) ToggleTips(d, slot);
            else if (dy != 0) _focus = Math.Clamp(_focus + dy, 0, _items.Count - 1);
            else if (back) Close(inWave);
            else Activate(_items[_focus], inWave);
            break;
        }
    }

    /// <summary>View: this player's break tips on / off; the help line says what changed for 3 s.</summary>
    private void ToggleTips(DeviceId d, int slot)
    {
        bool on = !TipsOn(d);
        SetTips(d, on);
        _tipsNote = on ? $"P{slot + 1} tips on: help lines in the break" : $"P{slot + 1} tips off. View again to turn them on";
        _tipsNoteUntil = _time + 3.0;
    }

    private void Activate(string item, bool inWave)
    {
        switch (item)
        {
            case CoreUi.Resume: Close(inWave); break;
            case CoreUi.Builds: _sub = item; _pending = PauseAction.Builds; break;
            case CoreUi.Note: _sub = item; _pending = PauseAction.Note; break; // playtest tools (temporary, test builds)
            case ScreenIds.Help: _sub = item; _pending = PauseAction.Help; break;
            case ScreenIds.Settings: _sub = item; _pending = PauseAction.Settings; break;
            case CoreUi.Players:
                _leaveSlot = NextLeaver(-1, +1);
                if (_leaveSlot < 0) break; // nobody can leave (the last player in)
                _confirm = item;
                _cardFocus = 0;
                CancelHold();
                break;
            case CoreUi.Restart when RestartBlocked?.Invoke() != null: break; // Off, the help line says why
            case CoreUi.Restart:
            case CoreUi.Abandon:
                _confirm = item;
                _cardFocus = 0; // CANCEL: a mashed A never reaches the destructive button
                _preview = Preview?.Invoke() ?? ("", "", false);
                CancelHold();
                break;
        }
    }

    private void UpdateCard(double delta, List<(DeviceId Device, int Slot)> devices, bool inWave)
    {
        if (_countLeft > 0)
        {
            // Countdown (2P+): only B acts, from any joined player (§6).
            foreach ((DeviceId d, _) in devices)
                if (_edges[d].Pressed(Btn.B)) { _countLeft = 0; _countBy = -1; _last = d; return; }
            _countLeft -= delta;
            if (_countLeft <= 0) Fire();
            return;
        }
        // A hold belongs to the device that started it.
        if (_holdBy is DeviceId h && _edges.TryGetValue(h, out MenuEdges? he))
        {
            if (he.HeldFor(Btn.A) >= MenuEdges.HoldSeconds) { Confirmed(devices.First(x => x.Device == h).Slot); return; }
            if (!he.Held(Btn.A)) _holdBy = null;
        }
        if (_tapAt >= 0 && _time - _tapAt > 1.5) _tapAt = -1; // press-twice window ran out (§18.6)
        foreach ((DeviceId d, int slot) in devices)
        {
            MenuEdges e = _edges[d];
            int dx = e.StepX;
            bool a = e.Pressed(Btn.A), b = e.Pressed(Btn.B), start = e.Pressed(Btn.Start);
            if (dx == 0 && !a && !b && !start && (e.StepY == 0 || _confirm != CoreUi.Players)) continue;
            _last = d;
            _mover = slot;
            if (start) { CloseCard(); Close(inWave); }
            else if (b) CloseCard();
            else if (dx != 0) { _cardFocus = Math.Clamp(_cardFocus + dx, 0, 1); CancelHold(); }
            else if (a && d.Kind == DeviceKind.KeyboardMouse && _mouse.Over is PrevSpot or NextSpot) { _leaveSlot = NextLeaver(_leaveSlot, _mouse.Over == PrevSpot ? -1 : +1); CancelHold(); }
            else if (e.StepY != 0 && _confirm == CoreUi.Players) { _leaveSlot = NextLeaver(_leaveSlot, e.StepY); CancelHold(); }
            else if (_cardFocus == 0) CloseCard();
            else if (_tapAt >= 0 && _time - _tapAt >= 0.3) Confirmed(slot); // the second press (0.3–1.5 s)
            else if (_tapAt < 0) { _tapAt = _time; _holdBy = d; }
            break;
        }
    }

    private void Confirmed(int slot)
    {
        CancelHold();
        if (_players <= 1) { Fire(); return; }
        _countLeft = CountdownSeconds;
        _countBy = slot;
    }

    private void Fire()
    {
        if (_confirm == CoreUi.Players)
        {
            _pending = PauseAction.Leave;
            LeaveSlot = _leaveSlot;
            CloseCard();
            Items(_world!);
            _focus = 0;
            return;
        }
        _pending = _confirm == CoreUi.Restart ? PauseAction.Restart : PauseAction.Abandon;
        _countLeft = 0;
        _countBy = -1;
    }

    /// <summary>The next player (from <paramref name="from"/>, in <paramref name="dir"/>) the sim lets leave, or -1.</summary>
    private int NextLeaver(int from, int dir)
    {
        if (_world == null) return -1;
        for (int i = 1; i <= SimConstants.MaxPlayers; i++)
        {
            int q = ((from + dir * i) % SimConstants.MaxPlayers + SimConstants.MaxPlayers) % SimConstants.MaxPlayers;
            if (from < 0) q = (i - 1) % SimConstants.MaxPlayers;
            if (_world.WhyCannotLeave(q) == null) return q;
        }
        return -1;
    }

    /// <summary>Auto-pause while the card is up: a running hold or countdown cancels (G06); the card stays.</summary>
    public void CancelCountdown() => CancelHold();

    private void CancelHold()
    {
        _holdBy = null;
        _tapAt = -1;
        _countLeft = 0;
        _countBy = -1;
    }

    private void CloseCard()
    {
        if (_confirm is string i) _focus = Math.Max(0, _items.IndexOf(i)); // focus stays home on the item
        _confirm = null;
        CancelHold();
    }

    /// <summary>The root items, and the words of the THIS WAVE / THE BREAK pane.</summary>
    private void Items(World w)
    {
        _items.Clear();
        // NOTE only with playtest tools on; PLAYERS hidden in solo (M5 Issue 8, pause-menu §9, Q-159).
        _rowView.Set(RowConds.InWave, _inWave && w.Wave != null).Set(RowConds.Multiplayer, w.Setup.PlayerCount > 1)
            .Set(RowConds.NotesEnabled, NotesEnabled);
        _items.AddRange(UiHost.PauseRows.Shown(UiHost.Registry.RowConditions, _rowView).Select(r => r.Id));
        _waveWords = _inWave ? ObjectiveHud.WaveWords(w) : BreakScreen.BreakWords(w);
        _wordsPage = 0;
    }

    /// <summary>Open the card for a player (their Start), or for anyone with a reason (auto-pause; Issue 7).</summary>
    public void OpenBy(int slot, DeviceId? device = null, string reason = "")
    {
        if (_world != null) Items(_world);
        _open = true;
        _readyLeft = 0;
        _focus = 0;
        _opener = slot;
        _mover = slot;
        _reason = reason;
        _confirm = null;
        _sub = null;
        CancelHold();
        if (device != null) _last = device;
    }

    /// <summary>Close the card; a wave gets the 1 s READY count before the sim steps again.</summary>
    public void Close(bool inWave)
    {
        _open = false;
        _sub = null;
        _confirm = null;
        CancelHold();
        _readyLeft = inWave ? ReadySeconds : 0;
    }

    /// <summary>Leave the run (results, menu, select): no card, no count, fresh edges next run.</summary>
    public void Hide()
    {
        _open = false;
        _readyLeft = 0;
        _confirm = null;
        _sub = null;
        _pending = PauseAction.None;
        CancelHold();
        _edges.Clear();
        _layer.Visible = false;
    }

    /// <summary>Agents' screenshots: open HELP or SETTINGS as if chosen on the card.</summary>
    public void ProbeSub(bool settings)
    {
        _focus = _items.IndexOf(settings ? ScreenIds.Settings : ScreenIds.Help);
        Activate(_items[_focus], true);
    }

    /// <summary>Self-test fit probe: draw the card, READY or a confirm card for a world without input.</summary>
    public void ProbeShow(World w, int opener, string reason = "", bool ready = false, bool restart = false, bool abandon = false, bool countdown = false, bool tipsOff = false)
    {
        _runLine = RunLine(w);
        _world = w;
        _inWave = w.Wave != null && !w.InBreak;
        _players = Math.Max(1, w.Setup.PlayerCount);
        OpenBy(opener, null, reason);
        if (ready) Close(inWave: true);
        if (tipsOff) { _tipsNote = $"P{opener + 1} tips off. View again to turn them on"; _tipsNoteUntil = _time + 3600; } // the longer note
        else _tipsNoteUntil = -1;
        if (restart || abandon)
        {
            _focus = _items.IndexOf(restart ? CoreUi.Restart : CoreUi.Abandon);
            Activate(_items[_focus], true);
            if (countdown) { _cardFocus = 1; _countLeft = CountdownSeconds; _countBy = opener; }
        }
        Redraw();
    }

    private void Redraw()
    {
        _layer.Visible = Holding;
        if (Holding) _canvas.QueueRedraw();
    }

    private static int Order(DeviceId d) => d.Kind == DeviceKind.KeyboardMouse ? -1 : d.Index;

    private static string RunLine(World w)
    {
        int s = w.RunTicks / SimConstants.TickRate;
        string clock = $"{s / 60}:{s % 60:00}";
        if (w.Run is not RunView r) return clock;
        string biome = r.BiomeId is string b ? w.Content.Biome(b).Display : "Run";
        string difficulty = ObjectiveHud.DifficultyWord(w);
        string slot = ObjectiveHud.SlotLabel(w, Math.Min(r.WaveIndex, r.WaveCount - 1));
        string line = $"{biome} · {slot}" + (difficulty.Length > 0 ? $" · {difficulty}" : "") + $" · {clock}";
        return line.Length <= 40 || difficulty.Length == 0 ? line : $"{biome} · {slot} · {clock}"; // drop the difficulty first
    }

    private static void Dim(UiCanvas c, float a) => c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.Black with { A = a });

    private void Paint(UiCanvas c)
    {
        if (!Holding || _sub != null) return;
        using var text = Ui.TextFor(_players); // Q-182
        if (!_open)
        {
            // READY (Q-131): the dim fades 60% → 0 over 1 s.
            Dim(c, 0.6f * (float)(_readyLeft / ReadySeconds));
            Ui.Text(c, new Vector2(0, 360), "READY", TDisplay, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
            return;
        }
        Scrim(c);
        // The wide card; at 130% it grows to y 24–776 (pause-menu §9).
        Rect2 card = Ui.TextScale > 1.2f ? new Rect2(160, 24, 960, 752) : new Rect2(160, 64, 960, 672);
        bool kb = _keyboardOnly || Ui.IsKeyboard(_last), byPlayer = _opener >= 0 && _reason.Length == 0;
        float x = card.Position.X + 32, y = card.Position.Y + S3, w = card.Size.X - 64, th = Line(TTitle);
        TankPanel(c, card, th + 2 * S3, byPlayer ? Ui.PlayerColor(_opener) : null); // the title row is its lid

        // Title row: PAUSED · where in the run · who opened it (or the auto-pause reason).
        float tw = Ui.Text(c, new Vector2(x, y), "PAUSED", TTitle, Ui.Txt, Ui.Bold, 300) + S5, by;
        if (byPlayer)
        {
            string who = $"P{_opener + 1}";
            float pw = Ui.Width(who, TBody, Ui.Bold), wx = x + w - pw, ty = y + (th - Line(TBody)) / 2;
            by = Ui.Width("by", TBody) + S1 + IconMin + S1 + pw;
            Ui.Text(c, new Vector2(wx, ty), who, TBody, Ui.Txt, Ui.Bold);
            Ui.Draw(c, Ui.Shape(_opener), new Vector2(wx - S1 - IconMin, y + (th - IconMin) / 2), IconMin, Ui.PlayerColor(_opener));
            Ui.Text(c, new Vector2(x + w - by, ty), "by", TBody, Ui.Txt2);
        }
        else
        {
            by = MathF.Min(Ui.Width(_reason, TBody, Ui.Bold), 340);
            Ui.Text(c, new Vector2(x + w - by, y + (th - Line(TBody)) / 2), _reason, TBody, Ui.Txt, Ui.Bold, by + 0.5f);
        }
        Ui.Text(c, new Vector2(x + tw, y + (th - Line(TMin)) / 2), _runLine, TMin, Ui.Txt2, null, w - tw - by - S4);
        y += th + S3 + S5;

        // The rows are data (pause.json); a rule sets RESTART and ABANDON apart from the rest.
        const float rowsW = 400;
        string? blocked = RestartBlocked?.Invoke();
        float hintH = MathF.Max(32, Line(TMin) + 8), hintY = card.End.Y - S5 - hintH, helpY = hintY - S1 - Line(TMin);
        int rule = _items.IndexOf(CoreUi.Restart);
        float ruleH = rule > 0 ? 16 : 0, pitch = MathF.Min(MathF.Max(48, Line(TLabel) + 16) + 8, MathF.Floor((helpY - y - ruleH) / Math.Max(1, _items.Count))), rh = pitch - 8, ry = y;
        for (int i = 0; i < _items.Count; i++)
        {
            if (i == rule && i > 0) { c.DrawLine(new Vector2(x, ry + 4), new Vector2(x + rowsW, ry + 4), Ui.Rule, 1); ry += ruleH; }
            var r = new Rect2(x, ry, rowsW, rh);
            bool on = i == _focus && _confirm == null;
            TankRow(c, r, Row(_items[i]).Label, focus: on, disabled: _items[i] == CoreUi.Restart && blocked != null);
            _mouse.Spot(r, i);
            if (_items[i] == CoreUi.Note) Chip(c, new Vector2(r.End.X - TankCap(rh) - S2 - ChipWidth("TEMP"), r.Position.Y + (rh - ChipH) / 2), ChipKind.Status, "TEMP");
            if (on) MoverShape(c, r);
            ry += pitch;
        }
        PaintWords(c, new Rect2(x + rowsW + 32, y, w - rowsW - 32, ry - y - 8));

        // Help only where nothing else says it: NOTE, a blocked RESTART (the confirm cards say the rest); and what View just changed.
        string focused = _items[_focus];
        string help = _confirm == null && _time < _tipsNoteUntil ? Ui.ForDevice(_tipsNote, kb)
            : focused == CoreUi.Restart && blocked != null ? blocked + ": use ABANDON instead"
            : focused == CoreUi.Note ? Row(focused).Help : "";
        if (help.Length > 0) Ui.Text(c, new Vector2(x, helpY), help, TMin, Ui.Txt2, null, w);
        var hints = new List<(string, string)> { ("A", "Select"), ("B", "Resume") };
        if (_wordsPages > 1) hints.Add(("Y", "More text"));
        hints.Add(("View", "Tips"));
        HintBar(c, new Rect2(x, hintY, w, hintH), hints, kb);
        if (_confirm is string card2) PaintCard(c, card2, kb);
    }

    private static void Scrim(UiCanvas c) => c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.ScrimModal);

    /// <summary>Who moved the shared focus last: their shape on its corner.</summary>
    private void MoverShape(CanvasItem c, Rect2 r)
    {
        if (_mover >= 0) Ui.Draw(c, Ui.Shape(_mover), r.Position - new Vector2(IconMin, IconMin) * 0.5f, IconMin, Ui.PlayerColor(_mover));
    }

    /// <summary>THIS WAVE (its goal, limits and reward in words), or THE BREAK (what comes next, how the vote stands).</summary>
    private void PaintWords(CanvasItem c, Rect2 pane)
    {
        Ui.Box(c, pane, Ui.Panel, Ui.LineFrame, Hair, RMd);
        float x = pane.Position.X + S4, w = pane.Size.X - 2 * S4, top = pane.Position.Y + S3;
        top += Caps(c, new Vector2(x, top), _inWave ? "THIS WAVE" : "THE BREAK", w) + S1;
        // Whole lines per page: the first is what to do.
        var pages = new List<List<(List<string> Lines, bool First)>> { new() };
        float y = top;
        for (int i = 0; i < _waveWords.Count; i++)
        {
            int size = i == 0 ? TBody : TMin;
            List<string> lines = Ui.Wrap(_waveWords[i], size, w);
            float h = lines.Count * Line(size) + S2;
            if (y + h - S2 > pane.End.Y - S2 && pages[^1].Count > 0) { pages.Add([]); y = top; }
            pages[^1].Add((lines, i == 0));
            y += h;
        }
        _wordsPages = pages.Count;
        int at = _wordsPage % _wordsPages;
        if (_wordsPages > 1) PageDots(c, new Vector2(pane.End.X - S4 - _wordsPages * 16, pane.Position.Y + S3 + (Line(TMin) - 12) / 2), at, _wordsPages);
        y = top;
        foreach ((List<string> lines, bool first) in pages[at])
        {
            int size = first ? TBody : TMin;
            foreach (string line in lines) { Ui.Text(c, new Vector2(x, y), line, size, first ? Ui.Txt : Ui.Txt2, null, w); y += Line(size); }
            y += S2;
        }
    }

    /// <summary>Agents' screenshots: open BUILD as if chosen on the card (WAVE is the card's own pane now).</summary>
    public void ProbeItem(string which)
    {
        if (which != "builds" || !_items.Contains(CoreUi.Builds)) return;
        _focus = _items.IndexOf(CoreUi.Builds);
        Activate(CoreUi.Builds, true);
    }

    /// <summary>RESTART / ABANDON: what the run counts as, what's lost and kept, then CANCEL (the first focus) and the held button.</summary>
    private void PaintCard(UiCanvas c, string card, bool kb)
    {
        if (card == CoreUi.Players) { PaintLeaveCard(c, kb); return; }
        bool restart = card == CoreUi.Restart;
        var body = new List<(string Text, int Size, bool Strong)>
        {
            (!_preview.Scored ? _preview.Headline : restart ? $"Counts as abandoned. {_preview.Headline}" : $"The run ends now. {_preview.Headline}", TBody, true),
            (_preview.Breakdown, TMin, false),
        };
        if (_preview.Scored) body.Add(("Lost: the research bonus for finishing", TBody, true));
        body.Add((restart ? "Same team and characters · new seed" : "Kept: discoveries · challenge progress", TBody, false));
        CardShell(c, restart ? "RESTART RUN?" : "ABANDON RUN?", body, restart ? "Restart run" : "Abandon run", restart ? "restarting" : "abandoning", kb);
    }

    /// <summary>
    /// The continue-without card (pause-menu §9, Q-159): ↑↓ picks the player, the button needs a hold (or two presses), and
    /// at 2P+ the 2 s countdown any joined player's B cancels, the named player's too.
    /// </summary>
    private void PaintLeaveCard(UiCanvas c, bool kb)
    {
        int who = _leaveSlot;
        var body = new List<(string Text, int Size, bool Strong)>
        {
            ("Out for the rest of the run. No rejoin.", TBody, true),
            ("Their money freezes; revives skip them. Enemies keep the run's player count.", TBody, false),
        };
        bool endsRun = true;
        if (_world != null)
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
                if (q != who && _world.IsActive(q) && !_world.HasLeft(q) && !_world.IsOut(q)) endsRun = false;
        if (endsRun && _inWave) body.Add(("Everyone else is out: this ends the run.", TBody, true)); // QA G14
        CardShell(c, $"CONTINUE WITHOUT P{who + 1}?", body, $"Leave P{who + 1}", $"P{who + 1} leaves", kb, who);
    }

    /// <summary>A confirm card: title, words, CANCEL and the held button with the hazard edge, one status or hint line.</summary>
    private void CardShell(UiCanvas c, string title, List<(string Text, int Size, bool Strong)> body, string act, string doing, bool kb, int who = -1)
    {
        Scrim(c);
        _mouse.Cover();
        Ui.Probe?.Cover(c, new Rect2(0, 0, Ui.W, Ui.H)); // the menu under the card is out of play (text-fit probe)
        var r = Ui.TextScale > 1.2f ? new Rect2(260, 120, 760, 560) : new Rect2(320, 216, 640, 368);
        Rect2 b = TankModal(c, r, title);
        float x = b.Position.X, w = b.Size.X, y = b.Position.Y + S1;
        if (who >= 0)
        {
            Ui.Draw(c, Ui.Shape(who), new Vector2(x, y + (Line(TBody) - IconCard) / 2), IconCard, Ui.PlayerColor(who));
            float at = x + IconCard + S2, tw = Ui.Text(c, new Vector2(at, y), $"P{who + 1} · ↑↓ another player", TBody, Ui.Txt2, null, w - IconCard - S2), arrows = Ui.Width($"P{who + 1} · ", TBody), half = Ui.Width("↑↓", TBody) / 2;
            _mouse.Spot(new Rect2(at + arrows - S1, y, half + S1, Line(TBody)), PrevSpot);
            _mouse.Spot(new Rect2(at + arrows + half, y, tw - arrows - half, Line(TBody)), NextSpot);
            y += Line(TBody) + S2;
        }
        float hold = MathF.Max(56, HoldH), lineH = MathF.Max(32, Line(TMin) + 8), by = b.End.Y - lineH - S2 - hold;
        foreach ((string text, int size, bool strong) in body)
            foreach (string line in Ui.Wrap(text, size, w))
            {
                Ui.Text(c, new Vector2(x, y), line, size, strong ? Ui.Txt : Ui.Txt2, null, w);
                y += Line(size);
            }
        bool counting = _countLeft > 0, armed = _tapAt >= 0;
        float cancelW = MathF.Max(170, Ui.Width("CANCEL", TLabel, Ui.Bold) + 2 * (TankCap(hold) + S2));
        var cancel = new Rect2(x, by, cancelW, hold);
        var button = new Rect2(x + cancelW + S3, by, w - cancelW - S3, hold);
        TankRow(c, cancel, "CANCEL", focus: _cardFocus == 0 && !counting);
        if (!counting) { _mouse.Spot(cancel, CancelSpot); _mouse.Spot(button, ActSpot); }
        // The hold belongs to the device that started it; one tap shows half (press twice, §18.3).
        float p = counting ? 1f : _holdBy is DeviceId h && _edges.TryGetValue(h, out MenuEdges? e) ? Math.Min(1f, e.HeldFor(Btn.A) / MenuEdges.HoldSeconds) : 0f;
        HoldButton(c, button, act, p, armed && !counting, true, _cardFocus == 1 || counting, kb, glass: true);
        if (!counting) MoverShape(c, _cardFocus == 0 ? cancel : button);
        float sy = b.End.Y - lineH;
        if (counting)
        {
            float tx = x;
            if (_countBy >= 0) { Ui.Draw(c, Ui.Shape(_countBy), new Vector2(tx, sy + (lineH - IconMin) / 2), IconMin, Ui.PlayerColor(_countBy)); tx += IconMin + S2; }
            Ui.TextMid(c, new Vector2(tx, sy), lineH, $"P{_countBy + 1}: {doing} in {Math.Ceiling(_countLeft):0} · {(kb ? "Bksp" : "Ⓑ")} cancels", TMin, Ui.Txt, Ui.Bold, x + w - tx);
            if (kb) _mouse.Key(new Rect2(x, sy, w, lineH), "B");
        }
        else if (_cardFocus == 1) Ui.TextMid(c, new Vector2(x, sy), lineH, armed ? "Press it again now." : "Hold it, or press it twice.", TMin, Ui.Txt2, null, w);
        else HintBar(c, new Rect2(x, sy, w, lineH), [("◀▶", "Choose"), ("A", "Select"), ("B", "Back")], kb);
    }
}
