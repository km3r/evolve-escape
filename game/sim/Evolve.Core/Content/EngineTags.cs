using System;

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
    /// <summary>M2: wave end, step 5 (core-loop.md), for every player.</summary>
    public const string OnWaveEnd = "trigger:on-wave-end";
    /// <summary>M2: the owner starts a dash (position = where it starts).</summary>
    public const string OnDash = "trigger:on-dash";
    /// <summary>M2: the owner loses HP to a hit (Amount = HP lost, Target = the enemy, -1 = none).</summary>
    public const string OnHurt = "trigger:on-hurt";
    /// <summary>When the owner's dash ends (M2: Spring Tendons' landing shockwave).</summary>
    public const string OnDashEnd = "trigger:on-dash-end";
    /// <summary>When a self-disable of the owner starts (M2: the Overclocked vent; Discharge Coil).</summary>
    public const string OnSelfDisable = "trigger:on-self-disable";
    public const string EnemyBoss = "enemy:boss";
    /// <summary>When a freeze the owner causes starts, a boss becoming Frosted included (M2: Cryo-line 3).</summary>
    public const string OnFreeze = "trigger:on-freeze";
    public const string OnPulse = "trigger:on-pulse";
    /// <summary>When one of the owner's weapons fires a shot by hand (M2: Hydra Gland).</summary>
    public const string OnFire = "trigger:on-fire";

    /// <summary>When the owner picks up currency from the floor (Q-220: Medic Specimen). Not in <see cref="All"/>: it is raised only for
    /// players with something that listens, so a pack that doesn't define it stays valid.</summary>
    public const string OnPickup = "trigger:on-pickup";

    /// <summary>One of the owner's heals gave a player HP, themself included (Crash Cart): a <c>verb/heal</c> or a heal pickup they collected; not
    /// regeneration, weapon healing or the heal between waves. Not in <see cref="All"/>, for the same reason as <see cref="OnPickup"/>.</summary>
    public const string OnHeal = "trigger:on-heal";

    public static readonly string[] All = [ModeAuto, ModeAimed, ModeHybrid, TierEvolved, EnemyElite, OnHit, OnKill, OnDeath, OnReaction, OnDash, OnHurt, OnWaveEnd, OnDashEnd, OnSelfDisable, EnemyBoss, OnFreeze, OnFire, OnPulse];
}

/// <summary>
/// The sim cues the engine itself raises (ADR-0004 §1, N1 Issue 5). <c>registries/cues.json</c> still defines them; the
/// loader warns if one is missing and adds it, so an older pack still loads. Every other cue comes from data
/// (<c>verb/play-cue</c>). Like <see cref="EngineTags"/>, this file is the only place code may name a cue ID.
/// </summary>
public static class EngineCues
{
    /// <summary>A boss phase starts (HP crossed a threshold; the breather begins). Subject = the boss, amount = the new phase index (1 = the second phase).</summary>
    public const string BossPhase = "cue/boss-phase";
    /// <summary>A piece of destructible cover broke. No subject; position = the cover's centre.</summary>
    public const string CoverBroke = "cue/cover-broke";

    /// <summary>Bosses that share a fight: one has died and the window for the rest starts. Subject = each boss left, amount = the window in seconds. Not in <see cref="All"/>: only packs with linked fights need it.</summary>
    public const string BossAlone = "cue/boss-alone";
    /// <summary>The window ran out: the rest are enraged. Subject = each boss left, amount = how many.</summary>
    public const string BossEnraged = "cue/boss-enraged";
    /// <summary>A kill paid out extra currency (Jackpot Gland). Position = the enemy, amount = how much. Raised by content; the client shows the amount.</summary>
    public const string Jackpot = "cue/jackpot";
    /// <summary>A character's bonus for this wave was rolled (The Gambler). Owner = the player, amount = its index in the character's <c>waveRolls</c>.</summary>
    public const string WaveRoll = "cue/wave-roll";
    /// <summary>A link broke to keep someone up (Twin). Owner = who was saved, subject = the other player of the link (a slot).</summary>
    public const string LinkSaved = "cue/link-saved";
    /// <summary>A heal reached everyone near a player at once (Medic Specimen). Owner = the player, amount = its radius. Raised by content.</summary>
    public const string HealPulse = "cue/heal-pulse";
    /// <summary>One player's healing reached whoever was hurt most (Triage). Owner = the healer, subject = who was healed (a slot; may be the healer), position = who was healed, amount = the HP.</summary>
    public const string Mended = "cue/mended";

