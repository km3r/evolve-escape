using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    /// <summary>The player-facing word (cards; C3 2026-11-13), e.g. family "Tech". Empty = the ID capitalised.</summary>
    public string Display { get; init; } = "";
    /// <summary>A one-line plain meaning for cards: "Drones and devices: coils, mines and turrets".</summary>
    public string Blurb { get; init; } = "";
    /// <summary>delivery values: "melee" or "ranged" (cards read MELEE / RANGED from the weapon's delivery).</summary>
    public string? Reach { get; init; }
    /// <summary>The UI pictogram name for this tag (ui-ux §21; mode, family, mutation kind). Missing = no icon.</summary>
    public string? Glyph { get; init; }
}

/// <summary><c>weapons/&lt;name&gt;.json</c>.</summary>
public sealed record WeaponDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>
    /// The short name for tight places (break tiles, results, fuse lines; design-system §3.1 reflow step 3, N1 Issue 20):
    /// presentation only, the sim never reads it. Null = <see cref="Display"/>.
    /// </summary>
    public string? Short { get; init; }
    /// <summary><see cref="Short"/>, or <see cref="Display"/> when there is none.</summary>
    public string ShortDisplay => string.IsNullOrWhiteSpace(Short) ? Display : Short;
    /// <summary>How a profile gets it (meta-unlocks.md §2, M4 Issue 6); null = it starts unlocked. Never on Evolved weapons.</summary>
    public UnlockDef? Unlock { get; init; }
    /// <summary>False keeps it out of shop stock (test or reward-only weapons).</summary>
    public bool InShop { get; init; } = true;
    /// <summary>
    /// Two-part hybrids (M2 Evolved): the weapon (a <c>weapon/…</c> with <c>part: true</c>) that fires on its own cadence in the
    /// same slot whether or not the player aims. A hybrid's main weapon is then the aimed part: it fires only by hand. A
    /// <c>mode:auto</c> main keeps firing on its own next to its part (Rot Grinder: saws, and spores it lobs).
    /// </summary>
    public string? AutoPart { get; init; }
    /// <summary>Stat changes for the player holding this weapon (melee: a little armor for fighting up close). Each copy
    /// held counts; gone when it is sold, combined away or fused.</summary>
    public ModifierDef[] WhileHeld { get; init; } = [];
    /// <summary>C10: this aimed weapon's fallback volley (null = combat.json's).</summary>
    public WeaponFallbackDef? Fallback { get; init; }
    /// <summary>A hidden part of a two-part hybrid: never stocked, dropped, fused or given on its own.</summary>
    public bool Part { get; init; }
    /// <summary>For weapons with two element tags: the element this weapon's hits carry (null = the first element tag).</summary>
    public string? HitElement { get; init; }
    /// <summary>Element alternation (Napalm Lance): by hand, each fired cycle carries the next of these; fallback, the first only.</summary>
    public string[] ElementCycle { get; init; } = [];
    /// <summary>This weapon's own tier damage curve (T1–T4), for weapons with a count scaler; null = the shared curve.</summary>
    public float[]? TierDamage { get; init; }
    public string Description { get; init; } = "";
    public required string[] Tags { get; init; }
    public required WeaponStatsDef Stats { get; init; }
    public Dictionary<string, WeaponTierDef>? Tiers { get; init; }
    /// <summary>How it attacks: <c>{ "use": "delivery/beam", "params": { ... } }</c>. None = a projectile.</summary>
    public WeaponDeliveryDef? Delivery { get; init; }
    /// <summary>Effects (ADR-0003 §4): trigger → verbs. They run for hits and kills made with this weapon.</summary>
    public EffectDef[] Effects { get; init; } = [];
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
    /// <summary>Element status stacks per qualifying hit (interactions.md §4.3). Null = the status's <c>stacksPerHit</c>.</summary>
    public int? StatusStacks { get; init; }
    /// <summary>Apply the element status on every Nth qualifying hit of this weapon (throttle for fast weapons and zones).</summary>
    public int StatusEvery { get; init; } = 1;
}

public sealed record WeaponDeliveryDef
{
    public required string Use { get; init; }
    public JsonElement Params { get; init; }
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
    /// <summary>A boss's short epithet for its intro ("riot-control mech"); display only.</summary>
    public string? Epithet { get; init; }
    /// <summary>The HUD's word while a boss is open to extra damage (default "OVERHEATED", for machines); display only.</summary>
    public string? OpeningWord { get; init; }
    public required string Id { get; init; }
    public required string Display { get; init; }
    public string[] Tags { get; init; } = [];
    public int ThreatCost { get; init; } = 1;
    /// <summary>XP per kill before player-count scaling; null = threatCost × <c>xpPerThreat</c> (progression.json).</summary>
    public float? Xp { get; init; }
    /// <summary>Currency per kill before player-count scaling; null = threatCost × <c>currencyPerThreat</c>.</summary>
    public float? Currency { get; init; }
    /// <summary>
    /// Q-152 (a): multiplies this enemy's XP and currency by the run's player count, 1–4 (e.g. [1, 1.6, 2.1, 2.6], the
    /// spawn multiplier). For enemies whose count doesn't scale with players (bosses), so each player still gets what a
    /// solo player would after the per-kill division (Q-052). Null = ×1 at every count.
    /// </summary>
    public float[]? RewardByPlayers { get; init; }
    public required EnemyStatsDef Stats { get; init; }
    /// <summary>Behaviour plug-ins, run in order each tick; the last movement claim wins (ADR-0003 §5). None = chase.</summary>
    public EnemyBehaviourDef[] Behaviours { get; init; } = [];
    /// <summary>
    /// Per-type cap on alive enemies of this type (spawn markers included), by run player count 1–4 (difficulty.md G23).
    /// Empty = only the wave's alive cap applies. Waves may lower it, never raise it.
    /// </summary>
    public int[] MaxAlive { get; init; } = [];
    /// <summary>It grows out of the open floor instead of coming in at the wave's spawn points (static plants).</summary>
    public FloorSpawnDef? FloorSpawn { get; init; }
    /// <summary>A shield it holds toward its target: shots that don't pierce do little against it from that side.</summary>
    public EnemyShieldDef? Shield { get; init; }
    /// <summary>Resist flags (interactions.md §5.8) beyond the elite/boss defaults.</summary>
    public EnemyResistDef Resist { get; init; } = new();
    /// <summary>
    /// An objective target (M3: Lockdown vents; interactions.md §11.2): damage only. No statuses, no on-hit effects, no
    /// kill credit or rewards; auto targeting picks it only when no enemy is in range; mines don't trigger on it.
    /// </summary>
    public bool ObjectiveTarget { get; init; }
    /// <summary>False for a child another enemy makes (a Splitling): its kill doesn't count toward a Purge quota and never drops a heal.</summary>
    public bool CountsForQuota { get; init; } = true;
    /// <summary>A boss (M3 Issue 13): phases by HP share, a breather between them, HP by player count.</summary>
    public BossDef? Boss { get; init; }
    /// <summary>It comes in another enemy's place on some steps of the ladder; no wave lists it.</summary>
    public EnemyVariantDef? Variant { get; init; }
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// An enemy that takes another's place (Q-239): when a wave buys <see cref="Of"/>, this comes instead with the share of the highest
/// step reached. It counts against the other's caps and attack tokens, and may have a cap of its own (<c>maxAlive</c>).
/// </summary>
public sealed record EnemyVariantDef
{
    public required string Of { get; init; }
    /// <summary>Step (<c>difficulty/…</c>) → share of the spawns, 0 to 1, from that step until the next one listed.</summary>
    public required Dictionary<string, float> Share { get; init; }
    /// <summary>Only in these biomes. Empty = everywhere the other one comes.</summary>
    public string[] Biomes { get; init; } = [];
}

/// <summary>
/// A shield held in front (Riot Guard). It takes <see cref="Block"/> of a projectile's damage when it flies in within
/// <see cref="HalfAngleDegrees"/> of where the shield faces. Piercing shots, beams, blasts, melee and floors go past it, and
/// a stunned or frozen one covers nothing.
/// </summary>
public sealed record EnemyShieldDef
{
    public float HalfAngleDegrees { get; init; } = 55f;
    public float Block { get; init; } = 0.85f;
}

/// <summary>Where a <see cref="EnemyDef.FloorSpawn"/> enemy may grow.</summary>
public sealed record FloorSpawnDef
{
    public float FromPlayers { get; init; } = 8f;
    /// <summary>From others of its kind.</summary>
    public float FromOwnKind { get; init; } = 4f;
    /// <summary>From timed or hurting floor and from objective spots (nests, Hold zones, panels).</summary>
    public float FromHazards { get; init; } = 2f;
    public float FromObjectives { get; init; } = 5f;
}

/// <summary>A boss's phases (levels-and-bosses.md: teach → test → twist).</summary>
public sealed record BossDef
{
    /// <summary>In order; phase 0 starts at 1.0 (full HP), each next one at its <c>fromHp</c> share.</summary>
    public required BossPhaseDef[] Phases { get; init; }
    /// <summary>Shielded, behaviours paused, after each threshold (~2 s).</summary>
    public int BreatherTicks { get; init; } = 120;
    /// <summary>Max HP × this by the run's player count.</summary>
    public float[] HpByPlayers { get; init; } = [1f, 1.7f, 2.3f, 2.9f];

    // ---- boss pattern (ADR-0004 §2, N1 Issue 8). A boss with `attacks` is patterned: the pattern runner plays it instead of `behaviours`.

    /// <summary>Attacks by name, each a list of steps; phases list them by name.</summary>
    public Dictionary<string, BossAttackDef>? Attacks { get; init; }
    /// <summary>Named step lists (or one step) that steps reuse with <c>{ "ref": name }</c>.</summary>
    public Dictionary<string, JsonElement>? Fragments { get; init; }
    /// <summary>
    /// The director (ADR-0004 §7, N1 Issue 9): a second track alongside the attacks, a list of
    /// <c>{ "use": "piece/…", "params": {…}, "on": { outcome: [instant steps] } }</c> director pieces, every one run every tick in
    /// list order at the objective's place in the tick (the Lockdown AI's terminals, doors, sync and vents).
    /// </summary>
    public JsonElement Director { get; init; }
    /// <summary>The attack it uses to get out of the way and come back when its fight wants that (<c>link.stages</c>; <c>piece/withdraw</c>).</summary>
    public string? Leave { get; init; }
    /// <summary>The gap an interrupted attack leaves at least (frames; default 30, the Warden's coded value).</summary>
    public int? InterruptGapFrames { get; init; }
    /// <summary>The channels this boss uses (<c>registries/channels.json</c>), up to <c>encounters.maxChannels</c>.</summary>
    public string[] Channels { get; init; } = [];
}

/// <summary>One pattern attack (ADR-0004 §2): its steps.</summary>
public sealed record BossAttackDef
{
    public required JsonElement[] Steps { get; init; }
    /// <summary>A big attack: bosses that share a fight run only so many of these at once (<c>link.bigAttacks</c>).</summary>
    public bool Big { get; init; }
    public string? Notes { get; init; }
}

public sealed record BossPhaseDef
{
    public required float FromHp { get; init; }
    /// <summary>Armor in this phase (null = the enemy's own).</summary>
    public float? Armor { get; init; }

    // ---- pattern fields (ADR-0004 §2; patterned bosses only)

