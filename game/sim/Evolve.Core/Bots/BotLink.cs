using System;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>Fights with linked bosses: what a person does about the kill window. Nothing here runs in a fight with one boss.</summary>
internal static class BotLink
{
    /// <summary>An add this close still comes first.</summary>
    private const float Crowded = 2.5f;

    /// <summary>
    /// A fight with shared stages: hit the part whose claw holds a teammate, then the one that lies open, then the nearest part
    /// that still has something to lose in this stage.
    /// </summary>
    public static bool Part(World world, float px, float py, ref float best, ref float ex, ref float ey)
    {
        if (world.BossLink?.Stage is not BossStageView stage || best < Crowded * Crowded) return false;
        float top = float.MaxValue, at = 0f;
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || e.Under || !world.InBossGroup(e.Id)) continue;
            bool holds = false;
            for (int p = 0; p < SimConstants.MaxPlayers; p++) holds |= world.Leash(p) is PlayerLeash l && l.EnemyId == e.Id;
            if (!holds && System.Array.IndexOf(stage.Targets, e.Id) < 0) continue;
            float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy, score = SimMath.Sqrt(d2) - (holds ? 14f : 0f) - (e.Id == stage.OpenPart ? 10f : 0f);
            if (score < top) (top, at, ex, ey) = (score, d2, e.X, e.Y);
        }
        if (top == float.MaxValue) return false;
        best = at;
        return true;
    }

    /// <summary>On a leash: a person dashes once they have seen it (half a second), if they use their dash at all.</summary>
    public static void OffTheLeash(World world, int p, Span<PlayerCommand> commands, BotProfile prof)
    {
        if (world.Leash(p) is not PlayerLeash l || !world.InBossGroup(l.EnemyId) || !prof.IsPerfect && prof.DashChance <= 0f && prof.DashOutChance <= 0f) return;
        if (l.Until - world.Tick > 120 || world.DashCooldown(p) > 0 || world.FindEnemy(l.EnemyId) is not EnemyState e) return;
        (float px, float py) = world.Position(p);
        float dx = px - e.X, dy = py - e.Y, d = MathF.Max(1e-3f, SimMath.Sqrt(dx * dx + dy * dy));
        PlayerCommand c = commands[p];
        commands[p] = new PlayerCommand(dx / d, dy / d, c.AimX, c.AimY, c.Buttons | (uint)Input.CommandButtons.Dash);
    }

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
