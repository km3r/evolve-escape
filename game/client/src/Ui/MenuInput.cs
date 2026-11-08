using System;
using Evolve.Core.Input;
using Godot;

namespace Evolve.Client.Ui;

public enum Btn { Up, Down, Left, Right, A, B, X, Y, LB, RB, View, Start }

/// <summary>Menu buttons held right now for one device (ui-ux §7 break model, §6.6 select).</summary>
public struct MenuButtons
{
    public uint Held;
    /// <summary>The device is ignored this frame (debug console open): the tracker re-primes so held keys don't fire on release of the block (R19).</summary>
    public bool Suppressed;
    public readonly bool this[Btn b] => (Held & (1u << (int)b)) != 0;
    public void Set(Btn b, bool on) { if (on) Held |= 1u << (int)b; }

    /// <summary>Read a device: pad (Xbox layout names) or keyboard (§7 keys).</summary>
    public static MenuButtons Read(DeviceId id, bool keyboardSuppressed)
    {
        var m = new MenuButtons();
        if (id.Kind == DeviceKind.Pad)
        {
            int p = id.Index;
            float x = Input.GetJoyAxis(p, JoyAxis.LeftX), y = Input.GetJoyAxis(p, JoyAxis.LeftY);
            m.Set(Btn.Up, Input.IsJoyButtonPressed(p, JoyButton.DpadUp) || y < -0.6f);
            m.Set(Btn.Down, Input.IsJoyButtonPressed(p, JoyButton.DpadDown) || y > 0.6f);
            m.Set(Btn.Left, Input.IsJoyButtonPressed(p, JoyButton.DpadLeft) || x < -0.6f);
            m.Set(Btn.Right, Input.IsJoyButtonPressed(p, JoyButton.DpadRight) || x > 0.6f);
            m.Set(Btn.A, Input.IsJoyButtonPressed(p, JoyButton.A));
            m.Set(Btn.B, Input.IsJoyButtonPressed(p, JoyButton.B));
            m.Set(Btn.X, Input.IsJoyButtonPressed(p, JoyButton.X));
            m.Set(Btn.Y, Input.IsJoyButtonPressed(p, JoyButton.Y));
            m.Set(Btn.LB, Input.IsJoyButtonPressed(p, JoyButton.LeftShoulder));
            m.Set(Btn.RB, Input.IsJoyButtonPressed(p, JoyButton.RightShoulder));
            m.Set(Btn.View, Input.IsJoyButtonPressed(p, JoyButton.Back));
            m.Set(Btn.Start, Input.IsJoyButtonPressed(p, JoyButton.Start));
            return m;
        }
        if (id.Kind != DeviceKind.KeyboardMouse) return m;
        if (keyboardSuppressed)
        {
            m.Suppressed = true;
            return m;
        }
        static bool K(Key k) => Input.IsPhysicalKeyPressed(k);
        m.Set(Btn.Up, K(Key.W) || K(Key.Up));
        m.Set(Btn.Down, K(Key.S) || K(Key.Down));
        m.Set(Btn.Left, K(Key.A) || K(Key.Left));
        m.Set(Btn.Right, K(Key.D) || K(Key.Right));
        m.Set(Btn.A, (K(Key.Enter) || K(Key.KpEnter)) && !K(Key.Alt)); // Alt+Enter toggles fullscreen (§18.5), never confirms
        m.Set(Btn.B, K(Key.Backspace));
        m.Set(Btn.X, K(Key.L));
        m.Set(Btn.Y, K(Key.Tab));
        m.Set(Btn.LB, K(Key.Q));
        m.Set(Btn.RB, K(Key.E));
        m.Set(Btn.View, K(Key.C));
        m.Set(Btn.Start, K(Key.Escape));
        return m;
    }
}

/// <summary>
/// Edges, holds and repeats for one player's menu buttons. Holds use real time (0.5 s confirm, 0.6 s leave); d-pad/LS
/// repeat after 0.35 s at about 8 per second (ui-ux §5.3). Buttons held when tracking starts, or while the device was
/// suppressed (debug console open, R19), are blocked until released, so they never fire on their own.
/// </summary>
public sealed class MenuEdges
{
    public const float HoldSeconds = 0.5f;
    private uint _live, _pressed, _released, _repeat, _block, _injected, _injectedHold;
    private bool _primed;
    private readonly float[] _held = new float[12];
    private readonly float[] _repeatAt = new float[12];

    public void Update(MenuButtons b, float dt)
    {
        if (b.Suppressed)
        {
            _block = uint.MaxValue;
            _live = _pressed = _released = _repeat = 0;
            Array.Clear(_held);
            return;
        }
        if (!_primed)
        {
            _block = b.Held;
            _primed = true;
        }
        _block &= b.Held; // a released button is no longer blocked
        uint live = b.Held & ~_block;
        _pressed = (live & ~_live) | _injected;
        _released = _live & ~live;
        _repeat = _pressed;
        _injected = 0;
        for (int i = 0; i < 12; i++)
        {
            uint bit = 1u << i;
            if ((live & bit) == 0)
            {
                _held[i] = 0f;
                continue;
            }
            bool fresh = (_live & bit) == 0;
            _held[i] = fresh ? 0f : _held[i] + dt;
            if (i > (int)Btn.Right) continue;
            if (fresh) _repeatAt[i] = 0.35f;
            else if (_held[i] >= _repeatAt[i])
            {
                _repeat |= bit;
                _repeatAt[i] += 0.125f;
            }
        }
        for (int i = 0; i < 12; i++)
            if ((_injectedHold & (1u << i)) != 0)
            {
                live |= 1u << i;
                _held[i] = HoldSeconds + 0.01f; // a scripted hold completes at once
            }
        _injectedHold = 0;
        _live = live;
    }

    public bool Pressed(Btn b) => (_pressed & (1u << (int)b)) != 0;
    public bool Held(Btn b) => (_live & (1u << (int)b)) != 0;
    public bool Released(Btn b) => (_released & (1u << (int)b)) != 0;
    /// <summary>Pressed, or auto-repeating while held (directions only).</summary>
    public bool Step(Btn b) => (_repeat & (1u << (int)b)) != 0;
    public float HeldFor(Btn b) => Held(b) ? _held[(int)b] : 0f;

    /// <summary>-1/0/+1 from the left/right (or up/down) steps this frame.</summary>
    public int StepX => (Step(Btn.Right) ? 1 : 0) - (Step(Btn.Left) ? 1 : 0);
    public int StepY => (Step(Btn.Down) ? 1 : 0) - (Step(Btn.Up) ? 1 : 0);

    /// <summary>A screen opened: buttons held now must be released before they count.</summary>
    public void Reset() => _primed = false;

    /// <summary>Queue a press for the next update (scripted UI runs for agents and the self-test).</summary>
    public void Inject(Btn b) => _injected |= 1u << (int)b;

    /// <summary>Queue a completed hold (hold-to-confirm) for the next update.</summary>
    public void InjectHold(Btn b) => _injectedHold |= 1u << (int)b;
}
