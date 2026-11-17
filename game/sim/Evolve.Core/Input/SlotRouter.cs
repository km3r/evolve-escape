using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;

namespace Evolve.Core.Input;

public enum DeviceKind { None, Pad, KeyboardMouse }

/// <summary>A physical device: a pad by its engine index, or the single keyboard+mouse.</summary>
public readonly record struct DeviceId(DeviceKind Kind, int Index)
{
    public static readonly DeviceId KeyboardMouse = new(DeviceKind.KeyboardMouse, 0);
    public static DeviceId Pad(int index) => new(DeviceKind.Pad, index);
    public override string ToString() => Kind == DeviceKind.Pad ? $"pad #{Index}" : "keyboard+mouse";
}

public enum RouterPhase { Joining, Running }

/// <summary>
/// Which device owns which player slot (M0 Issue 5, Q-053, Q-055, Q-056).
/// Joining: devices join (A / Enter) or leave (Back / Backspace) before the run; at most 4.
/// Running: the player count is locked. An assigned pad unplugging pauses the game until that same pad reconnects.
/// </summary>
public sealed class SlotRouter
{
    private readonly DeviceId?[] _slots = new DeviceId?[SimConstants.MaxPlayers];
    private readonly bool[] _connected = new bool[SimConstants.MaxPlayers];
    private readonly List<string> _log = [];

    public RouterPhase Phase { get; private set; } = RouterPhase.Joining;

    public int JoinedCount
    {
        get
        {
            int n = 0;
            foreach (DeviceId? d in _slots) if (d != null) n++;
            return n;
        }
    }

    /// <summary>True while running and any assigned device is disconnected.</summary>
    public bool Paused
    {
        get
        {
            if (Phase != RouterPhase.Running) return false;
            for (int i = 0; i < _slots.Length; i++) if (_slots[i] != null && !_connected[i]) return true;
            return false;
        }
    }

    /// <summary>Human-readable history of joins, leaves and hotplug (shown in the overlay; doubles as test evidence).</summary>
    public IReadOnlyList<string> Log => _log;

    public DeviceId? DeviceInSlot(int slot) => _slots[slot];
    public bool IsConnected(int slot) => _connected[slot];

    public int SlotOf(DeviceId device)
    {
        for (int i = 0; i < _slots.Length; i++) if (_slots[i] == device) return i;
        return -1;
    }

