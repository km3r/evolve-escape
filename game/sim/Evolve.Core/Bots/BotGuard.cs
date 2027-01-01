using System;
using Evolve.Core.Enemies;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// Waves with something to guard (Ascend): what a person does about it. While the engine is being hurt, whoever is on it comes
/// first. A stopped engine is a goal zone, which bots walk to already. Nothing here runs in a wave with nothing to guard.
/// </summary>
internal static class BotGuard
{
    /// <summary>People notice when it has lost this much, not at the first scratch.</summary>
    private const float Noticed = 0.85f;

    /// <summary>The nearest enemy at a guarded thing that has lost HP: fight that one. Who knows the Sapper goes for it first: a hit
    /// turns the others away from the engine, but not that one.</summary>
    public static bool AtTheEngine(World world, int p, float px, float py, ref float best, ref float ex, ref float ey, BotProfile prof)
    {
        if (world.Guarded.Count == 0) return false;
        float nearest = float.MaxValue, top = float.MaxValue;
        foreach (GuardedState g in world.Guarded)
        {
            if (!g.Running || g.Hp > g.MaxHp * Noticed) continue;
            foreach (EnemyState e in world.Enemies)
            {
                if (e.Dead || !Seeks(world, e) || g.Edge(e.X, e.Y).Distance > 2f) continue;
                float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
                float score = Stubborn(world, e) && BotMoves.Knows(world, p, e.Id, prof) ? d2 - 1e4f : d2;
                if (score < top) (top, nearest, ex, ey) = (score, d2, e.X, e.Y);
            }
        }
        if (nearest == float.MaxValue) return AtADrone(world, px, py, ref best, ref ex, ref ey);
        best = nearest;
        return true;
    }

