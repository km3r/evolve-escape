using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// Character select and player join on one screen (ui-ux.md §6, Approved 2026-11-06; Q-089 shared roster, Q-090 the
/// run starts itself). Free devices join with A / Enter; each joined player browses the shared roster with their own
/// corner bracket, readies with A, and the run launches after a cancelable countdown that names the difficulty.
/// Leaving is a 0.6 s hold of B; later players move down a slot at once (the colour you see is the colour you play).
/// </summary>
public sealed class SelectScreen
{
    private enum Modal { None, Details, Controls }
    private const float LeaveSeconds = 0.6f;

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly SelectState _state;
    private readonly SlotRouter _router;
    private readonly ContentSet _content;
    private readonly Evolve.Core.Profile.ProfileData _profile;
    private readonly MenuEdges[] _edges = [new(), new(), new(), new()];
    private readonly Dictionary<DeviceId, MenuEdges> _free = new();
    private readonly DeviceId?[] _devices = new DeviceId?[SimConstants.MaxPlayers];
    private readonly Modal[] _modal = new Modal[SimConstants.MaxPlayers];
    private readonly int[] _page = new int[SimConstants.MaxPlayers];
    private readonly Queue<string>[] _script = [new(), new(), new(), new()];
    private readonly double[] _scriptWait = new double[SimConstants.MaxPlayers];
    private int _setupBy = -1, _setupField = 1;
    private string _toast = "";
    private double _toastUntil, _time;

    /// <param name="profile">The player profile: locked characters and their unlock conditions (M4 Issue 6); null = start rules only.</param>
    public SelectScreen(Node parent, ContentSet content, SlotRouter router, Evolve.Core.Profile.ProfileData? profile = null)
    {
        _content = content;
        _profile = profile ?? new Evolve.Core.Profile.ProfileData();
        _router = router;
        _router.CompactOnLeave = true;
        // Select owns the router's slots while it is open: a slot nobody joined here (a stale join from an earlier screen)
        // would make SlotOf(device) >= 0, so that device could never join.
        if (_router.Phase == RouterPhase.Joining && _router.JoinedCount > 0) _router.EndRun();
        _state = new SelectState(content, Evolve.Core.Profile.UnlockRules.Available(content, _profile).Where(id => content.HasCharacter(id)));
        _new.UnionWith(_profile.NewUnlocks.Where(content.HasCharacter));
        _layer = new CanvasLayer { Layer = 4 };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
        // A click that is still held from the menu (PLAY / Launch by mouse) must be released before it counts here.
        if (DisplayServer.GetName() != "headless") _mouseDown = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsMouseButtonPressed(MouseButton.Right);
    }

    public SelectState State => _state;

    /// <summary>A NEW subject was hovered by a bracket: the client clears it in the profile (M4 Issue 7).</summary>
    public Action<string> Seen { get; set; } = _ => { };

    private readonly HashSet<string> _new = new(StringComparer.Ordinal);

    /// <summary>Run setup › Main menu was held, or the last joined player left (ui-ux §6.5, §18.1): the client closes select and opens the main menu.</summary>
    public bool MainMenuChosen { get; private set; }

    /// <summary>A line under the title, e.g. "PLAYTEST · Warden Unit" for a playtest scenario (ui-ux §18.10).</summary>
    public string? Banner { get; set; }

    /// <summary>Keyboard suppressed (debug console open): the keyboard player's keys don't count (R19).</summary>
    public bool KeyboardSuppressed { get; set; }

    public void Close() => _layer.QueueFree();

    /// <summary>Join a device as the next player (agents: virtual pads for screenshots; the client: a real A / Enter).</summary>
    public int Join(DeviceId device)
    {
        if (_router.SlotOf(device) >= 0) return _router.SlotOf(device);
        int slot = _state.Join();
        if (slot < 0) { Toast(_state.Notice ?? "4 players max"); return -1; }
        if (!_router.TryJoin(device)) { _state.Leave(slot); return -1; }
        _devices[slot] = device;
        _edges[slot].Reset(); // the press that joined doesn't also ready (§6.6)
        _modal[slot] = Modal.None;
        Toast($"P{slot + 1} joined");
        return slot;
    }

