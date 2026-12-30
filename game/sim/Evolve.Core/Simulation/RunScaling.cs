using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// Difficulty × player count, resolved once at world start (difficulty.md "Base modes" and "Stacking with player count";
/// M4 Issue 4). Every system that scales by the run's difficulty or its locked player count reads it here:
/// <c>knob(n, d) = waveValue × coopMult(n) × difficultyMult(d)</c>, clamps last, revive charges add.
/// </summary>
/// <remarks>
/// Not state: it is derived from the setup and content, which never change during a run. Every multiplier is applied so
/// that a neutral difficulty (×1, +0) leaves each value bit for bit unchanged (Normal reproduces the golden hash):
/// float products by exactly 1 are exact, and the integer knobs skip their rounding when the multiplier is 1.
/// </remarks>
public sealed class RunScaling
{
    /// <summary>A difficulty never raises an elite chance past this (or past the unscaled chance, if content sets it higher).</summary>
    public const float EliteChanceClamp = 0.25f;

    /// <summary>Objective and arena warnings never get shorter than this (their validators' floor).</summary>
    public const int WarningFloorTicks = 60;

    private static readonly DifficultyDef NeutralDef = new() { Id = "", Display = "" };

    /// <summary>No difficulty, one player: every knob neutral (plug-in contexts outside a world, tests).</summary>
    public static readonly RunScaling Neutral = new(null, NeutralDef, 1, new CombatRulesDef().TelegraphFloorTicks);

    private RunScaling(string? difficultyId, DifficultyDef d, int playerCount, int telegraphFloor)
    {
        DifficultyId = difficultyId;
        Difficulty = d;
        PlayerCount = Math.Clamp(playerCount, 1, SimConstants.MaxPlayers);
        TelegraphFloorTicks = telegraphFloor;
    }

    /// <summary>
    /// Resolve the setup's difficulty at a player count. Null = no step of the ladder: every knob neutral (demos, tools, tests;
    /// since Q-230 no step is neutral itself). Throws on an unknown difficulty ID, like an unknown run.
    /// </summary>
    public static RunScaling Resolve(ContentSet content, int playerCount, string? difficultyId)
    {
        DifficultyDef? d = difficultyId != null
            ? content.Difficulty(difficultyId) ?? throw new ArgumentException($"unknown difficulty '{difficultyId}'", nameof(difficultyId))
            : null;
        return new RunScaling(d?.Id, d ?? NeutralDef, playerCount, content.Combat.TelegraphFloorTicks);
    }

    /// <summary>The same run with other difficulty knobs (live tuning, <see cref="World.Tune"/>); the ID stays.</summary>
    public RunScaling With(DifficultyDef d) => new(DifficultyId, d, PlayerCount, TelegraphFloorTicks) { Biome = Biome };

    /// <summary>The biome being played, for the step's <c>budgetByBiome</c>. Follows the wave index, so it isn't state either.</summary>
    internal string? Biome { get; set; }

    /// <summary>The step's own share of the budget: by player count × by biome. Rewards per kill divide by it, so income doesn't move.</summary>
    private float StepShare => ByPlayers(Difficulty.BudgetByPlayers) * (Biome != null ? Difficulty.BudgetByBiome.GetValueOrDefault(Biome, 1f) : 1f);

    private float BudgetScale => Difficulty.BudgetMultiplier * StepShare;

    /// <summary>The resolved difficulty ID (null when no difficulty registry is loaded).</summary>
    public string? DifficultyId { get; }

    /// <summary>The difficulty's knobs (all neutral without a registry).</summary>
    public DifficultyDef Difficulty { get; }

    /// <summary>The run's locked player count (Q-053), 1–4.</summary>
    public int PlayerCount { get; }

    public int TelegraphFloorTicks { get; }

    /// <summary>A per-player-count table's entry (index = locked count − 1).</summary>
    public float ByPlayers(float[] table) => table[PlayerCount - 1];

    /// <inheritdoc cref="ByPlayers(float[])"/>
    public int ByPlayers(int[] table) => table[PlayerCount - 1];

    // ---------------------------------------------------------------- budget

    /// <summary>A wave's spawn budget scale: its <c>playerMultiplier</c>[n] × <c>budgetMultiplier</c> (threat and rate).</summary>
    public float Budget(float[] playerMultiplier) => ByPlayers(playerMultiplier) * BudgetScale;

    /// <summary>A count that follows the budget (Purge quota and minAlive, escorts): rounded, at least 1 (0 stays 0).</summary>
    public int BudgetCount(int count) =>
        BudgetScale == 1f || count <= 0 ? count : Math.Max(1, (int)Math.Round(count * (decimal)BudgetScale, MidpointRounding.AwayFromZero));

    // ---------------------------------------------------------------- enemies

