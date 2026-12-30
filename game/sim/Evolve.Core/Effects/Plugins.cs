using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Effects.Verbs;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

namespace Evolve.Core.Effects;

/// <summary>
/// An effect verb (ADR-0003 §4–5): one thing an effect can do, referenced from data by <see cref="Id"/>.
/// Implementations must be deterministic, keep no static or instance state between calls, and reach the world only
/// through <see cref="IEffectContext"/> (follow-ups always go through the deferred queue). See <see cref="PluginContracts"/>.
/// </summary>
public interface IEffectVerb
{
    /// <summary><c>verb/&lt;name&gt;</c>.</summary>
    string Id { get; }

    /// <summary>The parameter record the JSON fields are read into (unknown fields are errors).</summary>
    Type ParamsType { get; }

    /// <summary>Check parameters against the loaded content. Report problems with <see cref="ParamValidation.Error"/>.</summary>
    void Validate(object parameters, ParamValidation validation);

    void Execute(object parameters, IEffectContext context);

    /// <summary>
    /// Where it can run (ADR-0004 §8): a player effect (weapons, items, mutations; <see cref="IEffectContext"/>), a boss
    /// pattern's <c>do</c> step (<see cref="IEncounterContext"/>), or both. The validator rejects a verb used where it can't run.
    /// </summary>
    VerbContexts Contexts { get; }
}

/// <summary>The contexts a verb supports (<see cref="IEffectVerb.Contexts"/>).</summary>
[Flags]
public enum VerbContexts : byte { Player = 1, Encounter = 2, Both = Player | Encounter }

/// <summary>Typed base class for verbs.</summary>
public abstract class EffectVerb<TParams> : IEffectVerb where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);

    void IEffectVerb.Validate(object parameters, ParamValidation validation) => Validate((TParams)parameters, validation);
    void IEffectVerb.Execute(object parameters, IEffectContext context) => Execute((TParams)parameters, context);

    /// <summary>Default: player effects only.</summary>
    public virtual VerbContexts Contexts => VerbContexts.Player;

    protected virtual void Validate(TParams parameters, ParamValidation validation) { }
    protected abstract void Execute(TParams parameters, IEffectContext context);
}

/// <summary>What a plug-in can check about its parameters while content loads.</summary>
public sealed class ParamValidation
{
    private readonly TagRegistry _tags;
    private readonly IReadOnlySet<string> _ids;
    private readonly ValidationReport _report;
    private readonly string _file;
    private readonly string _field;
    private readonly IReadOnlyDictionary<string, string>? _deployables;

    internal ParamValidation(TagRegistry tags, IReadOnlySet<string> knownIds, ValidationReport report, string file, string field,
                             IReadOnlyDictionary<string, string>? deployables = null)
    {
        _deployables = deployables;
        _tags = tags;
        _ids = knownIds;
        _report = report;
        _file = file;
        _field = field;
    }

    /// <summary>A validator that records into its own report (contract tests, tools).</summary>
    public static ParamValidation Standalone(ContentSet? content, ValidationReport report) =>
        new(content?.Tags ?? new TagRegistry(), content?.AllIds ?? new HashSet<string>(), report, "(contract)", "params",
            content?.DeployableKinds.ToDictionary(k => k.Def.Id, k => k.Behaviour.Id, StringComparer.Ordinal));

    public bool HasTag(string tag) => _tags.Contains(tag);

    /// <summary>A cue ID from <c>registries/cues.json</c> (or an engine cue).</summary>
    public bool HasCue(string id) => id.StartsWith("cue/", StringComparison.Ordinal) && _ids.Contains(id);

    /// <summary>An arena feature kind (<c>features/</c>, or an engine kind built in; N1 Issue 6).</summary>
    public bool HasFeature(string id) => id.StartsWith("feature/", StringComparison.Ordinal) && _ids.Contains(id);

    /// <summary>Any loaded content or registry ID (<c>status/…</c>, <c>stat/…</c>, <c>enemy/…</c>, …).</summary>
    public bool HasId(string id) => _ids.Contains(id);

    /// <summary>An enemy ID that exists (the kind is checked too, so a weapon ID in an enemy field is an error).</summary>
    public bool HasEnemy(string id) => id.StartsWith("enemy/", StringComparison.Ordinal) && _ids.Contains(id);

