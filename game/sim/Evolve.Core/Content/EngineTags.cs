namespace Evolve.Core.Content;

/// <summary>
/// The only tag values sim or client code may name: tags whose rules the engine itself implements
/// (interactions.md: hybrid weapons at half strength, Evolved weapons never fuse again; the triggers the engine raises).
/// The tag registry still defines them, and the loader warns if one is missing. Everything else is data.
/// A lint test (RegistryLintTests) fails the build if registry values appear anywhere else in code.
/// </summary>
public static class EngineTags
{
    public const string ModeAuto = "mode:auto";
    public const string ModeAimed = "mode:aimed";
    public const string ModeHybrid = "mode:hybrid";
    public const string TierEvolved = "tier:evolved";
    /// <summary>Every elite carries it (the elite base package: HP, size, resists read it).</summary>
    public const string EnemyElite = "enemy:elite";

    public const string OnHit = "trigger:on-hit";
    public const string OnKill = "trigger:on-kill";
    public const string OnDeath = "trigger:on-death";
    public const string OnReaction = "trigger:on-reaction";

    public static readonly string[] All = [ModeAuto, ModeAimed, ModeHybrid, TierEvolved, EnemyElite, OnHit, OnKill, OnDeath, OnReaction];
}
