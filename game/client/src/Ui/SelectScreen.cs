using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Client.Ui.Kit;
using Evolve.Ui;
using Evolve.Ui.Router;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// Character select and player join on one screen (ui-ux.md §6, Approved 2026-11-06; Q-089 shared roster, Q-090 the
/// run starts itself). Free devices join with A / Enter; each joined player browses the shared roster with their own
/// corner bracket, readies with A, and the run launches after a cancelable countdown that names the difficulty.
/// Leaving is a 0.6 s hold of B; later players move down a slot at once (the colour you see is the colour you play).
/// </summary>
public sealed class SelectScreen
{
    private enum Sheet { None, Details, Controls, Weapon }
    private const float LeaveSeconds = 0.6f;

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly SelectState _state;
    private readonly SlotRouter _router;
    private readonly ContentSet _content;
    private readonly Evolve.Core.Profile.ProfileData _profile;
    private readonly MenuEdges[] _edges = [new(), new(), new(), new()];
    private readonly Dictionary<DeviceId, MenuEdges> _free = new();
    private bool _freePad; // a controller nobody plays on
    private readonly DeviceId?[] _devices = new DeviceId?[SimConstants.MaxPlayers];
    private readonly Sheet[] _modal = new Sheet[SimConstants.MaxPlayers];
    private readonly int[] _page = new int[SimConstants.MaxPlayers];
    private readonly Queue<string>[] _script = [new(), new(), new(), new()];
    private readonly double[] _scriptWait = new double[SimConstants.MaxPlayers];
    private int _setupBy = -1;
    private string _setupOn = FieldDifficulty; // by name: who is in changes which fields there are
    /// <summary>For the engine self-test: whether Run setup is open, and where the title row's hints are.</summary>
    internal bool SetupOpen => _setupBy >= 0;
    internal Vector2 SetupHint => _setupAt.GetCenter();
    internal Vector2 MenuHint => _menuAt.GetCenter();
    private string _toast = "";
    private double _toastUntil, _time;

