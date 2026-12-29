using Evolve.Core.Effects;

namespace Evolve.Core.Enemies;

public sealed record SitOnSpotParams
{
    /// <summary>The share of the objective's progress it takes away while it sits (0 = it is only in the way).</summary>
    public float Share { get; init; }
    /// <summary>Moved this far from its spot it gets up and has to walk back.</summary>
    public float ShoveDistance { get; init; } = 2.5f;
    /// <summary>Moved less than that, it shuffles back once nothing has moved it for this long; until then pushes add up.</summary>
    public int ShoveTicks { get; init; } = 180;
    /// <summary>Getting up takes this long.</summary>
    public int StandTicks { get; init; } = 45;
}

/// <summary>
/// <c>behaviour/sit-on-spot</c> (ballast.md): walks to one of the objective's spots (Ascend: the middle of the deck; Hold: a zone that
/// isn't full), sits down and stays until something shoves it off. Every enemy takes a spot of its own. Without a free spot it chases.
/// List an attack after it (<c>behaviour/sweep</c> with <c>onlySitting</c>). Being frozen or stunned doesn't get it up.
/// Timer = still getting up; A = ticks since it was moved; B, C = where it was last tick.
/// </summary>
public sealed class SitOnSpotBehaviour : EnemyBehaviour<SitOnSpotParams>
{
    private const float Arrived = 0.25f, Nudged = 0.4f;

    public override string Id => "behaviour/sit-on-spot";

    protected override void Validate(SitOnSpotParams p, ParamValidation v)
    {
        if (p.Share is < 0f or > 1f) v.Error("share", "must be 0-1");
        if (!(p.ShoveDistance > Nudged)) v.Error("shoveDistance", $"must be above {Nudged}");
        if (p.ShoveTicks < 0 || p.StandTicks < 0) v.Error("standTicks", "timers must be >= 0");
    }

    protected override void Tick(SitOnSpotParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (!ctx.TakeSpot(out float x, out float y))
        {
            ctx.SitDown(false);
            ctx.MoveAlongFlow();
            return;
        }
        float dx = x - ctx.X, dy = y - ctx.Y, away = dx * dx + dy * dy;
        if (ctx.Sitting)
        {
            if (away >= p.ShoveDistance * p.ShoveDistance)
            {
                ctx.SitDown(false);
                s.Timer = p.StandTicks;
                ctx.Hold();
                return;
            }
            bool moved = (s.B - ctx.X) * (s.B - ctx.X) + (s.C - ctx.Y) * (s.C - ctx.Y) > 0.2f * 0.2f;
            (s.A, s.B, s.C) = (moved ? 0f : s.A + 1f, ctx.X, ctx.Y);
            if (away > Nudged * Nudged && s.A >= p.ShoveTicks) ctx.MoveToSpot(0.5f);
            else ctx.Hold();
            return;
        }
        if (s.Timer > 0)
        {
            s.Timer--;
            ctx.Hold();
            return;
        }
        if (away > Arrived * Arrived)
        {
            ctx.MoveToSpot(1f);
            return;
        }
        ctx.SitDown(true, p.Share);
        (s.A, s.B, s.C) = (0f, ctx.X, ctx.Y);
        ctx.Hold();
    }
}
