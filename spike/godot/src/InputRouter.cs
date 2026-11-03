using System;
using System.Collections.Generic;
using Evolve.Sim;
using Godot;

namespace EvolveGodot;

/// <summary>
/// Maps physical devices to player slots and turns them into <see cref="PlayerInput"/>.
///
/// Rules (spike test T1):
///  - Join: press A on an unassigned controller, or Enter on the keyboard. Takes over a disconnected slot first, else the first free slot.
///  - Leave: press Back/View on a controller, or Backspace on the keyboard.
///  - Disconnect: the game pauses and shows which player dropped. Reconnecting the same controller resumes.
///    While paused: A on another controller takes over the slot; Start on a connected controller or Esc drops the missing player(s).
///  - Keyboard + mouse: WASD to move, the mouse cursor aims.
/// Every device event is printed, so console logs double as test evidence.
/// </summary>
public sealed class InputRouter
{
    public enum DeviceKind { None, Keyboard, Pad }

    public sealed class Slot
    {
        public DeviceKind Kind;
        public int Pad = -1;
        public bool Connected;
        public string Name = "";
        public bool Free => Kind == DeviceKind.None;
    }

    private const float MoveDeadzone = 0.15f;

    public readonly Slot[] Slots = { new(), new(), new(), new() };
    public readonly List<string> Log = new();
    public bool Paused { get; private set; }
    public bool RestartRequested { get; private set; }

    private readonly PlayerInput[] _inputs = new PlayerInput[World.MaxPlayers];
    private readonly HashSet<int> _knownPads = new();
    private readonly Dictionary<int, (bool a, bool back, bool start)> _prevButtons = new();
    private bool _prevEnter, _prevBackspace, _prevEsc;
    private double _clock;

    public InputRouter()
    {
        foreach (int pad in Input.GetConnectedJoypads())
        {
            _knownPads.Add(pad);
            Note($"controller present at start: #{pad} \"{Input.GetJoyName(pad)}\"");
        }
    }

    /// <summary>Check for hotplug and join/leave/pause buttons. Call once per frame before gathering inputs.</summary>
    public void Poll(World world, double delta)
    {
        _clock += delta;
        RestartRequested = false;

        // Hotplug by comparing the connected set against last frame (robust across Godot versions).
        var now = new HashSet<int>();
        foreach (int pad in Input.GetConnectedJoypads()) now.Add(pad);
        foreach (int pad in _knownPads)
            if (!now.Contains(pad)) OnDisconnected(pad);
        foreach (int pad in now)
            if (!_knownPads.Contains(pad)) OnConnected(pad);
        _knownPads.Clear();
        _knownPads.UnionWith(now);

        foreach (int pad in now)
        {
            bool a = Input.IsJoyButtonPressed(pad, JoyButton.A);
            bool back = Input.IsJoyButtonPressed(pad, JoyButton.Back);
            bool start = Input.IsJoyButtonPressed(pad, JoyButton.Start);
            _prevButtons.TryGetValue(pad, out var prev);
            if (a && !prev.a) OnJoinPressed(world, DeviceKind.Pad, pad);
            if (back && !prev.back) OnLeavePressed(world, DeviceKind.Pad, pad);
            if (start && !prev.start) OnStartPressed(world, DeviceKind.Pad, pad);
            _prevButtons[pad] = (a, back, start);
        }

        bool enter = Input.IsPhysicalKeyPressed(Key.Enter);
        bool backspace = Input.IsPhysicalKeyPressed(Key.Backspace);
        bool esc = Input.IsPhysicalKeyPressed(Key.Escape);
        if (enter && !_prevEnter)
        {
            if (FindSlot(DeviceKind.Keyboard, -1) >= 0) OnStartPressed(world, DeviceKind.Keyboard, -1);
            else OnJoinPressed(world, DeviceKind.Keyboard, -1);
        }
        if (backspace && !_prevBackspace) OnLeavePressed(world, DeviceKind.Keyboard, -1);
        if (esc && !_prevEsc && Paused) DropDisconnected(world);
        _prevEnter = enter;
        _prevBackspace = backspace;
        _prevEsc = esc;
    }

