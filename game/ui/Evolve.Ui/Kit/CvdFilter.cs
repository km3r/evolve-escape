using System;

namespace Evolve.Ui.Kit;

/// <summary>
/// Colour-vision views of a screenshot (design-system §11 colour pass): the same Machado, Oliveira and Fernandes 2009
/// matrices (severity 1, linear sRGB) as <c>PaletteLint</c>, and greyscale as Rec. 709 luminance. Works on RGBA8 bytes
/// in place, so the ui-matrix post-processes its 1080p shots instead of rendering them again.
/// </summary>
public static class CvdFilter
{
    public static readonly string[] Views = ["normal", "deuteranopia", "protanopia", "tritanopia", "greyscale"];

    /// <summary>The short names the gallery shows and the flags take.</summary>
    public static readonly string[] Short = ["normal", "deutan", "protan", "tritan", "grey"];

    private static readonly float[][] Matrices =
    [
        [1, 0, 0, 0, 1, 0, 0, 0, 1],
        [0.367322f, 0.860646f, -0.227968f, 0.280085f, 0.672501f, 0.047413f, -0.011820f, 0.042940f, 0.968881f],
        [0.152286f, 1.052583f, -0.204868f, 0.114503f, 0.786281f, 0.099216f, -0.003882f, -0.048116f, 1.051998f],
        [1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f, 0.004733f, 0.691367f, 0.303900f],
        [0.2126f, 0.7152f, 0.0722f, 0.2126f, 0.7152f, 0.0722f, 0.2126f, 0.7152f, 0.0722f],
    ];

    private static readonly float[] ToLinear = BuildToLinear();
    private static readonly byte[] ToSrgb = BuildToSrgb();

    private static float[] BuildToLinear()
    {
        var t = new float[256];
        for (int i = 0; i < 256; i++)
        {
            double c = i / 255.0;
            t[i] = (float)(c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4));
        }
        return t;
    }

    private static byte[] BuildToSrgb()
    {
        var t = new byte[4096];
        for (int i = 0; i < 4096; i++)
        {
            double l = i / 4095.0;
            double c = l <= 0.0031308 ? l * 12.92 : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055;
            t[i] = (byte)Math.Clamp((int)Math.Round(c * 255), 0, 255);
        }
        return t;
    }

    /// <summary>The index of a view by its full or short name (-1 if unknown).</summary>
    public static int IndexOf(string name)
    {
        int i = Array.IndexOf(Views, name);
        return i >= 0 ? i : Array.IndexOf(Short, name);
    }

    /// <summary>Apply view <paramref name="view"/> (an index into <see cref="Views"/>) to RGBA8 pixels in place.</summary>
    public static void Apply(byte[] rgba, int view)
    {
        if (view <= 0 || view >= Matrices.Length) return;
        float[] m = Matrices[view];
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            float r = ToLinear[rgba[i]], g = ToLinear[rgba[i + 1]], b = ToLinear[rgba[i + 2]];
            rgba[i] = Enc(m[0] * r + m[1] * g + m[2] * b);
            rgba[i + 1] = Enc(m[3] * r + m[4] * g + m[5] * b);
            rgba[i + 2] = Enc(m[6] * r + m[7] * g + m[8] * b);
        }
    }

    /// <summary>The 3×3 matrix of a view, row-major (for the gallery's live shader).</summary>
    public static float[] Matrix(int view) => Matrices[Math.Clamp(view, 0, Matrices.Length - 1)];

    private static byte Enc(float l) => ToSrgb[(int)(Math.Clamp(l, 0f, 1f) * 4095f + 0.5f)];
}
