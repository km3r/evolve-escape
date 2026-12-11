using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

public sealed record WardenParams
{
    // Sweep beam (phases 1–2) and twin sweep (the last phase)
    public int SweepWindup { get; init; } = 40;
    public float SweepRadius { get; init; } = 12f;
    /// <summary>Half the swept angle by boss phase (degrees): 90 = a 180° sweep.</summary>
    public float[] SweepHalfDegrees { get; init; } = [90f, 135f, 90f];
    /// <summary>Frames the beam takes to cross the sector, by phase.</summary>
    public int[] SweepTicks { get; init; } = [72, 90, 90];
    public float SweepWidth { get; init; } = 0.6f;
    public float SweepDamage { get; init; } = 18f;
    /// <summary>From this phase on, the sweep is two opposite beams turning 180° (twin sweep).</summary>
    public int TwinFromPhase { get; init; } = 2;
    // Overheat after every sweep (Q-095: kept)
    public float OverheatBonus { get; init; } = 0.25f;
    public int OverheatTicks { get; init; } = 60;
    // Ram charge
    public int ChargeWindup { get; init; } = 45;
    public int ChainWindup { get; init; } = 30;
    public float ChargeSpeed { get; init; } = 16f;
    public float ChargeWidth { get; init; } = 2.4f;
    public float ChargeMax { get; init; } = 26f;
    public float ChargeDamage { get; init; } = 28f;
    public int WallRecovery { get; init; } = 60;
    /// <summary>A charge into a pillar breaks it and recovers faster than a wall (warden-unit.md: 40 f).</summary>
    public int PillarRecovery { get; init; } = 40;
    public int MissRecovery { get; init; } = 30;
    /// <summary>Jammed (warden-unit.md, 2026-11-13): a charge stopped by a wall (not a pillar, not mid-chain) makes it take this much more damage for its wall recovery. 0 = off.</summary>
    public float JamBonus { get; init; }
    /// <summary>From this phase on, charges come in chains of <see cref="ChainLength"/>.</summary>
    public int ChainFromPhase { get; init; } = 2;
    public int ChainLength { get; init; } = 3;
    // Shock ring at the charge's stop point
    public int RingFromPhase { get; init; } = 1;
    public int RingWindup { get; init; } = 36;
    public float RingStart { get; init; } = 1.5f;
    public float RingMax { get; init; } = 10f;
    public float RingSpeed { get; init; } = 9f;
    public float RingDamage { get; init; } = 16f;
    // Sentry deploy at the start of these phases
    public int[] DeployPhases { get; init; } = [0, 1];
    public int DeployWindup { get; init; } = 45;
    public required string DeployEnemy { get; init; }
    /// <summary>Pods per deploy by players up (A, Q-097).</summary>
    public int[] Pods { get; init; } = [2, 2, 3, 3];
    /// <summary>Frames between attacks by phase.</summary>
    public int[] GapTicks { get; init; } = [45, 45, 30];
}

/// <summary>
/// <c>behaviour/warden-unit</c> (M3 Issue 13; docs/design/content/bosses/warden-unit.md): the Biome 1 mini-boss. One attack
/// in flight at a time: Sweep beam (rotating; Overheat after it), Ram charge (a lane to the first wall; chains of 3 in the
/// last phase), a Shock ring at the charge's stop point (from phase 2), Sentry pods at the start of phases 1–2. Choice: no
/// line of sight → charge; in sweep reach → sweep; else charge; never the same attack three times running. Walks between.
/// State: Phase = step, A = attack history (last + 4 × repeats + 16 × deployed-phase mask), B = beam / ring telegraph,
/// Cooldown = the gap, the second twin beam or the ring age, DirX/DirY = the charge direction or the sweep's start angle and span.
/// </summary>
public sealed class WardenBehaviour : EnemyBehaviour<WardenParams>
{
    public override string Id => "behaviour/warden-unit";

    private const int Idle = 0, SweepWind = 1, Sweeping = 2, ChargeWind = 3, Charging = 4, Recovering = 5;

    private static T At<T>(T[] values, int phase) => values[Math.Clamp(phase, 0, values.Length - 1)];

