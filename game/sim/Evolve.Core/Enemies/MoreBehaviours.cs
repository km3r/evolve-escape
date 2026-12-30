using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

// The slice's enemy behaviours (M1 Issues 8–10). Numbers come from enemy data; specs in docs/design/content/enemies/.

public sealed record FuseBurstParams
{
    public required float Radius { get; init; }
    public required int FuseTicks { get; init; }
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    /// <summary>A player this close starts the fuse (contact).</summary>
    public float ContactRange { get; init; } = 1.2f;
}

/// <summary>
/// <c>behaviour/fuse-burst</c> (Bloater): touching a player, or dying, starts a fuse with a circle telegraph; then it
/// bursts, hurting players inside. Phases: 0 idle, 1 fusing, 2 burst done.
/// </summary>
public sealed class FuseBurstBehaviour : EnemyBehaviour<FuseBurstParams>
{
    public override string Id => "behaviour/fuse-burst";

    protected override void Validate(FuseBurstParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(FuseBurstParams p) => [p.FuseTicks];

    protected override void Tick(FuseBurstParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (s.Phase == 0)
        {
            if (!ctx.TargetPlayer(out _, out _, out float d) || d > p.ContactRange || !ctx.OnScreen) return;
            s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Circle, 0f, 1f, p.Radius, 0f, p.FuseTicks);
            s.Phase = 1;
        }
        if (s.Phase != 1) return;
        ctx.Hold(); // swells in place
        if (!ctx.TelegraphReady(s.Telegraph)) return;
        ctx.HitPlayersInTelegraph(s.Telegraph, p.Damage, p.Kind, targeted: false); // a burst hits a spot (interactions.md §9)
        s.Phase = 2;
        ctx.Die();
    }

    protected override void OnKilled(FuseBurstParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (s.Phase == 2) return; // already burst
        bool running = s.Phase == 1;
        s.Phase = 2;
        // A fuse already running finishes; one that would start now fizzles off screen (G13, enemies.md).
        if (running || ctx.OnScreen) ctx.DelayedBurst(p.Radius, p.FuseTicks, p.Damage, p.Kind); // the circle stays where it died
    }
}

public sealed record SweepParams
{
    public float TriggerRange { get; init; } = 3f;
    public required int WindupTicks { get; init; }
    public float Radius { get; init; } = 3f;
    public float HalfAngleDegrees { get; init; } = 60f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    public float Knockback { get; init; } = 1f;
    public int RecoveryTicks { get; init; } = 40;
    public int CooldownTicks { get; init; } = 180;
    /// <summary>Only while it sits on an objective's spot (Ballast): on its way it ignores everyone.</summary>
    public bool OnlySitting { get; init; }
}

/// <summary><c>behaviour/sweep</c> (Brute): a facing-locked arc telegraph, the hit, then a long recovery (the punish window).</summary>
public sealed class SweepBehaviour : EnemyBehaviour<SweepParams>
{
    public override string Id => "behaviour/sweep";

    protected override void Validate(SweepParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.HalfAngleDegrees is <= 0f or > 180f) v.Error("halfAngleDegrees", "must be in (0, 180]");
    }

    protected override IEnumerable<int> WindupTicks(SweepParams p) => [p.WindupTicks];
    protected override IEnumerable<int> RecoveryTicks(SweepParams p) => [p.RecoveryTicks];

    protected override void Tick(SweepParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    return;
                }
                if (p.OnlySitting && !ctx.Sitting) return;
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || d > p.TriggerRange || !ctx.CanStartAttack) return;
                s.DirX = d > 1e-4f ? (px - ctx.X) / d : 0f;
                s.DirY = d > 1e-4f ? (py - ctx.Y) / d : 1f;
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Arc, s.DirX, s.DirY, p.Radius, p.HalfAngleDegrees * MathF.PI / 180f, p.WindupTicks);
                s.Phase = 1;
                ctx.Hold();
                return;
            case 1:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                ctx.HitPlayersInTelegraph(s.Telegraph, p.Damage, p.Kind, p.Knockback);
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

public sealed record KeepRangeParams
{
    public required float Min { get; init; }
    public required float Max { get; init; }
    public float SpeedScale { get; init; } = 1f;
}

/// <summary><c>behaviour/keep-range</c> (Guard): close in past <c>max</c>, back off inside <c>min</c>, otherwise strafe.</summary>
public sealed class KeepRangeBehaviour : EnemyBehaviour<KeepRangeParams>
{
    public override string Id => "behaviour/keep-range";

