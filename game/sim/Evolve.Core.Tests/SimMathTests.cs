using System.Numerics;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// Q-180 (a): <see cref="SimMath"/> is a deterministic software implementation. These tests check (1) accuracy against
/// <see cref="Math"/> over large sampled ranges (the C runtime's own maths is the reference, itself within about 1 ulp,
/// so tolerances allow both errors), (2) IEEE special values, and (3) fixed bit patterns and hashes over thousands of
/// inputs: those are platform-independent by construction, so any drift on any OS fails here (N1 Issue 25 checks
/// the whole sim with <c>game/tools/determinism.ps1</c>).
/// </summary>
public class SimMathTests
{
    // ------------------------------------------------------------------ helpers
    private static long Ulps(double a, double b)
    {
        if (double.IsNaN(a) || double.IsNaN(b)) return double.IsNaN(a) && double.IsNaN(b) ? 0 : long.MaxValue;
        if (a == b) return 0;
        long ia = BitConverter.DoubleToInt64Bits(a), ib = BitConverter.DoubleToInt64Bits(b);
        if (ia < 0) ia = long.MinValue - ia;
        if (ib < 0) ib = long.MinValue - ib;
        return Math.Abs(ia - ib);
    }

    private static long Ulps(float a, float b)
    {
        if (float.IsNaN(a) || float.IsNaN(b)) return float.IsNaN(a) && float.IsNaN(b) ? 0 : long.MaxValue;
        if (a == b) return 0;
        long ia = BitConverter.SingleToInt32Bits(a), ib = BitConverter.SingleToInt32Bits(b);
        if (ia < 0) ia = int.MinValue - ia;
        if (ib < 0) ib = int.MinValue - ib;
        return Math.Abs(ia - ib);
    }

    /// <summary>Platform-independent sampler (xorshift64*), so the sampled inputs are the same everywhere.</summary>
    private sealed class Sampler(ulong seed)
    {
        private ulong _s = seed * 0x9E3779B97F4A7C15UL + 1;
        public double Unit() { _s ^= _s >> 12; _s ^= _s << 25; _s ^= _s >> 27; return ((_s * 0x2545F4914F6CDD1DUL) >> 11) * (1.0 / 9007199254740992.0); }
        public double Uniform(double lo, double hi) => lo + (hi - lo) * Unit();
        public double Sign() => Unit() < 0.5 ? -1.0 : 1.0;
        /// <summary>Magnitude log-uniform between about lo and hi (binade picked uniformly; exact operations only).</summary>
        public double LogUniform(double lo, double hi)
        {
            int lg = Math.ILogB(lo), hg = Math.ILogB(hi);
            return Math.ScaleB(1.0 + Unit(), lg + (int)(Unit() * (hg - lg)));
        }
    }

    // ------------------------------------------------------------------ accuracy, double
    public static TheoryData<string, int> DoubleCases() => new()
    {
        { "sin small", 2 }, { "sin medium", 2 }, { "sin large", 2 }, { "sin tiny", 2 },
        { "cos small", 2 }, { "cos medium", 2 }, { "cos large", 2 }, { "sincos", 2 },
        { "tan small", 3 }, { "tan medium", 3 },
        { "atan", 2 }, { "atan2", 2 }, { "atan2 unit", 2 },
        { "asin", 2 }, { "asin near 1", 2 }, { "acos", 2 }, { "acos near 1", 2 },
        { "exp", 2 }, { "exp small", 2 }, { "sinh", 3 }, { "cosh", 3 }, { "tanh", 3 },
        { "asinh", 2 }, { "acosh", 4 }, { "atanh", 3 },          // UCRT's acosh/atanh are themselves ~2 ulp off
        { "log", 2 }, { "log near 1", 2 }, { "log2", 2 }, { "log10", 2 },
        { "pow", 2 }, { "pow near overflow", 2 }, { "pow integer", 2 }, { "pow colour", 2 },
        { "cbrt", 4 }, { "hypot", 2 },                          // glibc's cbrt is itself 2-3 ulp off (ours 0.6 there)
    };

    [Theory]
    [MemberData(nameof(DoubleCases))]
    public void Double_IsWithinAFewUlpOfMath(string name, int maxUlps)
    {
        var r = new Sampler((ulong)name.Sum(c => (long)c * 31));
        int n = name.EndsWith("large", StringComparison.Ordinal) ? 2000 : 20000;
        long worst = 0;
        string at = "";
        for (int i = 0; i < n; i++)
        {
            (double mine, double reference, string input) = Sample(name, r);
            long u = Ulps(mine, reference);
            if (u > worst) { worst = u; at = $"{input}: SimMath {mine:R}, Math {reference:R}"; }
        }
        Assert.True(worst <= maxUlps, $"{name}: {worst} ulp (max {maxUlps}) at {at}");
    }