    /// <param name="profile">The player profile: locked characters and their unlock conditions (M4 Issue 6); null = start rules only.</param>
    /// <param name="openSteps">The ladder's open steps (Q-230); null = every step (playtest scenarios, self-tests).</param>
    public SelectScreen(Node parent, ContentSet content, SlotRouter router, Evolve.Core.Profile.ProfileData? profile = null, IReadOnlyCollection<string>? openSteps = null)
    {
        _content = content;
        _profile = profile ?? new Evolve.Core.Profile.ProfileData();
        _router = router;
        _router.CompactOnLeave = true;
        // Select owns the router's slots while it is open: a slot nobody joined here (a stale join from an earlier screen)
        // would make SlotOf(device) >= 0, so that device could never join.
        if (_router.Phase == RouterPhase.Joining && _router.JoinedCount > 0) _router.EndRun();
        string[] has = Evolve.Core.Profile.UnlockRules.Available(content, _profile);
        _state = new SelectState(content, has.Where(content.HasCharacter), openSteps: openSteps, weapons: has.Where(content.HasWeapon));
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

    /// <summary>A line under the title, e.g. "SCENARIO · Warden Unit" for a scenario (ui-ux §18.10).</summary>
    public string? Banner { get; set; }

    /// <summary>The character every joining player starts on (a review scenario's); they can still pick another.</summary>
    public string? StartOn { get; set; }

    /// <summary>Move a joined player's cursor to a character.</summary>
    public void ShowCharacter(int slot, string id)
    {
        for (int k = 0; k < _state.Entries && _state.Shown(slot)?.Id != id; k++) _state.Move(slot, +1);
    }

    /// <summary>Keyboard suppressed (debug console open): the keyboard player's keys don't count (R19).</summary>
    public bool KeyboardSuppressed { get; set; }

    public void Close()
    {
        BuildModels.Release(); // the weapon pictures
        _layer.QueueFree();
    }

    /// <summary>Join a device as the next player (agents: virtual pads for screenshots; the client: a real A / Enter).</summary>
    public int Join(DeviceId device)
    {
        if (_router.SlotOf(device) >= 0) return _router.SlotOf(device);
        int slot = _state.Join();
        if (slot < 0) { Toast(_state.Notice ?? "4 players max"); return -1; }
        if (!_router.TryJoin(device)) { _state.Leave(slot); return -1; }
        _devices[slot] = device;
        _edges[slot].Reset(); // the press that joined doesn't also ready (§6.6)
        _modal[slot] = Sheet.None;
        if (StartOn != null) ShowCharacter(slot, StartOn);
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
        _freePad = false;
        foreach (DeviceId d in devices)
        {
            if (_router.SlotOf(d) >= 0) continue;
            _freePad |= d.Kind == DeviceKind.Pad;
            if (!_free.TryGetValue(d, out MenuEdges? e)) _free[d] = e = new MenuEdges();
            e.Update(MenuButtons.Read(d, KeyboardSuppressed), (float)delta);
            if (e.Pressed(Btn.A)) Join(d);
            else if (_state.Players == 0 && (e.Pressed(Btn.B) || e.Pressed(Btn.Start) && Ui.IsKeyboard(d))) MainMenuChosen = true; // nobody is in: B (or Esc) is the way back
        }
        if (MainMenuChosen) return false;
        MouseInput();
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
        {
            if (!_state.IsJoined(s) || _devices[s] is not DeviceId d) continue;
            RunScript(s, delta);
            MenuButtons held = MenuButtons.Read(d, KeyboardSuppressed);
            if (_mouseOnMenu && d.Kind == DeviceKind.KeyboardMouse) held.Set(Btn.B, true);
            _edges[s].Update(held, (float)delta);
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
    private bool _mouseDown, _mouseOnMenu;
    /// <summary>Where the title row drew Run setup and Menu (for the mouse).</summary>
    private Rect2 _setupAt, _menuAt;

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
        PlaceTitle(Layout());
        _mouseOnMenu = left && slot >= 0 && _menuAt.HasPoint(m) && (click || _mouseOnMenu); // pressed and held there, it's B held
        if (slot < 0 || !_state.IsJoined(slot))
        {
            if (click && _state.Players == 0 && _menuAt.HasPoint(m)) MainMenuChosen = true;
            else if (click) Join(DeviceId.KeyboardMouse);
            return;
        }
        if ((moved || click || rclick) && _fakeMouse == null) Input.MouseMode = Input.MouseModeEnum.Visible;
        int tile = TileAt(m);
        bool free = _modal[slot] == Sheet.None && _setupBy != slot && !_state.IsReady(slot);
        if (tile >= 0 && free && (moved || click) && _state.Cursor(slot) != tile)
            for (int k = 0; k < _state.Entries && _state.Cursor(slot) != tile; k++) _state.Move(slot, _state.Cursor(slot) < tile ? +1 : -1);
        if (_modal[slot] == Sheet.Weapon)
        {
            int at = _weaponTiles.FindIndex(t => t.Rect.HasPoint(m));
            if (at >= 0 && (moved || click)) PickStart(slot, _weaponTiles[at].Index);
            if (click || rclick) _modal[slot] = Sheet.None; // on a weapon that's the choice; anywhere else it closes
            return;
        }
        if (_setupBy == slot)
        {
            if (rclick || click && !SetupBox(Layout()).HasPoint(m)) _edges[slot].Inject(Btn.B); // beside it: done
            return;
        }
        if (click && _setupAt.HasPoint(m)) _edges[slot].Inject(Btn.Start);
        else if (click && tile >= 0) _edges[slot].Inject(Btn.A);
        else if (click && free && _startRow[slot].HasPoint(m) && _state.StartOptions(slot).Count > 1) _modal[slot] = Sheet.Weapon;
        else if (click && free && _tipsAt[slot].HasPoint(m)) _edges[slot].Inject(Btn.View);
        else if (rclick && (tile >= 0 || ColumnRect(slot).HasPoint(m))) _edges[slot].Inject(Btn.X);
    }

    private (Vector2 At, bool Left, bool Right)? _fakeMouse;

    /// <summary>Self-test: the mouse is here with these buttons held (design pixels) from now on, instead of the real one.</summary>
    public void FakeMouse(Vector2 at, bool left = false, bool right = false) => _fakeMouse = (at, left, right);

    /// <summary>The centre of a roster tile in design pixels (self-test).</summary>
    public Vector2 TileCentre(int i) => TileRect(i).GetCenter();

    private Rect2 TileRect(int i)
    {
        using var text = Ui.TextFor(_state.Players); // where Paint put it
        return Layout().Tiles[i];
    }

    private int TileAt(Vector2 m)
    {
        for (int i = 0; i < _state.Entries; i++) if (TileRect(i).HasPoint(m)) return i;
        return -1;
    }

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
        _modal[^1] = Sheet.None;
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
            List<string> fields = SetupFields();
            if (e.Pressed(Btn.B) || e.Pressed(Btn.Start)) _setupBy = -1;
            int at = Math.Max(0, fields.IndexOf(_setupOn));
            if (e.Pressed(Btn.LB)) at = Math.Max(0, at - 1);
            if (e.Pressed(Btn.RB)) at = Math.Min(fields.Count - 1, at + 1);
            string field = _setupOn = fields[at];
            if (field == FieldDifficulty && e.StepX != 0 && !_state.StepDifficulty(e.StepX, s) && e.StepX > 0 && _state.NextClosed is DifficultyDef closed) // a done step's toast comes from the state's notice
                Toast($"Beat {_state.CurrentDifficulty!.Display} to open {closed.Display}");
            if (field == FieldMenu && e.HeldFor(Btn.A) >= MenuEdges.HoldSeconds) MainMenuChosen = true;
            return false;
        }
        if (_modal[s] == Sheet.Weapon)
        {
            int at = _state.StartIndex(s), n = _state.StartOptions(s).Count, cols = WeaponCols(n), down = at + e.StepY * cols;
            if (e.Pressed(Btn.A) || e.Pressed(Btn.B) || n < 2) _modal[s] = Sheet.None;
            else if (e.Pressed(Btn.LB) || e.StepX < 0) PickStart(s, Math.Max(0, at - 1));
            else if (e.Pressed(Btn.RB) || e.StepX > 0) PickStart(s, Math.Min(n - 1, at + 1));
            else if (e.StepY != 0 && (down >= 0 && down < n || e.StepY > 0 && at / cols < (n - 1) / cols)) PickStart(s, Math.Min(down, n - 1));
            return false;
        }
        if (_modal[s] != Sheet.None)
        {
            if (e.Pressed(Btn.B) || (e.Pressed(Btn.Y) && _modal[s] == Sheet.Details) || (e.Pressed(Btn.X) && _modal[s] == Sheet.Controls)) _modal[s] = Sheet.None;
            if (e.Pressed(Btn.LB)) _page[s] = Math.Max(0, _page[s] - 1);
            if (e.Pressed(Btn.RB)) _page[s]++;
            return false;
        }
        if (e.Pressed(Btn.Start))
        {
            if (_setupBy >= 0 && _setupBy != s) Toast($"P{_setupBy + 1} is editing");
            else { _setupBy = s; _setupOn = FieldDifficulty; }
            return false;
        }
        if (e.StepX != 0) _state.Move(s, e.StepX);
        else if (e.StepY != 0 && PerRow(_state.Entries) is int row && row < _state.Entries)
        {
            // Two rows: up and down go to the tile above or below (the last one of a shorter row).
            int from = _state.Cursor(s), to = e.StepY > 0 ? Math.Min(from + row, _state.Entries - 1) : from - row;
            if (from / row != to / row && to >= 0)
                for (int k = 0; k < row && _state.Cursor(s) != to; k++) _state.Move(s, e.StepY);
        }
        // The start (piece 5 of the 2026-12-29 review): only while browsing; sheets and run setup use LB/RB for their own pages.
        if ((e.Pressed(Btn.LB) || e.Pressed(Btn.RB)) && !_state.IsReady(s) && _state.StartOptions(s).Count > 1) _modal[s] = Sheet.Weapon;
        if (e.Pressed(Btn.Y)) { _modal[s] = Sheet.Details; _page[s] = 0; }
        else if (e.Pressed(Btn.X)) { _modal[s] = Sheet.Controls; _page[s] = 0; }
        else if (e.Pressed(Btn.View)) SetTips(_devices[s], !TipsOn(_devices[s])); // round 3: this player's break tips
        else if (e.Pressed(Btn.A))
        {
            if (_state.IsReady(s)) _state.SkipCountdown();
            else if (_state.Confirm(s) is { Ok: false } r) Toast(r.Reason ?? "");
        }
        else if (e.Pressed(Btn.B) && _state.IsReady(s)) _state.Back(s);
        else if (e.Pressed(Btn.B) && _state.Players == 1) MainMenuChosen = true; // alone there is nobody to keep the screen for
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

    // ------------------------------------------------------------------ run setup: the fields, and the step of the ladder

    private const string FieldMenu = "menu", FieldDifficulty = "difficulty";

    /// <summary>Run setup's fields, left to right. Alone, holding B is the way back to the menu (the title row says so); with others it's for everyone.</summary>
    private List<string> SetupFields() => _state.Players > 1 ? [FieldMenu, FieldDifficulty] : [FieldDifficulty];

    /// <summary>What the picked step plays ("Containment + Overgrown Labs"), from its run's biomes.</summary>
    private string StepRun() => _state.CurrentDifficulty?.Run is string id
        ? string.Join(" + ", _content.Run(id).Biomes.Select(b => _content.Biome(b).Display))
        : "";

    /// <summary>Run setup's help line for the difficulty (ui-ux §20.2): description · research × (hidden at ×1). All data.</summary>
    private string DifficultyHelp()
    {
        if (_state.CurrentDifficulty is not DifficultyDef d) return "One team difficulty.";
        string research = d.ResearchMultiplier != 1f ? $" · research ×{d.ResearchMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}" : "";
        return $"{d.Description}{research}";
    }

    private void Toast(string text)
    {
        _toast = text;
        _toastUntil = _time + 2.0;
    }

    // ================================================================== drawing (mockups.md §2, on the kit)

    private const float X0 = 38, X1 = 1242, Top = 24, Bottom = 776;

    /// <summary>The screen's fixed parts at the current text size: the rule under the title row, the roster tiles, the band under them, the columns.</summary>
    private readonly record struct Places(float TitleH, float Rule, float Tile, Rect2[] Tiles, float BandY, float ColumnY);

    /// <summary>Roster tiles in a row: all of them while 120 px tiles fit, else half (rounded up).</summary>
    private static int PerRow(int n) => n * 120 + (n - 1) * S3 <= X1 - X0 ? n : (n + 1) / 2;

    private Places Layout()
    {
        float th = MathF.Max(48, Line(TTitle)), rule = Top + th + S4, y = rule + S4;
        int n = _state.Entries;
        // One row of 120 px tiles; a launch-size roster goes to two rows of lower, wider tiles, so the names stay whole.
        bool one = n * 120 + (n - 1) * S3 <= X1 - X0;
        float tile = one ? 120 : 78, gap = one ? S3 : S2; // 78: two rows still leave the columns their full height
        int perRow = PerRow(n);
        float wide = one ? tile : MathF.Min(152, (X1 - X0 - (perRow - 1) * gap) / perRow);
        var tiles = new Rect2[n];
        for (int i = 0; i < n; i++)
        {
            int inRow = Math.Min(perRow, n - i / perRow * perRow);
            float x0 = (X0 + X1 - (inRow * wide + (inRow - 1) * gap)) / 2;
            tiles[i] = new Rect2(x0 + i % perRow * (wide + gap), y + i / perRow * (tile + gap), wide, tile);
        }
        float end = tiles[^1].End.Y, band = Line(TMin) + S4;
        return new Places(th, rule, tile, tiles, end + S3, MathF.Max(320, end + S3 + band));
    }

    private Rect2 ColumnRect(int s)
    {
        using var text = Ui.TextFor(_state.Players);
        float y = Layout().ColumnY;
        return new Rect2(X0 + s * 303, y, 295, Bottom - y);
    }

    private void Paint(UiCanvas c)
    {
        using var text = Ui.TextFor(_state.Players); // Q-182: 130% shows as 115% at 3–4P
        Backdrop(c, new Vector2(Ui.W, Ui.H));
        Places at = Layout();
        if (_setupBy < 0) TopStrip(c, at); // run setup takes the title's place, so nothing else moves
        Roster(c, at);
        for (int s = 0; s < SimConstants.MaxPlayers; s++) Column(c, s);
        if (_state.Launching)
        {
            Ui.Probe?.Cover(c, new Rect2(0, at.Rule, Ui.W, at.Tiles[^1].End.Y - at.Rule + S3)); // the roster is under the card (text-fit probe)
            LaunchCard(c, at);
        }
        if (_setupBy >= 0) RunSetup(c, at);
        if (Banner != null) Ui.TextMid(c, new Vector2(X0, at.BandY), Line(TMin), Banner, TMin, Ui.Txt2, Ui.Bold, X1 - X0, HorizontalAlignment.Center);
        if (_time < _toastUntil)
        {
            float w = MathF.Min(Ui.Width(_toast, TBody) + 2 * S3, X1 - X0);
            Kit.Kit.Toast(c, new Rect2((Ui.W - w) / 2, at.ColumnY - ToastH - S1, w, ToastH), _toast); // under the roster
        }
    }

    /// <summary>Title · who's ready · the difficulty and Run setup · the way back to the menu.</summary>
    private void TopStrip(CanvasItem c, Places at)
    {
        float barX = X0 + Ui.TextMid(c, new Vector2(X0, Top), at.TitleH, "SELECT SUBJECTS", TTitle, Ui.Txt, Ui.Bold) + S4;
        float x = X1, chipY = Top + (at.TitleH - ChipH) / 2;
        float leaving = Enumerable.Range(0, SimConstants.MaxPlayers).Where(s => _state.IsJoined(s) && !_state.IsReady(s)).Select(s => MathF.Min(1f, _edges[s].HeldFor(Btn.B) / LeaveSeconds)).DefaultIfEmpty(0f).Max();
        PlaceTitle(at, c, leaving > 0f);
        if (_menuAt.Size.X > 0f)
        {
            if (leaving > 0f && _state.Players > 1) c.DrawRect(new Rect2(_menuAt.Position.X, _menuAt.End.Y - 6, _menuAt.Size.X * leaving, 4), Ui.Txt);
        }
        x = (_setupAt.Size.X > 0f ? _setupAt.Position.X : _menuAt.Size.X > 0f ? _menuAt.Position.X : X1) - S3 - ChipWidth(_state.Difficulty, G.Diamond);
        Chip(c, new Vector2(x, chipY), ChipKind.Difficulty, _state.Difficulty, G.Diamond);
        x -= S3;
        var bar = new Rect2(barX, Top + (at.TitleH - ReadyBarH) / 2, x - barX, ReadyBarH);
        // The bar shows a box per joined slot (slots are compact); the words shorten to the room left of them.
        int n = _state.Players;
        float room = bar.Size.X - n * (IconMin * 2 + S3) - 3 * S3;
        int[] left = [.. Enumerable.Range(0, SimConstants.MaxPlayers).Where(s => _state.IsJoined(s) && !_state.IsReady(s))];
        string words;
        if (n == 0) words = ""; // P1's column says how to join
        else if (_state.Launching) words = Ui.First(room, TMin, Ui.Bold, "everyone is ready", "ready");
        else words = Ui.First(room, TMin, Ui.Bold, "waiting on " + string.Join(" ", left.Select(s => $"P{s + 1}")), $"waiting on {left.Length}", $"{left.Length} to go", "");
        if (n > 0) ReadyBar(c, bar, [.. Enumerable.Range(0, SimConstants.MaxPlayers).Select(_state.IsReady)], n, words);
        c.DrawLine(new Vector2(X0, at.Rule), new Vector2(X1, at.Rule), Ui.Rule, 1);
    }

    /// <summary>Where the title row's two hints are now (the mouse asks too), drawn as well when there is a canvas.</summary>
    private void PlaceTitle(Places at, CanvasItem? c = null, bool leaving = false)
    {
        _menuAt = _setupAt = default;
        if (_setupBy >= 0) return; // run setup covers the row
        int n = _state.Players;
        if (n == 0 || Enumerable.Range(0, SimConstants.MaxPlayers).Any(s => _state.IsJoined(s) && !_state.IsReady(s))) // ready, B only takes that back
            _menuAt = TitleKey(c, at, X1, "B", n > 1 ? "Leave" : "Menu", n > 1, leaving);
        if (n > 0) _setupAt = TitleKey(c, at, _menuAt.Size.X > 0f ? _menuAt.Position.X - S4 : X1, "Start", "Run setup", false, false);
    }

    /// <summary>A button and what it does, ending at <paramref name="right"/> on the title row: the pad's button, the keyboard's key, or both when both are here.</summary>
    private Rect2 TitleKey(CanvasItem? c, Places at, float right, string key, string words, bool hold, bool on)
    {
        bool keys = _state.Players == 0 ? Input.GetConnectedJoypads().Count == 0 : _devices.Any(d => d is { Kind: DeviceKind.KeyboardMouse }), pad = !keys || _devices.Any(d => d is { Kind: DeviceKind.Pad });
        int size = (int)IconMin;
        float w = Ui.Width(words, TMin, Ui.Bold) + (hold ? Ui.Width("hold", TMin) + S1 : 0) + (pad ? Ui.ButtonWidth(key, false, size) + S1 : 0) + (keys ? Ui.ButtonWidth(key, true, size) + S1 : 0), x = right - w, y = Top + (at.TitleH - size) / 2;
        var box = new Rect2(x, Top, w, at.TitleH);
        if (c == null) return box;
        Color col = on ? Ui.Txt : Ui.Txt2;
        if (hold) x += Ui.TextMid(c, new Vector2(x, Top), at.TitleH, "hold", TMin, Ui.Txt2) + S1;
        if (pad) x += Ui.Button(c, new Vector2(x, y), key, false, size) + S1;
        if (keys) x += Ui.Button(c, new Vector2(x, y), key, true, size) + S1;
        Ui.TextMid(c, new Vector2(x, Top), at.TitleH, words, TMin, col, Ui.Bold);
        return box;
    }

    /// <summary>
    /// Everyone is ready: the seconds left, large, over the roster nobody needs now, with a bar that runs down (user
    /// 2026-12-30: "needs a bit more visibility"); beside it what is about to start and the buttons to go now or stop it.
    /// </summary>
    private void LaunchCard(CanvasItem c, Places at)
    {
        var r = new Rect2(X0, at.Tiles[0].Position.Y - S2, X1 - X0, at.Tiles[^1].End.Y - at.Tiles[0].Position.Y + 2 * S2);
        Ui.Box(c, r, Ui.ModalBg with { A = 1f }, Ui.Focus, FocusW, RLg);
        float left = _state.Countdown, beat = left - MathF.Floor(left); // each second lands large and settles
        int px = (int)(r.Size.Y * (A11y.ReducedMotion ? 0.62f : 0.62f + 0.14f * MathF.Max(0f, beat - 0.75f) * 4f));
        string secs = $"{MathF.Max(1f, MathF.Ceiling(left)):0}", start = _state.Players == 1 ? "STARTING" : "TEAM READY";
        float numW = r.Size.Y * 0.8f, text = MathF.Max(Ui.Width(start, TTitle, Ui.Bold), Ui.Width(StepRun(), TBody)), x = r.GetCenter().X - (numW + S5 + text) / 2;
        Ui.TextAt(c, new Vector2(x, r.GetCenter().Y - S1 - Ui.Bold.GetHeight(px) / 2), secs, px, Ui.Txt, Ui.Bold, numW, HorizontalAlignment.Center);
        x += numW + S5;
        float rows = Line(TTitle) + Line(TBody) + S2 + Line(TMin), y = r.GetCenter().Y - S1 - rows / 2, room = r.End.X - S4 - x;
        Ui.Text(c, new Vector2(x, y), start, TTitle, Ui.Txt, Ui.Bold, room);
        y += Line(TTitle);
        Ui.Text(c, new Vector2(x, y), Ui.First(room, TBody, null, $"{_state.Difficulty} · {StepRun()}", _state.Difficulty), TBody, Ui.Txt2, null, room);
        y += Line(TBody) + S2;
        bool keys = _devices.Any(d => d is { Kind: DeviceKind.KeyboardMouse }), pad = !keys || _devices.Any(d => d is { Kind: DeviceKind.Pad });
        foreach ((string key, string words) in _state.Players == 1 ? new[] { ("A", "Start now"), ("B", "Wait") } : [("B", "Wait")])
        {
            float mid = y + (Line(TMin) - IconMin) / 2;
            if (pad) x += Ui.Button(c, new Vector2(x, mid), key, false, (int)IconMin) + S1;
            if (keys) x += Ui.Button(c, new Vector2(x, mid), key, true, (int)IconMin) + S1;
            x += Ui.Text(c, new Vector2(x, y), words, TMin, Ui.Txt) + S4;
        }
        c.DrawRect(new Rect2(r.Position.X + S3, r.End.Y - S3 - 2, (r.Size.X - 2 * S3) * Math.Clamp(left / _state.LaunchSeconds, 0f, 1f), 6), Ui.Txt);
    }

    /// <summary>Where run setup stands (the mouse asks too).</summary>
    private static Rect2 SetupBox(Places at)
    {
        float low = at.Tiles[0].Position.Y - S2, high = MathF.Max(S1, low - (3 * S1 + StepperH + Line(TMin) + S1));
        return new Rect2(X0 - S2, high, X1 - X0 + 2 * S2, low - high); // over the title row, above the characters
    }

    /// <summary>Run setup, opened with Start: its fields in place of the title row, framed by whoever has it, so everyone else goes on browsing.</summary>
    private void RunSetup(CanvasItem c, Places at)
    {
        List<string> fields = SetupFields();
        string on = fields.Contains(_setupOn) ? _setupOn : FieldDifficulty;
        Rect2 box = SetupBox(at);
        Ui.Box(c, box, Ui.ModalBg with { A = 1f }, Ui.PlayerColor(_setupBy), FrameW, RMd);
        float helpH = Line(TMin) * Ui.MinPx / Ui.Scaled(TMin), h = box.Size.Y - S1 - S1 - helpH - S1, y = box.Position.Y + S1 + 2, x = X0;
        const float menuW = 244;
        for (int i = 0; i < fields.Count; i++)
        {
            var r = new Rect2(x, y, fields[i] == FieldMenu ? menuW : 380, h);
            bool focus = fields[i] == on;
            StepperState Step(Func<int, bool> can) => !focus ? StepperState.Normal : !can(-1) ? StepperState.AtMin : !can(+1) ? StepperState.AtMax : StepperState.Focus;
            switch (fields[i])
            {
                case FieldMenu:
                    HoldButton(c, r, "Main menu", focus ? _edges[_setupBy].HeldFor(Btn.A) / MenuEdges.HoldSeconds : 0f, false, false, focus, Ui.IsKeyboard(_devices[_setupBy]));
                    break;
                default: Stepper(c, r, "Difficulty", _state.Difficulty, Step(_state.CanStepDifficulty)); break;
            }
            x += r.Size.X + S2;
        }
        Ladder(c, new Rect2(x + S2, y, X1 - x - S2, h));
        string help = on switch
        {
            FieldMenu => "Everyone leaves.",
            _ => DifficultyHelp(),
        };
        float hy = box.End.Y - S1 - helpH;
        Ui.Draw(c, Ui.Shape(_setupBy), new Vector2(X0, hy + (helpH - IconMin) / 2), IconMin, Ui.PlayerColor(_setupBy));
        Ui.Para(c, new Vector2(X0 + IconMin + S2, hy), $"P{_setupBy + 1} · {help}", TMin, Ui.Txt2, X1 - X0 - IconMin - S2, helpH + 1, null, 1);
    }

    /// <summary>The ladder (Q-230): one mark per step, filled up to the picked one, locked past the last open one, and what the picked step plays.</summary>
    private void Ladder(CanvasItem c, Rect2 r)
    {
        IReadOnlyList<DifficultyDef> steps = _state.Difficulties;
        int at = Math.Max(0, steps.ToList().FindIndex(d => d.Id == _state.DifficultyId));
        float gap = IconMin + S3, x = r.Position.X, y = r.Position.Y + (r.Size.Y - IconMin) / 2;
        c.DrawLine(new Vector2(x + IconMin / 2, r.GetCenter().Y), new Vector2(x + (steps.Count - 1) * gap + IconMin / 2, r.GetCenter().Y), Ui.Rule, 2);
        for (int i = 0; i < steps.Count; i++, x += gap)
        {
            var cell = new Rect2(x, y, IconMin, IconMin);
            bool open = _state.IsStepOpen(steps[i]);
            Ui.Box(c, cell, i <= at ? Ui.Txt : Ui.SlotBg with { A = 1f }, open ? Ui.Txt : Ui.LineIdle, Hair, RSm);
            if (!open) Ui.Draw(c, G.Lock, cell.Position + new Vector2(IconMin, IconMin) * 0.15f, IconMin * 0.7f, Ui.Txt2);
        }
        string plays = StepRun();
        Ui.TextMid(c, new Vector2(x + S1, r.Position.Y), r.Size.Y, Ui.First(r.End.X - x - S1, TMin, null, plays, $"{plays.Split(" + ").Length} biomes"), TMin, Ui.Txt2);
    }

    private void Roster(CanvasItem c, Places at)
    {
        float pad = S1, w = at.Tiles[0].Size.X - 2 * pad, lh = Line(TMin);
        bool roles = at.Tile >= 120; // a launch-size roster's small tiles show the name only
        int open = _state.Roster.Count(x => !_state.IsLocked(x));
        int rolePx = roles ? Ui.CommonPx(_state.Roster.Select(RoleWord), TMin, w) : TMin;
        for (int i = 0; i < _state.Entries; i++)
        {
            Rect2 r = at.Tiles[i];
            bool random = i == _state.RandomIndex, all = open == _state.Roster.Count;
            CharacterDef? ch = random ? null : _state.Roster[i];
            bool locked = ch != null && _state.IsLocked(ch);
            Ui.Box(c, r, locked ? Ui.SlotBg : Ui.Tile, Ui.LineIdle, Hair, RSm);
            int lines = !roles || random && all ? 1 : 2;
            float textY = r.End.Y - pad - lines * lh;
            var pic = new Rect2(r.Position.X + pad, r.Position.Y + pad, w, textY - r.Position.Y - pad);
            if (random) Ui.TextMid(c, pic.Position, pic.Size.Y, "?", TDisplay, Ui.Txt2, Ui.Bold, w, HorizontalAlignment.Center);
            else Figure(c, ch!, new Rect2(pic.GetCenter().X - pic.Size.Y / 2, pic.Position.Y, pic.Size.Y, pic.Size.Y), locked);
            Ui.Text(c, new Vector2(r.Position.X + pad, textY), random ? "Random" : Short(ch!.Display), TMin, locked ? Ui.Txt2 : Ui.Txt, Ui.Bold, w, HorizontalAlignment.Center);
            if (lines == 2 && random) Ui.Text(c, new Vector2(r.Position.X + pad, textY + lh), $"of {open}", TMin, Ui.Txt2, null, w, HorizontalAlignment.Center); // §20.3
            else if (lines == 2) Ui.TextAt(c, new Vector2(r.Position.X + pad, textY + lh), RoleWord(ch!), rolePx, Ui.Txt2, null, w, HorizontalAlignment.Center);
            // The four corners belong to the players' shapes, so the lock sits on the figure and NEW on the tile's top edge.
            if (locked) Ui.Draw(c, G.Lock, new Vector2(pic.GetCenter().X - IconMin / 2, pic.End.Y - IconMin - 2), IconMin, Ui.Txt);
            if (ch != null && !locked && Best(ch) is DifficultyDef won) BestMark(c, new Vector2(pic.GetCenter().X + pic.Size.Y / 2 + 1, pic.End.Y - IconMin - 1), won);
            if (ch != null && _new.Contains(ch.Id))
            {
                float nw = ChipWidth("NEW");
                Chip(c, new Vector2(r.GetCenter().X - nw / 2, r.Position.Y - ChipH / 2), ChipKind.Status, "NEW");
            }
        }
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
            if (_state.IsJoined(s)) Cursor(c, at.Tiles[_state.Cursor(s)], s);
    }

    /// <summary>
    /// A player's place on the roster: corner marks (a full frame once ready), offset per slot so four can share a tile, and
    /// their shape in a corner of its own beside the figure (P1 top left, P2 top right, P3 and P4 under those; §6.3).
    /// </summary>
    private void Cursor(CanvasItem c, Rect2 r, int s)
    {
        Color pc = Ui.PlayerColor(s);
        Rect2 o = r.Grow(2 + s * 2);
        if (_state.IsReady(s)) Ui.Frame(c, o, pc, FrameW, RSm);
        else
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 == 1, low = i > 1;
                var p = new Vector2(right ? o.End.X : o.Position.X, low ? o.End.Y : o.Position.Y);
                c.DrawLine(p, p + new Vector2(right ? -16 : 16, 0), pc, FocusW);
                c.DrawLine(p, p + new Vector2(0, low ? -16 : 16), pc, FocusW);
            }
        Ui.Draw(c, Ui.Shape(s), new Vector2(s % 2 == 0 ? r.Position.X + S1 : r.End.X - S1 - IconMin, r.Position.Y + S1 + s / 2 * (IconMin + S1)), IconMin, pc);
    }

