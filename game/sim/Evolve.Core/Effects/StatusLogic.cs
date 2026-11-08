using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Effects;

/// <summary>What a status-logic plug-in sees when its status gains stacks on one enemy.</summary>
public interface IStatusContext
{
    ContentSet Content { get; }
    int EnemyId { get; }
    /// <summary>Index into <see cref="ContentSet.Statuses"/>.</summary>
    int Status { get; }
    /// <summary>Stacks on the enemy after this application.</summary>
    int Stacks { get; }
    /// <summary>The player credited with the application (-1 = none).</summary>
    int Owner { get; }
    /// <summary>The hit that applied it (its depth, amount and proc coefficient), or null when applied directly.</summary>
    EffectEvent? Cause { get; }

    bool EnemyHasTag(string tag);

    /// <summary>
    /// Freeze the enemy (no movement, no attacks, animation stopped) for this many ticks. When it thaws, this status's
    /// stacks empty and it can't freeze again for <c>max(refreezeMinTicks, ticks)</c>.
    /// </summary>
    void Freeze(int ticks, int refreezeMinTicks);

    bool IsFrozen { get; }

    /// <summary>The applying player's freeze-duration pool (stat role <c>freezeDuration</c>, clamped +100%); 0 without an owner.</summary>
    float FreezeDurationBonus { get; }

    /// <summary>The applying player's value for a stat role (chain bonuses, M2); 0 without an owner.</summary>
    float OwnerStat(StatRole role);

    /// <summary>True during the re-freeze lockout after a freeze.</summary>
    bool FreezeLockedOut { get; }

    /// <summary>Trim this status to at most <paramref name="stacks"/> (newest go first).</summary>
    void SetStacks(int stacks);

    /// <summary>Remove every stack of this status from the enemy.</summary>
    void ClearStacks();

    /// <summary>
    /// Queue a follow-up hit on the nearest other living enemy within <paramref name="radius"/>: <paramref name="damage"/>
    /// damage (armor applies, no crit) that carries this status's element, at the cause's depth + 1 with half its proc
    /// coefficient. Does nothing without a cause.
    /// </summary>
    void ChainHit(float radius, float damage);
}

/// <summary>
/// Non-standard status rules (ADR-0003 §5: <c>IStatusLogic</c>), referenced from <c>registries/statuses.json</c> as
/// <c>"logic": { "use": "status-logic/freeze", ... }</c>. The shared rules (slots, refresh, stacks, DoT, slow, shred)
/// stay in the engine; a logic only adds what happens when stacks are added. Same contract as verbs: no state,
/// deterministic, the world only through the context (<see cref="PluginContracts"/>).
/// </summary>
public interface IStatusLogic
{
    /// <summary><c>status-logic/&lt;name&gt;</c>.</summary>
    string Id { get; }
    Type ParamsType { get; }
    void Validate(object parameters, ParamValidation validation);
    void OnStacksAdded(object parameters, IStatusContext context);
    /// <summary>This logic freezes its target (Frost Lattice, Brittle and reactions ask for "a freezing status", not an ID).</summary>
    bool Freezes => false;
}

public abstract class StatusLogic<TParams> : IStatusLogic where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);
    void IStatusLogic.Validate(object parameters, ParamValidation validation) => Validate((TParams)parameters, validation);
    void IStatusLogic.OnStacksAdded(object parameters, IStatusContext context) => OnStacksAdded((TParams)parameters, context);
    protected virtual void Validate(TParams parameters, ParamValidation validation) { }
    protected abstract void OnStacksAdded(TParams parameters, IStatusContext context);
}

/// <summary>A status logic resolved at load time.</summary>
public sealed record CompiledStatusLogic(IStatusLogic Logic, object Params);