    private static (double, double, string) Sample(string name, Sampler r)
    {
        double x, y;
        switch (name)
        {
            case "sin small": x = r.Uniform(-10, 10); return (SimMath.Sin(x), Math.Sin(x), $"{x:R}");
            case "sin medium": x = r.Uniform(-1.6e6, 1.6e6); return (SimMath.Sin(x), Math.Sin(x), $"{x:R}");
            case "sin large": x = r.Sign() * r.LogUniform(1.7e6, 1e300); return (SimMath.Sin(x), Math.Sin(x), $"{x:R}");
            case "sin tiny": x = r.Sign() * r.LogUniform(1e-300, 0.78); return (SimMath.Sin(x), Math.Sin(x), $"{x:R}");
            case "cos small": x = r.Uniform(-10, 10); return (SimMath.Cos(x), Math.Cos(x), $"{x:R}");
            case "cos medium": x = r.Uniform(-1.6e6, 1.6e6); return (SimMath.Cos(x), Math.Cos(x), $"{x:R}");
            case "cos large": x = r.Sign() * r.LogUniform(1.7e6, 1e300); return (SimMath.Cos(x), Math.Cos(x), $"{x:R}");
            case "sincos":
            {
                x = r.Uniform(-100, 100);
                var (s, c) = SimMath.SinCos(x);
                Assert.Equal(SimMath.Sin(x), s);
                Assert.Equal(SimMath.Cos(x), c);
                return (s, Math.Sin(x), $"{x:R}");
            }
            case "tan small": x = r.Uniform(-10, 10); return (SimMath.Tan(x), Math.Tan(x), $"{x:R}");
            case "tan medium": x = r.Uniform(-1.6e6, 1.6e6); return (SimMath.Tan(x), Math.Tan(x), $"{x:R}");
            case "atan": x = r.Sign() * r.LogUniform(1e-12, 1e22); return (SimMath.Atan(x), Math.Atan(x), $"{x:R}");
            case "atan2":
                y = r.Sign() * r.LogUniform(1e-10, 1e10); x = r.Sign() * r.LogUniform(1e-10, 1e10);
                return (SimMath.Atan2(y, x), Math.Atan2(y, x), $"({y:R}, {x:R})");
            case "atan2 unit":
                y = r.Uniform(-1, 1); x = r.Uniform(-1, 1);
                return (SimMath.Atan2(y, x), Math.Atan2(y, x), $"({y:R}, {x:R})");
            case "asin": x = r.Uniform(-1, 1); return (SimMath.Asin(x), Math.Asin(x), $"{x:R}");
            case "asin near 1": x = r.Sign() * (1 - r.LogUniform(1e-16, 0.1)); return (SimMath.Asin(x), Math.Asin(x), $"{x:R}");
            case "acos": x = r.Uniform(-1, 1); return (SimMath.Acos(x), Math.Acos(x), $"{x:R}");
            case "acos near 1": x = r.Sign() * (1 - r.LogUniform(1e-16, 0.1)); return (SimMath.Acos(x), Math.Acos(x), $"{x:R}");
            case "exp": x = r.Uniform(-745, 709.7); return (SimMath.Exp(x), Math.Exp(x), $"{x:R}");
            case "exp small": x = r.Sign() * r.LogUniform(1e-20, 2); return (SimMath.Exp(x), Math.Exp(x), $"{x:R}");
            case "sinh": x = r.Sign() * r.LogUniform(1e-10, 710.4); return (SimMath.Sinh(x), Math.Sinh(x), $"{x:R}");
            case "cosh": x = r.Sign() * r.LogUniform(1e-10, 710.4); return (SimMath.Cosh(x), Math.Cosh(x), $"{x:R}");
            case "tanh": x = r.Sign() * r.LogUniform(1e-10, 25); return (SimMath.Tanh(x), Math.Tanh(x), $"{x:R}");
            case "asinh": x = r.Sign() * r.LogUniform(1e-10, 1e300); return (SimMath.Asinh(x), Math.Asinh(x), $"{x:R}");
            case "acosh": x = 1 + r.LogUniform(1e-15, 1e300); return (SimMath.Acosh(x), Math.Acosh(x), $"{x:R}");
            case "atanh": x = r.Sign() * r.LogUniform(1e-10, 0.999999); return (SimMath.Atanh(x), Math.Atanh(x), $"{x:R}");
            case "log": x = r.LogUniform(1e-320, 1e308); return (SimMath.Log(x), Math.Log(x), $"{x:R}");
            case "log near 1": x = 1 + r.Uniform(-0.3, 0.3); return (SimMath.Log(x), Math.Log(x), $"{x:R}");
            case "log2": x = r.LogUniform(1e-320, 1e308); return (SimMath.Log2(x), Math.Log2(x), $"{x:R}");
            case "log10": x = r.LogUniform(1e-320, 1e308); return (SimMath.Log10(x), Math.Log10(x), $"{x:R}");
            case "pow":
                x = r.LogUniform(1e-5, 1e5); y = r.Uniform(-50, 50);
                return (SimMath.Pow(x, y), Math.Pow(x, y), $"({x:R}, {y:R})");
            case "pow near overflow":
                x = r.LogUniform(1.5, 1e5); y = r.Uniform(100, 1000) * r.Sign();
                return (SimMath.Pow(x, y), Math.Pow(x, y), $"({x:R}, {y:R})");
            case "pow integer":
                x = r.Uniform(-3, 3); y = Math.Round(r.Uniform(-60, 60));
                return (SimMath.Pow(x, y), Math.Pow(x, y), $"({x:R}, {y:R})");
            case "pow colour":
                x = r.Uniform(0, 1.2); return (SimMath.Pow(x, 2.4), Math.Pow(x, 2.4), $"({x:R}, 2.4)");
            case "cbrt": x = r.Sign() * r.LogUniform(1e-320, 1e308); return (SimMath.Cbrt(x), Math.Cbrt(x), $"{x:R}");
            case "hypot":
                x = r.Sign() * r.LogUniform(1e-300, 1e300); y = r.Sign() * r.LogUniform(1e-300, 1e300);
                return (SimMath.Hypot(x, y), double.Hypot(x, y), $"({x:R}, {y:R})");
        }
        throw new ArgumentException(name);
    }

