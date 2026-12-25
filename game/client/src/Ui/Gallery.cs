using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Input;
using Evolve.Ui;
using Evolve.Ui.Kit;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// <c>screen/gallery</c> (design-system §12, N1 Issue 21): every token, the type specimen, every glyph, every component
/// in every state owned by P1–P4, the quadrant solver at 1–4P and the launch-size stress fixture. Pages never scroll:
/// each page's cells flow into the panels the quadrant solver gives (one area for shared pages, each player's panel for
/// per-player pages) and overflow onto sub-pages with dots (<see cref="CellFlow"/>). Input from any device: LB/RB page,
/// d-pad focus, A player count, Y text size, X colour view (live shader), B back. Agents: <c>--gallery ui</c>,
/// <c>--gallery-page &lt;id&gt;[:sub]</c>, <c>--gallery-players n</c>, <c>--gallery-text 115</c>, <c>--gallery-view deutan</c>.
/// <c>ui-matrix</c> walks <see cref="States"/> with the fit probe on.
/// </summary>
public sealed class Gallery
{
    /// <summary>A cell: its size at the current text scale and how to draw it (owner = the panel's player, or -1).</summary>
    private sealed record Cell(string Name, Vector2 Size, Action<UiCanvas, Rect2, int> Draw, bool Focusable = true);

    private sealed record PageDef(string Id, string Title, bool PerPlayer, Func<List<Cell>> Cells, FullPage? Full = null);

    /// <summary>A full-screen page's sub-page (N1 Issue 22): its caption and the player counts it renders at.</summary>
    public sealed record SubPage(string Caption, int[] Counts);

    /// <summary>
    /// A full-screen page (N1 Issue 22, mockups.md §13.3 first gap): it paints the whole canvas at n players
    /// (<c>Paint(canvas, sub, players)</c>) and the gallery chrome (header, hint bar, focus) is hidden, so its shots are the screen.
    /// </summary>
    public sealed record FullPage(string Id, string Title, SubPage[] Subs, Action<UiCanvas, int, int> Paint);

    /// <summary>The page sets <c>--gallery</c> can open: the component gallery and the all-screens mock-ups.</summary>
    public const string SetUi = "ui", SetMockups = "mockups";

    private static readonly float[] TextScales = [1f, 1.15f, 1.3f];

    private readonly CanvasLayer _layer, _cvdLayer;
    private readonly UiCanvas _canvas;
    private readonly ColorRect _cvd;
    private readonly ShaderMaterial? _cvdMaterial;
    private readonly List<PageDef> _pages;
    private readonly Dictionary<DeviceId, MenuEdges> _edges = new();
    private readonly MenuEdges _script = new();
    private readonly Queue<string> _keys = new();
    private readonly FocusGraph _graph = new();
    private readonly FocusSet _focus = new();
    private StressFixture? _stress;
    private double _time, _scriptWait;
    private int _page, _sub, _subs = 1;
    private DeviceId? _last;

    public int Players { get; set; } = 1;
    public int View { get; private set; }
    public bool Visible => _layer.Visible;

    /// <summary>B was pressed: the host closes the gallery (back to the menu).</summary>
    public bool BackPressed { get; private set; }

    /// <summary>Which page set this gallery shows (<see cref="SetUi"/> or <see cref="SetMockups"/>).</summary>
    public string Set { get; }

    public Gallery(Node parent, ScreenDef def, string set = SetUi)
    {
        Set = set;
        _layer = new CanvasLayer { Layer = def.Layer, Visible = false };
        parent.AddChild(_layer);
        // Mock-ups are laid out in the 1280×800 design space (mockups.md §0), centred in other aspect ratios.
        _canvas = new UiCanvas(Paint) { Center = set == SetMockups };
        _layer.AddChild(_canvas);
        _cvdLayer = new CanvasLayer { Layer = def.Layer + 1, Visible = false };
        parent.AddChild(_cvdLayer);
        _cvd = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        _cvd.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        if (ResourceLoader.Exists("res://shaders/cvd.gdshader")) _cvdMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cvd.gdshader") };
        _cvd.Material = _cvdMaterial;
        _cvdLayer.AddChild(_cvd);
        _pages = set == SetMockups ? [.. new Mockups.MockupPages().Pages().Select(f => new PageDef(f.Id, f.Title, false, () => [], f))] : Pages();
    }

    /// <summary>Page IDs in order (for flags and the matrix).</summary>
    public IEnumerable<string> PageIds => _pages.Select(p => p.Id);

    /// <summary>The full-screen pages (mock-ups) in order, for the shot runner.</summary>
    public IReadOnlyList<FullPage> FullPages => [.. _pages.Where(p => p.Full != null).Select(p => p.Full!)];

    /// <summary>The player count a full-screen sub-page draws at: the gallery's count when the sub-page lists it, else the nearest it lists.</summary>
    private int PlayersFor(SubPage s) => s.Counts.Contains(Players) ? Players : s.Counts.OrderBy(n => Math.Abs(n - Players)).ThenBy(n => n).First();

    public void Open()
    {
        _layer.Visible = true;
        BackPressed = false;
        foreach (MenuEdges e in _edges.Values) e.Reset();
        _canvas.QueueRedraw();
    }

    public void Close()
    {
        _layer.Visible = false;
        _cvdLayer.Visible = false;
    }

    /// <summary>Jump to a page by ID, optionally with ":sub" (1-based). False for an unknown page.</summary>
    public bool GoTo(string id)
    {
        string[] parts = id.Split(':');
        int i = _pages.FindIndex(p => p.Id == parts[0]);
        if (i < 0) return false;
        _page = i;
        _sub = parts.Length > 1 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? Math.Max(0, s - 1) : 0;
        _canvas.QueueRedraw();
        return true;
    }

    public void SetView(int view)
    {
        View = Math.Clamp(view, 0, CvdFilter.Views.Length - 1);
        _cvdLayer.Visible = _layer.Visible && View > 0 && _cvdMaterial != null;
        if (_cvdMaterial == null) return;
        float[] m = CvdFilter.Matrix(View);
        _cvdMaterial.SetShaderParameter("cvd", new Basis(new Vector3(m[0], m[3], m[6]), new Vector3(m[1], m[4], m[7]), new Vector3(m[2], m[5], m[8])));
    }

