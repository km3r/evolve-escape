using System;

namespace Evolve.Core.Simulation;

/// <summary>FNV-1a helpers for state hashes (replays, determinism checks).</summary>
internal static class StateHash
{
    public const ulong Seed = 14695981039346656037UL;

    public static void Mix(ref ulong h, int v)
    {
        unchecked
        {
            h ^= (uint)v;
            h *= 1099511628211UL;
        }
    }

    public static void Mix(ref ulong h, float f) => Mix(ref h, BitConverter.SingleToInt32Bits(f));

    public static void Mix(ref ulong h, bool b) => Mix(ref h, b ? 1 : 0);

    public static void Mix(ref ulong h, string s)
    {
        Mix(ref h, s.Length);
        foreach (char c in s) Mix(ref h, c);
    }

    public static void Mix64(ref ulong h, ulong v)
    {
        Mix(ref h, (int)(v & 0xFFFFFFFFUL));
        Mix(ref h, (int)(v >> 32));
    }
}
