using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Enemies;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// Where a bot puts its feet, for profiles that look ahead (<see cref="BotProfile.LooksAhead"/>). It tries the planned move,
/// 16 directions and standing still, and asks of each: where would I be when this lands? Warnings, bad floor, bullets and the
/// crowd are one cost, so it doesn't step out of one into another. When no walk gets out in time it dashes, if the dash is
/// ready and the draw says so. What it notices follows the profile's reaction time and one draw per thing, as before.
/// </summary>
internal static class BotSteer
{
    private const ulong SaltDodge = 5, SaltBullet = 6, SaltDash = 7, SaltPool = 8, SaltAttention = 10;
    private const float Body = 0.55f, Hit = 4f;
    /// <summary>How far ahead it thinks: three quarters of a second.</summary>
    private const int Horizon = 45;

    /// <summary>What is near enough to matter this tick, gathered once for all the directions tried.</summary>
    private sealed class Nearby
    {
        public readonly List<TelegraphState> Warnings = [];
        public readonly List<(ArenaFeature F, int At, float Cost)> Floor = [];
        public readonly List<ZoneState> Pools = [];
        public readonly List<EnemyBulletState> Bullets = [];
        public readonly List<(float X, float Y)> Crowd = [], Mates = [];
    }

    [ThreadStatic] private static Nearby? _nearby;

    private static Nearby Look(World world, int p, float px, float py, float reach, bool crowd, int round, BotProfile prof)
    {
        Nearby n = _nearby ??= new Nearby();
        n.Warnings.Clear(); n.Floor.Clear(); n.Pools.Clear(); n.Bullets.Clear(); n.Crowd.Clear(); n.Mates.Clear();
        ulong seed = world.Setup.Seed;
        int now = world.Tick;
        foreach (TelegraphState t in world.Telegraphs)
            if (t.Shape <= TelegraphShape.Arc && now >= t.StartTick + prof.ReactionTicks && (t.Ring > 0f || t.Contains(px, py, reach)) && BotProfile.Draw(seed, p, SaltDodge, t.Id) < prof.TelegraphDodgeChance)
                n.Warnings.Add(t);
        foreach (ref readonly ArenaFeature f in world.Features)
        {
            if (f.State != FeatureState.Rising) continue;
            FeatureKindDef kind = world.FeatureKind(f);
            if (kind.Hurts == null && !kind.NoFloor || f.WarnUntil >= 0 && now < f.WarnUntil - kind.WarningFrames + prof.ReactionTicks) continue;
            n.Floor.Add((f, Math.Clamp(f.WarnUntil < 0 ? Horizon : f.WarnUntil - now, 0, Horizon), kind.NoFloor ? Hit : 2f));
        }
        foreach (ZoneState z in world.Zones)
            if (z.Hostile && z.Contains(px, py, reach) && BotProfile.Draw(seed, p, SaltPool, z.Id) < prof.TelegraphDodgeChance) n.Pools.Add(z);
        if (prof.BulletDodgeChance > 0f && BotProfile.Draw(seed, p, SaltBullet, now / 15) < prof.BulletDodgeChance)
            foreach (EnemyBulletState b in world.EnemyBullets)
                if ((b.X - px) * (b.X - px) + (b.Y - py) * (b.Y - py) < 144f) n.Bullets.Add(b);
        if (crowd)
        {
            float far = (prof.KiteRadius + reach) * (prof.KiteRadius + reach);
            foreach (EnemyState e in world.Enemies)
                if (!e.Dead && e.Id != round && (e.X - px) * (e.X - px) + (e.Y - py) * (e.Y - py) < far && !World.ShellShut(e) && !world.Content.EnemyList[e.Def].ObjectiveTarget) n.Crowd.Add((e.X, e.Y));
        }
        if (SpreadsOut(world, p, prof))
            for (int q = 0; q < SimConstants.MaxPlayers; q++)
                if (q != p && world.IsActive(q) && !world.IsOut(q)) n.Mates.Add(world.Position(q));
        return n;
    }