    /// <summary>Nothing is at an engine, but something holds the lift back: the closest player goes for it, the rest fight on.</summary>
    private static bool AtADrone(World world, float px, float py, ref float best, ref float ex, ref float ey)
    {
        float nearest = float.MaxValue;
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || e.Drag + e.Weight <= 0f) continue;
            float d2 = (e.X - px) * (e.X - px) + (e.Y - py) * (e.Y - py);
            if (d2 < nearest && Closer(world, e.X, e.Y, d2) == 0) (nearest, ex, ey) = (d2, e.X, e.Y);
        }
        if (nearest == float.MaxValue) return false;
        best = nearest;
        return true;
    }

    /// <summary>A stopped engine needs one or two people, not the whole team: is this player among the closest two?</summary>
    public static bool GoesToRestart(World world, float px, float py, float x, float y) =>
        world.Guarded.Count == 0 || Closer(world, x, y, (px - x) * (px - x) + (py - y) * (py - y)) < 2;

    /// <summary>
    /// Fighting up close with an open edge about: nothing near, so go and stand where they are coming aboard, on the deck's side of
    /// them, and every push sends one over. (0, 0) = carry on.
    /// </summary>
    public static (float X, float Y) ToTheRail(World world, float px, float py, float nearestEnemy)
    {
        const float standOff = 2.2f;
        if (!world.Arena.HasOpenEdge || world.CalledSpawns.Count == 0 || nearestEnemy < 2.2f) return (0f, 0f);
        foreach (Encounters.ObjectiveZone z in world.ObjectiveZones) if (z.Goal) return (0f, 0f);
        float best = float.MaxValue, tx = 0f, ty = 0f;
        foreach ((float x, float y) in world.CalledSpawns)
        {
            bool side = world.Arena.HalfWidth - MathF.Abs(x) < world.Arena.HalfDepth - MathF.Abs(y);
            float sx = side ? x - MathF.CopySign(standOff, x) : x, sy = side ? y : y - MathF.CopySign(standOff, y), d = Dist(px, py, sx, sy);
            if (d < best) (best, tx, ty) = (d, sx, sy);
        }
        return best < 1f ? (0f, 0f) : Way(world, px, py, tx, ty);
    }

    /// <summary>Starting an engine, people dodge inside its ring instead of running out of it: the cost of a step outside.</summary>
    public static float OffTheRing(World world, float px, float py, float x, float y)
    {
        if (world.Guarded.Count == 0) return 0f;
        foreach (Encounters.ObjectiveZone z in world.ObjectiveZones)
            if (z.Goal && Dist(px, py, z.X, z.Y) < z.Radius + 1.5f && GoesToRestart(world, px, py, z.X, z.Y))
                return MathF.Max(0f, Dist(x, y, z.X, z.Y) - (z.Radius - 0.3f)) * 0.8f;
        return 0f;
    }

    /// <summary>How many players who are up are closer to a point than this.</summary>
    private static int Closer(World world, float x, float y, float d2)
    {
        int n = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!world.IsActive(p) || world.IsOut(p)) continue;
            (float qx, float qy) = world.Position(p);
            if ((qx - x) * (qx - x) + (qy - y) * (qy - y) < d2 - 1e-4f) n++;
        }
        return n;
    }

    /// <summary>Straight at a point, or round the corner of the engine that is in the way.</summary>
    public static (float X, float Y) Way(World world, float px, float py, float tx, float ty)
    {
        foreach (GuardedState g in world.Guarded)
        {
            float hw = g.HalfW + 0.9f, hd = g.HalfD + 0.9f;
            if (!Crosses(g, hw - 0.3f, hd - 0.3f, px, py, tx, ty)) continue;
            float bestLen = float.MaxValue, cx = tx, cy = ty;
            foreach ((float sx, float sy) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
            {
                float x = g.X + sx * hw, y = g.Y + sy * hd;
                if (Crosses(g, hw - 0.3f, hd - 0.3f, px, py, x, y)) continue;
                float len = Dist(px, py, x, y) + Dist(x, y, tx, ty);
                if (len < bestLen) (bestLen, cx, cy) = (len, x, y);
            }
            (tx, ty) = (cx, cy);
            break;
        }
        float d = MathF.Max(1e-3f, Dist(px, py, tx, ty));
        return ((tx - px) / d, (ty - py) / d);
    }

    private static bool Seeks(World world, in EnemyState e)
    {
        foreach (CompiledBehaviour b in world.Content.EnemyBehaviours(e.Def)) if (b.Behaviour is SeekObjectiveBehaviour) return true;
        return false;
    }

    /// <summary>A hit doesn't turn it on the players.</summary>
    private static bool Stubborn(World world, in EnemyState e)
    {
        foreach (CompiledBehaviour b in world.Content.EnemyBehaviours(e.Def)) if (b.Params is SeekObjectiveParams { AngerTicks: 0 }) return true;
        return false;
    }

    private static float Dist(float ax, float ay, float bx, float by) => SimMath.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    /// <summary>The segment passes through the engine's body grown to these half sizes.</summary>
    private static bool Crosses(in GuardedState g, float hw, float hd, float ax, float ay, float bx, float by)
    {
        for (int i = 1; i < 16; i++)
        {
            float t = i / 16f, x = ax + (bx - ax) * t, y = ay + (by - ay) * t;
            if (MathF.Abs(x - g.X) < hw && MathF.Abs(y - g.Y) < hd) return true;
        }
        return false;
    }

    /// <summary>A boss that sits still on an engine is the moment to hit it: aim at it by hand, and walk into range first.</summary>
    public static void AtADockedBoss(World world, int p, float px, float py, float range, Span<PlayerCommand> commands)
    {
        if (world.BossBar is not BossBarView bar || bar.Breather || world.FindEnemy(bar.EnemyId) is not EnemyState e) return;
        if (world.BossChannel(bar.EnemyId, Content.EngineChannels.Winding) <= 0f) return;
        float dx = e.X - px, dy = e.Y - py, d = MathF.Max(1e-3f, SimMath.Sqrt(dx * dx + dy * dy));
        PlayerCommand c = commands[p];
        (float mx, float my) = (c.MoveX, c.MoveY);
        if (d > MathF.Max(3f, range * 0.8f)) (mx, my) = Way(world, px, py, e.X, e.Y);
        commands[p] = world.Arena.ShotClear(px, py, e.X, e.Y) ? new PlayerCommand(mx, my, dx / d, dy / d, c.Buttons) : new PlayerCommand(mx, my, c.AimX, c.AimY, c.Buttons);
    }
}
