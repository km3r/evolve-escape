using System;
using System.Collections.Generic;

namespace Evolve.Ui.Router;

/// <summary>
/// Plug-ins by ID (CLAUDE.md rule 9; ADR-0003 §5, ADR-0006 §6): explicit registration, no reflection. Registering an ID
/// twice replaces the first (an add-on may override a core plug-in) and is noted in <see cref="Replaced"/>.
/// </summary>
public sealed class Registry<T> where T : class
{
    private readonly Dictionary<string, T> _byId = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];

    public List<string> Replaced { get; } = [];

    public void Register(string id, T plugin)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(plugin);
        if (_byId.ContainsKey(id)) Replaced.Add(id);
        else _order.Add(id);
        _byId[id] = plugin;
    }

    public bool Has(string? id) => id != null && _byId.ContainsKey(id);

    public T? Get(string? id) => id != null && _byId.TryGetValue(id, out T? p) ? p : null;

    /// <summary>IDs in registration order.</summary>
    public IReadOnlyList<string> Ids => _order;
}

/// <summary>
/// Conditions are pure plug-ins by ID that read a read-only view (ADR-0006 §7: <c>cond/always</c>,
/// <c>cond/exchange-break</c>, …). An unknown ID evaluates to false and is reported once in <see cref="Unknown"/>, never a crash.
/// </summary>
public sealed class Conditions<TView>
{
    private readonly Dictionary<string, Func<TView, int, bool>> _byId = new(StringComparer.Ordinal);

    public const string Always = "cond/always", Never = "cond/never";

    public Conditions()
    {
        Register(Always, (_, _) => true);
        Register(Never, (_, _) => false);
    }

    public HashSet<string> Unknown { get; } = new(StringComparer.Ordinal);

    /// <summary>Register <paramref name="id"/>; the test gets the view and the player slot it's asked for (-1 = no player).</summary>
    public void Register(string id, Func<TView, int, bool> test) => _byId[id] = test;

    public void Register(string id, Func<TView, bool> test) => _byId[id] = (v, _) => test(v);

    public bool Has(string? id) => string.IsNullOrEmpty(id) || _byId.ContainsKey(id);

    public IEnumerable<string> Ids => _byId.Keys;

    /// <summary>Evaluate <paramref name="id"/> (empty = always).</summary>
    public bool Eval(string? id, TView view, int slot = -1)
    {
        if (string.IsNullOrEmpty(id)) return true;
        if (_byId.TryGetValue(id, out var test)) return test(view, slot);
        Unknown.Add(id);
        return false;
    }
}