    protected override void Validate(WardenParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.DeployEnemy)) v.Error("deployEnemy", $"unknown enemy '{p.DeployEnemy}'");
        if (p.Pods.Length != 4) v.Error("pods", "needs 4 values (1-4 players up)");
        if (p.SweepHalfDegrees.Length == 0 || p.SweepTicks.Length == 0 || p.GapTicks.Length == 0) v.Error("sweepTicks", "phase arrays need values");
        if (p.ChargeSpeed <= 0f || p.RingSpeed <= 0f) v.Error("chargeSpeed", "speeds must be > 0");
    }

    protected override IEnumerable<int> WindupTicks(WardenParams p) => [p.SweepWindup, p.ChargeWindup, p.ChainWindup, p.RingWindup, p.DeployWindup];
    protected override IEnumerable<int> RecoveryTicks(WardenParams p) => [p.OverheatTicks, p.WallRecovery, p.MissRecovery, p.PillarRecovery];

    private static int Last(float a) => (int)a % 4;
    private static int Repeats(float a) => (int)a / 4 % 4;
    private static int Deployed(float a) => (int)a / 16;
    private static float History(int last, int repeats, int deployed) => last + 4 * repeats + 16 * deployed;

    protected override void Tick(WardenParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        int phase = ctx.BossPhase;
        switch (s.Phase)
        {
            case Idle:
                if (Array.IndexOf(p.DeployPhases, phase) >= 0 && (Deployed(s.A) & (1 << phase)) == 0)
                {
                    Deploy(p, ref s, ctx, phase);
                    return;
                }
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    ctx.MoveAlongFlow();
                    return;
                }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || !ctx.CanStartAttack)
                {
                    ctx.MoveAlongFlow();
                    return;
                }
                // Co-op (M5 Issue 5): a charge never goes at the same player twice in a row while 2+ are up. The sweep keeps
                // aiming at the current target.
                int lastCharged = (int)s.C >> 8 is int lc && lc > 0 ? lc - 1 : -1;
                int chargeSlot = -1;
                float cx0 = px, cy0 = py, cd0 = d;
                if (ctx.PlayersUp >= 2 && lastCharged >= 0 && ctx.TargetPlayerExcluding(1 << lastCharged, out float ex, out float ey, out float ed, out chargeSlot))
                    (cx0, cy0, cd0) = (ex, ey, ed);
                bool sweep = ctx.ClearShot(px, py) && d <= p.SweepRadius;
                int last = Last(s.A), reps = Repeats(s.A);
                if (reps >= 1 && last == (sweep ? 1 : 2)) sweep = !sweep; // never the same attack three times in a row
                if (sweep) StartSweep(p, ref s, ctx, phase, px, py, d);
                else
                {
                    if (chargeSlot < 0) ctx.TargetPlayerExcluding(0, out cx0, out cy0, out cd0, out chargeSlot); // the enemy's own pick
                    s.C = (chargeSlot + 1 << 8) | (chargeSlot >= 0 ? 1 << chargeSlot : 0); // last charged slot + this chain's victims
                    StartCharge(p, ref s, ctx, cx0, cy0, cd0, phase >= p.ChainFromPhase ? p.ChainLength : 1, p.ChargeWindup);
                }
                int next = sweep ? 1 : 2;
                s.A = History(next, next == last ? Math.Min(3, reps + 1) : 0, Deployed(s.A));
                return;

            case SweepWind:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                s.Phase = Sweeping;
                s.Timer = 0;
                return;

            case Sweeping:
            {
                ctx.Hold();
                int total = At(p.SweepTicks, phase);
                float t = Math.Min(1f, ++s.Timer / (float)total);
                float angle = s.DirX + s.DirY * t;
                Beam(ctx, (int)s.B, angle, p);
                if (s.Cooldown >= 0) Beam(ctx, s.Cooldown, angle + MathF.PI, p); // twin: the opposite beam
                if (s.Timer < total) return;
                ctx.EndTelegraph((int)s.B);
                if (s.Cooldown >= 0) ctx.EndTelegraph(s.Cooldown);
                ctx.SetVulnerable(p.OverheatBonus, p.OverheatTicks); // Overheat: the punish window
                Recover(ref s, p.OverheatTicks, ringTelegraph: -1);
                return;
            }

            case ChargeWind:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                s.Phase = Charging;
                s.Cooldown = Math.Max(1, (int)MathF.Ceiling(s.B / p.ChargeSpeed * SimConstants.TickRate));
                return;

            case Charging:
                ctx.MoveDirection(s.DirX, s.DirY, p.ChargeSpeed, dash: true);
                ctx.HitPlayersNearBody(s.Telegraph, ctx.Radius + p.ChargeWidth * 0.5f, p.ChargeDamage, DamageKind.Hit); // as the body passes
                if (--s.Cooldown > 0) return;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                bool wall = s.B < p.ChargeMax - 0.1f;
                bool pillar = wall && ctx.BreakCover(ctx.X + s.DirX * (ctx.Radius + 0.6f), ctx.Y + s.DirY * (ctx.Radius + 0.6f), 0.7f);
                // The next link of a chain: a player not yet hit in it while there is one (so a chain covers min(A, 3) players);
                // once everyone up has been hit, anyone but the player just charged (never twice in a row).
                int victims = (int)s.C & 0xF, lastLink = ((int)s.C >> 8) - 1;
                if (s.Timer > 1 && ctx.TargetPlayerExcluding(victims, out float cx, out float cy, out float cd, out int linkSlot))
                {
                    if (linkSlot >= 0 && (victims & 1 << linkSlot) != 0) // everyone up was hit: start a new round
                    {
                        victims = lastLink >= 0 ? 1 << lastLink : 0;
                        if (ctx.PlayersUp >= 2 && lastLink >= 0) ctx.TargetPlayerExcluding(victims, out cx, out cy, out cd, out linkSlot);
                    }
                    if (linkSlot >= 0) s.C = ((linkSlot + 1) << 8) | victims | 1 << linkSlot;
                    StartCharge(p, ref s, ctx, cx, cy, cd, s.Timer - 1, p.ChainWindup);
                    return;
                }
                if (wall && !pillar && p.JamBonus > 0f) ctx.SetVulnerable(p.JamBonus, p.WallRecovery); // Jammed: the punish window
                int ring = phase >= p.RingFromPhase ? ctx.BeginTelegraph(TelegraphShape.Circle, 1f, 0f, p.RingMax, 0f, p.RingWindup) : -1;
                if (ring >= 0) ctx.SetTelegraphRing(ring, p.RingStart); // presentation: the ring's start radius
                Recover(ref s, pillar ? p.PillarRecovery : wall ? p.WallRecovery : p.MissRecovery, ring);
                return;

            case Recovering:
                ctx.Hold();
                if (s.B >= 0 && ctx.TelegraphReady((int)s.B))
                {
                    // The ring expands from its start radius at its speed; a player in the band is hit once.
                    float r = p.RingStart + p.RingSpeed * ++s.Cooldown / SimConstants.TickRate;
                    ctx.HitPlayersInRing((int)s.B, r - 0.5f, r + 0.5f, p.RingDamage, DamageKind.Hit);
                    if (r >= p.RingMax) { ctx.EndTelegraph((int)s.B); s.B = -1; }
                }
                if (--s.Timer > 0 || s.B >= 0) return;
                s.Phase = Idle;
                s.Cooldown = At(p.GapTicks, phase);
                return;
        }
    }

    private static void Beam(IEnemyContext ctx, int telegraph, float angle, WardenParams p)
    {
        float dx = SimMath.Cos(angle), dy = SimMath.Sin(angle);
        ctx.MoveTelegraph(telegraph, ctx.X, ctx.Y, dx, dy);
        ctx.HitPlayersInTelegraph(telegraph, p.SweepDamage, DamageKind.Hit);
    }

    private static void StartSweep(WardenParams p, ref BehaviourState s, IEnemyContext ctx, int phase, float px, float py, float d)
    {
        float aim = d > 1e-4f ? SimMath.Atan2(py - ctx.Y, px - ctx.X) : 0f;
        bool twin = phase >= p.TwinFromPhase;
        float half = (twin ? 90f : At(p.SweepHalfDegrees, phase)) * MathF.PI / 180f;
        // The sector shows the whole danger area (twin: everything, both start edges); beams start at the near edge.
        s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Arc, SimMath.Cos(aim), SimMath.Sin(aim), p.SweepRadius, twin ? MathF.PI : half, p.SweepWindup);
        s.DirX = aim - half;
        s.DirY = 2f * half;
        s.B = ctx.BeginTelegraph(TelegraphShape.Line, SimMath.Cos(s.DirX), SimMath.Sin(s.DirX), p.SweepRadius, p.SweepWidth, p.SweepWindup);
        s.Cooldown = twin ? ctx.BeginTelegraph(TelegraphShape.Line, -SimMath.Cos(s.DirX), -SimMath.Sin(s.DirX), p.SweepRadius, p.SweepWidth, p.SweepWindup) : -1;
        // Presentation: where each beam starts and which way it turns (G3, G4).
        ctx.SetTelegraphSweep(s.Telegraph, s.DirX, s.DirY, twin ? 2 : 1);
        ctx.SetTelegraphSweep((int)s.B, s.DirX, s.DirY);
        if (twin) ctx.SetTelegraphSweep(s.Cooldown, s.DirX + MathF.PI, s.DirY);
        s.Phase = SweepWind;
    }

    private static void StartCharge(WardenParams p, ref BehaviourState s, IEnemyContext ctx, float px, float py, float d, int links, int windup)
    {
        s.DirX = d > 1e-4f ? (px - ctx.X) / d : 1f;
        s.DirY = d > 1e-4f ? (py - ctx.Y) / d : 0f;
        s.B = MathF.Max(1f, ctx.RayLength(s.DirX, s.DirY, p.ChargeMax) - ctx.Radius);
        s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Line, s.DirX, s.DirY, s.B, p.ChargeWidth, windup);
        s.Timer = links;
        s.Phase = ChargeWind;
    }

    private static void Recover(ref BehaviourState s, int ticks, int ringTelegraph)
    {
        s.Phase = Recovering;
        s.Timer = ticks;
        s.B = ringTelegraph;
        s.Cooldown = 0;
    }

    private static void Deploy(WardenParams p, ref BehaviourState s, IEnemyContext ctx, int phase)
    {
        int pods = p.Pods[Math.Clamp(ctx.PlayersUp, 1, 4) - 1];
        for (int i = 0; i < pods; i++)
        {
            (float x, float y) = ctx.FreePoint(4f);
            ctx.SpawnAdd(p.DeployEnemy, x, y, p.DeployWindup); // the spawn marker is the landing ring
        }
        s.A = History(Last(s.A), Repeats(s.A), Deployed(s.A) | (1 << phase));
        Recover(ref s, p.DeployWindup, ringTelegraph: -1);
    }
}
