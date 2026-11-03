using System.Diagnostics;

namespace Evolve.Sim
{
    public enum SimPhase
    {
        FlowField,
        Players,
        Enemies,
        HashBuild,
        Contacts,
        Projectiles,
        Spawning,
        Count,
    }

    /// <summary>Accumulates time spent in each phase of <see cref="World.Step"/>. Off by default.</summary>
    public sealed class SimProfile
    {
        public bool Enabled;
        public readonly long[] Elapsed = new long[(int)SimPhase.Count];
        public long Steps;

        public void Reset()
        {
            for (int i = 0; i < Elapsed.Length; i++) Elapsed[i] = 0;
            Steps = 0;
        }

        /// <summary>Average milliseconds per step for one phase.</summary>
        public double AverageMs(SimPhase phase)
        {
            if (Steps == 0) return 0;
            return Elapsed[(int)phase] * 1000.0 / Stopwatch.Frequency / Steps;
        }

        internal long Mark(SimPhase phase, long since)
        {
            long now = Stopwatch.GetTimestamp();
            Elapsed[(int)phase] += now - since;
            return now;
        }
    }
}
