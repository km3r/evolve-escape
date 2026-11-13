using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The disconnect pause (ui-ux §6.11 / §19.5; BUG-0010, user: "need controller disconnect popup"). While a run player's
/// controller is gone everything freezes behind a dim and a card naming who dropped. Reconnecting resumes; so does a free
/// controller pressing A (it takes over the lowest dropped slot). In a wave, play resumes after a 3 s countdown.
/// Not built yet: "continue without Pn" (Q-064; needs a sim action that removes a player mid-run).
/// </summary>
public sealed class DisconnectOverlay
{
    private const double ResumeSeconds = 3.0;
    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly Dictionary<DeviceId, MenuEdges> _free = new();
    private int[] _dropped = [];
    private bool _anyFree;
    private double _resumeLeft, _toastUntil, _time;
    private string _toast = "";

    public DisconnectOverlay(Node parent)
    {
        _layer = new CanvasLayer { Layer = 6, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
    }

    /// <summary>
    /// Per frame while a run is playing. Returns true while the sim must stay frozen: a slot is dropped, or the resume
    /// countdown runs (waves only).
    /// </summary>
    public bool Update(double delta, SlotRouter router, IEnumerable<DeviceId> devices, bool inWave, bool keyboardSuppressed)
    {
        _time += delta;
        _dropped = router.DroppedSlots().ToArray();
        if (_dropped.Length > 0)
        {
            // A free device's A takes over the lowest dropped slot.
            _anyFree = false;
            foreach (DeviceId d in devices)
            {
                if (router.SlotOf(d) >= 0) continue;
                _anyFree = true;
                if (!_free.TryGetValue(d, out MenuEdges? e)) _free[d] = e = new MenuEdges();
                e.Update(MenuButtons.Read(d, keyboardSuppressed), (float)delta);
                if (!e.Pressed(Btn.A)) continue;
                int slot = _dropped[0];
                if (router.TakeOver(slot, d))
                {
                    _toast = $"P{slot + 1} is now on {(d.Kind == DeviceKind.KeyboardMouse ? "keyboard" : "controller " + (d.Index + 1))}";
                    _toastUntil = _time + 2.5;
                    _dropped = router.DroppedSlots().ToArray();
                    break;
                }
            }
            _resumeLeft = inWave ? ResumeSeconds : 0;
        }
        else if (_resumeLeft > 0) _resumeLeft = Math.Max(0, _resumeLeft - delta);
        else _free.Clear(); // fresh edges next time (a held A never takes over by itself)
        _layer.Visible = _dropped.Length > 0 || _resumeLeft > 0 || _time < _toastUntil;
        _canvas.QueueRedraw();
        return _dropped.Length > 0 || _resumeLeft > 0;
    }

    public void Hide()
    {
        _dropped = [];
        _resumeLeft = 0;
        _layer.Visible = false;
    }

    private void Paint(UiCanvas c)
    {
        if (_dropped.Length == 0 && _resumeLeft <= 0)
        {
            if (_time < _toastUntil) Toast(c);
            return;
        }
        float dim = _dropped.Length > 0 ? 0.6f : 0.6f * (float)(_resumeLeft / ResumeSeconds);
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), new Color(0, 0, 0, dim));
        if (_dropped.Length == 0)
        {
            Ui.Text(c, new Vector2(0, 360), $"RESUMING IN {Math.Ceiling(_resumeLeft):0}", 49, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
            Ui.Text(c, new Vector2(0, 424), "get ready", 26, Ui.Txt2, null, Ui.W, HorizontalAlignment.Center);
            if (_time < _toastUntil) Toast(c);
            return;
        }
        int first = _dropped[0];
        Color frame = _dropped.Length == 1 ? Ui.PlayerColor(first) : Ui.Txt2;
        var card = new Rect2(290, 232, 700, 240 + 40 * (_dropped.Length - 1));
        Ui.Box(c, card, Ui.ModalBg with { A = 0.96f }, frame, 3, 8);
        Ui.Draw(c, Ui.Shape(first), new Vector2(322, 256), 44, Ui.PlayerColor(first));
        string title = _dropped.Length == 1 ? $"P{first + 1}'S CONTROLLER DISCONNECTED" : $"{_dropped.Length} CONTROLLERS DISCONNECTED";
        Ui.Text(c, new Vector2(382, 258), title, 34, Ui.Txt, Ui.Bold, 590);
        float y = 320;
        if (_dropped.Length > 1)
            foreach (int s in _dropped)
            {
                Ui.Draw(c, Ui.Shape(s), new Vector2(322, y + 4), 24, Ui.PlayerColor(s));
                Ui.Text(c, new Vector2(356, y), $"P{s + 1} · controller disconnected", 24, Ui.Txt2);
                y += 40;
            }
        string body = _anyFree ? $"Reconnect it, or press A on any free controller to take over P{first + 1}." : "Plug it back in to continue.";
        foreach (string line in Ui.Wrap(body, 26, 636, 2)) { Ui.Text(c, new Vector2(322, y), line, 26, Ui.Txt); y += 34; }
        c.DrawLine(new Vector2(322, y + 14), new Vector2(958, y + 14), Ui.Rule, 1);
        Ui.Text(c, new Vector2(322, y + 30), "PAUSED · all timers stopped", 22, Ui.Txt2);
        if (_time < _toastUntil) Toast(c);
    }

    private void Toast(UiCanvas c)
    {
        float w = Ui.Width(_toast, 24) + 32;
        var r = new Rect2(640 - w / 2, 180, w, 40);
        Ui.Box(c, r, new Color(0.08f, 0.09f, 0.11f, 0.97f), Ui.Txt2, 1, 5);
        Ui.TextMid(c, r.Position + new Vector2(16, 0), 40, _toast, 24, Ui.Txt);
    }
}
