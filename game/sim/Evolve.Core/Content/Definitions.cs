using System.Collections.Generic;
using System.Text.Json;

namespace Evolve.Core.Content;

// Typed shapes of the JSON content files (ADR-0003). Unknown fields are rejected on load,
// `required` fields must be present, and the optional `notes` field is ignored everywhere.

/// <summary><c>content/manifest.json</c>: which packs load, in order.</summary>
public sealed record ManifestDef
{
    public required int Format { get; init; }
    public required string[] Packs { get; init; }
    public string? Notes { get; init; }
}

/// <summary><c>&lt;pack&gt;/pack.json</c>.</summary>
public sealed record PackDef
{
    public required string Id { get; init; }
    public required string Version { get; init; }
    public required int ContentFormat { get; init; }
    public string[] DependsOn { get; init; } = [];
    public string? Notes { get; init; }
}

/// <summary><c>registries/tags.json</c>: the closed, namespaced tag vocabulary.</summary>
public sealed record TagRegistryDef
{
    public required TagNamespaceDef[] Namespaces { get; init; }
    public string? Notes { get; init; }
}

public sealed record TagNamespaceDef
{
    public required string Namespace { get; init; }
    public required TagValueDef[] Values { get; init; }
}

public sealed record TagValueDef
{
    public required string Id { get; init; }
    public string Description { get; init; } = "";
}

/// <summary><c>weapons/&lt;name&gt;.json</c>.</summary>
public sealed record WeaponDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public string Description { get; init; } = "";
    public required string[] Tags { get; init; }
    public required WeaponStatsDef Stats { get; init; }
    public Dictionary<string, WeaponTierDef>? Tiers { get; init; }
    /// <summary>Effects (ADR-0003 §4). Stored raw until the Effects module lands (M0 Issue 8).</summary>
    public JsonElement[] Effects { get; init; } = [];
    public int Price { get; init; }
    public string[] FusesWith { get; init; } = [];
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

public sealed record WeaponStatsDef
{
    public required float Damage { get; init; }
    public required float AttacksPerSecond { get; init; }
    public required float Range { get; init; }
    public float ProjectileSpeed { get; init; } = 20f;
    public float ProcCoefficient { get; init; } = 1f;
    public int Pierce { get; init; }
}

/// <summary>Per-tier overrides; any field left out keeps the tier-1 value.</summary>
public sealed record WeaponTierDef
{
    public float? Damage { get; init; }
    public float? AttacksPerSecond { get; init; }
    public float? Range { get; init; }
}

/// <summary><c>enemies/&lt;name&gt;.json</c>.</summary>
public sealed record EnemyDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public string[] Tags { get; init; } = [];
    public int ThreatCost { get; init; } = 1;
    public required EnemyStatsDef Stats { get; init; }
    /// <summary>Behaviour plug-in uses (ADR-0003 §5). Stored raw until enemy behaviours land (M1).</summary>
    public JsonElement[] Behaviours { get; init; } = [];
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

public sealed record EnemyStatsDef
{
    public required float Hp { get; init; }
    public float MoveSpeed { get; init; }
    public required float Radius { get; init; }
    public float ContactDamage { get; init; }
}
