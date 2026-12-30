using System;

namespace Evolve.Core.Simulation;

/// <summary>
/// Everything needed to start a world, apart from content. Serializable, so replays can store it.
/// M0 shape; the Run module (M2–M3) builds this from character select and the biome.
/// </summary>
public sealed record WorldSetup
{
    /// <summary>Active player slots (1–4). The world always has four slots.</summary>
    public required int PlayerCount { get; init; }

    /// <summary>
    /// One starting weapon ID per active slot (index = slot). A missing or empty entry means the character's starting
    /// weapons (<see cref="PlayerCharacters"/>).
    /// </summary>
    public string[] PlayerWeapons { get; init; } = [];

    /// <summary>One character ID per slot (<c>character/…</c>, index = slot). Missing or empty = no character (base stats).</summary>
    public string[] PlayerCharacters { get; init; } = [];

    /// <summary>
    /// Full starting loadouts per slot (index = slot), up to <see cref="WeaponSlots"/> weapons each. When a slot has an
    /// entry here it replaces that slot's <see cref="PlayerWeapons"/> weapon.
    /// </summary>
    public string[][] PlayerLoadouts { get; init; } = [];

    /// <summary>Weapon slots per player without a character (design: 4 base slots). A character sets its own.</summary>
    public int WeaponSlots { get; init; } = 4;

    /// <summary>Starting items per slot (index = slot). Missing entries mean no items.</summary>
    public string[][] PlayerItems { get; init; } = [];

    public EnemySpawn[] Enemies { get; init; } = [];

    public ulong Seed { get; init; } = 1;

    /// <summary>A wave to run (<c>wave/…</c>): spawns, objective and limits. Null = no wave (fixed scenes).</summary>
    public string? Wave { get; init; }

    /// <summary>A run (<c>run/…</c>, M2): its waves in order with breaks between them. Replaces <see cref="Wave"/>.</summary>
    public string? Run { get; init; }

    /// <summary>The arena (<c>arena/…</c>). Null = an open floor the size of the max-zoom frame (fixed test scenes).</summary>
    public string? Arena { get; init; }

    /// <summary>
    /// The team's difficulty (<c>difficulty/…</c>, M4 Issue 4). Null = none, all knobs neutral (demos, the runner without --difficulty);
    /// the world resolves it once into <see cref="RunScaling"/>.
    /// </summary>
    public string? Difficulty { get; init; }

    /// <summary>
    /// The IDs this run may offer (M4 Issue 6, meta-unlocks.md §2): a snapshot of the profile's available characters,
    /// weapons, mutations and items, built once at run start (<see cref="Profile.UnlockRules.Available(Content.ContentSet, System.Collections.Generic.IEnumerable{string})"/>)
    /// and recorded in the replay, so a replay never reads the live profile. Null = everything (old replays, the
    /// golden scenario, the runner by default). Shops, picks, item picks, branch rewards and recipes read only this.
    /// </summary>
    public string[]? Available { get; init; }
}

public sealed record EnemySpawn(string Enemy, float X, float Y);
