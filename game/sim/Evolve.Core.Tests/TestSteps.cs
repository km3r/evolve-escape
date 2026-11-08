using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// Bounded stepping (QA review): a wait that can't be met fails with a message instead of looping until the test host
/// runs out of memory (a wave that ends early stops its clock, so "until the clock reaches X" never returns).
/// </summary>
internal static class TestSteps
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    public static void Until(RunSession s, Func<bool> done, int maxTicks, string what) => Until(() => s.Step(Idle), done, maxTicks, what);

    public static void Until(World w, Func<bool> done, int maxTicks, string what) => Until(() => w.Step(Idle), done, maxTicks, what);

    public static void Until(Action step, Func<bool> done, int maxTicks, string what)
    {
        for (int t = 0; t < maxTicks && !done(); t++) step();
        Assert.True(done(), $"gave up after {maxTicks} ticks waiting for: {what}");
    }
}
