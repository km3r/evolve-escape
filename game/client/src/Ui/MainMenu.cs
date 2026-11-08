using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Profile;
using Godot;

namespace Evolve.Client.Ui;

public enum MenuAction { None, Play, Quit }

/// <summary>
/// The main menu (ui-ux.md §18, Proposed 2026-11-08): PLAY → join/character select (the confirming device joins as P1),
/// HELP (4 pages, no scrolling), SETTINGS (global, live, saved in the profile) and QUIT (hold A, or press twice).
/// One shared focus with no owner (Q-105): every connected device drives it, read keyboard first then pads by index, and
/// the first press in a frame wins. Glyphs follow the device used last; the mouse takes focus only after it moves.
/// </summary>
public sealed class MainMenu
{
    private enum Page { Main, Help, Settings }

    private static readonly string[] Items = ["PLAY", "HELP", "SETTINGS", "QUIT"];
    private const int Quit = 3;
    private const float TapMin = 0.3f, TapMax = 1.5f, MouseSlop = 8f, BlockGap = 18f;

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly GameSettings _settings;
    private readonly Dictionary<DeviceId, MenuEdges> _edges = new();
    private readonly Dictionary<DeviceId, double> _seenAt = new();
    private readonly MenuEdges _scriptEdges = new();
    private readonly Queue<string> _script = new();
    private double _scriptWait;
    private Page _page;
    private int _focus, _helpPage, _row;
    private MenuEdges? _holdBy; // a hold belongs to the device that started it (§18.2)
    private float _hold;        // 0–1
    private double _tapAt = -99; // press-twice: the first tap's time (§18.6)
    private DeviceId? _last;
    private List<DeviceId> _devices = [];
    private double _time;
    private string _toast = "";
    private double _toastUntil;
    private double _shakeUntil;

