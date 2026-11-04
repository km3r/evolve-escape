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

    /// <summary>One starting weapon ID per active slot (index = slot).</summary>
    public required string[] PlayerWeapons { get; init; }

    /// <summary>Starting items per slot (index = slot). Missing entries mean no items.</summary>
    public string[][] PlayerItems { get; init; } = [];

    public EnemySpawn[] Enemies { get; init; } = [];

    public ulong Seed { get; init; } = 1;

    /// <summary>A wave to run (<c>wave/…</c>): spawns, objective and limits. Null = no wave (fixed scenes).</summary>
    public string? Wave { get; init; }

    /// <summary>Greybox arena size in units (style guide §1: one max-zoom frame is about 46 × 33). Arenas become content in M1.</summary>
    public float ArenaWidth { get; init; } = 46f;
    public float ArenaDepth { get; init; } = 33f;
}

public sealed record EnemySpawn(string Enemy, float X, float Y);
