using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Menus;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Profile;
using Evolve.Ui;
using Evolve.Ui.Router;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

public enum MenuAction { None, Play, Playtest, Quit, Back, Resume }

/// <summary>
/// The title and main menu (ui-ux.md §18, Proposed): a "Press any button" title at launch (Q-104: that device joins
/// select as P1), then PLAY · SCENARIOS (temporary) · HELP (topics from help.json + content) · SETTINGS (global, live,
/// saved in the profile) · QUIT (hold A, or press twice). One shared focus with no owner (Q-105): every connected device
/// drives it, read keyboard first then pads by index, and the first press in a frame wins. Glyphs follow the device used
/// last; the mouse takes focus only after it moves.
/// </summary>
public sealed partial class MainMenu
{
    /// <summary>
    /// The pages are screens on a router (design-system §9, N1 Issue 21): <c>screen/title</c>, <c>screen/menu</c>,
    /// <c>screen/help</c>, <c>screen/playtest</c>, <c>screen/settings</c>, <c>screen/lab</c>, <c>screen/codex</c>, each painted by the plug-in
    /// registered under its ID in <see cref="_pages"/>. The list's items are rows in <c>presentation/menu.json</c>, whose
    /// IDs say what choosing them does: LAB after PLAY when the Lab has a host (M4, §20.5, <c>cond/lab-host</c>); SCENARIOS
    /// only while playtest.json has scenarios (dropping the file removes it, §18.10, <c>cond/playtest-scenarios</c>).
    /// </summary>
    private string[] Shown => [.. UiHost.MenuRows.Shown(UiHost.Registry.RowConditions, _rowView.Set(RowConds.LabHost, Lab != null).Set(RowConds.CodexHost, Codex != null).Set(RowConds.PlaytestScenarios, Playtest.Scenarios.Length > 0)).Select(r => r.Id)];

    private readonly FlagView _rowView = new();
    private readonly UiRouter _router = new(UiHost.Registry.Screens.Has);
    private readonly Dictionary<string, Action<UiCanvas>> _pages = new(StringComparer.Ordinal);
    private static RowDef Row(string id) => UiHost.MenuRows.Get(id) ?? new RowDef(id, 0, id, "", "", "", false);

    /// <summary>The page on screen (the router's base).</summary>
    private string _page => _router.Base ?? ScreenIds.Menu;

    /// <summary>Show page <paramref name="id"/> (a screen ID); an unregistered ID is ignored and reported by the router.</summary>
    private void Go(string id) => _router.Go(id);

    /// <summary>Whether this menu draws <paramref name="id"/> (for --screen).</summary>
    public bool HasPage(string id) => _pages.ContainsKey(id);
    private const float TapMin = 0.3f, TapMax = 1.5f, MouseSlop = 8f;

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly GameSettings _settings;
    private readonly Dictionary<DeviceId, MenuEdges> _edges = new();
    private readonly Dictionary<DeviceId, double> _seenAt = new();
    private readonly MenuEdges _scriptEdges = new();
    private readonly Queue<string> _script = new();
    private double _scriptWait;
    private string _focus = CoreUi.Play;
    private int _row;
    private MenuEdges? _holdBy; // a hold belongs to the device that started it (§18.2)
    private float _hold;        // 0–1
    private double _tapAt = -99; // press-twice: the first tap's time (§18.6)
    private DeviceId? _last;
    private List<DeviceId> _devices = [];
    private double _time;
    private string _toast = "";
    private double _toastUntil;
    private double _shakeUntil;
    private bool _titleArmed;

