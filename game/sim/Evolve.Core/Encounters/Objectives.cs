using System;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters;

public enum ObjectiveStatus { Running, Success, Failed }

/// <summary>What an objective can see about the wave. Everything an objective decides must come from here.</summary>
public readonly record struct ObjectiveContext(
    int ElapsedTicks,
    int Kills,
    int Spawned,
    int AliveEnemies,
    int PlayersUp,
    int PlayerCount,
    ObjectiveState State = default,
    int MarkedAlive = 0,
    RunScaling? Scaling = null,
    Patterns.DirectorStatus? Director = null)
{
    public float ElapsedSeconds => ElapsedTicks / (float)SimConstants.TickRate;
}

/// <summary>The objective's verdict this tick, the line shown at the top of the screen, and its progress (0–1, or −1 for
/// none) for the HUD bar.</summary>
public readonly record struct ObjectiveResult(ObjectiveStatus Status, string Text, float Progress = -1f, SyncView? Sync = null);

/// <summary>
/// A boss objective's co-op mechanic for the HUD (ui-ux §13.1, the Lockdown AI): the door layout's sectors (1, 2 or 4),
/// each terminal's state (0 dark, 1 lit, 2 armed this window) and sector, how many sectors must arm, the sync window left
/// (seconds, −1 when none runs), and whether the core is open (with its time left; +∞ while it is open for good, Meltdown).
/// </summary>
public sealed record SyncView(int Sectors, int Needed, int[] Terminals, int[] TerminalSectors, float WindowLeft, bool CoreOpen, float OpenLeft, int StallDrops,
                              float WindowTotal = 0f, int ArmedSectors = 0);

/// <summary>
/// A wave type's objective (ADR-0003 §5: <c>IObjectiveType</c>), registered by ID and referenced from
/// <c>registries/wave-types.json</c>. Objectives are pure: the result depends only on the parameters and the context,
/// so they hold no state and need nothing in the state hash. See <see cref="PluginContracts"/>.
/// </summary>
public interface IObjectiveType
{
    /// <summary><c>objective/&lt;name&gt;</c>.</summary>
    string Id { get; }

    Type ParamsType { get; }

    void Validate(object parameters, ParamValidation validation);

    ObjectiveResult Evaluate(object parameters, in ObjectiveContext context);
}

/// <summary>Typed base class for objectives.</summary>
public abstract class ObjectiveType<TParams> : IObjectiveType where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);

    void IObjectiveType.Validate(object parameters, ParamValidation validation) => Validate((TParams)parameters, validation);
    ObjectiveResult IObjectiveType.Evaluate(object parameters, in ObjectiveContext context) => Evaluate((TParams)parameters, context);

    protected virtual void Validate(TParams parameters, ParamValidation validation) { }
    protected abstract ObjectiveResult Evaluate(TParams parameters, in ObjectiveContext context);
}

public sealed record SurviveParams
{
    public float Seconds { get; init; } = 40f;
}

/// <summary><c>objective/survive</c>: last until the timer runs out. (Everyone out is the core's wipe check, after this, G19.)</summary>
public sealed class SurviveObjective : ObjectiveType<SurviveParams>
{
    public override string Id => "objective/survive";

    protected override void Validate(SurviveParams p, ParamValidation v)
    {
        if (!(p.Seconds > 0f)) v.Error("seconds", "must be > 0");
    }

    protected override ObjectiveResult Evaluate(SurviveParams p, in ObjectiveContext ctx)
    {
        float left = p.Seconds - ctx.ElapsedSeconds;
        return left <= 0f
            ? new(ObjectiveStatus.Success, "Survived", 1f)
            : new(ObjectiveStatus.Running, $"SURVIVE · {(int)MathF.Ceiling(left) / 60}:{(int)MathF.Ceiling(left) % 60:00}", Math.Clamp(ctx.ElapsedSeconds / p.Seconds, 0f, 1f));
    }
}

public sealed record PurgeParams
{
    /// <summary>Kills needed, by the run's player count (1 value = every count, or 4 values for 1–4P).</summary>
    public required int[] Quota { get; init; }
}

/// <summary><c>objective/purge</c> (M3 Issue 3): kill a quota, scaled by the run's player count (Q-053: never the alive count).</summary>
public sealed class PurgeObjective : ObjectiveType<PurgeParams>, IObjectiveDirector
{
    /// <summary>End crisp (m3-wave-types.md Purge): stop buying once the alive count covers the remaining kills + this.</summary>
    public const int CrispMargin = 5;

    public void Tick(object parameters, ref ObjectiveState state, IObjectiveWorld world)
    {
        int need = QuotaFor((PurgeParams)parameters, world.PlayerCount, world.Scaling);
        world.LimitAlive(Math.Max(1, need - world.Kills + CrispMargin));
    }

    public override string Id => "objective/purge";

    protected override void Validate(PurgeParams p, ParamValidation v)
    {
        if (p.Quota.Length is not (1 or 4)) v.Error("quota", "needs 1 value or 4 (1–4 players)");
        foreach (int q in p.Quota)
            if (q < 1) v.Error("quota", "every quota must be >= 1");
    }

    /// <summary>The kill quota at a player count, × the difficulty's budget (rounded, min 1) so wave length holds.</summary>
    public static int QuotaFor(PurgeParams p, int playerCount, RunScaling? scaling = null)
    {
        int q = p.Quota.Length == 1 ? p.Quota[0] : p.Quota[Math.Clamp(playerCount, 1, 4) - 1];
        return scaling?.BudgetCount(q) ?? q;
    }

    protected override ObjectiveResult Evaluate(PurgeParams p, in ObjectiveContext ctx)
    {
        int need = QuotaFor(p, ctx.PlayerCount, ctx.Scaling);
        return ctx.Kills >= need
            ? new(ObjectiveStatus.Success, "Purged", 1f)
            : new(ObjectiveStatus.Running, $"PURGE · {ctx.Kills} / {need} kills", ctx.Kills / (float)need);
    }
}