    // ------------------------------------------------------------------ accuracy, float
    [Fact]
    public void Float_IsWithinOneUlpOfTheCorrectlyRoundedValue()
    {
        var r = new Sampler(7);
        var fails = new List<string>();
        void Check(string name, Func<float, float> mine, Func<double, double> reference, Func<float> input)
        {
            for (int i = 0; i < 20000; i++)
            {
                float x = input();
                float a = mine(x), b = (float)reference(x);
                if (Ulps(a, b) > 1) { fails.Add($"{name}({x:R}) = {a:R}, Math {b:R}"); return; }
            }
        }
        float U(double lo, double hi) => (float)r.Uniform(lo, hi);
        Check("Sin", SimMath.Sin, Math.Sin, () => U(-1e4, 1e4));
        Check("Cos", SimMath.Cos, Math.Cos, () => U(-1e4, 1e4));
        Check("Tan", SimMath.Tan, Math.Tan, () => U(-20, 20));
        Check("Asin", SimMath.Asin, Math.Asin, () => U(-1, 1));
        Check("Acos", SimMath.Acos, Math.Acos, () => U(-1, 1));
        Check("Atan", SimMath.Atan, Math.Atan, () => U(-100, 100));
        Check("Atan2", x => SimMath.Atan2(x, 0.37f), x => Math.Atan2(x, 0.37f), () => U(-50, 50));
        Check("Atan2 (neg x)", x => SimMath.Atan2(0.37f, x), x => Math.Atan2(0.37f, x), () => U(-50, 50));
        Check("Exp", SimMath.Exp, Math.Exp, () => U(-100, 88));
        Check("Tanh", SimMath.Tanh, Math.Tanh, () => U(-10, 10));
        Check("Sinh", SimMath.Sinh, Math.Sinh, () => U(-80, 80));
        Check("Cosh", SimMath.Cosh, Math.Cosh, () => U(-80, 80));
        Check("Log", SimMath.Log, Math.Log, () => U(0, 1e6));
        Check("Log2", SimMath.Log2, Math.Log2, () => U(0, 1e6));
        Check("Log10", SimMath.Log10, Math.Log10, () => U(0, 1e6));
        Check("Pow", x => SimMath.Pow(x, 1.7f), x => Math.Pow(x, 1.7f), () => U(0, 100));
        Check("Cbrt", SimMath.Cbrt, Math.Cbrt, () => U(-1e6, 1e6));
        Check("Hypot", x => SimMath.Hypot(x, 3.25f), x => double.Hypot(x, 3.25f), () => U(-100, 100));
        Assert.True(fails.Count == 0, string.Join("\n", fails));
    }

