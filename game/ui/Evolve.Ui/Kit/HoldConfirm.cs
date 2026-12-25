using System;

namespace Evolve.Ui.Kit;

/// <summary>
/// The HoldConfirm timer (design-system §7, §8; ui-ux §18.6): hold A for <c>motion.hold.confirm</c> seconds, or press
/// twice (the second press 0.3–1.5 s after the first; quicker is a mash and ignored). <see cref="PressTwiceOnly"/> is the
/// global <c>input.holdMode</c> = press twice (assumption: a future settings row): holding then does nothing. Moving
/// focus cancels (<see cref="Cancel"/>). Pure: the caller feeds it time and the button state.
/// </summary>
public sealed class HoldConfirm(double holdSeconds, double tapMin = 0.3, double tapMax = 1.5)
{
    private double _tapAt = double.NegativeInfinity;

    public double HoldSeconds { get; } = holdSeconds;
    public bool PressTwiceOnly { get; set; }

    /// <summary>The hold so far, 0–1.</summary>
    public float Held { get; private set; }

    /// <summary>A first press waits for its second (the ring shows half).</summary>
    public bool Armed { get; private set; }

    /// <summary>What the ring shows: the hold, or half after a first tap.</summary>
    public float Fill => MathF.Max(Held, Armed ? 0.5f : 0f);

    /// <summary>
    /// One frame at <paramref name="now"/>: <paramref name="pressed"/> is the A edge this frame, <paramref name="heldFor"/>
    /// how long A has been down (0 when up). True once, when the action completes (then the state resets).
    /// </summary>
    public bool Update(double now, bool pressed, double heldFor)
    {
        if (Armed && now - _tapAt > tapMax) Armed = false;
        if (pressed)
        {
            double since = now - _tapAt;
            if (Armed && since >= tapMin && since <= tapMax) { Cancel(); return true; }
            if (!Armed || since > tapMax) { _tapAt = now; Armed = true; }
        }
        Held = PressTwiceOnly ? 0f : (float)Math.Clamp(heldFor / HoldSeconds, 0, 1);
        if (Held >= 1f) { Cancel(); return true; }
        return false;
    }

    public void Cancel()
    {
        Held = 0f;
        Armed = false;
        _tapAt = double.NegativeInfinity;
    }
}