    public bool HasStatus(string id) => id.StartsWith("status/", StringComparison.Ordinal) && _ids.Contains(id);
    public bool HasStat(string id) => id.StartsWith("stat/", StringComparison.Ordinal) && _ids.Contains(id);

    /// <summary>
    /// A deployable kind (<c>registries/deployables.json</c>) that runs on <paramref name="behaviour"/> (<c>deploy/…</c>).
    /// True when no kinds were given to check against (standalone validators without content).
    /// </summary>
    public bool HasDeployable(string id, string behaviour) =>
        _deployables == null || (_deployables.TryGetValue(id, out string? b) && b == behaviour);

    /// <summary>Report a problem with one parameter.</summary>
    public void Error(string parameter, string message) => _report.Error(_file, $"{_field}.{parameter}", message);
}

/// <summary>The world as a verb sees it while it handles one event.</summary>
public interface IEffectContext
{
    ContentSet Content { get; }
    int Tick { get; }

    /// <summary>The event being handled (trigger, depth, source player, weapon, target enemy, position, amount).</summary>
    EffectEvent Event { get; }

    /// <summary>The combat random stream. Use only this, never <c>System.Random</c>.</summary>
    ref Pcg32 Random { get; }

    /// <summary>A player's stat value (in the context of their current weapon), by stat ID. 0 for unknown slots.</summary>
    float PlayerStat(int slot, string statId);

    /// <summary>Apply stacks of a status to an enemy, credited to <paramref name="owner"/>. Returns false if the enemy is gone.</summary>
    bool ApplyStatus(int enemyId, string statusId, int owner, int weapon, int stacks);

    /// <summary>
    /// Apply a status to the event's target from the event's player, holding at most <paramref name="maxActiveTargets"/>
    /// targets per owner + effect (G18: a landed one moves the oldest instance off; only the weapon's own hit applies;
    /// none while the owner is out). Returns whether it landed.
    /// </summary>
    bool ApplyStatusLimited(string statusId, int stacks, int maxActiveTargets) =>
        Event.Target >= 0 && ApplyStatus(Event.Target, statusId, Event.Source, Event.Weapon, stacks);

    /// <summary>Queue a follow-up event at the current depth + 1 (dropped past the depth limit).</summary>
    void Raise(string trigger, int target, float amount);

    /// <summary>A player's level (M2), for effects that scale with it.</summary>
    int PlayerLevel(int slot);
    /// <summary>Damage × of the weapon behind the current event at its tier or fusion level (1 = no weapon).</summary>
    float WeaponTierDamage() => 1f;

    /// <summary>
    /// Damage every enemy within the area's radius of (x, y) as follow-up hits credited to the event's player: damage
    /// scaled by their non-hit damage stats for the area's tags, plus an optional status and push. Returns enemies hit.
    /// </summary>
    int DamageArea(float x, float y, in AreaHit area);

    /// <summary>Follow-up hits on up to <paramref name="count"/> nearest other enemies within <paramref name="radius"/> of the
    /// event, each for <paramref name="share"/> of the event's amount (Shard Spine's shards). Returns how many were hit.</summary>
    int SeekHits(int count, float radius, float share, string? statusId, int stacks);

    /// <summary>Copies of the shot that raised this on-fire event, rotated ±<paramref name="spreadDegrees"/> (then ±2×…), for
    /// <paramref name="share"/> of its damage, without the weapon's own effects (Hydra Gland). Returns how many were made.</summary>
    int ExtraShots(int count, float spreadDegrees, float share);

    /// <summary>Burst the event player's armed (or all) deployables of the event's weapon within <paramref name="radius"/> of
    /// the event (Cryoflare Beacon). Returns how many burst.</summary>
    int DetonateDeployables(float radius, bool onlyArmed);

    /// <summary>Leeches of the event's weapon, out of the spot where the event happened (Parasite). Returns how many found a host.</summary>
    int HatchLeeches(int count, Weapons.LeechParams leech);

    /// <summary>A friendly zone owned by the event's player (Frost Treads). Zones with one key share a tick timer and a cap.</summary>
    void SpawnZone(float x, float y, in ZoneSpawn zone);

    /// <summary>A player's currency (M2 items).</summary>
    int PlayerCurrency(int slot);

    /// <summary>Give a player currency (Lockbox interest). Fixed rewards: not scaled by player count.</summary>
    void GrantCurrency(int slot, int amount);

