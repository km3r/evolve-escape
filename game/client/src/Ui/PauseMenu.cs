using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The in-run pause menu (`docs/design/ui/pause-menu.md`, Issue 2). Any joined, connected player's Start / Esc opens it
/// in waves and the break; the whole game stops (Main stops stepping the sim, freezes UI timers and presentation). One
/// shared focus that any joined player drives (Q-130). Resuming in a wave runs a 1 s READY count first (Q-131); in the
/// break the menu just closes. The disconnect overlay always draws on top (layer 6 vs 5).
/// Issue 2 ships RESUME only; BUILDS, WAVE, HELP, SETTINGS, RESTART and ABANDON land in Issues 3–6 as new items.
/// </summary>
public sealed class PauseMenu
{
    public const double ReadySeconds = 1.0;
    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly Dictionary<DeviceId, MenuEdges> _edges = new();
    private readonly List<(string Label, string Help)> _items = [("RESUME", "Back to the run.")];
    private bool _open;
    private double _readyLeft;
    private int _focus, _opener = -1, _mover = -1;
    private string _reason = "";
    private DeviceId? _last;
    private string _runLine = "";

    public PauseMenu(Node parent)
    {
        _layer = new CanvasLayer { Layer = 5, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
    }

    /// <summary>The card is up (the sim, UI timers and presentation are frozen).</summary>
    public bool IsOpen => _open;

    /// <summary>The sim must not step: the card is up or the READY count runs.</summary>
    public bool Holding => _open || _readyLeft > 0;

    /// <summary>
    /// Per frame while a run is playing. <paramref name="canOpen"/>: a wave or break is running (no results, no run end).
    /// <paramref name="overlayUp"/>: the disconnect overlay holds the game; input here waits, and a READY count goes back
    /// to the card. Returns <see cref="Holding"/>.
    /// </summary>
    public bool Update(double delta, SlotRouter router, bool keyboardSuppressed, bool canOpen, bool inWave, World world, bool overlayUp)
    {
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
        // The card: the first device with input this frame acts; the rest of this frame's input is dropped (§18.2).
        foreach ((DeviceId d, int slot) in devices)
        {
            MenuEdges e = _edges[d];
            int dy = e.StepY;
            bool a = e.Pressed(Btn.A), back = e.Pressed(Btn.B) || e.Pressed(Btn.Start);
            if (dy == 0 && !a && !back) continue;
            _last = d;
            if (dy != 0) { _focus = Math.Clamp(_focus + dy, 0, _items.Count - 1); _mover = slot; }
            else if (back || (a && _focus == 0)) Close(inWave);
            break;
        }
        Redraw();
        return Holding;
    }

    /// <summary>Open the card for a player (their Start), or for anyone with a reason (auto-pause; Issue 7).</summary>
    public void OpenBy(int slot, DeviceId? device = null, string reason = "")
    {
        _open = true;
        _readyLeft = 0;
        _focus = 0;
        _opener = slot;
        _mover = slot;
        _reason = reason;
        if (device != null) _last = device;
    }

    /// <summary>Close the card; a wave gets the 1 s READY count before the sim steps again.</summary>
    public void Close(bool inWave)
    {
        _open = false;
        _readyLeft = inWave ? ReadySeconds : 0;
    }

    /// <summary>Leave the run (results, menu, select): no card, no count, fresh edges next run.</summary>
    public void Hide()
    {
        _open = false;
        _readyLeft = 0;
        _edges.Clear();
        _layer.Visible = false;
    }

    /// <summary>Self-test fit probe: draw the card (or READY) for a world without input.</summary>
    public void ProbeShow(World w, int opener, string reason = "", bool ready = false)
    {
        _runLine = RunLine(w);
        OpenBy(opener, null, reason);
        if (ready) Close(inWave: true);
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
        string line = $"{biome} · W{r.WaveIndex + 1} of {r.WaveCount}" + (difficulty.Length > 0 ? $" · {difficulty}" : "") + $" · {clock}";
        return line.Length <= 40 || difficulty.Length == 0 ? line : $"{biome} · W{r.WaveIndex + 1} of {r.WaveCount} · {clock}"; // drop the difficulty first
    }

    private void Paint(UiCanvas c)
    {
        if (!Holding) return;
        if (!_open)
        {
            // READY (Q-131): the dim fades 60% → 0 over 1 s.
            float fade = (float)(_readyLeft / ReadySeconds);
            c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), new Color(0, 0, 0, 0.6f * fade));
            Ui.Text(c, new Vector2(0, 360), "READY", 49, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
            return;
        }
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), new Color(0, 0, 0, 0.6f));
        bool big = Ui.TextScale > 1.05f; // the 130% layout (§2)
        float x0 = big ? 280 : 360, x1 = big ? 1000 : 920, y0 = big ? 40 : 80, y1 = big ? 760 : 720;
        float titleY = big ? 64 : 104, runY = big ? 124 : 156, ruleY = big ? 164 : 192, itemY = big ? 176 : 208;
        float itemH = big ? 64 : 52, pitch = big ? 72 : 60, helpY = big ? 684 : 636, hintY = big ? 724 : 672;
        float left = x0 + 32, right = x1 - 32;
        Color frame = _opener >= 0 && _reason.Length == 0 ? Ui.PlayerColor(_opener) : Ui.Txt2;
        Ui.Box(c, new Rect2(x0, y0, x1 - x0, y1 - y0), Ui.ModalBg with { A = 0.96f }, frame, 3, 8);

        // Title row: PAUSED + who (shape, colour, word) or the auto-pause reason in the right slot.
        Ui.Text(c, new Vector2(left, titleY), "PAUSED", 36, Ui.Txt, Ui.Bold);
        if (_reason.Length > 0) Ui.Text(c, new Vector2(left, titleY + 6), _reason, 26, Ui.Txt2, null, right - left, HorizontalAlignment.Right);
        else if (_opener >= 0)
        {
            string who = $"by P{_opener + 1}";
            float w = Ui.Width(who, 26);
            Ui.Text(c, new Vector2(right - w, titleY + 6), who, 26, Ui.PlayerColor(_opener));
            Ui.Draw(c, Ui.Shape(_opener), new Vector2(right - w - 30, titleY + 10), 22, Ui.PlayerColor(_opener));
        }
        Ui.Text(c, new Vector2(left, runY), _runLine, 22, Ui.Txt2, null, right - left);
        c.DrawLine(new Vector2(left, ruleY), new Vector2(right, ruleY), Ui.Rule, 1);

        for (int i = 0; i < _items.Count; i++)
        {
            var r = new Rect2(left, itemY + i * pitch, right - left, itemH);
            bool on = i == _focus;
            if (on)
            {
                Ui.Box(c, r, Ui.Card, Ui.Txt, 2, 6);
                Ui.TextMid(c, new Vector2(r.Position.X + 16, r.Position.Y), itemH, "▸", 30, Ui.Txt, Ui.Bold);
                if (_mover >= 0) Ui.Draw(c, Ui.Shape(_mover), r.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(_mover));
            }
            Ui.TextMid(c, new Vector2(r.Position.X + 52, r.Position.Y), itemH, _items[i].Label, 30, on ? Ui.Txt : Ui.Txt2, Ui.Bold, r.Size.X - 68);
        }
        Ui.Text(c, new Vector2(left, helpY), _items[_focus].Help, 24, Ui.Txt2, null, right - left);
        bool kb = _last is { Kind: DeviceKind.KeyboardMouse };
        Ui.Hints(c, new Vector2(left, hintY), 32, [("A", "Select"), ("B", "Resume"), ("↑↓", "Move")], kb, 24, right);
    }
}