    // ------------------------------------------------------------------ IEEE special values
    [Fact]
    public void SpecialValues_MatchMath()
    {
        double inf = double.PositiveInfinity, nan = double.NaN;
        double[] xs = [0.0, -0.0, inf, -inf, nan, Math.PI, -Math.PI, Math.PI / 2, -Math.PI / 2, 1.0, -1.0, 0.5, -0.5,
            double.Epsilon, -double.Epsilon, double.MaxValue, -double.MaxValue, 2.2250738585072014E-308, 1e-310];
        var fails = new List<string>();
        void Eq(string what, double mine, double reference, int tol = 0)
        {
            long u = Ulps(mine, reference);
            bool zeroSignOk = mine != 0 || reference != 0 || double.IsNegative(mine) == double.IsNegative(reference);
            if (u > tol || !zeroSignOk) fails.Add($"{what}: SimMath {mine:R}, Math {reference:R}");
        }
        foreach (double x in xs)
        {
            Eq($"Sin({x:R})", SimMath.Sin(x), Math.Sin(x), 1);
            Eq($"Cos({x:R})", SimMath.Cos(x), Math.Cos(x), 1);
            Eq($"Tan({x:R})", SimMath.Tan(x), Math.Tan(x), 2);
            Eq($"Asin({x:R})", SimMath.Asin(x), Math.Asin(x), 1);
            Eq($"Acos({x:R})", SimMath.Acos(x), Math.Acos(x), 1);
            Eq($"Atan({x:R})", SimMath.Atan(x), Math.Atan(x), 1);
            Eq($"Exp({x:R})", SimMath.Exp(x), Math.Exp(x), 1);
            Eq($"Sinh({x:R})", SimMath.Sinh(x), Math.Sinh(x), 1);
            Eq($"Cosh({x:R})", SimMath.Cosh(x), Math.Cosh(x), 1);
            Eq($"Tanh({x:R})", SimMath.Tanh(x), Math.Tanh(x), 1);
            Eq($"Asinh({x:R})", SimMath.Asinh(x), Math.Asinh(x), 1);
            Eq($"Acosh({x:R})", SimMath.Acosh(x), Math.Acosh(x), 1);
            Eq($"Atanh({x:R})", SimMath.Atanh(x), Math.Atanh(x), 1);
            Eq($"Log({x:R})", SimMath.Log(x), Math.Log(x), 1);
            Eq($"Log2({x:R})", SimMath.Log2(x), Math.Log2(x), 1);
            Eq($"Log10({x:R})", SimMath.Log10(x), Math.Log10(x), 1);
            Eq($"Cbrt({x:R})", SimMath.Cbrt(x), Math.Cbrt(x), 1);
            Eq($"Sqrt({x:R})", SimMath.Sqrt(x), Math.Sqrt(x));
            foreach (double y in xs)
            {
                Eq($"Atan2({y:R}, {x:R})", SimMath.Atan2(y, x), Math.Atan2(y, x), 1);
                Eq($"Pow({x:R}, {y:R})", SimMath.Pow(x, y), Math.Pow(x, y), 1);
                Eq($"Hypot({x:R}, {y:R})", SimMath.Hypot(x, y), double.Hypot(x, y), 1);
            }
        }
        // Atan2 quadrants and signed zeros exactly.
        Assert.Equal(Math.PI, SimMath.Atan2(0.0, -0.0));
        Assert.Equal(-Math.PI, SimMath.Atan2(-0.0, -0.0));
        Assert.True(double.IsNegative(SimMath.Atan2(-0.0, 0.0)));
        Assert.Equal(0.0, SimMath.Atan2(0.0, 0.0));
        Assert.Equal(Math.PI / 4, SimMath.Atan2(1.0, 1.0));
        Assert.Equal(3 * Math.PI / 4, SimMath.Atan2(1.0, -1.0), 15);
        Assert.Equal(-3 * Math.PI / 4, SimMath.Atan2(-1.0, -1.0), 15);
        Assert.Equal(-Math.PI / 4, SimMath.Atan2(-1.0, 1.0));
        Assert.True(double.IsNegative(SimMath.Sin(-0.0)) && double.IsNegative(SimMath.Tanh(-0.0f)));
        // Exact cases.
        Assert.Equal(6103515625.0, SimMath.Pow(25.0, 7.0));
        Assert.Equal(1024.0, SimMath.Pow(2.0, 10.0));
        Assert.Equal(-27.0, SimMath.Pow(-3.0, 3.0));
        Assert.Equal(0.125, SimMath.Pow(2.0, -3.0));
        Assert.Equal(-3.0, SimMath.Cbrt(-27.0));
        Assert.Equal(10.0, SimMath.Log2(1024.0));
        Assert.Equal(3.0, SimMath.Log10(1000.0));
        Assert.Equal(5.0, SimMath.Hypot(3.0, -4.0));
        Assert.Equal(1.0f, SimMath.Cos(0f));
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(40)));
    }

    // ------------------------------------------------------------------ fixed bits: drift on any platform fails here
    [Fact]
    public void Issue25_FirstDifferingCall_HasOneAnswer()
    {
        // MathF.Atan2 gave 0xBE52E64C on Windows and 0xBE52E64D on Linux (boss-4p, tick 120).
        float y = BitConverter.Int32BitsToSingle(unchecked((int)0xBFF84E48)), x = BitConverter.Int32BitsToSingle(0x411490D9);
        Assert.Equal(ExpectedIssue25, (uint)BitConverter.SingleToInt32Bits(SimMath.Atan2(y, x)));
    }

    private const uint ExpectedIssue25 = 0xBE52E64C; // the correctly rounded value (Windows had it)

    [Fact]
    public void FixedBitPatterns()
    {
        var fails = new List<string>();
        foreach (var (fn, a, b, bits) in FloatBits)
        {
            uint got = (uint)BitConverter.SingleToInt32Bits(F(fn, a, b));
            if (got != bits) fails.Add($"(\"{fn}\", {a:R}f, {b:R}f, 0x{got:X8}),");
        }
        foreach (var (fn, a, b, bits) in DoubleBits)
        {
            ulong got = (ulong)BitConverter.DoubleToInt64Bits(D(fn, a, b));
            if (got != bits) fails.Add($"(\"{fn}\", {a:R}, {b:R}, 0x{got:X16}),");
        }
        Assert.True(fails.Count == 0, "SimMath output changed:\n" + string.Join("\n", fails));
    }

    /// <summary>FNV-1a over the result bits of 4,096 sampled inputs per function (float and double).</summary>
    [Fact]
    public void SampledHashes()
    {
        var fails = new List<string>();
        foreach (var (fn, expected) in Hashes)
        {
            bool isFloat = fn.StartsWith("f.", StringComparison.Ordinal);
            string name = isFloat ? fn[2..] : fn;
            var r = new Sampler(0xC0FFEE);
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < 4096; i++)
            {
                (double a, double b) = Input(name, r);
                ulong bits = isFloat ? (uint)BitConverter.SingleToInt32Bits(F(name, (float)a, (float)b)) : (ulong)BitConverter.DoubleToInt64Bits(D(name, a, b));
                for (int k = 0; k < 8; k++) { h ^= (bits >> (8 * k)) & 0xFF; h *= 1099511628211UL; }
            }
            if (h != expected) fails.Add($"(\"{fn}\", 0x{h:X16}UL),");
        }
        Assert.True(fails.Count == 0, "SimMath output changed:\n" + string.Join("\n", fails));
    }

    private static (double, double) Input(string fn, Sampler r) => fn switch
    {
        "asin" or "acos" or "atanh" => (r.Uniform(-1, 1), 0),
        "acosh" => (1 + r.LogUniform(1e-9, 1e9), 0),
        "log" or "log2" or "log10" => (r.LogUniform(1e-30, 1e30), 0),
        "exp" or "sinh" or "cosh" => (r.Uniform(-80, 80), 0),
        "pow" => (r.LogUniform(1e-3, 1e3), r.Uniform(-12, 12)),
        "atan2" or "hypot" => (r.Uniform(-100, 100), r.Uniform(-100, 100)),
        _ => (r.Uniform(-1000, 1000), 0),
    };

    private static float F(string fn, float a, float b) => fn switch
    {
        "sin" => SimMath.Sin(a), "cos" => SimMath.Cos(a), "tan" => SimMath.Tan(a), "asin" => SimMath.Asin(a),
        "acos" => SimMath.Acos(a), "atan" => SimMath.Atan(a), "atan2" => SimMath.Atan2(a, b), "sinh" => SimMath.Sinh(a),
        "cosh" => SimMath.Cosh(a), "tanh" => SimMath.Tanh(a), "asinh" => SimMath.Asinh(a), "acosh" => SimMath.Acosh(a),
        "atanh" => SimMath.Atanh(a), "exp" => SimMath.Exp(a), "log" => SimMath.Log(a), "log2" => SimMath.Log2(a),
        "log10" => SimMath.Log10(a), "pow" => SimMath.Pow(a, b), "cbrt" => SimMath.Cbrt(a), "hypot" => SimMath.Hypot(a, b),
        _ => throw new ArgumentException(fn),
    };

    private static double D(string fn, double a, double b) => fn switch
    {
        "sin" => SimMath.Sin(a), "cos" => SimMath.Cos(a), "tan" => SimMath.Tan(a), "asin" => SimMath.Asin(a),
        "acos" => SimMath.Acos(a), "atan" => SimMath.Atan(a), "atan2" => SimMath.Atan2(a, b), "sinh" => SimMath.Sinh(a),
        "cosh" => SimMath.Cosh(a), "tanh" => SimMath.Tanh(a), "asinh" => SimMath.Asinh(a), "acosh" => SimMath.Acosh(a),
        "atanh" => SimMath.Atanh(a), "exp" => SimMath.Exp(a), "log" => SimMath.Log(a), "log2" => SimMath.Log2(a),
        "log10" => SimMath.Log10(a), "pow" => SimMath.Pow(a, b), "cbrt" => SimMath.Cbrt(a), "hypot" => SimMath.Hypot(a, b),
        _ => throw new ArgumentException(fn),
    };

    private static readonly (string, float, float, uint)[] FloatBits =
    [
        ("sin", 0.5f, 0f, 0x3EF57744),
        ("sin", -1.25f, 0f, 0xBF72F0A8),
        ("sin", 3.14159f, 0f, 0x362A2217),
        ("sin", 0.001f, 0f, 0x3A83126E),
        ("sin", 42.75f, 0f, 0xBF71791A),
        ("sin", 1000.5f, 0f, 0x3F7ECA46),
        ("sin", 1000000f, 0f, 0xBEB33259),
        ("sin", 30000000f, 0f, 0x3F76D13E),
        ("sin", -750000000f, 0f, 0xBF685E78),
        ("cos", 0.5f, 0f, 0x3F60A940),
        ("cos", -1.25f, 0f, 0x3EA171EF),
        ("cos", 3.14159f, 0f, 0xBF800000),
        ("cos", 42.75f, 0f, 0x3EAA0551),
        ("cos", 1000000f, 0f, 0x3F6FCEFD),
        ("cos", 30000000f, 0f, 0xBE87E65D),
        ("tan", 0.5f, 0f, 0x3F0BDA7B),
        ("tan", -1.25f, 0f, 0xC0409CCA),
        ("tan", 1.5707f, 0f, 0x46224A9E),
        ("atan2", 1f, 1f, 0x3F490FDB),
        ("atan2", -1f, -1f, 0xC016CBE4),
        ("atan2", 0.3f, -2f, 0x403F8871),
        ("atan2", 5f, 0.001f, 0x3FC9094D),
        ("atan2", -0.25f, -7.5f, 0xC046EDEC),
        ("atan2", 12.5f, 3.75f, 0x3FA3C166),
        ("asin", 0.3f, 0f, 0x3E9C00AD),
        ("asin", -0.97f, 0f, 0xBFA9A12B),
        ("acos", 0.3f, 0f, 0x3FA20FAF),
        ("acos", -0.97f, 0f, 0x40395883),
        ("atan", 2.5f, 0f, 0x3F985B6C),
        ("exp", 1.5f, 0f, 0x408F69FF),
        ("exp", -20f, 0f, 0x310DA433),
        ("exp", 80f, 0f, 0x792ABBCE),
        ("log", 10f, 0f, 0x40135D8E),
        ("log", 0.001f, 0f, 0xC0DD0C55),
        ("log2", 3f, 0f, 0x3FCAE00D),
        ("log10", 7f, 0f, 0x3F585858),
        ("pow", 2.2f, 1.7f, 0x407482D7),
        ("pow", 0.4f, 2.4f, 0x3DE32133),
        ("pow", -1.5f, 3f, 0xC0580000),
        ("tanh", 0.3f, 0f, 0x3E9526EE),
        ("tanh", -2f, 0f, 0xBF76CA83),
        ("sinh", 1.5f, 0f, 0x4008461D),
        ("cosh", 1.5f, 0f, 0x40168DE1),
        ("asinh", 2f, 0f, 0x3FB8C90C),
        ("acosh", 2f, 0f, 0x3FA89214),
        ("atanh", 0.5f, 0f, 0x3F0C9F54),
        ("cbrt", -20f, 0f, 0xC02DB905),
        ("hypot", 3.5f, -1.25f, 0x406DDB6B),
    ];

    private static readonly (string, double, double, ulong)[] DoubleBits =
    [
        ("sin", 1E+22, 0, 0xBFEB453AB76BF397),
        ("cos", 1E+22, 0, 0x3FE0BE2CEF01C8F4),
        ("sin", 0.5, 0, 0x3FDEAEE8744B05F0),
        ("sin", 1000000.5, 0, 0x3FC22B9252DC614D),
        ("cos", -3.75, 0, 0xBFEA4205B28667F7),
        ("tan", 10000000000, 0, 0xBFE1DE000F443F51),
        ("atan2", -1.9398889541625977, 9.28536319732666, 0xBFCA5CC98E581867),
        ("atan2", 0.1, -0.9, 0x40083F5B13741C77),
        ("asin", 0.6, 0, 0x3FE4978FA3269EE1),
        ("acos", -0.6, 0, 0x4001B6E192EBBE44),
        ("atan", 100, 0, 0x3FF8F905EB2DEF22),
        ("exp", 700, 0, 0x7F0D945DF4F8EC8E),
        ("exp", -1, 0, 0x3FD78B56362CEF38),
        ("log", 10, 0, 0x40026BB1BBB55516),
        ("log2", 1E-300, 0, 0xC08F24A09F1A8B89),
        ("log10", 2, 0, 0x3FD34413509F79FF),
        ("pow", 25, 7, 0x41F6BCC41E900000),
        ("pow", 0.5, 2.4, 0x3FC8406003B2AE5D),
        ("pow", 1.0001, 100000, 0x40D57FDD2FE62A3D),
        ("sinh", 3, 0, 0x40240926E70949AE),
        ("cosh", -3, 0, 0x402422A497D6185E),
        ("tanh", 0.75, 0, 0x3FE45323E552F228),
        ("asinh", -10000000000, 0, 0xC037B810429A7C2A),
        ("acosh", 1.5, 0, 0x3FEECC2CAEC5160A),
        ("atanh", -0.9, 0, 0xBFF78E360604B32D),
        ("cbrt", -27, 0, 0xC008000000000000),
        ("cbrt", 2, 0, 0x3FF428A2F98D728B),
        ("hypot", 1E+300, 1E+300, 0x7E40E4D50F99B211),
    ];

    private static readonly (string, ulong)[] Hashes =
    [
        ("f.sin", 0xB80F38767227E970UL),
        ("f.cos", 0xE614FB7EC7B01347UL),
        ("f.tan", 0x301B5A4F5E66752CUL),
        ("f.asin", 0x74F346FAA9E6C4FFUL),
        ("f.acos", 0xB48827ED51A08223UL),
        ("f.atan", 0x230C58D74D1FC813UL),
        ("f.atan2", 0x4589A2A677A49E4FUL),
        ("f.sinh", 0x38266B45EE796A9BUL),
        ("f.cosh", 0x89353318BD4A147EUL),
        ("f.tanh", 0x3E5AFEED083E35FBUL),
        ("f.asinh", 0x4F8DCC4C073B8EE7UL),
        ("f.acosh", 0xD9032F287099500CUL),
        ("f.atanh", 0x024688D01B75AB78UL),
        ("f.exp", 0x3306AAA5BEC00C8FUL),
        ("f.log", 0x52EAA2FA522361CCUL),
        ("f.log2", 0x171D2F1439CC265AUL),
        ("f.log10", 0x8BA1C2D08BAB321CUL),
        ("f.pow", 0x018A7FE1C044B31AUL),
        ("f.cbrt", 0xDFC3CD2D5132D55EUL),
        ("f.hypot", 0x8BFDB3A2FF068061UL),
        ("sin", 0xDBDF587595BE558CUL),
        ("cos", 0x3598671E0FB53BBCUL),
        ("tan", 0x7823FDB44DF86C8CUL),
        ("asin", 0xFC342C191DCE363FUL),
        ("acos", 0x33A43D273957079FUL),
        ("atan", 0xA3B88F91DD9A2842UL),
        ("atan2", 0x5884692C629E1C6AUL),
        ("sinh", 0x5642A0EE4BE1A79DUL),
        ("cosh", 0xF237D21EC0FD9B43UL),
        ("tanh", 0x309190AD7C634D18UL),
        ("asinh", 0xCD6D822C7DA74027UL),
        ("acosh", 0xDD510706314C1519UL),
        ("atanh", 0xCEB1F1779FFBDCA6UL),
        ("exp", 0xD1A247289D210155UL),
        ("log", 0xFC13CC8BCDF15788UL),
        ("log2", 0x0CF0C423D1F54A8BUL),
        ("log10", 0x3CFF84F2DC2C95A0UL),
        ("pow", 0x1059CB9DDAE4658AUL),
        ("cbrt", 0x18780DB66616996EUL),
        ("hypot", 0x56539CEBE983B7D0UL),
    ];

    // ------------------------------------------------------------------ constants
    [Fact]
    public void Constants_MatchAHighPrecisionDerivation()
    {
        const int f = 1400;
        BigInteger one = BigInteger.One << f;
        BigInteger AtanInv(int n, bool hyperbolic)
        {
            BigInteger term = one / n, n2 = (BigInteger)n * n, sum = BigInteger.Zero;
            for (int k = 0; !term.IsZero; k++) { sum += (hyperbolic || k % 2 == 0 ? term : -term) / (2 * k + 1); term /= n2; }
            return sum;
        }
        BigInteger pi = 16 * AtanInv(5, false) - 4 * AtanInv(239, false);
        BigInteger ln2 = 2 * AtanInv(3, true), ln10 = 3 * ln2 + 2 * AtanInv(9, true);
        // Round (or truncate) a fixed-point value to `bits` significant bits; returns the double and its exact value.
        (double, BigInteger) Round(BigInteger v, int bits, bool truncate = false)
        {
            int sign = v.Sign;
            v = BigInteger.Abs(v);
            int shift = (int)v.GetBitLength() - bits;
            BigInteger m = v >> shift;
            BigInteger rem = v - (m << shift), half = BigInteger.One << (shift - 1);
            if (!truncate && (rem > half || (rem == half && !m.IsEven))) m++;
            return (sign * Math.ScaleB((double)(long)m, shift - f), sign * (m << shift));
        }
        void Dd(BigInteger v, double hi, double lo, string what)
        {
            var (h, he) = Round(v, 53);
            Assert.True(h == hi, $"{what} hi: {h:R} vs {hi:R}");
            Assert.True(Round(v - he, 53).Item1 == lo, $"{what} lo");
        }
        BigInteger rest = pi / 2;
        double[] split = [SimMath.PIO2_1, SimMath.PIO2_2, SimMath.PIO2_3, SimMath.PIO2_4];
        for (int i = 0; i < 4; i++)
        {
            var (d, e) = Round(rest, i < 3 ? 32 : 53, truncate: i < 3);
            Assert.True(d == split[i], $"PIO2_{i + 1}: {d:R} vs {split[i]:R}");
            rest -= e;
        }
        Assert.Equal(Round(one * 2 * one / pi, 53).Item1, SimMath.INV_PIO2);
        Dd(pi, SimMath.PI_HI, SimMath.PI_LO, "π");
        Dd(pi / 2, SimMath.PIO2_HI, SimMath.PIO2_LO, "π/2");
        Assert.Equal(Round(pi / 4, 53).Item1, SimMath.PIO4_HI);
        Dd(pi / 4 - AtanInv(3, false), SimMath.ATAN_HALF_HI, SimMath.ATAN_HALF_LO, "atan ½");
        Dd(pi / 4 + AtanInv(5, false), SimMath.ATAN_ONEHALF_HI, SimMath.ATAN_ONEHALF_LO, "atan 1.5");
        var (l1, l1e) = Round(ln2, 32, truncate: true);
        Assert.Equal(l1, SimMath.LN2_1);
        Assert.Equal(Round(ln2 - l1e, 53).Item1, SimMath.LN2_2);
        Dd(ln2, SimMath.LN2_HI, SimMath.LN2_LO, "ln 2");
        Assert.Equal(Round(one * one / ln2, 53).Item1, SimMath.INV_LN2);
        Dd(one * one / ln2, SimMath.INV_LN2_HI, SimMath.INV_LN2_LO, "1/ln 2");
        Dd(one * one / ln10, SimMath.INV_LN10_HI, SimMath.INV_LN10_LO, "1/ln 10");
        Dd(one * 2 / 3, SimMath.TWO_THIRDS_HI, SimMath.TWO_THIRDS_LO, "2/3");
        Dd(one * 2 / 5, SimMath.TWO_FIFTHS_HI, SimMath.TWO_FIFTHS_LO, "2/5");
    }
}