    /// <summary>Steps run once when the phase starts, after the breather (they never take an attack token).</summary>
    public JsonElement[]? OnEnter { get; init; }
    /// <summary>Movement between attacks: <c>"hold"</c>, a movement-only behaviour ID, or <c>{ "use": id, "params": {…} }</c>.</summary>
    public JsonElement Idle { get; init; }
    /// <summary>Frames between one attack ending and the next being picked.</summary>
    public int? GapFrames { get; init; }
    /// <summary><c>priority</c> (list order) or <c>weighted</c>.</summary>
    public string? Pick { get; init; }
    /// <summary>A pick also waits for the shared attack gate (on screen + a free token). Default true.</summary>
    public bool UsesAttackToken { get; init; } = true;
    public PatternAttackEntryDef[]? Attacks { get; init; }
    /// <summary>
    /// One of <see cref="Attacks"/>: the phase's lesson. HP waits at the next threshold until it has been played once, and it
    /// comes at once then, so a strong team still meets it. Not for the last phase or a staged fight.
    /// </summary>
    public string? ShowFirst { get; init; }
}

/// <summary>One attack a phase may pick (ADR-0004 §2 phase <c>attacks</c>).</summary>
public sealed record PatternAttackEntryDef
{
    public required string Attack { get; init; }
    public float Weight { get; init; } = 1f;
    public PatternConditionDef? If { get; init; }
    /// <summary>Used this many times in a row, it's skipped (0 = no limit).</summary>
    public int MaxStreak { get; init; }
    /// <summary>A clock: eligible when due (seconds; 0 = never in that phase).</summary>
    public Encounters.Patterns.Adaptive? EverySeconds { get; init; }
    /// <summary>A shared clock's name (default: the attack's own).</summary>
    public string? Clock { get; init; }
    /// <summary><c>start</c> (default) or <c>end</c>.</summary>
    public string? ResetAt { get; init; }
    /// <summary>Overrides the phase's gap after this attack.</summary>
    public int? GapFrames { get; init; }
}

/// <summary>A pattern condition (ADR-0004 §2 <c>if</c>): every field given must hold. Checked against the picked target.</summary>
public sealed record PatternConditionDef
{
    public bool? ClearShot { get; init; }
    public float? InRange { get; init; }
    public float? OutOfRange { get; init; }
    public int? PhaseAtLeast { get; init; }
    public int? PlayersUpAtLeast { get; init; }
    public int? PlayersUpAtMost { get; init; }
    /// <summary>Someone is on a leash, or was just freed (true), or nobody is (false).</summary>
    public bool? Leashed { get; init; }
    /// <summary>In a fight with several parts: every other one is dead or out of the way (true), or not (false).</summary>
    public bool? Alone { get; init; }
    /// <summary>A latched runner event, e.g. <c>channel-closed:channel/shell</c>; consumed when the attack starts.</summary>
    public string? Pending { get; init; }
    /// <summary>Only from this step of the ladder on (a <c>difficulty/…</c> ID): what a boss learns.</summary>
    public string? FromDifficulty { get; init; }
    /// <summary>Only before that step: what the learned move replaces. Runs without a difficulty count as before.</summary>
    public string? BeforeDifficulty { get; init; }
}

/// <summary>One boss channel (<c>registries/channels.json</c>, ADR-0004 §4).</summary>
public sealed record ChannelDef
{
    /// <summary><c>channel/&lt;name&gt;</c>.</summary>
    public required string Id { get; init; }
    public float Default { get; init; }
    /// <summary>What the engine reads it for: <c>immune</c>, <c>damage-taken</c>, or none (presentation only). Runner built-ins: <c>phase</c>, <c>breather</c> (read-only).</summary>
    public string? Role { get; init; }
    /// <summary>The debug overlay's label.</summary>
    public string? Display { get; init; }
}

public sealed record ChannelRegistryDef
{
    public required ChannelDef[] Channels { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Per-enemy resist flags (interactions.md §5.8).</summary>
public sealed record EnemyResistDef
{
    /// <summary><c>immune</c>: knockback, pull and throw do nothing (anchored enemies: Sentry). Null = the default rule.</summary>
    public string? Displace { get; init; }
    /// <summary>A push shorter than this moves it but doesn't cancel its attack (Q-233; the general rule is 0.5 u).</summary>
    public float SteadyUnder { get; init; }
}

public sealed record EnemyStatsDef
{
    public required float Hp { get; init; }
    public float MoveSpeed { get; init; }
    public required float Radius { get; init; }
    public float ContactDamage { get; init; }
    /// <summary>Reduces damage taken: reduction = armor / (armor + armorConstant). Never below 0 after shred.</summary>
    public float Armor { get; init; }
    /// <summary>Contact damage repeats at most this often (per enemy).</summary>
    public float ContactCooldownSeconds { get; init; } = 0.5f;
    /// <summary>Solid enemies block player movement (Sentry).</summary>
    public bool Solid { get; init; }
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
    HpRegen,
    Threat,
    ElementStacks,
    FreezeDuration,
    Dodge,
    DashCooldownReduction,
    /// <summary>Scales the currency pickup's collect and magnet radius (M2 Issue 3).</summary>
    PickupRange,
    /// <summary>Fusion fee discount (negative = cheaper; the fee floors at 25%, M2 Issue 9).</summary>
    FusionFee,
    /// <summary>Extra jumps for jolt chains the player starts (total capped at 3).</summary>
    ChainJumps,
    /// <summary>Extra chain jump radius (units).</summary>
    ChainRadius,
    /// <summary>Extra share of the hit each jump deals.</summary>
    ChainDamage,
    /// <summary>&gt; 0: the player's chain jumps can trigger reactions (Volt 3).</summary>
    ChainCanReact,
    /// <summary>Reaction damage pool (Neural 3): reactions deal × (1 + this).</summary>
    ReactionDamage,
    /// <summary>Damage reduction from auras (Taunt Gland): joins the armor × Threat DR product before the clamp.</summary>
    DamageReduction,
    /// <summary>Seconds a hand-aimed hit makes its enemy the focus target that auto weapons prefer (Targeting Eye). 0 = off.</summary>
    FocusTarget,
    /// <summary>Size of the player's explosions, bursts, clouds and mines: radius × (1 + this).</summary>
    BlastSize,
    /// <summary>The share of weapon damage that heals the attacker (hits and weapon clouds; not status, reactions or objective targets).</summary>
    Lifesteal,
    /// <summary>How much faster weapon damage may heal: the lifesteal limit × (1 + this).</summary>
    LifestealRate,
    /// <summary>Better rolls: stat card tiers, shop weapon tiers, rarer items, heal drops. Each rule's own data says how much a point does.</summary>
    Luck,
    /// <summary>Heal pickup drop chance from your kills: × (1 + this) (Q-108).</summary>
    HealDropChance,
    /// <summary>Heal pickup amount on you: × (1 + this), up to the rules' cap (Q-108).</summary>
    HealPickupPower,
    /// <summary>Small drones that always fight beside the player, rounded down (Q-220: Hive).</summary>
    Drones,
    /// <summary>&gt; 0: the player's small drones attack what their aimed weapons hit (Hive Mind).</summary>
    DroneFocus,
    /// <summary>&gt; 0: the player's small drones take the element of their first weapon that has one (Hive 3).</summary>
    DroneElement,
    /// <summary>Added to a character link's share, half of it to the share they get alone (Twin's Synced Cortex).</summary>
    LinkShare,
    /// <summary>How much faster the player stands a teammate up: channel speed × (1 + this) (Triage). The fastest reviver counts.</summary>
    ReviveSpeed,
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
    /// <summary>What it does, in one short sentence for the player. Display only.</summary>
    public string Text { get; init; } = "";
    /// <summary>Its pictogram on a stat pick (presentation/glyphs.json), or null. Display only.</summary>
    public string? Glyph { get; init; }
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
    /// <summary>Only while this holds (M2: "while you aim them", "above 50% HP"); re-checked every tick.</summary>
    public ModifierConditionDef? When { get; init; }
}

/// <summary>A live condition on a modifier. All set fields must hold.</summary>
public sealed record ModifierConditionDef
{
    /// <summary>true = only while aiming by hand (aiming, grace, focus); false = only on fallback.</summary>
    public bool? Aimed { get; init; }
    /// <summary>true = only while the player isn't aiming at all, whatever weapon the hit comes from (Autopilot): <see cref="Aimed"/> reads
    /// the hit, and an auto weapon's hits are never aimed.</summary>
    public bool? HandsOff { get; init; }
    /// <summary>Owner's HP share strictly above this.</summary>
    public float? HpAbove { get; init; }
    /// <summary>Owner's HP share at or below this.</summary>
    public float? HpAtOrBelow { get; init; }
    /// <summary>Reaction damage only: the reaction's triggering hit was (true) or wasn't (false) aimed by hand (Neural 3).</summary>
    public bool? TriggerAimed { get; init; }

    // Known only when a weapon hit lands (Q-193): they join that hit's own damage, never the player's stats.
    /// <summary>true = only the player's first hit on that enemy.</summary>
    public bool? FirstHit { get; init; }
    /// <summary>Only every Nth hit of each weapon (6 = the 6th, 12th …).</summary>
    public int? EveryNthHit { get; init; }
    /// <summary>Only on a target with this status.</summary>
    public string? TargetStatus { get; init; }

    [JsonIgnore] public bool AtHit => FirstHit != null || EveryNthHit != null || TargetStatus != null;
}

/// <summary>
/// A modifier that scales with a live count: <c>valuePer × count</c>, recomputed whenever the count can change. The
/// count is a source registered by ID in <c>World.CountSources</c> (<c>count/empty-weapon-slots</c>, <c>count/strains-held</c>).
/// </summary>
public sealed record CountModifierDef
{
    public required string Stat { get; init; }
    public ModifierOp Op { get; init; } = ModifierOp.Flat;
    public required float ValuePer { get; init; }
    public required string Count { get; init; }
    /// <summary><c>count/enemies-near</c>: only enemies with this status (null = every enemy).</summary>
    public string? Status { get; init; }
    /// <summary>Cap on the count (0 = none).</summary>
    public int Max { get; init; }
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
    /// <summary>How a profile gets it (meta-unlocks.md §2, M4 Issue 6); null = it starts unlocked.</summary>
    public UnlockDef? Unlock { get; init; }
    /// <summary>1 common · 2 uncommon · 3 rare (branch-rewards.md: Bonus item weights, the Special shop's rare stock).</summary>
    public int Rarity { get; init; } = 1;
    public string Description { get; init; } = "";
    public string[] Tags { get; init; } = [];
    public int Price { get; init; }
    public ModifierDef[] Modifiers { get; init; } = [];
    /// <summary>Effects (ADR-0003 §4): trigger → verbs. They run for every hit and kill of the player holding the item.</summary>
    public EffectDef[] Effects { get; init; } = [];
    /// <summary>Offered once: never stocked again after the player owns it (rule items, items/*.md).</summary>
    public bool Unique { get; init; }
    /// <summary>At most this many per player (0 = no limit): never offered past it.</summary>
    public int MaxHeld { get; init; }
    /// <summary>Does nothing without this system (<c>registries/tools.json</c> ID): not offered on a step that closes it.</summary>
    public string? NeedsTool { get; init; }
    /// <summary>Modifiers that scale with a live count (M2: "+10% damage per empty weapon slot").</summary>
    public CountModifierDef[] CountModifiers { get; init; } = [];
    /// <summary>Recipe hints show the exact partner and result for the player's weapons, this run (Recipe Scanner).</summary>
    public bool RevealsRecipes { get; init; }
    /// <summary>The effect in a few words for the shop card (about 30 characters); the full text shows when it's selected.</summary>
    public string? Short { get; init; }
    /// <summary>Its pictogram, a name in <c>presentation/glyphs.json</c> (Q-169); null = the item mark.</summary>
    public string? Glyph { get; init; }
    /// <summary>Combo themes it belongs to (<c>registries/links.json</c>): the shop leans toward items that share one with what the player owns.</summary>
    public string[] Links { get; init; } = [];
    /// <summary>A passive aura on the holder and nearby allies, like a mutation's (same-stat auras don't add up: the strongest wins).</summary>
    public PlayerAuraDef? Aura { get; init; }
    /// <summary>Each copy already owned raises the shop price by this share, compounding (0.5 = ×1.5 per copy; 0 = fixed price).</summary>
    public float PriceRisePerCopy { get; init; }
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

// ---------------------------------------------------------------- mutations (M2 Issue 5)

public enum MutationKind { Serum, Implant }

/// <summary>
/// <c>strains/&lt;name&gt;.json</c> (progression.md §3.5): a mutation family with set bonuses at 2 and 3 mutations. A bonus
/// is modifiers and effects like an item's; it turns on at its count and off when the count drops (implant replace).
/// </summary>
public sealed record StrainDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>The <c>strain:</c> tag its mutations carry.</summary>
    public required string Tag { get; init; }
    public SetBonusDef[] Sets { get; init; } = [];
    /// <summary>Chip colour, <c>#RRGGBB</c> (ui-ux §21: a filled chip with a dark pictogram; palette lint <c>buildLint</c>).</summary>
    public string? Color { get; init; }
    /// <summary>The chip's pictogram name (ui-ux §21). Unknown or missing = the display word's first letter.</summary>
    public string? Glyph { get; init; }
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

public sealed record SetBonusDef
{
    /// <summary>Mutations of the strain needed (2 or 3).</summary>
    public required int Count { get; init; }
    public string Description { get; init; } = "";
    public ModifierDef[] Modifiers { get; init; } = [];
    public EffectDef[] Effects { get; init; } = [];
    /// <summary>True while the bonus is described but not yet built (it does nothing in play).</summary>
    public bool Pending { get; init; }
}

/// <summary>
/// <c>mutations/&lt;name&gt;.json</c> (progression.md §3): a serum (stacks without limit) or an implant (one per body
/// slot, Issue 6). Every mutation has exactly one strain. Effects use the item effect model.
/// </summary>
public sealed record MutationDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>How a profile gets it (meta-unlocks.md §2, M4 Issue 6); null = it starts unlocked. An exclusive also needs its character.</summary>
    public UnlockDef? Unlock { get; init; }
    /// <summary>The card text.</summary>
    public string Description { get; init; } = "";
    public required MutationKind Kind { get; init; }
    /// <summary>Its one <c>strain:</c> tag.</summary>
    public required string Strain { get; init; }
    /// <summary>Implants: the <c>slot:</c> tag of the body slot it fills.</summary>
    public string? Slot { get; init; }
    /// <summary>Extra tags (e.g. <c>effect:bridge</c>).</summary>
    public string[] Tags { get; init; } = [];
    public ModifierDef[] Modifiers { get; init; } = [];
    public EffectDef[] Effects { get; init; } = [];
    /// <summary>Modifiers that scale with a live count (Adaptive Cortex: per strain held).</summary>
    public CountModifierDef[] CountModifiers { get; init; } = [];
    /// <summary>An element fill for element-less weapons matching the filter (progression.md §3.3).</summary>
    public ElementFillDef? Fill { get; init; }
    /// <summary>A passive aura on allies near the holder (Taunt Gland). Stops while the holder is out.</summary>
    public PlayerAuraDef? Aura { get; init; }
    /// <summary>Only this character is offered it (and with a higher weight).</summary>
    public string? Exclusive { get; init; }
    /// <summary>What it needs to do anything: each filter must match a weapon the player holds. Offers make an implant that doesn't fit rare (Q-193).</summary>
    public TagFilterDef[] Needs { get; init; } = [];
    /// <summary>Implants: what a second copy turns it into (Q-193). The loader makes it a mutation of its own, <c>&lt;id&gt;-mk2</c>.</summary>
    public MutationMk2Def? Mk2 { get; init; }
    /// <summary>Its pictogram, a name in <c>presentation/glyphs.json</c> (Q-169: serums); null = the kind's own mark.</summary>
    public string? Glyph { get; init; }
    /// <summary>Set by the loader on a Mk II: the implant it upgrades. Never written in data.</summary>
    [JsonIgnore] public string? UpgradeOf { get; init; }
    /// <summary>Offer weight (rare mutations below 1).</summary>
    public float Weight { get; init; } = 1f;
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>An implant's Mk II: its card text and the parts that change; a part left out stays as the implant's.</summary>
public sealed record MutationMk2Def
{
    public required string Description { get; init; }
    public ModifierDef[]? Modifiers { get; init; }
    public EffectDef[]? Effects { get; init; }
    public CountModifierDef[]? CountModifiers { get; init; }
    public PlayerAuraDef? Aura { get; init; }
}

/// <summary>
/// A player aura (M2: Taunt Gland): allies within <see cref="Radius"/> get <see cref="Ally"/> × (1 + the holder's
/// <see cref="ScaleStat"/>), capped at <see cref="Max"/>; the holder gets <see cref="Self"/>. Same-stat auras don't
/// stack on one player: the strongest applies (effect:support no-stack).
/// </summary>
public sealed record PlayerAuraDef
{
    public required string Stat { get; init; }
    public required float Radius { get; init; }
    public required float Ally { get; init; }
    public float Self { get; init; }
    public float Max { get; init; } = float.MaxValue;
    public string? ScaleStat { get; init; }
    /// <summary>
    /// The share of <see cref="ScaleStat"/> the holder's own value gets (M4, Triage: self × (1 + SP × share), capped at
    /// <see cref="Max"/>). 0 (default) = the self value is fixed.
    /// </summary>
    public float SelfScaleShare { get; init; }
}

public sealed record ElementFillDef
{
    /// <summary>An <c>element:</c> tag.</summary>
    public required string Element { get; init; }
    public TagFilterDef? Filter { get; init; }
}

// ---------------------------------------------------------------- characters (M1 Issue 18)

/// <summary>
/// A playable character (<c>characters/</c>, characters.md): stat modifiers, family restrictions, weapon slots, starting
/// weapons, a role and its rule text, an optional mechanic plug-in, and an optional element fill.
/// </summary>
public sealed record CharacterDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>Team role shown in character select (tank, damage, control, support, any).</summary>
    public required string Role { get; init; }
    /// <summary>The character's rule in one or two lines, shown in character select.</summary>
    public string Rule { get; init; } = "";
    public string Description { get; init; } = "";
    /// <summary>Starting weapons (at least one; at most <see cref="WeaponSlots"/>).</summary>
    public required string[] StartingWeapons { get; init; }
    /// <summary>Weapons the player may start with instead, one of them, in place of all of <see cref="StartingWeapons"/> (character select; <see cref="Runs.StartRules"/>). Bots keep the default.</summary>
    public string[] StartingChoices { get; init; } = [];
    /// <summary>Any unlocked base weapon the character can hold may be that choice (Baseline).</summary>
    public bool StartingAny { get; init; }
    public int WeaponSlots { get; init; } = 4;
    public ModifierDef[] Modifiers { get; init; } = [];
    /// <summary>Tags this character can't hold: any weapon carrying one is refused (interactions.md §5.2).</summary>
    public string[] CannotUse { get; init; } = [];
    /// <summary>Weapon tags of which a weapon needs at least one to be held (Breaker: <c>family:melee</c>); empty = no such rule.</summary>
    public string[] OnlyUse { get; init; } = [];
    /// <summary>A character mechanic plug-in (<c>mechanic/…</c>) with its parameters (M1 Issue 19).</summary>
    public CharacterMechanicDef? Mechanic { get; init; }
    /// <summary>Element fill (progression.md §3.3): element-less weapons of this player get this element tag (M1 Issue 20).</summary>
    public string? ElementFill { get; init; }
    /// <summary>The character's own trigger effects (Q-220; Meltdown, Carrier): the same shape as a mutation's, from the start of the run.</summary>
    public EffectDef[] Effects { get; init; } = [];
    /// <summary>Bonuses that grow with a live count (Swarm Host: a drone every 2 levels), as on a mutation.</summary>
    public CountModifierDef[] CountModifiers { get; init; } = [];
    /// <summary>Strain tags (<c>strain:…</c>) this character's mutation offers lean toward (economy-m2.md §6).</summary>
    public string[] StrainLean { get; init; } = [];
    /// <summary>A character aura (M4, Triage): same shape and tick as a mutation's <c>aura</c>; off while the holder is out.</summary>
    public PlayerAuraDef? Aura { get; init; }
    /// <summary>A link to the nearest ally that shares base stats both ways (Twin, Q-220).</summary>
    public PlayerLinkDef? Link { get; init; }
    /// <summary>The player's drones go where they aim (Swarm Host, Q-236); null = drones only circle them.</summary>
    public DronePointDef? DronePoint { get; init; }
    /// <summary>Shop cards cost up to this share more or less than normal, rolled per card (The Gambler, Q-220). 0 = normal prices.</summary>
    public float PriceSwing { get; init; }
    /// <summary>One of these bonuses, picked at random, holds for each wave (The Gambler, Q-220); empty = none.</summary>
    public ModifierDef[] WaveRolls { get; init; } = [];
    /// <summary>How a profile gets it (meta-unlocks.md §2, M4 Issue 6); null = it starts unlocked.</summary>
    public UnlockDef? Unlock { get; init; }
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>A character's link: the holder and the nearest ally in range get a share of each other's base stats.</summary>
public sealed record PlayerLinkDef
{
    public required float Radius { get; init; }
    /// <summary>Share of the other's base stats each of the two gets.</summary>
    public required float Share { get; init; }
    /// <summary>Share of their own base stats the holder gets while linked to nobody.</summary>
    public float Self { get; init; }
    /// <summary>Once a wave, when either of the two would go out, the link breaks instead and they keep this share of max HP. 0 = never.</summary>
    public float Save { get; init; }
    public required LinkStatDef[] Stats { get; init; }
    /// <summary>When the link breaks to save one of them, both get this for <see cref="BreakFrames"/>.</summary>
    public ModifierDef? BreakBuff { get; init; }
    public int BreakFrames { get; init; }
    /// <summary>In a run alone, this many small drones stand in for the ally: the link holds on to them and saves the player, and they are gone for the rest of that wave.</summary>
    public int DronesAlone { get; init; }
    /// <summary>Alone, the share of max HP left after a save (0 = the same as <see cref="Save"/>).</summary>
    public float SaveAlone { get; init; }
}

/// <summary>Drones that go where their owner aims: they circle the enemy nearest the aim line and shoot it, and come back when the aim is let go.</summary>
public sealed record DronePointDef
{
    /// <summary>How far from their owner they go.</summary>
    public required float Reach { get; init; }
    /// <summary>An enemy this far off the aim line still counts as pointed at.</summary>
    public required float HalfAngleDegrees { get; init; }
}

public sealed record LinkStatDef
{
    public required string Stat { get; init; }
    public ModifierOp Op { get; init; } = ModifierOp.Flat;
}

public sealed record CharacterMechanicDef
{
    public required string Use { get; init; }
    public System.Text.Json.JsonElement Params { get; init; }
}

// ---------------------------------------------------------------- elite traits (M1 Issue 21)

/// <summary>
/// An elite trait (<c>elite-traits/</c>, elite-*.md): what an elite of any archetype gains on top of the elite base
/// package (combat rules: HP, size, the elite tag). One trait per elite, or a pair of them on steps whose <c>eliteTraits</c> is 2
/// (<see cref="Parts"/>); spawns roll them on the EliteTraits stream.
/// </summary>
public sealed record EliteTraitDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public string Description { get; init; } = "";
    /// <summary>Flat armor added to the archetype's base armor, then capped at <see cref="ArmorCap"/> (0 = no cap).</summary>
    public float Armor { get; init; }
    public float ArmorCap { get; init; }
    /// <summary>Added to the enemy move-speed pool (walking only: wind-ups, dashes and bullets never change).</summary>
    public float MoveSpeedBonus { get; init; }
    /// <summary>A burst on death after a ring telegraph; players only, untargeted.</summary>
    public EliteDeathBurstDef? DeathBurst { get; init; }
    /// <summary>Archetypes this trait can't roll on (the roll rerolls).</summary>
    public string[] ExcludeEnemies { get; init; } = [];
    /// <summary>Heals when left alone (Biome 2's regenerating elites).</summary>
    public EliteRegenDef? Regen { get; init; }
    /// <summary>Only rolls in waves of these biomes. Empty = everywhere.</summary>
    public string[] Biomes { get; init; } = [];
    /// <summary>Enemies near it walk faster.</summary>
    public EliteRallyDef? Rally { get; init; }
    /// <summary>Only from this step of the ladder on.</summary>
    public string? FromDifficulty { get; init; }
    /// <summary>The two traits a pair is made of (built at load, never in data); empty for a trait of its own.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string[] Parts { get; init; } = [];
    /// <summary>True = never on static enemies (move speed 0).</summary>
    public bool RequiresMovement { get; init; }
    /// <summary>Overlay color for the client (hex).</summary>
    public string Color { get; init; } = "#ffffff";
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Everyone within <see cref="Radius"/> of the elite (not itself) walks this much faster, up to the speed cap.</summary>
public sealed record EliteRallyDef
{
    public float Radius { get; init; } = 5f;
    public float SpeedBonus { get; init; } = 0.25f;
}

/// <summary>Healing after <see cref="DelayTicks"/> without damage: a share of max HP a second, capped.</summary>
public sealed record EliteRegenDef
{
    public int DelayTicks { get; init; } = 90;
    public float SharePerSecond { get; init; } = 0.05f;
    public float MaxPerSecond { get; init; } = 25f;
}

public sealed record EliteDeathBurstDef
{
    public int FuseTicks { get; init; } = 30;
    public float Damage { get; init; } = 15f;
    public float Radius { get; init; } = 2.5f;
    /// <summary>Radius by enemy tag (heavy class: 3 u); the largest match wins.</summary>
    public Dictionary<string, float> RadiusByTag { get; init; } = new();
}

// ---------------------------------------------------------------- combat rules (M1 Issue 6)

/// <summary><c>registries/combat.json</c>: rules for aiming (combat-and-controls.md "Aiming"). Later packs replace it.</summary>
/// <summary>The solo second wind (Q-054): back after a delay at a share of max HP, then briefly invulnerable.</summary>
public sealed record SecondWindDef
{
    public float DelaySeconds { get; init; } = 2f;
    public float HpFraction { get; init; } = 0.5f;
    public float InvulnSeconds { get; init; } = 2f;
}

/// <summary>2P+ marker revives (coop.md "Revives at 2P+", M5 Issue 2; Q-151): stand in the ring to channel; one team
/// charge is spent on completion.</summary>
public sealed record ReviveDef
{
    /// <summary>Ring radius around the downed body (inclusive, QA G19).</summary>
    public float Radius { get; init; } = 1.5f;
    public float ChannelSeconds { get; init; } = 2f;
    /// <summary>Speed with 2+ revivers in the ring (no further gain).</summary>
    public float GroupSpeed { get; init; } = 1.5f;
    /// <summary>Each landed hit on a reviver freezes progress this long (restarts, doesn't stack).</summary>
    public float HitPauseSeconds { get; init; } = 0.5f;
    /// <summary>With nobody in the ring, progress holds this long, then resets to 0.</summary>
    public float LeaveGraceSeconds { get; init; } = 1f;
    public float HpFraction { get; init; } = 0.5f;
    public float InvulnSeconds { get; init; } = 1.5f;
}

public sealed record CombatRulesDef
{
    /// <summary>The run-wide team revive pool by the run's player count (Q-061: 1/2/3/4).</summary>
    public int[] ReviveCharges { get; init; } = [1, 2, 3, 4];
    public SecondWindDef SecondWind { get; init; } = new();
    public ReviveDef Revive { get; init; } = new();
    /// <summary>Aimed weapons on fallback fire at this share of their rate (−55% → 0.45).</summary>
    public float AimFallbackRate { get; init; } = 0.45f;
    /// <summary>Ticks after the stick goes idle that aimed weapons keep firing in the last direction.</summary>
    public int AimGraceTicks { get; init; } = 12;
    /// <summary>Right-stick deadzone (a per-player setting later). Inside it, the aim counts as idle.</summary>
    public float AimDeadzone { get; init; } = 0.25f;
    /// <summary>Universal dash (combat-and-controls.md "Dash"): distance in units over <see cref="DashTicks"/>.</summary>
    public float DashDistance { get; init; } = 3f;
    public int DashTicks { get; init; } = 10;
    /// <summary>Invulnerability to hits from the dash's first tick.</summary>
    public int DashIFrames { get; init; } = 8;
    public float DashCooldownSeconds { get; init; } = 1.5f;
    /// <summary>A dash press in the last this-many frames of the cooldown dashes on the first ready frame (G25); earlier presses drop.</summary>
    public int DashBufferTicks { get; init; } = 6;
    /// <summary>After a contact hit, more contact hits on that player are ignored this long (G12); bullets and strikes are never limited.</summary>
    public int ContactGraceTicks { get; init; } = 10;
    /// <summary>The absolute telegraph floor (enemies.md): no attack lands sooner than this after its telegraph appears.</summary>
    public int TelegraphFloorTicks { get; init; } = 24;
    /// <summary>Zones damage on entry, then every this many ticks while you stay inside.</summary>
    public int ZoneIntervalTicks { get; init; } = 30;
    /// <summary>Encounter caps (ADR-0004 §1): arena features and, later, boss patterns.</summary>
    public EncounterRulesDef Encounters { get; init; } = new();
    /// <summary>Combined player damage reduction (armor × Threat DR × future sources) is clamped here (interactions.md §5.10).</summary>
    public float PlayerDrCap { get; init; } = 0.65f;
    /// <summary>The most lifesteal can heal per second, as a share of max HP.</summary>
    public float LifestealCap { get; init; } = 0.015f;
    /// <summary>Threat DR per point of the Threat stat (1 point = +100% Threat), on <c>targeted</c> attacks by an enemy targeting you.</summary>
    public float ThreatDrPerPoint { get; init; } = 0.10f;
    public float ThreatDrMax { get; init; } = 0.30f;
    /// <summary>Enemies re-pick their target this often (score = distance ÷ (1 + Threat)); staggered by enemy id.</summary>
    public int TargetRepickTicks { get; init; } = 60;
    /// <summary>Elite base package (elite-armored.md): the tag every elite carries, HP and size multipliers.</summary>
    public string EliteTag { get; init; } = EngineTags.EnemyElite;
    public float EliteHpMultiplier { get; init; } = 2.25f;
    public float EliteScale { get; init; } = 1.2f;
    /// <summary>Enemy move-speed pool bounds (interactions.md §5.1): at least this share of base, at most this many u/s.</summary>
    public float EnemySpeedFloor { get; init; } = 0.5f;
    public float EnemySpeedCap { get; init; } = 5.4f;
    /// <summary>A player hit by a death/fuse burst ignores further such bursts this long (enemies.md, G15).</summary>
    public int BurstGraceTicks { get; init; } = 30;
    /// <summary>"On screen" = centre at least this far inside the sim's camera frame (G13); off-screen death bursts fizzle.</summary>
    public float OnScreenInset { get; init; } = 1f;
    /// <summary>Aimed weapons on fallback keep their target, but switch to an enemy this close to the player (M1 playtest C1, 2.5–3 u).</summary>
    public float FallbackThreatRange { get; init; } = 2.75f;
    /// <summary>Per-hit damage by weapon tier T1–T4 (weapons.md shared tier curve); attack rate is flat across tiers.</summary>
    public float[] TierDamage { get; init; } = [1f, 1.5f, 2.2f, 3f];
    /// <summary>Evolved levels E1–E3 (Q-109, progression.md §4.1).</summary>
    public EvolvedRulesDef Evolved { get; init; } = new();
    /// <summary>C10: aimed weapons on fallback fire in volleys of this many shots (same average rate; 1 = single shots).</summary>
    public int FallbackVolley { get; init; } = 1;
    /// <summary>Ticks between the shots of a fallback volley.</summary>
    public int FallbackVolleyGapTicks { get; init; } = 6;
    /// <summary>Attacks marked <c>heavy</c> must recover at least this long (the punish window, G17).</summary>
    public int HeavyRecoveryMinFrames { get; init; } = 30;
    public string? Notes { get; init; }
}

/// <summary>An aimed weapon's fallback volley (C10): shots per volley and ticks between them; null = combat.json.</summary>
public sealed record WeaponFallbackDef
{
    public int? Volley { get; init; }
    public int? VolleyGapTicks { get; init; }
}

/// <summary>
/// Evolved levels (Q-109/Q-111 (a), progression.md §4.1): fusing two parents gives feed points by their tiers
/// (<see cref="PointsByTier"/>, T1 = 1); feeding a parent copy adds its points. The level is how many of
/// <see cref="LevelPoints"/> the points reach (at least 1); damage × <see cref="TierDamage"/> by level.
/// </summary>
public sealed record EvolvedRulesDef
{
    public float[] TierDamage { get; init; } = [0.5f, 0.73f, 1f];
    public int[] LevelPoints { get; init; } = [4, 8, 16];
    public int[] PointsByTier { get; init; } = [1, 2, 4, 8];
}

// ---------------------------------------------------------------- camera (M0 Issue 9)

/// <summary><c>registries/camera.json</c>: camera framing and the hard wall (style guide §1). Later packs replace it.</summary>
public sealed record CameraRulesDef
{
    public float PitchDegrees { get; init; } = 60f;
    /// <summary>Closest zoom: orthographic size in units (the visible vertical extent).</summary>
    public float MinSize { get; init; } = 18f;
    /// <summary>Max zoom-out, from the 48 px minimum player height at 1280×800 (Q-066).</summary>
    public float MaxSize { get; init; } = 28.6f;
    /// <summary>Space kept around the players' bounding box, in units.</summary>
    public float Margin { get; init; } = 4f;
    /// <summary>Hard-wall inset per side at max zoom, as a fraction of the frame (Q-059).</summary>
    public float WallInset { get; init; } = 0.05f;
    /// <summary>The binding aspect (16:10). Wider screens show extra floor at the sides; the wall never depends on the screen.</summary>
    public float ReferenceAspect { get; init; } = 1.6f;
    /// <summary>Client-side easing of the framing, in seconds.</summary>
    public float EaseSeconds { get; init; } = 0.3f;
    /// <summary>Client-side cap on the framing's pan speed (units/s), so a jump in the target (an objective entering or leaving
    /// the frame, e.g. the next Escape panel) glides instead of snapping. Above normal player speed. 0 = no cap.</summary>
    public float MaxPanSpeed { get; init; }
    /// <summary>The same cap on zoom (orthographic size units/s). 0 = no cap.</summary>
    public float MaxZoomSpeed { get; init; }
    /// <summary>The standard character used by the minimum-height rule.</summary>
    public float PlayerHeight { get; init; } = 1.7f;
    public float PlayerWidth { get; init; } = 1f;
    public string? Notes { get; init; }
    /// <summary>Waves: the frame always shows at least this share of the arena's area (levels-and-bosses.md: ≥ 60%). 0 = off.</summary>
    public float MinArenaShare { get; init; }
}

// ---------------------------------------------------------------- effects, statuses, elements (M0 Issue 8)

/// <summary>One effect: a trigger, optional conditions, and verb calls (ADR-0003 §4).</summary>
public sealed record EffectDef
{
    /// <summary>A <c>trigger:</c> tag from the tag registry, e.g. <c>trigger:on-hit</c>.</summary>
    public required string On { get; init; }
    public EffectConditionDef? If { get; init; }
    public required VerbCallDef[] Do { get; init; }
    /// <summary>After it fires, the effect can't fire again for this owner for this many frames (Myo 3: 90). 0 = none.</summary>
    public int CooldownFrames { get; init; }
    /// <summary>The cooldown runs per source weapon instead of per owner (Cryo-Lattice).</summary>
    public bool CooldownPerWeapon { get; init; }
}

/// <summary>Conditions. More (targetHas, source filters) arrive with the content that needs them.</summary>
public sealed record EffectConditionDef
{
    /// <summary>0–1. For <c>trigger:on-hit</c> it is multiplied by the hit's proc coefficient.</summary>
    public float Chance { get; init; } = 1f;
    /// <summary>
    /// true = only for hits from a hand-aimed shot (aiming, grace or focus); false = only for fallback and auto shots.
    /// Unique aimed effects (mark, charge) use <c>"aimed": true</c>, so they don't trigger on the −55% fallback.
    /// </summary>
    public bool? Aimed { get; init; }
    /// <summary>Only for events whose source weapon's tags match (e.g. projectile weapons for Ricochet Rounds).</summary>
    public TagFilterDef? Source { get; init; }
    /// <summary>true = only when the hit crit (Cryo-Lattice).</summary>
    public bool? Crit { get; init; }
    /// <summary><c>frozen</c> = only when the target was frozen or Frosted (Shard Spine: when the killing damage resolved).</summary>
    public string? TargetState { get; init; }
    /// <summary>true = only while the player is moving (false = only while they stand still).</summary>
    public bool? Moving { get; init; }
    /// <summary>Only when the target has this status now (Q-220): on a kill, what it still had when it died.</summary>
    public string? TargetStatus { get; init; }
    /// <summary>true = once per enemy, wave and player (Plague Eye: your first hit on it).</summary>
    public bool OncePerTarget { get; init; }
    /// <summary>Only every Nth time everything else fits (Hatchery Grips: every 12th hit). 0 = every time.</summary>
    public int EveryNth { get; init; }
    /// <summary>Only while the owner is up with this share of their HP or less (Cardio 3).</summary>
    public float? HpAtOrBelow { get; init; }
    /// <summary>Only when the owner has lost no HP to a hit for this long (Second Heart).</summary>
    public float UnhurtSeconds { get; init; }
}

/// <summary>
/// A verb call: <c>{ "verb": "verb/apply-status", "status": "status/burn", "stacks": 1 }</c>. Every field other than
/// <c>verb</c> is a parameter; the verb's own parameter type checks them (unknown parameters are still errors).
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record VerbCallDef
{
    public required string Verb { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Params { get; set; } = new();

    private (bool Read, TagFilterDef? Filter) _buffFilter;

    /// <summary>Which weapons a <c>verb/buff</c> helps (its <c>filter</c>), so the shop and the build screen know who it fits; null = all, or another verb.</summary>
    [JsonIgnore]
    public TagFilterDef? BuffFilter
    {
        get
        {
            if (_buffFilter.Read) return _buffFilter.Filter;
            TagFilterDef? f = Verb == "verb/buff" && Params.TryGetValue("filter", out JsonElement e) ? e.Deserialize<TagFilterDef>(ContentLoader.Json) : null;
            _buffFilter = (true, f);
            return f;
        }
    }
}

/// <summary><c>registries/statuses.json</c>.</summary>
public sealed record StatusRegistryDef
{
    public required StatusDef[] Statuses { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// A timed condition on an enemy (interactions.md §4.1): one slot per status per enemy; reapplying refreshes the duration
/// and adds stacks up to <see cref="MaxStacks"/>; each stack keeps its applier and a damage snapshot.
/// </summary>
public sealed record StatusDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>The <c>element:</c> tag this status belongs to, if any.</summary>
    public string? Element { get; init; }
    public int MaxStacks { get; init; } = 1;
    public required float DurationSeconds { get; init; }
    /// <summary>Damage ticks per second (1–60; 60 must divide evenly). 0 = no damage ticks.</summary>
    public int TicksPerSecond { get; init; }
    /// <summary>Damage per second of one stack before the applier's damage scaling (steps 3–4) and the target's armor.</summary>
    public float DamagePerSecond { get; init; }
    /// <summary>Stacks a qualifying elemental hit adds when the weapon doesn't say (interactions.md §4.3).</summary>
    public int StacksPerHit { get; init; } = 1;
    /// <summary>Move-speed reduction per stack (chill), 0–1.</summary>
    public float SlowPerStack { get; init; }
    /// <summary>Most slow this status can cause, by enemy tag (enemies.md: a boss caps at −30%). Others: up to 95%.</summary>
    public Dictionary<string, float> SlowCaps { get; init; } = new();
    /// <summary>Extra damage taken while it lasts (mark); all vulnerability sums in one pool per enemy, capped (§5.5).</summary>
    public float Vulnerability { get; init; }
    /// <summary>
    /// Extra damage taken per held stack (corrode's Weaken, interactions.md §16.5): stacks × this joins the same pool and cap
    /// as <see cref="Vulnerability"/>; the slot's <see cref="MaxStacks"/> caps it across every player. Full on elites and bosses.
    /// </summary>
    public float VulnerabilityPerStack { get; init; }
    /// <summary>Armor removed per stack (corrode); all shred sums in one pool per enemy, armor floored at 0.</summary>
    public float ArmorShredPerStack { get; init; }
    /// <summary>Optional status-logic plug-in (freeze, chain).</summary>
    public StatusLogicDef? Logic { get; init; }
    /// <summary>While the enemy is frozen or Frosted the status stays at full duration; the duration is the tail after (Brittle).</summary>
    public bool HoldWhileFrozen { get; init; }
    /// <summary>
    /// DoT snapshot (interactions.md §4.6): per-stack DPS = this × the applying hit's damage after step 4. When the
    /// application has no hit (debug, items), <see cref="DamagePerSecond"/> is used instead.
    /// </summary>
    public float DotFraction { get; init; }
}

/// <summary><c>{ "use": "behaviour/lunge", "params": { ... } }</c> (ADR-0003 enemy example).</summary>
public sealed record EnemyBehaviourDef
{
    public required string Use { get; init; }
    public JsonElement Params { get; init; }
    /// <summary>A telegraphed attack built around a punish window (G17). Lint: its recovery is at least <c>heavyRecoveryMinFrames</c>.</summary>
    public bool Heavy { get; init; }
    /// <summary>
    /// At most this many enemies of this type may wind up or run this attack on the same player at once (G23 attack tokens).
    /// Without a free token the enemy keeps moving and retries; it never attacks early. Null = no limit.
    /// </summary>
    public int? TokensPerTarget { get; init; }
    /// <summary>Behaviours with the same group share their attack tokens across enemy types (Burrower, Slammer, Snare Vine: <c>pin</c>).</summary>
    public string? TokenGroup { get; init; }
}

/// <summary><c>{ "use": "status-logic/freeze", "threshold": 5, ... }</c>: every field besides <c>use</c> is a parameter.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record StatusLogicDef
{
    public required string Use { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Params { get; set; } = new();
}

/// <summary><c>registries/reactions.json</c> (interactions.md §4.2, §4.8–4.9).</summary>
public sealed record ReactionRegistryDef
{
    public required ReactionDef[] Reactions { get; init; }
    /// <summary>
    /// interactions.md §16.5: a root-triggered reaction's base is max(the triggering hit after step 4, this × the
    /// triggering weapon's tier factor). 0 = no floor. A later pack that sets it replaces the value.
    /// </summary>
    public float? ReactionBaseFloor { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// A reaction between two elements, built from generic parts (all optional except the pair): damage to the target or
/// an area, a status spread, an armor break, a stun, a shield strip, status jumps to neighbours, a friendly patch.
/// A new reaction is a new row; a new kind of part is a plug-in later.
/// </summary>
public sealed record ReactionDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>The two <c>element:</c> tags.</summary>
    public required string[] Elements { get; init; }
    /// <summary>Lower fires first when one application could trigger several (§4.8).</summary>
    public int Priority { get; init; } = 10;
    /// <summary>Per target, per reaction type, shared across players.</summary>
    public float CooldownSeconds { get; init; } = 0.5f;
    /// <summary>Needs the target frozen (Shatter); a boss with this element's status at its cap counts (Frosted).</summary>
    public bool RequiresFrozen { get; init; }
    /// <summary>Damage = this × the triggering hit after step 4; then armor and shield. No crit.</summary>
    public float DamageFraction { get; init; }
    /// <summary>The UI pictogram in the reaction's hex (art style guide §5 "UI build icons", ui-ux §21.2). Unknown or missing = a spark.</summary>
    public string? Glyph { get; init; }
    /// <summary>0 = the target only; otherwise every enemy within this radius (target included).</summary>
    public float Radius { get; init; }
    public string? SpreadStatus { get; init; }
    public int SpreadStacks { get; init; } = 1;
    /// <summary>Flat armor removed from the target (strongest only, floor 0) for <see cref="ArmorBreakSeconds"/>.</summary>
    public float ArmorBreak { get; init; }
    public float ArmorBreakSeconds { get; init; } = 4f;
    public float StunSeconds { get; init; }
    /// <summary>Stun duration multipliers by enemy tag (elite ×0.5, boss 0).</summary>
    public Dictionary<string, float> StunResist { get; init; } = new();
    public bool StripShields { get; init; }
    /// <summary>Status jumps: up to <see cref="Jumps"/> enemies within <see cref="JumpRadius"/>, ones holding <see cref="JumpPreferStatus"/> first.</summary>
    public int Jumps { get; init; }
    public float JumpRadius { get; init; } = 3f;
    public string? JumpStatus { get; init; }
    public int JumpStacks { get; init; } = 1;
    public string? JumpPreferStatus { get; init; }
    /// <summary>A friendly patch at the target (Frostbite).</summary>
    public ReactionPatchDef? Patch { get; init; }
    /// <summary>Enemies with this tag take <see cref="BossDamageScale"/> and use <see cref="BossCooldownSeconds"/>.</summary>
    public string? BossTag { get; init; }
    public float BossDamageScale { get; init; } = 1f;
    public float BossCooldownSeconds { get; init; }
}

public sealed record ReactionPatchDef
{
    public required float Radius { get; init; }
    public required float Seconds { get; init; }
    /// <summary>Move-speed reduction for enemies inside (into the speed pool).</summary>
    public float Slow { get; init; }
    public string? Status { get; init; }
    /// <summary>Patches one player can have at once (the oldest ends).</summary>
    public int MaxPerPlayer { get; init; } = 2;
}

/// <summary><c>registries/elements.json</c>.</summary>
/// <summary>A team role (characters.md "Team roles"; C3 2026-11-13: "Balanced", not "Any"). <c>registries/roles.json</c>.</summary>
public sealed record RoleDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public string Blurb { get; init; } = "";
    /// <summary>The select screen's accent for this role (hex).</summary>
    public string Accent { get; init; } = "#9aa6b2";
    /// <summary>Select's drawn stand-in body width (design px at 120 px tall) until the character's model renders.</summary>
    public float StandInWidth { get; init; } = 38f;
}

/// <summary>
/// What a biome slot is for (N1 Issue 10): <c>registries/roles.json</c> <c>slotRoles</c>; a biome slot names one by ID
/// (<c>slot-role/boss</c>). The HUD, break and results show <see cref="Display"/>; the flags drive the rules.
/// </summary>
public sealed record SlotRoleDef
{
    public required string Id { get; init; }
    /// <summary>The slot's label ("Mini-boss"): upper case on the HUD and break, lower case in "lose the … reward".</summary>
    public required string Display { get; init; }
    /// <summary>A boss fight: clearing the slot counts as a boss kill (profile run history, research).</summary>
    public bool Boss { get; init; }

    /// <summary>
    /// The rows a pack set gets when no pack registers slot roles: the bare <c>boss</c> / <c>mini-boss</c> strings that
    /// biome slots used before the registry (contentFormat 1 packs such as the frozen fixture <c>game/fixtures/m6</c>).
    /// </summary>
    public static IReadOnlyList<SlotRoleDef> Legacy { get; } =
    [
        new() { Id = "boss", Display = "Boss", Boss = true },
        new() { Id = "mini-boss", Display = "Mini-boss", Boss = true },
    ];
}

public sealed record RoleRegistryDef
{
    public RoleDef[] Roles { get; init; } = [];
    public SlotRoleDef[] SlotRoles { get; init; } = [];
    public string? Notes { get; init; }
}

/// <summary>
/// Default and bench content IDs (N1 Issue 10): <c>presentation/defaults.json</c>. What joined play, the demo, playtest
/// scenarios, the bot and economy runners, the crowd and bench scenes and the review sheets use when nothing names an ID,
/// so renaming a base weapon, character, run or arena is a data edit. Later packs replace top-level fields. The loader
/// checks every ID exists as its kind. A pack set with no <c>defaults.json</c> gets <see cref="Legacy"/>.
/// </summary>
public sealed record DefaultsDef
{
    public string? Notes { get; init; }
    /// <summary>Each player's starting weapon when nobody picked a character (demo, joined play without picks).</summary>
    public string Weapon { get; init; } = "";
    /// <summary>Joined play's run, and a playtest scenario's when it names no run or wave.</summary>
    public string Run { get; init; } = "";
    /// <summary>The single wave when only an arena is named (<c>--arena</c>, joined play); the bot runner's wave.</summary>
    public string Wave { get; init; } = "";
    /// <summary>A single wave's arena when none is named (<c>--wave</c>, playtest scenarios).</summary>
    public string Arena { get; init; } = "";
    /// <summary>The demo's ring of enemies (runner smoke, client demo and self-test).</summary>
    public string DemoEnemy { get; init; } = "";
    /// <summary>The bot and economy runners' loadout when no character is named.</summary>
    public string[] BotWeapons { get; init; } = [];
    /// <summary>The economy runner's run when none is named.</summary>
    public string EconomyRun { get; init; } = "";
    public CrowdDefaultsDef Crowd { get; init; } = new();
    public AimSheetDefaultsDef AimSheet { get; init; } = new();
    public LineupDefaultsDef Lineup { get; init; } = new();
    public BenchDefaultsDef Bench { get; init; } = new();

    /// <summary>Today's IDs before the file existed, for pack sets without one (the frozen fixture <c>game/fixtures/m6</c>).</summary>
    public static DefaultsDef Legacy { get; } = new()
    {
        Weapon = "weapon/security-smg",
        Run = "run/biome-1",
        Wave = "wave/cellblock-survive",
        Arena = "arena/cellblock-a",
        DemoEnemy = "enemy/crawler",
        BotWeapons = ["weapon/flare-pistol", "weapon/security-smg"],
        EconomyRun = "run/test-3",
        Crowd = new()
        {
            Weapons = ["weapon/flare-pistol", "weapon/security-smg", "weapon/flare-pistol", "weapon/security-smg"],
            Enemy = "enemy/crawler", ArtCharacter = "character/bulwark", ArtEnemy = "enemy/brute",
        },
    };
}

/// <summary>The crowd stress scene (<c>--crowd</c>, bench): projectile weapons by owner, the crowd, and the art variant's character and model enemy.</summary>
public sealed record CrowdDefaultsDef
{
    public string[] Weapons { get; init; } = [];
    public string Enemy { get; init; } = "";
    public string ArtCharacter { get; init; } = "";
    public string ArtEnemy { get; init; } = "";
}

/// <summary>The aim contact sheet (<c>--aim-sheet</c>): weapon A and B, the target ring and the arena.</summary>
public sealed record AimSheetDefaultsDef
{
    public string[] Weapons { get; init; } = [];
    public string Enemy { get; init; } = "";
    public string Arena { get; init; } = "";
}

/// <summary>The VFX lineup pages: the enemy shown per status look, and the staged (damage-state) prop.</summary>
public sealed record LineupDefaultsDef
{
    public string StatusEnemy { get; init; } = "";
    public string StagedEnemy { get; init; } = "";
}

/// <summary>The bench (<c>--bench</c>, <c>--bench-run</c>): its run, the 4 players' characters and late-game builds, and the boss VFX case.</summary>
public sealed record BenchDefaultsDef
{
    public string Run { get; init; } = "";
    public string[] Characters { get; init; } = [];
    /// <summary>Weapons per player (P1..P4). The VFX bench uses builds 1 and 2 alternately.</summary>
    public string[][] Builds { get; init; } = [];
    /// <summary>Implant mutations per player (P1..P4).</summary>
    public string[][] Implants { get; init; } = [];
    /// <summary>Serum mutations every player gets.</summary>
    public string[] Serums { get; init; } = [];
    public string[] Items { get; init; } = [];
    /// <summary>The enemy the <c>--bench-vfx boss</c> case spawns.</summary>
    public string Boss { get; init; } = "";
}

/// <summary>
/// A sim cue (ADR-0004 §1, N1 Issue 5): a named moment the sim announces as a <c>Cue</c> event (a boss phase starting,
/// cover breaking, an add-on's custom beat). <c>registries/cues.json</c> is a closed vocabulary: <c>verb/play-cue</c>
/// with an unknown ID fails validation. Presentation and audio subscribe by ID (<c>presentation/feedback.json</c>).
/// </summary>
public sealed record SimCueDef
{
    /// <summary><c>cue/&lt;name&gt;</c>.</summary>
    public required string Id { get; init; }
    /// <summary>What the event carries: who the subject is and what the amount means.</summary>
    public string Description { get; init; } = "";
}

public sealed record CueRegistryDef
{
    public required SimCueDef[] Cues { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// A base difficulty (difficulty.md "Base modes", M4 Issue 4). <c>registries/difficulties.json</c>; later packs replace a row
/// by ID. Every knob is optional and neutral when absent (multipliers 1, bonuses 0), so an add-on lists only what it changes.
/// The sim reads it through <see cref="Simulation.RunScaling"/>, never directly.
/// </summary>
public sealed record DifficultyDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>The one line the player reads in run setup (≤ 70 characters).</summary>
    public string Description { get; init; } = "";
    /// <summary>Sort order in select (ties by ID).</summary>
    public int Order { get; init; }
    /// <summary>Exactly one loaded entry is the default (a fresh profile, old replays, the runner).</summary>
    public bool Default { get; init; }
    /// <summary>Threat budget and spawn rate ×, boss adds and escorts, Purge quota and minAlive (rounded, min 1).</summary>
    public float BudgetMultiplier { get; init; } = 1f;
    /// <summary>Normal enemies and adds (incl. elites); not bosses or objective targets.</summary>
    public float EnemyHpMultiplier { get; init; } = 1f;
    /// <summary>Every enemy- and boss-sourced hit, bullet, contact and boss hazard; not gas or arena hazards.</summary>
    public float EnemyDamageMultiplier { get; init; } = 1f;
    /// <summary>The wave's elite chance ×; the result never exceeds 0.25 (or the unscaled chance, if that is higher).</summary>
    public float EliteChanceMultiplier { get; init; } = 1f;
    /// <summary>Elite walking speed ×, clamped at <c>combat.enemySpeedCap</c>; not dashes or bullets.</summary>
    public float EliteSpeedMultiplier { get; init; } = 1f;
    /// <summary>Every telegraph × (rounded up), floored at the telegraph floor (24 f; objective warnings 60 f).</summary>
    public float TelegraphMultiplier { get; init; } = 1f;
    /// <summary>Added to <c>combat.reviveCharges[n]</c>.</summary>
    public int ReviveChargesBonus { get; init; }
    /// <summary>Heal pickup chance (before the max-chance clamp) and max per wave (rounded up) ×.</summary>
    public float HealDropMultiplier { get; init; } = 1f;
    /// <summary>Boss and mini-boss HP × (on top of <c>hpByPlayers</c>); not their adds.</summary>
    public float BossHpMultiplier { get; init; } = 1f;
    /// <summary>Vent and Hunt target HP totals ×; not terminals.</summary>
    public float ObjectiveHpMultiplier { get; init; } = 1f;
    /// <summary>XP per kill × (Q-113 (a): 1 / budget, so XP per wave holds).</summary>
    public float XpPerKillMultiplier { get; init; } = 1f;
    /// <summary>Currency per kill × (Q-113 (a): 1 / budget); fixed rewards unchanged.</summary>
    public float CurrencyPerKillMultiplier { get; init; } = 1f;
    /// <summary>Research data × (meta spec, M4 Issue 5). May be 0 (a practice mode).</summary>
    public float ResearchMultiplier { get; init; } = 1f;
    /// <summary>Traits on each elite: 1, or 2 (a pair).</summary>
    public int EliteTraits { get; init; } = 1;
    /// <summary>The run this step of the ladder plays (Q-230); null = whatever the client or runner picks.</summary>
    public string? Run { get; init; }
    /// <summary>Systems that don't exist on this step (<c>registries/tools.json</c> IDs; Q-230). They are left out of the run's
    /// snapshot (<see cref="Profile.UnlockRules"/>), so the sim itself never asks for the step.</summary>
    public string[] ClosedTools { get; init; } = [];
    /// <summary>What beating the step before brings, for the unlock line ("Serums", "The Overgrown Labs").</summary>
    public string NewHere { get; init; } = "";
    /// <summary>What is new on this step, in the player's words: the window that says it is unlocked shows it. Two to four.</summary>
    public StepNoteDef[] Brings { get; init; } = [];
    /// <summary>The budget again × by locked player count 1-4: levels team sizes on this step. Rewards per kill divide by it.</summary>
    public float[] BudgetByPlayers { get; init; } = [1f, 1f, 1f, 1f];

    /// <summary>Times <see cref="EnemyDamageMultiplier"/> by team size: alone, every attack is meant for you and nobody can revive you.</summary>
    public float[] EnemyDamageByPlayers { get; init; } = [1f, 1f, 1f, 1f];
    /// <summary>The budget again × by biome ID (missing = 1): how much the step climbs. Rewards per kill divide by it.</summary>
    public Dictionary<string, float> BudgetByBiome { get; init; } = new(System.StringComparer.Ordinal);
    /// <summary>Tooling: the runner's default bot profile for a sweep of this difficulty (checked by the runner).</summary>
    public string? AnchorBotProfile { get; init; }
    public string? Notes { get; init; }
}

/// <summary>One thing a step of the ladder brings: a few words, and one sentence that says what it means for the player.</summary>
public sealed record StepNoteDef
{
    /// <summary>Short enough to read at a glance: a title on one line, a sentence on two at the most.</summary>
    public const int MaxTitle = 24, MaxText = 80;
    public required string Title { get; init; }
    public required string Text { get; init; }
}

public sealed record DifficultyRegistryDef
{
    public required DifficultyDef[] Difficulties { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// A row of <c>registries/tools.json</c> (Q-230): a system of the game a ladder step can close, and the content that belongs
/// to it. Closing it leaves that content out of the run's snapshot. A new system is a new row.
/// </summary>
public sealed record ToolDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>Mutations of this kind belong to it.</summary>
    public MutationKind? MutationKind { get; init; }
    /// <summary>Evolved weapons (the results of recipes) belong to it: without them no recipe exists.</summary>
    public bool Evolved { get; init; }
    public string? Notes { get; init; }
}

public sealed record ToolRegistryDef
{
    public required ToolDef[] Tools { get; init; }
    public string? Notes { get; init; }
}

// ---------------------------------------------------------------- unlocks and challenges (M4 Issue 6)

/// <summary>
/// An <c>unlock</c> block on a character, base weapon, mutation or item (meta-unlocks.md §2): how a profile gets it.
/// <see cref="Type"/> names a row of <c>registries/unlock-types.json</c>; the row says which other field it needs.
/// </summary>
public sealed record UnlockDef
{
    public required string Type { get; init; }
    /// <summary>Research data it costs (types that need <c>cost</c>).</summary>
    public int? Cost { get; init; }
    /// <summary>The challenge that grants it (<c>challenge/…</c>; types that need <c>challenge</c>).</summary>
    public string? Challenge { get; init; }
}

/// <summary>A row of <c>registries/unlock-types.json</c>; later packs replace a row by ID.</summary>
public sealed record UnlockTypeDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>Content with this type is available on a fresh profile (<c>start</c>).</summary>
    public bool StartsUnlocked { get; init; }
    /// <summary>Which <see cref="UnlockDef"/> fields the type needs: <c>cost</c>, <c>challenge</c> (others are refused).</summary>
    public string[] Requires { get; init; } = [];
    public string? Notes { get; init; }
}

public sealed record UnlockTypeRegistryDef
{
    public required UnlockTypeDef[] UnlockTypes { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// <c>challenges/&lt;name&gt;.json</c> (meta-unlocks.md §3): a goal that unlocks the content whose <c>unlock.challenge</c>
/// names it. Its logic is a plug-in (<see cref="Use"/>, with <see cref="Params"/>), evaluated at run end (M4 Issue 8).
/// </summary>
public sealed record ChallengeDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>The condition as the player reads it.</summary>
    public string Description { get; init; } = "";
    /// <summary>The challenge plug-in (<c>challenge/…</c>, M4 Issue 8). An unknown one is a warning: the challenge is kept
    /// but never evaluated (a profile's progress stays as it is, meta-unlocks.md §4 Q-102).</summary>
    public string? Use { get; init; }
    public System.Text.Json.JsonElement Params { get; init; }
    /// <summary>Registry order (results lines, several completions in one run: G21); ties by ID.</summary>
    public int Order { get; init; }
    /// <summary>The progress text, with <c>{current}</c> and <c>{target}</c> from the plug-in's <c>Progress</c> ("Best: Cryo {current}/{target}").</summary>
    public string ProgressText { get; init; } = "{current}/{target}";
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// <c>registries/meta.json</c> (meta-unlocks.md §1, M4 Issue 5): the research formula and the run-history cap. Later
/// packs replace it. With no file loaded, runs earn no research.
/// </summary>
public sealed record MetaRulesDef
{
    public ResearchRulesDef Research { get; init; } = new();
    /// <summary>How many run summaries the profile keeps (oldest dropped first).</summary>
    public int RunHistoryMax { get; init; } = Profile.ProfileRules.DefaultHistoryMax;
    public string? Notes { get; init; }
}

/// <summary>
/// The research formula (meta-unlocks.md §1): <c>base + perSlotCleared × cleared + perSlotFailed × failed + perBossKill ×
/// bosses + outcomeBonus[outcome]</c>, × the difficulty's <c>researchMultiplier</c> (half up, once), then the flat lost-run
/// floor. Integers everywhere.
/// </summary>
public sealed record ResearchRulesDef
{
    public int Base { get; init; }
    public int PerSlotCleared { get; init; }
    public int PerSlotFailed { get; init; }
    public int PerBossKill { get; init; }
    /// <summary>By run outcome: <c>cleared</c>, <c>survived</c>, <c>lost</c> (missing = 0). Abandoned runs get none.</summary>
    public Dictionary<string, int> OutcomeBonus { get; init; } = new();
    /// <summary>A lost run that ended at least <see cref="FloorMinSlotsEnded"/> slots earns at least this (not multiplied).</summary>
    public int LostFloor { get; init; }
    public int FloorMinSlotsEnded { get; init; } = 1;
    /// <summary>
    /// Results breakdown labels by term (<c>base</c>, <c>slotsCleared</c>, <c>slotsFailed</c>, <c>bossKills</c>,
    /// <c>outcome.cleared|survived|lost</c>, <c>multiplier</c>, <c>floor</c>, <c>none.scenario</c>, <c>none.tainted</c>).
    /// Placeholders: <c>{n}</c> the count, <c>{difficulty}</c> and <c>{multiplier}</c>. A missing label shows the term key.
    /// </summary>
    public Dictionary<string, string> Labels { get; init; } = new();
}

public sealed record ElementRegistryDef
{
    public required ElementDef[] Elements { get; init; }
    public string? Notes { get; init; }
}

public sealed record ElementDef
{
    /// <summary><c>element/&lt;name&gt;</c>.</summary>
    public required string Id { get; init; }
    /// <summary>The matching <c>element:</c> tag.</summary>
    public required string Tag { get; init; }
    public required string Display { get; init; }
    /// <summary>The status this element applies (null until it has one).</summary>
    public string? Status { get; init; }
    /// <summary>Greybox core color, <c>#RRGGBB</c> (style guide §5). Presentation data may replace it later.</summary>
    public required string Color { get; init; }
    /// <summary>The UI pictogram (ui-ux §2): flame, snowflake, bolt, bubbles. Unknown or missing = a plain dot.</summary>
    public string? Glyph { get; init; }
    /// <summary>One verb for what the element does (interactions.md §16.2 F1): cards and Help show "Thermal · Burn".</summary>
    public string? Verb { get; init; }
    /// <summary>One short player sentence for the element (Help, the first-element hint). Presentation text; the sim never reads it.</summary>
    public string? Blurb { get; init; }
}

// ---------------------------------------------------------------- waves (M0 Issue 11; biomes hold waves from M3)

/// <summary><c>registries/wave-types.json</c>: wave types and the objective plug-in each one uses.</summary>
public sealed record WaveTypeRegistryDef
{
    public required WaveTypeDef[] WaveTypes { get; init; }
    public string? Notes { get; init; }
}

public sealed record WaveTypeDef
{
    /// <summary><c>wave-type/&lt;name&gt;</c>.</summary>
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>The objective plug-in ID, e.g. <c>objective/survive</c>.</summary>
    public required string Objective { get; init; }
    /// <summary>HUD glyph (ui-ux §11.2), one of glyphs.json's symbols, e.g. "☠". Display only.</summary>
    public string Icon { get; init; } = "•";
    /// <summary>One short goal line for the wave intro and vote cards ("Kill the marked targets").</summary>
    public string? HudGoal { get; init; }
    /// <summary>One how-to line shown the first time a type appears ("Shoot vents until they shut").</summary>
    public string? HowTo { get; init; }
    /// <summary>The fail chip's words before the countdown ("FAILS IN", Escape "PAD SEALS IN").</summary>
    public string HudFailText { get; init; } = "FAILS IN";
    /// <summary>Extra words on the "WAVE FAILED" banner (Hunt: "target escaped"), or null.</summary>
    public string? HudFailBanner { get; init; }
    /// <summary>Whether the HUD shows the LIMIT track (false for Survive: its timer is the goal, ui-ux §11.3).</summary>
    public bool LimitTrack { get; init; } = true;
    /// <summary>Boss fights: a fixed frame that fits the whole arena, so every telegraph is on screen (levels-and-bosses.md).</summary>
    public bool CameraArenaFit { get; init; }
    /// <summary>The camera also frames this type's objectives when it can (Hunt targets, the open Escape pad; Q-100 UQ-3).</summary>
    public bool CameraFramesObjectives { get; init; }
}

/// <summary>
/// <c>waves/&lt;name&gt;.json</c>: one wave (placeholder kind until biomes, M3). Its <see cref="Params"/> are the wave
/// type's objective parameters, checked by that objective plug-in.
/// </summary>
public sealed record WaveDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>A <c>wave-type/…</c> ID from the registry.</summary>
    public required string Type { get; init; }
    public JsonElement Params { get; init; }
    public required WaveSpawnsDef Spawns { get; init; }
    /// <summary>What to do, when the wave type's own line doesn't fit ("Break every clamp" instead of "Shut every vent"). Null = the type's.</summary>
    public string? HudGoal { get; init; }
    /// <summary>The wave fails (the run goes on) if it is still running after this long.</summary>
    public float HardLimitSeconds { get; init; } = 180f;
    /// <summary>Untimed waves (M3 Issue 4): past this, spawns ramp (progression.json <c>softLimit</c>). Null = none.</summary>
    public float? SoftLimitSeconds { get; init; }
    /// <summary>The fast-clear time bonus (Q-099): full if the wave is cleared by this time, fading to 0 at the soft limit. Null = none.</summary>
    public float? TargetSeconds { get; init; }
    /// <summary>The arena this wave plays in (M3 Issue 17: one per wave type, containment.md). Null = the run's (biome's) arena.</summary>
    public string? Arena { get; init; }
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

public sealed record WaveSpawnsDef
{
    /// <summary>Enemy IDs, picked from at random (Spawns stream).</summary>
    public required string[] Pool { get; init; }
    public float PerSecond { get; init; } = 1f;
    public int MaxAlive { get; init; } = 40;
    public float StartDelaySeconds { get; init; } = 1f;
    /// <summary>New enemies spawn at least this far from every player.</summary>
    public float MinPlayerDistance { get; init; } = 6f;
    /// <summary>Pick weights, one per pool entry (default: equal).</summary>
    public float[] PoolWeights { get; init; } = [];
    /// <summary>Pool enemies that only come from this difficulty up (enemy → difficulty id), so easier runs meet fewer types at once.</summary>
    public Dictionary<string, string> FromDifficulty { get; init; } = [];
    /// <summary>Threat-budget spawning (difficulty.md "Spawn budget"); when set it replaces <see cref="PerSecond"/> and <see cref="MaxAlive"/>.</summary>
    public WaveBudgetDef? Budget { get; init; }
    /// <summary>Spawns show a floor marker this long first, so nothing pops in next to you (G23).</summary>
    public int SpawnMarkerTicks { get; init; }
    /// <summary>Lower per-type caps for this wave, by enemy ID, by player count 1–4. Never above the enemy's own <c>maxAlive</c>.</summary>
    public Dictionary<string, int[]> MaxAliveByType { get; init; } = [];
    /// <summary>Spawn vents or gates [x, y] (containment.md "spawns only through vents"), inline or <c>{ "layout": name }</c>
    /// (the wave's arena's points, N1 Issue 6); empty = the arena edge.</summary>
    public PointsRef Points { get; init; } = PointsRef.Empty;
    /// <summary>A point with a player this close passes its spawns to the others (the 4 u vent rule, digest C9).</summary>
    public float PointMinPlayerDistance { get; init; } = 4f;
}

/// <summary>
/// A wave's threat budget (difficulty.md): total threat for 1 player, spent on the pool by <c>threatCost</c> along a
/// cumulative intensity curve; × the run's player multiplier. At the alive cap spending pauses: one purchase is held,
/// the rest that comes due is dropped (no catch-up burst).
/// </summary>
public sealed record WaveBudgetDef
{
    public float Threat { get; init; }
    /// <summary>Spending window in seconds from the start delay.</summary>
    public float Seconds { get; init; }
    /// <summary>Cumulative share spent at evenly spaced points of the window, from 0 to 1 (slow start, peak at 70–85%).</summary>
    public float[] Curve { get; init; } = [];
    /// <summary>
    /// Untimed waves (m3-wave-types.md §1): spend at a rate instead of a total. The plateau in threat/s at 1P
    /// (<c>typeMult × r(slot)</c>), reached from <see cref="RampFrom"/> of it over <see cref="RampSeconds"/>, then held;
    /// × the player multiplier and past the soft limit × the spawn ramp. When set, threat, seconds and curve are unused.
    /// </summary>
    public float? Rate { get; init; }
    public float RampSeconds { get; init; } = 15f;
    public float RampFrom { get; init; } = 0.3f;
    /// <summary>Starvation guard by player count (Purge): below this many alive, the next purchase is due now (at most 10/s). Empty = none.</summary>
    public int[] MinAlive { get; init; } = [];
    /// <summary>By player count 1–4.</summary>
    public float[] PlayerMultiplier { get; init; } = [1f, 1.4f, 1.75f, 2.1f];
    public int[] MaxAlive { get; init; } = [120, 160, 200, 240];
    public float[] EnemyHpMultiplier { get; init; } = [1f, 1.1f, 1.2f, 1.3f];
    public float EliteChance { get; init; } = 0.04f;
    public float[] EliteChanceMultiplier { get; init; } = [1f, 1.15f, 1.3f, 1.45f];
    public float EliteThreatMultiplier { get; init; } = 3f;
    /// <summary>Past <see cref="Seconds"/> the budget keeps growing at its average rate (untimed waves like Purge, which must
    /// never run out of enemies before the goal). False = it stops at the total.</summary>
    public bool Sustain { get; init; }
}

// ---------------------------------------------------------------- progression (M2 Issue 3)

/// <summary>
/// <c>registries/progression.json</c>: XP, levels and currency (core-loop.md, coop.md, Q-052). All proposals until the
/// balance pass; later packs replace it.
/// </summary>
/// <summary>Past a wave's soft limit (core-loop.md, m3-wave-types.md): every <see cref="StepSeconds"/>, currency per kill
/// drops by <see cref="CurrencyStep"/> (floor <see cref="CurrencyFloor"/>) and spawns rise by <see cref="SpawnStep"/> (cap
/// <see cref="SpawnCap"/>).</summary>
public sealed record SoftLimitRulesDef
{
    public float StepSeconds { get; init; } = 10f;
    /// <summary>Q-091 (user): rewards never shrink, so the base data sets 0; the knob stays for modes that want it.</summary>
    public float CurrencyStep { get; init; } = 0f;
    public float CurrencyFloor { get; init; } = 1f;
    public float SpawnStep { get; init; } = 0.1f;
    public float SpawnCap { get; init; } = 0.3f;
    /// <summary>Shrink XP per kill the same way (TBD in the M3 review: wave-types recommends no).</summary>
    public bool ShrinkXp { get; init; }
}

/// <summary>The fast-clear time bonus (m3-wave-types.md §3.1, Q-099): flat currency per player, not player-scaled.</summary>
public sealed record TimeBonusRulesDef
{
    /// <summary>[wave, amount] points, linear in between.</summary>
    public float[][] AmountByWave { get; init; } = [[2f, 5f], [3f, 6f], [6f, 8f], [9f, 11f], [12f, 14f], [15f, 20f], [18f, 25f]];
    public float FadeStepSeconds { get; init; } = 5f;
    public float FadeStep { get; init; } = 0.25f;
}

public sealed record ProgressionRulesDef
{
    public SoftLimitRulesDef SoftLimit { get; init; } = new();
    public TimeBonusRulesDef TimeBonus { get; init; } = new();
    /// <summary>Kill XP = enemy threat cost × this (unless the enemy sets <c>xp</c>).</summary>
    public float XpPerThreat { get; init; } = 1f;
    /// <summary>Kill currency = enemy threat cost × this (unless the enemy sets <c>currency</c>).</summary>
    public float CurrencyPerThreat { get; init; } = 1f;
    /// <summary>XP per kill × by run player count 1–4 (1 ÷ spawn multiplier, so ~20 levels at any count).</summary>
    public float[] XpMultiplier { get; init; } = [1f, 0.63f, 0.48f, 0.38f];
    /// <summary>Currency per kill × by run player count 1–4 (n ÷ spawn multiplier: flat per-player income).</summary>
    public float[] CurrencyMultiplier { get; init; } = [1f, 1.25f, 1.43f, 1.54f];
    /// <summary>Elites give this many times the XP and currency (they cost ×3 threat).</summary>
    public float EliteRewardMultiplier { get; init; } = 3f;
    /// <summary>XP from level L to L+1 = base + step × L.</summary>
    public float LevelXpBase { get; init; } = 60f;
    public float LevelXpStep { get; init; } = 22f;
    /// <summary>A player this close (× (1 + pickup range)) collects a drop.</summary>
    public float CollectRadius { get; init; } = 0.9f;
    /// <summary>Inside this (× (1 + pickup range)) a drop drifts toward the nearest player.</summary>
    public float MagnetRadius { get; init; } = 3f;
    public float MagnetSpeed { get; init; } = 9f;
    /// <summary>Past this many drops on the floor, new currency goes into the oldest drop.</summary>
    public int MaxFloorPickups { get; init; } = 150;
    /// <summary>Reroll costs for picks and the shop (economy-m2.md §5).</summary>
    public RerollRulesDef Rerolls { get; init; } = new();
    /// <summary>How mutation offers are built (economy-m2.md §6).</summary>
    public MutationOfferRulesDef MutationOffers { get; init; } = new();
    /// <summary>The free item pick that stands in for a mutation pick when the run has no mutations (Q-231).</summary>
    public FreeItemRulesDef FreeItems { get; init; } = new();
    /// <summary>Heal pickups (Q-108); null = no heal drops.</summary>
    public HealPickupRulesDef? HealPickups { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Q-231: on steps without serums and implants, even levels and the pick before wave 1 give one of <see cref="Cards"/> items.</summary>
public sealed record FreeItemRulesDef
{
    public int Cards { get; init; } = 3;
    /// <summary>Draw weights for rarity 1, 2 and 3.</summary>
    public int[] RarityWeights { get; init; } = [40, 45, 15];
    /// <summary>At least one card is this rare, by biome of the run (first, second, ...; the last entry repeats).</summary>
    public int[] MinRarityByBiome { get; init; } = [1, 2, 3];
}

/// <summary>
/// Heal pickups (Q-108; coop.md "Heal pickups"): rare shared drops. Chance per kill (elites: <see cref="EliteChance"/>) ×
/// (1 + the killer's heal-drop-chance stat) × <see cref="ChanceMultiplier"/> by player count, capped at <see cref="MaxChance"/>;
/// at most <see cref="MaxPerWave"/> by player count per wave and <see cref="MaxOnFloor"/> on the floor. Touching one heals
/// every up player within <see cref="Radius"/> by <see cref="HealFraction"/> × (1 + their heal-power stat) of max HP, at most
/// <see cref="MaxHealFraction"/>; it waits on the floor while nobody near it is hurt.
/// </summary>
public sealed record HealPickupRulesDef
{
    public float Chance { get; init; } = 0.012f;
    public float EliteChance { get; init; } = 0.2f;
    public float[] ChanceMultiplier { get; init; } = [1f, 0.81f, 0.76f, 0.73f];
    public float MaxChance { get; init; } = 0.5f;
    public int[] MaxPerWave { get; init; } = [2, 3, 3, 4];
    public int MaxOnFloor { get; init; } = 3;
    public float HealFraction { get; init; } = 0.15f;
    public float MaxHealFraction { get; init; } = 0.4f;
    public float Radius { get; init; } = 5f;
    public float CollectRadius { get; init; } = 0.9f;
    /// <summary>Each point of the killer's Luck adds this to their heal drop chance stat (0.02 = +2%).</summary>
    public float LuckPerPoint { get; init; }
}

/// <summary>
/// Reroll cost of the k-th reroll in one break: <c>factor × (base + perWave × (w − 1)) × (1 + step × k)</c>, at least
/// <c>min</c>; the shop, stat picks and mutation picks keep separate counters that reset every break.
/// </summary>
public sealed record RerollRulesDef
{
    public float Base { get; init; } = 3f;
    public float PerWave { get; init; } = 0.5f;
    public float Step { get; init; } = 0.5f;
    public float ShopFactor { get; init; } = 1f;
    public float StatPickFactor { get; init; } = 0.5f;
    public float MutationPickFactor { get; init; } = 1.5f;
    public int Min { get; init; } = 1;
}

/// <summary><c>registries/shop.json</c> (economy-m2.md §2–3): stock, prices, inflation, sell share. Later packs replace it.</summary>
public sealed record ShopRulesDef
{
    public int OffersPerBreak { get; init; } = 4;
    /// <summary>Chance that a card is an item rather than a weapon.</summary>
    public float ItemChance { get; init; } = 0.33f;
    /// <summary>Weapon base price by tier 1–4.</summary>
    public float[] WeaponPrice { get; init; } = [20f, 44f, 90f, 185f];
    /// <summary>Price × (1 + inflation × (wave − 1)).</summary>
    public float Inflation { get; init; } = 0.07f;
    /// <summary>Selling pays this share of the weapon's current price at its tier.</summary>
    public float SellFraction { get; init; } = 0.4f;
    /// <summary>Weapon tier weights T1–T4 by wave; the last entry whose <c>fromWave</c> is reached applies.</summary>
    public ShopTierOddsDef[] TierOdds { get; init; } = [new ShopTierOddsDef { FromWave = 1, Weights = [100, 0, 0, 0] }];
    /// <summary>What a point of Luck does to a player's shop. Null = nothing.</summary>
    public ShopLuckDef? Luck { get; init; }
    /// <summary>Shops after waves up to this one always stock at least one weapon (user direction, M1 playtest C10). 0 = never.</summary>
    public int GuaranteeWeaponThroughWave { get; init; } = 2;
    /// <summary>Fusion fee before inflation (economy-m2.md §4: about one T2 weapon).</summary>
    public float FusionFee { get; init; } = 40f;
    /// <summary>Both parents must be at least this tier.</summary>
    public int FusionMinTier { get; init; } = 2;
    /// <summary>Each parent above tier 2 refunds this share of (its sell value − a tier-2 sell value).</summary>
    public float FusionRefundShare { get; init; } = 0.5f;
    /// <summary>Evolved weapons sell as this tier's price (they have no tier of their own).</summary>
    public int EvolvedSellTier { get; init; } = 3;
    /// <summary>Q-109: an Evolved weapon sells as a base weapon at (its level + this) tier, capped at T4.</summary>
    public int EvolvedSellTierOffset { get; init; } = 1;
    /// <summary>The Special shop branch reward's rules for one break (M3 Issue 10; branch-rewards.md §1.5).</summary>
    public SpecialShopDef SpecialShop { get; init; } = new();
    /// <summary>Team revive-charge purchases (M5 Issue 3, coop.md "Buying revive charges").</summary>
    public ReviveChargeShopDef ReviveCharge { get; init; } = new();
    /// <summary>Exchange trading (M5 Issues 6-7, coop.md §4).</summary>
    public ExchangeDef Exchange { get; init; } = new();
    /// <summary>Q-140 (a): weapon cards that fit what the player holds get more weight. Null = uniform draws.</summary>
    public ShopAffinityDef? Affinity { get; init; }
    /// <summary>Q-140 (a): cards per break drawn from tag values (a namespace, e.g. family) the player holds none of. Null = none.</summary>
    public ShopExploreDef? Explore { get; init; }
    /// <summary>Q-140 (a): after this many breaks with no on-build weapon card, the next break shows one. Null = no pity.</summary>
    public ShopPityDef? Pity { get; init; }
    /// <summary>Q-183: cards in some state (no room, helps nothing) get rarer or more common. Null = no steering.</summary>
    public ShopSteerDef? Steer { get; init; }
    /// <summary>Lean toward cards that combine with what the player owns (<c>registries/links.json</c>). Null = no nudge.</summary>
    public ShopNudgeDef? Nudge { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// Q-140 (a), balance 2026-11-16-shop-odds.md R5: on-build weapons (any <see cref="Match"/> plug-in says so) are weighted
/// so they make up about <see cref="TargetShare"/> of weapon draws, the weight clamped to [<see cref="MinMultiplier"/>,
/// <see cref="MaxMultiplier"/>]. A share instead of a fixed multiplier keeps the pull the same as the pool grows.
/// </summary>
/// <summary>Revive-charge price and flow (coop.md "Buying revive charges"; balance-analyst tunes in M5 Issue 9).</summary>
public sealed record ReviveChargeShopDef
{
    /// <summary>Base price = this × a T3 weapon's price this wave (1.0–2.0).</summary>
    public float T3PriceMult { get; init; } = 1.5f;
    /// <summary>By paying players (players still in), 1–4.</summary>
    public float[] TeamPriceMult { get; init; } = [1f, 1.6f, 2.1f, 2.6f];
    /// <summary>+this × base per charge already bought this run (0–0.5).</summary>
    public float RisePerBuy { get; init; } = 0.25f;
    public int MaxPerBreak { get; init; } = 1;
    public float ConfirmSeconds { get; init; } = 15f;
    public string? Notes { get; init; }
}

/// <summary>Exchange trading numbers (coop.md §4; balance-analyst tunes in M5 Issue 9).</summary>
public sealed record ExchangeDef
{
    /// <summary>Tax on gifts and pool shares: tax(x) = ceil(rate × x). Range 10–30%.</summary>
    public float TaxRate { get; init; } = 0.2f;
    /// <summary>The rate as an exact integer per-mille, so the tax is integer maths (QA G08).</summary>
    public int TaxPerMille => (int)System.MathF.Round(TaxRate * 1000f);
    public int MinAmount { get; init; } = 5;
    public float PassFeeRate { get; init; } = 0.2f;
    public float RequestSeconds { get; init; } = 15f;
    public int MaxOutgoing { get; init; } = 1;
    public int MaxIncoming { get; init; } = 3;
    public string? Notes { get; init; }
}

public sealed record ShopAffinityDef
{
    public float TargetShare { get; init; } = 0.33f;
    public float MinMultiplier { get; init; } = 1f;
    public float MaxMultiplier { get; init; } = 4f;
    /// <summary>Affinity plug-in IDs (<c>OfferAffinity.Matchers</c>): <c>affinity/held-copy</c>, <c>affinity/recipe-partner</c>.</summary>
    public string[] Match { get; init; } = ["affinity/held-copy", "affinity/recipe-partner"];
}

public sealed record ShopExploreDef
{
    /// <summary>Cards per break (0 = off). The last unlocked card that isn't on-build becomes one when none rolled.</summary>
    public int Slots { get; init; } = 1;
    /// <summary>The tag namespace that counts as "new": a weapon none of whose values in it the player holds.</summary>
    public string Namespace { get; init; } = "family";
}

/// <summary>
/// A combo theme (<c>registries/links.json</c>): items name it in their <c>links</c>; the theme names the weapons and
/// mutations that go with it. A new combo is a row here plus a word on its items.
/// </summary>
public sealed record LinkDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>Weapons with any of these tags go with it.</summary>
    public string[] WeaponTags { get; init; } = [];
    public string[] Mutations { get; init; } = [];
    /// <summary>Every implant goes with it.</summary>
    public bool Implants { get; init; }
}

public sealed record LinkRegistryDef
{
    public LinkDef[] Links { get; init; } = [];
    public string? Notes { get; init; }
}

/// <summary>
/// The combo nudge: a card that shares a theme with what the player owns is a little likelier, by the number of pieces
/// already there. Never a guarantee, and nothing gets rarer for not matching.
/// </summary>
public sealed record ShopNudgeDef
{
    /// <summary>Each piece owned adds this to an item card's weight (0.8 = one piece makes it 1.8 times as likely).</summary>
    public float PerPiece { get; init; }
    /// <summary>Pieces past this add nothing.</summary>
    public float MaxPieces { get; init; } = 3f;
    /// <summary>What one matching weapon counts as (weapons are common, so less than a piece), up to two weapons.</summary>
    public float WeaponPiece { get; init; } = 0.25f;
    /// <summary>The share of the nudge weapon cards get from matching items.</summary>
    public float WeaponCards { get; init; }
    /// <summary>The share of the nudge mutation offers get from matching items.</summary>
    public float MutationCards { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Q-183: what makes a shop card less (or more) likely for a player (<c>OfferSteer</c> plug-ins by ID).</summary>
public sealed record ShopSteerDef
{
    public ShopSteerRuleDef[] Rules { get; init; } = [];
    public string? Notes { get; init; }
}

public sealed record ShopSteerRuleDef
{
    /// <summary>The plug-in that says when it applies: <c>steer/no-room</c>, <c>steer/helps-nothing</c>, <c>steer/fuses-now</c>.</summary>
    public required string When { get; init; }
    /// <summary>The card's chance is multiplied by this: below 1 = rarer, above 1 = more common, never 0.</summary>
    public required float Weight { get; init; }
}

public sealed record ShopPityDef
{
    public int Breaks { get; init; } = 3;
    /// <summary>A Special shop (its recipe card) resets the count.</summary>
    public bool ResetOnSpecial { get; init; } = true;
}

public sealed record SpecialShopDef
{
    /// <summary>Cards on offer (4 normally).</summary>
    public int Offers { get; init; } = 5;
    /// <summary>Weapon tier odds use the row for this many waves later.</summary>
    public int TierWaveShift { get; init; } = 3;
    /// <summary>One card is a fusion partner of a weapon you hold at the fusion tier (if any can be).</summary>
    public bool RecipeCard { get; init; } = true;
    /// <summary>Added to the fusion-fee discount (0.4 = −40%); the fee still floors at 25%.</summary>
    public float FusionFeeDiscount { get; init; } = 0.4f;
    /// <summary>Rarity-3 items roll this many times as often (branch-rewards.md §1.5: ×2).</summary>
    public float ItemRarity3Mult { get; init; } = 2f;
    /// <summary>If any item card is on offer, at least one has this rarity or higher (0 = no rule).</summary>
    public int MinItemRarity { get; init; } = 2;
}

public sealed record ShopLuckDef
{
    /// <summary>Each point moves this share of all weapon cards from the lowest tier on offer to the higher ones (never to a tier the wave can't roll).</summary>
    public float TierPerPoint { get; init; }
    /// <summary>Each point adds this to an item's weight per rarity step above 1.</summary>
    public float RarityPerPoint { get; init; }
    public string? Notes { get; init; }
}

public sealed record ShopTierOddsDef
{
    public required int FromWave { get; init; }
    public required int[] Weights { get; init; }
}

/// <summary><c>recipes/&lt;name&gt;.json</c> (progression.md §4): two parent weapons fuse into an Evolved weapon.</summary>
public sealed record RecipeDef
{
    public required string Id { get; init; }
    /// <summary>The two parent weapon IDs (order doesn't matter).</summary>
    public required string[] Parents { get; init; }
    /// <summary>The Evolved weapon (a weapon tagged <c>tier:evolved</c>).</summary>
    public required string Result { get; init; }
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Mutation offers: serum and implant cards per offer, lean and exclusive weights.</summary>
public sealed record MutationOfferRulesDef
{
    public int Serums { get; init; } = 2;
    public int Implants { get; init; } = 1;
    public float LeanMultiplier { get; init; } = 2f;
    public float ExclusiveMultiplier { get; init; } = 1.5f;
    /// <summary>Q-140 (a): mutations of a strain the player holds (and hasn't completed every set of) weigh this much more. 1 = off.</summary>
    public float OwnedStrainMultiplier { get; init; } = 1f;
    /// <summary>An implant none of your weapons can use (its <c>needs</c>) weighs this much (Q-193). Starting implant cards all fit when enough do.</summary>
    public float UnfitMultiplier { get; init; } = 1f;
    /// <summary>Q-140 (a): after this many offers with no card of a held, unfinished strain, the next offer has one. 0 = off.</summary>
    public int PityOffers { get; init; }
}

/// <summary><c>registries/stat-picks.json</c>: the odd-level stat cards (economy-m2.md §8). Later packs replace it.</summary>
public sealed record StatPickPoolDef
{
    public int CardsPerOffer { get; init; } = 3;
    /// <summary>Tier I/II/III weights by the pick's level; the last entry whose <c>fromLevel</c> is reached applies.</summary>
    public TierOddsDef[] TierOdds { get; init; } = [new TierOddsDef { FromLevel = 1, Weights = [80, 20, 0] }];
    /// <summary>Each point of Luck moves this share of cards from the lowest tier on offer to the higher ones. 0 = Luck does nothing here.</summary>
    public float LuckPerPoint { get; init; }
    /// <summary>Cards that lean toward the player's character weigh this much more.</summary>
    public float LeanMultiplier { get; init; } = 2f;
    public StatPickCardDef[] Cards { get; init; } = [];
    /// <summary>Bot policy (tooling): stats bots prefer, best first; unlisted ones rank last.</summary>
    public string[] BotPreference { get; init; } = [];
    public string? Notes { get; init; }
}

public sealed record TierOddsDef
{
    public required int FromLevel { get; init; }
    public required int[] Weights { get; init; }
}

/// <summary>One stat card: the stat, its value at tiers I–III (fractions for percent stats), the modifier op, lean.</summary>
public sealed record StatPickCardDef
{
    public required string Stat { get; init; }
    public required float[] Values { get; init; }
    public ModifierOp Op { get; init; } = ModifierOp.Flat;
    public float Weight { get; init; } = 1f;
    /// <summary>Character IDs this card leans toward.</summary>
    public string[] Lean { get; init; } = [];
}

// ---------------------------------------------------------------- runs (M2 Issue 2)

/// <summary>
/// <c>runs/&lt;name&gt;.json</c>: waves played in order with a break after each (M2; M3 replaces the flat list with
/// biomes and choice points). The wave-end numbers are core-loop.md's proposals.
/// </summary>
public sealed record RunDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>Wave IDs in play order (a flat run, M2). A run names either <see cref="Waves"/> or <see cref="Biomes"/>.</summary>
    public string[] Waves { get; init; } = [];
    /// <summary>Biome IDs in play order (M3): each biome is a sequence of slots.</summary>
    public string[] Biomes { get; init; } = [];
    /// <summary>The arena every wave uses unless the setup names one.</summary>
    public string? Arena { get; init; }
    /// <summary>Out players return at this share of max HP when a wave is won (core-loop.md step 3).</summary>
    public float ReturnHpFraction { get; init; } = 0.5f;
    /// <summary>Everyone heals this share of max HP when a wave is won (step 4).</summary>
    public float WaveEndHealFraction { get; init; } = 0.25f;
    /// <summary>2P+: once all but one player are ready, the last one is readied after this long (Q-051).</summary>
    public float BreakNudgeSeconds { get; init; } = 20f;
    /// <summary>2P+: once everyone is ready, players who haven't voted get this long to vote before it resolves (Q-100: kept).</summary>
    public float VoteGraceSeconds { get; init; } = 10f;
    /// <summary>2P+: the vote board's opening timer (ui-ux §12.1; presentation: undecided players become "later").</summary>
    public float VoteBoardSeconds { get; init; } = 20f;
    /// <summary>The fail chip shows in the last this many seconds before a hard limit (ui-ux §11.3).</summary>
    public float HardWarnSeconds { get; init; } = 20f;
    /// <summary>Results: one player's confirm starts this countdown back to select; any player can cancel (ui-ux §15).</summary>
    public float ResultsLaunchSeconds { get; init; } = 2f;
    /// <summary>
    /// Picks every player makes in a prep break before the first fight (Q-110: an implant, then a serum), in order. Empty =
    /// the run starts straight into its first wave.
    /// </summary>
    public StartingPickDef[] StartingPicks { get; init; } = [];
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>One prep-break pick (Q-110): a mutation pick limited to one kind (null = the usual mixed offer).</summary>
public sealed record StartingPickDef
{
    public string Kind { get; init; } = "mutation";
    public MutationKind? Only { get; init; }
}

// ---------------------------------------------------------------- biomes (M3 Issue 2)

/// <summary>
/// A biome (M3): slots played in order with a break after each, e.g. <c>W1 W2 [choice] W3 mini-boss W4 [choice] W5 boss</c>
/// (core-loop.md, Q-037). A slot is a fixed wave or a choice between branches.
/// </summary>
public sealed record BiomeDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    /// <summary>The arena the biome's waves use unless the run or setup names one.</summary>
    public string? Arena { get; init; }
    public required BiomeSlotDef[] Slots { get; init; }
    /// <summary>What everyone gets on arriving from another biome (after its boss); null = the usual wave-end heal only.</summary>
    public BiomeArrivalDef? Arrival { get; init; }
    /// <summary>What a run that ends with this biome's last wave shows before its results: by how it ended (<c>cleared</c>, <c>survived</c>).</summary>
    public Dictionary<string, EndingDef> Ending { get; init; } = [];
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>One ending: a title, a line or two, and what the sign on the wall says.</summary>
public sealed record EndingDef
{
    public required string Title { get; init; }
    public required string Text { get; init; }
    public string Sign { get; init; } = "";
}

/// <summary>The reward for getting to a biome (Q-188): paid at the end of the previous biome's last wave.</summary>
public sealed record BiomeArrivalDef
{
    /// <summary>Everyone heals to at least this share of max HP.</summary>
    public float HealToFraction { get; init; }
    /// <summary>Revive charges given back, never past the run's starting number.</summary>
    public int ReviveCharges { get; init; }
    /// <summary>The arrival card's lines, one per hazard: a glyph (glyphs.json) and a few words. Empty = no card.</summary>
    public BiomeCardLine[] Card { get; init; } = [];
}

public sealed record BiomeCardLine
{
    public required string Icon { get; init; }
    public required string Text { get; init; }
}

/// <summary>One biome slot: a fixed <see cref="Wave"/>, or <see cref="Branches"/> the players choose between.</summary>
public sealed record BiomeSlotDef
{
    public string? Wave { get; init; }
    public BranchDef[] Branches { get; init; } = [];
    /// <summary>Fills in when fewer than 2 branches are valid (normally Normal + Survive, branch-rewards.md §1.1).</summary>
    public BranchDef? Fallback { get; init; }
    /// <summary>What the slot is for, shown in the HUD and break (e.g. <c>mini-boss</c>, <c>boss</c>). Null = a normal wave.</summary>
    public string? Role { get; init; }
    /// <summary>A fixed slot's clear reward (a <c>branch-reward/…</c> ID; Q-103: bosses pay a free item pick). Paid only
    /// when the fight is won; a withdraw at the hard limit loses it. Choice slots use their branch's reward instead.</summary>
    public string? Reward { get; init; }
}

/// <summary>A choice-point branch: the wave it plays and the reward it pays (a <c>branch-reward/…</c> ID, M3 Issue 9).</summary>
public sealed record BranchDef
{
    public required string Wave { get; init; }
    public string? Reward { get; init; }
    /// <summary>Plays when nobody votes (one per slot; none flagged = the first valid branch).</summary>
    public bool Default { get; init; }
}

/// <summary>A row of <c>registries/branch-rewards.json</c>: a reward plug-in (<c>logic</c>) with its parameters and
/// validity conditions (branch-rewards.md §8).</summary>
public sealed record BranchRewardDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public required string Logic { get; init; }
    public System.Text.Json.JsonElement Params { get; init; }
    public BranchConditionDef[] Conditions { get; init; } = [];
    /// <summary>Vote-card glyph (ui-ux §12.2), e.g. "★". Display only.</summary>
    public string Icon { get; init; } = "—";
    /// <summary>The break after this branch sells team revive charges (M5 Issue 3, Q-150: the Special shop).</summary>
    public bool SellsReviveCharge { get; init; }
    /// <summary>What the reward does, for the vote card (≤ 3 short lines).</summary>
    public string? CardText { get; init; }
    /// <summary>False for "no extra prize" (Normal): the HUD names no reward at stake.</summary>
    public bool Prize { get; init; } = true;
    /// <summary>The reward still happens if the wave fails (the Exchange, Q-093): the HUD says so instead of "lost".</summary>
    public bool KeptOnFail { get; init; }
}

public sealed record BranchConditionDef
{
    public required string Id { get; init; }
    public int Min { get; init; }
}

public sealed record BranchRewardRegistryDef
{
    public required BranchRewardDef[] BranchRewards { get; init; }
    public string? Notes { get; init; }
}

// ---------------------------------------------------------------- deployables (N1 Issue 7)

/// <summary>
/// A row of <c>registries/deployables.json</c>: a kind of persistent delivery (lob, mine, drone, …). It names the behaviour
/// plug-in it runs on (<c>use</c>: <c>deploy/…</c>), the client renderer that draws it (<c>presentation</c>) and an optional
/// lifetime, so an Evolved weapon with a new kind of deployable is data. Weapons pick a kind in their delivery params.
/// </summary>
public sealed record DeployableKindDef
{
    /// <summary><c>deployable/&lt;name&gt;</c>.</summary>
    public required string Id { get; init; }
    /// <summary>The behaviour plug-in (<c>deploy/lob</c>, <c>deploy/mine</c>, <c>deploy/drone</c>, <c>deploy/turret</c>, or an add-on's).</summary>
    public required string Use { get; init; }
    /// <summary>The client's renderer key (<c>lob</c>, <c>mine</c>, <c>drone</c>, <c>turret</c>); an unknown key draws a plain marker.</summary>
    public required string Presentation { get; init; }
    /// <summary>It expires (no effect) after this long; 0 = until it lands, triggers or the wave ends.</summary>
    public float LifetimeSeconds { get; init; }
    /// <summary>The gun of a small drone or turret that belongs to a player, not a weapon (<c>deploy/guard-drone</c>, <c>deploy/pod-turret</c>).</summary>
    public DroneDef? Drone { get; init; }

    /// <summary>The kinds a pack set with no <c>deployables.json</c> gets (the frozen M6 fixture pack predates it).</summary>
    public static DeployableKindDef[] Legacy =>
    [
        new() { Id = "deployable/lob", Use = "deploy/lob", Presentation = "lob" },
        new() { Id = "deployable/mine", Use = "deploy/mine", Presentation = "mine" },
        new() { Id = "deployable/drone", Use = "deploy/drone", Presentation = "drone" },
    ];
}

/// <summary>What a small drone or turret shoots, and how it moves (Q-220).</summary>
public sealed record DroneDef
{
    public required float Damage { get; init; }
    /// <summary>Extra damage per player level.</summary>
    public float PerLevel { get; init; }
    /// <summary>Frames between shots.</summary>
    public required int Frames { get; init; }
    public required float Range { get; init; }
    /// <summary>Proc coefficient of its hits.</summary>
    public float Proc { get; init; } = 0.25f;
    /// <summary>The most of this kind one player can have (at most 8).</summary>
    public required int Max { get; init; }
    /// <summary>How far from its owner it circles; 0 = it stands where it was put.</summary>
    public float Orbit { get; init; }
    public float Speed { get; init; } = 10f;
    /// <summary>What its damage counts as for the owner's bonuses.</summary>
    public string[] Tags { get; init; } = [];
}

public sealed record DeployableRegistryDef
{
    public required DeployableKindDef[] Deployables { get; init; }
    public string? Notes { get; init; }
}

/// <summary>A deployable kind resolved at load time: its row, position (run, hash and draw order), behaviour and lifetime in ticks.</summary>
public sealed record DeployableKind(int Index, DeployableKindDef Def, Weapons.IDeployableBehaviour Behaviour, int LifetimeTicks);

// ---------------------------------------------------------------- arenas (M1 Issue 2)

/// <summary>
/// <c>arenas/&lt;name&gt;.json</c>: a wave arena. Coordinates are sim units with (0, 0) at the centre; +y is screen up.
/// Arenas should fit the max-zoom frame with HUD margins (levels-and-bosses.md: ≤ 90% × 80% of the frame).
/// </summary>
public sealed record ArenaDef
{
    public required string Id { get; init; }
    public required string Display { get; init; }
    public required float Width { get; init; }
    public required float Depth { get; init; }
    public ArenaObstacleDef[] Obstacles { get; init; } = [];
    /// <summary>Where players start (slot order). Extra players reuse the list with an offset.</summary>
    public required ArenaPointDef[] PlayerSpawns { get; init; }
    /// <summary>
    /// Named geometry (ADR-0004 §5, N1 Issue 6): sockets, zones and segments that wave params and patterns refer to as
    /// <c>{ "layout": "&lt;name&gt;" }</c> instead of repeating coordinates.
    /// </summary>
    public Dictionary<string, ArenaLayoutDef> Layouts { get; init; } = [];
    /// <summary>Static arena features (ADR-0004 §5): placed at every wave start, on for the whole wave.</summary>
    public ArenaFeatureDef[] Features { get; init; } = [];
    /// <summary>Sides with no wall (<c>north</c>, <c>east</c>, <c>south</c>, <c>west</c>): an enemy pushed past one falls and is gone, paid in
    /// full to whoever pushed it. In such an arena the obstacles that look like a <c>gap</c> are open too. Walking never sends
    /// anyone over, and players are always stopped.</summary>
    public string[] OpenEdges { get; init; } = [];
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// One named layout set in an arena (ADR-0004 §5): <see cref="Points"/> (sockets [x, y]), <see cref="Zones"/> and
/// <see cref="Segments"/> (areas). A set usually holds one of the three.
/// </summary>
public sealed record ArenaLayoutDef
{
    public float[][] Points { get; init; } = [];
    public ArenaAreaDef[] Zones { get; init; } = [];
    public ArenaAreaDef[] Segments { get; init; } = [];
}

/// <summary>An area in a layout: <c>rect</c> [minX, minY, maxX, maxY] or <c>circle</c> [x, y, r], with an optional ID.</summary>
public sealed record ArenaAreaDef
{
    public string? Id { get; init; }
    public float[]? Rect { get; init; }
    public float[]? Circle { get; init; }
}

/// <summary>
/// A static arena feature (ADR-0004 §5): a <c>feature/…</c> kind placed on a <c>rect</c>, a <c>circle</c>, or every area of
/// a layout set (<c>layout</c>: its zones, then its segments), with optional overrides of the kind's numbers.
/// </summary>
public sealed record ArenaFeatureDef
{
    public required string Kind { get; init; }
    public float[]? Rect { get; init; }
    public float[]? Circle { get; init; }
    public string? Layout { get; init; }
    public FeatureWithDef? With { get; init; }
    /// <summary>When it is on during a wave (Biome 2: spore vents, falling floor). Null = on for the whole wave.</summary>
    public FeatureScheduleDef? Schedule { get; init; }
}

/// <summary>
/// A static feature's timetable, in wave frames. The kind's warning always runs in full before it turns on, so
/// <see cref="StartFrames"/> is the moment it is live, not the moment the warning starts.
/// </summary>
public sealed record FeatureScheduleDef
{
    /// <summary>Wave frame it first turns on (at least the kind's warning).</summary>
    public required int StartFrames { get; init; }
    /// <summary>Frames it stays on; null = it stays for the rest of the wave (a floor that falls).</summary>
    public int? OnFrames { get; init; }
    /// <summary>Frames from one turn-on to the next; null = once. Needs <see cref="OnFrames"/>.</summary>
    public int? EveryFrames { get; init; }
}

/// <summary>
/// <c>features/&lt;name&gt;.json</c> (ADR-0004 §5, N1 Issue 6): one arena feature kind. Instances come from arena layouts
/// (static), objective directors (<c>IObjectiveWorld.SetFeatures</c>), enemy attacks and <c>verb/feature-add</c>.
/// </summary>
public sealed record FeatureKindDef
{
    /// <summary><c>feature/&lt;name&gt;</c>.</summary>
    public required string Id { get; init; }
    public string Display { get; init; } = "";
    /// <summary>On (or dropping), it blocks movement like a wall (rect shapes only); bodies inside when it goes solid are pushed out.</summary>
    public bool BlocksBodies { get; init; }
    /// <summary>On, it would also stop projectiles. TBD (N3): not built; validation rejects true (walls let shots through, as doors do).</summary>
    public bool BlocksShots { get; init; }
    /// <summary>On, its cells are closed in the enemy flow field (with <see cref="BlocksBodies"/>).</summary>
    public bool BlocksFlow { get; init; }
    /// <summary>On, there is no floor here (a pit): pickups, heals, spawn markers and revive markers inside move to its edge (with <see cref="BlocksBodies"/>).</summary>
    public bool NoFloor { get; init; }
    /// <summary>On, it hurts players inside (zone damage: dash i-frames don't dodge it). Null = harmless.</summary>
    public FeatureHurtsDef? Hurts { get; init; }
    /// <summary>It also hurts enemies inside (the live floor, the gas): no kill credit, no drops.</summary>
    public bool HurtsEnemies { get; init; }
    /// <summary>Its per-tick damage to players shares one timer with every enemy pool and other kinds that say so (acid never adds up).</summary>
    public bool SharesPoolTimer { get; init; }
    /// <summary>The minimum warning before it turns on (frames, ≥ the 24-frame telegraph floor when it hurts or blocks); an instance may lengthen it.</summary>
    public int WarningFrames { get; init; }
    /// <summary>A timed warning shows as an attack telegraph on its shape (the live floor's stripes), scaled like an attack wind-up when an enemy starts it.</summary>
    public bool WarningTelegraph { get; init; }
    /// <summary>When it goes solid: push out whoever is inside and hit them (doors).</summary>
    public FeatureOnSolidDef? OnSolid { get; init; }
    /// <summary>The presentation key (<c>presentation/features/…</c>); null = the feature's own ID.</summary>
    public string? Presentation { get; init; }
    public bool Override { get; init; }
    public string? Notes { get; init; }
}

/// <summary><c>registries/combat.json</c> › <c>encounters</c> (ADR-0004 §1).</summary>
public sealed record EncounterRulesDef
{
    /// <summary>Arena feature instances alive at once (ADR-0004 §5, assumption: 32); more are dropped (and logged by tests).</summary>
    public int MaxFeatures { get; init; } = 32;
}

/// <summary>
/// A feature's damage (ADR-0004 §5): exactly one of <see cref="DamagePerTick"/> (a hostile ground zone, ticking at the
/// combat zone interval) or <see cref="MaxHpSharePerSecond"/> (a share of max HP, 4 times a second, ignoring armor,
/// dodge and DR: the gas). Units are today's parameters, so the goldens stay safe.
/// </summary>
public sealed record FeatureHurtsDef
{
    public float? DamagePerTick { get; init; }
    public float? MaxHpSharePerSecond { get; init; }
    /// <summary>With <see cref="DamagePerTick"/> and <c>hurtsEnemies</c>: enemies take this many times as much (a girder has to matter to them).</summary>
    public float EnemyMultiplier { get; init; } = 1f;
    /// <summary>The damage kind; only <c>zone</c> today (ignores dash i-frames).</summary>
    public string Kind { get; init; } = "zone";
}

public sealed record FeatureOnSolidDef
{
    public bool PushOut { get; init; } = true;
    /// <summary>The hit a player takes when pushed out (before difficulty scaling; i-frames dodge it, the push still happens).</summary>
    public float Damage { get; init; }
}

/// <summary>An instance's overrides of its kind's numbers (ADR-0004 §5 <c>with</c>).</summary>
public sealed record FeatureWithDef
{
    public float? DamagePerTick { get; init; }
    public float? MaxHpSharePerSecond { get; init; }
    public float? OnSolidDamage { get; init; }
}

/// <summary>An axis-aligned block, by centre and size. It blocks movement; <see cref="BlocksShots"/> walls also stop projectiles.</summary>
public sealed record ArenaObstacleDef
{
    public required float X { get; init; }
    public required float Y { get; init; }
    public required float Width { get; init; }
    public required float Depth { get; init; }
    public bool BlocksShots { get; init; } = true;
    /// <summary>Breakable cover (the Warden yard's pillars, the dock's crates): HP from shots and rams; 0 = permanent.
    /// Broken cover stays broken for the wave and is back at the next wave start.</summary>
    public float Hp { get; init; }
    /// <summary>What it is, for the client: "" = wall or cover from the kit, "gap" = no floor here (a room that isn't a box;
    /// give it <c>blocksShots: false</c>), or a kit piece's name. The sim treats them all alike.</summary>
    public string Look { get; init; } = "";
}

public sealed record ArenaPointDef
{
    public required float X { get; init; }
    public required float Y { get; init; }
}
