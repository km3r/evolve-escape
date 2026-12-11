using System;
using System.Runtime.CompilerServices;

namespace Evolve.Core.Simulation;

/// <summary>
/// The one door for transcendental maths in the sim (N1 Issue 4). Covered: <c>Sqrt, Sin, Cos, Tan, Asin, Acos, Atan,
/// Atan2, Sinh, Cosh, Tanh, Asinh, Acosh, Atanh, Exp, Log, Log2, Log10, Pow, Cbrt, Hypot</c>, the functions whose
/// results come from the runtime's or the C library's own implementation and so may differ in the last bit between
/// platforms (Windows, Linux, macOS) or runtime versions. Every overload here forwards to today's
/// <see cref="MathF"/> (float) or <see cref="Math"/> (double) call, so results on Windows are bit-identical to the raw
/// calls they replaced (goldens unchanged). If replays ever differ across platforms (N1 Issue 25 checks), a
/// deterministic implementation goes here and nowhere else.
/// <para>Not covered, and fine to call raw: <c>Abs, Min, Max, Floor, Ceiling, Round, Truncate, Clamp, Sign</c> and
/// the constants (<c>PI, Tau, E</c>). They are exact operations (or IEEE-defined) and give the same result everywhere.
/// <c>Sqrt</c> is IEEE correctly rounded too, but it is covered so the rule stays simple: one list, one lint
/// (<c>SimMathLintTests</c>), no raw covered call anywhere in <c>Evolve.Core</c> outside this file.</para>
/// <para>Overloads mirror the raw ones: <c>float</c> forwards to <see cref="MathF"/>, <c>double</c> to
/// <see cref="Math"/>. Mind overload resolution when converting a raw <c>Math.X</c> call: integer or float arguments
/// would now pick the float overload, so pass doubles explicitly there (e.g. <c>Pow(25.0, 7.0)</c>).</para>
/// </summary>
public static class SimMath
{
    // float (MathF)
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Sqrt(float x) => MathF.Sqrt(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Sin(float x) => MathF.Sin(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Cos(float x) => MathF.Cos(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Asin(float x) => MathF.Asin(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Acos(float x) => MathF.Acos(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Atan2(float y, float x) => MathF.Atan2(y, x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Tanh(float x) => MathF.Tanh(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Exp(float x) => MathF.Exp(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Pow(float x, float y) => MathF.Pow(x, y);

    // double (Math)
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Sqrt(double x) => Math.Sqrt(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Sin(double x) => Math.Sin(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Cos(double x) => Math.Cos(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Atan2(double y, double x) => Math.Atan2(y, x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Exp(double x) => Math.Exp(x);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Pow(double x, double y) => Math.Pow(x, y);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Cbrt(double x) => Math.Cbrt(x);
}
