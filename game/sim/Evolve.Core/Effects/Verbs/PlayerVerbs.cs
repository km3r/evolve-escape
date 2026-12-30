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
    /// <summary>A status the area applies on hit (follow-ups don't react unless <see cref="React"/>, interactions.md §4.3).</summary>
    public string? Status { get; init; }
    /// <summary>Stacks of <see cref="Status"/> per hit (0 = the status's own per-hit stacks).</summary>
    public int StatusStacks { get; init; }
    /// <summary>Extra damage per point of one of the owner's stats, read when it fires (Myo 3: 2 × armor).</summary>
    public PerStatDef? PerStat { get; init; }
    /// <summary>Push (units) away from the centre: elites ×0.5, bosses and <c>resist.displace: immune</c> enemies never (§5.8).</summary>
    public float Knockback { get; init; }
    /// <summary>Proc coefficient of the area's hits.</summary>
    public float Proc { get; init; } = 0.5f;
    /// <summary>The area is a root event (a dash, a hit taken, a vent): its status can trigger reactions.</summary>
    public bool React { get; init; }
    /// <summary>Extra damage: this share of the event's amount (the hit after step 4), not scaled again (Cryo-Lattice: 0.3).</summary>
    public float Share { get; init; }
    /// <summary>Skip the event's target ("every other enemy").</summary>
    public bool ExcludeTarget { get; init; }
    /// <summary>On a weapon's own effects: <c>damage</c> grows with that weapon's tier or fusion level, as its hits do
    /// (so an Evolved weapon's number is the one at E3).</summary>
    public bool ScalesWithWeapon { get; init; }
    /// <summary>Only this many enemies, the nearest first (0 = everyone in the area).</summary>
    public int MaxTargets { get; init; }
    /// <summary>Not announced as a pulse: something else already shows it (Meltdown's ring, twice a second).</summary>
    public bool Quiet { get; init; }
}

/// <summary>Damage that scales with a stat of the owner (<c>perStat</c>).</summary>
public sealed record PerStatDef
{
    public required string Stat { get; init; }
    public required float Amount { get; init; }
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
        if (p.StatusStacks < 0) v.Error("statusStacks", "must be >= 0");
        if (p.Knockback < 0f) v.Error("knockback", "must be >= 0");
        if (p.Proc is < 0f or > 1f) v.Error("proc", "must be 0-1");
        if (p.PerStat != null && !v.HasStat(p.PerStat.Stat)) v.Error("perStat.stat", $"unknown stat '{p.PerStat.Stat}'");
        if (p.Share is < 0f or > 2f) v.Error("share", "must be 0-2");
        if (p.MaxTargets < 0) v.Error("maxTargets", "must be >= 0");
    }

    protected override void Execute(AreaDamageParams p, IEffectContext ctx)
    {
        EffectEvent ev = ctx.Event;
        if (ev.Source < 0) return;
        float damage = p.Damage + p.PerLevel * ctx.PlayerLevel(ev.Source);
        if (p.PerStat != null) damage += p.PerStat.Amount * MathF.Max(0f, ctx.PlayerStat(ev.Source, p.PerStat.Stat));
        if (p.ScalesWithWeapon) damage *= ctx.WeaponTierDamage();
        int hits = ctx.DamageArea(ev.X, ev.Y, new AreaHit(p.Radius, damage, p.Tags, p.Status, p.StatusStacks, p.Knockback, p.Proc, p.React,
                                                          p.Share * MathF.Max(0f, ev.Amount), p.ExcludeTarget ? ev.Target : -1, p.MaxTargets, p.Quiet));
        if (ctx.LogEnabled) ctx.Log($"area {p.Radius:0.#} u for {damage:0.#}: {hits} enemies");
    }
}

public sealed record SeekHitsParams
{
    public required int Count { get; init; }
    public required float Radius { get; init; }
    /// <summary>Share of the event's amount each hit deals (Shard Spine: 40% of the killing hit after step 4).</summary>
    public required float Share { get; init; }
    public string? Status { get; init; }
    public int StatusStacks { get; init; }
}

/// <summary><c>verb/seek-hits</c> (M2: Shard Spine): follow-up hits on the nearest other enemies around the event.</summary>
public sealed class SeekHitsVerb : EffectVerb<SeekHitsParams>
{
    public override string Id => "verb/seek-hits";

