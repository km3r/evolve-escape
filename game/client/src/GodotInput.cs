using System;
using System.Collections.Generic;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Reads Godot devices into <see cref="DeviceState"/> and feeds the engine-free <see cref="SlotRouter"/>.
/// Joining: A (pad) or Enter (keyboard) joins, Back / Backspace leaves, Start (pad) or Enter again (keyboard) starts.
/// Hotplug is detected by comparing connected pads each frame (robust across Godot versions).
/// </summary>
public sealed class GodotInput
{
    private readonly HashSet<int> _knownPads = [];
    private readonly Dictionary<DeviceId, (bool join, bool leave, bool start)> _prev = new();

    public SlotRouter Router { get; } = new();

    /// <summary>Set by Main: world-space direction from a slot's player to the mouse cursor on the ground.</summary>
    public Func<int, (float X, float Y)?>? CursorDirectionForSlot { get; set; }

    /// <summary>While true (debug console open), the keyboard and mouse player gets no input.</summary>
    public bool KeyboardSuppressed { get; set; }

    public GodotInput()
    {
        foreach (int pad in Input.GetConnectedJoypads()) _knownPads.Add(pad);
    }

    /// <summary>Call once per frame. Returns true when the player pressed start this frame.</summary>
    public bool Poll()
    {
        var now = new HashSet<int>();
        foreach (int pad in Input.GetConnectedJoypads()) now.Add(pad);
        foreach (int pad in _knownPads)
            if (!now.Contains(pad)) Router.DeviceDisconnected(DeviceId.Pad(pad));
        foreach (int pad in now)
            if (!_knownPads.Contains(pad)) Router.DeviceConnected(DeviceId.Pad(pad));
        _knownPads.Clear();
        _knownPads.UnionWith(now);

        bool startPressed = false;
        foreach (int pad in now)
        {
            var id = DeviceId.Pad(pad);
            startPressed |= Edges(id, Input.IsJoyButtonPressed(pad, JoyButton.A), Input.IsJoyButtonPressed(pad, JoyButton.Back),
                                  Input.IsJoyButtonPressed(pad, JoyButton.Start));
        }

        // Keyboard: Enter joins, and Enter again (once joined) starts.
        bool enter = Input.IsPhysicalKeyPressed(Key.Enter);
        bool alreadyIn = Router.SlotOf(DeviceId.KeyboardMouse) >= 0;
        startPressed |= Edges(DeviceId.KeyboardMouse, enter && !alreadyIn, Input.IsPhysicalKeyPressed(Key.Backspace), enter && alreadyIn);
        return startPressed;
    }

    private bool Edges(DeviceId id, bool join, bool leave, bool start)
    {
        _prev.TryGetValue(id, out var p);
        _prev[id] = (join, leave, start);
        if (Router.Phase != RouterPhase.Joining) return false;
        if (join && !p.join) Router.TryJoin(id);
        if (leave && !p.leave) Router.Leave(id);
        return start && !p.start && Router.SlotOf(id) >= 0;
    }

    public void Gather(PlayerCommand[] commands) => Router.Gather(Read, commands);

    private readonly (bool L, bool R, bool Ok, bool Back)[] _menuPrev = new (bool, bool, bool, bool)[SimConstants.MaxPlayers];

