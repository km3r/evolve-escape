using System;
using Evolve.Core.Effects;

namespace Evolve.Core.Enemies;

public sealed record LiftDragParams
{
    /// <summary>The share of the lift's speed it takes away while hooked (the objective decides how low the total may go).</summary>
    public required float Share { get; init; }
    /// <summary>From firing the cable to being hooked.</summary>
    public int HookTicks { get; init; } = 60;
    /// <summary>Torn off (pushed, frozen, stunned): this long before it fires again.</summary>
    public int RehookTicks { get; init; } = 180;
    /// <summary>The hook lands on the deck this far towards the middle.</summary>
    public float CableLength { get; init; } = 2.4f;
    /// <summary>It fires once it has kept still for this long.</summary>
    public int SettleTicks { get; init; } = 12;
}

/// <summary>
/// <c>behaviour/lift-drag</c> (Hook Drone): once it is at its spot (list a movement behaviour before it) it hooks a cable to the
/// deck and holds the lift back until it dies or something moves it. No attack, no telegraph; harmless without a climb.
/// Phases: 0 getting there, 1 the cable is out, 2 hooked. A = 1 once it has fired, so an interruption costs it the re-hook time.
/// </summary>
public sealed class LiftDragBehaviour : EnemyBehaviour<LiftDragParams>
{
    public override string Id => "behaviour/lift-drag";

    protected override void Validate(LiftDragParams p, ParamValidation v)
    {
        if (p.Share is not (> 0f and <= 1f)) v.Error("share", "must be above 0, at most 1");
        if (p.HookTicks < 1 || p.RehookTicks < 0 || p.SettleTicks < 0) v.Error("hookTicks", "timers must be >= 0, hooking at least 1");
        if (!(p.CableLength > 0f)) v.Error("cableLength", "must be > 0");
    }

    protected override void Tick(LiftDragParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        if (s.Phase == 0)
        {
            if (s.A > 0f) (s.A, s.Cooldown) = (0f, Math.Max(s.Cooldown, p.RehookTicks)); // it had fired and something tore it off
            bool still = MathF.Abs(ctx.X - s.B) + MathF.Abs(ctx.Y - s.C) < 0.02f;
            (s.B, s.C) = (ctx.X, ctx.Y);
            s.Timer = still ? s.Timer + 1 : 0;
            if (s.Cooldown > 0) { s.Cooldown--; return; }
            if (s.Timer < p.SettleTicks) return;
            // Straight in from the nearest edge of the deck.
            (float hw, float hd) = ctx.ArenaHalfSize;
            bool side = hw - MathF.Abs(ctx.X) < hd - MathF.Abs(ctx.Y);
            (s.DirX, s.DirY) = side ? (-MathF.CopySign(1f, ctx.X), 0f) : (0f, -MathF.CopySign(1f, ctx.Y));
            (s.Phase, s.Timer, s.A) = (1, p.HookTicks, 1f);
        }
        ctx.Hold();
        if (s.Phase == 1 && --s.Timer <= 0) s.Phase = 2;
        ctx.HookTo(ctx.X + s.DirX * p.CableLength, ctx.Y + s.DirY * p.CableLength, s.Phase == 2 ? p.Share : 0f);
    }
}