    private void Column(CanvasItem c, int s)
    {
        Rect2 r = ColumnRect(s);
        bool kb = Ui.IsKeyboard(_devices[s]);
        if (!_state.IsJoined(s)) { FreeColumn(c, r, s); return; }
        bool ready = _state.IsReady(s);
        // The player's break tips, on or off, in the header's free end with its own button.
        float tipsW = ready ? 0 : Ui.ButtonWidth("View", kb, (int)IconMin) + S1 + Ui.Width("Tips", TMin) + S1 + IconMin;
        Rect2 body = PlayerFrame(c, r, s, ready ? FrameState.Ready : EveryoneElseReady(s) ? FrameState.Nudged : FrameState.Active, DeviceName(_devices[s]), _time, kb, reserve: tipsW);
        _tipsAt[s] = ready ? default : new Rect2(r.End.X - S3 - tipsW, r.Position.Y, tipsW, FrameHeader);
        if (!ready) TipsToggle(c, _tipsAt[s], TipsOn(_devices[s]), kb);
        // Leave ring: holding B fills a ring round the header shape (release cancels).
        float hold = !ready ? _edges[s].HeldFor(Btn.B) / LeaveSeconds : 0f;
        if (hold > 0f) c.DrawArc(r.Position + new Vector2(S3 + IconMin / 2, FrameHeader / 2), IconMin * 0.72f, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * MathF.Min(1f, hold), 24, Ui.Txt, FocusW, true);
        float x = body.Position.X, w = body.Size.X, y = body.Position.Y, hintTop = body.End.Y - HintH, lh = Line(TMin);
        CharacterDef? ch = _state.Shown(s);
        bool locked = ch != null && _state.IsLocked(ch);
        HintBar(c, new Rect2(x, hintTop, w, HintH), Hints(s, locked), kb);
        _startRow[s] = default;
        if (_modal[s] == Sheet.Weapon && ch != null)
        {
            WeaponPicker(c, s, ch, new Rect2(x, y, w, hintTop - S1 - y));
            return;
        }
        if (_modal[s] != Sheet.None)
        {
            SheetDraw(c, s, new Rect2(r.Position.X + S1, y - S1, r.Size.X - 2 * S1, hintTop - y), ch, kb);
            return;
        }

        // Portrait with the name and role beside it, then the starting weapon: the same places for every subject, locked or
        // not, so nothing jumps while browsing (user 2026-12-30).
        float ps = MathF.Min(96, (hintTop - y) * 0.3f), rx = x + ps + S2, rw = w - ps - S2, ty = y;
        var portrait = new Rect2(x, y, ps, ps);
        Ui.Box(c, portrait, locked ? Ui.SlotBg : Ui.Tile, Ui.LineIdle, Hair, RSm);
        if (ch == null) Ui.TextMid(c, portrait.Position, ps, "?", TDisplay, Ui.Txt2, Ui.Bold, ps, HorizontalAlignment.Center);
        else Figure(c, ch, portrait.Grow(-S1), locked);
        if (locked) Ui.Draw(c, G.Lock, portrait.Position + new Vector2(S1, S1), IconMin, Ui.Txt);
        ty += Ui.Para(c, new Vector2(rx, ty), ch == null ? "Random" : Short(ch.Display), TNum, locked ? Ui.Txt2 : Ui.Txt, rw, Line(TNum) + 2, Ui.Bold, 1) + S1;
        if (ch != null)
        {
            Chip(c, new Vector2(rx, ty), ChipKind.Family, RoleWord(ch), maxW: rw);
            ty += ChipH + S1;
            if (!locked && ty + lh <= y + ps + S1) // the highest step this subject has won
            {
                DifficultyDef? best = Best(ch);
                if (best != null) BestMark(c, new Vector2(rx, ty + (lh - IconMin) / 2), best);
                float bx = rx + (best != null ? IconMin + S2 : 0);
                Ui.Text(c, new Vector2(bx, ty), best == null ? "No win yet" : Ui.First(rx + rw - bx, TMin, null, $"Won {best.Display}", best.Display), TMin, Ui.Txt2, null, rx + rw - bx);
            }
        }
        y += ps + S2;
        if (ch != null)
        {
            _startRow[s] = new Rect2(x, y, w, StartRowH);
            StartRow(c, ch, s, _startRow[s], ready || locked, kb);
        }
        y += StartRowH + S2;

        // Above the hints: what it leans to. The room between belongs to the stats and the rule.
        float leansY = HasStrains ? hintTop - S1 - lh : hintTop, end = leansY - S1;
        if (ch == null) { TextBlock(c, new Rect2(x, y, w, end - y), "A random unlocked subject, shown to the team at once.", TMin, Ui.Txt); return; }
        if (HasStrains) LeansLine(c, ch, new Vector2(x, leansY), w);
        if (locked) { Unlock(c, ch, s, new Rect2(x, y, w, end - y)); return; }
        List<(string Name, string From, string To, int Sign)> mods = Mods(ch);
        if (mods.Count == 0) { Ui.Text(c, new Vector2(x, y), "Every stat at base", TMin, Ui.Txt, null, w); y += lh; }
        int most = Math.Clamp((int)((end - y - S2) / lh) - 1, 1, 3), show = mods.Count <= most ? mods.Count : most - 1;
        foreach (var m in mods.Take(show)) { StatDelta(c, new Rect2(x, y, w, lh), DeltaVariant.Inline, m.Name, m.From, m.To, "", m.Sign); y += lh; }
        if (show < mods.Count) { Ui.Text(c, new Vector2(x, y), $"+{mods.Count - show} more → Info", TMin, Ui.Txt2, null, w); y += lh; }
        c.DrawLine(new Vector2(x, y + S1 - 1), new Vector2(x + w, y + S1 - 1), Ui.Rule, 1);
        y += S2;
        RuleOrPointer(c, new Rect2(x, y, w, end - y), ch.Rule.Length > 0 ? ch.Rule : "No rule.", Ui.Txt, "Rule → Info");
    }