    protected override void Validate(KeepRangeParams p, ParamValidation v)
    {
        if (!(p.Min >= 0f) || !(p.Max > p.Min)) v.Error("max", "needs 0 <= min < max");
    }

    protected override void Tick(KeepRangeParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (!ctx.TargetPlayer(out float px, out float py, out float d)) return;
        if (d > p.Max || !ctx.ClearShot(px, py))
        {
            ctx.MoveAlongFlow(p.SpeedScale);
            return;
        }
        float dx = (px - ctx.X) / MathF.Max(d, 1e-4f), dy = (py - ctx.Y) / MathF.Max(d, 1e-4f);
        if (d < p.Min)
        {
            ctx.MoveDirection(-dx, -dy, 3f * p.SpeedScale);
            return;
        }
        float side = (ctx.EnemyId & 1) == 0 ? 1f : -1f;
        ctx.MoveDirection(-dy * side, dx * side, 1.5f * p.SpeedScale);
    }
}

public sealed record BurstFireParams
{
    public float TriggerRange { get; init; } = 9f;
    public required int WindupTicks { get; init; }
    public int Rounds { get; init; } = 3;
    public int RoundIntervalTicks { get; init; } = 6;
    public float SpreadDegrees { get; init; } = 3f;
    public float BulletSpeed { get; init; } = 9f;
    public float Range { get; init; } = 10f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    public float AimLine { get; init; } = 2f;
    /// <summary>Aims at where the target will be if it keeps walking, when the first round gets there.</summary>
    public bool Lead { get; init; }
    public int RecoveryTicks { get; init; } = 20;
    public int CooldownTicks { get; init; } = 150;
}

/// <summary>
/// <c>behaviour/burst-fire</c> (Guard): a short aim-line telegraph, then a burst of rounds along the locked direction
/// with a little spread. Phases: 0 idle, 1 wind-up, 2 firing, 3 recovery.
/// </summary>
public sealed class BurstFireBehaviour : EnemyBehaviour<BurstFireParams>
{
    public override string Id => "behaviour/burst-fire";

    protected override void Validate(BurstFireParams p, ParamValidation v)
    {
        if (p.Rounds < 1) v.Error("rounds", "must be >= 1");
        if (!(p.BulletSpeed > 0f)) v.Error("bulletSpeed", "must be > 0");
    }

    protected override IEnumerable<int> WindupTicks(BurstFireParams p) => [p.WindupTicks];
    protected override IEnumerable<int> RecoveryTicks(BurstFireParams p) => [p.RecoveryTicks];

    protected override void Tick(BurstFireParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    return;
                }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || d > p.TriggerRange || !ctx.ClearShot(px, py) || !ctx.CanStartAttack) return;
                if (p.Lead)
                {
                    ctx.TargetVelocity(out float vx, out float vy);
                    (px, py) = Aim.Ahead(ctx.X, ctx.Y, px, py, vx, vy, p.BulletSpeed, p.WindupTicks * SimConstants.TickSeconds);
                    float ax = px - ctx.X, ay = py - ctx.Y;
                    d = SimMath.Sqrt(ax * ax + ay * ay);
                }
                s.DirX = (px - ctx.X) / MathF.Max(d, 1e-4f);
                s.DirY = (py - ctx.Y) / MathF.Max(d, 1e-4f);
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Line, s.DirX, s.DirY, p.AimLine, 0.25f, p.WindupTicks);
                s.Phase = 1;
                ctx.Hold();
                return;
            case 1:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                s.Phase = 2;
                s.Timer = 0;
                s.A = 0f; // rounds fired
                goto case 2;
            case 2:
                ctx.Hold();
                if (s.Timer-- > 0) return;
                float spread = (ctx.Random.NextFloat() * 2f - 1f) * p.SpreadDegrees * MathF.PI / 180f;
                float c = SimMath.Cos(spread), sn = SimMath.Sin(spread);
                ctx.FireBullet(s.Telegraph, s.DirX * c - s.DirY * sn, s.DirX * sn + s.DirY * c, p.BulletSpeed, p.Damage,
                               (int)(p.Range / p.BulletSpeed * SimConstants.TickRate), p.Kind);
                s.A += 1f;
                s.Timer = p.RoundIntervalTicks - 1;
                if (s.A < p.Rounds) return;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                s.Phase = 3;
                s.Timer = p.RecoveryTicks;
                return;
            case 3:
                ctx.Hold();
                if (--s.Timer > 0) return;
                s.Phase = 0;
                s.Cooldown = p.CooldownTicks;
                return;
        }
    }
}

