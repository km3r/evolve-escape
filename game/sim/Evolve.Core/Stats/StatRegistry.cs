using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Core.Stats;

/// <summary>All stats from every pack's <c>registries/stats.json</c>, with lookups by ID and by role.</summary>
public sealed class StatRegistry
{
    private readonly Dictionary<string, StatDef> _byId;
    private readonly Dictionary<StatRole, StatDef> _byRole = new();
    private readonly Dictionary<string, StatDef> _familyStats = new();

    internal StatRegistry(IEnumerable<StatDef> stats, DamageRulesDef rules)
    {
        All = stats.OrderBy(s => s.Order).ThenBy(s => s.Id, System.StringComparer.Ordinal).ToArray();
        _byId = All.ToDictionary(s => s.Id);
        foreach (StatDef s in All)
        {
            if (s.Role == StatRole.FamilyDamage && s.FamilyTag != null) _familyStats[s.FamilyTag] = s;
            else if (s.Role != StatRole.None) _byRole[s.Role] = s;
        }
        DamageRules = rules;
    }

    /// <summary>Every stat in display order.</summary>
    public IReadOnlyList<StatDef> All { get; }

    public DamageRulesDef DamageRules { get; }

    public bool Contains(string id) => _byId.ContainsKey(id);
    public StatDef Get(string id) => _byId[id];

    /// <summary>The stat with a given role, or null if no pack defines one.</summary>
    public StatDef? ByRole(StatRole role) => _byRole.TryGetValue(role, out StatDef? s) ? s : null;

    /// <summary>The family damage stat for a <c>family:</c> tag, or null.</summary>
    public StatDef? FamilyStat(string familyTag) => _familyStats.TryGetValue(familyTag, out StatDef? s) ? s : null;
}
