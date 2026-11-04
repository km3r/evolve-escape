namespace Evolve.Core.Simulation;

/// <summary>
/// PCG32 random number generator: small, fast, identical on every runtime. Ported from the spike.
/// A mutable struct: keep it in a field and call methods on the field.
/// </summary>
public struct Pcg32
{
    private ulong _state;
    private readonly ulong _inc;

    public Pcg32(ulong seed, ulong stream)
    {
        _state = 0;
        _inc = (stream << 1) | 1UL;
        NextUInt();
        _state += seed;
        NextUInt();
    }

    public readonly ulong State => _state;

    public uint NextUInt()
    {
        unchecked
        {
            ulong old = _state;
            _state = old * 6364136223846793005UL + _inc;
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
        }
    }

    /// <summary>Uniform float in [0, 1).</summary>
    public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

    public float Range(float min, float max) => min + (max - min) * NextFloat();

    /// <summary>Uniform int in [0, maxExclusive).</summary>
    public int NextInt(int maxExclusive) => (int)(((ulong)NextUInt() * (ulong)maxExclusive) >> 32);
}
