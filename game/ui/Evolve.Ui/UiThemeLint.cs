using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Feedback;

namespace Evolve.Ui;

/// <summary>
/// The ui-theme lint (design-system §2.1 and §3.1, ADR-0006 §2, N1 Issue 20), run by <c>validate</c> and the tests:
/// <list type="bullet">
/// <item>every <c>lint.contrastPairs</c> entry meets its WCAG ratio in normal vision, under the three Machado 2009
///   deficiencies (full severity) and in greyscale; colours with alpha are composited (fg over bg over <c>surface.0</c>);</item>
/// <item>every <c>lint.deltaE.tokens</c> colour stays at least <c>min</c> CIEDE2000 from hostile, pickup gold and each
///   player colour in all four views (so caution chrome never reads as an enemy, a pickup or a player);</item>
/// <item>the text floor is at least 22 px and every type token sits on or above it at 100 / 115 / 130%;</item>
/// <item>the client's required tokens all exist (<see cref="UiTokens"/>).</item>
/// </list>
/// </summary>
public static class UiThemeLint
{
    public static readonly string[] Views = ["normal", "deuteranopia", "protanopia", "tritanopia", "greyscale"];
    /// <summary>The smallest text the game may draw, in design px at 800p (design-system §3.1, ui-ux §20.7.4).</summary>
    public const int FloorPx = 22;
    public static readonly double[] TextScales = [1.0, 1.15, 1.3];

    /// <summary>Every rule the theme breaks (empty = it passes). Includes the loader's own errors.</summary>
    public static List<string> Check(UiTheme t) => Check(t, out _);

    /// <summary>As <see cref="Check(UiTheme)"/>; ΔE failures the theme waives (<c>lint.deltaE.waivers</c>, with a reason) go to <paramref name="waived"/> instead.</summary>
    public static List<string> Check(UiTheme t, out List<string> waived)
    {
        waived = [];
        var issues = new List<string>(t.Errors);
        foreach (string req in UiTokens.Colors)
            if (!t.RawColors.ContainsKey(req)) issues.Add($"presentation/ui-theme.json [color]: the client needs the token '{req}'");
        foreach (string req in UiTokens.Types)
            if (!t.Type.ContainsKey(req)) issues.Add($"presentation/ui-theme.json [type]: the client needs the type token '{req}'");
        foreach (string req in UiTokens.Motions)
            if (!t.Motion.ContainsKey(req)) issues.Add($"presentation/ui-theme.json [motion]: the client needs the motion token '{req}'");

        // Type floor (22 px at every text size).
        if (t.FloorPx < FloorPx) issues.Add($"presentation/ui-theme.json [type.floor]: {t.FloorPct}% is {t.FloorPx} px, below the {FloorPx} px floor");
        foreach (double s in TextScales)
            foreach ((string name, int px) in t.TypePx(s))
                if (px < t.FloorPx) issues.Add($"presentation/ui-theme.json [type.{name}]: {px} px at {s * 100:0}% text is below the {t.FloorPx} px floor");

        // Flash rules (ui-ux §20.7.2): blinks under 3 Hz; pulses swing at most 40% (20% with flash reduction).
        if (t.Motion.TryGetValue("blink.max", out MotionToken? blink) && (blink.Hz <= 0 || blink.Hz > 3))
            issues.Add($"presentation/ui-theme.json [motion.blink.max]: {blink.Hz} Hz is outside 0–3 Hz");
        if (t.Motion.TryGetValue("pulse", out MotionToken? pulse) && (pulse.Swing > 0.4 || (pulse.FlashSwing ?? 0) > 0.2))
            issues.Add("presentation/ui-theme.json [motion.pulse]: swing must be <= 0.4 and flashSwing <= 0.2");

        Rgba baseSurface = t.Colors.TryGetValue("surface.0", out Rgba s0) ? s0 with { A = 1 } : new Rgba(0, 0, 0, 1);
        foreach ((string fg, string bg, double ratio) in t.Lint.ContrastPairs)
        {
            if (!t.Colors.TryGetValue(fg, out Rgba f) || !t.Colors.TryGetValue(bg, out Rgba b)) continue; // reported by the loader
            Rgba back = b.Over(baseSurface), front = f.Over(back);
            foreach (string view in Views)
            {
                double r = Contrast(front, back, view);
                if (r + 1e-9 < ratio) issues.Add($"contrast ({view}): {fg} {f.Hex6} on {bg} {back.Hex6} is {r:0.00}:1 < {ratio:0.0}:1");
            }
        }

        foreach (string token in t.Lint.DeltaETokens)
        {
            if (!t.Colors.TryGetValue(token, out Rgba c)) continue;
            string hex = c.Over(baseSurface).Hex6;
            foreach (string against in t.Lint.DeltaEAgainst)
                foreach ((string name, Rgba other) in t.Against(against))
                    foreach (string view in PaletteLint.Views)
                    {
                        double d = PaletteLint.DeltaE(hex, other.Hex6, view);
                        if (d >= t.Lint.DeltaEMin) continue;
                        string line = $"ΔE ({view}): {token} {hex} vs {name} {other.Hex6} is {d:0.0} < {t.Lint.DeltaEMin:0}";
                        if (t.Lint.Waivers.FirstOrDefault(w => w.Token == token && w.Against == name) is { } wv) waived.Add($"{line} (waived: {wv.Why})");
                        else issues.Add(line);
                    }
        }
        return issues;
    }

    /// <summary>WCAG contrast ratio of two opaque colours as seen in <paramref name="view"/>.</summary>
    public static double Contrast(Rgba a, Rgba b, string view)
    {
        double la = Lum(a, view), lb = Lum(b, view);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Lum(Rgba c, string view)
    {
        double[] lin = [Lin(c.R), Lin(c.G), Lin(c.B)];
        double[] v = PaletteLint.Simulate(lin, view);
        return 0.2126 * v[0] + 0.7152 * v[1] + 0.0722 * v[2];
    }

    private static double Lin(float x) => x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
}