public sealed record HoverEdgeParams
{
    /// <summary>How far in from the arena edge it hovers.</summary>
    public float Inset { get; init; } = 2.5f;
    public float Speed { get; init; } = 4f;
    /// <summary>Pick a new spot this often (ticks) or after a shot.</summary>
    public int RelocateTicks { get; init; } = 300;
    /// <summary>Go to the edge it came in from and stay there (Hook Drone) instead of a random one every so often.</summary>
    public bool Stay { get; init; }
    /// <summary>With <see cref="Stay"/>: how much of that edge it may use, from its middle (corners may be cut off).</summary>
    public float StayAlong { get; init; } = 0.6f;
    /// <summary>With <see cref="Stay"/>: slide to another spot along the same edge this often (Rail Gunner); 0 = never.</summary>
    public int SlideTicks { get; init; }
}

/// <summary><c>behaviour/hover-edge</c> (Sniper drone): move to a random spot near the arena edge, wait there, repeat.</summary>
public sealed class HoverEdgeBehaviour : EnemyBehaviour<HoverEdgeParams>
{
    public override string Id => "behaviour/hover-edge";

    protected override void Tick(HoverEdgeParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (p.Stay)
        {
            if (p.SlideTicks > 0 && s.Timer > 0 && s.Timer++ >= p.SlideTicks) s.Timer = 0;
            if (s.Timer == 0)
            {
                (float hw, float hd) = ctx.ArenaHalfSize;
                bool ends = hw - MathF.Abs(ctx.X) < hd - MathF.Abs(ctx.Y);
                float along = (ctx.Random.NextFloat() * 2f - 1f) * p.StayAlong;
                (s.A, s.B) = ends ? (MathF.CopySign(hw - p.Inset, ctx.X), along * (hd - p.Inset)) : (along * (hw - p.Inset), MathF.CopySign(hd - p.Inset, ctx.Y));
                s.Timer = 1;
            }
        }
        else if (s.Timer-- <= 0)
        {
            (float hw, float hd) = ctx.ArenaHalfSize;
            int side = ctx.Random.NextInt(4);
            float t = ctx.Random.NextFloat() * 2f - 1f;
            (s.A, s.B) = side switch
            {
                0 => (t * (hw - p.Inset), hd - p.Inset),
                1 => (t * (hw - p.Inset), -hd + p.Inset),
                2 => (hw - p.Inset, t * (hd - p.Inset)),
                _ => (-hw + p.Inset, t * (hd - p.Inset)),
            };
            s.Timer = p.RelocateTicks;
        }
        float dx = s.A - ctx.X, dy = s.B - ctx.Y, d = SimMath.Sqrt(dx * dx + dy * dy);
        if (d > 0.3f) ctx.MoveDirection(dx, dy, p.Speed);
        else ctx.Hold();
    }
}

public sealed record SniperParams
{
    /// <summary>Tracking time with the laser sight.</summary>
    public int TrackTicks { get; init; } = 60;
    /// <summary>Locked line, flashing, before the shot. Wind-up = track + lock.</summary>
    public int LockTicks { get; init; } = 12;
    public float Range { get; init; } = 40f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    public int RecoveryTicks { get; init; } = 60;
    public int CooldownTicks { get; init; } = 240;
}

/// <summary>
/// <c>behaviour/sniper</c> (Sniper drone): a laser line that tracks the target, then locks; the shot hits players on the
/// line up to the first wall. Breaking line of sight during tracking cancels it.
/// </summary>
public sealed class SniperBehaviour : EnemyBehaviour<SniperParams>
{
    public override string Id => "behaviour/sniper";

    protected override IEnumerable<int> WindupTicks(SniperParams p) => [p.TrackTicks + p.LockTicks];
    protected override IEnumerable<int> RecoveryTicks(SniperParams p) => [p.RecoveryTicks];

