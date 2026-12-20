using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>What the pause menu asks Main to do this frame.</summary>
public enum PauseAction { None, Abandon, Restart, Help, Settings, Builds, Leave, Note }

/// <summary>
/// The in-run pause menu (`docs/design/ui/pause-menu.md`). Any joined, connected player's Start / Esc opens it in waves
/// and the break; the whole game stops (Main stops stepping the sim, freezes UI timers and presentation). One shared
/// focus that any joined player drives (Q-130). Resuming in a wave runs a 1 s READY count first (Q-131); in the break the
/// menu just closes. RESTART / ABANDON open a confirm card (§6) whose destructive button needs a hold (or two presses);
/// at 2P+ that starts a 2 s countdown any joined player's B cancels (Q-133). The disconnect overlay draws on top.
/// </summary>
public sealed class PauseMenu
{
    public const double ReadySeconds = 1.0, CountdownSeconds = 2.0;
    // The items are rows in presentation/pause.json (design-system §9 lists as data, N1 Issue 21): their IDs are actions
    // (action/resume, action/builds, …) or screens (screen/help, screen/settings), with shownWhen conditions (cond/in-wave,
    // cond/multiplayer). This replaces the Item enum; a row nothing answers is skipped and reported.
    private static RowDef Row(string id) => UiHost.PauseRows.Get(id) ?? new RowDef(id, 0, id, "", "", "", false);
    private readonly FlagView _rowView = new();

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly Dictionary<DeviceId, MenuEdges> _edges = new();
    private readonly List<string> _items = [];
    private bool _inWave;
    private List<string> _waveWords = [];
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

    /// <summary>The player who chose NOTE (their device answers the card).</summary>
    public int ActingSlot => _mover;

    /// <summary>The player to continue without, when <see cref="Take"/> returned <see cref="PauseAction.Leave"/>.</summary>
    public int LeaveSlot { get; private set; } = -1;

