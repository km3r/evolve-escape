using System;
using Evolve.Core.Simulation;

namespace Evolve.Core.Input;

// Engine-free input logic (M0 Issue 5): device state → PlayerCommand, and which device owns which slot.
// The Godot client only reads hardware into DeviceState; everything here is unit-tested.

/// <summary>Button bits in <see cref="PlayerCommand.Buttons"/>. Layout (Q-055): LT dash · RT focus/fire · LB interact · RB reserved.</summary>
[Flags]
public enum CommandButtons : uint
{
    None = 0,
    Dash = 1 << 0,
    Fire = 1 << 1,
    Interact = 1 << 2,
    Reserved = 1 << 3,
}

/// <summary>One device's raw state for one frame. Sticks use +Y = up (adapters flip engine conventions).</summary>
public struct DeviceState
{
    // Gamepad
    public float LeftX, LeftY, RightX, RightY;
    public float LeftTrigger, RightTrigger;
    public bool LeftBumper, RightBumper, A, Back, Start;

    // Keyboard + mouse
    public bool Up, Down, Left, Right, Dash, Interact, Enter, Backspace, MouseFire;
    /// <summary>Unit direction from the player to the cursor on the ground, if known.</summary>
    public float CursorDirX, CursorDirY;
    public bool CursorValid;
}

public static class InputMapping
{
    /// <summary>Left-stick radial deadzone; movement is rescaled to start at 0 outside it.</summary>
    public const float MoveDeadzone = 0.15f;

    /// <summary>Right-stick deadzone: inside it, the aim counts as idle and aimed weapons use the auto fallback.</summary>
    public const float AimDeadzone = 0.25f;

    public const float TriggerThreshold = 0.5f;

    public static PlayerCommand FromPad(in DeviceState s, float aimDeadzone = AimDeadzone)
    {
        (float mx, float my) = RadialDeadzone(s.LeftX, s.LeftY, MoveDeadzone);
        float ax = s.RightX, ay = s.RightY;
        if (ax * ax + ay * ay < aimDeadzone * aimDeadzone) ax = ay = 0f;

        var b = CommandButtons.None;
        if (s.LeftTrigger >= TriggerThreshold) b |= CommandButtons.Dash;
        if (s.RightTrigger >= TriggerThreshold) b |= CommandButtons.Fire;
        if (s.LeftBumper) b |= CommandButtons.Interact;
        if (s.RightBumper) b |= CommandButtons.Reserved;
        return new PlayerCommand(mx, my, ax, ay, (uint)b);
    }

    /// <summary>Keyboard + mouse. Aimed weapons get the cursor direction only while fire is held (Q-056); otherwise aim is idle.</summary>
    public static PlayerCommand FromKeyboardMouse(in DeviceState s)
    {
        float mx = (s.Right ? 1f : 0f) - (s.Left ? 1f : 0f);
        float my = (s.Up ? 1f : 0f) - (s.Down ? 1f : 0f);
        float m2 = mx * mx + my * my;
        if (m2 > 1f)
        {
            float inv = 1f / SimMath.Sqrt(m2);
            mx *= inv;
            my *= inv;
        }

        float ax = 0f, ay = 0f;
        if (s.MouseFire && s.CursorValid)
        {
            ax = s.CursorDirX;
            ay = s.CursorDirY;
        }

        var b = CommandButtons.None;
        if (s.Dash) b |= CommandButtons.Dash;
        if (s.MouseFire) b |= CommandButtons.Fire;
        if (s.Interact) b |= CommandButtons.Interact;
        return new PlayerCommand(mx, my, ax, ay, (uint)b);
    }

    public static (float X, float Y) RadialDeadzone(float x, float y, float deadzone)
    {
        float m = SimMath.Sqrt(x * x + y * y);
        if (m < deadzone) return (0f, 0f);
        float scaled = MathF.Min(1f, (m - deadzone) / (1f - deadzone));
        return (x / m * scaled, y / m * scaled);
    }
}
