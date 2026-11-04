using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects.Verbs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Effects;

/// <summary>
/// An effect verb (ADR-0003 §4–5): one thing an effect can do, referenced from data by <see cref="Id"/>.
/// Implementations must be deterministic, keep no static or instance state between calls, and reach the world only
/// through <see cref="IEffectContext"/> (follow-ups always go through the deferred queue).
/// </summary>
public interface IEffectVerb
{
    /// <summary><c>verb/&lt;name&gt;</c>.</summary>
    string Id { get; }

    /// <summary>The parameter record the JSON fields are read into (unknown fields are errors).</summary>
    Type ParamsType { get; }

    /// <summary>Check parameters against the loaded content. Report problems with <see cref="VerbValidation.Error"/>.</summary>
    void Validate(object parameters, VerbValidation validation);

    void Execute(object parameters, IEffectContext context);
}

/// <summary>Typed base class for verbs.</summary>
public abstract class EffectVerb<TParams> : IEffectVerb where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);

    void IEffectVerb.Validate(object parameters, VerbValidation validation) => Validate((TParams)parameters, validation);
    void IEffectVerb.Execute(object parameters, IEffectContext context) => Execute((TParams)parameters, context);

    protected virtual void Validate(TParams parameters, VerbValidation validation) { }
    protected abstract void Execute(TParams parameters, IEffectContext context);
}

/// <summary>What a verb can check while content loads.</summary>
public sealed class VerbValidation
{
    private readonly TagRegistry _tags;
    private readonly IReadOnlySet<string> _statuses;
    private readonly ValidationReport _report;
    private readonly string _file;
    private readonly string _field;

    internal VerbValidation(TagRegistry tags, IReadOnlySet<string> statuses, ValidationReport report, string file, string field)
    {
        _tags = tags;
        _statuses = statuses;
        _report = report;
        _file = file;
        _field = field;
    }

    public bool HasTag(string tag) => _tags.Contains(tag);
    public bool HasStatus(string id) => _statuses.Contains(id);

    /// <summary>Report a problem with one parameter.</summary>
    public void Error(string parameter, string message) => _report.Error(_file, $"{_field}.{parameter}", message);
}

/// <summary>The world as a verb sees it while it handles one event.</summary>
public interface IEffectContext
{
    ContentSet Content { get; }
    int Tick { get; }

    /// <summary>The event being handled (trigger, depth, source player, weapon, target enemy, position, amount).</summary>
    EffectEvent Event { get; }

    /// <summary>The combat random stream. Use only this, never <c>System.Random</c>.</summary>
    ref Pcg32 Random { get; }

    /// <summary>Apply stacks of a status to an enemy, credited to <paramref name="owner"/>. Returns false if the enemy is gone.</summary>
    bool ApplyStatus(int enemyId, string statusId, int owner, int weapon, int stacks);

    /// <summary>Queue a follow-up event at the current depth + 1 (dropped past the depth limit).</summary>
    void Raise(string trigger, int target, float amount);

    /// <summary>True when the proc-chain log is recording; skip building log text otherwise.</summary>
    bool LogEnabled { get; }

    void Log(string text);
}

/// <summary>A plug-in assembly's entry point: registers its plug-ins by ID, explicitly (no reflection scanning).</summary>
public interface IPluginModule
{
    void Register(PluginRegistry registry);
}

/// <summary>Every plug-in the content can reference, by ID. Content validation checks references against it.</summary>
public sealed class PluginRegistry
{
    private readonly SortedDictionary<string, IEffectVerb> _verbs = new(StringComparer.Ordinal);

    /// <summary>A registry with the core plug-ins.</summary>
    public static PluginRegistry CreateDefault()
    {
        var registry = new PluginRegistry();
        new CorePlugins().Register(registry);
        return registry;
    }

    public PluginRegistry Add(IPluginModule module)
    {
        module.Register(this);
        return this;
    }

    public void AddVerb(IEffectVerb verb)
    {
        if (!verb.Id.StartsWith("verb/", StringComparison.Ordinal))
            throw new ArgumentException($"verb id '{verb.Id}' must look like verb/<name>");
        if (!_verbs.TryAdd(verb.Id, verb))
            throw new ArgumentException($"verb '{verb.Id}' is already registered");
    }

    public bool TryGetVerb(string id, out IEffectVerb verb) => _verbs.TryGetValue(id, out verb!);

    public IEnumerable<IEffectVerb> Verbs => _verbs.Values;
}

/// <summary>The built-in plug-ins.</summary>
public sealed class CorePlugins : IPluginModule
{
    public void Register(PluginRegistry registry)
    {
        registry.AddVerb(new ApplyStatusVerb());
    }
}
