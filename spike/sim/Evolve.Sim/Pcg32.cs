namespace Evolve.Sim
{
    /// <summary>
    /// PCG32 random number generator (O'Neill). Small, fast, and identical on every runtime,
    /// so a seed + inputs always replays the same run. Use one instance per system (spawns, combat, ...).
    /// It is a mutable struct: keep it in a field and call methods on the field directly.
    /// </summary>
    public struct Pcg32
    {
        private ulong _state;
        private readonly ulong _inc;

        public Pcg32(ulong seed, ulong stream)
        {
            _state = 0UL;
            _inc = (stream << 1) | 1UL;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        public ulong State => _state;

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
        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        /// <summary>Uniform float in [min, max).</summary>
        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        /// <summary>Uniform int in [0, maxExclusive). maxExclusive must be positive.</summary>
        public int NextInt(int maxExclusive)
        {
            return (int)(((ulong)NextUInt() * (ulong)maxExclusive) >> 32);
        }
    }
}
