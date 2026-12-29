using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

// Enemies that don't walk straight at a player (2026-12-22 playtest H4): the Spitter's lob, the Slammer's leap, the
// Stalker's flank. Numbers come from enemy data; specs in docs/design/content/enemies/.

public sealed record LobPoolParams
{
    public float TriggerRange { get; init; } = 10f;
    /// <summary>Doesn't lob at a player closer than this (a melee player who reaches it is safe from the lob).</summary>
    public float MinRange { get; init; } = 2.5f;
    public required int WindupTicks { get; init; }
    /// <summary>Time in the air; the landing circle shows for all of it.</summary>
    public required int FlightTicks { get; init; }
    public float Radius { get; init; } = 1.5f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    public float PoolRadius { get; init; } = 1.5f;
    public int PoolTicks { get; init; } = 300;
    /// <summary>Damage per zone tick; overlapping pools never add up.</summary>
    public required float PoolDamage { get; init; }
    public int RecoveryTicks { get; init; } = 20;
    public int CooldownTicks { get; init; } = 180;
}

/// <summary>
/// <c>behaviour/lob-pool</c> (Spitter): a short wind-up on itself, then a lob at the spot the target stood on, over
/// cover; the landing circle shows for the whole flight, and it leaves a hostile pool. Phases: 0 idle, 1 wind-up, 2 recovery.
/// </summary>
public sealed class LobPoolBehaviour : EnemyBehaviour<LobPoolParams>
{
    public override string Id => "behaviour/lob-pool";

    protected override void Validate(LobPoolParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f) || !(p.PoolRadius > 0f)) v.Error("radius", "radius and poolRadius must be > 0");
        if (p.Damage < 0f || p.PoolDamage < 0f) v.Error("damage", "must be >= 0");
        if (!(p.MinRange >= 0f) || !(p.TriggerRange > p.MinRange)) v.Error("triggerRange", "needs 0 <= minRange < triggerRange");
        if (p.PoolTicks < 1) v.Error("poolTicks", "must be >= 1");
    }

    // The landing circle is a telegraph of its own, so both have to hold the floor.
    protected override IEnumerable<int> WindupTicks(LobPoolParams p) => [p.WindupTicks, p.FlightTicks];
    protected override IEnumerable<int> RecoveryTicks(LobPoolParams p) => [p.RecoveryTicks];

    protected override void Tick(LobPoolParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    return;
                }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || d > p.TriggerRange || d < p.MinRange || !ctx.ClearShot(px, py) || !ctx.CanStartAttack) return; // a clear line, so every build can shoot back
                s.DirX = (px - ctx.X) / d;
                s.DirY = (py - ctx.Y) / d;
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Line, s.DirX, s.DirY, 2f, 0.4f, p.WindupTicks);
                s.Phase = 1;
                ctx.Hold();
                return;
            case 1:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                // Aims when it lets go, at where the target is now: keep moving and it lands behind you.
                if (ctx.TargetPlayer(out px, out py, out d) && ctx.OnScreen)
                {
                    float reach = MathF.Min(1f, p.TriggerRange * 1.2f / MathF.Max(d, 1e-4f));
                    ctx.LobAt(ctx.X + (px - ctx.X) * reach, ctx.Y + (py - ctx.Y) * reach, p.Radius, p.FlightTicks, p.Damage, p.Kind, p.PoolRadius, p.PoolTicks, p.PoolDamage);
                }
                s.Phase = 2;
                s.Timer = p.RecoveryTicks;
                return;
            case 2:
                ctx.Hold();
                if (--s.Timer > 0) return;
                s.Phase = 0;
                s.Cooldown = p.CooldownTicks;
                return;
        }
    }
}