    public MainMenu(Node parent, GameSettings settings)
    {
        _settings = settings;
        _layer = new CanvasLayer { Layer = 6, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
    }

    /// <summary>A setting changed (◀ / ▶ or reset; "" = all): the client applies it live.</summary>
    public Action<string> Changed { get; set; } = _ => { };

    /// <summary>Settings was left (B): the client saves if something changed.</summary>
    public Action LeftSettings { get; set; } = () => { };

    /// <summary>Whether a window size fits the screen (only those are offered, §18.5).</summary>
    public Func<string, bool> FitsScreen { get; set; } = _ => true;

    /// <summary>Top-right build line (version · milestone · content).</summary>
    public string BuildLine { get; set; } = "";

    /// <summary>Profile load notices (restored backup, skipped add-on IDs): a card on the first home visit (§18.7).</summary>
    public List<string> Notices { get; } = [];

    /// <summary>The device that confirmed the last action (PLAY joins it as P1); null for scripted presses.</summary>
    public DeviceId? ActedBy { get; private set; }

    public bool Visible => _layer.Visible;

    public void Open()
    {
        _layer.Visible = true;
        _page = Page.Main;
        _focus = 0;
        CancelHold();
        _mouse = new Vector2(-1, -1);
        foreach (MenuEdges e in _edges.Values) e.Reset(); // a hold that brought us here must be released first (§18.1)
        _scriptEdges.Reset();
    }

    public void Close()
    {
        _layer.Visible = false;
        _canvas.Position = Vector2.Zero;
        if (DisplayServer.GetName() != "headless") Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Scripted presses (agents' screenshots, the self-test): "down down A", "wait:0.5", "hold:A".</summary>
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
        bool acted = false;
        MenuAction act = Handle(_scriptEdges, null, ref acted);
        foreach (DeviceId d in _devices)
        {
            if (!_edges.TryGetValue(d, out MenuEdges? e))
            {
                _edges[d] = e = new MenuEdges(); // primed on its first update: a button held while plugging doesn't fire
                _seenAt[d] = _time;
                if (d.Kind == DeviceKind.Pad && _time > 0.5) Toast("Controller connected");
            }
            e.Update(MenuButtons.Read(d, keyboardSuppressed), (float)delta);
            if (act == MenuAction.None) act = Handle(e, d, ref acted);
        }
        if (act == MenuAction.None) act = Mouse(delta, acted);
        if (act == MenuAction.None) act = UpdateHold();
        if (_time < _shakeUntil)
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
        if (Notices.Count > 0 && _page == Page.Main && e.Pressed(Btn.A)) { Notices.Clear(); return MenuAction.None; } // A dismisses the card first
        switch (_page)
        {
            case Page.Main:
                if (e.StepY != 0) MoveFocus(Math.Clamp(_focus + e.StepY, 0, Items.Length - 1));
                else if (e.Pressed(Btn.A)) return Choose(e);
                else if (back) MoveFocus(Quit); // never quits on a tap
                break;
            case Page.Help:
                if (e.StepX != 0 || e.Pressed(Btn.LB) || e.Pressed(Btn.RB))
                    _helpPage = Math.Clamp(_helpPage + (e.StepX != 0 ? e.StepX : e.Pressed(Btn.RB) ? 1 : -1), 0, HelpPages.Count - 1);
                else if (back) Back();
                break;
            case Page.Settings:
                if (e.StepY != 0) MoveRow(e.StepY);
                else if (e.StepX != 0) StepRow(e.StepX);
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
            case 0: return MenuAction.Play;
            case 1: _page = Page.Help; _helpPage = _last is { Kind: DeviceKind.KeyboardMouse } ? 1 : 0; break;
            case 2: _page = Page.Settings; _row = 0; break;
            default: return StartHold(e);
        }
        CancelHold();
        return MenuAction.None;
    }

    private void MoveFocus(int to)
    {
        if (to != _focus) CancelHold();
        _focus = to;
    }

    private void Back()
    {
        if (_page == Page.Settings) LeftSettings();
        _focus = _page == Page.Help ? 1 : 2;
        _page = Page.Main;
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
        bool target = _page == Page.Main && _focus == Quit || _page == Page.Settings && _row == ResetRow;
        if (!target) { CancelHold(); return MenuAction.None; }
        if (_time - _tapAt > TapMax) _tapAt = -99;
        float held = _holdBy?.HeldFor(Btn.A) ?? 0f;
        if (_scriptEdges.HeldFor(Btn.A) > 0f) held = _scriptEdges.HeldFor(Btn.A); // a scripted hold:A completes at once
        if (_mouseHoldItem == (_page == Page.Main ? Quit : ResetRow)) held = MathF.Max(held, _mouseHeld);
        _hold = MathF.Min(1f, held / MenuEdges.HoldSeconds);
        if (_hold < 1f) return MenuAction.None;
        CancelHold();
        return Complete();
    }

    private MenuAction Complete()
    {
        if (_page == Page.Main) return MenuAction.Quit;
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

    private static IReadOnlyList<SettingDef> Rows => GameSettings.All;
    private static int ResetRow => Rows.Count;

    private bool Enabled(int row) => row >= ResetRow || !(Rows[row].Key == GameSettings.WindowSize && _settings.On(GameSettings.Fullscreen));

    private Func<string, bool>? Allowed(SettingDef d) => d.Key == GameSettings.WindowSize ? FitsScreen : null;

    private void MoveRow(int dir)
    {
        int r = _row + dir;
        while (r >= 0 && r <= ResetRow && !Enabled(r)) r += dir; // disabled rows are skipped
        if (r < 0 || r > ResetRow) return;
        _row = r;
        CancelHold();
    }

    private void StepRow(int dir)
    {
        if (_row >= ResetRow || !Enabled(_row)) return;
        SettingDef d = Rows[_row];
        if (!_settings.Step(d.Key, dir, Allowed(d))) return;
        if (d.Key == GameSettings.Shake) _shakeUntil = _time + 0.3;
        Changed(d.Key);
    }

    // ------------------------------------------------------------------ mouse (§18.2)

    private Vector2 _mouse = new(-1, -1), _mouseFrom = new(-1, -1);
    private bool _mouseDown, _rightDown, _mouseActive;
    private float _mouseHeld;
    private int _mouseHoldItem = -1;
    private readonly List<(Rect2 Rect, int Item, int Dir)> _hits = []; // filled while painting; -2 = back, -1 = paging, ≤ -10 = a help tab

    private MenuAction Mouse(double dt, bool acted)
    {
        if (DisplayServer.GetName() == "headless" || !_canvas.IsInsideTree()) return MenuAction.None;
        Vector2 m = _canvas.ToDesign(_canvas.GetViewport().GetMousePosition());
        bool down = Input.IsMouseButtonPressed(MouseButton.Left), right = Input.IsMouseButtonPressed(MouseButton.Right);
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
        if (rclick) { if (_page == Page.Main) MoveFocus(Quit); else Back(); return MenuAction.None; }
        if (!_mouseActive) return MenuAction.None; // a resting cursor never steals focus from a pad
        (Rect2 Rect, int Item, int Dir)? hit = null;
        foreach (var h in _hits) if (h.Rect.HasPoint(m)) hit = h;
        if (hit is not { } t) return MenuAction.None;
        _last = DeviceId.KeyboardMouse;
        if (_page == Page.Main && t.Item >= 0) MoveFocus(t.Item);
        if (_page == Page.Settings && t.Item >= 0 && _row != t.Item && Enabled(t.Item)) { _row = t.Item; CancelHold(); }
        if (!click) return MenuAction.None;
        if (Notices.Count > 0 && _page == Page.Main) { Notices.Clear(); return MenuAction.None; }
        switch (_page)
        {
            case Page.Main:
                if (t.Item == Quit) { MenuAction a = StartHold(null); _mouseHoldItem = Quit; return a; }
                return Choose(null);
            case Page.Help:
                if (t.Item == -2) Back();
                else if (t.Item <= -10) _helpPage = Math.Clamp(-t.Item - 10, 0, HelpPages.Count - 1); // a tab
                else _helpPage = Math.Clamp(_helpPage + t.Dir, 0, HelpPages.Count - 1);
                break;
            case Page.Settings:
                if (t.Item == -2) Back();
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

    // ------------------------------------------------------------------ help content (§18.4)

    /// <summary>A help page: controls pages have two columns of (glyph, word) rows; run pages have (icon, heading, text) blocks.</summary>
    public sealed record HelpPage(string Tab, bool Keyboard, (string Heading, (string Key, string Word)[] Rows)[] Columns,
                                  (Icon Icon, string Heading, string Text)[] Blocks, string Footer);

    /// <summary>TBD: move to data with the input map (<c>content/ui/help.json</c>, §18.4) once remapping exists.</summary>
    public static readonly IReadOnlyList<HelpPage> HelpPages =
    [
        new("Controller", false,
        [
            ("IN A WAVE", [("LS", "Move"), ("RS", "Aim (aimed weapons)"), ("RT", "Focus / fire"), ("LT", "Dash (short, dodges hits)"), ("LB", "Interact"), ("RB", "reserved"), ("Start", "Menu (break, results)")]),
            ("IN MENUS", [("A", "Confirm · ready"), ("B", "Back · un-ready"), ("hold B", "Leave (select)"), ("X", "Lock card · Controls"), ("hold X", "Sell"), ("Y", "Details"), ("LB RB", "Sections · pages"), ("View", "Build sheet"), ("Start", "Run setup (select)")]),
        ], [], "Aimed weapons fire on their own, slower, when you don't aim."),
        new("Keyboard & mouse", true,
        [
            ("IN A WAVE", [("WASD", "Move"), ("Mouse", "Aim (while LMB is held)"), ("LMB", "Fire / focus"), ("Space", "Dash"), ("E", "Interact"), ("RMB", "reserved"), ("Esc", "Menu (break, results)")]),
            ("IN MENUS", [("Enter", "Confirm · ready"), ("Bksp", "Back · un-ready"), ("hold Bksp", "Leave (select)"), ("L", "Lock card · Controls"), ("hold L", "Sell"), ("Tab", "Details"), ("Q E", "Sections · pages"), ("C", "Build sheet"), ("Esc", "Run setup (select)")]),
        ], [], "One keyboard player at a time; everyone else on pads. Menus also take the mouse."),
        new("The run", false, [],
        [
            (Icon.Aimed, "Waves", "Short arena fights. The goal is at the top: survive, purge, hunt, hold, lockdown, escape. Out of time loses that wave's prize, not the run."),
            (Icon.Coin, "The break", "After every wave: picks, shop, combine and fuse, then READY. Everyone shops at once."),
            (Icon.Stat, "Levels", "Level-ups alternate a stat pick and a mutation pick: serums stack, implants fill your 4 body slots."),
            (Icon.Check, "Route votes", "Before waves 3 and 5 each player votes on where to go next. Most votes wins."),
            (Icon.Star, "Bosses", "A mini-boss in the middle of the biome, the biome boss at the end."),
        ], ""),
        new("Staying alive", false, [],
        [
            (Icon.Implant, "HP", "In your corner panel and over your character."),
            (Icon.Auto, "Dash", "Dash through bullets: a short dash with a moment of invulnerability."),
            (Icon.Circle, "Your colour + shape", "Marks your character, your panels and your cursor."),
            (Icon.Serum, "Solo", "One second wind per run: back up at half HP."),
            (Icon.Diamond, "2+ players", "At 0 HP you're out until the wave ends. Everyone out = the run is over."),
        ], ""),
    ];

    // ------------------------------------------------------------------ headless check (self-test)

    /// <summary>
    /// Walks every page with scripted presses at <paramref name="pads"/> connected pads (plus the keyboard): Help paged
    /// to the end, every setting stepped, reset held, quit by hold and by press-twice, play. Returns checks passed.
    /// Pass a scratch <see cref="GameSettings"/>: nothing here saves.
    /// </summary>
    public int Exercise(int pads)
    {
        int checks = 0;
        var devices = Enumerable.Range(0, pads).Select(i => DeviceId.Pad(90 + i)).Append(DeviceId.KeyboardMouse).ToList();
        foreach (HelpPage p in HelpPages) checks += p.Columns.Sum(c => c.Rows.Length) + p.Blocks.Length > 0 ? 1 : 0;
        foreach (SettingDef d in Rows) checks += d.Labels.Length == d.Values.Length && _settings.Label(d.Key).Length > 0 ? 1 : 0;
        int Run(string keys)
        {
            Script(keys);
            for (int f = 0, after = 0; f < 3000 && after < 3; f++) // until the script has drained, plus a few frames
            {
                MenuAction a = Update(1.0 / 60.0, devices, false);
                if (a != MenuAction.None) return (int)a;
                if (_script.Count == 0 && _scriptWait <= 0) after++;
            }
            return 0;
        }
        Open();
        Run("down A"); // HELP
        if (_page == Page.Help) checks++;
        Run(string.Join(' ', Enumerable.Repeat("RB", HelpPages.Count + 1)));
        if (_helpPage == HelpPages.Count - 1) checks++;
        Run("B down A"); // back (focus HELP), down, SETTINGS
        if (_page == Page.Settings) checks++;
        string before = string.Join(",", _settings.ToDictionary().OrderBy(k => k.Key).Select(k => k.Value));
        Run(string.Join(' ', Enumerable.Repeat("left down", Rows.Count + 1)));
        if (before != string.Join(",", _settings.ToDictionary().OrderBy(k => k.Key).Select(k => k.Value))) checks++;
        if (_row == ResetRow) checks++;
        Run("hold:A");
        if (Rows.All(d => _settings.IsDefault(d.Key))) checks++;
        Run("B down"); // home, focus SETTINGS → QUIT
        if (_page == Page.Main && _focus == Quit) checks++;
        if (Run("A wait:2") == 0 && Run("hold:A") == (int)MenuAction.Quit) checks++; // a tap alone never quits; the hold does
        Open();
        if (Run("down down down A wait:0.5 A") == (int)MenuAction.Quit) checks++; // press twice
        Open();
        if (Run("A") == (int)MenuAction.Play) checks++;
        Close();
        return checks;
    }

    // ================================================================== drawing (§18.3, 1280×800, 3% inset x 38–1242)

    private bool Kb => _last is { Kind: DeviceKind.KeyboardMouse } || (_last == null && !_devices.Any(d => d.Kind == DeviceKind.Pad));

    private void Paint(UiCanvas c)
    {
        _hits.Clear();
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), new Color("#0d1117"));
        for (int i = 0; i < 6; i++) c.DrawCircle(new Vector2(640, 80), 900 - i * 120, new Color(0.11f, 0.14f, 0.18f, 0.08f));
        switch (_page)
        {
            case Page.Main: PaintMain(c); break;
            case Page.Help: PaintHelp(c); break;
            case Page.Settings: PaintSettings(c); break;
        }
        if (_time < _toastUntil)
        {
            float w = Ui.Width(_toast, 24) + 32;
            var r = new Rect2(640 - w / 2, 80, w, 40);
            Ui.Box(c, r, new Color(0.08f, 0.09f, 0.11f, 0.97f), Ui.Txt2, 1, 5);
            Ui.TextMid(c, r.Position + new Vector2(16, 0), 40, _toast, 24, Ui.Txt);
        }
    }

    private void HintBar(UiCanvas c, List<(string, string)> items) => Ui.Hints(c, new Vector2(38, 744), 32, items, Kb, 24, 1242);

    private static void RingAt(CanvasItem c, Vector2 m, float share)
    {
        c.DrawArc(m, 12, 0, Mathf.Tau, 24, Ui.Rule, 3, true);
        if (share > 0f) c.DrawArc(m, 12, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * share, 24, Ui.Txt, 3, true);
    }

    private void PaintMain(UiCanvas c)
    {
        if (BuildLine.Length > 0) Ui.Text(c, new Vector2(1242 - Ui.Width(BuildLine, 22), 24), BuildLine, 22, Ui.Off);
        // Placeholder wordmark (CLAUDE.md: "Evolve" is a working title; pick a real one before anything public).
        Ui.Text(c, new Vector2(80, 136), "EVOLVE", 96, Ui.Txt, Ui.Bold);
        float cw = Ui.Width("WORKING TITLE", 22) + 24;
        Ui.Box(c, new Rect2(84, 252, cw, 32), Colors.Transparent, Ui.Rule, 1, 4);
        Ui.TextMid(c, new Vector2(84, 252), 32, "WORKING TITLE", 22, Ui.Txt2, null, cw, HorizontalAlignment.Center);
        for (int i = 0; i < Items.Length; i++)
        {
            var r = new Rect2(64, 360 + i * 64, 360, 56);
            _hits.Add((r, i, 0));
            bool on = i == _focus;
            if (on)
            {
                Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
                Ui.TextMid(c, new Vector2(76, r.Position.Y), 56, "▸", 30, Ui.Txt, Ui.Bold);
            }
            Ui.TextMid(c, new Vector2(104, r.Position.Y), 56, Items[i], 36, on ? Ui.Txt : Ui.Txt2, Ui.Bold);
            if (i == Quit && on) RingAt(c, new Vector2(392, r.Position.Y + 28), Ring);
        }
        // Item help, 16 px under QUIT; QUIT names the glyph of the device used last.
        Vector2 hp = new(64, 632);
        switch (_focus)
        {
            case 0: Ui.Text(c, hp, "Join and pick your subjects · 1–4 players, one screen", 24, Ui.Txt2); break;
            case 1: Ui.Text(c, hp, "Controls and how a run works", 24, Ui.Txt2); break;
            case 2: Ui.Text(c, hp, "Display, sound, screen shake and HUD", 24, Ui.Txt2); break;
            default:
                bool again = _tapAt > 0;
                float x = hp.X + Ui.Text(c, hp, again ? "Press " : "Hold ", 24, Ui.Txt2) + 4;
                x += Ui.Button(c, new Vector2(x, hp.Y), "A", Kb, 28) + 6;
                Ui.Text(c, new Vector2(x, hp.Y), again ? "again to quit" : "to quit to desktop", 24, Ui.Txt2);
                break;
        }
        DeviceChips(c);
        if (Notices.Count > 0) NoticeCard(c);
        HintBar(c, _focus == Quit ? [("hold A", "Quit"), ("↑↓", "Move")] : [("A", "Select"), ("↑↓", "Move")]);
    }

    /// <summary>One chip per connected device, right-aligned at y 688; the newest gets a white frame for 2 s.</summary>
    private void DeviceChips(UiCanvas c)
    {
        float x = 1242;
        foreach (DeviceId d in _devices.OrderBy(d => d.Kind == DeviceKind.KeyboardMouse ? 99 : d.Index).Reverse())
        {
            string name = DeviceName(d);
            float w = 12 + 28 + Ui.Width(name, 22) + 14;
            x -= w;
            var r = new Rect2(x, 688, w, 32);
            bool fresh = _seenAt.TryGetValue(d, out double at) && _time - at < 2.0 && at > 0.5;
            Ui.Box(c, r, Ui.Card, fresh ? Ui.Txt : Ui.CardLine, fresh ? 2 : 1, 5);
            DeviceIcon(c, new Vector2(x + 12, 694), d.Kind == DeviceKind.KeyboardMouse);
            Ui.TextMid(c, new Vector2(x + 44, 688), 32, name, 22, Ui.Txt2);
            x -= 10;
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
        var r = new Rect2(760, 360, 482, 160);
        Ui.Box(c, r, Ui.ModalBg, Ui.CardLine, 1, 6);
        Ui.Text(c, r.Position + new Vector2(16, 12), "PROFILE", 22, Ui.Txt2, Ui.Bold);
        float y = r.Position.Y + 44;
        foreach (string line in Ui.Wrap(string.Join(" ", Notices), 22, r.Size.X - 32, 3)) { Ui.Text(c, new Vector2(r.Position.X + 16, y), line, 22, Ui.Txt); y += 26; }
        Ui.Hints(c, new Vector2(r.Position.X + 16, r.End.Y - 38), 30, [("A", "Dismiss")], Kb, 22, r.End.X - 16);
    }

    private void PaintHelp(UiCanvas c)
    {
        _helpPage = Math.Clamp(_helpPage, 0, HelpPages.Count - 1);
        HelpPage p = HelpPages[_helpPage];
        Ui.Text(c, new Vector2(38, 24), "HELP", 36, Ui.Txt, Ui.Bold);
        // Tabs, centred: LB ◀ tab · tab · tab · tab ▶ RB.
        const int fs = 24;
        float tabsW = HelpPages.Sum(t => Ui.Width(t.Tab, fs)) + (HelpPages.Count - 1) * 32;
        float lbW = Ui.ButtonWidth("LB", Kb, 30), rbW = Ui.ButtonWidth("RB", Kb, 30);
        float x = 640 - tabsW / 2;
        Ui.Button(c, new Vector2(x - 40 - lbW, 33), "LB", Kb, 30);
        Ui.TextMid(c, new Vector2(x - 32, 32), 32, "◀", 22, _helpPage > 0 ? Ui.Txt2 : Ui.Rule);
        _hits.Add((new Rect2(x - 48 - lbW, 24, lbW + 40, 48), -1, -1));
        for (int i = 0; i < HelpPages.Count; i++)
        {
            float w = Ui.Width(HelpPages[i].Tab, fs);
            bool on = i == _helpPage;
            Ui.TextMid(c, new Vector2(x, 32), 32, HelpPages[i].Tab, fs, on ? Ui.Txt : Ui.Off, on ? Ui.Bold : null);
            if (on) c.DrawRect(new Rect2(x, 66, w, 2), Ui.Txt);
            _hits.Add((new Rect2(x - 8, 24, w + 16, 48), -10 - i, 0));
            x += w + 32;
        }
        Ui.TextMid(c, new Vector2(x - 20, 32), 32, "▶", 22, _helpPage < HelpPages.Count - 1 ? Ui.Txt2 : Ui.Rule);
        Ui.Button(c, new Vector2(x + 8, 33), "RB", Kb, 30);
        _hits.Add((new Rect2(x - 24, 24, rbW + 40, 48), -1, +1));
        string n = $"{_helpPage + 1} / {HelpPages.Count}";
        Ui.Text(c, new Vector2(1242 - Ui.Width(n, 24), 34), n, 24, Ui.Txt2);
        c.DrawLine(new Vector2(38, 88), new Vector2(1242, 88), Ui.Rule, 1);

        if (p.Columns.Length > 0)
        {
            for (int col = 0; col < p.Columns.Length; col++)
            {
                float cx = col == 0 ? 38 : 656;
                Ui.Text(c, new Vector2(cx, 104), p.Columns[col].Heading, 30, Ui.Txt, Ui.Bold);
                float y = 152;
                foreach ((string key, string word) in p.Columns[col].Rows)
                {
                    float gx = cx;
                    string k = key;
                    if (k.StartsWith("hold ", StringComparison.Ordinal))
                    {
                        gx += Ui.TextMid(c, new Vector2(gx, y), 36, "hold", 22, Ui.Txt2) + 6;
                        k = k[5..];
                    }
                    foreach (string part in k.Split(' ')) gx += Ui.Button(c, new Vector2(gx, y), part, p.Keyboard, 36) + 6;
                    Ui.TextMid(c, new Vector2(cx + 190, y), 36, word, 26, word == "reserved" ? Ui.Off : Ui.Txt, null, 586 - 190);
                    y += 44;
                }
            }
            Ui.Text(c, new Vector2(38, 664), p.Footer, 24, Ui.Txt2, null, 1204);
        }
        else
        {
            float y = 108;
            foreach ((Icon icon, string heading, string text) in p.Blocks)
            {
                Ui.Draw(c, icon, new Vector2(38, y + 2), 36, Ui.Txt);
                Ui.Text(c, new Vector2(96, y), heading, 30, Ui.Txt, Ui.Bold);
                List<string> lines = Ui.Wrap(text, 26, 1242 - 96, 2);
                for (int i = 0; i < lines.Count; i++) Ui.Text(c, new Vector2(96, y + 42 + i * 32), lines[i], 26, Ui.Txt2);
                y += 42 + lines.Count * 32 + BlockGap;
            }
        }
        HintBar(c, [("LB", ""), ("RB", "Page"), ("B", "Back")]);
        _hits.Add((new Rect2(38, 744, 300, 32), -2, 0));
    }

    private void PaintSettings(UiCanvas c)
    {
        Ui.Text(c, new Vector2(38, 24), "SETTINGS", 36, Ui.Txt, Ui.Bold);
        const string note = "for everyone · saved when you leave";
        Ui.Text(c, new Vector2(1242 - Ui.Width(note, 22), 34), note, 22, Ui.Txt2);
        c.DrawLine(new Vector2(38, 88), new Vector2(1242, 88), Ui.Rule, 1);
        float y = 104;
        string group = "";
        for (int i = 0; i <= ResetRow; i++)
        {
            if (i < ResetRow && Rows[i].Group != group)
            {
                group = Rows[i].Group; // §18.5 grid: headings 104 / 248 / 392, rows at a 56 px pitch, Reset at 600
                Ui.Text(c, new Vector2(172, y), group, 22, Ui.Off, Ui.Bold);
                y += 32;
            }
            else if (i == ResetRow) y += 8;
            var r = new Rect2(160, y, 960, 48);
            y += 56;
            bool on = i == _row, enabled = Enabled(i);
            if (on)
            {
                Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
                Ui.TextMid(c, new Vector2(166, r.Position.Y), 48, "▸", 22, Ui.Txt, Ui.Bold);
            }
            _hits.Add((r, i, 0));
            if (i == ResetRow)
            {
                Ui.TextMid(c, new Vector2(184, r.Position.Y), 48, "Reset to defaults", 26, on ? Ui.Txt : Ui.Txt2, on ? Ui.Bold : null);
                if (on) RingAt(c, new Vector2(1084, r.Position.Y + 24), Ring);
                continue;
            }
            SettingDef d = Rows[i];
            Ui.TextMid(c, new Vector2(184, r.Position.Y), 48, d.Label, 26, !enabled ? Ui.Off : on ? Ui.Txt : Ui.Txt2, on ? Ui.Bold : null);
            float my = r.Position.Y + 24;
            if (!enabled)
            {
                Ui.TextMid(c, new Vector2(790, r.Position.Y), 48, "native", 26, Ui.Off, null, 270, HorizontalAlignment.Center);
                continue;
            }
            bool canL = _settings.CanStep(d.Key, -1, Allowed(d)), canR = _settings.CanStep(d.Key, +1, Allowed(d));
            Arrow(c, new Vector2(780, my), -1, on && canL ? Ui.Txt : Ui.Off);
            Arrow(c, new Vector2(1084, my), +1, on && canR ? Ui.Txt : Ui.Off);
            _hits.Add((new Rect2(752, r.Position.Y, 56, 48), i, -1));
            _hits.Add((new Rect2(1056, r.Position.Y, 56, 48), i, +1));
            bool muted = d.Key == GameSettings.Master && _settings.On(GameSettings.Mute);
            Color vc = muted ? Ui.Off : on ? Ui.Txt : Ui.Txt2;
            if (d.Kind == SettingKind.Percent)
            {
                int pips = (int)MathF.Round(_settings.Fraction(d.Key) * 10);
                for (int k = 0; k < 10; k++) c.DrawRect(new Rect2(806 + k * 14, my - 7, 10, 14), k < pips ? vc : Ui.Rule);
                Ui.TextMid(c, new Vector2(950, r.Position.Y), 48, muted ? "muted" : _settings.Label(d.Key), 26, vc, Ui.Bold, 110, HorizontalAlignment.Center);
            }
            else Ui.TextMid(c, new Vector2(800, r.Position.Y), 48, _settings.Label(d.Key), 26, vc, Ui.Bold, 260, HorizontalAlignment.Center);
        }
        if (_row == ResetRow)
        {
            float x = 38 + Ui.Text(c, new Vector2(38, 664), "Hold ", 24, Ui.Txt2) + 4;
            x += Ui.Button(c, new Vector2(x, 664), "A", Kb, 28) + 6;
            Ui.Text(c, new Vector2(x, 664), "to put every setting back. Controls per player are in select.", 24, Ui.Txt2);
        }
        else Ui.Text(c, new Vector2(38, 664), Rows[_row].Help, 24, Ui.Txt2, null, 1204);
        Ui.Text(c, new Vector2(38, 704), "Coming later: " + string.Join(" · ", GameSettings.ComingLater), 22, Ui.Off, null, 1204);
        HintBar(c, _row == ResetRow ? [("hold A", "Reset"), ("↑↓", "Move"), ("B", "Back")] : [("↑↓", "Move"), ("◀▶", "Change"), ("B", "Back")]);
        _hits.Add((new Rect2(900, 744, 342, 32), -2, 0));
    }

    private static void Arrow(CanvasItem c, Vector2 m, int dir, Color col) =>
        c.DrawColoredPolygon([m + new Vector2(dir * 10, 0), m + new Vector2(-dir * 8, -11), m + new Vector2(-dir * 8, 11)], col);
}
