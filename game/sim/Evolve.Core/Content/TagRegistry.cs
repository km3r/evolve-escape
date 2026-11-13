using System.Collections.Generic;
using System.Linq;

namespace Evolve.Core.Content;

/// <summary>
/// The closed tag vocabulary, built from every pack's <c>registries/tags.json</c> (later packs may add values).
/// Tags are written <c>namespace:value</c>, e.g. <c>mode:auto</c>.
/// </summary>
public sealed class TagRegistry
{
    private readonly Dictionary<string, HashSet<string>> _values = new();
    private readonly Dictionary<string, List<string>> _ordered = new();
    private readonly Dictionary<string, TagValueDef> _defs = new();

    /// <summary>A tag's registry row (display words, blurb, reach), or null.</summary>
    public TagValueDef? Def(string tag) => _defs.GetValueOrDefault(tag);

    internal void Add(string ns, TagValueDef def)
    {
        Add(ns, def.Id);
        _defs[$"{ns}:{def.Id}"] = def; // later packs replace a row
    }

    public IEnumerable<string> Namespaces => _values.Keys.OrderBy(k => k, System.StringComparer.Ordinal);

    internal void Add(string ns, string value)
    {
        if (!_values.TryGetValue(ns, out HashSet<string>? set)) _values[ns] = set = new HashSet<string>();
        if (set.Add(value))
        {
            if (!_ordered.TryGetValue(ns, out List<string>? list)) _ordered[ns] = list = [];
            list.Add(value);
        }
    }

    /// <summary>A namespace's values in pack order (UIs list them, e.g. the implant body slots).</summary>
    public IReadOnlyList<string> Values(string ns) => _ordered.TryGetValue(ns, out List<string>? list) ? list : [];

    public bool HasNamespace(string ns) => _values.ContainsKey(ns);

    public bool Contains(string tag) =>
        TrySplit(tag, out string ns, out string value) && _values.TryGetValue(ns, out HashSet<string>? set) && set.Contains(value);

    public static bool TrySplit(string tag, out string ns, out string value)
    {
        int colon = tag.IndexOf(':');
        if (colon <= 0 || colon == tag.Length - 1)
        {
            ns = value = "";
            return false;
        }
        ns = tag[..colon];
        value = tag[(colon + 1)..];
        return true;
    }
}
