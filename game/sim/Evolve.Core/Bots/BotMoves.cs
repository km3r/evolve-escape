using System;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// What a player who has met an enemy before does about it: shoot past a raised shield or run round it, and walk in on
/// something planted that shells from afar. Each enemy is known or not by one draw (<see cref="BotProfile.KnowsMoves"/>).
/// </summary>
internal static class BotMoves
{
    private const ulong SaltKnows = 9;
    /// <summary>Inside this a player turns faster than a 90° a second shield.</summary>
    private const float FlankRadius = 3.4f;

    public static bool Knows(World world, int p, int enemyId, BotProfile prof) =>
        prof.KnowsMoves > 0f && BotProfile.Draw(world.Setup.Seed, p, SaltKnows, enemyId) < prof.KnowsMoves;

    /// <summary>The shield is between this player and the enemy.</summary>
    public static bool Shielded(World world, in EnemyState e, float px, float py)
    {
        if (world.Content.EnemyList[e.Def].Shield is not { } s || e.ShieldX == 0f && e.ShieldY == 0f || e.StunTicks > 0 || e.FrozenTicks > 0) return false;
        float dx = px - e.X, dy = py - e.Y, d = MathF.Max(1e-3f, SimMath.Sqrt(dx * dx + dy * dy));
        return (dx * e.ShieldX + dy * e.ShieldY) / d >= SimMath.Cos(s.HalfAngleDegrees * MathF.PI / 180f);
    }

    /// <summary>Most of what this player fires is plain shots, which a shield stops.</summary>
    private static bool ShotsOnly(World world, int p)
    {
        int shots = 0;
        for (int i = 0; i < world.WeaponCount(p); i++)
        {
            WeaponDef w = world.Content.Weapon(world.WeaponId(p, i));
            if ((w.Delivery?.Use ?? "delivery/projectile") == "delivery/projectile" && w.Stats.Pierce == 0) shots++;
        }
        return shots * 2 > world.WeaponCount(p);
    }

    /// <summary>
    /// Change the target from the nearest enemy to the one worth shooting: not a raised shield, nor anything right behind it.
    /// Returns the nearest raised shield to run round (its ID and where it is), or -1.
    /// </summary>
    public static (int Id, float X, float Y) Retarget(World world, int p, float px, float py, ref float best, ref float ex, ref float ey, BotProfile prof)
    {
        float nearest = SimMath.Sqrt(best), top = float.MaxValue, at = best;
        (int Id, float X, float Y) round = (-1, 0f, 0f);
        float roundAt = 49f;
        bool shots = ShotsOnly(world, p);
        if (shots)
            foreach (EnemyState e in world.Enemies)
            {
                float d2 = (e.X - px) * (e.X - px) + (e.Y - py) * (e.Y - py);
                if (!e.Dead && d2 < roundAt && Shielded(world, e, px, py) && Knows(world, p, e.Id, prof)) (round, roundAt) = ((e.Id, e.X, e.Y), d2);
            }
        (float tx, float ty) = (ex, ey);
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || e.Under && world.InBossGroup(e.Id) || World.ShellShut(e)) continue;
            EnemyDef def = world.Content.EnemyList[e.Def];
            float dx = e.X - px, dy = e.Y - py, d2 = dx * dx + dy * dy, score = SimMath.Sqrt(d2);
            if (round.Id >= 0 && (e.Id == round.Id || d2 > roundAt && Behind(px, py, round.X, round.Y, dx, dy, score))) score += 6f;
            else if (def.Stats.MoveSpeed <= 0f && def.Boss == null && !def.ObjectiveTarget && def.FloorSpawn != null && nearest > 3.5f && Knows(world, p, e.Id, prof)) score -= 7f;
            if (score < top) (top, at, tx, ty) = (score, d2, e.X, e.Y);
        }
        (best, ex, ey) = (at, tx, ty);
        return round;
    }

    /// <summary>The line to a target goes through the shield's body.</summary>
    private static bool Behind(float px, float py, float sx, float sy, float dx, float dy, float d)
    {
        float across = ((sx - px) * dy - (sy - py) * dx) / MathF.Max(d, 1e-3f);
        return MathF.Abs(across) < 0.8f;
    }

    /// <summary>Round a shield, close enough to be faster than it turns.</summary>
    public static (float X, float Y) Round(float tx, float ty, float d, float side)
    {
        float pull = Math.Clamp((d - FlankRadius) * 0.8f, -1f, 1f), x = -ty * side + tx * pull, y = tx * side + ty * pull, n = MathF.Max(1e-3f, SimMath.Sqrt(x * x + y * y));
        return (x / n, y / n);
    }
}
