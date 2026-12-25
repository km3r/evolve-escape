using System;

namespace Evolve.Core.Effects.Verbs;

public sealed record FeatureAddParams
{
    /// <summary>A <c>feature/…</c> kind (<c>features/</c>, or an engine kind).</summary>
    public required string Feature { get; init; }
    /// <summary>A circle of this radius at the event's position; or give <see cref="HalfSize"/>.</summary>
    public float Radius { get; init; }
    /// <summary>A rectangle [half width, half depth] centred on the event's position.</summary>
    public float[]? HalfSize { get; init; }
    /// <summary>Extra warning frames (the kind's <c>warningFrames</c> is the minimum).</summary>
    public int WarningFrames { get; init; }
    /// <summary>Frames it stays on (-1 = until the wave ends or <c>verb/feature-set</c> ends it).</summary>
    public int Frames { get; init; } = -1;
    /// <summary>A name <c>verb/feature-set</c> can address.</summary>
    public string? Handle { get; init; }
    /// <summary>Overrides the kind's hurt amount (its unit: damage per tick or max HP share per second).</summary>
    public float? Damage { get; init; }
}

/// <summary>
/// <c>verb/feature-add</c> (ADR-0004 §8, N1 Issue 6): places an arena feature at the event's position: a circle
/// (<c>radius</c>) or a rectangle (<c>halfSize</c>). It warns for the kind's frames, then is on for <c>frames</c>.
/// Over <c>encounters.maxFeatures</c> it is dropped.
/// </summary>
public sealed class FeatureAddVerb : EffectVerb<FeatureAddParams>
{
    public override string Id => "verb/feature-add";
    public override VerbContexts Contexts => VerbContexts.Both;

    protected override void Validate(FeatureAddParams p, ParamValidation v)
    {
        if (!v.HasFeature(p.Feature)) v.Error("feature", $"unknown feature kind '{p.Feature}' (add features/<name>.json)");
        bool circle = p.Radius > 0f, rect = p.HalfSize != null;
        if (circle == rect) v.Error("radius", "give radius > 0 or halfSize [w, d], not both");
        if (p.HalfSize is float[] h && (h.Length != 2 || !(h[0] > 0f) || !(h[1] > 0f))) v.Error("halfSize", "[half width, half depth], both > 0");
        if (p.Radius < 0f) v.Error("radius", "must be >= 0");
        if (p.WarningFrames < 0) v.Error("warningFrames", "must be >= 0");
        if (p.Frames is < -1 or 0) v.Error("frames", "> 0, or -1 for until the wave ends");
        if (p.Damage is float d && !(d > 0f)) v.Error("damage", "must be > 0");
    }

    protected override void Execute(FeatureAddParams p, IEffectContext ctx)
    {
        EffectEvent e = ctx.Event;
        (float hw, float hd) = p.HalfSize is { Length: 2 } h ? (h[0], h[1]) : (p.Radius, p.Radius);
        ctx.AddFeature(p.Feature, e.X - hw, e.Y - hd, e.X + hw, e.Y + hd, p.HalfSize == null ? p.Radius : 0f, p.WarningFrames, p.Frames, p.Handle, p.Damage);
    }
}

public sealed record FeatureSetParams
{
    /// <summary>The handle given to <c>verb/feature-add</c> (or a static feature).</summary>
    public required string Handle { get; init; }
    /// <summary><c>drop</c> (warn, then gone) or <c>end</c> (gone now).</summary>
    public required string Op { get; init; }
}

/// <summary><c>verb/feature-set</c> (ADR-0004 §8, N1 Issue 6): changes every feature with a handle: <c>drop</c> or <c>end</c>.</summary>
public sealed class FeatureSetVerb : EffectVerb<FeatureSetParams>
{
    public override string Id => "verb/feature-set";
    public override VerbContexts Contexts => VerbContexts.Both;

    protected override void Validate(FeatureSetParams p, ParamValidation v)
    {
        if (string.IsNullOrWhiteSpace(p.Handle)) v.Error("handle", "needs a handle");
        if (p.Op is not ("drop" or "end")) v.Error("op", "drop | end (raise isn't built: a dropped feature is gone, so nothing is left to raise)");
    }

    protected override void Execute(FeatureSetParams p, IEffectContext ctx) => ctx.SetFeature(p.Handle, p.Op);
}
