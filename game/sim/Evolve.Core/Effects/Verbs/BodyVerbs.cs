namespace Evolve.Core.Effects.Verbs;

public sealed record HealParams
{
    /// <summary>HP the player gains (0 = only teammates).</summary>
    public required float Amount { get; init; }
    /// <summary>HP teammates within <see cref="Radius"/> gain.</summary>
    public float Ally { get; init; }
    public float Radius { get; init; }
    /// <summary>Only the nearest teammate who is hurt.</summary>
    public bool Nearest { get; init; }
    /// <summary>One heal for whoever has lost the largest share of their HP, the player included: <see cref="Amount"/> for the player, <see cref="Ally"/> for a teammate.</summary>
    public bool MostHurt { get; init; }
    /// <summary>With <see cref="MostHurt"/>: ticks a healed player is passed over by everyone else's heal of this kind, so several never add up on one player.</summary>
    public int RestFrames { get; init; }
    /// <summary>Both amounts grow by one of the player's stats: × (1 + it) (Support power).</summary>
    public string? ScaleStat { get; init; }
}

/// <summary><c>verb/heal</c> (Q-220: Cauterizer, Cardio): the event's player and teammates near them gain HP, never past their max.</summary>
public sealed class HealVerb : EffectVerb<HealParams>
{
    public override string Id => "verb/heal";

    protected override void Validate(HealParams p, ParamValidation v)
    {
        if (p.Amount < 0f || p.Ally < 0f || !(p.Amount + p.Ally > 0f)) v.Error("amount", "amount and ally must be >= 0, and one of them above 0");
        if (p.MostHurt && p.Nearest) v.Error("mostHurt", "nearest or mostHurt, not both");
        if (p.RestFrames < 0 || p.RestFrames > 0 && !p.MostHurt) v.Error("restFrames", "must be >= 0, and only with mostHurt");
        if (p.Ally > 0f != p.Radius > 0f) v.Error("radius", "ally and radius go together");
        if (p.ScaleStat != null && !v.HasStat(p.ScaleStat)) v.Error("scaleStat", $"unknown stat '{p.ScaleStat}'");
    }

    protected override void Execute(HealParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0) return;
        int slot = ctx.Event.Source;
        float scale = p.ScaleStat != null ? 1f + ctx.PlayerStat(slot, p.ScaleStat) : 1f;
        float healed = p.MostHurt ? ctx.HealMostHurt(slot, p.Amount * scale, p.Ally * scale, p.Radius, p.RestFrames) : ctx.HealPlayer(slot, p.Amount * scale) + ctx.HealAllies(slot, p.Ally * scale, p.Radius, p.Nearest);
        if (ctx.LogEnabled) ctx.Log($"heal {healed:0.#}");
    }
}

public sealed record SpreadStatusParams
{
    /// <summary>null = every element's status the target has, each as strong as it was there (Patient Zero).</summary>
    public string? Status { get; init; }
    /// <summary>The nearest other enemies that get it.</summary>
    public required int Count { get; init; }
    public required float Radius { get; init; }
    /// <summary>Stacks each gets (0 = as many as the event's target has).</summary>
    public int Stacks { get; init; }
}

/// <summary><c>verb/spread-status</c> (Q-220: Contagion Grips, Carrier, Patient Zero): copies a status from the event's target to enemies near it.</summary>
public sealed class SpreadStatusVerb : EffectVerb<SpreadStatusParams>
{
    public override string Id => "verb/spread-status";

    protected override void Validate(SpreadStatusParams p, ParamValidation v)
    {
        if (p.Status != null && !v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}'");
        if (p.Count is < 1 or > 12) v.Error("count", "must be 1-12");
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Stacks < 0) v.Error("stacks", "must be >= 0");
    }

    protected override void Execute(SpreadStatusParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0 || ctx.Event.Target < 0) return;
        int n = ctx.SpreadStatus(p.Status, p.Count, p.Radius, p.Stacks);
        if (ctx.LogEnabled) ctx.Log($"spread {p.Status ?? "every element"} to {n}");
    }
}
