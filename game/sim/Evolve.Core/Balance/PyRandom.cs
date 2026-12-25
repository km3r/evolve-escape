using System;
using System.Collections.Generic;

namespace Evolve.Core.Balance;

/// <summary>
/// CPython's <c>random.Random</c> (MT19937, <c>init_by_array</c> seeding) for the balance models only, so a model ported
/// from Python reproduces the Python numbers draw for draw (N1 Issue 14: <c>odds</c> vs the retired
/// <c>shop_odds_model.py</c>). Never used by the sim: the sim's randomness is <see cref="Simulation.Pcg32"/> streams.
/// </summary>
public sealed class PyRandom
{
    private const int N = 624, M = 397;
    private readonly uint[] _mt = new uint[N];
    private int _i;

    /// <summary><c>random.Random(seed)</c> for a non-negative seed below 2^64.</summary>
    public PyRandom(ulong seed)
    {
        uint lo = (uint)seed, hi = (uint)(seed >> 32);
        InitByArray(hi != 0 ? [lo, hi] : [lo]);
    }

    private void InitGenrand(uint s)
    {
        _mt[0] = s;
        for (int i = 1; i < N; i++) _mt[i] = 1812433253u * (_mt[i - 1] ^ (_mt[i - 1] >> 30)) + (uint)i;
        _i = N;
    }

    private void InitByArray(uint[] key)
    {
        InitGenrand(19650218u);
        int i = 1, j = 0;
        for (int k = Math.Max(N, key.Length); k > 0; k--)
        {
            _mt[i] = (_mt[i] ^ ((_mt[i - 1] ^ (_mt[i - 1] >> 30)) * 1664525u)) + key[j] + (uint)j;
            i++;
            j++;
            if (i >= N) { _mt[0] = _mt[N - 1]; i = 1; }
            if (j >= key.Length) j = 0;
        }
        for (int k = N - 1; k > 0; k--)
        {
            _mt[i] = (_mt[i] ^ ((_mt[i - 1] ^ (_mt[i - 1] >> 30)) * 1566083941u)) - (uint)i;
            i++;
            if (i >= N) { _mt[0] = _mt[N - 1]; i = 1; }
        }
        _mt[0] = 0x80000000u;
    }

    private uint NextUInt32()
    {
        if (_i >= N)
        {
            int kk;
            uint y;
            for (kk = 0; kk < N - M; kk++)
            {
                y = (_mt[kk] & 0x80000000u) | (_mt[kk + 1] & 0x7fffffffu);
                _mt[kk] = _mt[kk + M] ^ (y >> 1) ^ ((y & 1u) * 0x9908b0dfu);
            }
            for (; kk < N - 1; kk++)
            {
                y = (_mt[kk] & 0x80000000u) | (_mt[kk + 1] & 0x7fffffffu);
                _mt[kk] = _mt[kk + (M - N)] ^ (y >> 1) ^ ((y & 1u) * 0x9908b0dfu);
            }
            y = (_mt[N - 1] & 0x80000000u) | (_mt[0] & 0x7fffffffu);
            _mt[N - 1] = _mt[M - 1] ^ (y >> 1) ^ ((y & 1u) * 0x9908b0dfu);
            _i = 0;
        }
        uint x = _mt[_i++];
        x ^= x >> 11;
        x ^= (x << 7) & 0x9d2c5680u;
        x ^= (x << 15) & 0xefc60000u;
        x ^= x >> 18;
        return x;
    }

    /// <summary><c>random()</c>: a double in [0, 1) with 53 random bits.</summary>
    public double Random()
    {
        uint a = NextUInt32() >> 5, b = NextUInt32() >> 6;
        return (a * 67108864.0 + b) * (1.0 / 9007199254740992.0);
    }

    /// <summary><c>randrange(n)</c> (<c>_randbelow_with_getrandbits</c>): uniform in [0, n), n ≥ 1.</summary>
    public int RandBelow(int n)
    {
        if (n <= 0) throw new ArgumentOutOfRangeException(nameof(n), "empty range for randrange()");
        int k = 32 - System.Numerics.BitOperations.LeadingZeroCount((uint)n); // n.bit_length()
        uint r = NextUInt32() >> (32 - k);
        while (r >= (uint)n) r = NextUInt32() >> (32 - k);
        return (int)r;
    }

    /// <summary><c>shuffle(x)</c>.</summary>
    public void Shuffle<T>(IList<T> x)
    {
        for (int i = x.Count - 1; i > 0; i--)
        {
            int j = RandBelow(i + 1);
            (x[i], x[j]) = (x[j], x[i]);
        }
    }

    /// <summary>
    /// Python 3.12+ <c>sum()</c> over floats: the first term is added plainly, the rest with Neumaier compensation
    /// (so a model's weighted draws match the Python total to the last bit).
    /// </summary>
    public static double Sum(IEnumerable<double> values)
    {
        double f = 0.0, c = 0.0;
        bool first = true;
        foreach (double x in values)
        {
            if (first) { f = x; first = false; continue; }
            double t = f + x;
            if (Math.Abs(f) >= Math.Abs(x)) c += (f - t) + x;
            else c += (x - t) + f;
            f = t;
        }
        if (c != 0.0 && double.IsFinite(c)) f += c;
        return f;
    }
}