    /// <summary>A normal enemy's or add's HP scale: the wave's own scale × <c>enemyHpMultiplier</c>.</summary>
    public float EnemyHp(float waveScale) => waveScale * Difficulty.EnemyHpMultiplier;

    /// <summary>An enemy- or boss-sourced hit, bullet, contact or boss hazard.</summary>
    public float EnemyDamage(float amount) => amount * Difficulty.EnemyDamageMultiplier * ByPlayers(Difficulty.EnemyDamageByPlayers);

    /// <summary>A wave's elite chance: base × its player-count row × <c>eliteChanceMultiplier</c>, clamped (see <see cref="EliteChanceClamp"/>).</summary>
    public float EliteChance(float chance, float[] byPlayers)
    {
        float raw = chance * ByPlayers(byPlayers);
        if (Difficulty.EliteChanceMultiplier == 1f) return raw;
        return MathF.Min(raw * Difficulty.EliteChanceMultiplier, MathF.Max(raw, EliteChanceClamp));
    }

    /// <summary>An elite's walking speed × <c>eliteSpeedMultiplier</c>, never past the cap (or past itself, if already faster).</summary>
    public float EliteSpeed(float speed, float cap) =>
        Difficulty.EliteSpeedMultiplier == 1f ? speed : MathF.Min(speed * Difficulty.EliteSpeedMultiplier, MathF.Max(speed, cap));

    /// <summary>A boss's HP scale: its <c>hpByPlayers</c>[n] × <c>bossHpMultiplier</c>.</summary>
    public float BossHp(float[] hpByPlayers) => ByPlayers(hpByPlayers) * Difficulty.BossHpMultiplier;

    /// <summary>A vent's or Hunt target's HP (not terminals).</summary>
    public float ObjectiveHp(float hp) => hp * Difficulty.ObjectiveHpMultiplier;

    // ---------------------------------------------------------------- telegraphs

    /// <summary><c>ceil(ticks × multiplier)</c>, exact for decimal multipliers (1.2 × 30 = 36, not 37). ×1 returns the input.</summary>
    public static int ScaleTicks(int ticks, float multiplier) =>
        multiplier == 1f ? ticks : (int)Math.Ceiling(ticks * (decimal)multiplier);

    /// <summary>An enemy or boss attack's wind-up: <c>max(floor, ceil(base × telegraphMultiplier))</c>.</summary>
    public int AttackTelegraph(int ticks) => Math.Max(TelegraphFloorTicks, ScaleTicks(ticks, Difficulty.TelegraphMultiplier));

    /// <summary>One part of a telegraph (the Sniper's track), scaled with no floor (the floor applies to the total).</summary>
    public int TelegraphPart(int ticks) => ScaleTicks(ticks, Difficulty.TelegraphMultiplier);

    /// <summary>A spawn marker: scaled, floored at the telegraph floor (never raised above its own base).</summary>
    public int SpawnMarker(int ticks) => ticks <= 0 ? ticks : Math.Max(Math.Min(ticks, TelegraphFloorTicks), ScaleTicks(ticks, Difficulty.TelegraphMultiplier));

    /// <summary>An objective or arena warning: scaled, floored at 60 f (never raised above its own base). The caller starts it
    /// earlier; the event doesn't move.</summary>
    public int Warning(int ticks) => Math.Max(Math.Min(ticks, WarningFloorTicks), ScaleTicks(ticks, Difficulty.TelegraphMultiplier));

    // ---------------------------------------------------------------- team and rewards

    /// <summary>The run-wide revive pool: <c>reviveCharges[n] + reviveChargesBonus</c>, at least 0.</summary>
    public int ReviveCharges(int[] byPlayers) =>
        byPlayers.Length == 0 ? 0 : Math.Max(0, byPlayers[Math.Min(PlayerCount, byPlayers.Length) - 1] + Difficulty.ReviveChargesBonus);

    /// <summary>A heal-drop chance before the max-chance clamp.</summary>
    public float HealChance(float chance) => chance * Difficulty.HealDropMultiplier;

    /// <summary>Heal drops per wave, rounded up (Easy ×1.5: 2 / 3 / 3 / 4 → 3 / 5 / 5 / 6).</summary>
    public int HealMaxPerWave(int count) => ScaleTicks(count, Difficulty.HealDropMultiplier);

    /// <summary>XP per kill ×: the player-count row × <c>xpPerKillMultiplier</c>.</summary>
    public float XpPerKill(float[] byPlayers) => ByPlayers(byPlayers) * Difficulty.XpPerKillMultiplier / StepShare;

    /// <summary>Currency per kill ×: the player-count row × <c>currencyPerKillMultiplier</c>.</summary>
    public float CurrencyPerKill(float[] byPlayers) => ByPlayers(byPlayers) * Difficulty.CurrencyPerKillMultiplier / StepShare;
}