    /// <summary>A pulse, shockwave or zap from a player's implant, serum, set bonus or item. Position = its centre (or the enemy zapped), subject = its status index or -1, amount = its radius.</summary>
    public const string PlayerPulse = "cue/player-pulse";

    /// <summary>Ascend (long-lift.md): an engine stops / starts again, amount = its index; the lift passes a landing, amount = the side. Not in <see cref="All"/>: only packs with an Ascend wave need them.</summary>
    public const string EngineStopped = "cue/engine-stopped", EngineStarted = "cue/engine-started", LandingPassed = "cue/landing-passed";

    /// <summary>An enemy was pushed over an open edge. Owner = who pushed it (-1 = nobody), subject = the enemy, position = where it went over, amount = its type (index into the enemy list). Not in <see cref="All"/>: only packs with open edges need it.</summary>
    public const string PushedOver = "cue/pushed-over";
    /// <summary>A heavy enemy sat down on an objective's spot (Ballast).</summary>
    public const string SatDown = "cue/sat-down";
    /// <summary>A docked boss took enough damage and fell off.</summary>
    public const string KnockedOff = "cue/knocked-off";
    /// <summary>A part of a staged fight reached its phase's end first and leaves until the others have too.</summary>
    public const string PartOut = "cue/part-out";
    /// <summary>A hook caught a player; the damage of the team broke it.</summary>
    public const string Hooked = "cue/hooked", HookBroken = "cue/hook-broken";

    public static readonly string[] All = [BossPhase, CoverBroke, PlayerPulse];
}

/// <summary>
/// The arena feature kinds the core objectives and boss attacks use by default (ADR-0004 §5/§8, N1 Issue 6). Data
/// defines them in <c>features/</c>; a pack set with none of them (the frozen m6 fixture) gets these built-in kinds, with
/// today's numbers, so it still loads and plays the same. Like <see cref="EngineTags"/>, this is the only place code may
/// name a feature ID (directors take theirs from params, defaulting here).
/// </summary>
public static class EngineFeatures
{
    /// <summary>Escape's sealing gas: a share of max HP per second to players and enemies inside.</summary>
    public const string Gas = "feature/gas";
    /// <summary>A force-field door: blocks bodies and the flow field, not shots; pushes out (and hits) whoever is inside when it rises.</summary>
    public const string Door = "feature/door";
    /// <summary>The Lockdown AI's live floor: a hostile zone that hurts enemies too, warned by a telegraph.</summary>
    public const string LiveFloor = "feature/live-floor";

    public static readonly string[] All = [Door, Gas, LiveFloor];

    /// <summary>The built-in kind for an engine ID (today's values; the base pack's files repeat them).</summary>
    public static FeatureKindDef BuiltIn(string id) => id switch
    {
        Gas => new FeatureKindDef
        {
            Id = Gas, Display = "Sealing gas", HurtsEnemies = true, WarningFrames = 60,
            Hurts = new FeatureHurtsDef { MaxHpSharePerSecond = 0.15f }, Notes = "built in (no features/gas.json)",
        },
        Door => new FeatureKindDef
        {
            Id = Door, Display = "Blast door", BlocksBodies = true, BlocksFlow = true, WarningFrames = 60,
            OnSolid = new FeatureOnSolidDef { PushOut = true, Damage = 8f }, Notes = "built in (no features/door.json)",
        },
        LiveFloor => new FeatureKindDef
        {
            Id = LiveFloor, Display = "Live floor", HurtsEnemies = true, WarningFrames = 60, WarningTelegraph = true,
            Hurts = new FeatureHurtsDef { DamagePerTick = 6f }, Notes = "built in (no features/live-floor.json)",
        },
        _ => throw new ArgumentException($"'{id}' is not an engine feature", nameof(id)),
    };
}

/// <summary>Boss channels the code itself reads (<c>registries/channels.json</c>).</summary>
public static class EngineChannels
{
    /// <summary>A docked boss winds itself up (0-1; 0 = it isn't sitting).</summary>
    public const string Winding = "channel/winding", Shaken = "channel/shaken";
}
