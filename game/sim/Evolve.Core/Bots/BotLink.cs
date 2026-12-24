using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>Fights with linked bosses: what a person does about the kill window. Nothing here runs in a fight with one boss.</summary>
internal static class BotLink
{
    /// <summary>An add this close still comes first.</summary>
    private const float Crowded = 2.5f;

    /// <summary>While the window runs, go for the boss that's left (the nearest of them) instead of the nearest enemy.</summary>
    public static bool LastOne(World world, float px, float py, ref float best, ref float ex, ref float ey)
    {
        if (world.BossLink is not { WindowLeft: > 0 } || best < Crowded * Crowded) return false;
        float near = float.MaxValue;
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || !world.InBossGroup(e.Id)) continue;
            float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
            if (d2 < near) (near, ex, ey) = (d2, e.X, e.Y);
        }
        if (near < float.MaxValue) best = near;
        return near < float.MaxValue;
    }
}