public sealed record LeapSlamParams
{
    public float MinRange { get; init; }
    public float TriggerRange { get; init; } = 8f;
    /// <summary>Crouch and leap together: the landing circle shows for all of it.</summary>
    public required int WindupTicks { get; init; }
    /// <summary>The part of the wind-up spent in the air (at the end).</summary>
    public int AirTicks { get; init; } = 30;
    public float Radius { get; init; } = 3f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    public float Knockback { get; init; } = 1f;
    /// <summary>Ending further than this from the circle's centre (blocked on the way) cancels the slam.</summary>
    public float MissDistance { get; init; } = 1f;
    public int RecoveryTicks { get; init; } = 50;
    public int CooldownTicks { get; init; } = 180;
    /// <summary>In the air it clears whatever stops feet but not shots (low walls, engines, gaps). It always lands where a player stood.</summary>
    public bool OverLow { get; init; }
}

/// <summary>
/// <c>behaviour/leap-slam</c> (Slammer): marks the spot the target stands on, crouches, leaps there and slams the circle;
/// then it is stuck for a while (the punish window). Phases: 0 idle, 1 wind-up (crouch, then in the air), 2 recovery.
/// </summary>
public sealed class LeapSlamBehaviour : EnemyBehaviour<LeapSlamParams>
{
    public override string Id => "behaviour/leap-slam";

    protected override void Validate(LeapSlamParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
        if (p.AirTicks < 1 || p.AirTicks > p.WindupTicks) v.Error("airTicks", "must be 1 to windupTicks");
        if (!(p.MinRange >= 0f) || !(p.TriggerRange > p.MinRange)) v.Error("triggerRange", "needs 0 <= minRange < triggerRange");
    }

    protected override IEnumerable<int> WindupTicks(LeapSlamParams p) => [p.WindupTicks];
    protected override IEnumerable<int> RecoveryTicks(LeapSlamParams p) => [p.RecoveryTicks];

    protected override void Tick(LeapSlamParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    return;
                }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || d > p.TriggerRange || d < p.MinRange || !ctx.ClearShot(px, py) || !ctx.CanStartAttack) return;
                s.DirX = d > 1e-4f ? (px - ctx.X) / d : 1f;
                s.DirY = d > 1e-4f ? (py - ctx.Y) / d : 0f;
                (s.A, s.B) = (px, py);
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Circle, s.DirX, s.DirY, p.Radius, 0f, p.WindupTicks);
                ctx.MoveTelegraph(s.Telegraph, px, py, s.DirX, s.DirY);
                ctx.SetTelegraphFlight(s.Telegraph, ctx.X, ctx.Y, p.AirTicks);
                s.Phase = 1;
                ctx.Hold();
                return;
            case 1:
                int left = ctx.TelegraphTicksLeft(s.Telegraph);
                if (left > p.AirTicks) ctx.Hold();
                else
                {
                    float dx = s.A - ctx.X, dy = s.B - ctx.Y, dist = SimMath.Sqrt(dx * dx + dy * dy);
                    if (dist > 0.02f) ctx.MoveDirection(dx, dy, dist / Math.Max(1, left) * SimConstants.TickRate, dash: true);
                    else ctx.Hold();
                    if (p.OverLow) ctx.FlyOver();
                }
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                ctx.Hold();
                // Something was in the way: it came down short, so nothing lands (a shown circle never hits from elsewhere).
                float mx = s.A - ctx.X, my = s.B - ctx.Y;
                if (mx * mx + my * my <= p.MissDistance * p.MissDistance) ctx.HitPlayersInTelegraph(s.Telegraph, p.Damage, p.Kind, p.Knockback);
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                s.Phase = 2;
                s.Timer = p.RecoveryTicks;
                return;
            case 2:
                ctx.Hold();
                if (--s.Timer > 0) return;
                s.Phase = 0;
                s.Cooldown = p.CooldownTicks;
                return;
        }
    }
}

