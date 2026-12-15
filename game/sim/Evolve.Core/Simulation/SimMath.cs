using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Evolve.Core.Simulation;

/// <summary>
/// The one door for transcendental maths in the sim (N1 Issue 4), and since Q-180 (a) (2026-12-14) a deterministic,
/// platform-independent implementation of it. Covered: <c>Sqrt, Sin, Cos, SinCos, Tan, Asin, Acos, Atan, Atan2, Sinh,
/// Cosh, Tanh, Asinh, Acosh, Atanh, Exp, Log, Log2, Log10, Pow, Cbrt, Hypot</c>, in <c>float</c> and <c>double</c>.
/// <para>Why: <see cref="MathF"/>/<see cref="Math"/> call the C runtime's maths library, and Windows (UCRT) and Linux
/// (glibc) round the last bit differently (N1 Issue 25: <c>MathF.Atan2</c>, <c>Sin</c>, <c>Cos</c> 1 ulp apart), so
/// goldens and replays differed between the two. Everything here uses only IEEE-754 basic operations (+, −, ×, ÷ and
/// <c>Sqrt</c>, each correctly rounded on every platform), plus exact ones (<c>Abs</c>, <c>Floor</c>, <c>Round</c>,
/// bit manipulation, <see cref="BigInteger"/>), in a fixed order. No fused multiply-add: nothing calls
/// <c>FusedMultiplyAdd</c>, and RyuJIT never contracts a separate × and + into one (it keeps IEEE semantics per
/// operation), so the same inputs give the same bits on every OS and CPU the game targets.</para>
/// <para>How: <c>double</c> versions follow fdlibm (Sun's freely distributable libm, also the base of musl and
/// FreeBSD): range reduction (Cody–Waite in double-double for sin/cos/tan up to 2^20·π/2, an exact
/// <see cref="BigInteger"/> reduction beyond), then fdlibm's minimax polynomials. <c>Log</c>, <c>Log2</c>,
/// <c>Log10</c> and <c>Pow</c> go through a double-double logarithm so results stay within about 1 ulp even near
/// overflow. Each <c>float</c> overload widens to <c>double</c>, runs the double version and rounds once, so float
/// results are correctly rounded except when the true value lies within about 2^-29 ulp of a halfway point (then
/// 1 ulp off, still the same on every platform). Accuracy (SimMathTests, against <see cref="Math"/>): double ≤ 2 ulp,
/// float ≤ 1 ulp; fixed bit patterns in the tests catch any drift.</para>
/// <para><c>Sqrt</c> still forwards to <see cref="MathF.Sqrt"/>/<see cref="Math.Sqrt"/>: IEEE-754 requires it to be
/// correctly rounded and .NET emits the hardware instruction (<c>sqrtss</c>/<c>sqrtsd</c>), so it is identical
/// everywhere. It stays in the covered list so the rule stays simple: one list, one lint (<c>SimMathLintTests</c>),
/// no raw covered call anywhere in <c>Evolve.Core</c> outside this file.</para>
/// <para>Not covered, and fine to call raw: <c>Abs, Min, Max, Floor, Ceiling, Round, Truncate, Clamp, Sign</c> and
/// the constants (<c>PI, Tau, E</c>). They are exact operations and give the same result everywhere.</para>
/// <para>Overload resolution: integer or float arguments pick the float overload, so pass doubles explicitly where
/// double precision is wanted (e.g. <c>Pow(25.0, 7.0)</c>).</para>
/// </summary>
public static class SimMath
{
    // ===================================================================================== float (via double, rounded once)
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Sqrt(float x) => MathF.Sqrt(x);
    public static float Sin(float x) => (float)Sin((double)x);
    public static float Cos(float x) => (float)Cos((double)x);
    public static (float Sin, float Cos) SinCos(float x) { var (s, c) = SinCos((double)x); return ((float)s, (float)c); }
    public static float Tan(float x) => (float)Tan((double)x);
    public static float Asin(float x) => (float)Asin((double)x);
    public static float Acos(float x) => (float)Acos((double)x);
    public static float Atan(float x) => (float)Atan((double)x);
    public static float Atan2(float y, float x) => (float)Atan2((double)y, (double)x);
    public static float Sinh(float x) => (float)Sinh((double)x);
    public static float Cosh(float x) => (float)Cosh((double)x);
    public static float Tanh(float x) => (float)Tanh((double)x);
    public static float Asinh(float x) => (float)Asinh((double)x);
    public static float Acosh(float x) => (float)Acosh((double)x);
    public static float Atanh(float x) => (float)Atanh((double)x);
    public static float Exp(float x) => (float)Exp((double)x);
    public static float Log(float x) => (float)Log((double)x);
    public static float Log2(float x) => (float)Log2((double)x);
    public static float Log10(float x) => (float)Log10((double)x);
    public static float Pow(float x, float y) => (float)Pow((double)x, (double)y);
    public static float Cbrt(float x) => (float)Cbrt((double)x);
    public static float Hypot(float x, float y) => (float)Hypot((double)x, (double)y);

