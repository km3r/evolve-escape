using Evolve.Core.Effects;

namespace Evolve.Core.Enemies;

public sealed record SeekObjectiveParams
{
    /// <summary>It starts working on the object this close to its body (from edge to edge).</summary>
    public float Reach { get; init; } = 0.3f;
    /// <summary>The first bite comes this long after it arrives, then one every so many ticks.</summary>
    public int StartTicks { get; init; } = 24;
    public int BiteTicks { get; init; } = 30;
    public float Damage { get; init; } = 2f;
    /// <summary>A hit from a player turns it on them for this long.</summary>
    public int AngerTicks { get; init; } = 180;
    public float SpeedScale { get; init; } = 1f;
}

/// <summary>
/// <c>behaviour/seek-objective</c> (cutter.md): goes for what the team guards (Ascend's engines) instead of the team, and damages it.
/// Any hit turns it on the players for a while. With nothing to go for it chases, so it is safe in every wave.
/// Phases: 0 on its way, 1 working, 2 after a player.
/// </summary>
public sealed class SeekObjectiveBehaviour : EnemyBehaviour<SeekObjectiveParams>
{
    public override string Id => "behaviour/seek-objective";

    protected override void Validate(SeekObjectiveParams p, ParamValidation v)
    {
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
        if (p.BiteTicks < 1 || p.StartTicks < 0 || p.AngerTicks < 0) v.Error("biteTicks", "bites at least 1 tick apart, other times >= 0");
        if (p.SpeedScale < 0f) v.Error("speedScale", "must be >= 0");
    }

    protected override void Tick(SeekObjectiveParams p, ref BehaviourState state, IEnemyContext ctx)
    {
        if (ctx.TicksSinceHit < p.AngerTicks || !ctx.GuardedInReach(out float distance))
        {
            (state.Phase, state.Timer) = (2, 0);
            ctx.MoveAlongFlow(p.SpeedScale);
            return;
        }
        if (distance > p.Reach)
        {
            (state.Phase, state.Timer) = (0, 0);
            ctx.MoveToGuarded(p.SpeedScale);
            return;
        }
        if (state.Phase != 1) (state.Phase, state.Timer) = (1, p.StartTicks);
        ctx.Hold();
        if (--state.Timer > 0) return;
        ctx.HurtGuarded(p.Damage);
        state.Timer = p.BiteTicks;
    }
}