    protected override void Validate(SeekHitsParams p, ParamValidation v)
    {
        if (p.Count is < 1 or > 8) v.Error("count", "must be 1-8");
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Share is <= 0f or > 2f) v.Error("share", "must be above 0 and at most 2");
        if (p.StatusStacks < 0) v.Error("statusStacks", "must be >= 0");
        if (p.Status != null && !v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}'");
    }

    protected override void Execute(SeekHitsParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0 || ctx.Event.Amount <= 0f) return;
        int hits = ctx.SeekHits(p.Count, p.Radius, p.Share, p.Status, p.StatusStacks);
        if (ctx.LogEnabled) ctx.Log($"seek {hits} of {p.Count} within {p.Radius:0.#} u");
    }
}

public sealed record ExtraShotsParams
{
    public required int Count { get; init; }
    public required float SpreadDegrees { get; init; }
    /// <summary>Damage of each copy as a share of the shot's.</summary>
    public required float Damage { get; init; }
}

/// <summary><c>verb/extra-shots</c> (M2: Hydra Gland, on <c>trigger:on-fire</c>): weaker copies of the shot in a cone.</summary>
public sealed class ExtraShotsVerb : EffectVerb<ExtraShotsParams>
{
    public override string Id => "verb/extra-shots";

    protected override void Validate(ExtraShotsParams p, ParamValidation v)
    {
        if (p.Count is < 1 or > 6) v.Error("count", "must be 1-6");
        if (p.SpreadDegrees is <= 0f or > 60f) v.Error("spreadDegrees", "must be above 0 and at most 60");
        if (p.Damage is <= 0f or > 1f) v.Error("damage", "must be above 0 and at most 1");
    }

    protected override void Execute(ExtraShotsParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0 || ctx.Event.Trigger != Content.EngineTags.OnFire) return;
        int made = ctx.ExtraShots(p.Count, p.SpreadDegrees, p.Damage);
        if (ctx.LogEnabled) ctx.Log($"extra shots: {made}");
    }
}

public sealed record DetonateDeployablesParams
{
    public required float Radius { get; init; }
    public bool OnlyArmed { get; init; } = true;
}

/// <summary><c>verb/detonate-deployables</c> (M2: Cryoflare Beacon): the event weapon's mines near the event burst at once (root hits).</summary>
public sealed class DetonateDeployablesVerb : EffectVerb<DetonateDeployablesParams>
{
    public override string Id => "verb/detonate-deployables";

    protected override void Validate(DetonateDeployablesParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
    }

    protected override void Execute(DetonateDeployablesParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0 || ctx.Event.Weapon < 0) return;
        int n = ctx.DetonateDeployables(p.Radius, p.OnlyArmed);
        if (ctx.LogEnabled) ctx.Log($"detonated {n}");
    }
}

public sealed record SpawnZoneParams
{
    /// <summary>Zones with one key (per owner) share a tick timer and the cap.</summary>
    public required string Key { get; init; }
    public required float Radius { get; init; }
    public required int Frames { get; init; }
    /// <summary>Damage per tick, before the owner's non-hit damage stats for <see cref="Tags"/>.</summary>
    public float Damage { get; init; }
    public float PerLevel { get; init; }
    public string[] Tags { get; init; } = [];
    public string? Status { get; init; }
    public int StatusStacks { get; init; }
    public float Proc { get; init; } = 0.1f;
    /// <summary>Most zones of this key per owner; a new one ends the oldest.</summary>
    public int Cap { get; init; } = 2;
    /// <summary>Frames between ticks (0 = the zone rule's interval).</summary>
    public int IntervalFrames { get; init; }
    /// <summary>Zone ticks are root events (§3): their status can react.</summary>
    public bool React { get; init; } = true;
    /// <summary>On a weapon's own effects: <c>damage</c> grows with that weapon's tier or fusion level, as its hits do
    /// (so an Evolved weapon's number is the one at E3).</summary>
    public bool ScalesWithWeapon { get; init; }
}

/// <summary><c>verb/spawn-zone</c> (M2: Frost Treads): a friendly zone at the event's position, owned by its player.</summary>
public sealed class SpawnZoneVerb : EffectVerb<SpawnZoneParams>
{
    public override string Id => "verb/spawn-zone";