public sealed record FlankParams
{
    /// <summary>It stops walking straight at the target and starts to circle this close (with a clear line).</summary>
    public float EngageRange { get; init; } = 6f;
    public float RingRadius { get; init; } = 4.5f;
    public float Speed { get; init; } = 4f;
    /// <summary>Far enough round: at least this far off the way the target faces. It holds the ring there (its attack comes from another behaviour).</summary>
    public float MinFacingAngleDegrees { get; init; } = 100f;
    /// <summary>How often it looks at the target's facing, so a flick of the stick doesn't make a pack jitter.</summary>
    public int FacingReadTicks { get; init; } = 10;
    /// <summary>Blocked by a wall it goes round the other way, at most this often.</summary>
    public int SwapTicks { get; init; } = 60;
}

/// <summary>
/// <c>behaviour/flank</c> (Stalker): movement only. Walks up, then circles its target on a ring, away from the way the
/// target faces. List an attack after it (<c>behaviour/lunge</c> with <c>minFacingAngleDegrees</c>). Phases: 0 approach, 1 circle.
/// </summary>
public sealed class FlankBehaviour : EnemyBehaviour<FlankParams>
{
    public override string Id => "behaviour/flank";

    protected override void Validate(FlankParams p, ParamValidation v)
    {
        if (!(p.RingRadius > 1f)) v.Error("ringRadius", "must be > 1");
        if (!(p.EngageRange >= p.RingRadius)) v.Error("engageRange", "must be at least ringRadius");
        if (p.MinFacingAngleDegrees is not (> 0f and < 180f)) v.Error("minFacingAngleDegrees", "must be between 0 and 180");
        if (!(p.Speed > 0f)) v.Error("speed", "must be > 0");
        if (p.FacingReadTicks < 1 || p.SwapTicks < 1) v.Error("swapTicks", "timers must be >= 1");
    }

    protected override void Tick(FlankParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (!ctx.TargetPlayer(out float px, out float py, out float d)) return;
        bool clear = ctx.ClearShot(px, py);
        if (d > p.EngageRange + (s.Phase == 1 ? 2f : 0f) || !clear)
        {
            s.Phase = 0;
            ctx.MoveAlongFlow();
            return;
        }
        float ox = d > 1e-4f ? (ctx.X - px) / d : 1f, oy = d > 1e-4f ? (ctx.Y - py) / d : 0f; // from the target to me
        if (s.Phase == 0 || (ctx.Tick + ctx.EnemyId) % p.FacingReadTicks == 0)
        {
            ctx.TargetFacing(out s.DirX, out s.DirY);
            float cross = s.DirX * oy - s.DirY * ox;
            if (s.Phase == 0) s.A = MathF.Abs(cross) > 0.1f ? MathF.Sign(cross) : (ctx.EnemyId & 1) == 0 ? 1f : -1f; // the side it is already on
        }
        // A wall in the way: it hardly moved since the last tick, so it tries the other side.
        if (s.Phase == 1 && s.Timer <= 0 && s.Cooldown > 0 && (ctx.X - s.B) * (ctx.X - s.B) + (ctx.Y - s.C) * (ctx.Y - s.C) < 1e-5f)
        {
            s.A = -s.A;
            s.Timer = p.SwapTicks;
        }
        s.Phase = 1;
        if (s.Timer > 0) s.Timer--;
        (s.B, s.C) = (ctx.X, ctx.Y);
        float radial = Math.Clamp((p.RingRadius - d) * 0.8f, -1f, 1f);
        bool round = ox * s.DirX + oy * s.DirY <= SimMath.Cos(p.MinFacingAngleDegrees * MathF.PI / 180f);
        s.Cooldown = round ? 0 : 1; // was it circling (for the wall check)
        if (round && MathF.Abs(radial) < 0.25f) ctx.Hold();
        else if (round) ctx.MoveDirection(ox * radial, oy * radial, p.Speed);
        else ctx.MoveDirection(-oy * s.A + ox * radial, ox * s.A + oy * radial, p.Speed);
    }
}
