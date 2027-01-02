using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Client.Ui.Kit;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// Pause › BUILDS (mockups.md §7, §5.2): every player's Breakdown at once, each with their own focus and page. 1P the whole
/// screen, 2P halves, 3–4P quadrants. Read-only, over the frozen wave or break; any joined player's Ⓑ goes back to the
/// pause card and Start / Esc resumes.
/// </summary>
public sealed class BuildsPage
{
    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly MenuMouse _mouse = new();
    private readonly BuildSheet[] _sheets = [new(), new(), new(), new()];
    private readonly MenuEdges[] _edges = [new(), new(), new(), new()];
    private readonly Queue<Btn>[] _script = [new(), new(), new(), new()];
    private World? _w;
    private double _time, _shownAt;

    /// <summary>The device in a slot (button glyphs), and whether it's plugged in.</summary>
    public Func<int, DeviceId?> DeviceOf { get; set; } = _ => null;
    public Func<int, bool> IsConnected { get; set; } = _ => true;

    public bool Visible => _layer.Visible;

    // For the self-test (RunMouseCheck).
    internal MenuMouse Mouse => _mouse;
    internal int PageIndex => _sheets[0].PageIndex;

    public BuildsPage(Node parent, int layer = 5)
    {
        _layer = new CanvasLayer { Layer = layer, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(c => _mouse.Paint(() => Paint(c)));
        _layer.AddChild(_canvas);
    }

    public void Show(World w)
    {
        _w = w;
        _shownAt = _time;
        for (int p = 0; p < _sheets.Length; p++)
        {
            _sheets[p].Reset();
            _edges[p].Reset(); // the A that opened BUILDS must be released first
        }
        _layer.Visible = true;
        _canvas.QueueRedraw();
    }

    public void Hide()
    {
        _layer.Visible = false;
        if (_w is { InBreak: false }) BuildModels.Release(); // a break keeps its pictures
        _w = null;
    }

    /// <summary>Scripted presses for a player (agents' screenshots): "RB DOWN Y".</summary>
    public void Script(int slot, string keys)
    {
        foreach (string k in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (Enum.TryParse(k, true, out Btn b)) _script[slot].Enqueue(b);
    }

    /// <summary>Per frame. Returns 1 when anyone's Ⓑ closes it, 2 on Start / Esc (resume).</summary>
    public int Update(World w, double delta, Func<int, MenuButtons> buttons)
    {
        _time += delta;
        _w = w;
        int result = 0;
        _mouse.Update(_canvas, true);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            if (_script[p].Count > 0 && _time - _shownAt > 0.2) _edges[p].Inject(_script[p].Dequeue());
            MenuButtons held = buttons(p);
            if (DeviceOf(p) is { Kind: DeviceKind.KeyboardMouse })
            {
                _mouse.Press(ref held);
                if (_mouse.Active) _sheets[p].Point(_mouse.At);
            }
            _edges[p].Update(held, (float)delta);
            if (_edges[p].Pressed(Btn.Start)) result = 2;
            else if ((_edges[p].Pressed(Btn.B) || _edges[p].Pressed(Btn.View)) && result == 0) result = 1;
            else _sheets[p].Update(_edges[p]);
        }
        if (result != 0) Hide();
        else _canvas.QueueRedraw();
        return result;
    }

    private void Paint(UiCanvas c)
    {
        if (_w is not World w) return;
        int n = Math.Max(1, w.Setup.PlayerCount);
        using var text = Ui.TextFor(n);
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.ScrimModal);
        float hintH = MathF.Max(32, Line(TMin) + 8);
        if (n == 1)
        {
            c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.ScrimModal); // twice: the break's hint row lies under this one
            _sheets[0].Draw(c, new Rect2(38, 24, 1204, 776 - hintH - S3 - 24), w, 0, SheetSize.Wide);
            HintBar(c, new Rect2(38, 776 - hintH, 1204, hintH), _sheets[0].Hints(), Ui.IsKeyboard(DeviceOf(0)));
            return;
        }
        QuadrantLayout q = QuadrantSolver.Solve(n, Ui.W, Ui.H, Theme.Size("safe.menu", 0.03f), Ui.TextScale);
        static Rect2 R(RectF r) => new(r.X, r.Y, r.W, r.H);
        for (int p = 0; p < Math.Min(n, q.Panels.Count); p++)
        {
            bool left = !w.IsActive(p), gone = left || !IsConnected(p), kb = Ui.IsKeyboard(DeviceOf(p));
            Rect2 fr = R(q.Panels[p].Rect);
            string name = w.Character(p) is { } ch ? BuildSheet.CharacterName(ch.Display) : "";
            Rect2 body = PlayerFrame(c, fr, p, gone ? FrameState.Disconnected : FrameState.Active, name, _time, kb, words: left ? "Left the run · build kept" : "Controller disconnected · build kept");
            if (gone) continue;
            var hints = new Rect2(body.Position.X, body.End.Y - hintH, body.Size.X, hintH);
            Vector2 at = fr.Position + new Vector2(8, FrameHeader + 4);
            _sheets[p].Draw(c, new Rect2(at, new Vector2(fr.Size.X - 16, hints.Position.Y - S1 - at.Y)), w, p, n == 2 ? SheetSize.Half : SheetSize.Quad);
            HintBar(c, hints, _sheets[p].Hints(), kb);
        }
        if ((q.Strip ?? q.SharedQuadrant) is not RectF s) return;
        Ui.Box(c, R(s), Ui.Strip, Ui.LineFrame, Hair, RSm);
        Ui.TextMid(c, R(s).Position, s.H, "FULL BUILD", TMin, Ui.Txt, Ui.Bold, s.W, HorizontalAlignment.Center);
    }
}
