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
    /// <summary>Reduces damage taken: reduction = armor / (armor + armorConstant). Never below 0 after shred.</summary>
    public float Armor { get; init; }
}

// ---------------------------------------------------------------- stats, modifiers, items (M0 Issue 7)

public enum StatFormat { Flat, Percent, PerSecond, Seconds, Multiplier }

/// <summary>How flat modifiers combine: add up, or diminishing 1 − Π(1 − x) (e.g. cooldown reduction), or take the max.</summary>
public enum StatStacking { Additive, Diminishing, Max }

/// <summary>
/// What the engine uses a stat for. The damage formula and other systems find stats by role, never by ID,
/// so stats can be renamed or added in data. A stat without a role is still valid (shown in the UI, used by effects later).
/// </summary>
public enum StatRole
{
    None,
    MaxHp,
    Armor,
    Damage,
    FamilyDamage,
    AttackSpeed,
    CritChance,
    CritMultiplier,
    Range,
    MoveSpeed,
}

/// <summary><c>registries/stats.json</c>.</summary>
public sealed record StatRegistryDef
{
    public DamageRulesDef? DamageRules { get; init; }
    public required StatDef[] Stats { get; init; }
    public string? Notes { get; init; }
}

public sealed record DamageRulesDef
{
    public float ArmorConstant { get; init; } = 15f;
    public float MinDamage { get; init; } = 1f;
}

public sealed record StatDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public StatFormat Format { get; init; } = StatFormat.Flat;
    public float Default { get; init; }
    public float Min { get; init; } = float.MinValue;
    public float Max { get; init; } = float.MaxValue;
    public StatStacking Stacking { get; init; } = StatStacking.Additive;
    public string Group { get; init; } = "";
    public int Order { get; init; }
    public StatRole Role { get; init; } = StatRole.None;
    /// <summary>For <see cref="StatRole.FamilyDamage"/>: which <c>family:</c> tag this stat boosts.</summary>
    public string? FamilyTag { get; init; }
}

public enum ModifierOp
{
    /// <summary>Adds to the stat's base value (for damage: step 2, flat added damage).</summary>
    Flat,
    /// <summary>Adds to the one additive "increased" pool (for damage: step 3).</summary>
    Increased,
    /// <summary>Separate multiplier (for damage: step 4). Rare.</summary>
    More,
    /// <summary>Overrides the final value.</summary>
    Set,
}

/// <summary>A stat change, optionally limited to contexts carrying certain tags (ADR-0003 §3).</summary>
public sealed record ModifierDef
{
    public required string Stat { get; init; }
    public required ModifierOp Op { get; init; }
    public required float Value { get; init; }
    public TagFilterDef? Filter { get; init; }
}

public sealed record TagFilterDef
{
    public string[] All { get; init; } = [];
    public string[] Any { get; init; } = [];
    public string[] None { get; init; } = [];
}

/// <summary><c>items/&lt;name&gt;.json</c>.</summary>
public sealed record ItemDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public string Description { get; init; } = "";
    public string[] Tags { get; init; } = [];
    public int Price { get; init; }
    public ModifierDef[] Modifiers { get; init; } = [];
    /// <summary>Effects (ADR-0003 §4), stored raw until the Effects module lands.</summary>
    public JsonElement[] Effects { get; init; } = [];
    public bool Override { get; init; }
    public string? Notes { get; init; }
}