    /// <param name="round">An enemy it is running round on purpose (it doesn't push the bot away), or -1.</param>
    /// <param name="crowd">How much the crowd counts (0 while standing somebody up).</param>
    public static PlayerCommand Steer(World world, int p, PlayerCommand c, float planX, float planY, float crowd, int round, BotProfile prof)
    {
        (float px, float py) = world.Position(p);
        if (prof.Attention < 1f && BotProfile.Draw(world.Setup.Seed, p, SaltAttention, world.Tick / Math.Max(1, prof.AttentionTicks)) >= prof.Attention)
            return new PlayerCommand(planX, planY, c.AimX, c.AimY, c.Buttons);
        float speed = world.BotWalkSpeed(p) * SimConstants.TickSeconds, dashReach = world.Content.Combat.DashDistance;
        Nearby n = Look(world, p, px, py, dashReach + Horizon * speed + 1f, crowd > 0f, round, prof);
        float plan = Cost(world, n, px, py, planX, planY, speed, 0, 0f, crowd, prof);
        if (plan < 0.15f) return new PlayerCommand(planX, planY, c.AimX, c.AimY, c.Buttons);
        float best = plan, bx = planX, by = planY;
        for (int i = -1; i < 16; i++)
        {
            (float dx, float dy) = i < 0 ? (0f, 0f) : (SimMath.Cos(i * MathF.PI / 8f), SimMath.Sin(i * MathF.PI / 8f));
            float cost = Cost(world, n, px, py, dx, dy, speed, 0, 0f, crowd, prof) + 0.3f * prof.KiteKeep * (1f - (dx * planX + dy * planY));
            if (cost < best) (best, bx, by) = (cost, dx, dy);
        }
        if (best >= Hit * 0.75f && world.DashCooldown(p) <= 0 && !world.IsDashing(p) && Lands(world, n, px, py, px + bx * speed * 12, py + by * speed * 12)
            && BotProfile.Draw(world.Setup.Seed, p, SaltDash, world.Tick / 30) < prof.DashOutChance)
        {
            float dashBest = best - Hit * 0.5f, ddx = 0f, ddy = 0f;
            int ticks = Math.Max(1, world.Content.Combat.DashTicks);
            for (int i = 0; i < 16; i++)
            {
                float dx = SimMath.Cos(i * MathF.PI / 8f), dy = SimMath.Sin(i * MathF.PI / 8f);
                float cost = Cost(world, n, px, py, dx, dy, speed, ticks, dashReach / ticks, crowd, prof);
                if (cost < dashBest) (dashBest, ddx, ddy) = (cost, dx, dy);
            }
            if (ddx != 0f || ddy != 0f) return new PlayerCommand(ddx, ddy, c.AimX, c.AimY, c.Buttons | (uint)Input.CommandButtons.Dash);
        }
        return new PlayerCommand(bx, by, c.AimX, c.AimY, c.Buttons);
    }

    /// <summary>The path stops at the first wall: where it is after so many ticks. A dash covers its own ticks at its own speed, then the bot walks on.</summary>
    private static (float X, float Y) At(float px, float py, float dx, float dy, float speed, int dashTicks, float dashSpeed, int ticks, float free)
    {
        float d = dashTicks > 0 ? MathF.Min(ticks, dashTicks) * dashSpeed + Math.Max(0, ticks - dashTicks) * speed : ticks * speed;
        d = MathF.Min(d, free);
        return (px + dx * d, py + dy * d);
    }

    private static float Free(World world, float px, float py, float dx, float dy, float far)
    {
        if (dx == 0f && dy == 0f) return far;
        for (float d = 0.5f; d <= far; d += 0.5f)
        {
            float x = px + dx * d, y = py + dy * d;
            if (!world.Arena.InBounds(x, y, 0.6f) || world.Arena.Blocked(x, y, 0.5f)) return d - 0.5f;
        }
        return far;
    }

