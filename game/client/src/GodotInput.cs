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

    /// <summary>The character select screen joins and leaves devices itself (ui-ux §6); Poll then only tracks hotplug.</summary>
    public bool ManualJoin { get; set; }

    /// <summary>Every device that could join: connected pads, then the keyboard.</summary>
    public IEnumerable<DeviceId> Devices
    {
        get
        {
            foreach (int pad in _knownPads) yield return DeviceId.Pad(pad);
            yield return DeviceId.KeyboardMouse;
        }
    }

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
        if (ManualJoin) return false;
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

    private readonly HashSet<DeviceId> _fireBlocked = [], _dashBlocked = [];

    /// <summary>
    /// A pause is up: fire and dash held now are ignored until that device releases them (pause-menu §4, G08). Applied in
    /// <see cref="Read"/>, so the replay records the filtered input.
    /// </summary>
    public void BlockHeldActions()
    {
        foreach (DeviceId d in Devices) { _fireBlocked.Add(d); _dashBlocked.Add(d); }
    }

    private DeviceState Filter(DeviceId id, DeviceState s)
    {
        if (_fireBlocked.Contains(id))
        {
            if (s.RightTrigger > HeldTrigger || s.MouseFire) { s.RightTrigger = 0f; s.MouseFire = false; }
            else _fireBlocked.Remove(id);
        }
        if (_dashBlocked.Contains(id))
        {
            if (s.LeftTrigger > HeldTrigger || s.Dash) { s.LeftTrigger = 0f; s.Dash = false; }
            else _dashBlocked.Remove(id);
        }
        return s;
    }

    /// <summary>A trigger below this counts as released for the pause filter.</summary>
    private const float HeldTrigger = 0.1f;

    // Menu input for the break and select screens lives in Ui/MenuInput.cs (MenuButtons + MenuEdges).

    private DeviceState Read(DeviceId id) => Filter(id, ReadRaw(id));

    private DeviceState ReadRaw(DeviceId id)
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