    // ===================================================================================== constants
    // Splits and double-double values of π/2, ln 2 etc. were derived with BigInteger arithmetic (Machin's formula,
    // atanh series); SimMathTests re-derives them and checks every bit.
    internal const double PIO2_1 = 1.5707963267341256;        // π/2, first 32 bits
    internal const double PIO2_2 = 6.077100506303966E-11;     // next 32 bits
    internal const double PIO2_3 = 2.0222662487111665E-21;    // next 32 bits
    internal const double PIO2_4 = 8.4784276603689E-32;       // next 53 bits (rounded)
    internal const double INV_PIO2 = 0.6366197723675814;      // 2/π
    internal const double PI_HI = 3.141592653589793, PI_LO = 1.2246467991473532E-16;
    internal const double PIO2_HI = 1.5707963267948966, PIO2_LO = 6.123233995736766E-17;
    internal const double PIO4_HI = 0.7853981633974483;
    internal const double ATAN_HALF_HI = 0.4636476090008061, ATAN_HALF_LO = 2.2698777452961687E-17;
    internal const double ATAN_ONEHALF_HI = 0.982793723247329, ATAN_ONEHALF_LO = 1.3903311031230998E-17;
    internal const double LN2_1 = 0.6931471803691238, LN2_2 = 1.9082149292705877E-10; // ln 2 = 32 bits + 53 bits
    internal const double LN2_HI = 0.6931471805599453, LN2_LO = 2.3190468138462996E-17;
    internal const double INV_LN2 = 1.4426950408889634;
    internal const double INV_LN2_HI = 1.4426950408889634, INV_LN2_LO = 2.0355273740931033E-17;
    internal const double INV_LN10_HI = 0.4342944819032518, INV_LN10_LO = 1.098319650216765E-17;
    internal const double TWO_THIRDS_HI = 0.6666666666666666, TWO_THIRDS_LO = 3.700743415417188E-17;
    internal const double TWO_FIFTHS_HI = 0.4, TWO_FIFTHS_LO = -2.2204460492503132E-17;

    private const double TWO_M27 = 1.0 / 134217728.0, TWO_M28 = TWO_M27 / 2, TWO_M54 = TWO_M27 * TWO_M27;
    private const double TWO_28 = 268435456.0, TWO_54 = 18014398509481984.0, TWO_66 = 73786976294838206464.0;
    private const double MEDIUM = 1647099.0;                 // below 2^20·π/2: Cody–Waite reduction, quotient < 2^20
    private const double O_THRESHOLD = 709.782712893384;     // exp overflows above (ln DBL_MAX)
    private const double U_THRESHOLD = -745.1332191019411;   // exp underflows to 0 below
    private const double MIN_NORMAL = 2.2250738585072014E-308;

    // ===================================================================================== sin, cos, tan
    // fdlibm kernels on [-π/4, π/4]; (x, y) is a double-double argument. |error| < 2^-58.
    private const double S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03,
        S3 = -1.98412698298579493134e-04, S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08,
        S6 = 1.58969099521155010221e-10;
    private const double C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03,
        C3 = 2.48015872894767294178e-05, C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09,
        C6 = -1.13596475577881948265e-11;

    private static double KSin(double x, double y)
    {
        double z = x * x, w = z * z;
        double r = S2 + z * (S3 + z * S4) + z * w * (S5 + z * S6);
        double v = z * x;
        if (y == 0) return x + v * (S1 + z * r);
        return x - ((z * (0.5 * y - v * r) - y) - v * S1);
    }

