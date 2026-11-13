using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>Biome 1 runs open with the prep break (Q-110): everyone readies (recorded), and wave 1 starts.</summary>
internal static class PrepBreakHelper
{
    public static RunSession SkipPrep(this RunSession s)
    {
        if (!s.World.IsPrepBreak) return s;
        for (int p = 0; p < s.World.Setup.PlayerCount; p++) s.Act(new BreakCommand(p, "action/ready"));
        s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        return s;
    }
}
