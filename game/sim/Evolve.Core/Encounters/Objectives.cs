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
    int PlayerCount)
{
    public float ElapsedSeconds => ElapsedTicks / (float)SimConstants.TickRate;
}

/// <summary>The objective's verdict this tick, plus the line shown at the top of the screen.</summary>
public readonly record struct ObjectiveResult(ObjectiveStatus Status, string Text);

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

/// <summary><c>objective/survive</c>: last until the timer runs out; everyone out first = failed.</summary>
public sealed class SurviveObjective : ObjectiveType<SurviveParams>
{
    public override string Id => "objective/survive";

    protected override void Validate(SurviveParams p, ParamValidation v)
    {
        if (!(p.Seconds > 0f)) v.Error("seconds", "must be > 0");
    }

    protected override ObjectiveResult Evaluate(SurviveParams p, in ObjectiveContext ctx)
    {
        if (ctx.PlayersUp == 0) return new(ObjectiveStatus.Failed, "Everyone is out");
        float left = p.Seconds - ctx.ElapsedSeconds;
        return left <= 0f
            ? new(ObjectiveStatus.Success, "Survived")
            : new(ObjectiveStatus.Running, $"SURVIVE  {MathF.Ceiling(left):0}s");
    }
}
