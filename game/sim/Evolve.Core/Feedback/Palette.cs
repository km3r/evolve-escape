using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evolve.Core.Simulation;

namespace Evolve.Core.Feedback;

/// <summary>
/// <c>presentation/palette.json</c> (ui-ux §20.7.5, Q-116, M4 Issue 9): the player colours (slot order P1–P4) and the
/// hostile colour, plus the lint thresholds. Presentation only: the sim never reads it.
/// </summary>
public sealed record PaletteDef
{
    public string[] Players { get; init; } = ["#3F7FFF", "#FFB020", "#6CF5B8", "#B98AFF"];
    public string Hostile { get; init; } = "#FF2D55";
    public PaletteLintDef Lint { get; init; } = new();
    /// <summary>The build-icon colours' lint (ui-ux §21, F14): elements among elements, strains among strains.</summary>
    public BuildLintDef BuildLint { get; init; } = new();
    public string? Notes { get; init; }

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>Read the file, or the defaults when it doesn't exist.</summary>
    public static PaletteDef Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<PaletteDef>(File.ReadAllText(path), Json) ?? new() : new();
}

/// <summary>The palette lint's thresholds (ui-ux §20.7.5 fix 3).</summary>
public sealed record PaletteLintDef
{
    /// <summary>Every pair of player colours, and each player colour against hostile, differ by at least this (CIEDE2000) in every view.</summary>
    public float MinDeltaE { get; init; } = 15f;
    /// <summary>The player colours' relative luminances (Rec. 709 Y), sorted, step by at least this.</summary>
    public float MinLuminanceStep { get; init; } = 0.10f;
    /// <summary>Every player colour is at least this bright (thin lines on dark floors).</summary>
    public float MinLuminance { get; init; } = 0.18f;
}

/// <summary>
/// The build-icon lint (ui-ux §21, F14). Colour is the second cue there (the pictogram is the first), so the bar is lower
/// than for players: within one group (elements, strains), every pair differs by <see cref="MinDeltaE"/> in normal vision
/// and <see cref="MinDeltaECvd"/> under each deficiency, each colour has at least <see cref="MinContrast"/> (WCAG ratio)
/// against <see cref="Ink"/> (the dark pictogram on a strain chip; the same check keeps a bare element glyph bright on a
/// dark card), and no two share a pictogram.
/// </summary>
public sealed record BuildLintDef
{
    public float MinDeltaE { get; init; } = 12f;
    public float MinDeltaECvd { get; init; } = 5f;
    public float MinContrast { get; init; } = 4.5f;
    /// <summary>The chip pictogram colour (ui-ux §21.2 art token).</summary>
    public string Ink { get; init; } = "#10141A";
}

/// <summary>
/// The colour-blind check of the palette (ui-ux §20.7.5, TP-m4-51): Machado, Oliveira and Fernandes 2009 simulation at
/// full severity (deuteranopia, protanopia, tritanopia) in linear sRGB, and greyscale as Rec. 709 relative luminance Y.
/// Fails when two player colours are closer than <see cref="PaletteLintDef.MinDeltaE"/> (CIEDE2000) in normal vision or
/// any simulation, when their Y values step by less than <see cref="PaletteLintDef.MinLuminanceStep"/> (the greyscale
/// check: a lightness ladder), or a player colour is darker than <see cref="PaletteLintDef.MinLuminance"/>; and when a
/// player colour is closer than the ΔE to hostile in any view. Engine-free, so the test and the validator share it.
/// </summary>
public static class PaletteLint
{
    public static readonly string[] Views = ["normal", "deuteranopia", "protanopia", "tritanopia"];

    private static readonly Dictionary<string, double[,]> Machado = new()
    {
        ["deuteranopia"] = new[,] { { 0.367322, 0.860646, -0.227968 }, { 0.280085, 0.672501, 0.047413 }, { -0.011820, 0.042940, 0.968881 } },
        ["protanopia"] = new[,] { { 0.152286, 1.052583, -0.204868 }, { 0.114503, 0.786281, 0.099216 }, { -0.003882, -0.048116, 1.051998 } },
        ["tritanopia"] = new[,] { { 1.255528, -0.076749, -0.178779 }, { -0.078411, 0.930809, 0.147602 }, { 0.004733, 0.691367, 0.303900 } },
    };

