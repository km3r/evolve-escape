using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// The disconnect pause (ui-ux §6.11 / §19.5; BUG-0010, user: "need controller disconnect popup"). While a run player's
/// controller is gone everything freezes behind a dim and a card naming who dropped. Reconnecting resumes; so does a free
/// controller pressing A (it takes over the lowest dropped slot). In a wave, play resumes after a 3 s countdown.
/// 2P+: any joined, connected player can hold X (0.5 s) to continue without every dropped player (Q-064, M5 Issue 8):
/// the sim's <c>leave</c> command; hidden in solo and when every player still in is dropped (ui-ux §19.5).
/// </summary>
public sealed class DisconnectOverlay
{
    private const double ResumeSeconds = 3.0;
    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly Dictionary<DeviceId, MenuEdges> _free = new();
    private readonly Dictionary<DeviceId, MenuEdges> _joined = new();
    private bool _canLeave;
    private bool _keyLeaves, _freeKeys; // only the keyboard can hold X, or take over
    private int _players = 1;
    private float _leaveHold;
    private int[] _dropped = [];
    private bool _anyFree;
    private readonly MenuMouse _mouse = new();
    private double _resumeLeft, _toastUntil, _time;
    private string _toast = "";

    public DisconnectOverlay(Node parent)
    {
        _layer = new CanvasLayer { Layer = 6, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(c => _mouse.Paint(() => Paint(c)));
        _layer.AddChild(_canvas);
    }

    /// <summary>
    /// Per frame while a run is playing. Returns true while the sim must stay frozen: a slot is dropped, or the resume
    /// countdown runs (waves only).
    /// </summary>
    public bool Update(double delta, SlotRouter router, IEnumerable<DeviceId> devices, bool inWave, bool keyboardSuppressed,
                       World? world = null, Action<int>? leave = null)
    {
        _time += delta;
        _players = world?.Setup.PlayerCount ?? 1;
        _dropped = router.DroppedSlots().Where(s => world == null || !world.HasLeft(s)).ToArray(); // a player who left isn't waited on
        _canLeave = false;
        _leaveHold = 0f;
        _mouse.Update(_canvas, _dropped.Length > 0 && !keyboardSuppressed, delta);
        if (_dropped.Length > 0 && world != null && leave != null && world.Setup.PlayerCount > 1)
        {
            // Continue without (§19.5): a joined, connected player still in holds X.
            for (int s = 0; s < SimConstants.MaxPlayers; s++)
            {
                if (!world.IsActive(s) || world.HasLeft(s) || Array.IndexOf(_dropped, s) >= 0) continue;
                if (router.DeviceInSlot(s) is not DeviceId d) continue;
                _keyLeaves = d.Kind == DeviceKind.KeyboardMouse && (_keyLeaves || !_canLeave);
                _canLeave = true;
                if (!_joined.TryGetValue(d, out MenuEdges? je)) _joined[d] = je = new MenuEdges();
                MenuButtons held = MenuButtons.Read(d, keyboardSuppressed);
                if (d.Kind == DeviceKind.KeyboardMouse && !held.Suppressed) _mouse.Press(ref held);
                je.Update(held, (float)delta);
                _leaveHold = MathF.Max(_leaveHold, MathF.Min(1f, je.HeldFor(Btn.X) / 0.5f));
                if (je.HeldFor(Btn.X) < 0.5f) continue;
                foreach (int gone in _dropped)
                    if (world.WhyCannotLeave(gone) == null) leave(gone);
                je.Reset();
                _toast = _dropped.Length == 1 ? $"Continuing without P{_dropped[0] + 1}" : "Continuing without the dropped players";
                _toastUntil = _time + 2.5;
                _dropped = router.DroppedSlots().Where(x => !world.HasLeft(x)).ToArray();
                break;
            }
        }
        else _joined.Clear();
        if (_dropped.Length > 0)
        {
            // A free device's A takes over the lowest dropped slot.
            _anyFree = _freeKeys = false;
            foreach (DeviceId d in devices)
            {
                if (router.SlotOf(d) >= 0) continue;
                _freeKeys = d.Kind == DeviceKind.KeyboardMouse && (_freeKeys || !_anyFree); // only the keyboard is free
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
        using var text = Ui.TextFor(_players); // Q-182
        if (_dropped.Length == 0 && _resumeLeft <= 0)
        {
            if (_time < _toastUntil) Toast(c);
            return;
        }
        float dim = _dropped.Length > 0 ? 0.6f : 0.6f * (float)(_resumeLeft / ResumeSeconds);
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.Black with { A = dim });
        if (_dropped.Length == 0)
        {
            Ui.Text(c, new Vector2(0, 360), $"RESUMING IN {Math.Ceiling(_resumeLeft):0}", TDisplay, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
            Ui.Text(c, new Vector2(0, 360 + Line(TDisplay)), "get ready", TBody, Ui.Txt2, null, Ui.W, HorizontalAlignment.Center);
            if (_time < _toastUntil) Toast(c);
            return;
        }
        // The dropped player's card (mockups.md §7): hazard band, their shape, what to do, and continuing without them.
        int first = _dropped[0];
        bool one = _dropped.Length == 1;
        const float x = 322, w = 636, band = 12;
        float lh = Line(TBody), hold = MathF.Max(56, HoldH), pad = 32;
        string title = one ? $"P{first + 1}'S CONTROLLER DISCONNECTED" : $"{_dropped.Length} CONTROLLERS DISCONNECTED";
        List<string> body = Ui.Wrap(_anyFree ? _freeKeys ? $"Reconnect it, or press Enter on the keyboard to take over P{first + 1}." : $"Reconnect it, or press A on any free controller to take over P{first + 1}." : "Plug it back in to continue. All timers are stopped.", TBody, w);
        float need = pad + 44 + S4 + (one ? 0 : _dropped.Length * (lh + S1) + S2) + body.Count * lh + (_canLeave ? S5 + Line(TMin) + S1 + hold : 0) + S5;
        float h = MathF.Max(336, need);
        var card = new Rect2(290, (Ui.H - h) / 2, 700, h);
        Ui.Box(c, card, Ui.ModalBg, one ? Ui.PlayerColor(first) : Ui.Txt2, FrameW, RLg);
        Ticks(c, card);
        Hazard(c, new Rect2(card.Position + new Vector2(FrameW, FrameW), new Vector2(card.Size.X - 2 * FrameW, band)));
        float y = card.Position.Y + pad;
        Ui.Draw(c, Ui.Shape(first), new Vector2(x, y), 44, Ui.PlayerColor(first));
        Ui.TextMid(c, new Vector2(x + 44 + S3, y), 44, title, TNum, Ui.Txt, Ui.Bold, w - 44 - S3);
        y += 44 + S4;
        if (!one)
        {
            foreach (int s in _dropped)
            {
                Ui.Draw(c, Ui.Shape(s), new Vector2(x, y + (lh - IconCard) / 2), IconCard, Ui.PlayerColor(s));
                Ui.Text(c, new Vector2(x + IconCard + S2, y), $"P{s + 1} · controller disconnected", TBody, Ui.Txt2, null, w - IconCard - S2);
                y += lh + S1;
            }
            y += S2;
        }
        foreach (string line in body) { Ui.Text(c, new Vector2(x, y), line, TBody, Ui.Txt, null, w); y += lh; }
        if (_canLeave)
        {
            float by = card.End.Y - S5 - hold;
            Ui.Text(c, new Vector2(x, by - S1 - Line(TMin)), "Going on without them is for the rest of the run.", TMin, Ui.Txt2, null, w);
            HoldX(c, new Rect2(x, by, w, hold), $"Continue without {(one ? $"P{first + 1}" : "them")}");
        }
        else Ui.Text(c, new Vector2(x, card.End.Y - S5 - Line(TMin)), "PAUSED · all timers stopped", TMin, Ui.Txt2, null, w);
        if (_time < _toastUntil) Toast(c);
    }

    /// <summary>The kit's HoldButton, held with X (any connected player, so no focus frame).</summary>
    private void HoldX(CanvasItem c, Rect2 r, string label)
    {
        _mouse.Key(r, "hold X");
        Ui.Box(c, r, Ui.ButtonBg, _leaveHold > 0 ? Ui.Focus : Ui.LineIdle, _leaveHold > 0 ? FocusW : Hair, RMd);
        Hazard(c, new Rect2(r.Position + new Vector2(FocusW, FocusW), new Vector2(r.Size.X - 2 * FocusW, 8)));
        if (_leaveHold > 0) c.DrawRect(new Rect2(r.Position + new Vector2(FocusW, r.Size.Y - 8), new Vector2((r.Size.X - 2 * FocusW) * _leaveHold, 5)), Ui.Txt);
        float x = r.Position.X + S3, y = r.Position.Y + 8, h = r.Size.Y - 8;
        x += Ui.TextMid(c, new Vector2(x, y), h, "hold", TMin, Ui.Txt2) + S1;
        x += Ui.Button(c, new Vector2(x, y + (h - 26) / 2), "X", _keyLeaves) + S2;
        Ui.TextMid(c, new Vector2(x, y), h, label, TLabel, Ui.Txt, Ui.Bold, r.End.X - S3 - x);
    }

    private void Toast(UiCanvas c)
    {
        float w = Ui.Width(_toast, TBody) + 2 * S4;
        var r = new Rect2(640 - w / 2, 168, w, ToastH);
        Ui.Box(c, r, Ui.Tooltip, Ui.Txt2, Hair, RSm);
        Ui.TextMid(c, r.Position + new Vector2(S4, 0), ToastH, _toast, TBody, Ui.Txt);
    }
}
