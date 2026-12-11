using System.Text.RegularExpressions;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// N1 Issue 4 lint: every transcendental call in the sim goes through <see cref="SimMath"/>, so a deterministic
/// implementation can replace them in one place if replays ever differ across platforms. Fails, naming file and line,
/// on a raw call to a covered function anywhere in <c>Evolve.Core</c> outside <c>SimMath.cs</c>.
/// </summary>
public class SimMathLintTests
{
    // Keep in step with the covered list in SimMath's doc comment.
    private const string Covered =
        "Sqrt|Sin|Cos|Tan|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|Asinh|Acosh|Atanh|Exp|Log|Log2|Log10|Pow|Cbrt|Hypot|SinCos";

    // Math.X( / MathF.X( / System.Math.X( and the generic-math statics float.X( / double.X( / Single.X( / Double.X(.
    private static readonly Regex RawCall = new(@"(?<![\w.])(?:System\.)?(?:Math|MathF|float|double|Single|Double)\s*\.\s*(?:" + Covered + @")\s*\(");

    // `using static System.Math;` would let a bare Sin( slip past the call pattern, so it is banned outright.
    private static readonly Regex UsingStaticMath = new(@"\busing\s+static\s+(?:System\.)?Math(?:F)?\s*;");

    private static IEnumerable<string> SourceFiles()
    {
        string dir = Path.GetFullPath(Path.Combine(TestContent.ContentRoot, "..", "sim", "Evolve.Core"));
        string sep = Path.DirectorySeparatorChar.ToString();
        foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            if (!file.Contains($"{sep}obj{sep}") && !file.Contains($"{sep}bin{sep}"))
                yield return file;
    }

    [Fact]
    public void NoRawTranscendentalCallsOutsideSimMath()
    {
        var hits = new List<string>();
        int files = 0;
        foreach (string file in SourceFiles())
        {
            files++;
            if (Path.GetFileName(file) == "SimMath.cs") continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string code = StripComment(lines[i]);
                if (RawCall.IsMatch(code) || UsingStaticMath.IsMatch(code))
                    hits.Add($"{Path.GetRelativePath(Path.Combine(TestContent.ContentRoot, ".."), file)}:{i + 1}: {lines[i].Trim()}");
            }
        }
        Assert.True(files > 50, $"expected to scan the Evolve.Core sources, found {files} files");
        Assert.True(hits.Count == 0,
            "raw transcendental calls in Evolve.Core; call SimMath instead (N1 Issue 4):\n" + string.Join("\n", hits));
    }

    [Fact]
    public void LintCatchesRawCalls_AndIgnoresSimMathAndExactHelpers()
    {
        Assert.Matches(RawCall, "float d = MathF.Sqrt(dx * dx + dy * dy);");
        Assert.Matches(RawCall, "double h = Math.Atan2(b, a);");
        Assert.Matches(RawCall, "var y = System.Math.Pow(x, 2);");
        Assert.Matches(RawCall, "float s = float.Sin(a);");
        Assert.Matches(RawCall, "x = -MathF.Cos (a);");
        Assert.Matches(UsingStaticMath, "using static System.Math;");
        Assert.DoesNotMatch(RawCall, "float d = SimMath.Sqrt(x);");
        Assert.DoesNotMatch(RawCall, "float r = MathF.Round(x) + MathF.Abs(y) + Math.Clamp(z, 0, 1);");
        Assert.DoesNotMatch(RawCall, "float a = MathF.PI * MathF.Tau;");
        Assert.DoesNotMatch(RawCall, "x = MathF.Sign(y) * Math.Max(a, b);");
    }

    [Fact]
    public void SimMath_ForwardsBitIdentically()
    {
        float[] fs = [0f, 0.5f, -1.25f, 3.14159f, 1e-3f, 42.75f];
        foreach (float f in fs)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Sin(f)), BitConverter.SingleToInt32Bits(SimMath.Sin(f)));
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Cos(f)), BitConverter.SingleToInt32Bits(SimMath.Cos(f)));
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Sqrt(MathF.Abs(f))), BitConverter.SingleToInt32Bits(SimMath.Sqrt(MathF.Abs(f))));
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Atan2(f, 0.75f)), BitConverter.SingleToInt32Bits(SimMath.Atan2(f, 0.75f)));
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Exp(f)), BitConverter.SingleToInt32Bits(SimMath.Exp(f)));
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Tanh(f)), BitConverter.SingleToInt32Bits(SimMath.Tanh(f)));
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Pow(MathF.Abs(f), 1.7f)), BitConverter.SingleToInt32Bits(SimMath.Pow(MathF.Abs(f), 1.7f)));
            double d = f * 1.000001;
            Assert.Equal(BitConverter.DoubleToInt64Bits(Math.Sin(d)), BitConverter.DoubleToInt64Bits(SimMath.Sin(d)));
            Assert.Equal(BitConverter.DoubleToInt64Bits(Math.Cos(d)), BitConverter.DoubleToInt64Bits(SimMath.Cos(d)));
            Assert.Equal(BitConverter.DoubleToInt64Bits(Math.Cbrt(d)), BitConverter.DoubleToInt64Bits(SimMath.Cbrt(d)));
            Assert.Equal(BitConverter.DoubleToInt64Bits(Math.Pow(Math.Abs(d), 2.4)), BitConverter.DoubleToInt64Bits(SimMath.Pow(Math.Abs(d), 2.4)));
        }
        // Integer arguments pick the float overload; a converted Math.Pow(25, 7) must pass doubles to stay identical.
        Assert.Equal(Math.Pow(25, 7), SimMath.Pow(25.0, 7.0));
    }

    private static string StripComment(string line)
    {
        string t = line.TrimStart();
        if (t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith("*", StringComparison.Ordinal)) return "";
        int i = line.IndexOf("//", StringComparison.Ordinal);
        return i >= 0 ? line[..i] : line;
    }
}
