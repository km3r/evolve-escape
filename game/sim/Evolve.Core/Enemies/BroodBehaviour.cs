using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

public sealed record BroodParams
{
    /// <summary>What it births. Give that enemy <c>countsForQuota: false</c> and no threat, XP or currency: the spawner's threat covers them.</summary>
    public required string EnemyId { get; init; }
    public int Count { get; init; } = 2;
    /// <summary>Its own children alive at most (markers included); at the cap it waits.</summary>
    public int MaxOwned { get; init; } = 4;
    public int IntervalTicks { get; init; } = 240;
    /// <summary>The last part of the interval, when it glows: a brood is coming.</summary>
    public int GlowTicks { get; init; } = 30;
    /// <summary>The floor marker before the children appear.</summary>
    public int MarkerTicks { get; init; } = 30;
}

/// <summary>
/// <c>behaviour/brood</c> (Hive Node): every interval it glows, then births children on the side away from the nearest
/// player. Never more than its own cap, never past the wave's alive cap. Children outlive it. Freeze and stun pause it.
/// Phase 1 = glowing.
/// </summary>
public sealed class BroodBehaviour : EnemyBehaviour<BroodParams>
{
    public override string Id => "behaviour/brood";

    protected override void Validate(BroodParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.EnemyId)) v.Error("enemyId", $"unknown enemy '{p.EnemyId}'");
        if (p.Count is < 1 or > 8) v.Error("count", "must be 1-8");
        if (p.MaxOwned < p.Count) v.Error("maxOwned", "must be at least count");
        if (p.GlowTicks < 1 || p.IntervalTicks <= p.GlowTicks) v.Error("intervalTicks", "must be longer than glowTicks (>= 1)");
        if (p.MarkerTicks < 1) v.Error("markerTicks", "must be >= 1");
    }

    protected override void Tick(BroodParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        ctx.Hold();
        s.Timer++;
        if (s.Timer < p.IntervalTicks - p.GlowTicks) return;
        if (s.Phase == 0)
        {
            if (ctx.OwnAlive + p.Count > p.MaxOwned || ctx.AtAliveCap) { s.Timer--; return; } // full: it waits, dark
            s.Phase = 1;
        }
        if (s.Timer < p.IntervalTicks) return;
        s.Phase = 0;
        s.Timer = 0;
        float away = ctx.TargetPlayer(out float x, out float y, out _) ? SimMath.Atan2(ctx.Y - y, ctx.X - x) : 0f;
        float ring = ctx.Radius + 0.8f;
        for (int i = 0; i < p.Count; i++)
        {
            float a = away + (i - (p.Count - 1) * 0.5f) * 0.9f;
            ctx.SpawnOwnChild(p.EnemyId, ctx.X + SimMath.Cos(a) * ring, ctx.Y + SimMath.Sin(a) * ring, p.MarkerTicks);
        }
    }
}