    /// <summary>A follow-up hit on the nearest other enemy near the event's target, for a share of the event's damage (Ricochet Rounds).</summary>
    bool BounceHit(float range, float share, int jumps = 1, float drag = 0f);

    /// <summary>Heal a player who is up, never past max HP (<c>verb/heal</c>). Returns the HP gained.</summary>
    float HealPlayer(int slot, float amount) => 0f;

    /// <summary>
    /// Copy a status from the event's target to its <paramref name="count"/> nearest neighbours within <paramref name="radius"/>
    /// (<c>verb/spread-status</c>): <paramref name="stacks"/> each, or as many as the target has when 0. The copies don't
    /// react. A target that died this tick still counts. No status = every element's status it has. Returns how many got one.
    /// </summary>
    int SpreadStatus(string? statusId, int count, float radius, int stacks) => 0;

    /// <summary>Heal teammates who are up within <paramref name="radius"/> of a player, or only the nearest hurt one (<c>verb/heal</c>). Returns the HP gained.</summary>
    float HealAllies(int slot, float amount, float radius, bool nearestOnly) => 0f;

    /// <summary>One heal for whoever is up within <paramref name="radius"/> and has lost the largest share of their HP: <paramref name="self"/> for the player, <paramref name="ally"/> for a teammate.</summary>
    float HealMostHurt(int slot, float self, float ally, float radius, int rest) => 0f;

    /// <summary>Small drones or a turret for the event's player, for a while (<c>verb/spawn-drone</c>). Returns how many.</summary>
    int SpawnDrone(string kind, int count, int frames) => 0;

    /// <summary>A timed, stacking stat modifier on a player (refreshes all stacks); buffs with one key stack together.</summary>
    void BuffPlayer(int slot, string key, Content.ModifierDef modifier, int frames, int maxStacks, float radius = 0f);

    /// <summary>
    /// Announce a named sim cue (<c>verb/play-cue</c>, N1 Issue 5) at the event's position: subject = the event's target,
    /// owner = its player. Presentation only (a <c>Cue</c> event); the ID was checked against <c>registries/cues.json</c> at load.
    /// </summary>
    void PlayCue(string cueId, float value);

    /// <summary>
    /// Place an arena feature (<c>verb/feature-add</c>, N1 Issue 6) on the bounds (a circle when <paramref name="radius"/> > 0):
    /// it warns, then is on for <paramref name="frames"/> (-1 = until the wave ends). False if it was dropped (the cap).
    /// </summary>
    bool AddFeature(string kind, float minX, float minY, float maxX, float maxY, float radius, int warningFrames, int frames, string? handle, float? damage);

    /// <summary>Drop, raise or end every arena feature with this handle (<c>verb/feature-set</c>). Returns how many changed.</summary>
    int SetFeature(string handle, string op);

    /// <summary>True when the proc-chain log is recording; skip building log text otherwise.</summary>
    bool LogEnabled { get; }

    void Log(string text);
}

/// <summary>A plug-in assembly's entry point: registers its plug-ins by ID, explicitly (no reflection scanning).</summary>
public interface IPluginModule
{
    void Register(PluginRegistry registry);
}

/// <summary>Every plug-in the content can reference, by ID. Content validation checks references against it.</summary>
public sealed class PluginRegistry
{
    private readonly SortedDictionary<string, IEffectVerb> _verbs = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, IObjectiveType> _objectives = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, IStatusLogic> _statusLogics = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, Enemies.IEnemyBehaviour> _behaviours = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, Weapons.IWeaponDelivery> _deliveries = new(StringComparer.Ordinal);

    /// <summary>A registry with the core plug-ins.</summary>
    public static PluginRegistry CreateDefault()
    {
        var registry = new PluginRegistry();
        new CorePlugins().Register(registry);
        return registry;
    }

    public PluginRegistry Add(IPluginModule module)
    {
        module.Register(this);
        return this;
    }

    public void AddVerb(IEffectVerb verb) => AddTo(_verbs, verb.Id, "verb/", verb);

    public void AddObjective(IObjectiveType objective) => AddTo(_objectives, objective.Id, "objective/", objective);

    public void AddStatusLogic(IStatusLogic logic) => AddTo(_statusLogics, logic.Id, "status-logic/", logic);

