using System;
using Evolve.Core.Encounters.Patterns;

namespace Evolve.Core.Effects.Verbs;

/// <summary>
/// What a verb sees in a boss pattern's <c>do</c> step (ADR-0004 §8, encounter context): the effect context (the event is
/// at the boss: target = the boss, source = none), plus spawning, channels and adaptive values.
/// </summary>
public interface IEncounterContext : IEffectContext
{
    /// <summary>An adaptive number for the players up now, the run's player count and the boss phase.</summary>
    float Resolve(Adaptive value);

    /// <summary>A point inside the arena at least <paramref name="minPlayerDistance"/> from every player (enemy-AI stream).</summary>
    (float X, float Y) FreePoint(float minPlayerDistance);

    /// <summary>The boss's position.</summary>
    (float X, float Y) Self { get; }

    /// <summary>Queue an add at a point behind a spawn marker of <paramref name="markerFrames"/>.</summary>
    void SpawnAdd(string enemyId, float x, float y, int markerFrames);

    /// <summary>An owner-less circle hit at a point after <paramref name="windupFrames"/> (a pod's impact).</summary>
    void ImpactAt(float x, float y, float radius, int windupFrames, float damage);

    /// <summary>Set one of the boss's channels for <paramref name="frames"/> (0 = until changed).</summary>
    void SetChannel(string channel, float value, int frames);
}

public sealed record SpawnImpactParams
{
    public required float Radius { get; init; }
    public required float Damage { get; init; }
}

public sealed record SpawnEnemyParams
{
    public required string Enemy { get; init; }
    public Adaptive Count { get; init; } = 1f;
    /// <summary><c>free-point</c> (a random arena point ≥ <c>minPlayerDistance</c> from every player) or <c>self</c>.</summary>
    public string At { get; init; } = "free-point";
    public float MinPlayerDistance { get; init; } = 4f;
    /// <summary>The spawn marker (the pod's landing ring), scaled like other spawn markers.</summary>
    public int MarkerFrames { get; init; } = 45;
    /// <summary>An owner-less hit at each pod when it lands (ADR-0004 §8: + param). None = no impact hit.</summary>
    public SpawnImpactParams? Impact { get; init; }
}

/// <summary>
/// <c>verb/spawn-enemy</c> (ADR-0004 §8; encounter only): <c>count</c> adds of <c>enemy</c>, each at its own point (one draw from
/// the enemy-AI stream per pod), behind a spawn marker; optional <c>impact</c> at each pod. The Warden's Sentry deploy.
/// </summary>
public sealed class SpawnEnemyVerb : EffectVerb<SpawnEnemyParams>
{
    public override string Id => "verb/spawn-enemy";
    public override VerbContexts Contexts => VerbContexts.Encounter;

    protected override void Validate(SpawnEnemyParams p, ParamValidation v)
    {
        if (!v.HasEnemy(p.Enemy)) v.Error("enemy", $"unknown enemy '{p.Enemy}'");
        if (p.At is not ("free-point" or "self")) v.Error("at", "free-point | self");
        foreach (float c in p.Count.All) if (c < 0 || c != MathF.Floor(c)) v.Error("count", "whole numbers >= 0");
        if (p.MinPlayerDistance < 0f) v.Error("minPlayerDistance", "must be >= 0");
        if (p.MarkerFrames < 1) v.Error("markerFrames", "must be >= 1");
        if (p.Impact is { } i && (!(i.Radius > 0f) || i.Damage < 0f)) v.Error("impact", "radius > 0, damage >= 0");
    }

    protected override void Execute(SpawnEnemyParams p, IEffectContext context)
    {
        if (context is not IEncounterContext ctx) return;
        int count = (int)ctx.Resolve(p.Count);
        for (int i = 0; i < count; i++)
        {
            (float x, float y) = p.At == "self" ? ctx.Self : ctx.FreePoint(p.MinPlayerDistance);
            if (p.Impact is { } impact) ctx.ImpactAt(x, y, impact.Radius, p.MarkerFrames, impact.Damage); // the ring marker, then the add
            ctx.SpawnAdd(p.Enemy, x, y, p.MarkerFrames);
        }
    }
}

public sealed record SetChannelParams
{
    public required string Channel { get; init; }
    public float Value { get; init; }
    /// <summary>How long it holds the value, then goes back to its default; 0 = until changed.</summary>
    public int Frames { get; init; }
}

/// <summary><c>verb/set-channel</c> (ADR-0004 §4; encounter only): set a boss channel (<c>registries/channels.json</c>) for a while.</summary>
public sealed class SetChannelVerb : EffectVerb<SetChannelParams>
{
    public override string Id => "verb/set-channel";
    public override VerbContexts Contexts => VerbContexts.Encounter;

    protected override void Validate(SetChannelParams p, ParamValidation v)
    {
        if (!p.Channel.StartsWith("channel/", StringComparison.Ordinal) || !v.HasId(p.Channel))
            v.Error("channel", $"unknown channel '{p.Channel}' (add it to registries/channels.json)");
        if (p.Frames < 0) v.Error("frames", "must be >= 0 (0 = until changed)");
    }

    protected override void Execute(SetChannelParams p, IEffectContext context)
    {
        if (context is IEncounterContext ctx) ctx.SetChannel(p.Channel, p.Value, p.Frames);
    }
}
