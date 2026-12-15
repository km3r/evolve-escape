using System;
using System.Collections.Generic;

namespace Evolve.Client;

/// <summary>
/// The comfort settings every screen and effect reads (ui-ux §20.7.2–§20.7.3, M4 Issue 9): flash reduction and reduced
/// motion, plus the one place blinks, UI pulses and flashes go through, so their rates and peaks follow the rules:
/// never a full-screen flash; nothing larger than 10% of the screen alternates faster than 3 Hz (any setting); with
/// flash reduction nothing anywhere alternates faster than 3 Hz and no area larger than 10% gets more than 20% brighter.
/// Every flash is logged (<see cref="Log"/>) so the self-test can assert those rules (QA G14). Presentation only.
/// </summary>
public static class A11y
{
    /// <summary>Flash reduction (<c>fx.flashReduction</c>).</summary>
    public static bool FlashReduction { get; set; }

    /// <summary>Reduced motion (<c>fx.reducedMotion</c>): decorative and UI motion stops; gameplay motion stays.</summary>
    public static bool ReducedMotion { get; set; }

    /// <summary>Warning blinks (heat gauge, mine arming): ui-theme.json <c>motion.blink.max</c> (2.5 on/off cycles a second; the theme lint keeps it under the 3 Hz guideline).</summary>
    public static readonly double BlinkHz = Ui.Theme.Data.Motion.TryGetValue("blink.max", out Evolve.Ui.MotionToken? m) && m.Hz > 0 ? m.Hz : 2.5;

    /// <summary>The blink phase at time <paramref name="t"/> (on for the first half of each cycle).</summary>
    public static bool Blink(double t) => ((long)Math.Floor(t * BlinkHz * 2.0) & 1) == 0;

    /// <summary>
    /// A UI opacity pulse at 1 Hz between 1 and 1 − <paramref name="swing"/> (low HP, nudge, title, last call): the swing is
    /// capped at 40%, at 20% with flash reduction, and reduced motion holds it at 1 (the warning shows another way).
    /// </summary>
    public static float Pulse(double t, float swing)
    {
        Flash("ui-pulse", 0.02f, swing, 1f);
        if (ReducedMotion) return 1f;
        float s = MathF.Min(swing, FlashReduction ? 0.2f : 0.4f);
        return 1f - s * (0.5f - 0.5f * MathF.Cos((float)t * MathF.Tau));
    }

    /// <summary>A flash's statistics for the self-test: the largest screen share, brightness peak (0–1) and rate seen per kind.</summary>
    public readonly record struct FlashStat(float Area, float Peak, float Hz);

    /// <summary>When set (self-test), every flash is recorded here by kind (largest values seen).</summary>
    public static Dictionary<string, FlashStat>? Log { get; set; }

    /// <summary>
    /// Every flash goes through here (QA G14): <paramref name="area"/> is its share of the screen (0–1),
    /// <paramref name="peak"/> how much brighter it makes that area (0–1), <paramref name="hz"/> how often it alternates
    /// (0 = once). Returns the peak to draw: with flash reduction an area over 10% is capped at 20% brighter.
    /// </summary>
    public static float Flash(string kind, float area, float peak, float hz)
    {
        float p = FlashReduction && area > 0.10f ? MathF.Min(peak, 0.2f) : peak;
        if (Log is { } log)
        {
            FlashStat s = log.TryGetValue(kind, out FlashStat old) ? old : default;
            log[kind] = new FlashStat(MathF.Max(s.Area, area), MathF.Max(s.Peak, p), MathF.Max(s.Hz, hz));
        }
        return p;
    }

    /// <summary>
    /// The rule check over a log (self-test): returns the kinds that break it. Always: nothing ≥ 90% of the screen
    /// flashes, and nothing over 10% alternates faster than 3 Hz. With flash reduction: nothing alternates faster than
    /// 3 Hz, and nothing over 10% gets more than 20% brighter.
    /// </summary>
    public static List<string> Violations(Dictionary<string, FlashStat> log, bool flashReduction)
    {
        var bad = new List<string>();
        foreach ((string kind, FlashStat s) in log)
        {
            if (s.Area >= 0.9f && s.Peak > 0f) bad.Add($"{kind}: full-screen flash");
            if (s.Area > 0.10f && s.Hz > 3f) bad.Add($"{kind}: {s.Hz:0.#} Hz over {s.Area:P0} of the screen");
            if (flashReduction && s.Hz > 3f) bad.Add($"{kind}: {s.Hz:0.#} Hz with flash reduction");
            if (flashReduction && s.Area > 0.10f && s.Peak > 0.2f) bad.Add($"{kind}: {s.Peak:P0} brighter over {s.Area:P0} with flash reduction");
        }
        return bad;
    }
}
