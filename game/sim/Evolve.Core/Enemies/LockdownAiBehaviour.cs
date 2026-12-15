using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

public sealed record LockdownAiAttackParams
{
    // Sweep laser (all phases)
    public int SweepWindup { get; init; } = 40;
    public float SweepRadius { get; init; } = 24f;
    public float SweepHalfDegrees { get; init; } = 60f;
    public int SweepTicks { get; init; } = 60;
    public float SweepWidth { get; init; } = 0.6f;
    public float SweepDamage { get; init; } = 16f;
    /// <summary>Seconds between sweeps by boss phase.</summary>
    public float[] SweepEvery { get; init; } = [6f, 6f, 8f];
    // Turret deploy (all phases)
    public required string DeployEnemy { get; init; }
    public int DeployWindup { get; init; } = 45;
    /// <summary>Seconds between deploys by boss phase (0 = none in that phase).</summary>
    public float[] DeployEvery { get; init; } = [20f, 20f, 25f];
    /// <summary>Pods by players up (A).</summary>
    public int[] Pods { get; init; } = [1, 2, 2, 3];
    /// <summary>Pod impact: a light hit in the ring marker where the Sentry lands (lockdown-ai.md "Turret deploy").</summary>
    public float PodRadius { get; init; } = 1.2f;
    public float PodDamage { get; init; } = 8f;
    // Live floor (from LiveFloorFromPhase)
    public int LiveFloorFromPhase { get; init; } = 2;
    /// <summary>The last boss phase with a live floor (Meltdown has none, 2026-11-13).</summary>
    public int LiveFloorUntilPhase { get; init; } = 99;
    public float LiveFloorEvery { get; init; } = 12f;
    public int LiveFloorWindup { get; init; } = 60;
    public int LiveFloorTicks { get; init; } = 180;
    public float StripeWidth { get; init; } = 2.5f;
    public float LaneWidth { get; init; } = 2f;
    public float LiveFloorDamage { get; init; } = 6f;
    /// <summary>The arena feature kind each live band is (N1 Issue 6).</summary>
    public string LiveFloorFeature { get; init; } = EngineFeatures.LiveFloor;
    // Purge ring (from PurgeFromPhase), right after each core window closes
    public int PurgeFromPhase { get; init; } = 2;
    public int PurgeWindup { get; init; } = 36;
    public float PurgeStart { get; init; } = 2f;
    public float PurgeMax { get; init; } = 24f;
    public float PurgeSpeed { get; init; } = 12f;
    public float PurgeDamage { get; init; } = 22f;
    /// <summary>By boss phase: also a purge ring every this many seconds (0 = only after a window closes). Meltdown: 5 s.</summary>
    public float[] PurgeEvery { get; init; } = [0f];
    /// <summary>Frames from the end of one attack to the next wind-up.</summary>
    public int GapTicks { get; init; } = 30;
}

/// <summary>
/// <c>behaviour/lockdown-ai</c> (M3 Issue 15; lockdown-ai.md attacks): the core's attacks, one at a time with a gap: a
/// Sweep laser (a 120° rotating beam through doors), Turret deploys (Sentry pods), from phase 3 a Live floor (striped
/// hazard bands with safe lanes in the busiest quadrant) and a Purge ring right after each core window closes. Live floor
/// and the purge ring never overlap; the sweep never fires during a ring. The terminals, doors and windows are the wave
/// director's (<c>objective/lockdown-ai</c>).
/// State: Phase = step, Timer = gap/sweep/ring age, Cooldown = sweep clock, A = deploy clock, B = the beam telegraph,
/// DirX/DirY = the sweep's start angle and span, C = the live-floor clock, Telegraph = the sector or ring outline.
/// </summary>
public sealed class LockdownAiBehaviour : EnemyBehaviour<LockdownAiAttackParams>
{
    public override string Id => "behaviour/lockdown-ai";

    private const int Idle = 0, SweepWind = 1, Sweeping = 2, RingWind = 3, Ring = 4, Floor = 5;

