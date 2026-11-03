namespace Evolve.Core.Simulation;

/// <summary>Fixed simulation constants. Everything tunable lives in content data instead (ADR-0003).</summary>
public static class SimConstants
{
    /// <summary>Gameplay ticks per second. The client renders at any rate and interpolates.</summary>
    public const int TickRate = 60;

    /// <summary>Seconds per tick.</summary>
    public const float TickSeconds = 1f / TickRate;

    /// <summary>Player slots. The sim always has four, filled by people or bots (PRD: four slots from M0).</summary>
    public const int MaxPlayers = 4;
}
