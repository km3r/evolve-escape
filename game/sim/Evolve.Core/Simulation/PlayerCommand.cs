namespace Evolve.Core.Simulation;

/// <summary>
/// One player slot's input for one tick. Devices, bots and replays all produce these;
/// the sim never reads devices. (M0 Issue 4 extends this into the full command log.)
/// </summary>
public readonly record struct PlayerCommand(float MoveX, float MoveY, float AimX, float AimY, uint Buttons)
{
    public static readonly PlayerCommand None = default;
}