    private DifficultyDef? Best(CharacterDef ch) => Evolve.Core.Profile.LadderRules.BestOf(_content, _profile, ch.Id);

    /// <summary>A won step as a mark: a diamond with its letter ("N", "H", or the Ascension's number).</summary>
    private static void BestMark(CanvasItem c, Vector2 at, DifficultyDef step)
    {
        Vector2 mid = at + new Vector2(IconMin, IconMin) / 2;
        float r = IconMin * 0.62f;
        c.DrawColoredPolygon([mid + new Vector2(0, -r), mid + new Vector2(r, 0), mid + new Vector2(0, r), mid + new Vector2(-r, 0)], Ui.Txt);
        string digits = new([.. step.Display.Where(char.IsDigit)]);
        Ui.GlyphLabel(c, at, IconMin, IconMin, digits.Length > 0 ? digits : step.Display[..1], 15, Ui.Ink);
    }

    /// <summary>A slot nobody has: only the first one invites, the others wait their turn.</summary>
    private void FreeColumn(CanvasItem c, Rect2 r, int s)
    {
        if (s == Enumerable.Range(0, SimConstants.MaxPlayers).First(x => !_state.IsJoined(x)))
        {
            // The button of what is free to join: a pad's, else the keyboard's; nothing free, what to do about it.
            bool pad = _freePad, keys = !_devices.Any(d => d is { Kind: DeviceKind.KeyboardMouse });
            Rect2 body = PlayerFrame(c, r, s, FrameState.Empty, "", _time, !pad, words: pad || keys ? null : "Connect a controller to join");
            if (pad && keys)
            {
                float y = body.Position.Y + S2 + Line(TBody) + S2, x = body.Position.X;
                x += Ui.Button(c, new Vector2(x, y), "A", true) + S1;
                x += Ui.TextMid(c, new Vector2(x, y), 26, "or", TMin, Ui.Txt2) + S1;
                Ui.Button(c, new Vector2(x, y), "LMB", true);
            }
            return;
        }
        Ui.Box(c, r, Ui.Panel, Ui.LineIdle, FrameW, RMd);
        c.DrawRect(new Rect2(r.Position + new Vector2(0, FrameHeader), new Vector2(r.Size.X, Hair)), Ui.Rule);
        Ui.Draw(c, Ui.Shape(s), new Vector2(r.Position.X + S3, r.Position.Y + (FrameHeader - IconMin) / 2), IconMin, Ui.Txt2);
        Ui.TextMid(c, new Vector2(r.Position.X + S3 + IconMin + S2, r.Position.Y), FrameHeader, $"P{s + 1}", TLabel, Ui.Off, Ui.Bold);
    }

