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

    /// <summary>The nearest enemy at a guarded thing that has lost HP: fight that one.</summary>
    public static bool AtTheEngine(World world, float px, float py, ref float best, ref float ex, ref float ey)
    {
        if (world.Guarded.Count == 0) return false;
        float nearest = float.MaxValue;
        foreach (GuardedState g in world.Guarded)
        {
            if (!g.Running || g.Hp > g.MaxHp * Noticed) continue;
            foreach (EnemyState e in world.Enemies)
            {
                if (e.Dead || !Seeks(world, e) || g.Edge(e.X, e.Y).Distance > 2f) continue;
                float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy;
                if (d2 < nearest) (nearest, ex, ey) = (d2, e.X, e.Y);
            }
        }
        if (nearest == float.MaxValue) return false;
        best = nearest;
        return true;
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
}