    /// <summary>Every rule the palette breaks, in words (empty = it passes).</summary>
    public static List<string> Check(PaletteDef p)
    {
        var issues = new List<string>();
        PaletteLintDef l = p.Lint;
        var ys = new List<(double Y, string Hex, int Slot)>();
        for (int i = 0; i < p.Players.Length; i++)
        {
            if (!TryParse(p.Players[i], out _)) { issues.Add($"players[{i}] '{p.Players[i]}' is not a #RRGGBB colour"); continue; }
            double y = Luminance(p.Players[i]);
            ys.Add((y, p.Players[i], i));
            if (y < l.MinLuminance) issues.Add($"P{i + 1} {p.Players[i]}: Y {y:0.000} < {l.MinLuminance:0.00} (too dark for thin lines)");
        }
        if (!TryParse(p.Hostile, out _)) issues.Add($"hostile '{p.Hostile}' is not a #RRGGBB colour");
        if (issues.Count > 0) return issues;
        ys.Sort((a, b) => a.Y.CompareTo(b.Y));
        for (int i = 1; i < ys.Count; i++)
            if (ys[i].Y - ys[i - 1].Y < l.MinLuminanceStep)
                issues.Add($"greyscale: P{ys[i - 1].Slot + 1} {ys[i - 1].Hex} (Y {ys[i - 1].Y:0.000}) and P{ys[i].Slot + 1} {ys[i].Hex} (Y {ys[i].Y:0.000}) step < {l.MinLuminanceStep:0.00}");
        foreach (string view in Views)
        {
            for (int a = 0; a < p.Players.Length; a++)
            {
                for (int b = a + 1; b < p.Players.Length; b++)
                {
                    double d = DeltaE(p.Players[a], p.Players[b], view);
                    if (d < l.MinDeltaE) issues.Add($"{view}: P{a + 1} {p.Players[a]} vs P{b + 1} {p.Players[b]} ΔE2000 {d:0.0} < {l.MinDeltaE:0}");
                }
                double h = DeltaE(p.Players[a], p.Hostile, view);
                if (h < l.MinDeltaE) issues.Add($"{view}: P{a + 1} {p.Players[a]} vs hostile {p.Hostile} ΔE2000 {h:0.0} < {l.MinDeltaE:0}");
            }
        }
        return issues;
    }

    /// <summary>
    /// The build-icon lint for one group (<paramref name="group"/> = "elements", "strains"): colours from content
    /// (<c>elements.json</c>, <c>strains/*.json</c>), thresholds from <see cref="PaletteDef.BuildLint"/>.
    /// </summary>
    public static List<string> CheckGroup(string group, IReadOnlyList<(string Name, string Hex, string? Glyph)> members, BuildLintDef l)
    {
        var issues = new List<string>();
        var ok = new List<(string Name, string Hex)>();
        foreach ((string name, string hex, _) in members)
        {
            if (!TryParse(hex, out _)) { issues.Add($"{group}: {name} '{hex}' is not a #RRGGBB colour"); continue; }
            double ratio = (Luminance(hex) + 0.05) / (Luminance(l.Ink) + 0.05);
            if (ratio < l.MinContrast) issues.Add($"{group}: {name} {hex}: contrast {ratio:0.0}:1 with ink {l.Ink} < {l.MinContrast:0.0}:1 (too dark for its pictogram)");
            ok.Add((name, hex));
        }
        foreach (var dup in members.Where(m => !string.IsNullOrEmpty(m.Glyph)).GroupBy(m => m.Glyph).Where(g => g.Count() > 1))
            issues.Add($"{group}: {string.Join(" and ", dup.Select(m => m.Name))} share the pictogram '{dup.Key}'");
        foreach (string view in Views)
        {
            float min = view == "normal" ? l.MinDeltaE : l.MinDeltaECvd;
            for (int a = 0; a < ok.Count; a++)
                for (int b = a + 1; b < ok.Count; b++)
                {
                    double d = DeltaE(ok[a].Hex, ok[b].Hex, view);
                    if (d < min) issues.Add($"{group} {view}: {ok[a].Name} {ok[a].Hex} vs {ok[b].Name} {ok[b].Hex} ΔE2000 {d:0.0} < {min:0}");
                }
        }
        return issues;
    }

    /// <summary>CIEDE2000 between two colours as seen in <paramref name="view"/> (normal, a deficiency, or greyscale).</summary>
    public static double DeltaE(string hexA, string hexB, string view) => Ciede2000(Lab(Simulate(Linear(hexA), view)), Lab(Simulate(Linear(hexB), view)));

    /// <summary>Rec. 709 relative luminance Y of an sRGB colour.</summary>
    public static double Luminance(string hex)
    {
        double[] c = Linear(hex);
        return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
    }

    private static bool TryParse(string hex, out double[] rgb)
    {
        rgb = [0, 0, 0];
        string h = hex.TrimStart('#');
        if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return false;
        rgb = [((v >> 16) & 255) / 255.0, ((v >> 8) & 255) / 255.0, (v & 255) / 255.0];
        return true;
    }

    private static double[] Linear(string hex)
    {
        if (!TryParse(hex, out double[] c)) throw new FormatException($"'{hex}' is not a #RRGGBB colour");
        for (int i = 0; i < 3; i++) c[i] = c[i] <= 0.04045 ? c[i] / 12.92 : SimMath.Pow((c[i] + 0.055) / 1.055, 2.4);
        return c;
    }