    private (string, string)[] Hints(int s, bool locked) =>
        _setupBy == s ? _state.Players > 1 ? [("LB", ""), ("RB", "Field"), ("B", "Done")] : [("", "◀▶ Change"), ("B", "Done")]
        : _modal[s] == Sheet.Weapon ? [("A", "Choose"), ("RB", "Next")]
        : _modal[s] != Sheet.None ? [("B", "Close"), ("LB", ""), ("RB", "Page")]
        : _state.IsReady(s) ? [("B", "Not ready"), ("Y", "Info")]
        : locked ? [("Y", "How to unlock"), ("X", "Ctrl")]
        : [("A", "Ready"), ("Y", "Info"), ("X", "Ctrl")];

    /// <summary>Where each column drew its starting weapon and its tips switch last (for the mouse).</summary>
    private readonly Rect2[] _startRow = new Rect2[SimConstants.MaxPlayers], _tipsAt = new Rect2[SimConstants.MaxPlayers];
    /// <summary>The keyboard player's open weapon picker: each weapon's place (for the mouse).</summary>
    private readonly List<(Rect2 Rect, int Index)> _weaponTiles = [];
    private static float StartRowH => 2 * Line(TMin) + S2;
    /// <summary>The weapon picker's columns: a few weapons get large pictures.</summary>
    private static int WeaponCols(int of) => of <= 4 ? 2 : 4;