    public bool TryGetStatusLogic(string id, out IStatusLogic logic) => _statusLogics.TryGetValue(id, out logic!);

    public IEnumerable<IStatusLogic> StatusLogics => _statusLogics.Values;

    public void AddBehaviour(Enemies.IEnemyBehaviour behaviour) => AddTo(_behaviours, behaviour.Id, "behaviour/", behaviour);

    public bool TryGetBehaviour(string id, out Enemies.IEnemyBehaviour behaviour) => _behaviours.TryGetValue(id, out behaviour!);

    public IEnumerable<Enemies.IEnemyBehaviour> Behaviours => _behaviours.Values;

    public void AddDelivery(Weapons.IWeaponDelivery delivery) => AddTo(_deliveries, delivery.Id, "delivery/", delivery);

    private readonly SortedDictionary<string, Weapons.IDeployableBehaviour> _deployables = new(StringComparer.Ordinal);

    /// <summary>Deployable behaviours (<c>deploy/…</c>, N1 Issue 7): what a kind in <c>registries/deployables.json</c> does.</summary>
    public void AddDeployable(Weapons.IDeployableBehaviour behaviour) => AddTo(_deployables, behaviour.Id, "deploy/", behaviour);

    public bool TryGetDeployable(string id, out Weapons.IDeployableBehaviour behaviour) => _deployables.TryGetValue(id, out behaviour!);

    public IEnumerable<Weapons.IDeployableBehaviour> Deployables => _deployables.Values;

    private readonly SortedDictionary<string, Characters.ICharacterMechanic> _mechanics = new(StringComparer.Ordinal);

    public void AddMechanic(Characters.ICharacterMechanic mechanic) => AddTo(_mechanics, mechanic.Id, "mechanic/", mechanic);

    public bool TryGetMechanic(string id, out Characters.ICharacterMechanic mechanic) => _mechanics.TryGetValue(id, out mechanic!);

    public IEnumerable<Characters.ICharacterMechanic> Mechanics => _mechanics.Values;

    private readonly SortedDictionary<string, Runs.IBranchReward> _rewards = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, Runs.IBranchCondition> _conditions = new(StringComparer.Ordinal);

    /// <summary>Branch reward logic (<c>reward/…</c>, M3).</summary>
    public void AddBranchReward(Runs.IBranchReward reward) => AddTo(_rewards, reward.Id, "reward/", reward);
    public bool TryGetBranchReward(string id, out Runs.IBranchReward reward) => _rewards.TryGetValue(id, out reward!);
    public IEnumerable<Runs.IBranchReward> BranchRewards => _rewards.Values;

    /// <summary>Branch validity checks (<c>branch-condition/…</c>, M3).</summary>
    public void AddBranchCondition(Runs.IBranchCondition condition) => AddTo(_conditions, condition.Id, "branch-condition/", condition);
    public bool TryGetBranchCondition(string id, out Runs.IBranchCondition condition) => _conditions.TryGetValue(id, out condition!);
    public IEnumerable<Runs.IBranchCondition> BranchConditions => _conditions.Values;

    private readonly SortedDictionary<string, Runs.IBreakAction> _breakActions = new(StringComparer.Ordinal);

    /// <summary>Between-wave actions (<c>action/…</c>, M2): picks, purchases, ready.</summary>
    public void AddBreakAction(Runs.IBreakAction action) => AddTo(_breakActions, action.Id, "action/", action);

    public bool TryGetBreakAction(string id, out Runs.IBreakAction action) => _breakActions.TryGetValue(id, out action!);

    public IEnumerable<Runs.IBreakAction> BreakActions => _breakActions.Values;

    private readonly SortedDictionary<string, Profile.IChallengeLogic> _challenges = new(StringComparer.Ordinal);

    /// <summary>Challenge logic (<c>challenge/…</c>, M4 Issue 8): reads a run result, never the world.</summary>
    public void AddChallenge(Profile.IChallengeLogic challenge) => AddTo(_challenges, challenge.Id, "challenge/", challenge);

    public bool TryGetChallenge(string id, out Profile.IChallengeLogic challenge) => _challenges.TryGetValue(id, out challenge!);

    public IEnumerable<Profile.IChallengeLogic> Challenges => _challenges.Values;