    /// <summary>A linear-sRGB colour as a viewer with <paramref name="view"/> sees it (Machado 2009, severity 1; greyscale = Y).</summary>
    public static double[] Simulate(double[] rgb, string view)
    {
        if (view == "greyscale")
        {
            double y = 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2];
            return [y, y, y];
        }
        if (!Machado.TryGetValue(view, out double[,]? m)) return rgb;
        var o = new double[3];
        for (int i = 0; i < 3; i++) o[i] = Math.Clamp(m[i, 0] * rgb[0] + m[i, 1] * rgb[1] + m[i, 2] * rgb[2], 0, 1);
        return o;
    }

    private static (double L, double A, double B) Lab(double[] rgb)
    {
        double x = 0.4124564 * rgb[0] + 0.3575761 * rgb[1] + 0.1804375 * rgb[2];
        double y = 0.2126729 * rgb[0] + 0.7151522 * rgb[1] + 0.0721750 * rgb[2];
        double z = 0.0193339 * rgb[0] + 0.1191920 * rgb[1] + 0.9503041 * rgb[2];
        static double F(double t) => t > 216.0 / 24389.0 ? SimMath.Cbrt(t) : (24389.0 / 27.0 * t + 16) / 116;
        double fx = F(x / 0.95047), fy = F(y), fz = F(z / 1.08883);
        return (116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz));
    }

    private static double Rad(double deg) => deg * Math.PI / 180;

    /// <summary>CIEDE2000 (Sharma, Wu and Dalal 2005), kL = kC = kH = 1.</summary>
    public static double Ciede2000((double L, double A, double B) c1, (double L, double A, double B) c2)
    {
        double C1 = SimMath.Sqrt(c1.A * c1.A + c1.B * c1.B), C2 = SimMath.Sqrt(c2.A * c2.A + c2.B * c2.B), Cb = (C1 + C2) / 2;
        double G = 0.5 * (1 - SimMath.Sqrt(SimMath.Pow(Cb, 7) / (SimMath.Pow(Cb, 7) + SimMath.Pow(25.0, 7.0))));
        double a1 = (1 + G) * c1.A, a2 = (1 + G) * c2.A;
        double C1p = SimMath.Sqrt(a1 * a1 + c1.B * c1.B), C2p = SimMath.Sqrt(a2 * a2 + c2.B * c2.B);
        double h1 = C1p == 0 ? 0 : (SimMath.Atan2(c1.B, a1) * 180 / Math.PI + 360) % 360;
        double h2 = C2p == 0 ? 0 : (SimMath.Atan2(c2.B, a2) * 180 / Math.PI + 360) % 360;
        double dL = c2.L - c1.L, dC = C2p - C1p, dh = 0;
        if (C1p * C2p != 0)
        {
            dh = h2 - h1;
            if (dh > 180) dh -= 360;
            else if (dh < -180) dh += 360;
        }
        double dH = 2 * SimMath.Sqrt(C1p * C2p) * SimMath.Sin(Rad(dh / 2));
        double Lb = (c1.L + c2.L) / 2, Cbp = (C1p + C2p) / 2;
        double hb = C1p * C2p == 0 ? h1 + h2 : Math.Abs(h1 - h2) > 180 ? (h1 + h2 < 360 ? (h1 + h2 + 360) / 2 : (h1 + h2 - 360) / 2) : (h1 + h2) / 2;
        double T = 1 - 0.17 * SimMath.Cos(Rad(hb - 30)) + 0.24 * SimMath.Cos(Rad(2 * hb)) + 0.32 * SimMath.Cos(Rad(3 * hb + 6)) - 0.20 * SimMath.Cos(Rad(4 * hb - 63));
        double dTheta = 30 * SimMath.Exp(-SimMath.Pow((hb - 275) / 25, 2));
        double Rc = 2 * SimMath.Sqrt(SimMath.Pow(Cbp, 7) / (SimMath.Pow(Cbp, 7) + SimMath.Pow(25.0, 7.0)));
        double Sl = 1 + 0.015 * (Lb - 50) * (Lb - 50) / SimMath.Sqrt(20 + (Lb - 50) * (Lb - 50));
        double Sc = 1 + 0.045 * Cbp, Sh = 1 + 0.015 * Cbp * T;
        double Rt = -SimMath.Sin(Rad(2 * dTheta)) * Rc;
        return SimMath.Sqrt(SimMath.Pow(dL / Sl, 2) + SimMath.Pow(dC / Sc, 2) + SimMath.Pow(dH / Sh, 2) + Rt * (dC / Sc) * (dH / Sh));
    }
}