    private static float At(float[] v, int phase) => v[Math.Clamp(phase, 0, v.Length - 1)];

    protected override void Validate(LockdownAiAttackParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.DeployEnemy)) v.Error("deployEnemy", $"unknown enemy '{p.DeployEnemy}'");
        if (p.Pods.Length != 4) v.Error("pods", "needs 4 values (1-4 players up)");
        if (!(p.PodRadius > 0f) || p.PodDamage < 0f) v.Error("podRadius", "podRadius > 0, podDamage >= 0");
        if (p.StripeWidth <= 0f || p.LaneWidth < 2f) v.Error("laneWidth", "stripes > 0; safe lanes at least 2 u");
        if (!(p.LiveFloorEvery > 0f)) v.Error("liveFloorEvery", "must be > 0");
        if (!v.HasFeature(p.LiveFloorFeature)) v.Error("liveFloorFeature", $"unknown feature kind '{p.LiveFloorFeature}'");
        if (p.SweepEvery.Length == 0 || p.DeployEvery.Length == 0) v.Error("sweepEvery", "sweepEvery and deployEvery need at least one value");
    }

    protected override IEnumerable<int> WindupTicks(LockdownAiAttackParams p) => [p.SweepWindup, p.DeployWindup, p.LiveFloorWindup, p.PurgeWindup];
    protected override IEnumerable<int> RecoveryTicks(LockdownAiAttackParams p) => [p.GapTicks];

    protected override void Tick(LockdownAiAttackParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        int phase = ctx.BossPhase;
        ctx.Hold();
        s.Cooldown++; // the sweep clock (runs through other attacks)
        s.A++;        // the deploy clock
        s.C++;        // the live-floor clock
        switch (s.Phase)
        {
            case Idle:
                if (s.Timer > 0) { s.Timer--; break; }
                if (phase >= p.PurgeFromPhase && ctx.TakeShellClosed()) { StartRing(p, ref s, ctx); break; } // right after a window
                if (At(p.PurgeEvery, phase) > 0f && s.C >= At(p.PurgeEvery, phase) * SimConstants.TickRate) { s.C = 0; StartRing(p, ref s, ctx); break; }
                if (At(p.DeployEvery, phase) > 0f && s.A >= At(p.DeployEvery, phase) * SimConstants.TickRate) { Deploy(p, ref s, ctx); break; }
                if (phase >= p.LiveFloorFromPhase && phase <= p.LiveFloorUntilPhase && s.C >= p.LiveFloorEvery * SimConstants.TickRate) { s.C = 0; LiveFloor(p, ref s, ctx); break; }
                if (s.Cooldown >= At(p.SweepEvery, phase) * SimConstants.TickRate && ctx.TargetPlayer(out float px, out float py, out float d))
                    StartSweep(p, ref s, ctx, px, py, d);
                break;

            case SweepWind:
                if (!ctx.TelegraphReady(s.Telegraph)) break;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                s.Phase = Sweeping;
                s.Timer = 0;
                break;

            case Sweeping:
            {
                float t = Math.Min(1f, ++s.Timer / (float)p.SweepTicks);
                float angle = s.DirX + s.DirY * t;
                ctx.MoveTelegraph((int)s.B, ctx.X, ctx.Y, SimMath.Cos(angle), SimMath.Sin(angle));
                ctx.HitPlayersInTelegraph((int)s.B, p.SweepDamage, DamageKind.Hit);
                if (s.Timer < p.SweepTicks) break;
                ctx.EndTelegraph((int)s.B);
                s.Cooldown = 0;
                Done(p, ref s);
                break;
            }

            case RingWind:
                if (!ctx.TelegraphReady(s.Telegraph)) break;
                s.Phase = Ring;
                s.Timer = 0;
                break;

            case Ring:
            {
                float r = p.PurgeStart + p.PurgeSpeed * ++s.Timer / SimConstants.TickRate;
                ctx.HitPlayersInRing(s.Telegraph, r - 0.5f, r + 0.5f, p.PurgeDamage, DamageKind.Hit);
                if (r < p.PurgeMax) break;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                Done(p, ref s);
                break;
            }

            case Floor:
                if (--s.Timer > 0) break; // the floor is live (world-owned zones); no ring or sweep meanwhile
                Done(p, ref s);
                break;
        }
    }

    /// <summary>A phase with no live floor (Meltdown) ends the one still running, warning or live, instead of letting it
    /// carry on into that phase (user 2026-11-17: "the area effect that lingered").</summary>
    protected override void OnBossPhase(LockdownAiAttackParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (ctx.BossPhase > p.LiveFloorUntilPhase) ctx.EndFeatures();
    }

    private static void Done(LockdownAiAttackParams p, ref BehaviourState s)
    {
        s.Phase = Idle;
        s.Timer = p.GapTicks;
    }

    private static void StartSweep(LockdownAiAttackParams p, ref BehaviourState s, IEnemyContext ctx, float px, float py, float d)
    {
        float aim = d > 1e-4f ? SimMath.Atan2(py - ctx.Y, px - ctx.X) : 0f, half = p.SweepHalfDegrees * MathF.PI / 180f;
        s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Arc, SimMath.Cos(aim), SimMath.Sin(aim), p.SweepRadius, half, p.SweepWindup);
        s.DirX = aim - half;
        s.DirY = 2f * half;
        s.B = ctx.BeginTelegraph(TelegraphShape.Line, SimMath.Cos(s.DirX), SimMath.Sin(s.DirX), p.SweepRadius, p.SweepWidth, p.SweepWindup);
        ctx.SetTelegraphSweep(s.Telegraph, s.DirX, s.DirY); // presentation: where the beam starts and which way it turns (G4)
        ctx.SetTelegraphSweep((int)s.B, s.DirX, s.DirY);
        s.Phase = SweepWind;
    }

    private static void StartRing(LockdownAiAttackParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Circle, 1f, 0f, p.PurgeMax, 0f, p.PurgeWindup);
        ctx.SetTelegraphRing(s.Telegraph, p.PurgeStart); // the ring charges at the core, then travels (shown by the decal)
        s.Phase = RingWind;
    }

    private static void Deploy(LockdownAiAttackParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        int pods = p.Pods[Math.Clamp(ctx.PlayersUp, 1, 4) - 1];
        for (int i = 0; i < pods; i++)
        {
            (float x, float y) = ctx.FreePoint(4f);
            ctx.DelayedBurstAt(x, y, p.PodRadius, p.DeployWindup, p.PodDamage, DamageKind.Hit); // the ring marker, then the impact
            ctx.SpawnAdd(p.DeployEnemy, x, y, p.DeployWindup);
        }
        s.A = 0;
        s.Timer = p.DeployWindup + p.GapTicks;
    }

    /// <summary>Live floor: horizontal live stripes across the busiest quadrant with safe lanes between (≥ 2 lanes).</summary>
    private static void LiveFloor(LockdownAiAttackParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (!ctx.TargetPlayer(out float px, out float py, out _)) return;
        (float hw, float hd) = ctx.ArenaHalfSize;
        float x0 = px >= 0f ? 2f : -hw, x1 = px >= 0f ? hw : -2f; // the target's quadrant, clear of the core
        float y0 = py >= 0f ? 2f : -hd, y1 = py >= 0f ? hd : -2f;
        for (float y = y0 + p.LaneWidth; y + p.StripeWidth <= y1 - p.LaneWidth + 1e-3f; y += p.StripeWidth + p.LaneWidth)
            ctx.AddFeature(p.LiveFloorFeature, x0, y, x1, y + p.StripeWidth, p.LiveFloorWindup, p.LiveFloorTicks, p.LiveFloorDamage);
        s.Phase = Floor;
        s.Timer = p.LiveFloorWindup + p.LiveFloorTicks;
    }
}