    public void Script(int slot, string keys)
    {
        foreach (string k in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries)) _script[slot].Enqueue(k);
    }

    /// <summary>Per frame. Returns true when the run should start (the picks are in <see cref="SelectState.Picks"/>).</summary>
    public bool Update(double delta, IEnumerable<DeviceId> devices)
    {
        _time += delta;
        Reconcile();
        // Free devices: A / Enter joins (B, X, Y, Start do nothing for an unjoined device).
        foreach (DeviceId d in devices)
        {
            if (_router.SlotOf(d) >= 0) continue;
            if (!_free.TryGetValue(d, out MenuEdges? e)) _free[d] = e = new MenuEdges();
            e.Update(MenuButtons.Read(d, KeyboardSuppressed), (float)delta);
            if (e.Pressed(Btn.A)) Join(d);
        }
        MouseInput();
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
        {
            if (!_state.IsJoined(s) || _devices[s] is not DeviceId d) continue;
            RunScript(s, delta);
            _edges[s].Update(MenuButtons.Read(d, KeyboardSuppressed), (float)delta);
            if (Handle(s)) return false; // the slot left; indices moved
            if (MainMenuChosen) return false;
        }
        if (_state.Notice != null) { Toast(_state.Notice); _state.Notice = null; }
        // NEW (§20.1, M4 Issue 7): a just-unlocked subject keeps its chip until a bracket hovers it.
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
            if (_state.IsJoined(s) && _state.Shown(s) is CharacterDef shown && _new.Remove(shown.Id)) Seen(shown.Id);
        _canvas.QueueRedraw();
        return _state.Tick((float)delta);
    }

    // ------------------------------------------------------------------ mouse (ui-ux §6.6; BUG-0009)

    private const float MouseSlop = 8f;
    private Vector2 _mouseFrom = new(-1, -1);
    private bool _mouseDown;

    /// <summary>
    /// The keyboard/mouse device's mouse: a left click joins it (as Enter does); once joined, hovering a roster tile moves
    /// its bracket, a click on a tile readies (as Enter), a right-click opens Controls (as L). Clicks elsewhere do nothing.
    /// Presses are injected into that slot's edges, so they follow the same rules as keys.
    /// </summary>
    private void MouseInput()
    {
        Vector2 m;
        bool left, right;
        if (_fakeMouse is { } f) (m, left, right) = f; // the self-test's mouse
        else
        {
            if (DisplayServer.GetName() == "headless" || KeyboardSuppressed) return;
            m = _canvas.ToDesign(_canvas.GetViewport().GetMousePosition());
            left = Input.IsMouseButtonPressed(MouseButton.Left);
            right = Input.IsMouseButtonPressed(MouseButton.Right);
        }
        bool click = left && !_mouseDown, rclick = right && !_mouseDown;
        _mouseDown = left || right;
        bool moved = _mouseFrom.X >= 0 && m.DistanceTo(_mouseFrom) >= MouseSlop;
        if (_mouseFrom.X < 0 || moved) _mouseFrom = m; // the first frame only notes where it is
        int slot = _router.SlotOf(DeviceId.KeyboardMouse);
        if (slot < 0 || !_state.IsJoined(slot))
        {
            if (click) Join(DeviceId.KeyboardMouse);
            return;
        }
        if ((moved || click || rclick) && _fakeMouse == null) Input.MouseMode = Input.MouseModeEnum.Visible;
        int tile = TileAt(m);
        bool free = _modal[slot] == Modal.None && _setupBy != slot && !_state.IsReady(slot);
        if (tile >= 0 && free && (moved || click) && _state.Cursor(slot) != tile)
            for (int k = 0; k < _state.Entries && _state.Cursor(slot) != tile; k++) _state.Move(slot, _state.Cursor(slot) < tile ? +1 : -1);
        if (click && tile >= 0) _edges[slot].Inject(Btn.A);
        else if (rclick && (tile >= 0 || ColumnRect(slot).HasPoint(m))) _edges[slot].Inject(Btn.X);
    }

    private (Vector2 At, bool Left, bool Right)? _fakeMouse;

    /// <summary>Self-test: the mouse is here with these buttons held (design pixels) from now on, instead of the real one.</summary>
    public void FakeMouse(Vector2 at, bool left = false, bool right = false) => _fakeMouse = (at, left, right);

    /// <summary>The centre of a roster tile in design pixels (self-test).</summary>
    public Vector2 TileCentre(int i) => TileRect(i).GetCenter();

    private Rect2 TileRect(int i)
    {
        int n = _state.Entries;
        float total = n * Tile + (n - 1) * TileGap, x0 = 640 - total / 2;
        return new Rect2(x0 + i * (Tile + TileGap), RosterY, Tile, Tile);
    }

    private int TileAt(Vector2 m)
    {
        for (int i = 0; i < _state.Entries; i++) if (TileRect(i).HasPoint(m)) return i;
        return -1;
    }

    private static Rect2 ColumnRect(int s) => new(ColumnX[s], ColumnY, ColumnW, ColumnH);

    /// <summary>Keep the slot → device map in step with the router (a pad unplugged while joining leaves at once).</summary>
    private void Reconcile()
    {
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
        {
            if (!_state.IsJoined(s)) continue;
            if (_router.DeviceInSlot(s) == _devices[s]) continue;
            // The device in slot s is gone (the router compacted): the same slot leaves here.
            Toast($"P{s + 1}'s controller disconnected");
            Shift(s);
            _state.Leave(s);
            s--;
        }
    }

    private void Shift(int s)
    {
        for (int p = s; p < SimConstants.MaxPlayers - 1; p++)
        {
            _devices[p] = _devices[p + 1];
            _modal[p] = _modal[p + 1];
            _page[p] = _page[p + 1];
        }
        _devices[^1] = null;
        _modal[^1] = Modal.None;
        for (int p = s; p < SimConstants.MaxPlayers; p++) _edges[p].Reset();
        if (_setupBy == s) _setupBy = -1;
        else if (_setupBy > s) _setupBy--;
    }

    private void RunScript(int s, double dt)
    {
        if (_script[s].Count == 0) return;
        if (_scriptWait[s] > 0) { _scriptWait[s] -= dt; return; }
        string k = _script[s].Dequeue();
        if (k.StartsWith("wait:", StringComparison.Ordinal)) { _scriptWait[s] = double.Parse(k[5..], CultureInfo.InvariantCulture); return; }
        bool hold = k.StartsWith("hold:", StringComparison.Ordinal);
        Btn b = (hold ? k[5..] : k).ToLowerInvariant() switch
        {
            "up" => Btn.Up, "down" => Btn.Down, "left" => Btn.Left, "right" => Btn.Right, "a" => Btn.A, "b" => Btn.B,
            "x" => Btn.X, "y" => Btn.Y, "lb" => Btn.LB, "rb" => Btn.RB, "view" => Btn.View, _ => Btn.Start,
        };
        if (hold) _edges[s].InjectHold(b);
        else _edges[s].Inject(b);
        _scriptWait[s] = 0.15;
    }

    /// <summary>Returns true when the slot left (the caller stops iterating this frame).</summary>
    private bool Handle(int s)
    {
        MenuEdges e = _edges[s];
        if (_setupBy == s)
        {
            if (e.Pressed(Btn.B) || e.Pressed(Btn.Start)) _setupBy = -1;
            if (e.Pressed(Btn.LB) || e.Pressed(Btn.Left) && _setupField == 0) _setupField = Math.Max(0, _setupField - 1);
            if (e.Pressed(Btn.RB)) _setupField = Math.Min(2, _setupField + 1);
            if (_setupField == 1 && e.StepX != 0) _state.StepDifficulty(e.StepX, s); // the toast comes from the state's notice
            if (_setupField == 0 && e.HeldFor(Btn.A) >= MenuEdges.HoldSeconds) MainMenuChosen = true;
            return false;
        }
        if (_modal[s] != Modal.None)
        {
            if (e.Pressed(Btn.B) || (e.Pressed(Btn.Y) && _modal[s] == Modal.Details) || (e.Pressed(Btn.X) && _modal[s] == Modal.Controls)) _modal[s] = Modal.None;
            if (e.Pressed(Btn.LB)) _page[s] = Math.Max(0, _page[s] - 1);
            if (e.Pressed(Btn.RB)) _page[s]++;
            return false;
        }
        if (e.Pressed(Btn.Start))
        {
            if (_setupBy >= 0 && _setupBy != s) Toast($"P{_setupBy + 1} is editing");
            else { _setupBy = s; _setupField = 1; }
            return false;
        }
        if (e.StepX != 0) _state.Move(s, e.StepX);
        if (e.Pressed(Btn.Y)) { _modal[s] = Modal.Details; _page[s] = 0; }
        else if (e.Pressed(Btn.X)) { _modal[s] = Modal.Controls; _page[s] = 0; }
        else if (e.Pressed(Btn.View)) SetTips(_devices[s], !TipsOn(_devices[s])); // round 3: this player's break tips
        else if (e.Pressed(Btn.A))
        {
            if (_state.IsReady(s)) _state.SkipCountdown();
            else if (_state.Confirm(s) is { Ok: false } r) Toast(r.Reason == "Locked" ? $"Locked · {Key(s, "Y")} for how to unlock" : r.Reason ?? "");
        }
        else if (e.Pressed(Btn.B) && _state.IsReady(s)) _state.Back(s);
        else if (!_state.IsReady(s) && e.HeldFor(Btn.B) >= LeaveSeconds)
        {
            if (_devices[s] is DeviceId d) _router.Leave(d); // compacts the router's slots too
            int left = s;
            Shift(left);
            _state.Leave(left);
            if (_state.Players == 0) MainMenuChosen = true; // the last player left: back to the main menu (§18.1)
            return true;
        }
        return false;
    }

    /// <summary>Run setup's help line for the difficulty (ui-ux §20.2): display · description · research × (hidden at ×1). All data.</summary>
    private string DifficultyHelp()
    {
        if (_state.CurrentDifficulty is not DifficultyDef d) return "One team difficulty.";
        string research = d.ResearchMultiplier != 1f ? $" · research ×{d.ResearchMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}" : "";
        return $"{d.Display} · {d.Description}{research}";
    }

    private void Toast(string text)
    {
        _toast = text;
        _toastUntil = _time + 2.0;
    }

    private string Key(int s, string pad) => Ui.IsKeyboard(_devices[s]) ? Ui.KeyName(pad) : pad;

    // ================================================================== drawing

    private static readonly float[] ColumnX = [38, 341, 644, 947];
    private const float ColumnY = 320, ColumnW = 295, ColumnH = 456, Tile = 120, TileGap = 12, RosterY = 132;

    private void Paint(UiCanvas c)
    {
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.Surface0);
        // A soft vignette so the screen isn't flat black (no texture needed).
        for (int i = 0; i < 6; i++) c.DrawCircle(new Vector2(640, 80), 900 - i * 120, Ui.Glow);
        TopStrip(c);
        Roster(c);
        for (int s = 0; s < SimConstants.MaxPlayers; s++) Column(c, s);
        if (_time < _toastUntil)
        {
            float w = Ui.Width(_toast, 24) + 32;
            var r = new Rect2(640 - w / 2, 268, w, 40);
            Ui.Box(c, r, Ui.Tooltip, Ui.Txt2, 1, 5);
            Ui.TextMid(c, r.Position + new Vector2(16, 0), 40, _toast, 24, Ui.Txt);
        }
    }

    private void TopStrip(CanvasItem c)
    {
        Ui.Text(c, new Vector2(38, 26), "SELECT SUBJECTS", 36, Ui.Txt, Ui.Bold);
        // Centre: the ready list, then who we wait on or the launch countdown (names the difficulty, Q-090).
        float x = 440;
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
        {
            if (!_state.IsJoined(s)) continue;
            Ui.Draw(c, Ui.Shape(s), new Vector2(x, 38), 22, Ui.PlayerColor(s));
            x += 26;
            if (_state.IsReady(s)) Ui.Draw(c, G.Check, new Vector2(x, 38), 22, Ui.Txt);
            else Ui.Frame(c, new Rect2(x + 2, 40, 18, 18), Ui.Txt2, 2f, 2); // not ready: a hollow square, not "…" (read as cut-off text; §19.6)
            x += 34;
        }
        string mid;
        if (_state.Players == 0) mid = "press A or Enter to join";
        else if (_state.Launching) mid = $"Starting on {_state.Difficulty} in {MathF.Ceiling(_state.Countdown):0} · {(_state.Players == 1 ? "A now · " : "")}B cancels";
        else mid = "waiting on " + string.Join(" ", Enumerable.Range(0, 4).Where(s => _state.IsJoined(s) && !_state.IsReady(s)).Select(s => $"P{s + 1}")); // shortened below if the room is short
        string arrowL = _state.CanStepDifficulty(-1) ? "◀" : "  ", arrowR = _state.CanStepDifficulty(+1) ? "▶" : "  "; // the ends: no arrow (no wrap)
        string[] fields = ["Main menu (hold A)", $"Difficulty {arrowL} ◈ {_state.Difficulty} {arrowR}", "Ascension ◀ 0 ▶"];
        float setupW = fields.Sum(f => Ui.Width(f, 20) + 22) + 10;
        // The run bar (right) yields its room to the countdown, which names the difficulty itself (Q-090). A fixed
        // right edge cut "Starting on NORMAL in 3 · B cancels" to "Starting on NORMAL…" at 4P (playtest 2026-11-13).
        string runBar = $"◈ {_state.Difficulty} · Run setup";
        bool showRunBar = _setupBy < 0 && !_state.Launching;
        float right = _setupBy >= 0 ? 1242 - setupW : showRunBar ? 1242 - Ui.Width(runBar, 26) : 1242;
        float midMax = right - x - 36;
        if (!_state.Launching && _state.Players > 0)
        {
            // The ready boxes beside the shapes already say who; the words shorten instead of trimming (playtest 2026-11-16 F5).
            int left = mid.Split(' ').Length - 2;
            mid = Ui.First(midMax, 26, null, mid, $"waiting on {left}", $"{left} not ready", "");
        }
        Ui.Text(c, new Vector2(x + 12, _state.Launching ? 26 : 30), mid, _state.Launching ? 30 : 26, Ui.Txt, _state.Launching ? Ui.Bold : null, midMax);
        if (_setupBy >= 0)
        {
            Color pc = Ui.PlayerColor(_setupBy);
            var r = new Rect2(1242 - setupW, 26, setupW, 44);
            Ui.Box(c, r, Theme.C(UiTokens.SurfaceSetup), pc, 2, 5);
            float fx = r.Position.X + 8;
            for (int i = 0; i < 3; i++)
            {
                float fw = Ui.Width(fields[i], 20) + 16;
                var fr = new Rect2(fx, r.Position.Y + 6, fw, 32);
                Ui.Box(c, fr, Ui.Card, i == _setupField ? Ui.Focus : Ui.LineIdle, i == _setupField ? 2 : 1, 4);
                Ui.TextMid(c, fr.Position + new Vector2(8, 0), 32, fields[i], 20, Ui.Txt);
                fx += fw + 6;
            }
            string help = _setupField switch
            {
                0 => "Back to the main menu: everyone leaves.",
                1 => DifficultyHelp(),
                _ => "Ascension unlocks later.",
            };
            Ui.Text(c, new Vector2(38, 76), $"P{_setupBy + 1} is changing the run: {help}", 22, Ui.Txt2, null, 1204, HorizontalAlignment.Right);
        }
        else
        {
            if (Banner != null) Ui.Text(c, new Vector2(38, 76), Banner, 22, Ui.Txt2, Ui.Bold, 1204);
            if (showRunBar) Ui.Text(c, new Vector2(1242 - Ui.Width(runBar, 26), 30), runBar, 26, Ui.Txt2);
        }
    }

    private void Roster(CanvasItem c)
    {
        int n = _state.Entries;
        float total = n * Tile + (n - 1) * TileGap, x0 = 640 - total / 2;
        for (int i = 0; i < n; i++)
        {
            var r = new Rect2(x0 + i * (Tile + TileGap), RosterY, Tile, Tile);
            Ui.Box(c, r, Theme.C(UiTokens.SurfaceTileAlt), Theme.C(UiTokens.LineTile), 1, 8);
            if (i == _state.RandomIndex)
            {
                int open = _state.Roster.Count(x => !_state.IsLocked(x));
                // The "?" sits above the "of N" sub-line when there is one (it grows with the text size, §20.7.4).
                Ui.TextMid(c, r.Position, open < _state.Roster.Count ? Tile - 52 : Tile, "?", 54, Ui.Txt2, Ui.Bold, Tile, HorizontalAlignment.Center);
                Ui.Text(c, new Vector2(r.Position.X, r.End.Y - 30), "RANDOM", 20, Ui.Txt2, Ui.Bold, Tile, HorizontalAlignment.Center);
                if (open < _state.Roster.Count) Ui.Text(c, new Vector2(r.Position.X, r.End.Y - 52), $"of {open}", 20, Ui.Txt2, null, Tile, HorizontalAlignment.Center); // §20.3
                continue;
            }
            CharacterDef ch = _state.Roster[i];
            bool locked = _state.IsLocked(ch);
            Figure(c, ch, new Rect2(r.Position + new Vector2(10, 8), new Vector2(Tile - 20, Tile - 36)), locked);
            // Between the P3/P4 bracket shapes (x+1..13); one size for every tile, stepped down until the longest fits (F5).
            // At the 22 px floor the caps words may not fit even semi-condensed ("BALANCED"): then every tile uses the
            // words as written in roles.json ("Balanced"), so they still match (design-system §3.1 reflow, N1 Issue 20).
            bool caps = _state.Roster.All(x => Ui.Fits(RoleWord(x), 20, Tile - 28, Ui.Bold));
            Func<CharacterDef, string> word = caps ? RoleWord : RoleDisplay;
            int rolePx = Ui.CommonPx(_state.Roster.Select(word), 20, Tile - 28, Ui.Bold);
            Ui.TextAt(c, new Vector2(r.Position.X + 14, r.End.Y - 28), word(ch), rolePx, Ui.Txt2, Ui.Bold, Tile - 28, HorizontalAlignment.Center);
            if (locked) Ui.Draw(c, G.Lock, r.Position + new Vector2(Tile - 28, 8), 20, Ui.Txt);
            if (_new.Contains(ch.Id)) // NEW chip top-left (§20.3), 1 px Txt frame on Card
            {
                float nw = Ui.Width("NEW", 20, Ui.Bold) + 10, nh = Ui.LineH(20);
                Ui.Box(c, new Rect2(r.Position + new Vector2(6, 6), new Vector2(nw, nh)), Ui.Card, Ui.Txt, 1, 4);
                Ui.TextMid(c, r.Position + new Vector2(6, 6), nh, "NEW", 20, Ui.Txt, Ui.Bold, nw, HorizontalAlignment.Center);
            }
        }
        // Cursor brackets: a fixed corner per slot so four players on one tile never overlap (§6.3).
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
        {
            if (!_state.IsJoined(s)) continue;
            var r = new Rect2(x0 + _state.Cursor(s) * (Tile + TileGap), RosterY, Tile, Tile);
            Color pc = Ui.PlayerColor(s);
            bool left = s % 2 == 0, top = s < 2;
            Vector2 corner = new(left ? r.Position.X - 5 : r.End.X + 5, top ? r.Position.Y - 5 : r.End.Y + 5);
            if (_state.IsReady(s))
            {
                var chip = new Rect2(corner - new Vector2(left ? 4 : 42, top ? 4 : 2), new Vector2(46, 26)); // bottom corners sit below the tile
                Ui.Box(c, chip, Ui.Ink, pc, 2, 4);
                Ui.Draw(c, Ui.Shape(s), chip.Position + new Vector2(4, 4), 18, pc);
                Ui.Draw(c, G.Check, chip.Position + new Vector2(24, 4), 18, Ui.Txt);
                continue;
            }
            float dx = left ? 22 : -22, dy = top ? 22 : -22;
            c.DrawLine(corner, corner + new Vector2(dx, 0), pc, 3);
            c.DrawLine(corner, corner + new Vector2(0, dy), pc, 3);
            Ui.Draw(c, Ui.Shape(s), corner + new Vector2(left ? 3 : -21, top ? 3 : -21), 18, pc);
        }
    }

    private void Column(CanvasItem c, int s)
    {
        var r = new Rect2(ColumnX[s], ColumnY, ColumnW, ColumnH);
        Color pc = Ui.PlayerColor(s);
        if (!_state.IsJoined(s))
        {
            Color faint = pc with { A = 0.4f };
            c.DrawDashedLine(r.Position, new Vector2(r.End.X, r.Position.Y), faint, 2, 8);
            c.DrawDashedLine(new Vector2(r.End.X, r.Position.Y), r.End, faint, 2, 8);
            c.DrawDashedLine(r.End, new Vector2(r.Position.X, r.End.Y), faint, 2, 8);
            c.DrawDashedLine(new Vector2(r.Position.X, r.End.Y), r.Position, faint, 2, 8);
            // Only the first free column invites: the others wait their turn.
            int firstFree = Enumerable.Range(0, 4).First(x => !_state.IsJoined(x));
            Ui.Draw(c, Ui.Shape(s), r.GetCenter() - new Vector2(24, 70), 48, faint);
            if (s == firstFree)
            {
                float w = Ui.Width("Press  to join", 26) + 30;
                float x = r.GetCenter().X - w / 2;
                x += Ui.Text(c, new Vector2(x, r.GetCenter().Y), "Press ", 26, Ui.Txt, Ui.Bold);
                x += Ui.Button(c, new Vector2(x, r.GetCenter().Y + 2), "A", false, 28) + 6;
                Ui.Text(c, new Vector2(x, r.GetCenter().Y), "to join", 26, Ui.Txt, Ui.Bold);
                bool kbJoined = _devices.Any(d => d is { Kind: DeviceKind.KeyboardMouse });
                if (!kbJoined) Ui.Text(c, new Vector2(r.Position.X, r.GetCenter().Y + 40), "keyboard: Enter or click", 22, Ui.Txt2, null, r.Size.X, HorizontalAlignment.Center);
            }
            return;
        }
        bool ready = _state.IsReady(s);
        Ui.Box(c, r, Ui.Panel, pc, ready ? 3 : 2, 6);
        bool kb = Ui.IsKeyboard(_devices[s]);
        float x0 = r.Position.X + 12, y = r.Position.Y + 8;
        // 1 Header: shape + P1 · device · ready chip.
        Ui.Draw(c, Ui.Shape(s), new Vector2(x0, y + 6), 24, pc);
        float hx = x0 + 30 + Ui.Text(c, new Vector2(x0 + 30, y + 2), $"P{s + 1}", 26, Ui.Txt, Ui.Bold) + 10;
        var chip = new Rect2(r.End.X - 12 - (ready ? 100 : 30), y + 4, ready ? 100 : 30, 30);
        // The role sits in the header, left of the ready chip, so the name below gets the column's full width (F5).
        CharacterDef? shown = _state.Shown(s);
        string role = shown == null ? "" : RoleWord(shown);
        string device = DeviceName(_devices[s]);
        float deviceW = MathF.Min(140, Ui.Width(device, 20));
        float roleRoom = chip.Position.X - 12 - hx - deviceW - 12;
        // One size in every column (the longest role word decides), so BALANCED and TANK match.
        int rolePx = Ui.CommonPx(_state.Roster.Select(RoleWord), 22, roleRoom);
        if (role.Length > 0) Ui.TextAt(c, new Vector2(hx + deviceW + 12, y + 5), role, rolePx, Ui.Txt2, null, roleRoom, HorizontalAlignment.Right);
        Ui.Text(c, new Vector2(hx, y + 6), device, 20, Ui.Txt2, null, 140);
        Ui.Box(c, chip, Colors.Transparent, ready ? pc : Ui.LineOff, 2, 5);
        if (ready) { Ui.Draw(c, G.Check, chip.Position + new Vector2(6, 6), 18, Ui.Txt); Ui.TextMid(c, chip.Position + new Vector2(28, 0), 30, "READY", 20, Ui.Txt, Ui.Bold); }
        y += 40;
        if (EveryoneElseReady(s)) { Ui.Text(c, new Vector2(x0, y - 2), "everyone else is ready", 20, Ui.Txt); }
        CharacterDef? ch = _state.Shown(s);
        bool random = ch == null;
        bool locked = ch != null && _state.IsLocked(ch);
        Rect2 body = new(r.Position.X + 8, y + 4, r.Size.X - 16, r.Size.Y - 48 - 40);
        if (_modal[s] != Modal.None) { ModalDraw(c, s, body, ch, kb); HintBar(c, s, r, kb); return; }
        // 2 Model: the live in-game model (Q-123 (a)).
        if (random) Ui.TextMid(c, new Vector2(r.Position.X, y), 128, "?", 72, Ui.Txt2, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
        else Figure(c, ch!, new Rect2(r.GetCenter().X - 60, y + 4, 120, 120), locked, pc);
        y += 132;
        // 3 Name + role.
        string name = random ? "RANDOM" : Short(ch!.Display).ToUpperInvariant();
        int nameFs = Ui.Width(name, 30, Ui.Bold) > r.Size.X - 24 ? 24 : 30;
        Ui.Text(c, new Vector2(x0, y + (30 - nameFs) / 2f), name, nameFs, Ui.Txt, Ui.Bold, r.Size.X - 24);
        y += Ui.Pitch(40);
        // The bottom rows (Tips, weapon, leans) stack up from the hint bar, so the rule gets whatever is left (§20.7.4).
        float tipsH = Ui.Pitch(22) + 4, tipsY = r.End.Y - 44 - tipsH;
        float leansY = tipsY - 6 - Ui.LineH(22), weaponY = leansY - Ui.LineH(22) - 6;
        TipsRow(c, s, new Rect2(x0, tipsY, r.Size.X - 24, tipsH - 4), kb);
        if (random)
        {
            Ui.Para(c, new Vector2(x0, y), "A random unlocked subject, shown to the team at once.", 22, Ui.Txt2, r.Size.X - 24, weaponY - y);
        }
        else if (locked)
        {
            // 4–5 become the unlock box (ui-ux §20.3): kind, condition, progress; buying is in the Lab (Q-118, Issue 7).
            Evolve.Core.Profile.UnlockCondition? u = Evolve.Core.Profile.UnlockRules.Condition(_content, ch!.Id, _profile);
            Ui.Draw(c, G.Lock, new Vector2(x0, y + 2), 20, Ui.Txt);
            Ui.Text(c, new Vector2(x0 + 26, y), "LOCKED · " + (u?.Kind ?? "NOT AVAILABLE"), 24, Ui.Txt, Ui.Bold, r.Size.X - 50);
            y += Ui.Pitch(30);
            Ui.Text(c, new Vector2(x0, y), u?.Line ?? "not available in this build", 22, Ui.Txt, null, r.Size.X - 24);
            y += Ui.Pitch(30);
            if (u is { Progress: >= 0f } pr)
            {
                var bar = new Rect2(x0, y + 2, r.Size.X - 24, 8);
                c.DrawRect(bar, Ui.Rule);
                c.DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * pr.Progress, bar.Size.Y)), Ui.Txt2);
                y += 14;
                if (y + Ui.LineH(20) <= weaponY - 2) y += Ui.Para(c, new Vector2(x0, y), pr.Detail, 20, Ui.Txt2, r.Size.X - 24, Ui.LineH(20)) + 4;
            }
            else if (u != null && y + Ui.LineH(20) <= weaponY - 2)
                y += Ui.Para(c, new Vector2(x0, y), u.Detail, 20, Ui.Txt2, r.Size.X - 24, MathF.Min(2 * Ui.LineH(20), weaponY - 2 - y)) + 4;
            // A challenge's condition replaces the rule line (M4 Issue 8): the goal matters more than the preview here.
            bool goal = u is { Condition.Length: > 0 };
            RuleOrPointer(c, x0, y, r.Size.X - 24, weaponY - y, goal ? u!.Condition : ch!.Rule, goal ? 20 : 22, goal ? Ui.Txt2 : Ui.Txt2 with { A = 0.6f }, goal ? "How to unlock → Info" : "Rule → Info");
        }
        else
        {
            // 4 Stat modifiers (≤ 3 lines, ▲/▼).
            List<string> mods = Mods(ch!);
            if (mods.Count == 0) y += Ui.Para(c, new Vector2(x0, y), "No modifiers: the reference subject", 22, Ui.Txt, r.Size.X - 24, 2 * Ui.LineH(22));
            // As many as fit above the weapon line (bigger text sizes, the Tips row); the rest are in Info.
            int room = Math.Max(1, (int)((weaponY - 2 - y) / Ui.LineH(22)));
            List<string> modRows = mods.Count <= Math.Min(3, room) ? mods : [.. mods.Take(Math.Min(3, room) - 1), $"+{mods.Count - Math.Min(3, room) + 1} more → Info"];
            foreach (string m in modRows) { Ui.Text(c, new Vector2(x0, y), m, 22, m.StartsWith('+') ? Ui.Txt2 : Ui.Txt, null, r.Size.X - 24); y += Ui.LineH(22); }
            y += 6;
            // 5 Rule: as many lines as the column has left; too long → "Rule → Info" (the Info modal has it, §20.7.4 rule 2).
            RuleOrPointer(c, x0, y, r.Size.X - 24, weaponY - y, ch!.Rule.Length > 0 ? ch.Rule : "No rule.", 22, Ui.Txt2, "Rule → Info");
        }
        y = weaponY;
        if (!random)
        {
            // 6 Starting weapon + lean.
            string weaponId = ch!.StartingWeapons.FirstOrDefault() ?? "";
            if (_content.HasWeapon(weaponId))
            {
                WeaponDef wd = _content.Weapon(weaponId);
                Ui.Draw(c, Ui.ModeIcon(wd.Tags), new Vector2(x0, y + 2), 22, locked ? Ui.Txt2 : Ui.Txt);
                float wx = x0 + 28 + Ui.Text(c, new Vector2(x0 + 28, y), wd.Display, 22, locked ? Ui.Txt2 : Ui.Txt) + 8;
                string? elem = wd.Tags.FirstOrDefault(t => t.StartsWith("element:", StringComparison.Ordinal)) ?? ch.ElementFill;
                if (elem != null) Ui.Element(c, elem, new Vector2(wx, y + 1), 22, ch.ElementFill != null && !wd.Tags.Contains(elem));
            }
            LeansLine(c, ch, new Vector2(x0, leansY), r.Size.X - 24);
        }
        // Leave ring: holding B fills the header shape's ring (release cancels).
        float hold = !ready ? _edges[s].HeldFor(Btn.B) / LeaveSeconds : 0f;
        if (hold > 0f) c.DrawArc(new Vector2(x0 + 12, r.Position.Y + 26), 17, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * MathF.Min(1f, hold), 24, Ui.Txt, 3, true);
        HintBar(c, s, r, kb);
    }

    /// <summary>Per-player break tips (build legibility round 3): on / off, toggled with View, saved per device.</summary>
    public Func<DeviceId?, bool> TipsOn { get; set; } = _ => true;
    public Action<DeviceId?, bool> SetTips { get; set; } = (_, _) => { };

    /// <summary>The Tips row: "Tips [ON]" and the View button, with why it's on or off in the room left.</summary>
    /// <summary>"Leans: ◯ Cryo strain" / "Leans: ◯ Volt · ◯ Neural strains": a strain always has its white ring and the word
    /// "strain", so "Cryo" here can't be read as the element (review 2026-12-13 U8). Steps down to "Strains: ◯ Volt · ◯ Neural".</summary>
    private void LeansLine(CanvasItem c, CharacterDef ch, Vector2 at, float maxW)
    {
        if (ch.StrainLean.Length == 0) { Ui.Text(c, at, "Leans: none (broad)", 22, Ui.Txt2, null, maxW); return; }
        string[] names = [.. ch.StrainLean.Select(t => _content.StrainForTag(t)?.Display ?? t)];
        string tail = names.Length == 1 ? " strain" : " strains";
        float Need(string head, int fs, string end) =>
            Ui.Width(head, fs) + names.Sum(n => fs + 4 + Ui.Width(n, fs)) + (names.Length - 1) * Ui.Width(" · ", fs) + Ui.Width(end, fs);
        (string head, int size, string end) = new[] { ("Leans: ", 22, tail), ("Leans: ", 20, tail), ("Strains: ", 20, ""), ("Strains: ", 18, "") }
            .FirstOrDefault(o => Need(o.Item1, o.Item2, o.Item3) <= maxW, ("", 18, ""));
        float x = at.X + Ui.Text(c, at, head, size, Ui.Txt2);
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0) x += Ui.Text(c, new Vector2(x, at.Y), " · ", size, Ui.Txt2);
            x += Ui.TagMark(c, ch.StrainLean[i], new Vector2(x, at.Y + Ui.LineH(size) * 0.5f - size * 0.5f), size, Ui.Txt2) + 4;
            x += Ui.Text(c, new Vector2(x, at.Y), names[i], size, Ui.Txt2);
        }
        if (end.Length > 0) Ui.Text(c, new Vector2(x, at.Y), end, size, Ui.Txt2);
    }

    private void TipsRow(CanvasItem c, int s, Rect2 r, bool kb)
    {
        bool on = TipsOn(_devices[s]);
        Color line = on ? Ui.ChainBlue : Ui.LineOff;
        Ui.Box(c, r, on ? Ui.ChainBlue with { A = 0.10f } : Colors.Transparent, line, 1.5f, 8);
        float x = r.Position.X + 10;
        x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "Tips", 20, Ui.Txt, Ui.Bold) + 8;
        string word = on ? "ON" : "OFF";
        float pw = Ui.Width(word, 18, Ui.Bold) + 16, ph = MathF.Min(24, r.Size.Y - 6);
        var pill = new Rect2(x, r.Position.Y + (r.Size.Y - ph) / 2, pw, ph);
        Ui.Box(c, pill, on ? Ui.ChainBlue : Ui.Header, null, 0, (int)(ph / 2));
        Ui.TextMid(c, pill.Position, ph, word, 18, on ? Ui.Ink : Ui.Txt2, Ui.Bold, pw, HorizontalAlignment.Center);
        x += pw + 8;
        float bw = Ui.Button(c, new Vector2(r.End.X - 8 - Ui.ButtonWidth(kb ? Ui.KeyName("View") : "View", kb, 24), r.Position.Y + (r.Size.Y - 24) / 2), "View", kb, 24);
        string why = Ui.FirstAt(r.End.X - 16 - bw - x, 16, null, on ? "help lines · hold View in a break for labels" : "turn on for help lines", on ? "help lines · hold View: labels" : "", on ? "help lines" : "");
        if (why.Length > 0) Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, why, 16, Ui.Txt2);
    }

    private void HintBar(CanvasItem c, int s, Rect2 r, bool kb)
    {
        var items = _modal[s] != Modal.None ? new List<(string, string)> { ("RB", "Page"), ("B", "Close") }
            : _state.IsReady(s) ? new List<(string, string)> { ("B", "Not ready"), ("Y", "Info") }
            : new List<(string, string)> { ("A", "Ready"), ("Y", "Info"), ("X", "Ctrl") };
        var hr = new Rect2(r.Position.X + 8, r.End.Y - 40, r.Size.X - 16, 36);
        c.DrawLine(hr.Position, new Vector2(hr.End.X, hr.Position.Y), Ui.Rule, 1);
        Ui.Hints(c, hr.Position + new Vector2(2, 2), 34, items, kb, 20, hr.End.X - 30);
    }

    private void ModalDraw(CanvasItem c, int s, Rect2 r, CharacterDef? ch, bool kb)
    {
        Ui.Box(c, r, Ui.ModalBg, Ui.PlayerColor(s), 2, 6);
        var lines = new List<List<string>>();
        if (_modal[s] == Modal.Controls)
        {
            lines.Add([kb ? "KEYBOARD + MOUSE" : "CONTROLLER", kb ? "Move  WASD" : "Move  left stick", kb ? "Aim  mouse (hold LMB)" : "Aim  right stick", kb ? "Fire / focus  LMB" : "Fire / focus  RT", kb ? "Dash  Space" : "Dash  LT", kb ? "Interact  E" : "Interact  LB"]);
            lines.Add(["SETTINGS", "Aim assist, deadzones,", "hold/toggle and remapping", "arrive with per-player", "settings (Q-043)."]);
        }
        else if (ch == null) lines.Add(["RANDOM", "Picks one of your", "unlocked subjects when", "you ready, and shows", "it to the team at once."]);
        else
        {
            var p1 = new List<string> { Short(ch.Display).ToUpperInvariant(), RoleWord(ch) };
            p1.AddRange(Ui.Wrap(ch.Description, 20, r.Size.X - 24, 4));
            p1.AddRange(Ui.Wrap(ch.Rule, 20, r.Size.X - 24, 4));
            lines.Add(p1);
            var p2 = new List<string> { "STATS" };
            p2.AddRange(Mods(ch));
            if (p2.Count == 1) p2.Add("No modifiers");
            p2.Add($"Weapon slots {ch.WeaponSlots}");
            lines.Add(p2);
            var p3 = new List<string> { "STARTING KIT" };
            foreach (string wid in ch.StartingWeapons.Where(_content.HasWeapon))
            {
                WeaponDef wd = _content.Weapon(wid);
                p3.Add($"{wd.Display} · {Ui.ModeWord(wd.Tags).ToLowerInvariant()}");
                p3.AddRange(Ui.Wrap(wd.Description, 20, r.Size.X - 24, 3));
            }
            p3.Add("Leans: " + (ch.StrainLean.Length == 0 ? "none" : string.Join(", ", ch.StrainLean.Select(t => _content.StrainForTag(t)?.Display ?? t)) + (ch.StrainLean.Length == 1 ? " strain" : " strains")));
            lines.Add(p3);
            if (_state.IsLocked(ch))
            {
                Evolve.Core.Profile.UnlockCondition? u = Evolve.Core.Profile.UnlockRules.Condition(_content, ch.Id, _profile);
                var p4 = new List<string> { "UNLOCK", u == null ? "Not available in this build." : $"{u.Kind}: {u.Line}" };
                if (u is { Condition.Length: > 0 }) p4.AddRange(Ui.Wrap(u.Condition, 20, r.Size.X - 24, 3));
                if (u != null) p4.AddRange(Ui.Wrap(u.Detail, 20, r.Size.X - 24, 3));
                p4.Add(u is { Condition.Length: > 0 } ? "Checked at the end of each run." : "Unlocks are bought in the LAB (main menu).");
                lines.Insert(0, p4); // the Unlock page comes first for a locked subject (§20.3)
            }
        }
        _page[s] = Math.Clamp(_page[s], 0, lines.Count - 1);
        float y = r.Position.Y + 10;
        string dots = string.Join(" ", Enumerable.Range(0, lines.Count).Select(i => i == _page[s] ? "●" : "○"));
        Ui.Text(c, new Vector2(r.End.X - Ui.Width(dots, 16) - 10, y), dots, 16, Ui.Txt2);
        bool first = true;
        foreach (string line in lines[_page[s]])
        {
            Ui.Text(c, new Vector2(r.Position.X + 12, y), line, first ? 22 : 20, first ? Ui.Txt : Ui.Txt2, first ? Ui.Bold : null, r.Size.X - 24 - (first ? 50 : 0));
            y += first ? 32 : 26;
            first = false;
            if (y > r.End.Y - 24) break;
        }
    }

    /// <summary>A rule or goal in the room left (wrapping, then down to 18 px); if it still doesn't fit, a pointer to the Info modal.</summary>
    private static void RuleOrPointer(CanvasItem c, float x, float y, float w, float h, string text, int size, Color color, string pointer)
    {
        if (h < Ui.MinPx) return;
        Ui.Block b = Ui.Layout(text, size, w, h);
        if (b.Fits) Ui.Draw(c, new Vector2(x, y), b, color, w);
        else Ui.Text(c, new Vector2(x, y), pointer, 20, Ui.Txt2, null, w);
    }

    private bool EveryoneElseReady(int s)
    {
        if (_state.Players < 2 || _state.IsReady(s)) return false;
        for (int o = 0; o < SimConstants.MaxPlayers; o++)
            if (o != s && _state.IsJoined(o) && !_state.IsReady(o)) return false;
        return true;
    }

    private List<string> Mods(CharacterDef ch)
    {
        var list = new List<string>();
        foreach (ModifierDef m in ch.Modifiers)
        {
            if (!_content.Stats.Contains(m.Stat)) continue;
            StatDef st = _content.Stats.Get(m.Stat);
            bool pct = m.Op != ModifierOp.Flat || st.Format == StatFormat.Percent;
            string v = pct ? (m.Value * 100f).ToString("+0.#;-0.#", CultureInfo.InvariantCulture) + "%" : m.Value.ToString("+0.##;-0.##", CultureInfo.InvariantCulture);
            string label = m.Filter?.All.FirstOrDefault(t => t.StartsWith("element:", StringComparison.Ordinal)) is string el ? $"{Capital(el[8..])} {st.Display.ToLowerInvariant()}" : st.Display;
            list.Add($"{(m.Value >= 0 ? "▲" : "▼")} {label} {v}");
        }
        return list;
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Short(string display) => display.Contains('"') ? display.Split('"')[1] : display;
    private string RoleWord(CharacterDef ch) => RoleDisplay(ch).ToUpperInvariant(); // registries/roles.json

    private string RoleDisplay(CharacterDef ch) => _content.Role(ch.Role)?.Display ?? ch.Role;

    private static string DeviceName(DeviceId? d) => d switch
    {
        { Kind: DeviceKind.KeyboardMouse } => "Keyboard",
        { Kind: DeviceKind.Pad } p => Input.GetJoyName(p.Index) is string n && n.Length > 0 ? n.Replace("Controller", "").Trim() : "Pad",
        _ => "",
    };

    /// <summary>The character's live model (Q-123), or a drawn stand-in: dark silhouette when locked.</summary>
    private void Figure(CanvasItem c, CharacterDef ch, Rect2 r, bool locked, Color? ring = null) => Figure(c, _content, ch, r, locked, ring);

    /// <summary>The stand-in figure (select, the Lab's subject cards): dark silhouette when locked.</summary>
    internal static void Figure(CanvasItem c, ContentSet content, CharacterDef ch, Rect2 r, bool locked, Color? ring = null)
    {
        // Q-123 (a): the live in-game model when the character has one; this drawn stand-in otherwise.
        if (Portraits.Get(ch.Id) is Texture2D live)
        {
            float lcx = r.GetCenter().X, lby = r.End.Y, ls = r.Size.Y / 120f;
            if (ring is Color lrc)
            {
                var lp = new Vector2[25];
                for (int i = 0; i < 25; i++) lp[i] = new Vector2(lcx + MathF.Cos(i * Mathf.Tau / 24) * 38 * ls, lby - 3 * ls + MathF.Sin(i * Mathf.Tau / 24) * 8 * ls);
                c.DrawPolyline(lp, lrc, 3, true);
            }
            float side = Mathf.Min(r.Size.X, r.Size.Y) * 0.86f; // head room: the column puts a status line right above
            var dst = new Rect2(lcx - side / 2, lby - side, side, side);
            c.DrawTextureRect(live, dst, false, locked ? Theme.C(UiTokens.PortraitLocked) : Ui.White); // locked: a dark silhouette
            return;
        }
        RoleDef? roleDef = content.Role(ch.Role);
        Color accent = Theme.Hex(roleDef?.Accent, Theme.C(UiTokens.SilhouetteAccent));
        Color fill = locked ? Theme.C(UiTokens.SilhouetteLocked) : Theme.C(UiTokens.SilhouetteFill);
        if (locked) accent = Theme.C(UiTokens.SilhouetteLockedAccent);
        float s = r.Size.Y / 120f, cx = r.GetCenter().X, by = r.End.Y;
        float bw = (roleDef?.StandInWidth ?? 38f) * s; // drawn stand-in width until the model renders (registries/roles.json)
        if (ring is Color rc)
        {
            // The player's ground ring under the feet (flattened: seen from above at an angle).
            var pts = new Vector2[25];
            for (int i = 0; i < 25; i++) pts[i] = new Vector2(cx + MathF.Cos(i * Mathf.Tau / 24) * bw * 0.95f, by - 3 * s + MathF.Sin(i * Mathf.Tau / 24) * 8 * s);
            c.DrawPolyline(pts, rc, 3, true);
        }
        var torso = new Rect2(cx - bw / 2, by - 74 * s, bw, 58 * s);
        Ui.Box(c, torso, fill, Theme.C(UiTokens.SilhouetteOutline), 2, (int)(12 * s));
        c.DrawRect(new Rect2(torso.Position + new Vector2(4 * s, 12 * s), new Vector2(bw - 8 * s, 10 * s)), accent);
        Ui.Box(c, new Rect2(cx - 14 * s, by - 20 * s, 11 * s, 18 * s), fill, Theme.C(UiTokens.SilhouetteOutline), 2, (int)(4 * s));
        Ui.Box(c, new Rect2(cx + 3 * s, by - 20 * s, 11 * s, 18 * s), fill, Theme.C(UiTokens.SilhouetteOutline), 2, (int)(4 * s));
        c.DrawCircle(new Vector2(cx, by - 90 * s), 17 * s, Theme.C(UiTokens.SilhouetteOutline));
        c.DrawCircle(new Vector2(cx, by - 90 * s), 15 * s, fill);
        c.DrawRect(new Rect2(cx - 9 * s, by - 94 * s, 18 * s, 5 * s), accent);
    }
}
