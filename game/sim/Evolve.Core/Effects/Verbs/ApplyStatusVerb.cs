namespace Evolve.Core.Effects.Verbs;

public sealed record ApplyStatusParams
{
    public required string Status { get; init; }
    public int Stacks { get; init; } = 1;
}

/// <summary><c>verb/apply-status</c>: adds stacks of a status to the event's target, credited to the event's source player.</summary>
public sealed class ApplyStatusVerb : EffectVerb<ApplyStatusParams>
{
    public override string Id => "verb/apply-status";

    protected override void Validate(ApplyStatusParams p, ParamValidation v)
    {
        if (!v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}' (add it to registries/statuses.json first)");
        if (p.Stacks < 1) v.Error("stacks", "must be >= 1");
    }

    protected override void Execute(ApplyStatusParams p, IEffectContext ctx)
    {
        EffectEvent ev = ctx.Event;
        if (ev.Target < 0) return;
        ctx.ApplyStatus(ev.Target, p.Status, ev.Source, ev.Weapon, p.Stacks);
    }
}