public sealed record FreezeParams
{
    /// <summary>Stacks that trigger the freeze (proposal: 5 = the chill cap).</summary>
    public int Threshold { get; init; } = 5;
    public float FreezeSeconds { get; init; } = 1f;
    /// <summary>After a freeze, no new freeze for max(this, the freeze's length) (§4.4).</summary>
    public int RefreezeMinTicks { get; init; } = 90;
    /// <summary>Freeze duration multipliers by enemy tag (enemies.md resist flags: elite ×0.5, boss 0 = never).</summary>
    public Dictionary<string, float> Resist { get; init; } = new();
}

/// <summary>
/// <c>status-logic/freeze</c>: at the threshold the enemy freezes and the stacks are consumed (a simple freeze-lock
/// guard: it has to build up again). Resist multipliers by tag; 0 means it never freezes (it keeps the slow).
/// </summary>
public sealed class FreezeLogic : StatusLogic<FreezeParams>, IStatusLogic
{
    public override string Id => "status-logic/freeze";
    public bool Freezes => true;

    protected override void Validate(FreezeParams p, ParamValidation v)
    {
        if (p.Threshold < 1) v.Error("threshold", "must be >= 1");
        if (!(p.FreezeSeconds > 0f)) v.Error("freezeSeconds", "must be > 0");
        foreach ((string tag, float scale) in p.Resist)
        {
            if (!v.HasTag(tag)) v.Error("resist", $"unknown tag '{tag}'");
            if (scale < 0f) v.Error("resist", $"{tag}: must be >= 0");
        }
    }

    protected override void OnStacksAdded(FreezeParams p, IStatusContext ctx)
    {
        if (ctx.IsFrozen) return; // more chill never extends a freeze
        if (ctx.FreezeLockedOut)
        {
            if (ctx.Stacks >= p.Threshold) ctx.SetStacks(p.Threshold - 1); // held one short during the lockout
            return;
        }
        if (ctx.Stacks < p.Threshold) return;
        float scale = 1f + ctx.FreezeDurationBonus; // "you cause" = you applied the stack that reached the threshold
        foreach ((string tag, float s) in p.Resist)
            if (ctx.EnemyHasTag(tag)) scale = MathF.Min(scale, s);
        if (scale <= 0f) return; // never freezes (bosses: Frosted at max chill)
        ctx.Freeze(Math.Max(1, (int)MathF.Round(p.FreezeSeconds * scale * Simulation.SimConstants.TickRate)), p.RefreezeMinTicks);
    }
}

public sealed record ChainParams
{
    public float Radius { get; init; } = 2.5f;
    /// <summary>Share of the applying hit's damage (after step 4) that the jump deals.</summary>
    public float DamageShare { get; init; } = 0.4f;
    /// <summary>How many hops from the original hit (by depth); 1 = one jump.</summary>
    public int Jumps { get; init; } = 1;
}

/// <summary>
/// <c>status-logic/chain</c> (jolt): when a hit applies the status, it jumps to the nearest other enemy as a
/// follow-up hit carrying the same element, so it can jump again until the depth limit stops it.
/// </summary>
public sealed class ChainLogic : StatusLogic<ChainParams>
{
    public override string Id => "status-logic/chain";

    protected override void Validate(ChainParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (p.DamageShare is < 0f or > 1f) v.Error("damageShare", "must be between 0 and 1");
    }

    protected override void OnStacksAdded(ChainParams p, IStatusContext ctx)
    {
        // Player chain stats (Synapse Relay, Volt 2) add jumps, reach and damage; jumps never pass the depth limit of 3.
        int jumps = Math.Min(3, p.Jumps + (int)MathF.Round(ctx.OwnerStat(StatRole.ChainJumps)));
        if (ctx.Cause is not EffectEvent hit || hit.Amount <= 0f || hit.Depth >= jumps) return;
        ctx.ChainHit(p.Radius + ctx.OwnerStat(StatRole.ChainRadius), hit.Amount * Math.Clamp(p.DamageShare + ctx.OwnerStat(StatRole.ChainDamage), 0f, 1f));
    }
}