    /// <summary>The slot starts with this one of its options.</summary>
    private void PickStart(int s, int index)
    {
        for (int k = _state.StartOptions(s).Count; k > 0 && _state.StartIndex(s) != index; k--) _state.StepStart(s, Math.Sign(index - _state.StartIndex(s)));
    }

    /// <summary>"C Tips ✓": this player's help lines in the break, on or off.</summary>
    private static void TipsToggle(CanvasItem c, Rect2 r, bool on, bool kb)
    {
        float x = r.Position.X, mid = r.Position.Y + (r.Size.Y - IconMin) / 2;
        x += Ui.Button(c, new Vector2(x, mid), "View", kb, (int)IconMin) + S1;
        x += Ui.TextMid(c, new Vector2(x, r.Position.Y), r.Size.Y, "Tips", TMin, on ? Ui.Txt : Ui.Txt2) + S1;
        if (on) Ui.Draw(c, G.Check, new Vector2(x, mid), IconMin, Ui.Txt);
        else Ui.Frame(c, new Rect2(x, mid, IconMin, IconMin).Grow(-3), Ui.Txt2, 1.5f, 2);
    }

    /// <summary>
    /// Every weapon this subject can start with, as pictures, over its column; under them the one you're on: its name, how
    /// it fires and what it does. Rows that don't fit turn over with the selection.
    /// </summary>
    private void WeaponPicker(CanvasItem c, int s, CharacterDef ch, Rect2 r)
    {
        IReadOnlyList<string> all = _state.StartOptions(s);
        int at = _state.StartIndex(s);
        float lh = Line(TMin), y = r.Position.Y + Caps(c, r.Position, "Weapon", r.Size.X) + S1, say = Line(TLabel) + 3.4f * lh; // two lines of what it does
        string count = $"{at + 1}/{all.Count}";
        Ui.Text(c, new Vector2(r.End.X - Ui.Width(count, TMin), r.Position.Y), count, TMin, Ui.Txt2);
        int cols = WeaponCols(all.Count);
        float tw = (r.Size.X - (cols - 1) * S1) / cols, th = tw / BuildModels.WeaponAspect;
        int rows = Math.Max(1, (int)((r.End.Y - say - y) / (th + S1))), page = rows * cols, first = at / page * page, pages = (all.Count + page - 1) / page;
        if (pages > 1) PageDots(c, new Vector2(r.End.X - Ui.Width(count, TMin) - S2 - pages * 16, r.Position.Y + (lh - 12) / 2), at / page, pages);
        bool mouse = Ui.IsKeyboard(_devices[s]);
        if (mouse) _weaponTiles.Clear();
        for (int i = first; i < Math.Min(all.Count, first + page); i++)
        {
            var t = new Rect2(r.Position.X + (i - first) % cols * (tw + S1), y + (i - first) / cols * (th + S1), tw, th);
            if (mouse) _weaponTiles.Add((t, i));
            Ui.Box(c, t, Ui.Tile, i == at ? Ui.Focus : Ui.LineIdle, i == at ? FocusW : Hair, RSm);
            WeaponDef wd = _content.Weapon(all[i]);
            float ph = th - 6;
            if (BuildModels.WeaponSoon(wd.Id, c, ph) is Texture2D pic) c.DrawTextureRect(pic, new Rect2(t.GetCenter() - new Vector2(ph * BuildModels.WeaponAspect, ph) / 2, new Vector2(ph * BuildModels.WeaponAspect, ph)), false);
            else if (!BuildModels.HasWeapon(wd.Id)) Ui.Draw(c, Ui.ModeIcon(wd.Tags), t.GetCenter() - new Vector2(IconMin, IconMin) / 2, IconMin, Ui.Txt2);
        }
        WeaponDef on = _content.Weapon(all[at]);
        y = r.End.Y - say;
        Ui.Text(c, new Vector2(r.Position.X, y), Ui.First(r.Size.X, TLabel, Ui.Bold, on.Display, on.ShortDisplay), TLabel, Ui.Txt, Ui.Bold, r.Size.X);
        y += Line(TLabel);
        ModeLine(c, ch, on, new Vector2(r.Position.X, y));
        y += lh;
        string does = on.Description.Length > 0 ? on.Description : Ui.WeaponStats(_content, on);
        Ui.Block b = Ui.Layout(does, TMin, r.Size.X, r.End.Y - y);
        for (int cut = does.Length; !b.Fits && (cut = does.LastIndexOf(". ", Math.Max(0, cut - 1), StringComparison.Ordinal)) > 0;) b = Ui.Layout(does[..(cut + 1)], TMin, r.Size.X, r.End.Y - y);
        if (!b.Fits) b = Ui.Layout(Ui.WeaponStats(_content, on), TMin, r.Size.X, r.End.Y - y);
        if (b.Fits) Ui.Draw(c, new Vector2(r.Position.X, y), b, Ui.Txt2, r.Size.X);
    }

