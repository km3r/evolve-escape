using System;
using System.Collections.Generic;
using System.Globalization;
using Evolve.Client.Ui;
using U = Evolve.Client.Ui.Ui;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Playtest;

/// <summary>
/// Live tuning (F6; docs/tech/playtest-tools.md): the run's difficulty knobs (<see cref="World.TuneKnobs"/>), changed
/// mid-run. Each change is a <c>tune</c> console line, so it's in the replay, the log and the report. The game holds
/// while the panel is open. ↑↓ knob, ◀▶ step (×0.05 / ±1), R / X resets the knob, F6 / Esc / B closes.
/// </summary>
public sealed class TunePanel
{
    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly KeyEdges _keys = new();
    private readonly Dictionary<DeviceId, MenuEdges> _pads = [];
    private World? _world;
    private int _row;
    private string _status = "";
    private Func<string, bool>? _run;

    public TunePanel(Node parent)
    {
        _layer = new CanvasLayer { Layer = 8, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
    }

    public bool Visible => _layer.Visible;

    /// <summary><paramref name="run"/> runs a console line through the session (and logs it); true = it worked.</summary>
    public void Open(World world, Func<string, bool> run)
    {
        _world = world;
        _run = run;
        _status = "";
        _keys.Reset();
        foreach (MenuEdges e in _pads.Values) e.Reset();
        _layer.Visible = true;
    }

    public void Close() => _layer.Visible = false;

    public void Update(double delta, IEnumerable<DeviceId> devices)
    {
        if (!Visible || _world == null) return;
        _keys.Update();
        int dx = (_keys.Pressed(Key.Right) ? 1 : 0) - (_keys.Pressed(Key.Left) ? 1 : 0);
        int dy = (_keys.Pressed(Key.Down) ? 1 : 0) - (_keys.Pressed(Key.Up) ? 1 : 0);
        bool reset = _keys.Pressed(Key.R) || _keys.Pressed(Key.Backspace), close = _keys.Pressed(Key.F6) || _keys.Pressed(Key.Escape);
        foreach (DeviceId d in devices)
        {
            if (d.Kind != DeviceKind.Pad) continue;
            if (!_pads.TryGetValue(d, out MenuEdges? e)) { _pads[d] = e = new MenuEdges(); e.Reset(); }
            e.Update(MenuButtons.Read(d, false), (float)delta);
            dx += e.StepX;
            dy += e.StepY;
            reset |= e.Pressed(Btn.X);
            close |= e.Pressed(Btn.B); // not Start: still held next frame, it would open the pause menu
        }
        if (close) { Close(); return; }
        IReadOnlyList<TuneKnob> knobs = World.TuneKnobs;
        _row = Math.Clamp(_row + Math.Sign(dy), 0, knobs.Count - 1);
        TuneKnob k = knobs[_row];
        float tuned = _world.Tuning.TryGetValue(k.Name, out float v) ? v : k.Additive ? 0f : 1f;
        float next = reset ? (k.Additive ? 0f : 1f) : k.Additive ? tuned + Math.Sign(dx) : MathF.Round(MathF.Max(0f, tuned + 0.05f * Math.Sign(dx)) * 100f) / 100f;
        if ((dx != 0 || reset) && next != tuned)
        {
            string line = string.Create(CultureInfo.InvariantCulture, $"tune {k.Name} {next:0.##}");
            _status = _run!(line) ? line : $"{line}: refused";
        }
        _canvas.QueueRedraw();
    }

    private void Paint(UiCanvas c)
    {
        if (_world == null) return;
        IReadOnlyList<TuneKnob> knobs = World.TuneKnobs;
        float x = 820, y = 70, w = 440, rowH = 34, h = 120 + knobs.Count * rowH;
        U.Box(c, new Rect2(x, y, w, h), U.ModalBg, U.Txt2, 2, 8);
        U.Text(c, new Vector2(x + 20, y + 14), "LIVE TUNING", 28, U.Txt, U.Bold, w - 40);
        U.Text(c, new Vector2(x + 20, y + 48), "On top of the difficulty; recorded in the replay", 18, U.Txt2, null, w - 40);
        float ry = y + 80;
        for (int i = 0; i < knobs.Count; i++)
        {
            TuneKnob k = knobs[i];
            bool cur = i == _row, tuned = _world.Tuning.TryGetValue(k.Name, out float v);
            if (cur) U.Box(c, new Rect2(x + 10, ry - 2, w - 20, rowH - 2), U.Card, U.Txt, 2, 4);
            U.Text(c, new Vector2(x + 22, ry + 2), k.Name, 20, tuned ? U.Txt : U.Txt2, tuned ? U.Bold : null, 190);
            string val = tuned ? (k.Additive ? v.ToString("+0;-0", CultureInfo.InvariantCulture) : "×" + v.ToString("0.00", CultureInfo.InvariantCulture)) : "—";
            U.Text(c, new Vector2(x + 220, ry + 2), val, 20, tuned ? U.Txt : U.Off, U.Bold, 90);
            U.Text(c, new Vector2(x + 310, ry + 2), "now " + _world.CurrentValue(k).ToString("0.##", CultureInfo.InvariantCulture), 18, U.Txt2, null, 110);
            ry += rowH;
        }
        U.Text(c, new Vector2(x + 20, ry + 4), _status.Length > 0 ? _status : "◀▶ step · R / X reset · F6 / B close", 18, U.Txt2, null, w - 40);
    }
}