    protected override void Validate(SpawnZoneParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.Frames < 1) v.Error("frames", "must be >= 1");
        if (p.Damage < 0f || p.PerLevel < 0f) v.Error("damage", "damage and perLevel must be >= 0");
        if (p.Cap < 1) v.Error("cap", "must be >= 1");
        if (p.IntervalFrames < 0) v.Error("intervalFrames", "must be >= 0");
        if (p.Status != null && !v.HasStatus(p.Status)) v.Error("status", $"unknown status '{p.Status}'");
        if (p.Damage <= 0f && p.PerLevel <= 0f && p.Status == null) v.Error("damage", "a zone needs damage or a status");
    }

    protected override void Execute(SpawnZoneParams p, IEffectContext ctx)
    {
        EffectEvent ev = ctx.Event;
        if (ev.Source < 0) return;
        float damage = p.Damage + p.PerLevel * ctx.PlayerLevel(ev.Source);
        if (p.ScalesWithWeapon) damage *= ctx.WeaponTierDamage();
        ctx.SpawnZone(ev.X, ev.Y, new ZoneSpawn(p.Key, p.Radius, p.Frames, damage, p.Tags, p.Status, p.StatusStacks, p.Proc, p.Cap, p.IntervalFrames, p.React));
        if (ctx.LogEnabled) ctx.Log($"zone {p.Key} {p.Radius:0.#} u for {p.Frames} f");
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
    /// <summary>Only for weapons with these tags (null = everything the player does).</summary>
    public Content.TagFilterDef? Filter { get; init; }
    /// <summary>Buffs with the same key stack together; replacing the implant named here ends them at once.</summary>
    public required string Key { get; init; }
    /// <summary>On <c>trigger:on-heal</c>: whoever was healed gets it instead of the healer.</summary>
    public bool ToHealed { get; init; }
    /// <summary>Teammates within this distance get it too (0 = only you). A buff's stacks are shared by key, so two owners don't pass the maximum.</summary>
    public float Radius { get; init; }
}

/// <summary><c>verb/buff</c> (M2 Issue 6): a timed, stacking stat modifier on the event's player, and on teammates within <c>radius</c>.</summary>
public sealed class BuffVerb : EffectVerb<BuffParams>
{
    public override string Id => "verb/buff";

    protected override void Validate(BuffParams p, ParamValidation v)
    {
        if (p.Frames < 1) v.Error("frames", "must be >= 1");
        if (p.MaxStacks < 1) v.Error("maxStacks", "must be >= 1");
        if (!v.HasStat(p.Stat)) v.Error("stat", $"unknown stat '{p.Stat}'");
        if (p.Radius < 0f) v.Error("radius", "must be >= 0");
        if (p.ToHealed && p.Radius > 0f) v.Error("toHealed", "toHealed or radius, not both");
    }

    protected override void Execute(BuffParams p, IEffectContext ctx)
    {
        if (ctx.Event.Source < 0 || p.ToHealed && ctx.Event.Healed < 0) return;
        ctx.BuffPlayer(p.ToHealed ? ctx.Event.Healed : ctx.Event.Source, p.Key, new Content.ModifierDef { Stat = p.Stat, Op = p.Op, Value = p.Value, Filter = p.Filter }, p.Frames, p.MaxStacks, p.Radius);
    }
}

public sealed record HatchLeechesParams
{
    /// <summary>Leeches per event (fewer when the weapon copy's cap is out or no host is near).</summary>
    public int Count { get; init; } = 1;
    public Weapons.LeechParams Leech { get; init; } = new();
}

/// <summary><c>verb/hatch-leeches</c>: leeches come out where the event happened and jump on enemies nearby (Parasite, on a kill).</summary>
public sealed class HatchLeechesVerb : EffectVerb<HatchLeechesParams>
{
    public override string Id => "verb/hatch-leeches";

    protected override void Validate(HatchLeechesParams p, ParamValidation v)
    {
        if (p.Count is < 1 or > 6) v.Error("count", "must be 1-6");
        p.Leech.Check(v, "leech.");
    }

    protected override void Execute(HatchLeechesParams p, IEffectContext ctx)
    {
        int n = ctx.HatchLeeches(p.Count, p.Leech);
        if (ctx.LogEnabled) ctx.Log($"hatched {n}");
    }
}
