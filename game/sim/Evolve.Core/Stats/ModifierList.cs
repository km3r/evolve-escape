using System.Collections;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Stats;

/// <summary>
/// A player's live modifiers, in order (float sums depend on it), with a <see cref="Version"/> that moves on every change,
/// so a stat worked out from the list can be kept until then.
/// </summary>
public sealed class ModifierList : IReadOnlyList<ModifierDef>
{
    private readonly List<ModifierDef> _items = [];

    /// <summary>Different after every change to the list, and never the same again.</summary>
    public int Version { get; private set; }

    public int Count => _items.Count;
    public ModifierDef this[int index] => _items[index];

    public void Add(ModifierDef m)
    {
        _items.Add(m);
        Version++;
    }

    public void AddRange(IEnumerable<ModifierDef> mods)
    {
        _items.AddRange(mods);
        Version++;
    }

    /// <summary>Take off the first equal modifier, if any.</summary>
    public bool Remove(ModifierDef m)
    {
        if (!_items.Remove(m)) return false;
        Version++;
        return true;
    }

    public IEnumerator<ModifierDef> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}
