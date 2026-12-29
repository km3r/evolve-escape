namespace Evolve.Core.Effects.Verbs;

public sealed record HealParams
{
    /// <summary>HP healed.</summary>
    public required float Amount { get; init; }
}

/// <summary><c>verb/heal</c> (Q-220: Cauterizer): the event's player gains HP, never past their max.</summary>
public sealed class HealVerb : EffectVerb<HealParams>
{
    public override string Id => "verb/heal";

    protected override void Validate(HealParams p, ParamValidation v)
    {
        if (!(p.Amount > 0f)) v.Error("amount", "must be > 0");
    }

    protected override void Execute(HealParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0) return;
        float healed = ctx.HealPlayer(ctx.Event.Source, p.Amount);
        if (ctx.LogEnabled) ctx.Log($"heal {healed:0.#}");
    }
}

public sealed record SpreadStatusParams
{
    public required string Status { get; init; }
    /// <summary>The nearest other enemies that get it.</summary>
    public required int Count { get; init; }
    public required float Radius { get; init; }
    /// <summary>Stacks each gets (0 = as many as the event's target has).</summary>
    public int Stacks { get; init; }
}

/// <summary><c>verb/spread-status</c> (Q-220: Contagion Grips, Carrier): copies a status from the event's target to enemies near it.</summary>
public sealed class SpreadStatusVerb : EffectVerb<SpreadStatusParams>
{
    public override string Id => "verb/spread-status";

    protected override void Validate(SpreadStatusParams p, ParamValidation v)
    {
        if (!v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}'");
        if (p.Count is < 1 or > 12) v.Error("count", "must be 1-12");
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Stacks < 0) v.Error("stacks", "must be >= 0");
    }

    protected override void Execute(SpreadStatusParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0 || ctx.Event.Target < 0) return;
        int n = ctx.SpreadStatus(p.Status, p.Count, p.Radius, p.Stacks);
        if (ctx.LogEnabled) ctx.Log($"spread {p.Status} to {n}");
    }
}