    /// <summary>Current inputs for every slot. The returned array is reused.</summary>
    public PlayerInput[] Gather(World world, Camera3D camera, Viewport viewport)
    {
        for (int i = 0; i < Slots.Length; i++)
        {
            Slot s = Slots[i];
            if (s.Kind == DeviceKind.Pad && s.Connected)
            {
                float lx = Input.GetJoyAxis(s.Pad, JoyAxis.LeftX), ly = -Input.GetJoyAxis(s.Pad, JoyAxis.LeftY);
                float rx = Input.GetJoyAxis(s.Pad, JoyAxis.RightX), ry = -Input.GetJoyAxis(s.Pad, JoyAxis.RightY);
                ApplyRadialDeadzone(ref lx, ref ly, MoveDeadzone);
                _inputs[i] = new PlayerInput(lx, ly, rx, ry); // the sim applies the aim deadzone itself
            }
            else if (s.Kind == DeviceKind.Keyboard)
            {
                float mx = 0f, my = 0f;
                if (Input.IsPhysicalKeyPressed(Key.A)) mx -= 1f;
                if (Input.IsPhysicalKeyPressed(Key.D)) mx += 1f;
                if (Input.IsPhysicalKeyPressed(Key.S)) my -= 1f;
                if (Input.IsPhysicalKeyPressed(Key.W)) my += 1f;

                // Aim at the point under the mouse cursor on the ground plane.
                float ax = 0f, ay = 0f;
                Vector2 mouse = viewport.GetMousePosition();
                Vector3 origin = camera.ProjectRayOrigin(mouse), dir = camera.ProjectRayNormal(mouse);
                if (Math.Abs(dir.Y) > 1e-4f)
                {
                    float t = -origin.Y / dir.Y;
                    float gx = origin.X + dir.X * t, gy = -(origin.Z + dir.Z * t);
                    float dx = gx - world.PlayerX[i], dy = gy - world.PlayerY[i];
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d > 0.75f)
                    {
                        ax = dx / d;
                        ay = dy / d;
                    }
                }
                _inputs[i] = new PlayerInput(mx, my, ax, ay);
            }
            else
            {
                _inputs[i] = default;
            }
        }
        return _inputs;
    }

    private void OnConnected(int pad)
    {
        int slot = FindSlot(DeviceKind.Pad, pad);
        Note($"controller connected: #{pad} \"{Input.GetJoyName(pad)}\"" + (slot >= 0 ? $" -> P{slot + 1} back" : ""));
        if (slot >= 0) Slots[slot].Connected = true;
        UpdatePaused();
    }

    private void OnDisconnected(int pad)
    {
        int slot = FindSlot(DeviceKind.Pad, pad);
        Note($"controller disconnected: #{pad}" + (slot >= 0 ? $" (was P{slot + 1}) -> paused" : ""));
        if (slot >= 0) Slots[slot].Connected = false;
        _prevButtons.Remove(pad);
        UpdatePaused();
    }

    private void OnJoinPressed(World world, DeviceKind kind, int pad)
    {
        if (FindSlot(kind, pad) >= 0) return; // already playing

        // Take over a disconnected slot first, so a replacement controller keeps that player's build.
        int target = -1;
        for (int i = 0; i < Slots.Length && target < 0; i++)
            if (!Slots[i].Free && !Slots[i].Connected) target = i;
        bool takeover = target >= 0;
        for (int i = 0; i < Slots.Length && target < 0; i++)
            if (Slots[i].Free) target = i;
        if (target < 0)
        {
            Note("join ignored: all 4 slots taken");
            return;
        }

        Slot s = Slots[target];
        s.Kind = kind;
        s.Pad = pad;
        s.Connected = true;
        s.Name = kind == DeviceKind.Keyboard ? "Keyboard + mouse" : $"#{pad} {Input.GetJoyName(pad)}";
        if (!takeover) world.JoinPlayer(target);
        Note($"{s.Name} {(takeover ? "took over" : "joined as")} P{target + 1}");
        UpdatePaused();
    }

    private void OnLeavePressed(World world, DeviceKind kind, int pad)
    {
        int slot = FindSlot(kind, pad);
        if (slot < 0) return;
        Note($"P{slot + 1} ({Slots[slot].Name}) left");
        world.LeavePlayer(slot);
        Slots[slot] = new Slot();
        UpdatePaused();
    }

    private void OnStartPressed(World world, DeviceKind kind, int pad)
    {
        if (FindSlot(kind, pad) < 0) return;
        if (Paused) DropDisconnected(world);
        else if (world.RunOver) RestartRequested = true;
    }

    private void DropDisconnected(World world)
    {
        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i].Free || Slots[i].Connected) continue;
            Note($"P{i + 1} dropped (controller not reconnected)");
            world.LeavePlayer(i);
            Slots[i] = new Slot();
        }
        UpdatePaused();
    }

    private void UpdatePaused()
    {
        bool any = false;
        foreach (Slot s in Slots) any |= !s.Free && !s.Connected;
        if (any != Paused) Note(any ? "PAUSED: a player's controller is missing" : "resumed");
        Paused = any;
    }

    private int FindSlot(DeviceKind kind, int pad)
    {
        for (int i = 0; i < Slots.Length; i++)
            if (Slots[i].Kind == kind && (kind == DeviceKind.Keyboard || Slots[i].Pad == pad)) return i;
        return -1;
    }

    private void Note(string message)
    {
        string line = $"[{_clock,7:0.00}s] {message}";
        GD.Print("[input] " + line);
        Log.Add(line);
        if (Log.Count > 8) Log.RemoveAt(0);
    }

    private static void ApplyRadialDeadzone(ref float x, ref float y, float deadzone)
    {
        float m = MathF.Sqrt(x * x + y * y);
        if (m < deadzone)
        {
            x = 0f;
            y = 0f;
            return;
        }
        float scaled = Math.Min(1f, (m - deadzone) / (1f - deadzone));
        x = x / m * scaled;
        y = y / m * scaled;
    }
}
