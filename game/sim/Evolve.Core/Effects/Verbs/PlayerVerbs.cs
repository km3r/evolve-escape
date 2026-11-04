using System;

namespace Evolve.Core.Effects.Verbs;

public sealed record AreaDamageParams
{
    public required float Radius { get; init; }
    /// <summary>Base damage per enemy hit, before the owner's damage stats (non-hit scaling, like zones).</summary>
    public required float Damage { get; init; }
    /// <summary>Extra damage per player level (specs write it as <c>8 + 2 × level</c>).</summary>
    public float PerLevel { get; init; }
    /// <summary>Tags the area counts as for the owner's modifiers (<c>family:melee</c>, <c>element:shock</c> …).</summary>
    public string[] Tags { get; init; } = [];
    /// <summary>A status the area applies on hit (follow-ups never react, interactions.md §4.3).</summary>
    public string? Status { get; init; }
}

/// <summary>
/// <c>verb/area-damage</c> (M2 Issue 6): damage every enemy within <c>radius</c> of the event's position, credited to
/// the event's player, as follow-up hits (depth + 1). Mutations use it for dash shockwaves and pulses.
/// </summary>
public sealed class AreaDamageVerb : EffectVerb<AreaDamageParams>
{
    public override string Id => "verb/area-damage";

    protected override void Validate(AreaDamageParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Damage < 0f || p.PerLevel < 0f) v.Error("damage", "damage and perLevel must be >= 0");
        if (p.Status != null && !v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}'");
    }

    protected override void Execute(AreaDamageParams p, IEffectContext ctx)
    {
        EffectEvent ev = ctx.Event;
        if (ev.Source < 0) return;
        float damage = p.Damage + p.PerLevel * ctx.PlayerLevel(ev.Source);
        int hits = ctx.DamageArea(ev.X, ev.Y, p.Radius, damage, p.Tags, p.Status);
        if (ctx.LogEnabled) ctx.Log($"area {p.Radius:0.#} u for {damage:0.#}: {hits} enemies");
    }
}

public sealed record BuffParams
{
    public required string Stat { get; init; }
    public Content.ModifierOp Op { get; init; } = Content.ModifierOp.Flat;
    public required float Value { get; init; }
    /// <summary>How long it lasts; a new stack refreshes every stack.</summary>
    public required int Frames { get; init; }
    public int MaxStacks { get; init; } = 1;
    /// <summary>Buffs with the same key stack together; replacing the implant named here ends them at once.</summary>
    public required string Key { get; init; }
}

/// <summary><c>verb/buff</c> (M2 Issue 6): a timed, stacking stat modifier on the event's player.</summary>
public sealed class BuffVerb : EffectVerb<BuffParams>
{
    public override string Id => "verb/buff";

    protected override void Validate(BuffParams p, ParamValidation v)
    {
        if (p.Frames < 1) v.Error("frames", "must be >= 1");
        if (p.MaxStacks < 1) v.Error("maxStacks", "must be >= 1");
        if (!v.HasStat(p.Stat)) v.Error("stat", $"unknown stat '{p.Stat}'");
    }

    protected override void Execute(BuffParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0) return;
        ctx.BuffPlayer(ctx.Event.Source, p.Key, new Content.ModifierDef { Stat = p.Stat, Op = p.Op, Value = p.Value }, p.Frames, p.MaxStacks);
    }
}