    private static double KCos(double x, double y)
    {
        double z = x * x, w = z * z;
        double r = z * (C1 + z * (C2 + z * C3)) + w * w * (C4 + z * (C5 + z * C6));
        double hz = 0.5 * z;
        w = 1.0 - hz;
        return w + (((1.0 - w) - hz) + (z * r - x * y));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Sqrt(double x) => Math.Sqrt(x);

    public static double Sin(double x)
    {
        double ax = Math.Abs(x);
        if (ax <= PIO4_HI) return ax < TWO_M27 ? x : KSin(x, 0);
        if (!double.IsFinite(x)) return double.NaN;
        int n = RemPio2(x, out double hi, out double lo);
        return (n & 3) switch { 0 => KSin(hi, lo), 1 => KCos(hi, lo), 2 => -KSin(hi, lo), _ => -KCos(hi, lo) };
    }

    public static double Cos(double x)
    {
        double ax = Math.Abs(x);
        if (ax <= PIO4_HI) return ax < TWO_M27 ? 1.0 : KCos(x, 0);
        if (!double.IsFinite(x)) return double.NaN;
        int n = RemPio2(x, out double hi, out double lo);
        return (n & 3) switch { 0 => KCos(hi, lo), 1 => -KSin(hi, lo), 2 => -KCos(hi, lo), _ => KSin(hi, lo) };
    }

    public static (double Sin, double Cos) SinCos(double x)
    {
        double ax = Math.Abs(x);
        if (ax <= PIO4_HI) return ax < TWO_M27 ? (x, 1.0) : (KSin(x, 0), KCos(x, 0));
        if (!double.IsFinite(x)) return (double.NaN, double.NaN);
        int n = RemPio2(x, out double hi, out double lo);
        double s = KSin(hi, lo), c = KCos(hi, lo);
        return (n & 3) switch { 0 => (s, c), 1 => (c, -s), 2 => (-s, -c), _ => (-c, s) };
    }

    public static double Tan(double x)
    {
        double ax = Math.Abs(x);
        if (ax < TWO_M27) return x;
        if (!double.IsFinite(x)) return double.NaN;
        double hi = x, lo = 0;
        int n = ax <= PIO4_HI ? 0 : RemPio2(x, out hi, out lo);
        double s = KSin(hi, lo), c = KCos(hi, lo);
        return (n & 1) == 0 ? s / c : -c / s;
    }

    /// <summary>x = n·π/2 + (hi + lo), |hi + lo| ≤ ~π/4; returns n (only n mod 4 matters). x finite, |x| > π/4.</summary>
    private static int RemPio2(double x, out double hi, out double lo)
    {
        if (Math.Abs(x) >= MEDIUM) return RemPio2Large(x, out hi, out lo);
        double fn = Math.Round(x * INV_PIO2);
        double r = x - fn * PIO2_1;                          // exact: fn < 2^20, PIO2_1 has 32 bits, Sterbenz
        TwoSum(r, -(fn * PIO2_2), out double s, out double e); // fn·PIO2_2 and fn·PIO2_3 are exact too
        TwoSum(s, -(fn * PIO2_3), out s, out double e2);
        TwoProd(fn, PIO2_4, out double p, out double pe);
        TwoSum(s, -p, out s, out double e3);
        e = e + e2 + e3 - pe;
        FastTwoSum(s, e, out hi, out lo);
        return (int)fn;
    }

    /// <summary>|x| ≥ 2^20·π/2 (never in play): exact reduction with a 1,200-bit π/2.</summary>
    private static int RemPio2Large(double x, out double hi, out double lo)
    {
        long bits = BitConverter.DoubleToInt64Bits(x);
        int e = (int)((bits >> 52) & 0x7FF) - 1075;           // |x| = m·2^e, normal here
        var m = new BigInteger((bits & 0xFFFFFFFFFFFFFL) | (1L << 52));
        BigInteger q = LargePi.HalfPi;
        BigInteger k = BigInteger.DivRem(m << (e + LargePi.Bits), q, out BigInteger rem);
        if (rem * 2 > q) { rem -= q; k += 1; }
        int n = (int)(k % 4);
        double h = FixedToDouble(rem, LargePi.Bits, out BigInteger used);
        double l = FixedToDouble(rem - used, LargePi.Bits, out _);
        if (x < 0) { h = -h; l = -l; n = -n; }
        hi = h; lo = l;
        return n;
    }

    /// <summary>v·2^-fbits rounded to 53 bits (truncated: exact `used` is returned, the caller keeps the rest).</summary>
    private static double FixedToDouble(BigInteger v, int fbits, out BigInteger used)
    {
        if (v.IsZero) { used = BigInteger.Zero; return 0; }
        int sign = v.Sign;
        v = BigInteger.Abs(v);
        int shift = (int)v.GetBitLength() - 53;
        BigInteger mant = shift > 0 ? v >> shift : v << -shift;
        used = sign * (shift > 0 ? mant << shift : mant >> -shift);
        return sign * Pow2Scale((double)(long)mant, shift - fbits);
    }

    /// <summary>π/2 as a 1,200-bit fixed-point integer, built once on first use (Machin's formula).</summary>
    private static class LargePi
    {
        public const int Bits = 1200;
        public static readonly BigInteger HalfPi = Build();

        private static BigInteger Build()
        {
            int f = Bits + 32;
            BigInteger one = BigInteger.One << f;
            BigInteger AtanInv(int n)
            {
                BigInteger term = one / n, n2 = (BigInteger)n * n, sum = BigInteger.Zero;
                for (int k = 0; !term.IsZero; k++) { sum += (k % 2 == 0 ? term : -term) / (2 * k + 1); term /= n2; }
                return sum;
            }
            BigInteger pi = 16 * AtanInv(5) - 4 * AtanInv(239);
            return ((pi >> 32) + 1) >> 1;                      // π/2 at Bits fraction bits, rounded
        }
    }

    // ===================================================================================== atan, atan2, asin, acos
    private const double AT0 = 3.33333333333329318027e-01, AT1 = -1.99999999998764832476e-01,
        AT2 = 1.42857142725034663711e-01, AT3 = -1.11111104054623557880e-01, AT4 = 9.09088713343650656196e-02,
        AT5 = -7.69187620504482999495e-02, AT6 = 6.66107313738753120669e-02, AT7 = -5.83357013379057348645e-02,
        AT8 = 4.97687799461593236017e-02, AT9 = -3.65315727442169155270e-02, AT10 = 1.62858201153657823623e-02;

    public static double Atan(double x)
    {
        double ax = Math.Abs(x);
        if (double.IsNaN(x)) return x;
        if (ax >= TWO_66) return x > 0 ? PIO2_HI + PIO2_LO : -PIO2_HI - PIO2_LO;
        double hi, lo;
        if (ax < 0.4375)
        {
            if (ax < TWO_M27) return x;
            return x - x * AtanPoly(x);
        }
        double t;
        if (ax < 1.1875)
        {
            if (ax < 0.6875) { hi = ATAN_HALF_HI; lo = ATAN_HALF_LO; t = (2.0 * ax - 1.0) / (2.0 + ax); }
            else { hi = PIO4_HI; lo = PIO2_LO / 2; t = (ax - 1.0) / (ax + 1.0); }
        }
        else if (ax < 2.4375) { hi = ATAN_ONEHALF_HI; lo = ATAN_ONEHALF_LO; t = (ax - 1.5) / (1.0 + 1.5 * ax); }
        else { hi = PIO2_HI; lo = PIO2_LO; t = -1.0 / ax; }
        double z = hi - ((t * AtanPoly(t) - lo) - t);
        return x < 0 ? -z : z;
    }

    private static double AtanPoly(double x)
    {
        double z = x * x, w = z * z;
        double s1 = z * (AT0 + w * (AT2 + w * (AT4 + w * (AT6 + w * (AT8 + w * AT10)))));
        double s2 = w * (AT1 + w * (AT3 + w * (AT5 + w * (AT7 + w * AT9))));
        return s1 + s2;
    }

    public static double Atan2(double y, double x)
    {
        if (double.IsNaN(x) || double.IsNaN(y)) return x + y;
        if (x == 1.0) return Atan(y);
        bool yNeg = double.IsNegative(y), xNeg = double.IsNegative(x);
        int m = (yNeg ? 1 : 0) | (xNeg ? 2 : 0);
        if (y == 0) return m switch { 0 or 1 => y, 2 => PI_HI, _ => -PI_HI };
        if (x == 0) return yNeg ? -PIO2_HI : PIO2_HI;
        if (double.IsInfinity(x))
        {
            if (double.IsInfinity(y)) return m switch { 0 => PIO4_HI, 1 => -PIO4_HI, 2 => 3.0 * PIO4_HI, _ => -3.0 * PIO4_HI };
            return m switch { 0 => 0.0, 1 => -0.0, 2 => PI_HI, _ => -PI_HI };
        }
        if (double.IsInfinity(y)) return yNeg ? -PIO2_HI : PIO2_HI;
        int k = Exponent(y) - Exponent(x);
        double z;
        if (k > 60) { z = PIO2_HI + 0.5 * PI_LO; m &= 1; }
        else if (xNeg && k < -60) z = 0.0;
        else z = Atan(Math.Abs(y / x));
        return m switch { 0 => z, 1 => -z, 2 => PI_HI - (z - PI_LO), _ => (z - PI_LO) - PI_HI };
    }

    private const double PS0 = 1.66666666666666657415e-01, PS1 = -3.25565818622400915405e-01,
        PS2 = 2.01212532134862925881e-01, PS3 = -4.00555345006794114027e-02, PS4 = 7.91534994289814532176e-04,
        PS5 = 3.47933107596021167570e-05, QS1 = -2.40339491173441421878e+00, QS2 = 2.02094576023350569471e+00,
        QS3 = -6.88283971605453293030e-01, QS4 = 7.70381505559019352791e-02;

    /// <summary>asin(√t)/√t − 1 style rational R(t) = p/q of fdlibm's asin/acos.</summary>
    private static double AsinR(double t)
    {
        double p = t * (PS0 + t * (PS1 + t * (PS2 + t * (PS3 + t * (PS4 + t * PS5)))));
        double q = 1.0 + t * (QS1 + t * (QS2 + t * (QS3 + t * QS4)));
        return p / q;
    }

    /// <summary>x with its low 32 bits cleared (exact square when squared).</summary>
    private static double HighHalf(double x) =>
        BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) & unchecked((long)0xFFFFFFFF00000000UL));

    public static double Asin(double x)
    {
        double ax = Math.Abs(x);
        if (!(ax < 1.0))
        {
            if (ax == 1.0) return x * PIO2_HI + x * PIO2_LO;
            return double.NaN;
        }
        if (ax < 0.5)
        {
            if (ax < TWO_M27) return x;
            return x + x * AsinR(x * x);
        }
        double w = 1.0 - ax, t = w * 0.5, r = AsinR(t), s = Math.Sqrt(t), res;
        if (ax >= 0.975) res = PIO2_HI - (2.0 * (s + s * r) - PIO2_LO);
        else
        {
            double h = HighHalf(s), c = (t - h * h) / (s + h);
            double p = 2.0 * s * r - (PIO2_LO - 2.0 * c), q = PIO4_HI - 2.0 * h;
            res = PIO4_HI - (p - q);
        }
        return x < 0 ? -res : res;
    }

    public static double Acos(double x)
    {
        double ax = Math.Abs(x);
        if (!(ax < 1.0))
        {
            if (x == 1.0) return 0.0;
            if (x == -1.0) return PI_HI + 2.0 * PIO2_LO;
            return double.NaN;
        }
        if (ax < 0.5)
        {
            if (ax < TWO_M54) return PIO2_HI + PIO2_LO;
            return PIO2_HI - (x - (PIO2_LO - x * AsinR(x * x)));
        }
        if (x < 0)
        {
            double z = (1.0 + x) * 0.5, s = Math.Sqrt(z), w = AsinR(z) * s - PIO2_LO;
            return PI_HI - 2.0 * (s + w);
        }
        else
        {
            double z = (1.0 - x) * 0.5, s = Math.Sqrt(z), df = HighHalf(s), c = (z - df * df) / (s + df);
            double w = AsinR(z) * s + c;
            return 2.0 * (df + w);
        }
    }

    // ===================================================================================== exp and hyperbolics
    private const double P1 = 1.66666666666666019037e-01, P2 = -2.77777777770155933842e-03,
        P3 = 6.61375632143793436117e-05, P4 = -1.65339022054652515390e-06, P5 = 4.13813679705723846039e-08;

    public static double Exp(double x) => ExpDD(x, 0);

    /// <summary>e^(xh + xl) for a double-double argument (|xl| ≤ ulp(xh)), fdlibm's method. Error &lt; 1 ulp.</summary>
    private static double ExpDD(double xh, double xl)
    {
        if (double.IsNaN(xh)) return xh;
        if (xh > O_THRESHOLD) return double.PositiveInfinity;
        if (xh < U_THRESHOLD) return 0.0;
        if (Math.Abs(xh) < TWO_M28 && xl == 0) return 1.0 + xh;
        double fk = Math.Round(xh * INV_LN2);
        double hi = xh - fk * LN2_1, lo = fk * LN2_2 - xl;
        double r = hi - lo, t = r * r;
        double c = r - t * (P1 + t * (P2 + t * (P3 + t * (P4 + t * P5))));
        double y = 1.0 - ((lo - (r * c) / (2.0 - c)) - hi);
        return Pow2Scale(y, (int)fk);
    }

    /// <summary>e^x − 1 without cancellation near 0 (fdlibm's kernel with a k·ln 2 reduction). Error ≤ ~2 ulp.</summary>
    private static double ExpM1(double x)
    {
        if (double.IsNaN(x)) return x;
        if (x > O_THRESHOLD) return double.PositiveInfinity;
        if (x < -38.0) return -1.0;
        double ax = Math.Abs(x);
        if (ax < TWO_M54) return x;
        double fk = ax <= 0.5 * LN2_HI ? 0.0 : Math.Round(x * INV_LN2);
        double hi = x - fk * LN2_1, lo = fk * LN2_2;
        double r = hi - lo, corr = (hi - r) - lo, t = r * r;
        double c = r - t * (P1 + t * (P2 + t * (P3 + t * (P4 + t * P5))));
        double em = r + (r * c) / (2.0 - c);
        em += corr * (1.0 + em);
        int k = (int)fk;
        if (k == 0) return em;
        if (k > 56) return Pow2Scale(1.0 + em, k);
        double twoK = Pow2Scale(1.0, k);
        return (twoK - 1.0) + em * twoK;
    }

    public static double Sinh(double x)
    {
        if (!double.IsFinite(x)) return x;
        double h = x < 0 ? -0.5 : 0.5, ax = Math.Abs(x);
        if (ax < 22)
        {
            if (ax < TWO_M28) return x;
            double t = ExpM1(ax);
            if (ax < 1) return h * (2.0 * t - t * t / (t + 1.0));
            return h * (t + t / (t + 1.0));
        }
        if (ax < O_THRESHOLD) return h * Exp(ax);
        if (ax <= 710.4758600739439) { double w = Exp(0.5 * ax), t = h * w; return t * w; }
        return x * double.PositiveInfinity;
    }

    public static double Cosh(double x)
    {
        if (double.IsNaN(x)) return x;
        double ax = Math.Abs(x);
        if (ax < 0.5 * LN2_HI)
        {
            if (ax < TWO_M54) return 1.0;
            double t = ExpM1(ax), w = 1.0 + t;
            return 1.0 + (t * t) / (w + w);
        }
        if (ax < 22) { double t = Exp(ax); return 0.5 * t + 0.5 / t; }
        if (ax < O_THRESHOLD) return 0.5 * Exp(ax);
        if (ax <= 710.4758600739439) { double w = Exp(0.5 * ax), t = 0.5 * w; return t * w; }
        return double.PositiveInfinity;
    }

    public static double Tanh(double x)
    {
        if (double.IsNaN(x)) return x;
        double ax = Math.Abs(x), z;
        if (ax < 22)
        {
            if (ax < TWO_M54) return x;
            if (ax >= 1) { double t = ExpM1(2.0 * ax); z = 1.0 - 2.0 / (t + 2.0); }
            else { double t = ExpM1(-2.0 * ax); z = -t / (t + 2.0); }
        }
        else z = 1.0;
        return x < 0 ? -z : z;
    }

    public static double Asinh(double x)
    {
        if (!double.IsFinite(x)) return x;
        double ax = Math.Abs(x), w;
        if (ax < TWO_M28) return x;
        if (ax > TWO_28) { LogDD(ax, out double h, out double l); DdAdd(h, l, LN2_HI, LN2_LO, out w, out _); }
        else if (ax > 2.0) w = Log(2.0 * ax + 1.0 / (Math.Sqrt(x * x + 1.0) + ax));
        else { double t = x * x; w = Log1p(ax + t / (1.0 + Math.Sqrt(1.0 + t))); }
        return x < 0 ? -w : w;
    }

    public static double Acosh(double x)
    {
        if (double.IsNaN(x) || x < 1.0) return double.NaN;
        if (x == 1.0) return 0.0;
        double h, l;
        if (x >= TWO_28)
        {
            if (double.IsInfinity(x)) return x;
            LogDD(x, out h, out l);
            DdAdd(h, l, LN2_HI, LN2_LO, out h, out _);
            return h;
        }
        // ln(x + √(x²−1)) in double-double: x² − 1 is exact as p + e − 1, so no cancellation near 1.
        TwoProd(x, x, out double p, out double pe);
        TwoSum(p, -1.0, out double s, out double se);
        FastTwoSum(s, se + pe, out s, out se);
        double r = Math.Sqrt(s);
        TwoProd(r, r, out double rr, out double rre);
        FastTwoSum(r, (((s - rr) - rre) + se) / (2.0 * r), out double qh, out double ql);
        TwoSum(x, qh, out h, out l);
        LogOfDD(h, l + ql, out h, out _);
        return h;
    }

    public static double Atanh(double x)
    {
        double ax = Math.Abs(x);
        if (double.IsNaN(x) || ax > 1.0) return double.NaN;
        if (ax == 1.0) return x / 0.0;
        if (ax < TWO_M28) return x;
        // ½·(ln(1+x) − ln(1−x)), both logs of exact double-double sums.
        TwoSum(1.0, ax, out double uh, out double ul);
        LogOfDD(uh, ul, out double ah, out double al);
        TwoSum(1.0, -ax, out uh, out ul);
        LogOfDD(uh, ul, out double bh, out double bl);
        DdAdd(ah, al, -bh, -bl, out double t, out _);
        t *= 0.5;
        return x < 0 ? -t : t;
    }

    // ===================================================================================== log, pow, cbrt, hypot
    public static double Log(double x)
    {
        if (double.IsNaN(x) || x < 0) return double.NaN;
        if (x == 0) return double.NegativeInfinity;
        if (double.IsPositiveInfinity(x)) return x;
        LogDD(x, out double h, out _);
        return h;
    }

    public static double Log2(double x)
    {
        if (double.IsNaN(x) || x < 0) return double.NaN;
        if (x == 0) return double.NegativeInfinity;
        if (double.IsPositiveInfinity(x)) return x;
        LogDD(x, out double h, out double l);
        DdMul(h, l, INV_LN2_HI, INV_LN2_LO, out double r, out _);
        return r;
    }

    public static double Log10(double x)
    {
        if (double.IsNaN(x) || x < 0) return double.NaN;
        if (x == 0) return double.NegativeInfinity;
        if (double.IsPositiveInfinity(x)) return x;
        LogDD(x, out double h, out double l);
        DdMul(h, l, INV_LN10_HI, INV_LN10_LO, out double r, out _);
        return r;
    }

    /// <summary>ln(1 + x) as ln(u) + (correction) with u = 1 + x held exactly as a double-double.</summary>
    private static double Log1p(double x)
    {
        if (double.IsNaN(x) || x < -1.0) return double.NaN;
        if (x == -1.0) return double.NegativeInfinity;
        if (double.IsPositiveInfinity(x)) return x;
        if (Math.Abs(x) < TWO_M54) return x;
        TwoSum(1.0, x, out double uh, out double ul);
        LogOfDD(uh, ul, out double r, out _);
        return r;
    }

    /// <summary>ln(h + l) for a double-double h + l (h &gt; 0, |l| ≤ ulp(h)): ln h + l/h.</summary>
    private static void LogOfDD(double h, double l, out double rh, out double rl)
    {
        LogDD(h, out double a, out double b);
        FastTwoSum(a, b + l / h, out rh, out rl);
    }

    /// <summary>
    /// ln x for finite x &gt; 0 as a double-double (relative error ~2^-70): x = 2^k·m with m in [√2/2, √2),
    /// s = (m−1)/(m+1), ln m = 2·atanh(s) = 2s + 2s³/3 + 2s⁵/5 + … with the first three terms in double-double.
    /// </summary>
    private static void LogDD(double x, out double hi, out double lo)
    {
        int k = 0;
        if (x < MIN_NORMAL) { x *= TWO_54; k = -54; }
        long bits = BitConverter.DoubleToInt64Bits(x);
        k += (int)(bits >> 52) - 1023;
        long mant = bits & 0xFFFFFFFFFFFFFL;
        double m;
        if (mant >= 0x6A09E667F3BCDL) { m = BitConverter.Int64BitsToDouble(mant | 0x3FE0000000000000L); k += 1; }
        else m = BitConverter.Int64BitsToDouble(mant | 0x3FF0000000000000L);
        double f = m - 1.0;                                    // exact (Sterbenz)
        double d = 2.0 + f, de = (2.0 - d) + f;               // 2 + f exactly, as d + de
        double sh = f / d;
        TwoProd(sh, d, out double p, out double pe);
        double sl = (((f - p) - pe) - sh * de) / d;            // s = sh + sl
        DdMul(sh, sl, sh, sl, out double s2h, out double s2l);
        DdMul(s2h, s2l, sh, sl, out double s3h, out double s3l);
        DdMul(s3h, s3l, s2h, s2l, out double s5h, out double s5l);
        double z = sh * sh;
        double rest = s5h * z * (2.0 / 7 + z * (2.0 / 9 + z * (2.0 / 11 + z * (2.0 / 13 + z * (2.0 / 15 + z * (2.0 / 17
            + z * (2.0 / 19 + z * (2.0 / 21 + z * (2.0 / 23 + z * (2.0 / 25 + z * (2.0 / 27)))))))))));
        DdMul(s5h, s5l, TWO_FIFTHS_HI, TWO_FIFTHS_LO, out double t5h, out double t5l);
        DdAdd(t5h, t5l, rest, 0, out double ah, out double al);
        DdMul(s3h, s3l, TWO_THIRDS_HI, TWO_THIRDS_LO, out double t3h, out double t3l);
        DdAdd(t3h, t3l, ah, al, out ah, out al);
        DdAdd(2.0 * sh, 2.0 * sl, ah, al, out ah, out al);    // ln m
        if (k == 0) { hi = ah; lo = al; return; }
        TwoProd(k, LN2_HI, out double kh, out double kl);
        kl += k * LN2_LO;
        DdAdd(kh, kl, ah, al, out hi, out lo);
    }

    public static double Pow(double x, double y)
    {
        if (y == 0 || x == 1.0) return 1.0;
        if (double.IsNaN(x) || double.IsNaN(y)) return double.NaN;
        double ax = Math.Abs(x);
        if (double.IsInfinity(y))
        {
            if (ax == 1.0) return 1.0;
            return (ax > 1.0) == (y > 0) ? double.PositiveInfinity : 0.0;
        }
        bool yInt = Math.Floor(y) == y;
        bool yOdd = yInt && Math.Abs(y) < 9007199254740992.0 && ((long)y & 1) != 0;
        if (x == 0)
        {
            if (y < 0) return yOdd ? 1.0 / x : double.PositiveInfinity;
            return yOdd ? x : 0.0;
        }
        if (double.IsInfinity(x))
        {
            if (x > 0) return y < 0 ? 0.0 : double.PositiveInfinity;
            if (y < 0) return yOdd ? -0.0 : 0.0;
            return yOdd ? double.NegativeInfinity : double.PositiveInfinity;
        }
        double sign = 1.0;
        if (x < 0)
        {
            if (!yInt) return double.NaN;
            if (yOdd) sign = -1.0;
        }
        if (y == 1.0) return x;
        if (y == 2.0) return x * x;
        if (y == -1.0) return 1.0 / x;
        if (y == 0.5) return Math.Sqrt(x);                     // x > 0 here
        if (Math.Abs(y) > 18446744073709551616.0)              // |y| > 2^64 and x ≠ ±1: |y·ln|x|| > 2^11
            return ax == 1.0 ? 1.0 : (ax > 1.0) == (y > 0) ? double.PositiveInfinity : 0.0;
        if (yInt && Math.Abs(y) <= 1024 && Math.Abs(y) * (Math.Abs(Exponent(ax) - 1023) + 1) < 900)
            return sign * PowInt(ax, (int)y);
        LogDD(ax, out double lh, out double ll);
        TwoProd(y, lh, out double ph, out double pl);
        pl += y * ll;
        FastTwoSum(ph, pl, out double zh, out double zl);
        return sign * ExpDD(zh, zl);
    }

    /// <summary>x^n by squaring in double-double (exact results come out exact); |x^n| within 2^±900.</summary>
    private static double PowInt(double x, int n)
    {
        uint e = (uint)Math.Abs(n);
        double rh = 1.0, rl = 0.0, bh = x, bl = 0.0;
        while (true)
        {
            if ((e & 1) != 0) DdMul(rh, rl, bh, bl, out rh, out rl);
            e >>= 1;
            if (e == 0) break;
            DdMul(bh, bl, bh, bl, out bh, out bl);
        }
        if (n > 0) return rh;
        double q = 1.0 / rh;
        TwoProd(q, rh, out double p, out double pe);
        double q2 = (((1.0 - p) - pe) - q * rl) / rh;
        return q + q2;
    }

    public static double Cbrt(double x)
    {
        if (!double.IsFinite(x) || x == 0) return x + x;
        double ax = Math.Abs(x), t;
        // ~5-bit first guess from the exponent bits (fdlibm), then two Halley steps (~45 bits), round to 22 bits so
        // t·t is exact, and one Newton step in fdlibm's form: error < 0.67 ulp.
        if (ax < MIN_NORMAL)
        {
            double s = ax * TWO_54;
            int hw = (int)(BitConverter.DoubleToInt64Bits(s) >> 32);
            t = BitConverter.Int64BitsToDouble((long)(hw / 3 + 696219795) << 32);
        }
        else
        {
            int hw = (int)(BitConverter.DoubleToInt64Bits(ax) >> 32);
            t = BitConverter.Int64BitsToDouble((long)(hw / 3 + 715094163) << 32);
        }
        for (int i = 0; i < 2; i++) { double q = (t * t) * (t / ax); t *= (q + 2.0) / (2.0 * q + 1.0); } // q = t³/x, no overflow
        t = BitConverter.Int64BitsToDouble((BitConverter.DoubleToInt64Bits(t) + 0x80000000L) & unchecked((long)0xFFFFFFFFC0000000UL));
        double sq = t * t, r = ax / sq, w = t + t;
        r = (r - t) / (w + r);
        t = t + t * r;
        return x < 0 ? -t : t;
    }

    public static double Hypot(double x, double y)
    {
        if (double.IsInfinity(x) || double.IsInfinity(y)) return double.PositiveInfinity;
        if (double.IsNaN(x) || double.IsNaN(y)) return double.NaN;
        double a = Math.Abs(x), b = Math.Abs(y);
        if (a < b) (a, b) = (b, a);
        if (b == 0) return a;
        if (Exponent(a) - Exponent(b) > 60) return a + b;
        double scale = 1.0;
        if (a > Pow2Bits(500)) { a *= Pow2Bits(-600); b *= Pow2Bits(-600); scale = Pow2Bits(600); }
        else if (b < Pow2Bits(-500)) { a *= Pow2Bits(600); b *= Pow2Bits(600); scale = Pow2Bits(-600); }
        TwoProd(a, a, out double p1, out double e1);
        TwoProd(b, b, out double p2, out double e2);
        TwoSum(p1, p2, out double s, out double se);
        se += e1 + e2;
        double r = Math.Sqrt(s);
        TwoProd(r, r, out double rr, out double rre);
        r += (((s - rr) - rre) + se) / (2.0 * r);
        return r * scale;
    }

    // ===================================================================================== exact helpers
    /// <summary>Biased exponent field (0 for zero and subnormals).</summary>
    private static int Exponent(double x) => (int)((BitConverter.DoubleToInt64Bits(x) >> 52) & 0x7FF);

    /// <summary>2^k for k in [-1022, 1023] (built from its bits, so exact).</summary>
    private static double Pow2Bits(int k) => BitConverter.Int64BitsToDouble((long)(k + 1023) << 52);

    /// <summary>y·2^k with one rounding (exact unless the result is subnormal or overflows).</summary>
    private static double Pow2Scale(double y, int k)
    {
        if (k > 1023) { y *= Pow2Bits(1023); k = Math.Min(k - 1023, 1023); }
        else if (k < -1022) return y * Pow2Bits(Math.Max(k, -1120) + 100) * Pow2Bits(-100);
        return y * Pow2Bits(k);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void TwoSum(double a, double b, out double s, out double e)
    {
        s = a + b;
        double bb = s - a;
        e = (a - (s - bb)) + (b - bb);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void FastTwoSum(double a, double b, out double s, out double e)
    {
        s = a + b;
        e = b - (s - a);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Split(double a, out double hi, out double lo)
    {
        double t = 134217729.0 * a;                            // 2^27 + 1 (Dekker)
        hi = t - (t - a);
        lo = a - hi;
    }

    /// <summary>a·b = p + e exactly (Dekker; no FMA so it is the same everywhere). |a|, |b| &lt; 2^996.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void TwoProd(double a, double b, out double p, out double e)
    {
        p = a * b;
        Split(a, out double ah, out double al);
        Split(b, out double bh, out double bl);
        e = ((ah * bh - p) + ah * bl + al * bh) + al * bl;
    }

    private static void DdMul(double ah, double al, double bh, double bl, out double h, out double l)
    {
        TwoProd(ah, bh, out double p, out double e);
        e += ah * bl + al * bh;
        FastTwoSum(p, e, out h, out l);
    }

    private static void DdAdd(double ah, double al, double bh, double bl, out double h, out double l)
    {
        TwoSum(ah, bh, out double s, out double e);
        e += al + bl;
        FastTwoSum(s, e, out h, out l);
    }
}
