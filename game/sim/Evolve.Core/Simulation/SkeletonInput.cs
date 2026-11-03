namespace Evolve.Core.Simulation;

/// <summary>
/// The walking skeleton's hard-coded input (M0 Issue 2): player 1 walks right for 2 s, then left for 2 s, forever.
/// Shared by the test, the headless runner and the Godot client so all three run the same thing.
/// Replaced by the input router (Issue 5) and bots (Issue 11).
/// </summary>
public static class SkeletonInput
{
    private const int HalfCycleTicks = 2 * SimConstants.TickRate;

    public static void Fill(int tick, PlayerCommand[] commands)
    {
        for (int i = 0; i < commands.Length; i++) commands[i] = PlayerCommand.None;
        bool right = (tick / HalfCycleTicks) % 2 == 0;
        commands[0] = new PlayerCommand(right ? 1f : -1f, 0f, 0f, 0f, 0u);
    }
}