    private static float Cost(World world, Nearby n, float px, float py, float dx, float dy, float speed, int dashTicks, float dashSpeed, float crowd, BotProfile prof)
    {
        float free = Free(world, px, py, dx, dy, dashTicks * dashSpeed + Horizon * speed), cost = 0f;
        int now = world.Tick;
        foreach (TelegraphState t in n.Warnings)
        {
            int until = t.ImpactTick - now;
            if (t.Ring > 0f) { cost += Ring(world, t, until, px, py, dx, dy, speed, dashTicks, dashSpeed, free); continue; }
            if (until > Horizon)
            {
                // Time enough: only don't plan to be standing in it.
                (float fx, float fy) = At(px, py, dx, dy, speed, dashTicks, dashSpeed, Horizon, free);
                if (t.Contains(fx, fy, Body)) cost += 0.5f;
                continue;
            }
            // At the moment it lands, and while what follows passes through (lunges, bursts down a lane).
            int after = t.Shape == TelegraphShape.Line && t.Width >= 1.5f ? 45 : 15; // a big body needs longer to come through
            for (int k = Math.Max(until, dashTicks); k <= Math.Max(until, 0) + after; k += 5)
            {
                (float x, float y) = At(px, py, dx, dy, speed, dashTicks, dashSpeed, k, free);
                if (!t.Contains(x, y, Body)) continue;
                cost += Hit;
                break;
            }
        }
        foreach ((ArenaFeature f, int at, float bad) in n.Floor)
        {
            (float x, float y) = At(px, py, dx, dy, speed, dashTicks, dashSpeed, at, free);
            if (f.Contains(x, y)) cost += bad;
        }
        if (n.Pools.Count > 0)
            for (int k = 5; k <= 30; k += 5)
            {
                (float x, float y) = At(px, py, dx, dy, speed, dashTicks, dashSpeed, k, free);
                foreach (ZoneState z in n.Pools)
                    if (z.Contains(x, y, 0.2f)) { cost += 0.5f; break; }
            }
        float vx = dx * speed, vy = dy * speed;
        foreach (EnemyBulletState b in n.Bullets)
        {
            float rx = b.X - px, ry = b.Y - py, ux = b.VX * SimConstants.TickSeconds - vx, uy = b.VY * SimConstants.TickSeconds - vy, uu = ux * ux + uy * uy;
            if (uu < 1e-6f) continue;
            float t = -(rx * ux + ry * uy) / uu;
            if (t <= dashTicks || t > 40f) continue;
            float mx = rx + ux * t, my = ry + uy * t, reach = b.Radius + 0.6f;
            if (mx * mx + my * my < reach * reach) cost += 1.2f;
        }
        (float nx, float ny) = At(px, py, dx, dy, speed, dashTicks, dashSpeed, 15 + dashTicks, free);
        (float lx, float ly) = At(px, py, dx, dy, speed, dashTicks, dashSpeed, 30 + dashTicks, free);
        foreach ((float ex, float ey) in n.Crowd) cost += crowd * (Near(ex, ey, nx, ny, prof.KiteRadius) + 0.35f * Near(ex, ey, lx, ly, prof.KiteRadius));
        float hw = world.Arena.HalfWidth, hd = world.Arena.HalfDepth;
        if (hw > 4f) cost += MathF.Max(0f, MathF.Abs(nx) - (hw - 3f)) * 0.3f; // room to circle
        if (hd > 4f) cost += MathF.Max(0f, MathF.Abs(ny) - (hd - 3f)) * 0.3f;
        cost += BotGuard.OffTheRing(world, px, py, nx, ny);
        foreach ((float qx, float qy) in n.Mates)
            if (SimMath.Sqrt((qx - nx) * (qx - nx) + (qy - ny) * (qy - ny)) is < 4.5f and var d) cost += 0.8f * (1f - d / 4.5f);
        return cost;
    }

    private static float Near(float ex, float ey, float x, float y, float r)
    {
        float dx = x - ex, dy = y - ey, d2 = dx * dx + dy * dy;
        if (d2 >= r * r) return 0f;
        float c = 1f - SimMath.Sqrt(d2) / r;
        return c * c;
    }

    /// <summary>A ring that runs outward: it hurts only where it is. Inside it is safe once it has passed.</summary>
    private static float Ring(World world, in TelegraphState t, int until, float px, float py, float dx, float dy, float speed, int dashTicks, float dashSpeed, float free)
    {
        const float perTick = 9f / SimConstants.TickRate, band = 1.1f; // about what it looks like; rings run at 8 to 12 u/s
        for (int k = Math.Max(until, dashTicks); k <= Horizon; k += 3)
        {
            (float x, float y) = At(px, py, dx, dy, speed, dashTicks, dashSpeed, k, free);
            float d = SimMath.Sqrt((x - t.X) * (x - t.X) + (y - t.Y) * (y - t.Y)), r = t.Ring + perTick * (k - Math.Max(until, 0));
            if (r > t.Length + band) break;
            if (MathF.Abs(d - r) < band) return Hit;
        }
        return 0f;
    }

    /// <summary>Something is about to land where the best walk ends up: the moment to dash, not earlier.</summary>
    private static bool Lands(World world, Nearby n, float px, float py, float x, float y)
    {
        foreach (TelegraphState t in n.Warnings)
        {
            if (t.ImpactTick - world.Tick > 12) continue;
            if (t.Ring > 0f ? MathF.Abs(SimMath.Sqrt((px - t.X) * (px - t.X) + (py - t.Y) * (py - t.Y)) - t.Ring) < 2.5f : t.Contains(x, y, Body)) return true;
        }
        return false;
    }

    /// <summary>A leaper that lands between two players is about: a team that knows it keeps apart.</summary>
    private static bool SpreadsOut(World world, int p, BotProfile prof)
    {
        foreach (EnemyState e in world.Enemies)
        {
            if (e.Dead || !BotMoves.Knows(world, p, e.Id, prof)) continue;
            foreach (CompiledBehaviour b in world.Content.EnemyBehaviours(e.Def)) if (b.Params is LeapSlamParams { PairRange: > 0f }) return true;
        }
        return false;
    }
}
