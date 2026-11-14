namespace Evolve.Core.Effects.Verbs;

public sealed record ApplyStatusParams
{
    public required string Status { get; init; }
    public int Stacks { get; init; } = 1;
    /// <summary>
    /// At most this many targets hold this effect's status per owner (M4 Issue 12, Spotter Lens: 1; G18). 0 = no limit.
    /// </summary>
    public int MaxActiveTargets { get; init; }
}

/// <summary><c>verb/apply-status</c>: adds stacks of a status to the event's target, credited to the event's source player.</summary>
public sealed class ApplyStatusVerb : EffectVerb<ApplyStatusParams>
{
    public override string Id => "verb/apply-status";

    protected override void Validate(ApplyStatusParams p, ParamValidation v)
    {
        if (!v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}' (add it to registries/statuses.json first)");
        if (p.Stacks < 1) v.Error("stacks", "must be >= 1");
        if (p.MaxActiveTargets < 0) v.Error("maxActiveTargets", "must be >= 0 (0 = no limit)");
    }

    protected override void Execute(ApplyStatusParams p, IEffectContext ctx)
    {
        EffectEvent ev = ctx.Event;
        if (ev.Target < 0) return;
        if (p.MaxActiveTargets > 0) ctx.ApplyStatusLimited(p.Status, p.Stacks, p.MaxActiveTargets);
        else ctx.ApplyStatus(ev.Target, p.Status, ev.Source, ev.Weapon, p.Stacks);
    }
}