    public bool TryGetDelivery(string id, out Weapons.IWeaponDelivery delivery) => _deliveries.TryGetValue(id, out delivery!);

    public IEnumerable<Weapons.IWeaponDelivery> Deliveries => _deliveries.Values;

    public bool TryGetVerb(string id, out IEffectVerb verb) => _verbs.TryGetValue(id, out verb!);
    public bool TryGetObjective(string id, out IObjectiveType objective) => _objectives.TryGetValue(id, out objective!);

    public IEnumerable<IEffectVerb> Verbs => _verbs.Values;
    public IEnumerable<IObjectiveType> Objectives => _objectives.Values;

    private readonly SortedDictionary<string, Encounters.Patterns.IPatternPiece> _pieces = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, Encounters.Patterns.ITargetSelector> _targets = new(StringComparer.Ordinal);

    /// <summary>Boss pattern behaviour pieces (<c>piece/…</c>, ADR-0004 §3).</summary>
    public void AddPiece(Encounters.Patterns.IPatternPiece piece)
    {
        if (_directorPieces.ContainsKey(piece.Id)) throw new ArgumentException($"plug-in '{piece.Id}' is already registered (as a director piece)");
        AddTo(_pieces, piece.Id, "piece/", piece);
    }
    public bool TryGetPiece(string id, out Encounters.Patterns.IPatternPiece piece) => _pieces.TryGetValue(id, out piece!);
    public IEnumerable<Encounters.Patterns.IPatternPiece> Pieces => _pieces.Values;

    private readonly SortedDictionary<string, Encounters.Patterns.IDirectorPiece> _directorPieces = new(StringComparer.Ordinal);

    /// <summary>Boss director pieces (<c>piece/…</c>, ADR-0004 §7–§8): the director track's plug-ins. One ID namespace with attack pieces.</summary>
    public void AddDirectorPiece(Encounters.Patterns.IDirectorPiece piece)
    {
        if (_pieces.ContainsKey(piece.Id)) throw new ArgumentException($"plug-in '{piece.Id}' is already registered (as an attack piece)");
        AddTo(_directorPieces, piece.Id, "piece/", piece);
    }
    public bool TryGetDirectorPiece(string id, out Encounters.Patterns.IDirectorPiece piece) => _directorPieces.TryGetValue(id, out piece!);
    public IEnumerable<Encounters.Patterns.IDirectorPiece> DirectorPieces => _directorPieces.Values;

    /// <summary>Boss pattern target selectors (<c>target/…</c>, ADR-0004 §2).</summary>
    public void AddTarget(Encounters.Patterns.ITargetSelector target) => AddTo(_targets, target.Id, "target/", target);
    public bool TryGetTarget(string id, out Encounters.Patterns.ITargetSelector target) => _targets.TryGetValue(id, out target!);
    public IEnumerable<Encounters.Patterns.ITargetSelector> Targets => _targets.Values;

    private static void AddTo<T>(SortedDictionary<string, T> map, string id, string prefix, T plugin)
    {
        if (!id.StartsWith(prefix, StringComparison.Ordinal) || id.Length <= prefix.Length)
            throw new ArgumentException($"plug-in id '{id}' must look like {prefix}<name>");
        if (!map.TryAdd(id, plugin))
            throw new ArgumentException($"plug-in '{id}' is already registered");
    }
}

/// <summary>One area hit (<c>verb/area-damage</c>): damage before the owner's stats, tags for their modifiers, an optional
/// status (stacks 0 = the status's own per-hit stacks), a push away from the centre, and whether its status can react.</summary>
public readonly record struct AreaHit(float Radius, float Damage, string[] Tags, string? Status = null, int StatusStacks = 0,
                                      float Knockback = 0f, float Proc = 0.5f, bool CanReact = false, float Extra = 0f, int Exclude = -1, int MaxTargets = 0, bool Quiet = false);

/// <summary>A friendly zone from an effect (<c>verb/spawn-zone</c>).</summary>
public readonly record struct ZoneSpawn(string Key, float Radius, int Frames, float Damage, string[] Tags, string? Status,
                                        int StatusStacks, float Proc, int Cap, int IntervalFrames, bool CanReact);