    /// <summary>How a weapon fires, and its element (hollow when the subject gives it). Returns the width.</summary>
    private static float ModeLine(CanvasItem c, CharacterDef ch, WeaponDef wd, Vector2 at)
    {
        string? own = wd.Tags.FirstOrDefault(t => t.StartsWith("element:", StringComparison.Ordinal)), elem = own ?? ch.ElementFill;
        float gy = at.Y + (Line(TMin) - IconMin) / 2, x = at.X;
        Ui.Draw(c, Ui.ModeIcon(wd.Tags), new Vector2(x, gy), IconMin, Ui.Txt2);
        x += IconMin + S1;
        x += Ui.Text(c, new Vector2(x, at.Y), Ui.ModeWord(wd.Tags) is var m ? m[..1] + m[1..].ToLowerInvariant() : "", TMin, Ui.Txt2) + S2;
        if (elem != null) { Ui.Element(c, elem, new Vector2(x, gy), IconMin, own == null); x += IconMin; }
        return x - at.X;
    }

    /// <summary>The weapon the slot starts with now.</summary>
    private string StartWeapon(int s, CharacterDef ch) => _state.StartOptions(s) is { Count: > 0 } o ? o[_state.StartIndex(s)] : ch.StartingWeapons.FirstOrDefault() ?? "";

    /// <summary>
    /// The starting weapon: its picture, name and how it fires. With others to choose from, LB or RB opens them all
    /// (<see cref="WeaponPicker"/>); <paramref name="still"/>: it only says what it is (ready, or a locked subject).
    /// </summary>
    private void StartRow(CanvasItem c, CharacterDef ch, int s, Rect2 r, bool still, bool kb)
    {
        string id = StartWeapon(s, ch);
        if (!_content.HasWeapon(id)) return;
        WeaponDef wd = _content.Weapon(id);
        int of = _state.StartOptions(s).Count;
        bool choice = of > 1 && !still;
        Ui.Box(c, r, choice ? Ui.ButtonBg : Ui.Tile, Ui.LineIdle, Hair, RMd);
        float ph = r.Size.Y - S1, x = r.Position.X + S1, right = r.End.X - S2, lh = Line(TMin), top = r.Position.Y + S1;
        if (BuildModels.WeaponSoon(id, c, ph) is Texture2D pic) c.DrawTextureRect(pic, new Rect2(x, r.Position.Y + (r.Size.Y - ph) / 2, ph * BuildModels.WeaponAspect, ph), false);
        x += ph * BuildModels.WeaponAspect + S2;
        string name = Ui.First(right - x, TMin, Ui.Bold, wd.Display, wd.ShortDisplay, wd.Display.Split(' ')[^1]);
        Ui.Text(c, new Vector2(x, top), name, TMin, _state.Shown(s) is CharacterDef on && _state.IsLocked(on) ? Ui.Txt2 : Ui.Txt, Ui.Bold, right - x);
        float used = ModeLine(c, ch, wd, new Vector2(x, top + lh));
        if (!choice) return;
        // Its button (LB works too) and how many there are, if the line has room for that.
        float keys = Ui.ButtonWidth("RB", kb, (int)IconMin), by = top + lh + (lh - IconMin) / 2, room = right - x - used - S2;
        string count = $"{_state.StartIndex(s) + 1}/{of}" is var words && Ui.Width(words, TMin) + S1 + keys <= room ? words : "";
        Ui.Button(c, new Vector2(right - keys, by), "RB", kb, (int)IconMin);
        if (count.Length > 0) Ui.Text(c, new Vector2(right - keys - S1 - Ui.Width(count, TMin), top + lh), count, TMin, Ui.Txt2);
    }

    /// <summary>A locked subject (§20.3): how it unlocks, the goal and how far along it is. Research unlocks are bought in the Lab (Q-118).</summary>
    private void Unlock(CanvasItem c, CharacterDef ch, int s, Rect2 r)
    {
        Evolve.Core.Profile.UnlockCondition? u = Evolve.Core.Profile.UnlockRules.Condition(_content, ch.Id, _profile);
        float x = r.Position.X, w = r.Size.X, y = r.Position.Y;
        y += Caps(c, new Vector2(x, y), "LOCKED · " + (u?.Kind ?? "NOT AVAILABLE"), w);
        string line = u?.Line ?? "not available in this build";
        bool goal = u is { Condition.Length: > 0 };
        float detail = u is { Detail.Length: > 0 } ? Line(TMin) : 0, bar = u is { Progress: >= 0f } ? S3 + S1 : 0;
        y += TextBlock(c, new Rect2(x, y, w, Line(TBody)), line, TBody, Ui.Txt, Ui.Bold) + S1;
        if (goal) y += RuleOrPointer(c, new Rect2(x, y, w, r.End.Y - y - detail - bar), u!.Condition, Ui.Txt, "How to unlock → Info") + S1;
        if (bar > 0) { Meter(c, new Rect2(x, y + S1, w, S2), u!.Progress, Ui.PlayerColor(s)); y += bar; }
        if (detail > 0 && y + detail <= r.End.Y + 1) y += RuleOrPointer(c, new Rect2(x, y, w, r.End.Y - y), u!.Detail, Ui.Txt2, "How to unlock → Info") + S1;
        if (!goal) RuleOrPointer(c, new Rect2(x, y, w, r.End.Y - y), ch.Rule, Ui.Txt2, "Rule → Info");
    }

    /// <summary>Per-player break tips (build legibility round 3): on / off, toggled with View, saved per device.</summary>
    public Func<DeviceId?, bool> TipsOn { get; set; } = _ => true;
    public Action<DeviceId?, bool> SetTips { get; set; } = (_, _) => { };

