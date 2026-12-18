namespace Evolve.Core.Effects.Verbs;

public sealed record PlayCueParams
{
    /// <summary>A cue ID from <c>registries/cues.json</c> (unknown IDs fail validation: the registry is closed).</summary>
    public required string Cue { get; init; }
    /// <summary>The cue's value (the event's amount); its meaning is the cue's (see its <c>description</c>).</summary>
    public float Value { get; init; }
}

/// <summary>
/// <c>verb/play-cue</c> (N1 Issue 5, ADR-0004 §8): raises a named sim cue at the event's position, with the event's
/// target as the subject and its player as the owner. Presentation only: the sim and its hash never read it back, so
/// data can add a sound or visual beat without code.
/// </summary>
public sealed class PlayCueVerb : EffectVerb<PlayCueParams>
{
    public override string Id => "verb/play-cue";
    public override VerbContexts Contexts => VerbContexts.Both;

    protected override void Validate(PlayCueParams p, ParamValidation v)
    {
        if (!v.HasCue(p.Cue)) v.Error("cue", $"unknown cue '{p.Cue}' (add it to registries/cues.json)");
    }

    protected override void Execute(PlayCueParams p, IEffectContext ctx) => ctx.PlayCue(p.Cue, p.Value);
}