    public PauseMenu(Node parent)
    {
        _layer = new CanvasLayer { Layer = 5, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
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
        foreach ((DeviceId d, _) in devices)
        {
            if (!_edges.TryGetValue(d, out MenuEdges? e)) _edges[d] = e = new MenuEdges(); // new: primed, so a held Start waits
            if (overlayUp) e.Reset(); // nothing counts under the overlay; held buttons must be released after it
            else e.Update(MenuButtons.Read(d, keyboardSuppressed), (float)delta);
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
        if (_sub == CoreUi.Wave)
        {
            // WAVE: B back to the card, Start / Esc resumes (any joined player).
            foreach ((DeviceId d, _) in devices)
            {
                if (_edges[d].Pressed(Btn.Start)) { _last = d; Close(inWave); break; }
                if (_edges[d].Pressed(Btn.B)) { _last = d; _focus = _items.IndexOf(CoreUi.Wave); _sub = null; break; }
            }
            Redraw();
            return Holding;
        }
        if (_sub != null) { Redraw(); return Holding; }
        if (_confirm != null) UpdateCard(delta, devices, inWave);
        else UpdateRoot(devices, inWave);
        Redraw();
        return Holding;
    }

    private void UpdateRoot(List<(DeviceId Device, int Slot)> devices, bool inWave)
    {
        // The first device with input this frame acts; the rest of this frame's input is dropped (§18.2).
        foreach ((DeviceId d, int slot) in devices)
        {
            MenuEdges e = _edges[d];
            int dy = e.StepY;
            bool a = e.Pressed(Btn.A), back = e.Pressed(Btn.B) || e.Pressed(Btn.Start), view = e.Pressed(Btn.View);
            if (dy == 0 && !a && !back && !view) continue;
            _last = d;
            _mover = slot;
            if (view) ToggleTips(d, slot);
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
            case CoreUi.Wave: _sub = item; break;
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

    /// <summary>The root items: WAVE only in a wave (the rest close up, §2).</summary>
    private void Items(World w)
    {
        _items.Clear();
        // WAVE only in a wave; NOTE only with playtest tools on; PLAYERS hidden in solo (M5 Issue 8, pause-menu §9, Q-159).
        _rowView.Set(RowConds.InWave, _inWave && w.Wave != null).Set(RowConds.Multiplayer, w.Setup.PlayerCount > 1)
            .Set(RowConds.NotesEnabled, NotesEnabled);
        _items.AddRange(UiHost.PauseRows.Shown(UiHost.Registry.RowConditions, _rowView).Select(r => r.Id));
        _waveWords = ObjectiveHud.WaveWords(w);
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
        _inWave = w.Wave != null;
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
        if (!Holding || (_sub != null && _sub != CoreUi.Wave)) return;
        if (!_open)
        {
            // READY (Q-131): the dim fades 60% → 0 over 1 s.
            Dim(c, 0.6f * (float)(_readyLeft / ReadySeconds));
            Ui.Text(c, new Vector2(0, 360), "READY", 49, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
            return;
        }
        Dim(c, 0.6f);
        bool big = Ui.TextScale > 1.05f; // the 130% layout (§2)
        float x0 = big ? 280 : 360, x1 = big ? 1000 : 920, y0 = big ? 40 : 80, y1 = big ? 760 : 720;
        float titleY = big ? 64 : 104, runY = big ? 124 : 156, ruleY = big ? 164 : 192, itemY = big ? 176 : 208;
        float itemH = big ? 64 : 52, pitch = big ? 72 : 60, helpY = big ? 684 : 636, hintY = big ? 724 : 672;
        if (_items.Count >= 8) // pause-menu §9: 8 items (a 2P+ wave with PLAYERS) pack tighter, the card grows
        {
            if (big) (y0, y1, titleY, runY, ruleY, itemY, itemH, pitch, helpY, hintY) = (24, 776, 48, 104, 144, 156, 60, 66, 690, 730);
            else (y1, itemH, pitch, helpY, hintY) = (744, 50, 56, 664, 700);
        }
        // Rows are data (pause.json), so more can show than the packed card holds (9 with the playtest NOTE row in a 2P+
        // wave): the pitch shrinks to keep every row above the help line.
        if (_items.Count > 0 && itemY + _items.Count * pitch > helpY - 8)
        {
            pitch = MathF.Floor((helpY - 8 - itemY) / _items.Count);
            itemH = pitch - 6;
        }
        float left = x0 + 32, right = x1 - 32;
        bool kb = _last is { Kind: DeviceKind.KeyboardMouse };
        Color frame = _opener >= 0 && _reason.Length == 0 ? Ui.PlayerColor(_opener) : Ui.Txt2;
        Ui.Box(c, new Rect2(x0, y0, x1 - x0, y1 - y0), Ui.ModalBg with { A = 0.96f }, frame, 3, 8);

        // Title row: PAUSED + who (shape, colour, word) or the auto-pause reason in the right slot.
        Ui.Text(c, new Vector2(left, titleY), "PAUSED", 36, Ui.Txt, Ui.Bold);
        if (_reason.Length > 0) Ui.Text(c, new Vector2(left + 180, titleY + 6), _reason, 26, Ui.Txt2, null, right - left - 180, HorizontalAlignment.Right);
        else if (_opener >= 0)
        {
            string who = $"by P{_opener + 1}";
            float w = Ui.Width(who, 26);
            Ui.Text(c, new Vector2(right - w, titleY + 6), who, 26, Ui.PlayerColor(_opener));
            Ui.Draw(c, Ui.Shape(_opener), new Vector2(right - w - 30, titleY + 10), 22, Ui.PlayerColor(_opener));
        }
        Ui.Text(c, new Vector2(left, runY), _runLine, 22, Ui.Txt2, null, right - left);
        c.DrawLine(new Vector2(left, ruleY), new Vector2(right, ruleY), Ui.Rule, 1);

        if (_sub == CoreUi.Wave)
        {
            PaintWave(c, left, right, itemY, helpY, hintY, kb);
            return;
        }
        string? blocked = RestartBlocked?.Invoke();
        for (int i = 0; i < _items.Count; i++)
        {
            var r = new Rect2(left, itemY + i * pitch, right - left, itemH);
            bool on = i == _focus && _confirm == null;
            bool off = _items[i] == CoreUi.Restart && blocked != null;
            if (on)
            {
                Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
                Ui.TextMid(c, new Vector2(r.Position.X + 16, r.Position.Y), itemH, "▸", 30, Ui.Txt, Ui.Bold);
                if (_mover >= 0) Ui.Draw(c, Ui.Shape(_mover), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(_mover));
            }
            Ui.TextMid(c, new Vector2(r.Position.X + 52, r.Position.Y), itemH, Row(_items[i]).Label, 30, off ? Ui.Off : on ? Ui.Txt : Ui.Txt2, Ui.Bold, r.Size.X - 68);
        }
        string focused = _items[_focus];
        string help = _confirm == null && _time < _tipsNoteUntil ? _tipsNote
            : focused == CoreUi.Restart && blocked != null ? blocked + ": use ABANDON instead" : Row(focused).Help;
        Ui.Text(c, new Vector2(left, helpY), help, 24, Ui.Txt2, null, right - left);
        if (_confirm is string card)
        {
            Ui.Hints(c, new Vector2(left, hintY), 32, _countLeft > 0 ? [("B", "Cancel")] : [("◀▶", "Choose"), ("A", "Select"), ("B", "Back")], kb, 24, right);
            PaintCard(c, card, kb);
        }
        else Ui.Hints(c, new Vector2(left, hintY), 32, [("A", "Select"), ("B", "Resume"), ("↑↓", "Move"), ("View", "Tips")], kb, 24, right);
    }

    /// <summary>WAVE (§2, ui-ux §11.5): the objective and its limits in words, in place of the items.</summary>
    private void PaintWave(UiCanvas c, float left, float right, float top, float helpY, float hintY, bool kb)
    {
        float y = top;
        Ui.Text(c, new Vector2(left, y), "WAVE", 30, Ui.Txt, Ui.Bold);
        y += Ui.LineH(30) + 8;
        for (int i = 0; i < _waveWords.Count && y < helpY - Ui.LineH(26); i++)
            foreach (string line in Ui.Wrap(_waveWords[i], 26, right - left, 3))
            {
                if (y >= helpY - Ui.LineH(26)) break;
                Ui.Text(c, new Vector2(left, y), line, 26, i == 0 ? Ui.Txt : Ui.Txt2, null, right - left);
                y += Ui.LineH(26) + 4;
            }
        Ui.Hints(c, new Vector2(left, hintY), 32, [("B", "Back"), ("Start", "Resume")], kb, 24, right);
    }

    /// <summary>Agents' screenshots: open BUILDS or WAVE as if chosen on the card.</summary>
    public void ProbeItem(string which)
    {
        string item = which == "builds" ? CoreUi.Builds : CoreUi.Wave;
        if (!_items.Contains(item)) return;
        _focus = _items.IndexOf(item);
        Activate(item, true);
    }

    private void PaintCard(UiCanvas c, string card, bool kb)
    {
        if (card == CoreUi.Players) { PaintLeaveCard(c, kb); return; }
        bool restart = card == CoreUi.Restart;
        Dim(c, 0.5f); // the pause card stays behind, dimmed
        bool big = Ui.TextScale > 1.05f;
        float x0 = big ? 240 : 320, x1 = big ? 1040 : 960, y0 = big ? 176 : 216, y1 = big ? 640 : 584;
        float left = x0 + 32, right = x1 - 32, w = right - left;
        float s = big ? 1.25f : 1f; // vertical spacing grows with the text
        Ui.Box(c, new Rect2(x0, y0, x1 - x0, y1 - y0), Ui.ModalBg, Ui.Off, 3, 8);
        Ui.Text(c, new Vector2(left, y0 + 24), restart ? "RESTART RUN?" : "ABANDON RUN?", 36, Ui.Txt, Ui.Bold);
        float y = y0 + 76 * s;
        string lineA = !_preview.Scored ? _preview.Headline : restart ? $"Counts as abandoned. {_preview.Headline}" : $"The run ends now. {_preview.Headline}";
        Ui.Text(c, new Vector2(left, y), lineA, 26, Ui.Txt, null, w);
        y += 36 * s;
        foreach (string line in Ui.Wrap(_preview.Breakdown, 22, w, 2)) { Ui.Text(c, new Vector2(left, y), line, 22, Ui.Txt2, null, w); y += 28 * s; }
        y = y0 + 176 * s;
        if (_preview.Scored) Ui.Text(c, new Vector2(left, y), "Lost: outcome bonus · lost-run floor", 26, Ui.Txt, null, w);
        Ui.Text(c, new Vector2(left, y + 34 * s), restart ? "Same team and characters · new seed" : "Kept: discoveries · challenge progress", 26, Ui.Txt2, null, w);

        float by = y1 - 112 * s, bh = 56 * s, bw = (w - 24) / 2;
        var cancel = new Rect2(left, by, bw, bh);
        var act = new Rect2(left + bw + 24, by, bw, bh);
        bool counting = _countLeft > 0;
        for (int i = 0; i < 2; i++)
        {
            Rect2 r = i == 0 ? cancel : act;
            bool on = _cardFocus == i;
            Ui.Box(c, r, Ui.Card, on ? Ui.Txt : Ui.CardLine, on ? 2 : 1, 6);
            if (on && _mover >= 0) Ui.Draw(c, Ui.Shape(_mover), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(_mover));
            float x = r.Position.X + 16;
            if (on) { Ui.TextMid(c, new Vector2(x, r.Position.Y), bh, "▸", 26, Ui.Txt, Ui.Bold); x += Ui.Width("▸", 26, Ui.Bold) + 10; } // grows with the text size
            if (i == 1) x += Ui.Button(c, new Vector2(x, r.Position.Y + (bh - 30) / 2), "A", kb, 24) + 8;
            Ui.TextMid(c, new Vector2(x, r.Position.Y), bh, i == 0 ? "CANCEL" : restart ? "RESTART" : "ABANDON", 26, on ? Ui.Txt : Ui.Txt2, Ui.Bold, r.End.X - x - 40);
            if (i == 1)
            {
                // The hold ring (§18.3): the holding device's progress, or half after one tap (press-twice).
                float p = _holdBy is DeviceId h && _edges.TryGetValue(h, out MenuEdges? e) ? Math.Min(1f, e.HeldFor(Btn.A) / MenuEdges.HoldSeconds) : 0f;
                if (_tapAt >= 0) p = Math.Max(p, 0.5f);
                if (counting) p = 1f;
                var centre = new Vector2(r.End.X - 24, r.Position.Y + bh / 2);
                c.DrawArc(centre, 10, 0, Mathf.Tau, 24, Ui.CardLine, 3);
                if (p > 0) c.DrawArc(centre, 10, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * p, 24, Ui.Txt, 3);
            }
        }
        string status;
        if (counting) status = $"P{_countBy + 1}: {(restart ? "restarting" : "abandoning")} in {Math.Ceiling(_countLeft):0} · B cancels";
        else if (_cardFocus == 0) status = "Back to the pause menu.";
        else if (_tapAt >= 0) status = $"Press A again to {(restart ? "restart" : "abandon")}";
        else status = "Hold A, or press A twice.";
        float sy = y1 - 44 * s;
        if (counting && _countBy >= 0)
        {
            Ui.Draw(c, Ui.Shape(_countBy), new Vector2(left, sy + 4), 22, Ui.PlayerColor(_countBy));
            Ui.Text(c, new Vector2(left + 30, sy), status, 26, Ui.Txt, Ui.Bold, w - 30);
        }
        else Ui.Text(c, new Vector2(left, sy), status, 24, Ui.Txt2, null, w);
    }

    /// <summary>
    /// The continue-without card (pause-menu §9 greybox, Q-159): ↑↓ picks the player, the button needs a hold (or two
    /// presses), and at 2P+ the 2 s countdown any joined player's B cancels, the named player's too.
    /// </summary>
    private void PaintLeaveCard(UiCanvas c, bool kb)
    {
        Dim(c, 0.5f);
        float x0 = 320, x1 = 960, y0 = 216, y1 = 584, left = x0 + 32, right = x1 - 32, w = right - left;
        Ui.Box(c, new Rect2(x0, y0, x1 - x0, y1 - y0), Ui.ModalBg, Ui.Off, 3, 8);
        int who = _leaveSlot;
        Ui.Text(c, new Vector2(left, y0 + 24), $"CONTINUE WITHOUT P{who + 1}?", 36, Ui.Txt, Ui.Bold, w);
        float y = y0 + 84;
        Ui.Draw(c, Ui.Shape(who), new Vector2(left, y + 2), 26, Ui.PlayerColor(who));
        Ui.Text(c, new Vector2(left + 36, y), $"P{who + 1} · ↑↓ to pick another player", 24, Ui.Txt2, null, w - 36);
        y += 44;
        string[] lines =
        [
            "Out for the rest of the run. No rejoin.",
            "Their money freezes; revives skip them.",
            "Enemies keep the run's player count.",
        ];
        foreach (string line in lines) { Ui.Text(c, new Vector2(left, y), line, 24, Ui.Txt, null, w); y += 32; }
        bool endsRun = true;
        if (_world != null)
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
                if (q != who && _world.IsActive(q) && !_world.HasLeft(q) && !_world.IsOut(q)) endsRun = false;
        if (endsRun && _inWave) Ui.Text(c, new Vector2(left, y + 4), "Everyone else is out: this ends the run.", 24, Ui.Txt, Ui.Bold, w); // QA G14
        float by = y1 - 112, bh = 56, bw = (w - 24) / 2;
        bool counting = _countLeft > 0;
        for (int i = 0; i < 2; i++)
        {
            var r = new Rect2(left + i * (bw + 24), by, bw, bh);
            bool on = _cardFocus == i;
            Ui.Box(c, r, Ui.Card, on ? Ui.Txt : Ui.CardLine, on ? 2 : 1, 6);
            float x = r.Position.X + 16;
            if (on) { Ui.TextMid(c, new Vector2(x, r.Position.Y), bh, "▸", 26, Ui.Txt, Ui.Bold); x += Ui.Width("▸", 26, Ui.Bold) + 10; }
            if (i == 1) x += Ui.Button(c, new Vector2(x, r.Position.Y + (bh - 30) / 2), "A", kb, 24) + 8;
            Ui.TextMid(c, new Vector2(x, r.Position.Y), bh, i == 0 ? "CANCEL" : "LEAVE", 26, on ? Ui.Txt : Ui.Txt2, Ui.Bold, r.End.X - x - 40);
            if (i == 1)
            {
                float p = _holdBy is DeviceId h && _edges.TryGetValue(h, out MenuEdges? e) ? Math.Min(1f, e.HeldFor(Btn.A) / MenuEdges.HoldSeconds) : 0f;
                if (_tapAt >= 0) p = Math.Max(p, 0.5f);
                if (counting) p = 1f;
                var centre = new Vector2(r.End.X - 24, r.Position.Y + bh / 2);
                c.DrawArc(centre, 10, 0, Mathf.Tau, 24, Ui.CardLine, 3);
                if (p > 0) c.DrawArc(centre, 10, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * p, 24, Ui.Txt, 3);
            }
        }
        string status = counting ? $"P{_countBy + 1}: P{who + 1} leaves in {Math.Ceiling(_countLeft):0} · B cancels"
            : _cardFocus == 0 ? "Back to the pause menu." : _tapAt >= 0 ? "Press A again to continue without them" : "Hold A, or press A twice.";
        Ui.Text(c, new Vector2(left, y1 - 44), status, 24, counting ? Ui.Txt : Ui.Txt2, counting ? Ui.Bold : null, w);
    }
}