    /// <summary>Scripted presses (agents): "RB RB Y X A down wait:0.5".</summary>
    public void Script(string keys)
    {
        foreach (string k in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries)) _keys.Enqueue(k);
    }

    public void Update(double delta, IEnumerable<DeviceId> devices, bool keyboardSuppressed)
    {
        _time += delta;
        if (!Visible) return;
        RunScript(delta);
        _script.Update(default, (float)delta);
        Handle(_script);
        foreach (DeviceId d in devices.OrderBy(d => d.Kind == DeviceKind.KeyboardMouse ? -1 : d.Index))
        {
            if (!_edges.TryGetValue(d, out MenuEdges? e)) _edges[d] = e = new MenuEdges();
            e.Update(MenuButtons.Read(d, keyboardSuppressed), (float)delta);
            if (Handle(e)) _last = d;
        }
        _cvdLayer.Visible = View > 0 && _cvdMaterial != null;
        _canvas.QueueRedraw();
    }

    private void RunScript(double dt)
    {
        if (_keys.Count == 0) return;
        if (_scriptWait > 0) { _scriptWait -= dt; return; }
        string k = _keys.Dequeue();
        if (k.StartsWith("wait:", StringComparison.Ordinal)) { _scriptWait = double.Parse(k[5..], CultureInfo.InvariantCulture); return; }
        Btn b = k.ToLowerInvariant() switch
        {
            "up" => Btn.Up, "down" => Btn.Down, "left" => Btn.Left, "right" => Btn.Right, "a" => Btn.A, "b" => Btn.B,
            "x" => Btn.X, "y" => Btn.Y, "lb" => Btn.LB, "rb" => Btn.RB, "view" => Btn.View, _ => Btn.Start,
        };
        _script.Inject(b);
        _scriptWait = 0.15;
    }

    private bool Handle(MenuEdges e)
    {
        bool any = false;
        if (e.Pressed(Btn.RB)) { Step(+1); any = true; }
        if (e.Pressed(Btn.LB)) { Step(-1); any = true; }
        if (e.StepX != 0 || e.StepY != 0) { _focus.Move(_graph, 0, e.StepX, e.StepY); any = true; }
        if (e.Pressed(Btn.Y)) { int i = Array.IndexOf(TextScales, Ui.TextScale); Ui.TextScale = TextScales[(Math.Max(0, i) + 1) % TextScales.Length]; any = true; }
        if (e.Pressed(Btn.X)) { SetView((View + 1) % CvdFilter.Views.Length); any = true; }
        if (e.Pressed(Btn.A)) { Players = Players % 4 + 1; _focus.Clear(); any = true; }
        if (e.Pressed(Btn.B)) { BackPressed = true; any = true; }
        return any;
    }

    private void Step(int dir)
    {
        _sub += dir;
        if (_sub >= _subs)
        {
            if (_page < _pages.Count - 1) { _page++; _sub = 0; }
            else _sub = _subs - 1;
        }
        else if (_sub < 0)
        {
            if (_page > 0) { _page--; _sub = int.MaxValue; } // clamped to the last sub-page when drawn
            else _sub = 0;
        }
        _focus.Clear();
    }

    /// <summary>
    /// Every state the matrix and the self-test draw at the current player count and text size: each page and each of its
    /// sub-pages. Sub-page counts depend on the canvas size, so they're counted from the last drawn frame's size.
    /// </summary>
    public IEnumerable<(string Name, Action Show)> States()
    {
        for (int p = 0; p < _pages.Count; p++)
        {
            int page = p;
            if (_pages[page].Full is FullPage full) // only the sub-pages that render at this player count (mockups.md §13.1)
            {
                for (int s = 0; s < full.Subs.Length; s++)
                {
                    int sub = s;
                    if (full.Subs[s].Counts.Contains(Players))
                        yield return ($"{full.Id} {sub + 1}/{full.Subs.Length}", () => { _page = page; _sub = sub; _layer.Visible = true; _canvas.QueueRedraw(); });
                }
                continue;
            }
            int subs = CountSubs(page);
            for (int s = 0; s < subs; s++)
            {
                int sub = s;
                yield return ($"{_pages[page].Id} {sub + 1}/{subs}", () => { _page = page; _sub = sub; _layer.Visible = true; _canvas.QueueRedraw(); });
            }
        }
    }

    public void Redraw() => _canvas.QueueRedraw();

    // ================================================================== layout

    private Vector2 Size => _canvas.DesignSize;

    private float HeaderH => MathF.Max(44, Kit.Kit.Line(Kit.Kit.TLabel) + 16);
    private float HintH => MathF.Max(36, Kit.Kit.Line(Kit.Kit.TMin) + 12);

    /// <summary>The areas cells flow into: one shared area, or one body per player panel (plus the solver's layout for the frames).</summary>
    private (List<Rect2> Areas, QuadrantLayout? Quad) Areas(PageDef page)
    {
        RectF safe = QuadrantSolver.SafeArea(Size.X, Size.Y, Theme.Size("safe.menu", 0.03f));
        var body = new RectF(safe.X, safe.Y + HeaderH, safe.W, safe.H - HeaderH - HintH);
        if (!page.PerPlayer) return ([new Rect2(body.X, body.Y, body.W, body.H)], null);
        QuadrantLayout q = QuadrantSolver.Solve(Players, body.W, body.H, 0f, Ui.TextScale);
        var areas = new List<Rect2>();
        foreach (PanelRect p in q.Panels)
        {
            var r = new Rect2(body.X + p.Rect.X, body.Y + p.Rect.Y, p.Rect.W, p.Rect.H);
            float hh = Kit.Kit.FrameHeader;
            areas.Add(new Rect2(r.Position + new Vector2(Kit.Kit.S3, hh + Kit.Kit.S2), r.Size - new Vector2(2 * Kit.Kit.S3, hh + Kit.Kit.S2 * 2)));
        }
        return (areas, q with { Panels = [.. q.Panels.Select(p => p with { Rect = new RectF(body.X + p.Rect.X, body.Y + p.Rect.Y, p.Rect.W, p.Rect.H) })],
            Strip = q.Strip is RectF s ? new RectF(body.X + s.X, body.Y + s.Y, s.W, s.H) : null,
            SharedQuadrant = q.SharedQuadrant is RectF sq ? new RectF(body.X + sq.X, body.Y + sq.Y, sq.W, sq.H) : null });
    }

    private static List<List<Placed>> Flow(List<Cell> cells, Rect2 area) =>
        CellFlow.Paginate([.. cells.Select(c => new SizeF(c.Size.X, c.Size.Y))], new RectF(area.Position.X, area.Position.Y, area.Size.X, area.Size.Y), Kit.Kit.S3);

    private int CountSubs(int page)
    {
        PageDef p = _pages[page];
        if (p.Full != null) return p.Full.Subs.Length;
        (List<Rect2> areas, _) = Areas(p);
        return Math.Max(1, Flow(p.Cells(), areas[0]).Count);
    }

    // ================================================================== drawing

    private void Paint(UiCanvas c)
    {
        _page = Math.Clamp(_page, 0, _pages.Count - 1);
        if (_pages[_page].Full is FullPage full) // full-screen page: the page is the whole canvas, no gallery chrome
        {
            _subs = Math.Max(1, full.Subs.Length);
            _sub = Math.Clamp(_sub, 0, _subs - 1);
            _graph.Clear();
            full.Paint(c, _sub, PlayersFor(full.Subs[_sub]));
            return;
        }
        Kit.Kit.Backdrop(c, Size);
        PageDef page = _pages[_page];
        List<Cell> cells = page.Cells();
        (List<Rect2> areas, QuadrantLayout? q) = Areas(page);
        List<List<Placed>> flow = Flow(cells, areas[0]);
        _subs = Math.Max(1, flow.Count);
        _sub = Math.Clamp(_sub, 0, _subs - 1);
        Header(c, page);
        _graph.Clear();
        if (q != null)
        {
            foreach (PanelRect pr in q.Panels)
            {
                var r = new Rect2(pr.Rect.X, pr.Rect.Y, pr.Rect.W, pr.Rect.H);
                string name = Stress.Players[pr.Slot];
                Kit.Kit.PlayerFrame(c, r, pr.Slot, FrameState.Active, name, _time);
            }
            if (q.Strip is RectF s) Kit.Kit.ReadyBar(c, new Rect2(s.X, s.Y, s.W, s.H), [true, false, true, false], Players, "next WAVE 3/6 · NORMAL");
            if (q.SharedQuadrant is RectF sq) Shared(c, new Rect2(sq.X, sq.Y, sq.W, sq.H));
        }
        if (flow.Count > 0)
        {
            for (int a = 0; a < areas.Count; a++)
            {
                Vector2 shift = areas[a].Position - areas[0].Position;
                foreach (Placed pl in flow[_sub])
                {
                    var r = new Rect2(pl.Rect.X + shift.X, pl.Rect.Y + shift.Y, pl.Rect.W, pl.Rect.H);
                    Cell cell = cells[pl.Index];
                    cell.Draw(c, r, page.PerPlayer ? a : -1);
                    if (a == 0 && cell.Focusable) _graph.Add(cell.Name, new RectF(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y));
                }
            }
        }
        string? f = _focus.Resolve(_graph, 0);
        if (f != null && _graph.Items.FirstOrDefault(i => i.Id == f) is { Id: not null } fi)
            Kit.Kit.FocusFrame(c, new Rect2(fi.Rect.X - 4, fi.Rect.Y - 4, fi.Rect.W + 8, fi.Rect.H + 8));
        Hints(c);
    }

    private void Header(UiCanvas c, PageDef page)
    {
        RectF safe = QuadrantSolver.SafeArea(Size.X, Size.Y, Theme.Size("safe.menu", 0.03f));
        float h = HeaderH - 8;
        string status = $"{Players}P · {Ui.TextScale * 100:0}% · {CvdFilter.Short[View].ToUpperInvariant()} · {_page + 1}/{_pages.Count}";
        float sw = Ui.Width(status, Kit.Kit.TMin, Ui.Bold);
        float dots = _subs > 1 ? _subs * 16 + Kit.Kit.S3 : 0;
        float tw = safe.W - sw - dots - Kit.Kit.S4;
        Ui.TextMid(c, new Vector2(safe.X, safe.Y), h, "GALLERY · " + page.Title, Kit.Kit.TLabel, Ui.Txt, Ui.Bold, tw);
        Kit.Kit.PageDots(c, new Vector2(safe.Right - sw - dots, safe.Y + (h - 12) / 2), _sub, _subs);
        Ui.TextMid(c, new Vector2(safe.Right - sw, safe.Y), h, status, Kit.Kit.TMin, Ui.Txt2, Ui.Bold);
        c.DrawLine(new Vector2(safe.X, safe.Y + h + 2), new Vector2(safe.Right, safe.Y + h + 2), Ui.Rule, 1);
    }

    private void Hints(UiCanvas c)
    {
        RectF safe = QuadrantSolver.SafeArea(Size.X, Size.Y, Theme.Size("safe.menu", 0.03f));
        bool kb = _last is { Kind: DeviceKind.KeyboardMouse };
        Kit.Kit.HintBar(c, new Rect2(safe.X, safe.Bottom - HintH + 4, safe.W, HintH - 4),
            [("LB", ""), ("RB", "Page"), ("A", "Players"), ("Y", "Text size"), ("X", "Colour view"), ("B", "Back")], kb);
    }

    private void Shared(UiCanvas c, Rect2 r)
    {
        Ui.Box(c, r, Ui.Strip, Ui.LineFrame, Kit.Kit.Hair, Kit.Kit.RMd);
        float y = r.Position.Y + Kit.Kit.S3, x = r.Position.X + Kit.Kit.S3, w = r.Size.X - 2 * Kit.Kit.S3;
        y += Kit.Kit.Caps(c, new Vector2(x, y), "SHARED · NEXT WAVE", w) + Kit.Kit.S2;
        Kit.Kit.ReadyBar(c, new Rect2(x, y, w, Kit.Kit.ReadyBarH), [true, false, true, false], Players, "WAVE 3/6 · NORMAL");
        y += Kit.Kit.ReadyBarH + Kit.Kit.S3;
        Kit.Kit.TextBlock(c, new Rect2(x, y, w, r.End.Y - y - Kit.Kit.S3), "3P: the fourth quadrant holds the team's shared info (ui-ux §5.2).", Kit.Kit.TBody, Ui.Txt2);
    }

    // ================================================================== pages

    private StressFixture Stress => _stress ??= LoadStress();

    private static StressFixture LoadStress()
    {
        string path = StressFixture.DefaultPath(ContentPaths.ContentRoot());
        try { return StressFixture.Load(path); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException)
        {
            GD.PrintErr($"gallery: stress fixture {path}: {e.Message}");
            return new StressFixture { Players = ["P1", "P2", "P3", "P4"], Weapons = [], Stats = [], Strains = [] };
        }
    }

    private static float L(int px) => Kit.Kit.Line(px);

    private List<PageDef> Pages() =>
    [
        new("tokens", "TOKENS: COLOUR", false, ColourCells),
        new("scale", "TOKENS: SPACE, RADIUS, STROKE, MOTION", false, ScaleCells),
        new("type", "TYPE SPECIMEN", false, TypeCells),
        new("glyphs", "GLYPHS", false, GlyphCells),
        new("frames", "PLAYER FRAMES", true, FrameCells),
        new("cards", "CARDS", true, CardCells),
        new("tiles", "TILES AND CHIPS", true, TileCells),
        new("deltas", "STAT DELTAS AND HINT BARS", true, DeltaCells),
        new("controls", "STEPPERS, TABS, HOLD CONFIRM", true, ControlCells),
        new("overlays", "MODALS, TOASTS, READY BAR", true, OverlayCells),
        new("support", "SUPPORTING PIECES", true, SupportCells),
        new("centred", "CENTRED MODAL (SHARED SCREENS)", false, CentredCells),
        new("layouts", "LAYOUTS: QUADRANT SOLVER", true, LayoutCells),
        new("stress", "LAUNCH-SIZE STRESS FIXTURE", true, StressCells),
    ];

    /// <summary>A cell with its state name above it; the name wraps onto as many lines as it needs at this width (never "…").</summary>
    private static Cell Labelled(string name, Vector2 size, Action<UiCanvas, Rect2, int> draw, bool focusable = true)
    {
        float lh = Ui.Layout(name, Kit.Kit.TMin, size.X, 10000).Height + 2;
        return new(name, size + new Vector2(0, lh), (c, r, o) =>
        {
            Ui.Block b = Ui.Layout(name, Kit.Kit.TMin, r.Size.X, 10000);
            Ui.Draw(c, r.Position, b, Ui.Txt2, r.Size.X);
            float h = b.Height + 2;
            draw(c, new Rect2(r.Position + new Vector2(0, h), r.Size - new Vector2(0, h)), o);
        }, focusable);
    }

    private static int Own(int o) => Math.Max(0, o);

    private List<Cell> ColourCells()
    {
        var cells = new List<Cell>();
        foreach (string name in Theme.ColorNames)
        {
            bool surface = name.StartsWith("surface", StringComparison.Ordinal) || name.StartsWith("scrim", StringComparison.Ordinal);
            double ratio = Theme.ContrastOnCard(name, surface);
            string line = $"{(surface ? "text.1 on it" : "on card")} {ratio:0.0}:1";
            cells.Add(new Cell(name, new Vector2(250, 40 + L(Kit.Kit.TMin) * 2 + 6), (c, r, _) =>
            {
                Ui.Box(c, new Rect2(r.Position, new Vector2(r.Size.X, 36)), Ui.Card, Ui.LineFrame, 1, 4);
                c.DrawRect(new Rect2(r.Position + new Vector2(4, 4), new Vector2(r.Size.X - 8, 28)), Theme.C(name));
                Ui.Text(c, r.Position + new Vector2(0, 40), name, Kit.Kit.TMin, Ui.Txt, Ui.Bold, r.Size.X);
                Ui.Text(c, r.Position + new Vector2(0, 40 + L(Kit.Kit.TMin)), line, Kit.Kit.TMin, Ui.Txt2, null, r.Size.X);
            }));
        }
        return cells;
    }

    private List<Cell> ScaleCells()
    {
        var cells = new List<Cell>();
        foreach ((string k, double v) in Theme.Data.Space.OrderBy(x => x.Value))
            cells.Add(Labelled($"space.{k} · {v:0} px", new Vector2(250, 20), (c, r, _) => c.DrawRect(new Rect2(r.Position + new Vector2(0, 4), new Vector2((float)v * 4, 12)), Ui.Txt2)));
        foreach ((string k, double v) in Theme.Data.Radius)
            cells.Add(Labelled($"radius.{k} · {v:0} px", new Vector2(250, 48), (c, r, _) => Ui.Box(c, new Rect2(r.Position, new Vector2(120, 44)), Ui.Card, Ui.Txt2, 1, (int)v)));
        foreach ((string k, double v) in Theme.Data.Stroke)
            cells.Add(Labelled($"stroke.{k} · {v:0} px", new Vector2(250, 20), (c, r, _) => c.DrawLine(r.Position + new Vector2(0, 10), r.Position + new Vector2(200, 10), Ui.Txt, (float)v)));
        foreach (MotionToken m in Theme.Data.Motion.Values)
        {
            string desc = m.Hz > 0 ? $"{m.Hz:0.#} Hz" : $"{m.Seconds:0.##} s {m.Ease}";
            string reduced = m.Reduced.Length > 0 ? m.Reduced : "unchanged";
            cells.Add(Labelled($"motion.{m.Name}", new Vector2(250, L(Kit.Kit.TMin) * 2 + 24), (c, r, _) =>
            {
                Ui.Text(c, r.Position, desc, Kit.Kit.TMin, Ui.Txt, null, r.Size.X);
                Ui.Text(c, r.Position + new Vector2(0, L(Kit.Kit.TMin)), "reduced: " + reduced, Kit.Kit.TMin, Ui.Txt2, null, r.Size.X);
                double period = m.Hz > 0 ? 1 / m.Hz : Math.Max(0.15, m.Seconds) * 3;
                float t = (float)(_time % period / period);
                float y = r.Position.Y + L(Kit.Kit.TMin) * 2 + 10;
                c.DrawLine(new Vector2(r.Position.X, y), new Vector2(r.Position.X + 200, y), Ui.Rule, 1);
                c.DrawCircle(new Vector2(r.Position.X + 200 * (A11y.ReducedMotion ? 1f : t), y), 5, Ui.Txt);
            }));
        }
        return cells;
    }

    private List<Cell> TypeCells()
    {
        var cells = new List<Cell>();
        string[] tokens = ["min", "body", "label", "num", "title", "display"];
        foreach (string t in tokens)
        {
            int px = Theme.Px(t);
            foreach (float s in TextScales)
            {
                int at = Math.Max(Ui.MinPx, (int)MathF.Round(px * s));
                string sample = t is "num" ? "◎ 1,234 · 09:58" : "Railgun T2 · 0123";
                Font f = t is "body" or "min" ? Ui.Body : Ui.Bold;
                float w = MathF.Max(f.GetStringSize(sample, HorizontalAlignment.Left, -1, at).X, 200) + 4;
                float lh = Ui.PitchPx(at);
                cells.Add(Labelled($"type.{t} {px} px · {s * 100:0}% = {at}", new Vector2(w, lh), (c, r, _) => Ui.TextAt(c, r.Position, sample, at, Ui.Txt, f, r.Size.X)));
            }
        }
        // Numerals line up (tabular figures): a price column.
        int[] prices = [7, 23, 142, 1080, 9];
        cells.Add(Labelled("tabular figures: a price column", new Vector2(220, L(Kit.Kit.TNum) * prices.Length), (c, r, _) =>
        {
            for (int i = 0; i < prices.Length; i++)
                Ui.Text(c, r.Position + new Vector2(0, i * L(Kit.Kit.TNum)), prices[i].ToString(CultureInfo.InvariantCulture), Kit.Kit.TNum, Ui.Txt, Ui.Bold, 200, HorizontalAlignment.Right);
        }));
        // Font candidates (§3.2): the bundled family, regular and semi condensed.
        foreach ((string name, Font f) in new[] { ("Barlow", Ui.Body), ("Barlow Bold", Ui.Bold), ("Barlow Semi Condensed", Theme.Narrow), ("Barlow Semi Condensed Bold", Theme.NarrowBold) })
            cells.Add(Labelled(name, new Vector2(360, L(Kit.Kit.TBody)), (c, r, _) => Ui.Text(c, r.Position, "Il1 0O · Cryo Grenade T3", Kit.Kit.TBody, Ui.Txt, f, r.Size.X)));
        cells.Add(new Cell("font note", new Vector2(560, L(Kit.Kit.TMin) * 2), (c, r, _) =>
            Kit.Kit.TextBlock(c, r, "IBM Plex Sans and Atkinson Hyperlegible Next aren't bundled (Q-178 (a): Barlow for now).", Kit.Kit.TMin, Ui.Txt2), false));
        return cells;
    }

    private List<Cell> GlyphCells()
    {
        var cells = new List<Cell>();
        int[] sizes = [22, 26, 36, 48];
        float w = sizes.Sum() + 8 * sizes.Length + 8;
        foreach (string name in Theme.Glyphs.Names.OrderBy(n => n, StringComparer.Ordinal))
            cells.Add(Labelled(name, new Vector2(w, 56 * 2 + 4), (c, r, _) =>
            {
                Color fill0 = Ui.Panel, fill1 = Ui.Card;
                for (int row = 0; row < 2; row++)
                {
                    var bg = new Rect2(r.Position + new Vector2(0, row * 58), new Vector2(w, 56));
                    Ui.Box(c, bg, row == 0 ? fill0 : fill1, null, 0, 4);
                    float x = bg.Position.X + 4;
                    foreach (int s in sizes)
                    {
                        Ui.Draw(c, name, new Vector2(x, bg.Position.Y + (56 - s) / 2f), s, Ui.Txt, Ui.PlayerColor(0), Ui.PlayerColor(1));
                        x += s + 8;
                    }
                }
            }));
        return cells;
    }

    private List<Cell> FrameCells()
    {
        var cells = new List<Cell>();
        float h = Kit.Kit.FrameHeader + L(Kit.Kit.TBody) * 2 + 24;
        foreach (FrameState s in Enum.GetValues<FrameState>())
        {
            FrameState st = s;
            cells.Add(Labelled(s.ToString().ToLowerInvariant(), new Vector2(270, h), (c, r, o) => Kit.Kit.PlayerFrame(c, r, Own(o), st, Stress.Players[Own(o)], _time)));
        }
        return cells;
    }

    private List<Cell> CardCells()
    {
        var cells = new List<Cell>();
        int lines = Players >= 3 ? 1 : 2; // quadrants: one name line, the short form when it doesn't fit (as the 4P break)
        Vector2 size = Kit.Kit.CardMin(176, lines);
        string[] names = ["Security SMG", "Railgun", "Gunship Drone", "Adrenal Serum", "Synapse Relay", "Ballistics Chip", "Attack speed"];
        string[] shorts = ["SMG", "Railgun", "Gunship", "Adrenal", "Relay", "Ballistics", "Atk speed"];
        CardKind[] kinds = Enum.GetValues<CardKind>();
        for (int i = 0; i < kinds.Length; i++)
        {
            CardKind k = kinds[i];
            string n = names[i], sn = shorts[i];
            cells.Add(Labelled(k.ToString().ToLowerInvariant(), size, (c, r, _) => Kit.Kit.Card(c, r, k, CardState.None, n, 23, nameLines: lines, shortName: sn)));
        }
        (string Label, CardState State, string Ribbon)[] states =
        [
            ("focus", CardState.Focus, ""), ("can't afford", CardState.CantAfford, ""), ("locked", CardState.Locked, ""), ("unlocked", CardState.Unlocked | CardState.New, ""),
            ("NEW", CardState.New, ""), ("chosen", CardState.Chosen, ""), ("dimmed under a modal", CardState.Dimmed, ""), ("ribbon", CardState.None, "FUSES · SMG → Gunship"),
        ];
        foreach ((string label, CardState st, string ribbon) in states)
            cells.Add(Labelled(label, size, (c, r, _) => Kit.Kit.Card(c, r, CardKind.Auto, st, "Cryo Grenade Launcher", 142, ribbon, nameLines: lines, shortName: "Cryo GL")));
        cells.Add(Labelled("hovered by others", size + new Vector2(16, 16), (c, r, o) =>
        {
            int[] others = [.. Enumerable.Range(0, Math.Max(1, Players)).Where(s => s != Own(o)).Take(3)];
            Kit.Kit.Card(c, new Rect2(r.Position + new Vector2(14, 14), size - new Vector2(4, 4)), CardKind.Aimed, CardState.Hovered, "Railgun", 31, "", others, lines);
        }));
        return cells;
    }

    private List<Cell> TileCells()
    {
        var cells = new List<Cell>();
        Vector2 size = Kit.Kit.TileMin(190);
        cells.Add(Labelled("filled", size, (c, r, _) => Kit.Kit.Tile(c, r, TileState.Filled, "Railgun", CardKind.Aimed, 2)));
        cells.Add(Labelled("filled · element", size, (c, r, _) => Kit.Kit.Tile(c, r, TileState.Filled, "Tesla Coil", CardKind.Auto, 3, false, Ui.Content?.Elements.FirstOrDefault()?.Tag)));
        cells.Add(Labelled("evolved", size, (c, r, _) => Kit.Kit.Tile(c, r, TileState.Filled, "Coilgun", CardKind.Hybrid, 4, true)));
        cells.Add(Labelled("empty", size, (c, r, _) => Kit.Kit.Tile(c, r, TileState.Empty)));
        cells.Add(Labelled("craft target", size + new Vector2(8, 8), (c, r, _) => Kit.Kit.Tile(c, new Rect2(r.Position + new Vector2(6, 6), size - new Vector2(4, 4)), TileState.Target, "Security SMG", CardKind.Auto, 1)));
        cells.Add(Labelled("focus", size, (c, r, _) => Kit.Kit.Tile(c, r, TileState.Focus, "Bone Saw", CardKind.Auto, 2)));
        (string Label, ChipKind Kind, string Text, string Glyph, bool Strain)[] chips =
        [
            ("strain", ChipKind.Strain, "Cryo 2", G.None, true), ("family tag", ChipKind.Family, "TECH", G.None, false), ("status NEW", ChipKind.Status, "NEW", G.None, false),
            ("status set", ChipKind.Status, "SET", G.Star, false), ("status cost", ChipKind.Status, "need 20", G.Ban, false), ("difficulty", ChipKind.Difficulty, "HARD", "diamond", false),
            ("research", ChipKind.Research, "64", G.Chip, false), ("count", ChipKind.Count, "×2", G.None, false),
        ];
        StressFixture.Strain? cryo = Stress.Strains.FirstOrDefault();
        foreach ((string label, ChipKind k, string text, string glyph, bool strain) in chips)
        {
            string g = strain ? cryo?.Glyph ?? G.None : glyph;
            Color? fill = strain && cryo != null ? Theme.Hex(cryo.Color, Ui.Txt2) : null;
            cells.Add(Labelled(label, new Vector2(MathF.Max(150, Kit.Kit.ChipWidth(text, g) + 4), Kit.Kit.ChipH), (c, r, _) => Kit.Kit.Chip(c, r.Position, k, text, g, fill, r.Size.X)));
        }
        return cells;
    }

    private List<Cell> DeltaCells()
    {
        var cells = new List<Cell>();
        float w = 280;
        cells.Add(Labelled("row · gain", new Vector2(w, Kit.Kit.DeltaH(DeltaVariant.Row)), (c, r, _) => Kit.Kit.StatDelta(c, r, DeltaVariant.Row, "Max HP", "100", "120", "+20", 1)));
        cells.Add(Labelled("row · loss", new Vector2(w, Kit.Kit.DeltaH(DeltaVariant.Row)), (c, r, _) => Kit.Kit.StatDelta(c, r, DeltaVariant.Row, "Armor", "6", "2", "−4", -1)));
        cells.Add(Labelled("inline", new Vector2(w, Kit.Kit.DeltaH(DeltaVariant.Inline)), (c, r, _) => Kit.Kit.StatDelta(c, r, DeltaVariant.Inline, "Weapons", "3/4", "4/4", "+1", 1)));
        cells.Add(Labelled("compact · gain / loss", new Vector2(w, Kit.Kit.DeltaH(DeltaVariant.Compact)), (c, r, _) =>
        {
            Kit.Kit.StatDelta(c, new Rect2(r.Position, new Vector2(r.Size.X / 2 - 4, r.Size.Y)), DeltaVariant.Compact, "", "", "", "+3", 1);
            Kit.Kit.StatDelta(c, new Rect2(r.Position + new Vector2(r.Size.X / 2, 0), new Vector2(r.Size.X / 2, r.Size.Y)), DeltaVariant.Compact, "", "", "", "−0.5", -1);
        }));
        float hh = MathF.Max(32, L(Kit.Kit.TMin) + 8);
        (string, string)[] hints = [("A", "Buy"), ("X", "Lock"), ("Y", "Details"), ("View", "Build"), ("LB", ""), ("RB", "Section")];
        cells.Add(Labelled("hint bar · pad", new Vector2(560, hh), (c, r, _) => Kit.Kit.HintBar(c, r, hints, false)));
        cells.Add(Labelled("hint bar · keyboard", new Vector2(560, hh), (c, r, _) => Kit.Kit.HintBar(c, r, hints, true)));
        cells.Add(Labelled("hint bar · short of room (drops View, then LB/RB)", new Vector2(300, hh), (c, r, _) => Kit.Kit.HintBar(c, r, hints, false)));
        cells.Add(Labelled("hint bar · hold", new Vector2(300, hh), (c, r, _) => Kit.Kit.HintBar(c, r, [("hold A", "Fuse"), ("B", "Back")], false)));
        return cells;
    }

    private List<Cell> ControlCells()
    {
        var cells = new List<Cell>();
        float sh = Kit.Kit.StepperH;
        (string Label, StepperState State, string Value)[] steppers =
        [
            ("stepper", StepperState.Normal, "Fullscreen"), ("focus", StepperState.Focus, "115%"), ("at the first value", StepperState.AtMin, "Off"),
            ("at the last value", StepperState.AtMax, "130%"), ("wrapping", StepperState.Wrap, "Tesla Coil"),
        ];
        foreach ((string label, StepperState st, string value) in steppers)
            cells.Add(Labelled(label, new Vector2(400, sh), (c, r, _) => Kit.Kit.Stepper(c, r, "Text size", value, st)));
        TabItem[] tabs = [new("PICKS", "", TabState.Available), new("SHOP", "", TabState.Current), new("BUILD", "2", TabState.Available), new("READY", "", TabState.Disabled)];
        cells.Add(Labelled("tabs · current, available, badge, disabled", new Vector2(540, Kit.Kit.TabsH), (c, r, o) => Kit.Kit.Tabs(c, r, tabs, Ui.PlayerColor(Own(o)))));
        float hh = Kit.Kit.HoldH;
        (string Label, float Fill, bool Armed, bool Irr, bool Focus)[] holds =
        [
            ("hold confirm", 0f, false, false, false), ("filling", 0.6f, false, false, true), ("first tap (press twice)", 0f, true, false, true), ("irreversible", 0.3f, false, true, true),
        ];
        foreach ((string label, float fill, bool armed, bool irr, bool focus) in holds)
            cells.Add(Labelled(label, new Vector2(400, hh), (c, r, _) => Kit.Kit.HoldButton(c, r, irr ? "Abandon run" : "Fuse", fill, armed, irr, focus, false)));
        return cells;
    }

    private List<Cell> OverlayCells()
    {
        var cells = new List<Cell>();
        float mh = L(Kit.Kit.TLabel) + L(Kit.Kit.TBody) * 3 + 40;
        cells.Add(Labelled("modal in the panel · page 2 of 3", new Vector2(520, mh), (c, r, _) =>
        {
            Rect2 body = Kit.Kit.Modal(c, r, "RAILGUN T2", 1, 3, false);
            Kit.Kit.TextBlock(c, body, "Hand: charged slug, pierces 6. Idle: fires at the nearest enemy at 45% rate.", Kit.Kit.TBody, Ui.Txt);
        }));
        cells.Add(Labelled("toast · this player", new Vector2(400, Kit.Kit.ToastH), (c, r, o) => Kit.Kit.Toast(c, r, "Bought Railgun T2", Own(o))));
        cells.Add(Labelled("toast · shared", new Vector2(400, Kit.Kit.ToastH), (c, r, _) => Kit.Kit.Toast(c, r, "Controller connected")));
        cells.Add(Labelled("ready bar · waiting", new Vector2(520, Kit.Kit.ReadyBarH), (c, r, _) => Kit.Kit.ReadyBar(c, r, [true, false, true, false], 4, "next WAVE 3/6")));
        cells.Add(Labelled("ready bar · countdown", new Vector2(520, Kit.Kit.ReadyBarH), (c, r, _) => Kit.Kit.ReadyBar(c, r, [true, true, true, true], 4, "HARD", 3)));
        return cells;
    }

    private List<Cell> SupportCells()
    {
        var cells = new List<Cell>();
        float rh = MathF.Max(44, L(Kit.Kit.TLabel) + 12);
        cells.Add(Labelled("list row", new Vector2(400, rh), (c, r, _) => Kit.Kit.ListRow(c, r, "Screen shake", "50%")));
        cells.Add(Labelled("list row · focus", new Vector2(400, rh), (c, r, _) => Kit.Kit.ListRow(c, r, "Screen shake", "50%", focus: true)));
        cells.Add(Labelled("list row · disabled, reason shown", new Vector2(400, rh), (c, r, _) => Kit.Kit.ListRow(c, r, "Window size", "", disabled: true, reason: "fullscreen")));
        cells.Add(Labelled("meter", new Vector2(300, 10), (c, r, o) => Kit.Kit.Meter(c, new Rect2(r.Position, new Vector2(r.Size.X, 8)), 0.6f, Ui.PlayerColor(Own(o)))));
        cells.Add(Labelled("meter · pending, hatched", new Vector2(300, 10), (c, r, o) => Kit.Kit.Meter(c, new Rect2(r.Position, new Vector2(r.Size.X, 8)), 0.4f, Ui.PlayerColor(Own(o)), 0.3f, true)));
        cells.Add(Labelled("banner", new Vector2(460, L(Kit.Kit.TMin) + 12), (c, r, o) => Kit.Kit.Banner(c, r, "Everyone else is ready · 0:12", Ui.PlayerColor(Own(o)))));
        cells.Add(Labelled("page dots", new Vector2(120, 14), (c, r, _) => Kit.Kit.PageDots(c, r.Position, 1, 4)));
        cells.Add(Labelled("panel frame (corner ticks)", new Vector2(220, 60), (c, r, _) => Kit.Kit.PanelFrame(c, r.Grow(-6))));
        cells.Add(Labelled("hazard edge", new Vector2(220, 16), (c, r, _) => Kit.Kit.Hazard(c, new Rect2(r.Position, new Vector2(r.Size.X, 10)))));
        cells.Add(Labelled("text block (wraps, steps down)", new Vector2(300, L(Kit.Kit.TBody) * 3), (c, r, _) =>
            Kit.Kit.TextBlock(c, r, "Thermal · Burn: damage over time; spreads to a burning neighbour.", Kit.Kit.TBody, Ui.Txt)));
        return cells;
    }

    private List<Cell> CentredCells()
    {
        float w = MathF.Min(720, Size.X - 120), h = L(Kit.Kit.TLabel) + L(Kit.Kit.TBody) * 4 + Kit.Kit.ReadyBarH + 64;
        return
        [
            new("centred modal", new Vector2(w, h + 40), (c, r, _) =>
            {
                Rect2 body = Kit.Kit.Modal(c, new Rect2(r.Position + new Vector2(0, 20), new Vector2(r.Size.X, h)), "CHOICE POINT · VOTE", 0, 2, true, new Rect2(r.Position, r.Size));
                float used = Kit.Kit.TextBlock(c, new Rect2(body.Position, new Vector2(body.Size.X, L(Kit.Kit.TBody) * 3)), "Two routes to the next wave. Each player votes; the board names the route once everyone has chosen.", Kit.Kit.TBody, Ui.Txt);
                Kit.Kit.ReadyBar(c, new Rect2(body.Position + new Vector2(0, used + Kit.Kit.S3), new Vector2(body.Size.X, Kit.Kit.ReadyBarH)), [true, false, true, true], 4, "VOTES");
            }),
        ];
    }

    private List<Cell> LayoutCells()
    {
        return
        [
            new("solver", new Vector2(10000, 10000), (c, r, o) =>
            {
                QuadrantLayout q = Areas(_pages[_page]).Quad ?? QuadrantSolver.Solve(Players, Size.X, Size.Y, 0.03f, Ui.TextScale);
                PanelRect p = q.Panels[Math.Min(Own(o), q.Panels.Count - 1)];
                float y = r.Position.Y, x = r.Position.X, w = r.Size.X;
                y += Kit.Kit.Caps(c, new Vector2(x, y), $"SIZE CLASS {p.Size} · {p.Rect.W:0} × {p.Rect.H:0}", w) + Kit.Kit.S1;
                y += Kit.Kit.Caps(c, new Vector2(x, y), $"{q.ShopCards} SHOP · {q.PickCards} PICKS · {q.SummaryLines} SUMMARY", w) + Kit.Kit.S2;
                // Dummy shop row: card count fixed, width from the panel (wider canvas → wider cards, never more).
                Rect2[] cols = [.. QuadrantSolver.Columns(new RectF(x, y, w, 0), q.ShopCards, Kit.Kit.S2).Select(cr => new Rect2(cr.X, cr.Y, cr.W, 0))];
                int nl = q.SummaryLines; // S quadrants: one name line
                Vector2 cm = Kit.Kit.CardMin(cols[0].Size.X, nl);
                float ch = MathF.Min(cm.Y, r.End.Y - y);
                string[] names = ["Security SMG", "Attack Drone", "Recipe Scanner", "Ballistics Chip"];
                string[] shorts = ["SMG", "Drone", "Scanner", "Ballistics"];
                CardKind[] kinds = [CardKind.Auto, CardKind.Auto, CardKind.Item, CardKind.Item];
                if (ch >= cm.Y - 1)
                    for (int i = 0; i < cols.Length; i++) Kit.Kit.Card(c, new Rect2(cols[i].Position, new Vector2(cols[i].Size.X, ch)), kinds[i], i == 0 ? CardState.Focus : CardState.None, names[i], 23 + i * 8, nameLines: nl, shortName: shorts[i]);
            }, false),
        ];
    }

    private List<Cell> StressCells()
    {
        var cells = new List<Cell>();
        StressFixture f = Stress;
        cells.Add(new Cell("strains", new Vector2(10000, Kit.Kit.ChipH * 2 + L(Kit.Kit.TMin) + 8), (c, r, _) =>
        {
            Kit.Kit.Caps(c, r.Position, $"STRAINS · {f.Strains.Count}", r.Size.X);
            float x = r.Position.X, y = r.Position.Y + L(Kit.Kit.TMin) + 2;
            foreach (StressFixture.Strain s in f.Strains)
            {
                string text = s.Set ? $"{s.Name} {s.Count}★" : $"{s.Name} {s.Count}";
                float cw = Kit.Kit.ChipWidth(text, s.Glyph);
                if (x + cw > r.End.X) { x = r.Position.X; y += Kit.Kit.ChipH + 4; }
                if (y + Kit.Kit.ChipH > r.End.Y + 0.5f) break;
                x += Kit.Kit.Chip(c, new Vector2(x, y), ChipKind.Strain, text, s.Glyph, Theme.Hex(s.Color, Ui.Txt2), r.End.X - x) + 6;
            }
        }, false));
        foreach (StressFixture.Stat s in StatDeltaText.LossesFirst(f.Stats, x => x.Sign))
        {
            StressFixture.Stat st = s;
            cells.Add(new Cell("stat " + s.Name, new Vector2(272, Kit.Kit.DeltaRowH(272, s.Name, s.Show(s.Before), s.Show(s.After))), (c, r, _) =>
                Kit.Kit.StatDelta(c, r, DeltaVariant.Row, st.Name, st.Show(st.Before), st.Show(st.After), "", st.Sign)));
        }
        Vector2 ts = Kit.Kit.TileMin(176);
        foreach (StressFixture.Weapon w in f.Weapons)
        {
            StressFixture.Weapon wp = w;
            CardKind mode = w.Mode switch { "aimed" => CardKind.Aimed, "hybrid" => CardKind.Hybrid, _ => CardKind.Auto };
            string? element = w.Element != null ? "element:" + w.Element : null;
            cells.Add(new Cell("weapon " + w.Name, ts, (c, r, _) => Kit.Kit.Tile(c, r, TileState.Filled, Ui.Fits(wp.Name, Kit.Kit.TLabel, r.Size.X - 2 * Kit.Kit.S2 - Kit.Kit.IconMin * 2 - 8, Ui.Bold) ? wp.Name : wp.Short, mode, Math.Min(wp.Tier, 3), wp.Tier >= 4, element)));
        }
        return cells;
    }
}
