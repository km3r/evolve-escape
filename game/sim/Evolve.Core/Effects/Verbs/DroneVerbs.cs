namespace Evolve.Core.Effects.Verbs;

public sealed record SpawnDroneParams
{
    /// <summary>A deployable kind with a <c>drone</c> block (<c>registries/deployables.json</c>).</summary>
    public required string Kind { get; init; }
    public int Count { get; init; } = 1;
    /// <summary>How long it stays.</summary>
    public required int Frames { get; init; }
}

/// <summary>
/// <c>verb/spawn-drone</c> (Q-220: Hatchery Grips, Hive Spine, Drop Pods): drones beside the event's player, or a turret where
/// the event happened, for a while. Past the kind's maximum, the one that would leave first stays longer instead.
/// </summary>
public sealed class SpawnDroneVerb : EffectVerb<SpawnDroneParams>
{
    public override string Id => "verb/spawn-drone";

    protected override void Validate(SpawnDroneParams p, ParamValidation v)
    {
        if (!v.HasId(p.Kind)) v.Error("kind", $"'{p.Kind}' is not a deployable kind with a drone block (registries/deployables.json)");
        if (p.Count is < 1 or > 6) v.Error("count", "must be 1-6");
        if (p.Frames < 1) v.Error("frames", "must be >= 1");
    }

    protected override void Execute(SpawnDroneParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0) return;
        int n = ctx.SpawnDrone(p.Kind, p.Count, p.Frames);
        if (ctx.LogEnabled) ctx.Log($"{n} x {p.Kind}");
    }
}