    protected override void Tick(SniperParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    return;
                }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || !ctx.ClearShot(px, py) || !ctx.CanStartAttack) return;
                s.DirX = (px - ctx.X) / MathF.Max(d, 1e-4f);
                s.DirY = (py - ctx.Y) / MathF.Max(d, 1e-4f);
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Line, s.DirX, s.DirY, ctx.RayLength(s.DirX, s.DirY, p.Range), 0.35f, p.TrackTicks + p.LockTicks);
                ctx.SetTelegraphPhase(s.Telegraph, TelegraphPhase.Tracking); // the laser builds toward the shot (C7)
                s.Timer = ctx.Scaling.TelegraphPart(p.TrackTicks); // track and lock each scale with the difficulty
                s.Phase = 1;
                ctx.Hold();
                return;
            case 1:
                ctx.Hold();
                if (s.Timer-- > 0)
                {
                    // Tracking: follow the target while it's in sight; lose it and the shot is called off.
                    if (!ctx.TargetPlayer(out float tx, out float ty, out float td) || !ctx.ClearShot(tx, ty))
                    {
                        ctx.EndTelegraph(s.Telegraph);
                        s.Telegraph = -1;
                        s.Phase = 0;
                        s.Cooldown = 60;
                        return;
                    }
                    s.DirX = (tx - ctx.X) / MathF.Max(td, 1e-4f);
                    s.DirY = (ty - ctx.Y) / MathF.Max(td, 1e-4f);
                    ctx.MoveTelegraph(s.Telegraph, ctx.X, ctx.Y, s.DirX, s.DirY);
                    return;
                }
                ctx.SetTelegraphPhase(s.Telegraph, TelegraphPhase.Locked); // a clear change at lock (C7)
                if (!ctx.TelegraphReady(s.Telegraph)) return; // locked: the line no longer moves
                ctx.HitPlayersInTelegraph(s.Telegraph, p.Damage, p.Kind);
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

public sealed record SpreadFireParams
{
    public required int WindupTicks { get; init; }
    public int Rays { get; init; } = 3;
    public float SpreadDegrees { get; init; } = 20f;
    public float Range { get; init; } = 8f;
    public float BulletSpeed { get; init; } = 9f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    /// <summary>How fast the aim turns toward the target while firing.</summary>
    public float TurnDegreesPerSecond { get; init; } = 60f;
    public int FireTicks { get; init; } = 60;
    public int VolleyIntervalTicks { get; init; } = 12;
    public int RecoveryTicks { get; init; } = 45;
    public int CooldownTicks { get; init; } = 120;
}

/// <summary>
/// <c>behaviour/spread-fire</c> (Sentry): a fan telegraph spins up, then volleys of rays fire while the aim turns toward
/// the target no faster than the turn rate (so flanking out-turns it).
/// </summary>
public sealed class SpreadFireBehaviour : EnemyBehaviour<SpreadFireParams>
{
    public override string Id => "behaviour/spread-fire";

    protected override void Validate(SpreadFireParams p, ParamValidation v)
    {
        if (p.Rays is < 1 or > 9) v.Error("rays", "must be 1-9");
        if (!(p.TurnDegreesPerSecond >= 0f)) v.Error("turnDegreesPerSecond", "must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(SpreadFireParams p) => [p.WindupTicks];
    protected override IEnumerable<int> RecoveryTicks(SpreadFireParams p) => [p.RecoveryTicks];

    protected override void Tick(SpreadFireParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        ctx.Hold();
        float half = p.SpreadDegrees * MathF.PI / 180f;
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    return;
                }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || d > p.Range + 2f || !ctx.CanStartAttack) return;
                if (s.DirX == 0f && s.DirY == 0f)
                {
                    s.DirX = (px - ctx.X) / MathF.Max(d, 1e-4f);
                    s.DirY = (py - ctx.Y) / MathF.Max(d, 1e-4f);
                }
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Fan, s.DirX, s.DirY, p.Range, half, p.WindupTicks, p.Rays);
                s.Phase = 1;
                return;
            case 1:
                Turn(p, ref s, ctx);
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                s.Phase = 2; // the first volley fires next tick, so the aim never turns twice in one tick
                s.Timer = 0;
                s.A = p.FireTicks;
                return;
            case 2:
                Turn(p, ref s, ctx);
                if (s.Timer-- <= 0)
                {
                    for (int r = 0; r < p.Rays; r++)
                    {
                        float a = p.Rays > 1 ? -half + 2f * half * r / (p.Rays - 1) : 0f;
                        float c = SimMath.Cos(a), sn = SimMath.Sin(a);
                        ctx.FireBullet(s.Telegraph, s.DirX * c - s.DirY * sn, s.DirX * sn + s.DirY * c, p.BulletSpeed, p.Damage,
                                       (int)(p.Range / p.BulletSpeed * SimConstants.TickRate), p.Kind);
                    }
                    s.Timer = p.VolleyIntervalTicks - 1;
                }
                if (--s.A > 0) return;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                s.Phase = 3;
                s.B = p.RecoveryTicks;
                return;
            case 3:
                if (--s.B > 0) return;
                s.Phase = 0;
                s.Cooldown = p.CooldownTicks;
                return;
        }
    }

    private static void Turn(SpreadFireParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (!ctx.TargetPlayer(out float px, out float py, out float d) || d < 1e-4f) return;
        float want = SimMath.Atan2(py - ctx.Y, px - ctx.X), have = SimMath.Atan2(s.DirY, s.DirX);
        float diff = want - have;
        while (diff > MathF.PI) diff -= MathF.Tau;
        while (diff < -MathF.PI) diff += MathF.Tau;
        float maxTurn = p.TurnDegreesPerSecond * MathF.PI / 180f * SimConstants.TickSeconds;
        have += Math.Clamp(diff, -maxTurn, maxTurn);
        s.DirX = SimMath.Cos(have);
        s.DirY = SimMath.Sin(have);
        if (s.Telegraph >= 0) ctx.MoveTelegraph(s.Telegraph, ctx.X, ctx.Y, s.DirX, s.DirY);
    }
}