    public MainMenu(Node parent, GameSettings settings)
    {
        _settings = settings;
        _layer = new CanvasLayer { Layer = 6, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
        // The page plug-ins by screen ID (rule 9: an add-on page is one more entry, no enum edit).
        _pages[ScreenIds.Title] = PaintTitle;
        _pages[ScreenIds.Menu] = PaintMain;
        _pages[ScreenIds.Help] = PaintHelp;
        _pages[ScreenIds.Playtest] = PaintPlaytest;
        _pages[ScreenIds.Settings] = PaintSettings;
        _pages[ScreenIds.Lab] = PaintLab;
        _pages[ScreenIds.Codex] = PaintCodex;
        foreach (string p in _router.Problems) GD.PrintErr(p);
    }

    /// <summary>Open the menu on page <paramref name="id"/> (agents' --screen). False when this menu has no such page.</summary>
    public bool OpenScreen(string id)
    {
        if (!_pages.ContainsKey(id)) return false;
        if (id == ScreenIds.Title) { OpenTitle(); return true; }
        Open();
        if (id == ScreenIds.Menu) return true;
        _focus = Shown.Contains(id) ? id : _focus;
        if (id == ScreenIds.Help) OpenHelp();
        else if (id == ScreenIds.Lab && Lab != null) OpenLab();
        else if (id == ScreenIds.Codex && Codex != null) OpenCodex();
        else if (id == ScreenIds.Playtest) { Go(id); _ptRow = 0; _ptPage = 0; }
        else if (id == ScreenIds.Settings) { Go(id); _row = 0; _setPage = 0; }
        return true;
    }

    /// <summary>A setting changed (◀ / ▶ or reset; "" = all): the client applies it live.</summary>
    public Action<string> Changed { get; set; } = _ => { };

    /// <summary>Settings was left (B): the client saves if something changed.</summary>
    public Action LeftSettings { get; set; } = () => { };

    /// <summary>Whether a window size fits the screen (only those are offered, §18.5).</summary>
    public Func<string, bool> FitsScreen { get; set; } = _ => true;

    /// <summary>Version · milestone · content.</summary>
    public string BuildLine { get; set; } = "";

    /// <summary>Profile load notices (restored backup, skipped add-on IDs): a card on the first home visit (§18.7).</summary>
    public List<string> Notices { get; } = [];

    /// <summary>The device that confirmed the last action (PLAY joins it); null for scripted presses.</summary>
    public DeviceId? ActedBy { get; private set; }

    /// <summary>The device that pressed a button on the title: it joins select as P1 (Q-104).</summary>
    public DeviceId? TitleDevice { get; private set; }

    public bool Visible => _layer.Visible;

    /// <summary>Trailer capture (<c>--trailer</c> without <c>--demo</c>): the live backdrop alone, no title or menu on top.</summary>
    internal void HideForCapture() => _layer.Visible = false;

    /// <summary>The live 3D scene is showing behind the menu (MenuScene.cs): paint scrims over it instead of the flat background.</summary>
    public Func<bool> SceneBehind { get; set; } = () => false;

    /// <summary>The scene is on its way or here: the title and home stand at the left from the first frame, so nothing jumps when it appears.</summary>
    public Func<bool> SceneComing { get; set; } = () => false;

    /// <summary>0–1: how near the scene is; under 1 a thin line along the bottom shows it.</summary>
    public Func<float> SceneProgress { get; set; } = () => 1f;

    /// <summary>Launch: the "Press any button" title first.</summary>
    public void OpenTitle()
    {
        Open();
        Go(ScreenIds.Title);
        _titleArmed = false;
        TitleDevice = null;
    }

    /// <summary>The menu, focus on PLAY (back from results or select: never the title, §18.1).</summary>
    public void Open()
    {
        _embedded = false;
        Players = 0;
        _embeddedResult = MenuAction.None;
        _layer.Layer = 6;
        _layer.Visible = true;
        Go(ScreenIds.Menu);
        _focus = CoreUi.Play;
        CancelHold();
        _mouse = new Vector2(-1, -1);
        foreach (MenuEdges e in _edges.Values) e.Reset(); // a hold that brought us here must be released first (§18.1)
        _scriptEdges.Reset();
    }

    /// <summary>
    /// The pause menu's HELP / SETTINGS (pause-menu §2, Issue 5): the same page, drawn under the disconnect overlay. B on the
    /// page returns <see cref="MenuAction.Back"/> (Settings saves first, as always); Start / Esc returns
    /// <see cref="MenuAction.Resume"/>.
    /// </summary>
    public void OpenPage(bool settings, int players = 0)
    {
        Open();
        Players = players;
        _embedded = true;
        _layer.Layer = 5;
        _focus = settings ? ScreenIds.Settings : ScreenIds.Help;
        Choose(null);
    }

    private bool _embedded;
    /// <summary>The run's players while HELP / SETTINGS is open from pause (0: the main menu, no text cap).</summary>
    private int Players { get; set; }
    private MenuAction _embeddedResult;

    public void Close()
    {
        _embedded = false;
        _layer.Layer = 6;
        _layer.Visible = false;
        _canvas.Position = Vector2.Zero;
        if (DisplayServer.GetName() != "headless") Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Scripted presses (agents' screenshots, the self-test): "A down down A", "wait:0.5", "hold:A". The title takes the first.</summary>
    public void Script(string keys)
    {
        foreach (string k in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries)) _script.Enqueue(k);
    }

    /// <summary>Per frame. Every connected device drives the same menu (Q-105).</summary>
    public MenuAction Update(double delta, IEnumerable<DeviceId> devices, bool keyboardSuppressed)
    {
        _time += delta;
        if (!Visible) return MenuAction.None;
        ActedBy = null;
        // Keyboard first, then pads by index: the fixed order that breaks same-frame ties (§18.2).
        _devices = devices.OrderBy(d => d.Kind == DeviceKind.KeyboardMouse ? -1 : d.Index).ToList();
        foreach (DeviceId gone in _edges.Keys.Where(d => !_devices.Contains(d)).ToList())
        {
            if (_holdBy == _edges[gone]) CancelHold();
            _edges.Remove(gone);
            _seenAt.Remove(gone);
            if (gone.Kind == DeviceKind.Pad) Toast("Controller disconnected");
        }
        RunScript(delta);
        _scriptEdges.Update(default, (float)delta);
        foreach (DeviceId d in _devices)
        {
            if (!_edges.TryGetValue(d, out MenuEdges? e))
            {
                _edges[d] = e = new MenuEdges(); // primed on its first update: a button held while plugging doesn't fire
                _seenAt[d] = _time;
                if (d.Kind == DeviceKind.Pad && _time > 0.5) Toast("Controller connected");
            }
            e.Update(MenuButtons.Read(d, keyboardSuppressed), (float)delta);
        }
        MenuAction act = MenuAction.None;
        if (_page == ScreenIds.Title) TitleInput(keyboardSuppressed);
        else
        {
            bool acted = false;
            act = Handle(_scriptEdges, null, ref acted);
            foreach (DeviceId d in _devices)
                if (act == MenuAction.None) act = Handle(_edges[d], d, ref acted);
            if (act == MenuAction.None) act = Mouse(delta, acted);
            if (act == MenuAction.None) act = UpdateHold();
            if (_embeddedResult != MenuAction.None) { act = _embeddedResult; _embeddedResult = MenuAction.None; }
        }
        if (_time < _shakeUntil && !(_page == ScreenIds.Settings && OnAccessibility)) // the Accessibility page shakes only its preview pane
        {
            float k = (float)((_shakeUntil - _time) / 0.3) * _settings.Fraction(GameSettings.Shake) * 8f; // preview at the new strength
            _canvas.Position = new Vector2(MathF.Sin((float)_time * 90f), MathF.Cos((float)_time * 70f)) * k;
        }
        else _canvas.Position = Vector2.Zero;
        _canvas.QueueRedraw();
        return act;
    }

    private void RunScript(double dt)
    {
        if (_script.Count == 0) return;
        if (_scriptWait > 0) { _scriptWait -= dt; return; }
        string k = _script.Dequeue();
        if (k.StartsWith("wait:", StringComparison.Ordinal)) { _scriptWait = double.Parse(k[5..], CultureInfo.InvariantCulture); return; }
        bool hold = k.StartsWith("hold:", StringComparison.Ordinal);
        Btn b = (hold ? k[5..] : k).ToLowerInvariant() switch
        {
            "up" => Btn.Up, "down" => Btn.Down, "left" => Btn.Left, "right" => Btn.Right, "a" => Btn.A, "b" => Btn.B,
            "x" => Btn.X, "y" => Btn.Y, "lb" => Btn.LB, "rb" => Btn.RB, "view" => Btn.View, _ => Btn.Start,
        };
        if (hold) _scriptEdges.InjectHold(b);
        else _scriptEdges.Inject(b);
        _scriptWait = 0.15;
    }

    private static bool AnyInput(MenuEdges e)
    {
        for (int b = 0; b <= (int)Btn.Start; b++) if (e.Pressed((Btn)b)) return true;
        return e.StepX != 0 || e.StepY != 0;
    }

    // ------------------------------------------------------------------ title (§18.1, Q-104)

    /// <summary>The QA probe sends the engine real key events without a window.</summary>
    public bool RealInputHeadless { get; set; }

    /// <summary>Any pad button, any key or a click dismisses the title; that device becomes P1 in select.</summary>
    private void TitleInput(bool keyboardSuppressed)
    {
        if (AnyInput(_scriptEdges)) { DismissTitle(null); return; }
        if (DisplayServer.GetName() == "headless" && !RealInputHeadless) return;
        bool any = Input.IsAnythingPressed();
        if (!_titleArmed) { _titleArmed = !any; return; } // whatever was held at launch must be released first
        if (!any) return;
        foreach (DeviceId d in _devices.Where(d => d.Kind == DeviceKind.Pad))
        {
            bool pressed = Input.GetJoyAxis(d.Index, JoyAxis.TriggerLeft) > 0.6f || Input.GetJoyAxis(d.Index, JoyAxis.TriggerRight) > 0.6f;
            for (int b = 0; b < (int)JoyButton.SdlMax && !pressed; b++) pressed = Input.IsJoyButtonPressed(d.Index, (JoyButton)b);
            if (pressed) { DismissTitle(d); return; }
        }
        // A key or a mouse button. Not F11 / Alt+Enter (fullscreen) or the console key (§18.1); sticks never count (drift).
        if (Input.IsPhysicalKeyPressed(Key.F11) || Input.IsPhysicalKeyPressed(Key.Alt) || Input.IsPhysicalKeyPressed(Key.Quoteleft)) return;
        if (!keyboardSuppressed && (Input.IsAnythingPressed() && !AnyPadButton())) DismissTitle(DeviceId.KeyboardMouse);
    }

    private bool AnyPadButton()
    {
        foreach (int pad in Input.GetConnectedJoypads())
            for (int b = 0; b < (int)JoyButton.SdlMax; b++)
                if (Input.IsJoyButtonPressed(pad, (JoyButton)b)) return true;
        return false;
    }

    private void DismissTitle(DeviceId? by)
    {
        TitleDevice = by;
        if (by != null) _last = by;
        Go(ScreenIds.Menu);
        _focus = CoreUi.Play;
        foreach (MenuEdges e in _edges.Values) e.Reset(); // the press is swallowed
        _mouse = new Vector2(-1, -1);
    }

    // ------------------------------------------------------------------ input

    /// <summary>One device's presses. Only the first device with input this frame acts (§18.2).</summary>
    private MenuAction Handle(MenuEdges e, DeviceId? d, ref bool acted)
    {
        if (acted || !AnyInput(e)) return MenuAction.None;
        acted = true;
        if (d != null) _last = d;
        ActedBy = d;
        HideCursor(); // pad or key input hides the cursor; mouse movement brings it back
        // Esc is "Start" in the shared key map; here it means back (§18.2), and a pad's Start does nothing.
        bool back = e.Pressed(Btn.B) || (d is { Kind: DeviceKind.KeyboardMouse } && e.Pressed(Btn.Start));
        if (_embedded && e.Pressed(Btn.Start)) // pause: Start / Esc always resumes (pause-menu §2)
        {
            if (_page == ScreenIds.Settings) LeftSettings();
            return MenuAction.Resume;
        }
        int page = e.StepX != 0 ? e.StepX : e.Pressed(Btn.RB) ? 1 : e.Pressed(Btn.LB) ? -1 : 0;
        if (Notices.Count > 0 && _page == ScreenIds.Menu && e.Pressed(Btn.A)) { Notices.Clear(); return MenuAction.None; } // A dismisses the card first
        switch (_page)
        {
            case ScreenIds.Menu:
                if (e.StepY != 0) MoveFocus(Shown[Math.Clamp(Array.IndexOf(Shown, _focus) + e.StepY, 0, Shown.Length - 1)]);
                else if (e.Pressed(Btn.A)) return Choose(e);
                else if (back) MoveFocus(CoreUi.Quit); // never quits on a tap
                break;
            case ScreenIds.Help:
                if (e.StepY != 0) MoveTopic(e.StepY);
                else if (page != 0) TurnHelpPage(page);
                else if (e.Pressed(Btn.A)) TurnHelpPage(+1); // A reads on (§18.4)
                else if (back) Back();
                break;
            case ScreenIds.Playtest:
                if (_toolsEditing && _ptRow == ToolsRow) ToolsInput(e, back);
                else if (e.StepY != 0) MoveScenario(e.StepY);
                else if (page != 0 && (_ptRow != 0 || e.StepX == 0)) StepGroup(page);
                else if (page != 0) TurnGuidePage(page);
                else if (e.Pressed(Btn.A)) return LaunchScenario();
                else if (back) Back();
                break;
            case ScreenIds.Lab:
                LabInput(e, back);
                break;
            case ScreenIds.Codex:
                CodexInput(e, back);
                break;
            case ScreenIds.Settings:
                if (e.StepY != 0) MoveRow(e.StepY);
                else if (e.StepX != 0) StepRow(e.StepX);
                else if (e.Pressed(Btn.RB) || e.Pressed(Btn.LB)) SettingsPage(e.Pressed(Btn.RB) ? 1 : -1);
                else if (e.Pressed(Btn.A) && _row == ResetRow) StartHold(e);
                else if (back) Back();
                break;
        }
        return MenuAction.None;
    }

    private MenuAction Choose(MenuEdges? e)
    {
        switch (_focus)
        {
            case CoreUi.Play: return MenuAction.Play;
            case ScreenIds.Playtest: Go(ScreenIds.Playtest); _ptRow = 0; _ptPage = 0; break;
            case ScreenIds.Help: OpenHelp(); break;
            case ScreenIds.Lab: OpenLab(); break;
            case ScreenIds.Codex: OpenCodex(); break;
            case ScreenIds.Settings: Go(ScreenIds.Settings); _row = 0; _setPage = 0; break;
            default:
                if (Row(_focus).Hold) return StartHold(e);
                if (_pages.ContainsKey(_focus)) Go(_focus); // a page an add-on registered (no built-in set-up)
                break;
        }
        CancelHold();
        return MenuAction.None;
    }

    private void MoveFocus(string to)
    {
        if (to != _focus) CancelHold();
        _focus = to;
    }

    private void Back()
    {
        if (_page == ScreenIds.Settings) LeftSettings();
        if (_embedded) { _embeddedResult = MenuAction.Back; CancelHold(); return; }
        if (_page == ScreenIds.Codex) CloseCodex();
        _focus = Shown.Contains(_page) ? _page : CoreUi.Play; // a page's ID is its row's
        Go(ScreenIds.Menu);
        CancelHold();
    }

    // ------------------------------------------------------------------ hold / press twice (§18.6)

    /// <summary>A pressed on QUIT or Reset: starts the device's hold, or completes a press-twice.</summary>
    private MenuAction StartHold(MenuEdges? e)
    {
        double since = _time - _tapAt;
        if (since >= TapMin && since <= TapMax) { CancelHold(); return Complete(); }
        if (since < TapMin) return MenuAction.None; // a mash, ignored
        _tapAt = _time;
        _holdBy = e;
        return MenuAction.None;
    }

    private MenuAction UpdateHold()
    {
        bool target = _page == ScreenIds.Menu && _focus == CoreUi.Quit || _page == ScreenIds.Settings && _row == ResetRow || LabHoldTarget;
        if (!target) { CancelHold(); return MenuAction.None; }
        if (_time - _tapAt > TapMax) _tapAt = -99;
        float held = _holdBy?.HeldFor(Btn.A) ?? 0f;
        if (_scriptEdges.HeldFor(Btn.A) > 0f) held = _scriptEdges.HeldFor(Btn.A); // a scripted hold:A completes at once
        if (_mouseHoldItem == (_page switch { ScreenIds.Menu => Array.IndexOf(Shown, CoreUi.Quit), ScreenIds.Lab => LabUnlockHit, _ => ResetRow })) held = MathF.Max(held, _mouseHeld);
        _hold = MathF.Min(1f, held / MenuEdges.HoldSeconds);
        if (_hold < 1f) return MenuAction.None;
        CancelHold();
        return Complete();
    }

    private MenuAction Complete()
    {
        if (_page == ScreenIds.Menu) return MenuAction.Quit;
        if (_page == ScreenIds.Lab) { LabBuy(); return MenuAction.None; }
        _settings.ResetAll();
        Changed("");
        Toast("Settings reset");
        return MenuAction.None;
    }

    private void CancelHold()
    {
        _holdBy = null;
        _hold = 0;
        _tapAt = -99;
        _mouseHoldItem = -1;
    }

    /// <summary>The ring's fill: the hold, or half after a first tap.</summary>
    private float Ring => MathF.Max(_hold, _tapAt > 0 ? 0.5f : 0f);

    // ------------------------------------------------------------------ settings rows (§18.5)

    /// <summary>The Settings page, an index into the data's pages (ui-ux §20.7.1): the first is GENERAL, with "Reset all settings".</summary>
    private int _setPage;
    private IReadOnlyList<SettingDef> Rows => GameSettings.OnPage(GameSettings.Pages[_setPage]);
    private bool OnAccessibility => GameSettings.Pages[_setPage] == GameSettings.Accessibility;
    /// <summary>"Reset to defaults" sits on GENERAL only and resets every page; the others have no such row.</summary>
    private int ResetRow => _setPage == 0 ? Rows.Count : -100;
    private int LastRow => _setPage == 0 ? Rows.Count : Rows.Count - 1;

    private bool Enabled(int row) => row == ResetRow || row >= 0 && row < Rows.Count && !(Rows[row].Key == GameSettings.WindowSize && _settings.On(GameSettings.Fullscreen));

    private void SettingsPage(int dir)
    {
        int to = Math.Clamp(_setPage + dir, 0, GameSettings.Pages.Length - 1); // no wrap
        if (to == _setPage) return;
        _setPage = to;
        _row = 0;
        _previewAt = _time;
        CancelHold();
    }

    private Func<string, bool>? Allowed(SettingDef d) => d.Key == GameSettings.WindowSize ? FitsScreen : null;

    private void MoveRow(int dir)
    {
        int r = _row + dir;
        while (r >= 0 && r <= LastRow && !Enabled(r)) r += dir; // disabled rows are skipped
        if (r < 0 || r > LastRow) return;
        _previewAt = _time;
        _row = r;
        CancelHold();
    }

    private void StepRow(int dir)
    {
        if (_row == ResetRow || _row >= Rows.Count || !Enabled(_row)) return;
        SettingDef d = Rows[_row];
        if (!_settings.Step(d.Key, dir, Allowed(d))) return;
        if (d.Key == GameSettings.Shake) _shakeUntil = _time + 0.3;
        _previewAt = _time;
        Changed(d.Key);
    }

    // ------------------------------------------------------------------ mouse (§18.2)

    private Vector2 _mouse = new(-1, -1), _mouseFrom = new(-1, -1);
    private bool _mouseDown, _rightDown, _mouseActive;
    private float _mouseHeld;
    private int _mouseHoldItem = -1;
    /// <summary>Click targets, filled while painting: Item ≥ 0 = an item/row/topic/scenario; -2 = back; -1 = paging by Dir.</summary>
    private readonly List<(Rect2 Rect, int Item, int Dir)> _hits = [];

    private MenuAction Mouse(double dt, bool acted)
    {
        if (_fakeMouse == null && (DisplayServer.GetName() == "headless" || !_canvas.IsInsideTree())) return MenuAction.None;
        Vector2 m = _fakeMouse?.At ?? _canvas.ToDesign(_canvas.GetViewport().GetMousePosition());
        bool down = _fakeMouse?.Left ?? Input.IsMouseButtonPressed(MouseButton.Left), right = _fakeMouse == null && Input.IsMouseButtonPressed(MouseButton.Right);
        bool click = down && !_mouseDown, rclick = right && !_rightDown;
        _mouseDown = down;
        _rightDown = right;
        if (_mouse.X < 0) _mouseFrom = m; // the first frame after opening only notes where it is
        _mouse = m;
        if (m.DistanceTo(_mouseFrom) >= MouseSlop) { _mouseActive = true; _mouseFrom = m; Input.MouseMode = Input.MouseModeEnum.Visible; }
        _mouseHeld = down ? _mouseHeld + (float)dt : 0f;
        if (!down) _mouseHoldItem = -1;
        if (acted) return MenuAction.None;
        if (click || rclick) { _mouseActive = true; _last = DeviceId.KeyboardMouse; ActedBy = DeviceId.KeyboardMouse; Input.MouseMode = Input.MouseModeEnum.Visible; }
        if (rclick) { if (_page == ScreenIds.Menu) MoveFocus(CoreUi.Quit); else Back(); return MenuAction.None; }
        if (!_mouseActive) return MenuAction.None; // a resting cursor never steals focus from a pad
        (Rect2 Rect, int Item, int Dir)? hit = null;
        foreach (var h in _hits) if (h.Rect.HasPoint(m)) hit = h;
        if (hit is not { } t) return MenuAction.None;
        _last = DeviceId.KeyboardMouse;
        if (t.Item >= 0)
            switch (_page) // hover focuses
            {
                case ScreenIds.Menu: MoveFocus(Shown[t.Item]); break;
                case ScreenIds.Settings when _row != t.Item && Enabled(t.Item): _row = t.Item; CancelHold(); break;
                case ScreenIds.Lab: LabMouse(t.Item, t.Dir, false); break;
                case ScreenIds.Codex: CodexMouse(t.Item, t.Dir, false); break;
            }
        if (!click) return MenuAction.None;
        if (Notices.Count > 0 && _page == ScreenIds.Menu) { Notices.Clear(); return MenuAction.None; }
        if (t.Item == -2) { Back(); return MenuAction.None; }
        switch (_page)
        {
            case ScreenIds.Menu:
                if (Shown[t.Item] == CoreUi.Quit) { MenuAction a = StartHold(null); _mouseHoldItem = t.Item; return a; }
                return Choose(null);
            case ScreenIds.Help:
                if (t.Item >= 0) { _topic = t.Item; _topicPage = 0; }
                else TurnHelpPage(t.Dir);
                break;
            case ScreenIds.Playtest:
                if (t.Item <= -10) { ToolsClick(-10 - t.Item, t.Dir); break; } // a tools-pane row
                if (t.Item >= 0 && t.Item == _ptRow && t.Dir == 1) return LaunchScenario(); // the Launch button
                if (t.Item == -3) { StepGroup(t.Dir); break; }
                if (t.Item >= 0) { _ptRow = t.Item; _ptPage = 0; }
                else TurnGuidePage(t.Dir);
                break;
            case ScreenIds.Lab:
                LabMouse(t.Item, t.Dir, true);
                break;
            case ScreenIds.Codex:
                CodexMouse(t.Item, t.Dir, true);
                break;
            case ScreenIds.Settings:
                if (t.Item >= SettingsTabHit) SettingsPage(t.Item - SettingsTabHit - _setPage);
                else if (t.Item == ResetRow) { StartHold(null); _mouseHoldItem = ResetRow; }
                else if (t.Dir != 0) StepRow(t.Dir);
                break;
        }
        return MenuAction.None;
    }

    private void HideCursor()
    {
        _mouseActive = false;
        _mouseFrom = _mouse;
        if (DisplayServer.GetName() != "headless" && Visible) Input.MouseMode = Input.MouseModeEnum.Hidden;
    }

    private void Toast(string text)
    {
        _toast = text;
        _toastUntil = _time + 2.0;
    }

    /// <summary>
    /// Text-fit probe (self-test): every page state to draw once: title, home, each Help topic page, each Playtest entry,
    /// both Settings pages with each row focused, each Lab tab and every codex entry (when they have a host).
    /// </summary>
    internal List<(string Name, Action Show)> ProbeStates(IEnumerable<DeviceId> devices)
    {
        _devices = [.. devices];
        var states = new List<(string, Action)>
        {
            ("title", () => { Open(); Go(ScreenIds.Title); }),
            ("home", () => { Open(); _focus = Lab != null ? ScreenIds.Lab : CoreUi.Play; }),
        };
        for (int t = 0; t < Topics.Count; t++)
            for (int p = 0; p < ShownTopic(t).Pages.Count; p++)
            {
                int tt = t, pp = p;
                states.Add(($"help {Topics[t].Title} {p + 1}", () => { Open(); Go(ScreenIds.Help); _topic = tt; _topicPage = pp; }));
            }
        for (int i = 0; i < GuidePageCount; i++)
        {
            int page = i;
            states.Add((i == 0 ? "playtest 0" : $"playtest 0 page {i + 1}", () => { Open(); Go(ScreenIds.Playtest); ShowPlaytestRow(0, 0); _ptPage = page; }));
        }
        states.Add(("playtest tools", () => { Open(); Go(ScreenIds.Playtest); ShowPlaytestRow(0, ToolsRow); }));
        for (int g = 0; g < Playtest.Groups.Length; g++)
            for (int i = 0; i < Playtest.InGroup(Playtest.Groups[g].Id).Length; i++)
            {
                int group = g, row = FirstScenarioRow + i;
                states.Add(($"playtest {Playtest.Groups[g].Id} {i + 1}", () => { Open(); Go(ScreenIds.Playtest); ShowPlaytestRow(group, row); }));
            }
        for (int pg = 0; pg < GameSettings.Pages.Length; pg++)
        {
            int n = GameSettings.OnPage(GameSettings.Pages[pg]).Count + (pg == 0 ? 1 : 0);
            for (int r = 0; r < n; r++)
            {
                int ppg = pg, rr = r;
                states.Add(($"settings {GameSettings.Pages[pg]} row {r}", () => { Open(); Go(ScreenIds.Settings); _setPage = ppg; _row = rr; _previewAt = _time - 0.55; }));
            }
        }
        if (Lab != null)
            for (int t = 0; t < LabRules.Kinds.Count + 1; t++)
            {
                int tt = t;
                states.Add(($"lab tab {t}", () => { Open(); OpenLab(); _labTab = tt; _labCard = -1; FocusLabCard(0); }));
            }
        if (Codex != null) states.AddRange(CodexProbeStates());
        return states;
    }

    /// <summary>Redraw now (the probe draws a state without running input).</summary>
    internal void Redraw() => _canvas.QueueRedraw();

    // ------------------------------------------------------------------ headless check (self-test)

    /// <summary>
    /// Walks the title and every page with scripted presses at <paramref name="pads"/> connected pads (plus the
    /// keyboard): every help topic and page, every playtest entry, every setting stepped, reset held, quit by hold and
    /// by press-twice, play. Returns (passed, expected). Pass a scratch <see cref="GameSettings"/>: nothing here saves.
    /// </summary>
    public (int Passed, int Expected) Exercise(int pads)
    {
        int checks = 0, expected = 0;
        void Check(bool ok) { expected++; if (ok) checks++; }
        var devices = Enumerable.Range(0, pads).Select(i => DeviceId.Pad(90 + i)).Append(DeviceId.KeyboardMouse).ToList();
        foreach (SettingDef d in GameSettings.All) Check(d.Labels.Length == d.Values.Length && _settings.Label(d.Key).Length > 0);
        int Run(string keys)
        {
            Script(keys);
            for (int f = 0, after = 0; f < 6000 && after < 3; f++) // until the script has drained, plus a few frames
            {
                MenuAction a = Update(1.0 / 60.0, devices, false);
                if (a != MenuAction.None) return (int)a;
                if (_script.Count == 0 && _scriptWait <= 0) after++;
            }
            return 0;
        }
        OpenTitle();
        Run("Start");
        Check(_page == ScreenIds.Menu && _focus == CoreUi.Play);
        // Help: every topic, every page.
        Run("down down A");
        Check(_page == ScreenIds.Help);
        int pagesSeen = 0;
        for (int t = 0; t < Topics.Count; t++)
        {
            for (int p = 0; p < ShownTopic(t).Pages.Count; p++)
            {
                if (_topic == t && _topicPage == p && HelpPageLines(ShownTopic(t).Pages[p]) > 0) pagesSeen++;
                if (p < ShownTopic(t).Pages.Count - 1) Run("RB");
            }
            Run("down");
        }
        Check(pagesSeen == Enumerable.Range(0, Topics.Count).Sum(t => ShownTopic(t).Pages.Count));
        Run("B up A"); // home (focus HELP), up, SCENARIOS
        Check(_page == ScreenIds.Playtest);
        int entries = 0;
        for (int i = 0; i < PlaytestEntries; i++) { if (_ptRow == i && PlaytestLines(i) > 0) entries++; Run("down"); }
        Check(entries == PlaytestEntries);
        int seen = GroupScenarios.Length;
        for (int g = 1; g < Playtest.Groups.Length; g++) { Run("RB"); Check(_ptGroup == g && _ptRow == FirstScenarioRow && PlaytestLines(_ptRow) > 0); seen += GroupScenarios.Length; }
        Check(seen == Playtest.Scenarios.Length); // every scenario is in a list
        if (Playtest.Groups.Length > 1) { Run("right"); Check(_ptGroup == 0); }
        Run("B down down A"); // home (focus SCENARIOS), down down, SETTINGS
        Check(_page == ScreenIds.Settings);
        string before = string.Join(",", _settings.ToDictionary().OrderBy(k => k.Key).Select(k => k.Value));
        Run(string.Join(' ', Enumerable.Repeat("left down", Rows.Count + 1)));
        Check(before != string.Join(",", _settings.ToDictionary().OrderBy(k => k.Key).Select(k => k.Value)));
        Check(_row == ResetRow);
        // SOUND: RB opens it; every volume steps down.
        Run("RB");
        Check(GameSettings.Pages[_setPage] == GameSettings.Sound && _row == 0);
        Run("left down left down left down left");
        Check(new[] { GameSettings.Master, GameSettings.Music, GameSettings.Effects, GameSettings.Interface }.All(k => _settings.Get(k) == "90"));
        // ACCESSIBILITY (§20.7.1): RB opens it; every row steps (shake down, the rest up); LB back; Reset covers every page.
        Run("RB");
        Check(OnAccessibility && _row == 0 && Rows.Count == 4);
        Run("left down right down right down right right");
        Check(!_settings.IsDefault(GameSettings.Shake) && _settings.On(GameSettings.FlashReduction) && _settings.On(GameSettings.ReducedMotion) && _settings.Get(GameSettings.TextScale) == "130");
        Check(PreviewLines() > 0);
        Run("LB LB");
        Check(_setPage == 0);
        Run(string.Join(' ', Enumerable.Repeat("down", Rows.Count + 1)));
        Run("hold:A");
        Check(GameSettings.All.All(d => _settings.IsDefault(d.Key)));
        Run("B down"); // home, focus SETTINGS → QUIT
        Check(_page == ScreenIds.Menu && _focus == CoreUi.Quit);
        Check(Run("A wait:2") == 0 && Run("hold:A") == (int)MenuAction.Quit); // a tap alone never quits; the hold does
        Open();
        Check(Run("down down down down A wait:0.5 A") == (int)MenuAction.Quit); // press twice
        Open();
        Check(Run("A") == (int)MenuAction.Play);
        Close();
        return (checks, expected);
    }

    // ================================================================== drawing (§18.3, 1280×800, 3% inset x 38–1242)

    private bool Kb => _last is { Kind: DeviceKind.KeyboardMouse } || (_last == null && (!_devices.Any(d => d.Kind == DeviceKind.Pad) || _devices.Any(d => d.Kind == DeviceKind.KeyboardMouse) && Ui.LastUsed is { Kind: DeviceKind.KeyboardMouse }));

    /// <summary>The frame every page shares (mockups §0.1): the inset, the title row's top, the hint bar's bottom.</summary>
    private const float X0 = 38, X1 = 1242, Top = 24, Bottom = 776, HelpEnd = 728;
    private const string GameTitle = "EVOLVE ESCAPE";
    private const int Wordmark = 80; // no type token yet (mockups §1 asks for type.wordmark)
    private static bool Big => Ui.TextScale > 1.2f;

    private void Paint(UiCanvas c)
    {
        using var text = Ui.TextFor(Players); // Q-182: only the pages opened from pause know a team
        _hits.Clear();
        if (!_embedded && SceneBehind()) PaintScrim(c, reading: _page != ScreenIds.Title && _page != ScreenIds.Menu);
        else Backdrop(c, new Vector2(Ui.W, Ui.H));
        if (_pages.TryGetValue(_page, out Action<UiCanvas>? paint)) paint(c); // the page's plug-in
        _router.FirstFrame(_page);
        PaintProgress(c);
        if (_time < _toastUntil)
        {
            float w = Ui.Width(_toast, TBody) + 2 * S3 + 2;
            Kit.Kit.Toast(c, new Rect2((Ui.W - w) / 2, 96, w, ToastH), _toast); // under the device chips (§18.3)
        }
    }

    /// <summary>
    /// Keeps text readable over the live scene: the title and home shade only the left column (where their text is) and
    /// thin bands at the top and bottom; the reading pages (help, settings, Lab, codex, playtest) dim all of it.
    /// </summary>
    public static void PaintScrim(UiCanvas c, bool reading)
    {
        var dark = Ui.Surface0;
        if (reading) { c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), dark with { A = 0.92f }); return; }
        void Fade(Rect2 r, float left, float right, float top, float bottom) => c.DrawPolygon(
            [r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y)],
            [dark with { A = left * top }, dark with { A = right * top }, dark with { A = right * bottom }, dark with { A = left * bottom }]);
        float x0 = -c.Offset.X / c.DesignScale, y0 = -c.Offset.Y / c.DesignScale, w = c.DesignSize.X, h = c.DesignSize.Y;
        c.DrawRect(new Rect2(x0, y0, 320 - x0, h), dark with { A = 0.82f });
        Fade(new Rect2(320, y0, 480, h), 0.82f, 0f, 1f, 1f);
        Fade(new Rect2(x0, y0, w, 120), 1f, 1f, 0.6f, 0f);
        Fade(new Rect2(x0, y0 + h - 130, w, 130), 1f, 1f, 0f, 0.75f);
    }

    /// <summary>The hint bar, ending at y 776.</summary>
    private void HintBar(UiCanvas c, List<(string, string)> items) => Kit.Kit.HintBar(c, new Rect2(X0, Bottom - HintH, X1 - X0, HintH), items, Kb);

    /// <summary>The help line (type.body, text.2), ending at y 728: only what the row and its hints don't say already (playtest 2026-12-26: "less is better"). Returns its top.</summary>
    private static float HelpLine(UiCanvas c, string s, float bottom = HelpEnd)
    {
        float y = bottom - Line(TBody);
        Ui.Text(c, new Vector2(X0, y), s, TBody, Ui.Txt2, null, X1 - X0);
        return y;
    }

    private void PaintTitle(UiCanvas c)
    {
        // Over the live scene the title stands where home's does (the fight is on the right); without it, centred.
        bool scene = SceneBehind() || SceneComing();
        float tx = scene ? 80 : 0, tw = scene ? 560 : Ui.W;
        HorizontalAlignment ta = scene ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        if (scene) PaintWordmark(c);
        else Ui.TextMid(c, new Vector2(0, 170), 132, GameTitle, Wordmark, Ui.Txt, Ui.Bold, tw, ta);
        float a = A11y.Pulse(_time, 0.4f); // 60↔100% at 1 Hz, no flash; static with reduced motion (§20.7.3)
        float y = 520;
        Ui.Text(c, new Vector2(tx, y), "Press any button", TTitle, Ui.Txt with { A = a }, Ui.Bold, tw, ta);
        Ui.Text(c, new Vector2(tx, y + Line(TTitle) + S2), "controller, keyboard or mouse", TMin, Ui.Txt2, null, tw, ta);
        if (BuildLine.Length > 0) Ui.Text(c, new Vector2(X1 - Ui.Width(BuildLine, TMin), Bottom - Line(TMin)), BuildLine, TMin, Ui.Off);
    }

    /// <summary>The title's wordmark over the picture or the live scene (the loading screen draws the same one).</summary>
    public static void PaintWordmark(UiCanvas c) =>
        GlowText(c, new Vector2(80, 136), 108, GameTitle, Wordmark, 560);

    /// <summary>What still loads behind the title and home: a thin line along the window's bottom edge, gone when it's done.</summary>
    private void PaintProgress(UiCanvas c)
    {
        float done = SceneProgress();
        if (_embedded || done >= 1f) return;
        float x = -c.Offset.X / c.DesignScale, y = -c.Offset.Y / c.DesignScale + c.DesignSize.Y;
        c.DrawRect(new Rect2(x, y - 3, c.DesignSize.X * done, 3), Ui.Txt2);
    }

    private void PaintMain(UiCanvas c)
    {
        if (BuildLine.Length > 0) Ui.Text(c, new Vector2(X1 - Ui.Width(BuildLine, TMin), Top), BuildLine, TMin, Ui.Off);
        DeviceChips(c, MathF.Max(56, Top + Line(TMin) + S1));
        // At 130% the wordmark steps down and the rows start higher (mockups §1).
        GlowText(c, new Vector2(80, 136), Big ? 92 : 108, GameTitle, Big ? 64 : Wordmark);
        string[] shown = Shown;
        float top = Big ? 292 : 328, end = HelpEnd - Line(TBody) - S2; // the rows end above the help line whatever the text size
        float rh = MathF.Min(MathF.Max(52, Line(TLabel) + 20), (end - top) / Math.Max(6, shown.Length) - S2);
        for (int row = 0; row < shown.Length; row++)
        {
            string i = shown[row];
            RowDef def = Row(i);
            var r = new Rect2(64, top + row * (rh + S2), 360, rh);
            _hits.Add((r, row, 0));
            bool on = i == _focus;
            if (def.Hold && on) HoldButton(c, r, def.Label, _hold, _tapAt > 0, irreversible: false, focus: true, Kb, glass: true);
            else TankRow(c, r, def.Label, focus: on);
            float cx = r.End.X - TankCap(rh) - S2, cy = r.Position.Y + (rh - ChipH) / 2;
            if (def.Badge.Length > 0) { cx -= ChipWidth(def.Badge); Chip(c, new Vector2(cx, cy), ChipKind.Status, def.Badge); cx -= S1; } // e.g. SCENARIOS's TEMP
            if (i == ScreenIds.Lab) LabItemBadges(c, cx, cy);
        }
        RowDef focused = Row(_focus);
        if (!focused.Hold) // a hold says what to do on the button itself
        {
            float y = HelpLine(c, focused.Help);
            if (_focus == ScreenIds.Lab)
                Research(c, new Vector2(X0 + Ui.Width(focused.Help, TBody), y), Lab!.Profile().ResearchData.ToString(CultureInfo.InvariantCulture) + (Lab.ReadOnly() ? " (read-only)" : ""), TBody, Ui.Txt2);
        }
        if (Notices.Count > 0) NoticeCard(c);
        HintBar(c, focused.Hold ? [("↑↓", "Move")] : [("A", "Select"), ("↑↓", "Move")]);
    }

    /// <summary>
    /// The LAB row's right end (§20.5): 🔓 n when n unlocks are affordable, else 🔒 n still locked (M4 Issue 7: the
    /// locked count), and a NEW chip while the profile has unseen unlocks.
    /// </summary>
    private void LabItemBadges(UiCanvas c, float x, float y)
    {
        if (Lab == null) return;
        ProfileData p = Lab.Profile();
        int afford = LabRules.Affordable(Lab.Content, p), locked = LabRules.Locked(Lab.Content, p);
        if (LabRules.NewInstalled(Lab.Content, p).Length > 0)
        {
            x -= ChipWidth("NEW");
            Chip(c, new Vector2(x, y), ChipKind.Status, "NEW");
            x -= S1;
        }
        if (afford == 0 && locked == 0) return;
        string n = (afford > 0 ? afford : locked).ToString(CultureInfo.InvariantCulture), glyph = afford > 0 ? G.Unlock : G.Lock;
        Chip(c, new Vector2(x - ChipWidth(n, glyph), y), ChipKind.Count, n, glyph);
    }

    /// <summary>One chip per connected device, right-aligned; the newest gets a white frame for 2 s. Those past the fourth (and past
    /// the row's width) are counted in a "+n" chip.</summary>
    private void DeviceChips(UiCanvas c, float y)
    {
        DeviceId[] all = [.. _devices.OrderBy(d => d.Kind == DeviceKind.KeyboardMouse ? 99 : d.Index)];
        float h = MathF.Max(32, Line(TMin) + 6);
        float Wide(DeviceId d) => S2 + 26 + S2 + Ui.Width(DeviceName(d), TMin, Ui.Bold) + S3;
        int show = all.Length;
        while (show > 1 && all.Take(show).Sum(d => Wide(d) + S2) + (show < all.Length ? ChipWidth("+9") + S2 : 0) > X1 - 430) show--;
        float x = X1;
        if (show < all.Length)
        {
            string more = $"+{all.Length - show}";
            x -= ChipWidth(more);
            Chip(c, new Vector2(x, y + (h - ChipH) / 2), ChipKind.Count, more);
            x -= S2;
        }
        foreach (DeviceId d in all.Take(show).Reverse())
        {
            float w = Wide(d);
            x -= w;
            var r = new Rect2(x, y, w, h);
            bool fresh = _seenAt.TryGetValue(d, out double at) && _time - at < 2.0 && at > 0.5;
            Ui.Box(c, r, Ui.SlotBg, fresh ? Ui.Focus : Ui.LineFrame, fresh ? FrameW : Hair, RSm);
            DeviceIcon(c, new Vector2(x + S2, y + (h - 20) / 2), d.Kind == DeviceKind.KeyboardMouse);
            Ui.TextMid(c, new Vector2(x + S2 * 2 + 26, y), h, DeviceName(d), TMin, Ui.Txt, Ui.Bold);
            x -= S2;
        }
    }

    private static string DeviceName(DeviceId d)
    {
        if (d.Kind == DeviceKind.KeyboardMouse) return "Keyboard";
        string n = d.Index < 16 ? Input.GetJoyName(d.Index) : "";
        if (n.Contains("Steam Deck", StringComparison.OrdinalIgnoreCase)) return "Steam Deck";
        if (n.Contains("PS", StringComparison.Ordinal) || n.Contains("Sony", StringComparison.OrdinalIgnoreCase) || n.Contains("DualSense", StringComparison.OrdinalIgnoreCase)) return "PS pad";
        if (n.Contains("Xbox", StringComparison.OrdinalIgnoreCase) || n.Contains("XInput", StringComparison.OrdinalIgnoreCase)) return "Xbox pad";
        return "Pad";
    }

    /// <summary>A drawn pad or keyboard pictogram, about 26 × 20 (no font glyphs).</summary>
    private static void DeviceIcon(CanvasItem c, Vector2 p, bool keyboard)
    {
        if (keyboard)
        {
            Ui.Frame(c, new Rect2(p + new Vector2(0, 3), new Vector2(26, 15)), Ui.Txt2, 1.5f, 3);
            for (int i = 0; i < 4; i++) c.DrawRect(new Rect2(p + new Vector2(4 + i * 5, 7), new Vector2(3, 3)), Ui.Txt2);
            c.DrawRect(new Rect2(p + new Vector2(7, 12), new Vector2(12, 2.5f)), Ui.Txt2);
            return;
        }
        Ui.Frame(c, new Rect2(p + new Vector2(0, 3), new Vector2(26, 15)), Ui.Txt2, 1.5f, 7);
        c.DrawLine(p + new Vector2(5, 10.5f), p + new Vector2(10, 10.5f), Ui.Txt2, 1.5f);
        c.DrawLine(p + new Vector2(7.5f, 8), p + new Vector2(7.5f, 13), Ui.Txt2, 1.5f);
        c.DrawCircle(p + new Vector2(19, 9), 1.8f, Ui.Txt2);
        c.DrawCircle(p + new Vector2(21.5f, 12.5f), 1.8f, Ui.Txt2);
    }

    private void NoticeCard(UiCanvas c)
    {
        float th = Line(TLabel) + S2 + S3;
        Ui.Block b = Ui.Layout(string.Join(" ", Notices), TMin, 482 - 2 * S4, 5 * Line(TMin), null, 5);
        var r = new Rect2(X1 - 482, 300, 482, th + b.Height + HintH + S5 + S3);
        Rect2 body = TankModal(c, r, "PROFILE");
        Ui.Draw(c, body.Position, b, Ui.Txt, body.Size.X);
        Kit.Kit.HintBar(c, new Rect2(body.Position.X, r.End.Y - HintH - S4, body.Size.X, HintH), [("A", "Dismiss")], Kb);
    }

    /// <summary>The title row (x 38–1242, y 24–72): the title left, an optional note right, the 1 px rule under it. Returns the body's top.</summary>
    private static float Header(UiCanvas c, string title, string right = "", float rightW = 700)
    {
        float h = MathF.Max(48, Line(TTitle)), rw = right.Length > 0 ? MathF.Min(Ui.Width(right, TBody), rightW) : 0;
        Ui.TextMid(c, new Vector2(X0, Top), h, title, TTitle, Ui.Txt, Ui.Bold, X1 - X0 - rw - S4);
        if (rw > 0) Ui.TextMid(c, new Vector2(X1 - rw, Top), h, right, TBody, Ui.Txt2, null, rw, HorizontalAlignment.Right);
        float ry = Top + h + S4;
        c.DrawLine(new Vector2(X0, ry), new Vector2(X1, ry), Ui.Rule, 1);
        return ry + S3;
    }

    private void PaintSettings(UiCanvas c)
    {
        float top = SettingsHeader(c, "for everyone · saved when you leave");
        if (OnAccessibility) { PaintAccessibility(c, top); return; }
        // Rows x 160–1120 at 48 px, pitch 56; at bigger text they share the room above the help line.
        const float x = 160, w = 960;
        float hb = SettingsFooter(c), end = hb - Line(TBody) - S2, resetH = HoldH;
        int heads = 1, n = Rows.Count;
        for (int i = 1; i < n; i++) if (Rows[i].Group != Rows[i - 1].Group) heads++;
        float pitch = MathF.Min(MathF.Max(48, StepperH) + S2, (end - top - resetH - heads * (Line(TMin) + S1)) / n);
        float rh = pitch - (pitch >= 56 ? S2 : S1);
        float y = top;
        for (int i = 0; i < n; i++)
        {
            SettingDef d = Rows[i];
            if (i == 0 || d.Group != Rows[i - 1].Group) y += Caps(c, new Vector2(x, y), d.Group, w) + S1;
            SettingRow(c, new Rect2(x, y, w, rh), i);
            y += pitch;
        }
        bool on = _row == ResetRow;
        if (ResetRow >= 0)
        {
            var reset = new Rect2(x, y, 420, resetH);
            HoldButton(c, reset, "Reset all settings", on ? _hold : 0f, on && _tapAt > 0, irreversible: true, focus: on, Kb, glass: true);
            _hits.Add((reset, ResetRow, 0));
        }
        if (!on) HelpLine(c, Rows[_row].Help, hb);
        HintBar(c, on ? [("↑↓", "Move"), ("LB", ""), ("RB", "Page"), ("B", "Back")] : [("↑↓", "Move"), ("◀▶", "Change"), ("LB", ""), ("RB", "Page"), ("B", "Back")]);
        _hits.Add((new Rect2(900, Bottom - HintH, X1 - 900, HintH), -2, 0));
    }

    /// <summary>One setting: a stepper (percent settings with their pips), or a disabled row while it can't change. Mouse: a click on ◀ / ▶ steps.</summary>
    private void SettingRow(UiCanvas c, Rect2 r, int i)
    {
        SettingDef d = Rows[i];
        _hits.Add((r, i, 0));
        if (!Enabled(i)) { TankRow(c, r, d.Label, "native", disabled: true); return; } // window size while fullscreen
        bool on = i == _row, canL = _settings.CanStep(d.Key, -1, Allowed(d)), canR = _settings.CanStep(d.Key, +1, Allowed(d));
        bool muted = d.Key is GameSettings.Master or GameSettings.Music or GameSettings.Effects or GameSettings.Interface && _settings.On(GameSettings.Mute);
        string value = muted ? "muted" : _settings.Label(d.Key);
        Stepper(c, r, d.Label, value, !on ? StepperState.Normal : !canL ? StepperState.AtMin : !canR ? StepperState.AtMax : StepperState.Focus, glass: true);
        if (d.Kind == SettingKind.Percent)
        {
            int pips = (int)MathF.Round(_settings.Fraction(d.Key) * 10);
            float px = r.End.X - 420, my = r.GetCenter().Y;
            for (int k = 0; k < 10; k++)
            {
                var p = new Rect2(px + k * 20, my - 5, 17, 10);
                Color pip = on ? Ui.Ink : Ui.Txt; // dark on a lit row
                if (k < pips) c.DrawRect(p, muted ? pip with { A = 0.4f } : pip);
                else Ui.Frame(c, p, on ? pip with { A = 0.6f } : Ui.Txt2, 1, 1);
            }
        }
        float vw = MathF.Min(r.Size.X * 0.5f, MathF.Max(120, Ui.Width(value, TLabel, Ui.Bold) + 64)), vx = r.End.X - vw - StepperInset(r.Size.Y, true); // the stepper's own value width
        _hits.Add((new Rect2(vx - 16, r.Position.Y, 48, r.Size.Y), i, -1));
        _hits.Add((new Rect2(r.End.X - 48, r.Position.Y, 48, r.Size.Y), i, +1));
    }

    /// <summary>The "Coming later" line at the foot of both pages (Q-106). Returns where the help line above it ends.</summary>
    private static float SettingsFooter(UiCanvas c)
    {
        float y = HelpEnd + S2 - Line(TMin);
        Ui.Text(c, new Vector2(X0, y), "Coming later: " + string.Join(" · ", GameSettings.ComingLater), TMin, Ui.Off, null, X1 - X0);
        return y - S1;
    }

    private static void Arrow(CanvasItem c, Vector2 m, int dir, Color col) =>
        c.DrawColoredPolygon([m + new Vector2(dir * 8, 0), m + new Vector2(-dir * 6, -8), m + new Vector2(-dir * 6, 8)], col);
}
