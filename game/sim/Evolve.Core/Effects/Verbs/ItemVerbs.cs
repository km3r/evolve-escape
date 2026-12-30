using System;

namespace Evolve.Core.Effects.Verbs;

public sealed record GrantCurrencyParams
{
    /// <summary>Share of the player's current wallet (Lockbox: 0.1), rounded down.</summary>
    public float Fraction { get; init; }
    /// <summary>A flat amount on top.</summary>
    public int Flat { get; init; }
    /// <summary>Cap per grant (0 = none).</summary>
    public int Max { get; init; }
}

/// <summary><c>verb/grant-currency</c> (M2 Issue 9): currency for the event's player, e.g. interest at wave end.</summary>
public sealed class GrantCurrencyVerb : EffectVerb<GrantCurrencyParams>
{
    public override string Id => "verb/grant-currency";

    protected override void Validate(GrantCurrencyParams p, ParamValidation v)
    {
        if (p.Fraction < 0f || p.Flat < 0 || p.Max < 0) v.Error("fraction", "fraction, flat and max must be >= 0");
    }

    protected override void Execute(GrantCurrencyParams p, IEffectContext ctx)
    {
        int slot = ctx.Event.Source;
        if (slot < 0) return;
        int amount = (int)MathF.Floor(ctx.PlayerCurrency(slot) * p.Fraction) + p.Flat;
        if (p.Max > 0) amount = Math.Min(amount, p.Max);
        if (amount > 0) ctx.GrantCurrency(slot, amount);
    }
}

public sealed record BounceHitParams
{
    public required float Range { get; init; }
    /// <summary>Share of the triggering hit's damage.</summary>
    public required float DamageShare { get; init; }
    /// <summary>How many times it jumps, each from the last enemy it hit to the nearest one it hasn't hit yet (Stormshot: 3). Every jump deals the same share.</summary>
    public int Jumps { get; init; } = 1;
    /// <summary>Units every enemy it jumps to is pulled toward the first one hit (Whaler: a pack ends up in a heap). 0 = none.</summary>
    public float Drag { get; init; }
}

/// <summary>
/// <c>verb/bounce-hit</c> (M2 Issue 9, Ricochet Rounds): the hit jumps to the nearest other enemy within range (line of
/// sight) for a share of its damage, as a follow-up that carries the weapon's element and never reacts. Once, or <c>jumps</c> times.
/// </summary>
public sealed class BounceHitVerb : EffectVerb<BounceHitParams>
{
    public override string Id => "verb/bounce-hit";

    protected override void Validate(BounceHitParams p, ParamValidation v)
    {
        if (!(p.Range > 0f)) v.Error("range", "must be > 0");
        if (p.DamageShare is <= 0f or > 1f) v.Error("damageShare", "must be in (0, 1]");
        if (p.Jumps is < 1 or > 6) v.Error("jumps", "must be 1-6");
        if (p.Drag is not (>= 0f and <= 12f)) v.Error("drag", "must be 0-12");
    }

    protected override void Execute(BounceHitParams p, IEffectContext ctx)
    {
        if (ctx.Event.Target < 0) return;
        ctx.BounceHit(p.Range, p.DamageShare, p.Jumps, p.Drag);
    }
}