    public bool TryJoin(DeviceId device)
    {
        if (Phase != RouterPhase.Joining || SlotOf(device) >= 0) return false;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] != null) continue;
            _slots[i] = device;
            _connected[i] = true;
            Note($"{device} joined as P{i + 1}");
            return true;
        }
        Note($"{device} can't join: all 4 slots are taken");
        return false;
    }

    public bool Leave(DeviceId device)
    {
        int slot = SlotOf(device);
        if (Phase != RouterPhase.Joining || slot < 0) return false;
        _slots[slot] = null;
        _connected[slot] = false;
        Note($"P{slot + 1} ({device}) left");
        if (CompactOnLeave) Compact();
        return true;
    }

    /// <summary>
    /// Character select (ui-ux §6.9): when a player leaves while joining, later players move down one slot at once, so
    /// the colour seen in select is the colour played. Off by default (the slot just frees until <see cref="Start"/>).
    /// </summary>
    public bool CompactOnLeave { get; set; }

    private void Compact()
    {
        var joined = new List<DeviceId>();
        foreach (DeviceId? d in _slots) if (d != null) joined.Add(d.Value);
        Array.Clear(_slots);
        Array.Clear(_connected);
        for (int i = 0; i < joined.Count; i++)
        {
            _slots[i] = joined[i];
            _connected[i] = true;
        }
    }

    /// <summary>The run is over (results → select or the main menu, ui-ux §15): back to joining with every slot free;
    /// the caller re-joins the same team in slot order for "Same team again".</summary>
    public void EndRun()
    {
        Phase = RouterPhase.Joining;
        Array.Clear(_slots);
        Array.Clear(_connected);
        Note("run over; back to joining");
    }

    /// <summary>Lock the player count and start the run. Needs at least one player.</summary>
    public bool Start()
    {
        if (Phase != RouterPhase.Joining || JoinedCount == 0) return false;
        // Compact so active slots are 0..n-1 (the world activates the first PlayerCount slots).
        var joined = new List<DeviceId>();
        foreach (DeviceId? d in _slots) if (d != null) joined.Add(d.Value);
        Array.Clear(_slots);
        Array.Clear(_connected);
        for (int i = 0; i < joined.Count; i++)
        {
            _slots[i] = joined[i];
            _connected[i] = true;
        }
        Phase = RouterPhase.Running;
        Note($"run started with {joined.Count} player(s); player count locked");
        return true;
    }

    public void DeviceDisconnected(DeviceId device)
    {
        int slot = SlotOf(device);
        if (slot < 0) return;
        if (Phase == RouterPhase.Joining)
        {
            _slots[slot] = null;
            _connected[slot] = false;
            Note($"{device} unplugged; P{slot + 1} freed");
            if (CompactOnLeave) Compact();
            return;
        }
        _connected[slot] = false;
        Note($"{device} unplugged: P{slot + 1} disconnected, game paused");
    }

    /// <summary>
    /// A disconnected slot taken over by a free device mid-run (ui-ux §6.11 / §19.5: "press A on any free controller to take
    /// over"). False if the slot isn't a dropped run slot or the device already has a slot.
    /// </summary>
    public bool TakeOver(int slot, DeviceId device)
    {
        if (Phase != RouterPhase.Running || slot < 0 || slot >= _slots.Length || _slots[slot] == null || _connected[slot] || SlotOf(device) >= 0) return false;
        Note($"{device} took over P{slot + 1} (was {_slots[slot]})");
        _slots[slot] = device;
        _connected[slot] = true;
        return true;
    }

    /// <summary>
    /// "Continue without Pn" (M5 Issue 8): free a run slot for good. Its device (if any) becomes a free device; the slot
    /// no longer holds the disconnect pause. No rejoin.
    /// </summary>
    public void Release(int slot)
    {
        if (Phase != RouterPhase.Running || slot < 0 || slot >= _slots.Length || _slots[slot] == null) return;
        Note($"P{slot + 1} left the run ({_slots[slot]} is free)");
        _slots[slot] = null;
        _connected[slot] = false;
    }

    /// <summary>Run slots whose device is disconnected, lowest first.</summary>
    public IEnumerable<int> DroppedSlots()
    {
        for (int i = 0; i < _slots.Length; i++)
            if (_slots[i] != null && !_connected[i]) yield return i;
    }

    public void DeviceConnected(DeviceId device)
    {
        int slot = SlotOf(device);
        if (slot < 0 || _connected[slot]) return;
        _connected[slot] = true;
        Note($"{device} reconnected: P{slot + 1} back{(Paused ? "" : ", resuming")}");
    }

    /// <summary>Right-stick deadzone for pads (from <c>registries/combat.json</c>; a per-player setting later).</summary>
    public float AimDeadzone { get; set; } = InputMapping.AimDeadzone;

    /// <summary>Commands for all 4 slots. Unassigned or disconnected slots send nothing.</summary>
    public void Gather(Func<DeviceId, DeviceState> readDevice, Span<PlayerCommand> commands)
    {
        for (int i = 0; i < SimConstants.MaxPlayers; i++)
        {
            DeviceId? d = _slots[i];
            if (d == null || !_connected[i])
            {
                commands[i] = PlayerCommand.None;
                continue;
            }
            DeviceState s = readDevice(d.Value);
            commands[i] = d.Value.Kind == DeviceKind.Pad ? InputMapping.FromPad(s, AimDeadzone) : InputMapping.FromKeyboardMouse(s);
        }
    }

    private void Note(string message)
    {
        _log.Add(message);
        if (_log.Count > 12) _log.RemoveAt(0);
    }
}
