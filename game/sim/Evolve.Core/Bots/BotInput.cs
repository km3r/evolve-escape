using System.Collections.Generic;
using System;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// Placeholder bots (M0 Issue 11): each bot walks toward the nearest enemy until it is in weapon range, keeps its
/// distance, and strafes around it. A pure function of the world state, so bot runs are deterministic and replayable.
/// Smarter bots (dodging telegraphs, picking upgrades) come with the systems they need.
/// </summary>
public static class BotInput
{
    /// <summary>Write bot commands into <paramref name="commands"/> for every active slot in <paramref name="slotMask"/>.</summary>
    public static void Fill(World world, Span<PlayerCommand> commands, int slotMask = 0b1111)
    {
        ReadOnlySpan<EnemyState> enemies = world.Enemies;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if ((slotMask & (1 << p)) == 0) continue;
            commands[p] = default;
            if (!world.IsActive(p) || world.IsOut(p)) continue;

            (float px, float py) = world.Position(p);
            float best = float.MaxValue, ex = 0f, ey = 0f;
            foreach (EnemyState e in enemies)
            {
                if (e.Shelled) continue; // a closed shell (the Lockdown AI's core) can't be hurt
                float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
                if (d2 < best)
                {
                    best = d2;
                    ex = e.X;
                    ey = e.Y;
                }
            }
            if (best == float.MaxValue)
            {
                // Nothing to fight: drift back toward the middle.
                commands[p] = Toward(-px, -py, 0.5f);
                continue;
            }

            // Keep the longest-reaching weapon in range; the others fire when enemies come closer.
            float range = 4f;
            for (int w = 0; w < world.WeaponCount(p); w++) range = MathF.Max(range, world.Content.Weapon(world.WeaponId(p, w)).Stats.Range);
            float d = MathF.Sqrt(best);
            float tx = (ex - px) / MathF.Max(d, 1e-4f), ty = (ey - py) / MathF.Max(d, 1e-4f);
            float side = p % 2 == 0 ? 1f : -1f;
            // Aim at the nearest enemy when it's in reach and in the clear, so aimed weapons get hand-aimed shots.
            bool canAim = d <= range && world.Arena.ShotClear(px, py, ex, ey);
            float aimX = canAim ? tx : 0f, aimY = canAim ? ty : 0f;
            if (d > range * 0.75f || !world.Arena.ShotClear(px, py, ex, ey))
            {
                // Walk around walls toward the nearest enemy; straight at it when the path says we're there.
                (float fx, float fy) = world.PathToNearestEnemy(px, py);
                commands[p] = fx == 0f && fy == 0f ? new PlayerCommand(tx, ty, aimX, aimY, 0u) : new PlayerCommand(fx, fy, aimX, aimY, 0u);
            }
            else if (d < range * 0.35f) commands[p] = new PlayerCommand(-tx, -ty, aimX, aimY, 0u);
            else commands[p] = new PlayerCommand(-ty * side, tx * side, aimX, aimY, 0u); // strafe
            HoldZone(world, p, px, py, commands);
            PushObjectives(world, p, px, py, range, commands);
            AimAtObjective(world, p, px, py, commands);
            DodgeBeams(world, p, px, py, commands);
        }
    }

    /// <summary>
    /// Boss beams (the Warden's sweep, the Lockdown AI's laser; warden-unit.md: "dash across the beam"): when a live beam
    /// from a boss passes within reach, dash across it (perpendicular), so the dash i-frames carry the bot through.
    /// </summary>
    private static void DodgeBeams(World world, int p, float px, float py, Span<PlayerCommand> commands)
    {
        if (world.BossBar is not Simulation.BossBarView bar) return;
        foreach (TelegraphState t in world.Telegraphs)
        {
            if (t.EnemyId != bar.EnemyId || t.Shape != TelegraphShape.Line || world.Tick < t.ImpactTick) continue;
            // Distance from the bot to the beam segment.
            float lx = px - t.X, ly = py - t.Y;
            float along = Math.Clamp(lx * t.DirX + ly * t.DirY, 0f, t.Length);
            float cx = t.X + t.DirX * along - px, cy = t.Y + t.DirY * along - py;
            if (cx * cx + cy * cy > 1.6f * 1.6f) continue;
            float side = (lx * -t.DirY + ly * t.DirX) >= 0f ? 1f : -1f; // across the beam, through it
            PlayerCommand c = commands[p];
            commands[p] = new PlayerCommand(t.DirY * side, -t.DirX * side, c.AimX, c.AimY, c.Buttons | (uint)Input.CommandButtons.Dash);
            return;
        }
    }

    /// <summary>
    /// Objective targets (Lockdown vents; M3 Issue 17): hand-aim at the nearest one in reach and in the clear; with none in
    /// reach, walk toward the nearest (around walls) while the autos keep the horde off. Hold zones still win the feet.
    /// </summary>
    private static void PushObjectives(World world, int p, float px, float py, float range, Span<PlayerCommand> commands)
    {
        float best = range * range, ax = 0f, ay = 0f;
        bool any = false;
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Shelled || !world.Content.EnemyList[e.Def].ObjectiveTarget) continue;
            any = true;
            float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
            if (d2 < best && world.Arena.ShotClear(px, py, e.X, e.Y)) { best = d2; ax = dx; ay = dy; }
        }
        if (!any) return;
        PlayerCommand c = commands[p];
        if (ax != 0f || ay != 0f)
        {
            float d = MathF.Sqrt(best);
            commands[p] = new PlayerCommand(c.MoveX, c.MoveY, ax / d, ay / d, c.Buttons);
            return;
        }
        foreach (Encounters.ObjectiveZone z in world.ObjectiveZones) if (z.Goal && z.Radius > 1.5f) return; // a Hold zone owns the feet
        (float fx, float fy) = world.PathToNearestObjectiveTarget(px, py);
        if (fx != 0f || fy != 0f) commands[p] = new PlayerCommand(fx, fy, c.AimX, c.AimY, c.Buttons);
    }

    /// <summary>Lit terminals (an objective target inside a goal zone): aim at the nearest one in reach (M3 Issue 14).</summary>
    private static void AimAtObjective(World world, int p, float px, float py, Span<PlayerCommand> commands)
    {
        IReadOnlyList<Encounters.ObjectiveZone> zones = world.ObjectiveZones;
        if (zones.Count == 0) return;
        // An open core first (its window is short), then lit terminals.
        if (world.BossBar is Simulation.BossBarView bar && !bar.Breather)
            foreach (EnemyState e in world.Enemies)
                if (e.Id == bar.EnemyId && !e.Shelled && world.Content.EnemyList[e.Def].Stats.MoveSpeed <= 0f && world.Arena.ShotClear(px, py, e.X, e.Y))
                {
                    float bx = e.X - px, by = e.Y - py, bd = MathF.Max(1e-4f, MathF.Sqrt(bx * bx + by * by));
                    PlayerCommand bc = commands[p];
                    commands[p] = new PlayerCommand(bc.MoveX, bc.MoveY, bx / bd, by / bd, bc.Buttons);
                    return;
                }
        float range = 4f;
        for (int w = 0; w < world.WeaponCount(p); w++) range = MathF.Max(range, world.Content.Weapon(world.WeaponId(p, w)).Stats.Range);
        float best = range * range;
        float ax = 0f, ay = 0f;
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || !world.Content.EnemyList[e.Def].ObjectiveTarget) continue;
            bool goal = false;
            foreach (Encounters.ObjectiveZone z in zones)
                if (z.Goal && MathF.Abs(z.X - e.X) < 1.5f && MathF.Abs(z.Y - e.Y) < 1.5f) goal = true;
            if (!goal) continue;
            float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
            if (d2 < best && world.Arena.ShotClear(px, py, e.X, e.Y)) { best = d2; ax = dx; ay = dy; }
        }
        if (ax == 0f && ay == 0f) return;
        float d = MathF.Sqrt(best);
        PlayerCommand c = commands[p];
        commands[p] = new PlayerCommand(c.MoveX, c.MoveY, ax / d, ay / d, c.Buttons);
    }

    /// <summary>Hold waves (M3 Issue 6): walk to an unfilled zone (players spread across zones) and keep firing from it.</summary>
    private static void HoldZone(World world, int p, float px, float py, Span<PlayerCommand> commands)
    {
        IReadOnlyList<Encounters.ObjectiveZone> zones = world.ObjectiveZones;
        if (zones.Count == 0) return;
        var open = new List<Encounters.ObjectiveZone>();
        foreach (Encounters.ObjectiveZone z in zones) if (z.Goal) open.Add(z);
        if (open.Count == 0) return;
        Encounters.ObjectiveZone zone = open[p % open.Count];
        float dx = zone.X - px, dy = zone.Y - py, d = MathF.Sqrt(dx * dx + dy * dy);
        if (d <= zone.Radius * 0.6f) return; // inside: fight as usual
        PlayerCommand c = commands[p];
        commands[p] = new PlayerCommand(dx / d, dy / d, c.AimX, c.AimY, c.Buttons);
    }

    private static PlayerCommand Toward(float dx, float dy, float speed)
    {
        float d = MathF.Sqrt(dx * dx + dy * dy);
        return d < 0.5f ? default : new PlayerCommand(dx / d * speed, dy / d * speed, 0f, 0f, 0u);
    }
}