public sealed record FollowAlliesParams
{
    /// <summary>Stay about this close to the nearest ally; with no ally around, chase players.</summary>
    public float Distance { get; init; } = 2.5f;
    public float SpeedScale { get; init; } = 1f;
}

/// <summary><c>behaviour/follow-allies</c> (Shield projector): keep up with the nearest pack-mate; alone, it chases.</summary>
public sealed class FollowAlliesBehaviour : EnemyBehaviour<FollowAlliesParams>
{
    public override string Id => "behaviour/follow-allies";

    protected override void Tick(FollowAlliesParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (!ctx.NearestAlly(out float ax, out float ay, out float d))
        {
            ctx.MoveAlongFlow(p.SpeedScale);
            return;
        }
        if (d > p.Distance) ctx.MoveDirection(ax - ctx.X, ay - ctx.Y, 3f * p.SpeedScale);
        else ctx.Hold();
    }
}

public sealed record ShieldProjectorParams
{
    public float Radius { get; init; } = 5f;
    public int MaxTargets { get; init; } = 6;
    /// <summary>Shield HP as a share of the target's max HP, clamped to [min, max].</summary>
    public float Fraction { get; init; } = 0.4f;
    public float Min { get; init; } = 10f;
    public float Max { get; init; } = 80f;
    /// <summary>After a bubble breaks, that enemy can't be shielded again for this long.</summary>
    public int LockoutTicks { get; init; } = 300;
    /// <summary>A target this far from its projector for 60 ticks loses its bubble.</summary>
    public float Leash { get; init; } = 8f;
    public int IntervalTicks { get; init; } = 30;
    /// <summary>Targets with this tag go first (elites).</summary>
    public string? PriorityTag { get; init; }
    /// <summary>Never shield enemies with this tag (bosses).</summary>
    public string? ExcludeTag { get; init; }
}

/// <summary>
/// <c>behaviour/shield-projector</c>: every interval, bubble up to N nearby enemies (priority tag first, then the
/// biggest max HP, then the nearest). One bubble per enemy, never itself or another projector. Bubbles absorb damage
/// after the min-damage clamp, don't regenerate, and vanish when the projector dies.
/// </summary>
public sealed class ShieldProjectorBehaviour : EnemyBehaviour<ShieldProjectorParams>
{
    public override string Id => "behaviour/shield-projector";

    protected override void Validate(ShieldProjectorParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.MaxTargets < 1) v.Error("maxTargets", "must be >= 1");
        if (p.PriorityTag != null && !v.HasTag(p.PriorityTag)) v.Error("priorityTag", $"unknown tag '{p.PriorityTag}'");
        if (p.ExcludeTag != null && !v.HasTag(p.ExcludeTag)) v.Error("excludeTag", $"unknown tag '{p.ExcludeTag}'");
    }

    protected override void Tick(ShieldProjectorParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (s.Timer-- > 0) return;
        s.Timer = p.IntervalTicks;
        ctx.ShieldAllies(p.Radius, p.MaxTargets, p.Fraction, p.Min, p.Max, p.LockoutTicks, p.Leash, p.PriorityTag, p.ExcludeTag);
    }
}
