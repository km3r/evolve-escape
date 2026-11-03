namespace Evolve.Sim
{
    public enum SimEventType : byte
    {
        /// <summary>A = owner player, B = enemy id. X/Y = hit position.</summary>
        Hit,
        /// <summary>A = owner player (kill credit), B = enemy id. X/Y = position.</summary>
        Kill,
        /// <summary>A = player.</summary>
        PlayerHurt,
        /// <summary>A = player. The player is out until the wave ends (Q-011).</summary>
        PlayerOut,
        /// <summary>A = player. Back at wave end with full HP.</summary>
        PlayerReturned,
        /// <summary>A = index of the wave that just ended.</summary>
        WaveEnded,
        /// <summary>Every active player is out at once. The run is over.</summary>
        Wipe,
    }

    /// <summary>Something that happened this tick. Engines turn events into VFX, sound and UI.</summary>
    public struct SimEvent
    {
        public SimEventType Type;
        public int A;
        public int B;
        public float X;
        public float Y;

        public SimEvent(SimEventType type, int a, int b, float x, float y)
        {
            Type = type; A = a; B = b; X = x; Y = y;
        }
    }
}
