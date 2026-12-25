using System;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

public sealed record SplitOnDeathParams
{
    /// <summary>What it turns into. Give that enemy <c>countsForQuota: false</c> and no threat, XP or currency: this one's threat covers them.</summary>
    public required string EnemyId { get; init; }
    public int Count { get; init; } = 3;
    /// <summary>The children appear on a ring this far from the body's centre.</summary>
    public float RingRadius { get; init; } = 1.2f;
    /// <summary>The floor marker before they appear; they can't hurt or be hurt while it shows.</summary>
    public int MarkerTicks { get; init; } = 12;
}

/// <summary>
/// <c>behaviour/split-on-death</c> (Splitter): when it dies, from any cause, it leaves children on a ring. If its elite trait
/// leaves a burst, they wait for the burst to go off first. Movement and attacks come from other behaviours.
/// </summary>
public sealed class SplitOnDeathBehaviour : EnemyBehaviour<SplitOnDeathParams>, IEnemyBehaviour
{
    public override string Id => "behaviour/split-on-death";
    bool IEnemyBehaviour.OnEnvironmentDeath => true;

    protected override void Validate(SplitOnDeathParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.EnemyId)) v.Error("enemyId", $"unknown enemy '{p.EnemyId}'");
        if (p.Count is < 1 or > 8) v.Error("count", "must be 1-8");
        if (!(p.RingRadius > 0f)) v.Error("ringRadius", "must be > 0");
        if (p.MarkerTicks < 1) v.Error("markerTicks", "must be >= 1");
    }

    protected override void Tick(SplitOnDeathParams p, ref BehaviourState s, IEnemyContext ctx) { }

    protected override void OnKilled(SplitOnDeathParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        int burst = ctx.DeathBurstTicks;
        int marker = burst > 0 ? Math.Max(p.MarkerTicks, burst + 1) : p.MarkerTicks;
        float turn = ctx.EnemyId % 12 * (MathF.PI / 6f); // so a pack doesn't split in step
        for (int i = 0; i < p.Count; i++)
        {
            float a = turn + i * MathF.Tau / p.Count;
            ctx.SpawnChild(p.EnemyId, ctx.X + SimMath.Cos(a) * p.RingRadius, ctx.Y + SimMath.Sin(a) * p.RingRadius, marker);
        }
    }
}
