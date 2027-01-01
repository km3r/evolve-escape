using System.Reflection;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>
/// State coverage guard (M3 architecture review R1): every World field is either mixed into <see cref="World.ComputeHash"/>
/// or listed here as not state, with the reason. A new field fails this test until it's classified: state that affects
/// outcomes but isn't hashed breaks replays and, later, netcode.
/// </summary>
public class StateCoverageTests
{
    /// <summary>Fields <see cref="World.ComputeHash"/> mixes (by name, read from the Mix*Hash methods when this list was made).</summary>
    private static readonly string[] Hashed =
    [
        "_pendingBursts", "_pendingPools", "_poolNext", "_leash", "_leashToken", "_leashImmuneUntil", "_leashImmuneAfter", "_patches", "_tuning", "_weaponZones", "_spawner", "_voteResults",
        "<Rng>k__BackingField",
        "<Tick>k__BackingField",
        "_active",
        "_activeSets",
        "_aim",
        "_aimIdle",
        "_aimX",
        "_aimY",
        "_auraMods", "_linkMods", "_linkedTo", "_linkSpent", "_mendRestUntil", "_mendedBy", "_waveRoll",
        "_breakShopRules",
        "_breakTicks",
        "_bossGroup", // MixBossGroupHash, only in a linked fight
        "_guarded", // MixGuardedHash, only with guarded things (Ascend)
        "_buffs",
        "_burstGrace",
        "_character",
        "_children", // their IDs show in the enemy list; Parent is hashed
        "_chosenBranch",
        "_condActive",
        "_contactGrace",
        "_hitCount",
        "_copyNextTick",
        "_countMods",
        "_stolen",
        "_currency",
        "_currencyCarry",
        "_dashBuffered",
        "_dashCooldown",
        "_dashHeld",
        "_dashLeft",
        "_dashX",
        "_dashY",
        "_deployables", // DeployableStore.MixInto (instances) and NextId (MixExtrasHash)
        "_earned",
        "_elementOverride",
        "_elementTurn",
        "_enemies",
        "_enemyBullets",
        "_exited",
        "_faceX",
        "_faceY",
        "_fills",
        "_flow",
        "_focusId",
        "_focusUntil",
        "_fxReadyAt",
        "_fxOnce",
        "_fxCount", "_hurtAt", "_droneMark", "_droneMarkUntil", "_dronesAwakeUntil", "_dronesSent", "_dronePostX", "_dronePostY", "_dronePostWide", // MixInfectionHash, for players with something that reads them (Q-220)
        "_features", // arena features (N1 Issue 6): MixShareHurtHash / MixTimedFeatureHash, in the old lists' byte order
        "_directorShare",
        "_god",
        "_hp",
        "_iframes",
        "_invulnUntil",
        "_reviveProgress",
        "_exchangeOpen",
        "_left",
        "_pool",
        "_upSince",
        "_breakSellsCharge",
        "_chargesBoughtRun",
        "_chargesBoughtBreak",
        "_chargeBuy",
        "_trades",
        "_nextTradeId",
        "_reviveGrace",
        "_revivePauseUntil",
        "_reviverOf",
        "_hurtSinceRevive",
        "_itemEffects",
        "_keyedStatus",
        "_keyedTargets",
        "_level",
        "_loadout",
        "_marked",
        "_mechState",
        "_modifiers",
        "_mutationRerolls",
        "_mutationDry", // Q-140 mutation pity (MixMutationHash)
        "_mutations",
        "_nextEnemyId",
        "_nextPickupId",
        "_nextStackOrder",
        "_nextTelegraphId",
        "_nextZoneId",
        "_nudgeLeft",
        "_objAliveCap",
        "_objSpawnPoints",
        "_objSpawnScale",
        "_objState",
        "_offer",
        "_out",
        "_ownedItems",
        "_phase",
        "_picks",
        "_pickups",
        "_children", "_heals", "_healsThisWave", "_nextHealId", "_prepBreak",
        "_projectiles",
        "_queue",
        "_reactionCooldown",
        "_reactionVictim",
        "_ready",
        "_reviveCharges",
        "_run",
        "_secondWindAt",
        "_shieldLeash",
        "_shop",
        "_shopRerolls",
        "_shopDry", // Q-140 shop pity (MixShopHash)
        "_spent",
        "_statRerolls",
        "_statusHitCount",
        "_telegraphHits",
        "_telegraphs",
        "_vote",
        "_voteGraceLeft",
        "_wasByHand",
        "_waveIndex",
        "_waveKills",
        "_waveResult",
        "_waveSpawned",
        "_waveTicks",
        "_waveTimedOut",
        "_weaponMemory",
        "_weaponSlots",
        "_x",
        "_xp",
        "_y",
        "_zoneKeys",
        "_zoneNextTick",
        "_zones",
    ];

