using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

// Biome 2 enemies: the Burrower and the Mender. Numbers come from enemy data; specs in docs/design/content/enemies/.

public sealed record BurrowParams
{
    /// <summary>Above ground and hittable while it digs in.</summary>
    public int DigInTicks { get; init; } = 24;
    /// <summary>Underground at most this long, so nobody waits for it.</summary>
    public int TunnelTicks { get; init; } = 180;
    /// <summary>This close to its target it stops and cracks the ground.</summary>
    public float SurfaceRange { get; init; } = 1f;
    public required int WindupTicks { get; init; }
    public float Radius { get; init; } = 2f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    public float Knockback { get; init; } = 1f;
    /// <summary>Above ground, not moving, after the burst: the punish window.</summary>
    public int RecoveryTicks { get; init; } = 100;
}

/// <summary>
/// <c>behaviour/burrow</c> (Burrower): digs in, tunnels along the flow field out of reach, cracks the ground under its
/// target, bursts out and sits there exposed. Phases: 0 dig in, 1 tunnel, 2 crack, 3 exposed.
/// </summary>
public sealed class BurrowBehaviour : EnemyBehaviour<BurrowParams>
{
    public override string Id => "behaviour/burrow";

    protected override void Validate(BurrowParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
        if (p.DigInTicks < 1 || p.TunnelTicks < 1) v.Error("tunnelTicks", "timers must be >= 1");
    }

    protected override IEnumerable<int> WindupTicks(BurrowParams p) => [p.WindupTicks];
    protected override IEnumerable<int> RecoveryTicks(BurrowParams p) => [p.RecoveryTicks];

    protected override void Tick(BurrowParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        switch (s.Phase)
        {
            case 0:
                ctx.Hold();
                if (s.Cooldown > 0) { s.Cooldown--; return; } // knocked out of it: a moment before it tries again
                if (++s.Timer < p.DigInTicks) return;
                s.Phase = 1;
                s.Timer = p.TunnelTicks;
                ctx.SetUnderground(true);
                return;
            case 1:
                ctx.MoveAlongFlow();
                bool there = ctx.TargetPlayer(out _, out _, out float d) && d <= p.SurfaceRange;
                if (--s.Timer > 0 && !(there && ctx.CanStartAttack)) return;
                ctx.Hold();
                if (!ctx.OnScreen) // no attack starts where nobody can see it: it just comes up
                {
                    ctx.SetUnderground(false);
                    s.Phase = 3;
                    s.Timer = p.RecoveryTicks;
                    return;
                }
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Circle, 0f, 1f, p.Radius, 0f, p.WindupTicks);
                s.Phase = 2;
                return;
            case 2:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                ctx.SetUnderground(false);
                ctx.HitPlayersInTelegraph(s.Telegraph, p.Damage, p.Kind, p.Knockback);
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                s.Phase = 3;
                s.Timer = p.RecoveryTicks;
                return;
            case 3:
                ctx.Hold();
                if (--s.Timer > 0) return;
                s.Phase = 0;
                s.Timer = 0;
                return;
        }
    }
}

public sealed record HealTetherParams
{
    public float Range { get; init; } = 7f;
    /// <summary>The cord snaps when they are further apart than this.</summary>
    public float BreakRange { get; init; } = 9f;
    /// <summary>Only an enemy that has lost at least this share of its HP.</summary>
    public float MinLost { get; init; } = 0.15f;
    public int ChargeTicks { get; init; } = 45;
    /// <summary>Share of max HP a second.</summary>
    public required float SharePerSecond { get; init; }
    public float MaxPerSecond { get; init; } = 20f;
    /// <summary>Elites get this share of the healing.</summary>
    public float EliteShare { get; init; } = 0.5f;
    public int CooldownTicks { get; init; } = 120;
}

/// <summary>
/// <c>behaviour/heal-tether</c> (Mender): picks the most hurt enemy near it, charges, then ties a cord to it and heals it
/// until it is full, dead or too far, or the Mender is stopped. Not an attack: no telegraph.
/// Phases: 0 idle, 1 charging, 2 healing (A = the enemy's id).
/// </summary>
public sealed class HealTetherBehaviour : EnemyBehaviour<HealTetherParams>
{
    public override string Id => "behaviour/heal-tether";

    protected override void Validate(HealTetherParams p, ParamValidation v)
    {
        if (!(p.Range > 0f) || p.BreakRange < p.Range) v.Error("breakRange", "needs 0 < range <= breakRange");
        if (!(p.SharePerSecond > 0f) || !(p.MaxPerSecond > 0f)) v.Error("sharePerSecond", "healing must be > 0");
        if (p.MinLost is < 0f or >= 1f) v.Error("minLost", "must be 0 to 1");
        if (p.ChargeTicks < 1 || p.CooldownTicks < 0) v.Error("chargeTicks", "timers must be >= 1");
    }

    protected override void Tick(HealTetherParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (s.Phase == 0)
        {
            ctx.SetCord(-1, false);
            if (s.Cooldown > 0) { s.Cooldown--; return; }
            int id = ctx.MostHurtAlly(p.Range, p.MinLost);
            if (id < 0) return;
            s.A = id;
            s.Timer = p.ChargeTicks;
            s.Phase = 1;
        }
        bool healing = s.Phase == 2;
        if (!ctx.AllyInReach((int)s.A, p.BreakRange))
        {
            s.Phase = 0;
            s.Cooldown = p.CooldownTicks;
            ctx.SetCord(-1, false);
            return;
        }
        ctx.SetCord((int)s.A, healing);
        if (!healing)
        {
            if (--s.Timer <= 0) s.Phase = 2;
            return;
        }
        if (ctx.HealAlly((int)s.A, p.SharePerSecond, p.MaxPerSecond, p.EliteShare)) return;
        s.Phase = 0; // full
        s.Cooldown = p.CooldownTicks;
        ctx.SetCord(-1, false);
    }
}