    /// <summary>"Leans: ◯ Cryo strain" / "Leans: ◯ Volt · ◯ Neural strains": a strain always has its white ring and the word
    /// "strain", so "Cryo" here can't be read as the element (review 2026-12-13 U8). Without the room, the rings and names alone.</summary>
    private void LeansLine(CanvasItem c, CharacterDef ch, Vector2 at, float maxW)
    {
        if (ch.StrainLean.Length == 0) { Ui.Text(c, at, "Leans: no strain", TMin, Ui.Txt2, null, maxW); return; }
        string[] names = [.. ch.StrainLean.Select(StrainName)];
        float marks = names.Length * (IconMin + S1);
        string head = "Leans: ", tail = names.Length == 1 ? " strain" : " strains", all = string.Join(" · ", names);
        if (Ui.Width(head + all + tail, TMin) + marks > maxW) head = "";
        if (Ui.Width(head + all + tail, TMin) + marks > maxW) tail = "";
        float x = at.X + (head.Length > 0 ? Ui.Text(c, at, head, TMin, Ui.Txt2) : 0);
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0) x += Ui.Text(c, new Vector2(x, at.Y), " · ", TMin, Ui.Txt2);
            x += Ui.TagMark(c, ch.StrainLean[i], new Vector2(x, at.Y + (Line(TMin) - IconMin) / 2), IconMin, Ui.Txt2) + S1;
            x += Ui.Text(c, new Vector2(x, at.Y), names[i], TMin, Ui.Txt2, null, MathF.Max(S4, at.X + maxW - x));
        }
        if (tail.Length > 0) Ui.Text(c, new Vector2(x, at.Y), tail, TMin, Ui.Txt2);
    }

    /// <summary>Strains come with the first mutations: a step without them doesn't mention any (Q-230).</summary>
    private bool HasStrains => Evolve.Core.Profile.LadderRules.HasKind(_content, _state.CurrentDifficulty, MutationKind.Serum);

    private string StrainName(string tag) => _content.StrainForTag(tag)?.Display ?? tag;

    /// <summary>Info or Controls inside the player's own column: titled pages with dots, split where the text runs out of room (never "…").</summary>
    private void SheetDraw(CanvasItem c, int s, Rect2 r, CharacterDef? ch, bool kb)
    {
        const char Mark = '\u0001'; // "\u0001button\u0001words": a row with the button's picture
        static string Row(string key, string words) => $"{Mark}{key}{Mark}{words}";
        var pages = new List<(string Head, List<string> Text)>();
        if (_modal[s] == Sheet.Controls)
        {
            pages.Add((kb ? "Keyboard + mouse" : "Controller", kb
                ? [Row("WASD", "Move"), Row("hold LMB", "Fire, aim with the mouse"), Row("Space", "Dash"), Row("E", "Interact")]
                : [Row("LS", "Move"), Row("RS", "Aim"), Row("RT", "Fire / focus"), Row("LT", "Dash"), Row("LB", "Interact")]));
            pages.Add(("Tips", [Row("View", "Help lines in the break"), Row("hold View", "In a break: label everything")]));
            pages.Add(("Settings", ["Aim assist, deadzones, hold or toggle and remapping arrive with per-player settings."]));
        }
        else if (ch == null) pages.Add(("How it works", ["Picks one of your unlocked subjects when you ready, and shows it to the team at once."]));
        else
        {
            if (_state.IsLocked(ch))
            {
                Evolve.Core.Profile.UnlockCondition? u = Evolve.Core.Profile.UnlockRules.Condition(_content, ch.Id, _profile);
                bool goal = u is { Condition.Length: > 0 };
                pages.Add(("How to unlock", [u == null ? "Not available in this build." : $"{u.Kind}: {u.Line}", u?.Condition ?? "", u?.Detail ?? "",
                    goal ? "Checked at the end of each run." : "Unlocks are bought in the LAB (main menu)."])); // first for a locked subject (§20.3)
            }
            pages.Add(("How it plays", [ch.Description, ch.Rule]));
            List<string> stats = [.. Mods(ch).Select(m => $"{(m.Sign < 0 ? "▼" : "▲")} {m.Name} {m.From} → {m.To}")];
            pages.Add(("Stats", [.. stats.Count > 0 ? stats : ["Every stat at base"], $"Weapon slots: {ch.WeaponSlots}"]));
            IReadOnlyList<string> starts = _state.StartOptions(s);
            foreach (WeaponDef wd in (starts.Count > 1 ? [StartWeapon(s, ch)] : ch.StartingWeapons).Where(_content.HasWeapon).Select(_content.Weapon))
                pages.Add(("Starting weapon", [$"{wd.Display} · {Ui.ModeWord(wd.Tags).ToLowerInvariant()}", wd.Description]));
            if (HasStrains) pages.Add(("Leans to", [ch.StrainLean.Length == 0 ? "No strain: build anything." : string.Join(", ", ch.StrainLean.Select(StrainName)) + (ch.StrainLean.Length == 1 ? " strain" : " strains")]));
        }
        // Sections share a page while they fit.
        float w = r.Size.X - 2 * S4, room = r.Size.Y - Line(TLabel) - S2 - S3 - S2, used = 0, lh = Line(TMin);
        var shown = new List<List<(string Text, bool Head)>> { new() };
        float KeysW() => pages.SelectMany(p => p.Text).Where(t => t.Length > 0 && t[0] == Mark).Select(t => t.Split(Mark)[1]).Select(k => k.StartsWith("hold ", StringComparison.Ordinal) ? Ui.Width("hold", TMin) + S1 + Ui.ButtonWidth(k[5..], kb, 26) : Ui.ButtonWidth(k, kb, 26)).DefaultIfEmpty(0).Max();
        float keysW = KeysW();
        float RowH(string t) => MathF.Max(26, Ui.Layout(t.Split(Mark)[2], TMin, w - keysW - S2, 9999).Height) + S2;
        void Put(string text, bool head, float h)
        {
            if (used + h > room && shown[^1].Count > 0) { shown.Add([]); used = 0; }
            shown[^1].Add((text, head));
            used += h;
        }
        foreach ((string head, List<string> text) in pages)
        {
            string[] rows = [.. text.Where(t => t.Length > 0)];
            float first = rows.Length == 0 ? 0 : rows[0][0] == Mark ? RowH(rows[0]) : Ui.Layout(rows[0], TMin, w, 9999).Height;
            if (used + lh + S1 + first > room && shown[^1].Count > 0) { shown.Add([]); used = 0; } // a heading never ends a page
            Put(head, true, lh + S1);
            foreach (string t in rows) Put(t, false, t[0] == Mark ? RowH(t) : Ui.Layout(t, TMin, w, 9999).Height + S1);
            used += S2;
        }
        _page[s] = Math.Clamp(_page[s], 0, shown.Count - 1);
        string title = _modal[s] == Sheet.Controls ? "CONTROLS" : ch == null ? "RANDOM" : Short(ch.Display).ToUpperInvariant();
        Rect2 b = Modal(c, r, title, _page[s], shown.Count, false);
        float y = b.Position.Y;
        foreach ((string t, bool head) in shown[_page[s]])
        {
            if (head && y > b.Position.Y) y += S2;
            if (t[0] == Mark)
            {
                string[] row = t.Split(Mark);
                float kx = b.Position.X, h = RowH(t) - S2;
                string key = row[1];
                if (key.StartsWith("hold ", StringComparison.Ordinal)) { kx += Ui.TextMid(c, new Vector2(kx, y), 26, "hold", TMin, Ui.Txt2) + S1; key = key[5..]; }
                Ui.Button(c, new Vector2(kx, y), key, kb);
                Ui.Block words = Ui.Layout(row[2], TMin, w - keysW - S2, 9999);
                Ui.Draw(c, new Vector2(b.Position.X + keysW + S2, y + MathF.Max(0, (26 - words.Pitch) / 2)), words, Ui.Txt, w - keysW - S2);
                y += h + S2;
                continue;
            }
            y += head ? Caps(c, new Vector2(b.Position.X, y), t, b.Size.X) + S1 : TextBlock(c, new Rect2(b.Position.X, y, b.Size.X, 9999), t, TMin, Ui.Txt) + S1;
        }
    }

    /// <summary>A rule or goal in the room it has (wrapped, then the 20 px floor and the narrow face); when it doesn't fit, a pointer to Info. Returns the height.</summary>
    private static float RuleOrPointer(CanvasItem c, Rect2 r, string text, Color color, string pointer)
    {
        if (r.Size.Y < Ui.MinPx || text.Length == 0) return 0;
        Ui.Block b = Ui.Layout(text, TMin, r.Size.X, r.Size.Y);
        if (b.Fits) return Ui.Draw(c, r.Position, b, color, r.Size.X);
        Ui.Text(c, r.Position, pointer, TMin, Ui.Txt2, null, r.Size.X);
        return Line(TMin);
    }

    private bool EveryoneElseReady(int s)
    {
        if (_state.Players < 2 || _state.IsReady(s)) return false;
        for (int o = 0; o < SimConstants.MaxPlayers; o++)
            if (o != s && _state.IsJoined(o) && !_state.IsReady(o)) return false;
        return true;
    }

    /// <summary>What the subject changes from the base stats: name (with its element, "Aimed" or "Auto" when it's only for those), before, after, better or worse.</summary>
    private List<(string Name, string From, string To, int Sign)> Mods(CharacterDef ch)
    {
        var list = new List<(string, string, string, int)>();
        foreach (ModifierDef m in ch.Modifiers)
        {
            if (!_content.Stats.Contains(m.Stat)) continue;
            StatDef st = _content.Stats.Get(m.Stat);
            bool pct = st.Format == StatFormat.Percent;
            float from = st.Default, to = m.Op == ModifierOp.Flat || pct ? from + m.Value : from * (1f + m.Value);
            string Show(float v) => pct ? (v * 100f).ToString(st.Default == 0f ? "+0.#;-0.#;0" : "0.#", CultureInfo.InvariantCulture) + "%"
                : v.ToString(st.Default == 0f ? "+0.##;-0.##;0" : "0.##", CultureInfo.InvariantCulture);
            string name = st.Display;
            foreach (string tag in m.Filter?.All ?? []) name = $"{Capital(tag[(tag.IndexOf(':') + 1)..])} {name.ToLowerInvariant()}";
            list.Add((name, Show(from), Show(to), Math.Sign(m.Value)));
        }
        return list;
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    internal static string Short(string display) => display.Contains('"') ? display.Split('"')[1] : display;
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
        float side = Mathf.Min(r.Size.X, r.Size.Y) * 0.96f;
        if (Portraits.Get(ch.Id, c, side) is Texture2D live)
        {
            float lcx = r.GetCenter().X, lby = r.End.Y, ls = r.Size.Y / 120f;
            if (ring is Color lrc)
            {
                var lp = new Vector2[25];
                for (int i = 0; i < 25; i++) lp[i] = new Vector2(lcx + MathF.Cos(i * Mathf.Tau / 24) * 38 * ls, lby - 3 * ls + MathF.Sin(i * Mathf.Tau / 24) * 8 * ls);
                c.DrawPolyline(lp, lrc, 3, true);
            }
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
