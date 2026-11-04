using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// What bots do in a break (M2 Issue 2: ready up). Issue 16 adds pick and shop policies here. Actions go through the
/// session, so bot breaks are recorded and replay like a human's.
/// </summary>
public static class BotBreak
{
    /// <summary>Act for every active slot in <paramref name="slotMask"/> that isn't ready yet.</summary>
    public static void Act(RunSession session, int slotMask = 0b1111)
    {
        World w = session.World;
        if (!w.InBreak) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if ((slotMask & (1 << p)) == 0 || !w.IsActive(p) || w.IsReady(p)) continue;
            // Take every pick on offer (the first card for now; Issue 16 adds real policies), then ready up.
            for (int guard = 0; guard < 64 && w.CurrentOffer(p) is PickOffer offer && offer.Kind == PickKind.Stat; guard++)
                if (!session.Act(new BreakCommand(p, "action/pick", Index: 0)).Ok) break;
            session.Act(new BreakCommand(p, "action/ready"));
        }
    }
}