    /// <summary>
    /// Menu presses for a joined slot this frame (character select): left/right (d-pad, left stick, A/D or arrows),
    /// confirm (A / Enter) and back (B / Backspace / Escape). Edges only, so holding a direction moves once.
    /// </summary>
    public (int Move, bool Confirm, bool Back) MenuEdges(int slot)
    {
        DeviceId? device = Router.DeviceInSlot(slot);
        if (device is not DeviceId id) return (0, false, false);
        bool l, r, ok, back;
        if (id.Kind == DeviceKind.Pad)
        {
            float x = Input.GetJoyAxis(id.Index, JoyAxis.LeftX);
            l = Input.IsJoyButtonPressed(id.Index, JoyButton.DpadLeft) || x < -0.6f;
            r = Input.IsJoyButtonPressed(id.Index, JoyButton.DpadRight) || x > 0.6f;
            ok = Input.IsJoyButtonPressed(id.Index, JoyButton.A);
            back = Input.IsJoyButtonPressed(id.Index, JoyButton.B);
        }
        else
        {
            bool k = !KeyboardSuppressed;
            l = k && (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left));
            r = k && (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right));
            ok = k && Input.IsPhysicalKeyPressed(Key.Enter);
            back = k && (Input.IsPhysicalKeyPressed(Key.Backspace) || Input.IsPhysicalKeyPressed(Key.Escape));
        }
        var p = _menuPrev[slot];
        _menuPrev[slot] = (l, r, ok, back);
        return ((r && !p.R ? 1 : 0) - (l && !p.L ? 1 : 0), ok && !p.Ok, back && !p.Back);
    }

    private readonly (bool U, bool D, bool Ok, bool Back, bool Alt, bool Detail)[] _navPrev = new (bool, bool, bool, bool, bool, bool)[SimConstants.MaxPlayers];

    /// <summary>
    /// Vertical menu presses for a joined slot (break panels, M2): up/down (d-pad, left stick, W/S or arrows), confirm
    /// (A / Enter), back (B / Backspace) and alt (X / L: lock a shop card). Edges only. Separate edge state from <see cref="MenuEdges"/>.
    /// </summary>
    public (int Y, bool Confirm, bool Back, bool Alt, bool Detail) MenuNav(int slot)
    {
        DeviceId? device = Router.DeviceInSlot(slot);
        if (device is not DeviceId id) return (0, false, false, false, false);
        bool u, d, ok, back, alt, detail;
        if (id.Kind == DeviceKind.Pad)
        {
            float y = Input.GetJoyAxis(id.Index, JoyAxis.LeftY);
            u = Input.IsJoyButtonPressed(id.Index, JoyButton.DpadUp) || y < -0.6f;
            d = Input.IsJoyButtonPressed(id.Index, JoyButton.DpadDown) || y > 0.6f;
            ok = Input.IsJoyButtonPressed(id.Index, JoyButton.A);
            back = Input.IsJoyButtonPressed(id.Index, JoyButton.B);
            alt = Input.IsJoyButtonPressed(id.Index, JoyButton.X);
            detail = Input.IsJoyButtonPressed(id.Index, JoyButton.Y);
        }
        else
        {
            bool k = !KeyboardSuppressed;
            alt = k && Input.IsPhysicalKeyPressed(Key.L);
            detail = k && Input.IsPhysicalKeyPressed(Key.Tab);
            u = k && (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up));
            d = k && (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down));
            ok = k && Input.IsPhysicalKeyPressed(Key.Enter);
            back = k && Input.IsPhysicalKeyPressed(Key.Backspace);
        }
        var p = _navPrev[slot];
        _navPrev[slot] = (u, d, ok, back, alt, detail);
        return ((d && !p.D ? 1 : 0) - (u && !p.U ? 1 : 0), ok && !p.Ok, back && !p.Back, alt && !p.Alt, detail && !p.Detail);
    }

    /// <summary>Treat the menu keys as held now, so the press that opened a menu doesn't also act inside it.</summary>
    public void SwallowMenuPresses()
    {
        for (int s = 0; s < SimConstants.MaxPlayers; s++) MenuEdges(s);
    }

    private DeviceState Read(DeviceId id)
    {
        if (id.Kind == DeviceKind.Pad)
        {
            int pad = id.Index;
            return new DeviceState
            {
                LeftX = Input.GetJoyAxis(pad, JoyAxis.LeftX),
                LeftY = -Input.GetJoyAxis(pad, JoyAxis.LeftY),   // Godot +Y is down; sim +Y is up
                RightX = Input.GetJoyAxis(pad, JoyAxis.RightX),
                RightY = -Input.GetJoyAxis(pad, JoyAxis.RightY),
                LeftTrigger = Input.GetJoyAxis(pad, JoyAxis.TriggerLeft),
                RightTrigger = Input.GetJoyAxis(pad, JoyAxis.TriggerRight),
                LeftBumper = Input.IsJoyButtonPressed(pad, JoyButton.LeftShoulder),
                RightBumper = Input.IsJoyButtonPressed(pad, JoyButton.RightShoulder),
            };
        }

        if (KeyboardSuppressed) return default;
        var s = new DeviceState
        {
            Up = Input.IsPhysicalKeyPressed(Key.W),
            Down = Input.IsPhysicalKeyPressed(Key.S),
            Left = Input.IsPhysicalKeyPressed(Key.A),
            Right = Input.IsPhysicalKeyPressed(Key.D),
            Dash = Input.IsPhysicalKeyPressed(Key.Space),
            Interact = Input.IsPhysicalKeyPressed(Key.E),
            MouseFire = Input.IsMouseButtonPressed(MouseButton.Left),
        };
        int slot = Router.SlotOf(id);
        if (slot >= 0 && CursorDirectionForSlot?.Invoke(slot) is (float dx, float dy))
        {
            s.CursorDirX = dx;
            s.CursorDirY = dy;
            s.CursorValid = true;
        }
        return s;
    }
}