    /// <summary>Fields that are not simulation state, by reason.</summary>
    private static readonly string[] NotState =
    [
        // content / setup / config (fixed for the run)
        "<Setup>k__BackingField",
        "_content",
        "_cueBossPhase", "_cueCoverBroke", "_cuePulse", "_cuePushedOver", "_cueSatDown", // engine cue indexes into ContentSet.Cues (N1 Issue 5)
        "_countedArmor", // as _countedCurrency, for armor
        "_countedNear", // as _countedCurrency, for corroded enemies nearby
        "_countedCurrency", // the wallet the count modifiers (_countMods, hashed) were last computed for; derived from _currency and the items
        "_knownStats", "_baseHp", "_baseHpVersion", "_condVersion", // values kept for speed, worked out from _modifiers (hashed) and dropped when it changes
        "_encounterVerbs", // a reused context object for boss pattern verbs (N1 Issue 8); the pattern state is on EnemyState.Pattern (hashed)
        "_camera",
        "_maxEnemyRadius",
        "_statusDurationTicks",
        "_statusIntervalTicks",
        "_shieldLockoutDefault",
        "_featureSchedules", // the arena's timetables (content); the instances they start are hashed
        "_fixedArena",
        "_xpEarned", // runner statistic: XP gained this run, derived from GiveXp calls (N1 Issue 14)
        "_eliteTags",
        "_bossThresholds",
        "_guardFlow", // rebuilt from _guarded and the walls every few ticks
        "_spots", "_spotFieldsFor", "_spotFields", "_heavyFloor", "_heavyFloorFor", "_wideWay", "_wideWayFor", // offered again by the objective every tick from its hashed state; who has which is on the enemy
        "_bossGroupNames", // display names for the HUD, set with _bossGroup
        "_slots",
        "_stepReached", "_reached", // which steps of the ladder the run has reached: fixed for the run
        "_rallies", // the rallying elites, found again every tick from the enemies
        "_scaling", // RunScaling: difficulty × player count, resolved from the setup and content (and _tuning, which is hashed)
        "_baseDifficulty", // the setup's difficulty before tuning: content, never changes
        "<HasSerums>k__BackingField", "<HasImplants>k__BackingField", "<HasFusion>k__BackingField", // what the snapshot has at all (Q-230)
        "_available", // the unlock snapshot: WorldSetup.Available as a set (M4 Issue 6)
        "<BruteForceCollisions>k__BackingField",
        "<ExplainHits>k__BackingField",
        // derived from hashed state (arena, wave, flow fields, grid, indexes, runners)
        "_arena",
        "_arenaId",
        "_grid",
        "_enemyFlow",
        "_enemyFlowTick",
        "_objFlow",
        "_objFlowTick",
        "_enemyIndexById",
        "_runner",
        "_statusRunner",
        "_enemyRunner",
        "_weaponRunner",
        "_deployRunner",
        "_mechanicRunner",
        "_objWorldInstance",
        "_wave",
        "_wallsApplied", // the walls last applied: derived from _features
        "_filledTags",
        "_mechanic",
        
        
        
        "_condSources",
        // per-tick outputs and presentation (rebuilt each step, never read back by the rules)
        "_events",
        "_lastHit",
        "_lastHitWeapon",
        "_lastShot",
        "_deployBefore", // scratch: kind counts before a shot, read in the same tick
        "_lastTaken",
        "_markers",
        "_objZones",
        "_nearScratch", // NthNearest's scratch list
        "_wallScratch", // ApplyWalls' scratch list
        "_plainScratch", // MaxHpBase's scratch list
        "_prevX",
        "_prevY",
        "<ProcLog>k__BackingField",
        "_outcomes",
        "_runEndTick",
        "_slotBuilds", // the run result's build snapshots: read by the profile, never by the rules
        "_statPicks", // the Breakdown subscreen's stat-pick sources: read by the UI, never by the rules
        "<LastEndedSlot>k__BackingField",
        "_directorRuntime", // the boss director's context object (reused, holds no state)
        "_directorSuccessText", // the HUD's success line (presentation only, never read by the rules)
    ];

    [Fact]
    public void EveryWorldField_IsHashed_OrListedAsNotState()
    {
        var fields = typeof(World).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
                                  .Select(f => f.Name).ToHashSet();
        var known = Hashed.Concat(NotState).ToHashSet();
        string[] missing = fields.Where(f => !known.Contains(f)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        string[] gone = known.Where(f => !fields.Contains(f)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        Assert.True(missing.Length == 0, "new World fields: mix them in ComputeHash (state) or list them in NotState with a reason: " + string.Join(", ", missing));
        Assert.True(gone.Length == 0, "fields no longer on World: remove them from the lists: " + string.Join(", ", gone));
    }

    /// <summary>The wave spawner (R2) is World state too: its fields are mixed by its own MixHash, or listed here.</summary>
    private static readonly string[] SpawnerHashed =
        ["_spawnMarkers", "_spawnCredit", "_threatSpent", "_pendingPurchase", "_budgetAccrued", "_lastGuardTick", "_curvePrev", "BurstTicks"];

    private static readonly string[] SpawnerNotState =
    [
        "<w>P", // the owning World (the primary-constructor capture)
        "_cappedTicks", // a bot report counter, never read by the rules
    ];

    [Fact]
    public void EveryWaveSpawnerField_IsHashed_OrListedAsNotState()
    {
        Type spawner = typeof(World).GetNestedType("WaveSpawner", BindingFlags.NonPublic)!;
        var fields = spawner.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
                            .Select(f => f.Name).ToHashSet();
        var known = SpawnerHashed.Concat(SpawnerNotState).ToHashSet();
        string missing = string.Join(", ", fields.Where(f => !known.Contains(f)));
        string gone = string.Join(", ", known.Where(f => !fields.Contains(f)));
        Assert.True(missing == "", "new WaveSpawner fields: mix them in its MixHash or list them as not state: " + missing);
        Assert.True(gone == "", "fields no longer on WaveSpawner: remove them from the lists: " + gone);
    }
}