/// <summary>The built-in plug-ins.</summary>
public sealed class CorePlugins : IPluginModule
{
    public void Register(PluginRegistry registry)
    {
        registry.AddVerb(new ApplyStatusVerb());
        registry.AddVerb(new Verbs.AreaDamageVerb());
        registry.AddVerb(new Verbs.SpawnZoneVerb());
        registry.AddVerb(new Verbs.SeekHitsVerb());
        registry.AddVerb(new Verbs.ExtraShotsVerb());
        registry.AddVerb(new Verbs.DetonateDeployablesVerb());
        registry.AddVerb(new Verbs.HatchLeechesVerb());
        registry.AddVerb(new Verbs.BuffVerb());
        registry.AddVerb(new Verbs.GrantCurrencyVerb());
        registry.AddVerb(new Verbs.HealVerb());
        registry.AddVerb(new Verbs.SpreadStatusVerb());
        registry.AddVerb(new Verbs.SpawnDroneVerb());
        registry.AddVerb(new Verbs.BounceHitVerb());
        registry.AddVerb(new Verbs.PlayCueVerb());
        registry.AddVerb(new Verbs.FeatureAddVerb());
        registry.AddVerb(new Verbs.FeatureSetVerb());
        registry.AddVerb(new Verbs.SpawnEnemyVerb());
        registry.AddVerb(new Verbs.SetChannelVerb());
        registry.AddPiece(new Encounters.Patterns.SweepBeamPiece());
        registry.AddPiece(new Encounters.Patterns.RamChargePiece());
        registry.AddPiece(new Encounters.Patterns.StripeFieldPiece());
        registry.AddPiece(new Encounters.Patterns.BulletVolleyPiece());
        registry.AddPiece(new Encounters.Patterns.LobVolleyPiece());
        registry.AddPiece(new Encounters.Patterns.SinkAreasPiece());
        registry.AddPiece(new Encounters.Patterns.AreaSpawnPiece());
        registry.AddPiece(new Encounters.Patterns.DockPiece());
        registry.AddPiece(new Encounters.Patterns.WithdrawPiece());
        registry.AddPiece(new Encounters.Patterns.HookPiece());
        registry.AddDirectorPiece(new Encounters.Patterns.PlaceFeaturesPiece());
        registry.AddDirectorPiece(new Encounters.Patterns.PhaseFeaturesPiece());
        registry.AddDirectorPiece(new Encounters.Patterns.FeatureDeckPiece());
        registry.AddDirectorPiece(new Encounters.Patterns.RevivePathDoorsPiece());
        registry.AddDirectorPiece(new Encounters.Patterns.TerminalSyncPiece());
        registry.AddDirectorPiece(new Encounters.Patterns.OccupiedSectorSpawnsPiece());
        registry.AddTarget(new Encounters.Patterns.NearestTarget());
        registry.AddTarget(new Encounters.Patterns.NotLastTarget());
        registry.AddTarget(new Encounters.Patterns.SpreadTarget());
        registry.AddTarget(new Encounters.Patterns.LeashedTarget());
        registry.AddObjective(new SurviveObjective());
        registry.AddObjective(new PurgeObjective());
        registry.AddObjective(new HuntObjective());
        registry.AddObjective(new HoldObjective());
        registry.AddObjective(new LockdownObjective());
        registry.AddObjective(new EscapeObjective());
        registry.AddObjective(new AscendObjective());
        registry.AddObjective(new BossObjective());
        registry.AddBranchReward(new Runs.NoReward());
        registry.AddBranchReward(new Runs.GrantCurrencyReward());
        registry.AddBranchReward(new Runs.GrantXpReward());
        registry.AddBranchReward(new Runs.ItemPickReward());
        registry.AddBranchReward(new Runs.ShopRulesReward());
        registry.AddBranchReward(new Runs.ExchangeReward());
        registry.AddBranchCondition(new Runs.MinPlayersCondition());
        registry.AddStatusLogic(new FreezeLogic());
        registry.AddStatusLogic(new ChainLogic());
        registry.AddBehaviour(new Enemies.ChaseBehaviour());
        registry.AddBehaviour(new Enemies.LungeBehaviour());
        registry.AddBehaviour(new Enemies.FuseBurstBehaviour());
        registry.AddBehaviour(new Enemies.SweepBehaviour());
        registry.AddBehaviour(new Enemies.KeepRangeBehaviour());
        registry.AddBehaviour(new Enemies.BurstFireBehaviour());
        registry.AddBehaviour(new Enemies.HoverEdgeBehaviour());
        registry.AddBehaviour(new Enemies.SniperBehaviour());
        registry.AddBehaviour(new Enemies.SpreadFireBehaviour());
        registry.AddBehaviour(new Enemies.FollowAlliesBehaviour());
        registry.AddBehaviour(new Enemies.ShieldProjectorBehaviour());
        registry.AddBehaviour(new Enemies.LobPoolBehaviour());
        registry.AddBehaviour(new Enemies.LeapSlamBehaviour());
        registry.AddBehaviour(new Enemies.FlankBehaviour());
        registry.AddBehaviour(new Enemies.BurrowBehaviour());
        registry.AddBehaviour(new Enemies.SnareBehaviour());
        registry.AddBehaviour(new Encounters.Patterns.RailBehaviour());
        registry.AddBehaviour(new Enemies.BroodBehaviour());
        registry.AddBehaviour(new Enemies.HealTetherBehaviour());
        registry.AddBehaviour(new Enemies.SplitOnDeathBehaviour());
        registry.AddBehaviour(new Enemies.SeekObjectiveBehaviour());
        registry.AddBehaviour(new Enemies.ScreenBehaviour());
        registry.AddBehaviour(new Enemies.LiftDragBehaviour());
        registry.AddBehaviour(new Enemies.SitOnSpotBehaviour());
        registry.AddBreakAction(new Runs.ReadyAction());
        registry.AddBreakAction(new Runs.VoteAction());
        registry.AddBreakAction(new Runs.PickAction());
        registry.AddBreakAction(new Runs.RerollPickAction());
        registry.AddBreakAction(new Runs.BuyAction());
        registry.AddBreakAction(new Runs.BuyFuseAction());
        registry.AddBreakAction(new Runs.SellAction());
        registry.AddBreakAction(new Runs.RerollShopAction());
        registry.AddBreakAction(new Runs.LockAction());
        registry.AddBreakAction(new Runs.GiftAction());
        registry.AddBreakAction(new Runs.PassAction());
        registry.AddBreakAction(new Runs.PoolAction());
        registry.AddBreakAction(new Runs.PoolAnswerAction());
        registry.AddBreakAction(new Runs.PoolCancelAction());
        registry.AddBreakAction(new Runs.TradeAnswerAction());
        registry.AddBreakAction(new Runs.TradeCancelAction());
        registry.AddBreakAction(new Runs.ChargeBuyAction());
        registry.AddBreakAction(new Runs.ChargeAnswerAction());
        registry.AddBreakAction(new Runs.ChargeCancelAction());
        registry.AddBreakAction(new Runs.CombineAction());
        registry.AddBreakAction(new Runs.FuseAction());
        registry.AddDelivery(new Weapons.ProjectileDelivery());
        registry.AddDelivery(new Weapons.BeamDelivery());
        registry.AddDelivery(new Weapons.LobDelivery());
        registry.AddDelivery(new Weapons.StrikeDelivery());
        registry.AddDelivery(new Weapons.OrbitDelivery());
        registry.AddDelivery(new Weapons.ConeDelivery());
        registry.AddDelivery(new Weapons.AuraDelivery());
        registry.AddDelivery(new Weapons.SummonDelivery());
        registry.AddDelivery(new Weapons.MineDelivery());
        registry.AddDelivery(new Weapons.TurretDelivery());
        registry.AddDelivery(new Weapons.LeechDelivery());
        registry.AddDelivery(new Weapons.TrailDelivery());
        registry.AddDeployable(new Weapons.LobDeployable());
        registry.AddDeployable(new Weapons.MineDeployable());
        registry.AddDeployable(new Weapons.DroneDeployable());
        registry.AddDeployable(new Weapons.TurretDeployable());
        registry.AddDeployable(new Weapons.LeechDeployable());
        registry.AddDeployable(new Weapons.FuseDeployable());
        registry.AddDeployable(new Weapons.GuardDroneDeployable());
        registry.AddDeployable(new Weapons.PodTurretDeployable());
        registry.AddMechanic(new Characters.HeatGauge());
        registry.AddChallenge(new Profile.BossKillWithBuildChallenge());
        registry.AddChallenge(new Profile.BossKillWithWeaponsChallenge());
        registry.AddChallenge(new Profile.HoldCurrencyChallenge());
    }
}
