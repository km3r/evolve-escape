using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Stats;

namespace Evolve.Core.Simulation;

/// <summary>Read-only view of one enemy for rendering and tests. Indices change between ticks; use <see cref="Id"/>.</summary>
public struct EnemyState
{
    public int Id;
    /// <summary>Index into <see cref="ContentSet.EnemyList"/>.</summary>
    public int Def;
    public float X, Y, PrevX, PrevY, Hp;
    /// <summary>Where its shield faces (0, 0 = it has none, or hasn't raised it yet).</summary>
    public float ShieldX, ShieldY;
    /// <summary>Ticks since the last hit (hit flash).</summary>
    public int SinceHit;
    /// <summary>Ticks until its contact damage can hit again.</summary>
    public int ContactCooldown;
    /// <summary>Ticks left frozen (no movement, no attacks, animation stopped).</summary>
    public int FrozenTicks;
    /// <summary>Animation clock in ticks; stops while frozen (the client's walk cycle reads it).</summary>
    public int AnimTicks;
    /// <summary>One state per behaviour (same order as the enemy's behaviours).</summary>
    internal Enemies.BehaviourState[]? Behaviour;
    /// <summary>A patterned boss's runner state (ADR-0004 §2, N1 Issue 8); null for everything else.</summary>
    internal Encounters.Patterns.PatternState? Pattern;
    /// <summary>Bubble shield (enemies.md / shield-projector spec): absorbs damage after the min-damage clamp.</summary>
    public float ShieldHp, ShieldMax;
    /// <summary>The projector that owns the bubble (-1 = none).</summary>
    public int ShieldSource;
    internal int ShieldLockout, ShieldAway;
    /// <summary>Ticks left stunned (no movement, no attacks; Overload).</summary>
    public int StunTicks;
    /// <summary>The status that froze it, the freeze's length, the re-freeze minimum, and the lockout left (§4.4).</summary>
    internal int FreezeStatus, FreezeLength, RefreezeMin, FreezeLockout;
    /// <summary>The player slot this enemy targets (-1 = none yet); re-picked by Threat every few ticks.</summary>
    public int Target;
    /// <summary>The elite trait (index into <see cref="ContentSet.EliteTraits"/>), or -1 for a normal enemy.</summary>
    public int Elite;
    /// <summary>Max HP at spawn: the archetype's × elite × the wave's player-count HP multiplier.</summary>
    public float MaxHp;
    /// <summary>Armor break (Thermal shock): flat armor removed while it lasts, strongest only.</summary>
    public float ArmorBreak;
    /// <summary>Bosses (M3): the current phase and the breather ticks left (shielded while > 0).</summary>
    public int BossPhase;
    public int BreatherTicks;
    /// <summary>A kill reward set by its objective (a Hunt target, m3-wave-types.md): threat-equivalent XP and currency
    /// instead of the archetype's (and no elite ×3). 0 = the normal reward.</summary>
    public float RewardThreat;
    internal int ArmorBreakTicks;
    internal bool Dead;
    /// <summary>Underground (Burrower): nothing can target, hit or touch it, and it touches nobody. Statuses already on it keep ticking.</summary>
    public bool Under;
    /// <summary>Players whose "first hit" bonus this enemy has used up (bit per slot); set only for players who have one.</summary>
    public byte HitBy;
    /// <summary>The enemy it is tied to (Mender), or -1, and whether the cord heals yet (false = still charging).</summary>
    public int Cord;
    public bool CordOn;
    /// <summary>A cable to a point on the floor (Hook Drone): out at all, where it lands, and the share it takes off the objective's
    /// progress (0 = still on its way).</summary>
    public bool Hooked;
    public float HookX, HookY, Drag;
    /// <summary>The objective's spot it has taken (Ballast), whether it sits there, and the share it takes off the objective's progress.</summary>
    public bool HasSpot, Sits;
    public float SpotX, SpotY, Weight;
    /// <summary>The tick something last healed it, and how much that tick (healing doesn't add up). The client shows it.</summary>
    public int HealTick;
    internal float HealedNow;
    /// <summary>Regenerating elites: HP and bubble when last looked at, and ticks until the healing starts.</summary>
    internal float RegenSeen;
    internal int RegenWait;
    /// <summary>The spawner this one belongs to (Hive Node), as its ID + 1; 0 = none.</summary>
    internal int Parent;
    /// <summary>Out of reach for everything that looks for enemies: dead, or underground.</summary>
    internal readonly bool Away => Dead || Under;
    /// <summary>One slot per status (index = <see cref="ContentSet.Statuses"/>), allocated on the first status.</summary>
    internal StatusSlot?[]? Statuses;

    /// <summary>The enemy's slot for a status, or null.</summary>
    public readonly StatusSlot? Status(int statusIndex) =>
        Statuses != null && statusIndex < Statuses.Length ? Statuses[statusIndex] : null;

    /// <summary>Stacks of a status on this enemy (0 if none).</summary>
    public readonly int StatusStacks(int statusIndex) => Status(statusIndex)?.Stacks.Count ?? 0;
}

/// <summary>
/// How a player's aimed weapons fire this tick (combat-and-controls.md "Aiming"): <see cref="Aiming"/> (stick past the
/// deadzone, or LMB held), <see cref="Grace"/> (just let go), <see cref="Focus"/> (RT held, stick idle: last direction),
/// <see cref="Fallback"/> (auto targeting at the fallback rate, no unique effects).
/// </summary>
public enum AimState : byte { Fallback, Aiming, Grace, Focus }

/// <summary>An enemy about to spawn: a floor marker shows until <see cref="SpawnTick"/>.</summary>
public readonly record struct SpawnMarker(int Enemy, int Elite, float X, float Y, float HpScale, int SpawnTick, int Parent = 0);

/// <summary>How one damage instance on a player resolved (interactions.md §5.10): raw amount, armor and Threat reductions, the clamped total, and HP lost.</summary>
public sealed record PlayerDamageTaken(float Raw, float ArmorReduction, float ThreatReduction, float TotalReduction, float Dealt, int SourceEnemy, bool Targeted);

/// <summary>One weapon in a player's loadout.</summary>
public struct WeaponSlot
{
    /// <summary>Index into <see cref="ContentSet.WeaponList"/>.</summary>
    public int Weapon;
    /// <summary>Ticks until it can fire again.</summary>
    public float Cooldown;
    /// <summary>Direction of its last shot (the client points held weapons this way).</summary>
    public float AimX, AimY;
    /// <summary>Weapon tier 1–4 (M2: shop stock, combine). Stat scaling per tier: Issue 10. Evolved weapons: the E-level 1–3.</summary>
    public int Tier;
    /// <summary>Evolved weapons: feed points so far (Q-109); the level follows from them.</summary>
    public int EvolvedPoints;
    /// <summary>
    /// The enemy an aimed weapon on fallback stays on until it dies or leaves range (M1 playtest C1); -1 = none. A
    /// threat inside <c>fallbackThreatRange</c> breaks the lock; aiming by hand clears it.
    /// </summary>
    public int LockTarget;
    /// <summary>Two-part hybrids: the auto part's cooldown and fallback lock.</summary>
    public float PartCooldown;
    public int PartLock;
    /// <summary>C10: shots left in the current fallback volley.</summary>
    public int VolleyLeft;
}

/// <summary>Read-only view of one projectile.</summary>
public struct ProjectileState
{
    public float X, Y, PrevX, PrevY, VX, VY;
    public int Life;
    public int Owner;
    /// <summary>Index into <see cref="ContentSet.WeaponList"/>; damage is resolved on hit with the owner's stats.</summary>
    public int Weapon;
    /// <summary>Fired by hand (aiming, grace or focus): aimed-only effects can trigger on its hits.</summary>
    public bool Aimed;
    /// <summary>Enemies it can still pass through after this one.</summary>
    public int Pierce;
    /// <summary>The last enemy it hit (a piercing shot never hits the same one twice in a row).</summary>
    public int LastHit;
    /// <summary>An extra copy (Hydra Gland): damage × <see cref="Scale"/>, half coefficient, no weapon effects.</summary>
    public bool Extra;
    public float Scale;
    /// <summary>The owner's loadout slot that fired it (tier damage, M2); -1 = none (debug shots).</summary>
    public int Slot;
    internal bool Dead;
}

/// <summary>An enemy bullet: hostile, stops at walls, hurts players (hit or zone kind).</summary>
public struct EnemyBulletState
{
    public float X, Y, PrevX, PrevY, VX, VY, Radius, Damage;
    public int Life;
    public int EnemyId;
    public DamageKind Kind;
    internal bool Dead;
}

/// <summary>The running wave as the HUD and tools see it.</summary>
public readonly record struct WaveView(string Id, string Type, ObjectiveStatus Status, string Text, int ElapsedTicks, int Kills, int Spawned,
                                       float Progress = -1f, Encounters.SyncView? Sync = null);

/// <summary>Trigger tags the engine raises itself. Content reacts to them through effects (<c>"on": "trigger:on-hit"</c>).</summary>
public static class Triggers
{
    public const string OnHit = EngineTags.OnHit;
    public const string OnKill = EngineTags.OnKill;
    public const string OnDeath = EngineTags.OnDeath;
    public const string OnReaction = EngineTags.OnReaction;
}

/// <summary>
/// The game world for one run, advanced in fixed 60 Hz ticks. Content-driven (ADR-0003): weapons, enemies, items,
/// stats, statuses and effects come from a <see cref="ContentSet"/>. Same content + setup + commands = same state
/// (<see cref="ComputeHash"/>). M0 scope: movement, the camera wall, auto weapons firing projectiles, items modifying
/// stats, the 7-step damage formula, effects through the deferred queue, statuses, kills and kill credit.
/// </summary>
public sealed partial class World
{
    private const float ProjectileRadius = 0.15f;
    private const float PlayerSpeed = 6f; // placeholder until characters come from content
    private const float PlayerRadius = 0.5f;

    private const int FlowRebuildTicks = 6;

    private readonly ContentSet _content;
    /// <summary>The engine cues' indexes in <c>ContentSet.Cues</c> (N1 Issue 5; -1 = not loaded, never raised).</summary>
    private readonly int _cueBossPhase, _cueCoverBroke;
    private readonly bool[] _active = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _out = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _god = new bool[SimConstants.MaxPlayers];
    private readonly int[] _character = [-1, -1, -1, -1];
    private readonly int[] _weaponSlots = new int[SimConstants.MaxPlayers];
    private readonly Characters.CompiledMechanic?[] _mechanic = new Characters.CompiledMechanic?[SimConstants.MaxPlayers];
    private readonly Characters.MechanicState[] _mechState = new Characters.MechanicState[SimConstants.MaxPlayers];
    private readonly MechanicRunner _mechanicRunner;
    private readonly PlayerDamageTaken?[] _lastTaken = new PlayerDamageTaken?[SimConstants.MaxPlayers];
    private readonly float[] _hp = new float[SimConstants.MaxPlayers];
    private readonly AimState[] _aim = new AimState[SimConstants.MaxPlayers];
    private readonly float[] _aimX = new float[SimConstants.MaxPlayers];
    private readonly float[] _aimY = new float[SimConstants.MaxPlayers];
    private readonly int[] _aimIdle = new int[SimConstants.MaxPlayers];
    private readonly int[] _dashLeft = new int[SimConstants.MaxPlayers];
    private readonly float[] _dashX = new float[SimConstants.MaxPlayers];
    private readonly float[] _dashY = new float[SimConstants.MaxPlayers];
    private readonly int[] _dashCooldown = new int[SimConstants.MaxPlayers];
    private readonly int[] _iframes = new int[SimConstants.MaxPlayers];
    private readonly bool[] _dashHeld = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _dashBuffered = new bool[SimConstants.MaxPlayers];
    private readonly int[] _contactGrace = new int[SimConstants.MaxPlayers];
    private readonly int[] _burstGrace = new int[SimConstants.MaxPlayers];
    private readonly float[] _faceX = new float[SimConstants.MaxPlayers];
    private readonly float[] _faceY = new float[SimConstants.MaxPlayers];
    private readonly List<ZoneState> _zones = [];
    private readonly List<TelegraphState> _telegraphs = [];
    private readonly HashSet<long> _telegraphHits = [];
    private readonly List<EnemyBulletState> _enemyBullets = [];
    private readonly EnemyRunner _enemyRunner;
    private int _nextTelegraphId;
    private readonly List<(int Telegraph, float Damage, DamageKind Kind)> _pendingBursts = [];
    /// <summary>Lobs that leave a hostile pool where they land (LobAt), by their landing telegraph.</summary>
    private readonly List<(int Telegraph, float Radius, int Ticks, float Damage, int Enemy)> _pendingPools = [];
    /// <summary>When enemy pools may hurt each player again: one timer for all of them, so overlapping pools never add up.</summary>
    private readonly int[] _poolNext = new int[SimConstants.MaxPlayers];
    /// <summary>The <see cref="ZoneState.Copy"/> of every enemy pool.</summary>
    internal const int EnemyPoolCopy = -1;
    private readonly SortedDictionary<long, int> _reactionCooldown = [];
    private readonly SortedDictionary<long, int> _reactionVictim = [];
    private readonly List<(int Owner, int Zone)> _patches = [];
    /// <summary>Lobs, mines, drones and add-on kinds (N1 Issue 7: one store; it replaced three lists).</summary>
    private readonly DeployableStore _deployables;
    /// <summary>Scratch: each deployable kind's count before a shot (what the shot spawned is past it).</summary>
    private readonly int[] _deployBefore;
    private readonly DeployRunner _deployRunner;
    private readonly List<(long Key, int Zone)> _weaponZones = [];
    private readonly Dictionary<long, int> _weaponMemory = [];
    private readonly List<(int Owner, int Weapon, float X, float Y)> _markers = [];
    private readonly WeaponRunner _weaponRunner;
    private readonly SortedDictionary<long, int> _zoneNextTick = [];
    /// <summary>Tick timers per (weapon copy, enemy) for that copy's zones together (BUG-0002).</summary>
    private readonly SortedDictionary<long, int> _copyNextTick = [];
    private int _nextZoneId;
    private readonly SortedDictionary<int, int>[] _statusHitCount = new SortedDictionary<int, int>[SimConstants.MaxPlayers];
    private readonly StatusRunner _statusRunner;
    private readonly float[] _x = new float[SimConstants.MaxPlayers];
    private readonly float[] _y = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevX = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevY = new float[SimConstants.MaxPlayers];
    private readonly List<WeaponSlot>[] _loadout = new List<WeaponSlot>[SimConstants.MaxPlayers];
    private readonly int[] _lastHitWeapon = new int[SimConstants.MaxPlayers];
    private readonly ModifierList[] _modifiers = new ModifierList[SimConstants.MaxPlayers];
    private readonly List<CompiledEffect>[] _itemEffects = new List<CompiledEffect>[SimConstants.MaxPlayers];
    private readonly DamageResult?[] _lastHit = new DamageResult?[SimConstants.MaxPlayers];
    private readonly List<EnemyState> _enemies = [];
    private readonly Dictionary<int, int> _enemyIndexById = [];
    private readonly List<ProjectileState> _projectiles = [];
    private readonly List<SimEvent> _events = [];
    private readonly EffectQueue _queue = new();
    private readonly EffectRunner _runner;
    private readonly int[] _statusDurationTicks;
    private readonly int[] _statusIntervalTicks;
    private readonly CameraRules _camera;
    private ArenaLayout _arena;
    private FlowField _flow;
    /// <summary>The arena now in play (M3 Issue 17: waves may name their own); a fixed setup arena never changes.</summary>
    private string? _arenaId;
    private readonly bool _fixedArena;
    private FlowField? _enemyFlow;
    private int _enemyFlowTick = -1;
    private SpatialGrid _grid;
    private readonly float _maxEnemyRadius;
    private int _nextEnemyId;
    private int _nextStackOrder;
    private CompiledWave? _wave;
    private int _waveTicks, _waveKills, _waveSpawned;
    private readonly WaveSpawner _spawner;
    private ObjectiveResult _waveResult;

    /// <summary>Difficulty × player count, resolved once (M4 Issue 4), re-derived when <see cref="Tune"/> changes a knob. Derived from the setup and <c>_tuning</c>: not state.</summary>
    private RunScaling _scaling;

    /// <summary>The run's difficulty before any live tuning.</summary>
    private readonly DifficultyDef _baseDifficulty;

    /// <summary>The run's resolved difficulty and player-count scaling.</summary>
    public RunScaling Scaling => _scaling;

    /// <summary>The resolved difficulty ID (null when no difficulty registry is loaded).</summary>
    public string? DifficultyId => _scaling.DifficultyId;

    public World(ContentSet content, WorldSetup setup)
    {
        _content = content;
        _cueBossPhase = content.CueIndex(EngineCues.BossPhase);
        _cueCoverBroke = content.CueIndex(EngineCues.CoverBroke);
        _cuePulse = content.CueIndex(EngineCues.PlayerPulse);
        _cuePushedOver = content.CueIndex(EngineCues.PushedOver);
        _cueSatDown = content.CueIndex(EngineCues.SatDown);
        Setup = setup;
        _spawner = new WaveSpawner(this);
        if (setup.PlayerCount < 1 || setup.PlayerCount > SimConstants.MaxPlayers)
            throw new ArgumentOutOfRangeException(nameof(setup), "PlayerCount must be 1-4");
        _scaling = RunScaling.Resolve(content, setup.PlayerCount, setup.Difficulty); // throws on an unknown difficulty
        _baseDifficulty = _scaling.Difficulty;
        InitAvailable();

        Rng = new RngStreams(setup.Seed);
        _runner = new EffectRunner(this);
        _statusRunner = new StatusRunner(this);
        _enemyRunner = new EnemyRunner(this);
        _weaponRunner = new WeaponRunner(this);
        _deployables = new DeployableStore(content.DeployableKinds);
        _deployBefore = new int[content.DeployableKinds.Count];
        _deployRunner = new DeployRunner(this);
        _mechanicRunner = new MechanicRunner(this);
        _camera = new CameraRules(content.Camera);
        if (setup.Run != null && !content.HasRun(setup.Run)) throw new ArgumentException($"unknown run '{setup.Run}'", nameof(setup));
        if (setup.Run != null && setup.Wave != null) throw new ArgumentException("give a run or a wave, not both", nameof(setup));
        string? arenaId = setup.Arena ?? (setup.Run != null ? content.RunArena(setup.Run) : null);
        if (arenaId != null && !content.HasArena(arenaId)) throw new ArgumentException($"unknown arena '{arenaId}'", nameof(setup));
        _fixedArena = setup.Arena != null;
        if (arenaId == null && setup.Wave != null && content.HasWave(setup.Wave)) arenaId = content.Wave(setup.Wave).Def.Arena; // a single wave's own arena
        _arenaId = arenaId;
        _arena = arenaId != null ? ArenaLayout.From(content.Arena(arenaId)) : ArenaLayout.OpenFloor(_camera);
        _flow = new FlowField(_arena);
        _maxEnemyRadius = 0.1f;
        foreach (EnemyDef e in content.EnemyList) _maxEnemyRadius = MathF.Max(_maxEnemyRadius, e.Stats.Radius * MathF.Max(1f, content.Combat.EliteScale));
        _grid = NewGrid(_arena);
        _statusDurationTicks = new int[content.Statuses.Count];
        _statusIntervalTicks = new int[content.Statuses.Count];
        for (int s = 0; s < content.Statuses.Count; s++)
        {
            StatusDef def = content.Statuses[s];
            _statusDurationTicks[s] = Math.Max(1, (int)MathF.Round(def.DurationSeconds * SimConstants.TickRate));
            _statusIntervalTicks[s] = def.TicksPerSecond > 0 ? SimConstants.TickRate / def.TicksPerSecond : 0;
        }

        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _modifiers[p] = new ModifierList();
            _itemEffects[p] = [];
            _loadout[p] = [];
            _statusHitCount[p] = [];
            _lastHitWeapon[p] = -1;
        }
        for (int p = 0; p < setup.PlayerCount; p++)
        {
            _active[p] = true;
            CharacterDef? character = null;
            if (p < setup.PlayerCharacters.Length && !string.IsNullOrEmpty(setup.PlayerCharacters[p]))
            {
                if (!content.HasCharacter(setup.PlayerCharacters[p])) throw new ArgumentException($"unknown character '{setup.PlayerCharacters[p]}' for slot {p}", nameof(setup));
                character = content.Character(setup.PlayerCharacters[p]);
                _character[p] = content.CharacterIndex(character.Id);
                AddModifiers(p, character.Modifiers); // plain ones in order; "when" ones (Sightline) to the conditional list
                _mechanic[p] = content.CharacterMechanic(_character[p]);
                if (character.ElementFill != null)
                {
                    _fills[p].Add(new FillSource(character.Id, character.ElementFill, null)); // rank 1: the character (§3.3)
                    RebuildFills(p);
                }
                _mechState[p] = Characters.MechanicState.Fresh;
                _itemEffects[p].AddRange(content.CharacterEffects(character.Id));
            }
            _weaponSlots[p] = character?.WeaponSlots ?? setup.WeaponSlots;
            string[] start = p < setup.PlayerLoadouts.Length && setup.PlayerLoadouts[p].Length > 0 ? setup.PlayerLoadouts[p]
                : p < setup.PlayerWeapons.Length && !string.IsNullOrEmpty(setup.PlayerWeapons[p]) ? [setup.PlayerWeapons[p]]
                : character?.StartingWeapons ?? throw new ArgumentException($"slot {p} has no starting weapon and no character", nameof(setup));
            if (start.Length > _weaponSlots[p])
                throw new ArgumentException($"slot {p} starts with {start.Length} weapons but has {_weaponSlots[p]} weapon slots", nameof(setup));
            foreach (string w in start)
            {
                if (!content.HasWeapon(w)) throw new ArgumentException($"unknown weapon '{w}' for slot {p}", nameof(setup));
                if (WhyCannotHold(p, w) is string why) throw new ArgumentException(why, nameof(setup));
                _loadout[p].Add(new WeaponSlot { Weapon = content.WeaponIndex(w), AimX = 0f, AimY = 1f, Tier = 1, LockTarget = -1, PartLock = -1 });
            }
            RefreshCountModifiers(p); // bonuses for holding a weapon
            (float sx, float sy) = _arena.Resolve(_arena.PlayerSpawn(p).X, _arena.PlayerSpawn(p).Y, PlayerRadius);
            _x[p] = _prevX[p] = sx;
            _y[p] = _prevY[p] = sy;
            if (p < setup.PlayerItems.Length)
                foreach (string itemId in setup.PlayerItems[p]) GiveItem(p, itemId);
            _hp[p] = MaxHp(p);
            _aimY[p] = 1f;
            _faceY[p] = 1f;
            _aimIdle[p] = int.MaxValue / 2; // never aimed yet: no grace
        }
        foreach (EnemySpawn spawn in setup.Enemies) SpawnEnemy(spawn.Enemy, spawn.X, spawn.Y);
        if (setup.Wave != null)
        {
            if (!content.HasWave(setup.Wave)) throw new ArgumentException($"unknown wave '{setup.Wave}'", nameof(setup));
            _wave = content.Wave(setup.Wave);
            _waveResult = new ObjectiveResult(ObjectiveStatus.Running, _wave.Def.Display);
            PlaceArenaFeatures(); // the arena's static features (N1 Issue 6)
        }
        if (setup.Run != null) StartRun(content.Run(setup.Run));
    }

    /// <summary>Cells at least as big as the largest reach (enemy-enemy or projectile-enemy), so a 3x3 query finds every overlap.</summary>
    private SpatialGrid NewGrid(ArenaLayout a) =>
        new(-a.HalfWidth, -a.HalfDepth, a.Width, a.Depth, MathF.Max(1f, MathF.Max(2f * _maxEnemyRadius, _maxEnemyRadius + ProjectileRadius)));

    /// <summary>
    /// Switch arenas between waves (M3 Issue 17): new layout, flow field and grid; every player stands on the new arena's
    /// spawns. Called at wave start, after the objective state (doors) is reset, with the arena empty.
    /// </summary>
    private void UseArena(string? arenaId)
    {
        if (_fixedArena || arenaId == null || arenaId == _arenaId) return;
        _arenaId = arenaId;
        _arena = ArenaLayout.From(_content.Arena(arenaId));
        _flow = new FlowField(_arena);
        _grid = NewGrid(_arena);
        _enemyFlow = _objFlow = null; // the bots' fields were built on the old arena
        _deployables.Clear(k => k.Behaviour.KeptBetweenWaves); // drones re-form at their owners on the new arena
        ClearAppliedWalls();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p]) continue;
            (float sx, float sy) = _arena.Resolve(_arena.PlayerSpawn(p).X, _arena.PlayerSpawn(p).Y, PlayerRadius);
            _x[p] = _prevX[p] = sx;
            _y[p] = _prevY[p] = sy;
        }
    }

    /// <summary>Damage a breakable piece of cover; a break unblocks its cells for pathing (bodies walk through rubble).</summary>
    private void DamageCover(int i, float damage)
    {
        if (!_arena.DamageBreakable(i, damage)) return;
        _flow.SetDynamic(_flow.Grow(_arena.Breakable(i)), false);
        _enemyFlow = _objFlow = null;
        Rect r = _arena.Breakable(i);
        RaiseCue(_cueCoverBroke, -1, -1, (r.MinX + r.MaxX) * 0.5f, (r.MinY + r.MaxY) * 0.5f, 0f);
    }

    /// <summary>
    /// A <see cref="SimEventType.Cue"/> event (N1 Issue 5): <paramref name="cue"/> indexes <c>ContentSet.Cues</c> (-1 = none,
    /// nothing is raised). Events are presentation only: never hashed, never read back by the sim.
    /// </summary>
    internal void RaiseCue(int cue, int owner, int subject, float x, float y, float value)
    {
        if (cue >= 0) _events.Add(new SimEvent(SimEventType.Cue, owner, subject, x, y, value, Flags: cue));
    }

    /// <summary>A new wave: every piece of cover is back (and blocks again).</summary>
    private void RestoreCover()
    {
        for (int i = 0; i < _arena.BreakableCount; i++)
            if (!_arena.BreakableUp(i)) _flow.SetDynamic(_flow.Grow(_arena.Breakable(i)), true);
        _arena.RestoreBreakables();
        _enemyFlow = _objFlow = null;
    }

    /// <summary>The arena now in play (null = the open floor).</summary>
    public string? ArenaId => _arenaId;

    /// <summary>The wave, or null when the setup has none.</summary>
    public WaveView? Wave => _wave == null ? null
        : new WaveView(_wave.Def.Id, _wave.Type.Id, _waveResult.Status, _waveResult.Text, _waveTicks, _waveKills, _waveSpawned, _waveResult.Progress, _waveResult.Sync);

    /// <summary>God mode (debug console). Players take no damage yet in M0; the combat world (M1) respects this flag.</summary>
    public bool IsGod(int slot) => _god[slot];

    public void SetGodMode(int slot, bool on) => _god[slot] = on && _active[slot];

    /// <summary>Add a weapon to a player's first free slot (debug console; the shop does this in M2). False when the loadout is full.</summary>
    public bool AddWeapon(int slot, string weaponId, int tier = 1)
    {
        if (!_active[slot]) throw new ArgumentException($"slot {slot} is not active", nameof(slot));
        if (_loadout[slot].Count >= _weaponSlots[slot] || WhyCannotHold(slot, weaponId) != null) return false;
        _loadout[slot].Add(new WeaponSlot { Weapon = _content.WeaponIndex(weaponId), AimX = 0f, AimY = 1f, Tier = Math.Clamp(tier, 1, 4), LockTarget = -1, PartLock = -1 });
        RefreshCountModifiers(slot);
        return true;
    }

    /// <summary>Remove the weapon at <paramref name="index"/> (0-based). False if there is none.</summary>
    public bool RemoveWeapon(int slot, int index)
    {
        if (index < 0 || index >= _loadout[slot].Count) return false;
        _loadout[slot].RemoveAt(index);
        RefreshCountModifiers(slot);
        return true;
    }

    /// <summary>How many weapons a player holds.</summary>
    public int WeaponCount(int slot) => _loadout[slot].Count;

    /// <summary>One of a player's weapons (index 0-based, in slot order).</summary>
    public WeaponSlot WeaponAt(int slot, int index) => _loadout[slot][index];

    /// <summary>A player's weapon slots (the character's, else the setup's).</summary>
    public int WeaponSlotCount(int slot) => _weaponSlots[slot];

    /// <summary>The player's character, or null when the slot plays base stats.</summary>
    public CharacterDef? Character(int slot) => _character[slot] >= 0 ? _content.CharacterList[_character[slot]] : null;

    /// <summary>
    /// Why a player can't hold a weapon (restriction rule, interactions.md §5.2: any weapon carrying a banned tag), or null
    /// when they can. Character rules read tags only.
    /// </summary>
    public string? WhyCannotHold(int slot, string weaponId)
    {
        if (Character(slot) is not CharacterDef c || c.CannotUse.Length + c.OnlyUse.Length == 0) return null;
        static string Word(string tag) => tag[(tag.IndexOf(':') + 1)..];
        string[] tags = _content.Weapon(weaponId).Tags;
        foreach (string tag in tags)
            if (Array.IndexOf(c.CannotUse, tag) >= 0) return $"{c.Display} can't use {Word(tag)} weapons";
        if (c.OnlyUse.Length > 0 && !Array.Exists(tags, t => Array.IndexOf(c.OnlyUse, t) >= 0)) return $"{c.Display} uses only {Word(c.OnlyUse[0])} weapons";
        return null;
    }

    /// <summary>The player's character mechanic as the HUD shows it (gauge, warning, active), or null.</summary>
    public Characters.MechanicView? MechanicView(int slot) =>
        _mechanic[slot] is { } m ? m.Mechanic.View(m.Params, _mechState[slot]) : null;

    /// <summary>The attack-speed pool for one weapon: the stat plus mechanic bonuses (heat), clamped to the stat's range.</summary>
    public float AttackSpeed(int slot, int weaponIndex)
    {
        StatDef? atk = _content.Stats.ByRole(StatRole.AttackSpeed);
        if (atk == null) return 0f;
        float v = PlayerStat(slot, atk, weaponIndex).Value;
        if (_mechanic[slot] is { } m) v = Math.Clamp(v + m.Mechanic.AttackSpeedBonus(m.Params, _mechState[slot]), atk.Min, atk.Max);
        return v;
    }

    private bool WeaponsStopped(int slot) => _mechanic[slot] is { } m && m.Mechanic.WeaponsStopped(m.Params, _mechState[slot]);

    /// <summary>A weapon cycle happened (a fired shot, or a continuous cycle that hit): mechanics that count cycles see it.</summary>
    private void WeaponCycle(int slot, int weaponIndex)
    {
        if (_mechanic[slot] is not { } m) return;
        _mechanicRunner.Slot = slot;
        m.Mechanic.OnCycle(m.Params, ref _mechState[slot], _content.WeaponList[weaponIndex].Stats.AttacksPerSecond, _mechanicRunner);
    }

    private void TickMechanics()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || _mechanic[p] is not { } m) continue;
            _mechanicRunner.Slot = p;
            m.Mechanic.Tick(m.Params, ref _mechState[p], _mechanicRunner);
        }
    }

    /// <summary>Test hook: set a mechanic's gauge (heat) directly.</summary>
    public void SetMechanicGaugeForTest(int slot, float gauge) => _mechState[slot].Gauge = gauge;

    private sealed class MechanicRunner(World world) : Characters.ICharacterMechanicContext
    {
        public int Slot { get; set; }
        public int Tick => world.Tick;
        public bool IsDashing => world._dashLeft[Slot] > 0;
        public void Signal(Characters.MechanicSignal signal)
        {
            world._events.Add(new SimEvent(SimEventType.Mechanic, Slot, -1, world._x[Slot], world._y[Slot], (float)signal));
            if (signal == Characters.MechanicSignal.ActiveStart) // a self-disable starts (the vent): Discharge Coil
                world._queue.RaiseRoot(new EffectEvent(EngineTags.OnSelfDisable, 0, Slot, -1, -1, world._x[Slot], world._y[Slot], 0f, 1f));
        }
    }

    /// <summary>How the last damage instance on a player resolved (§5.10 order), or null. The overlay shows it.</summary>
    public PlayerDamageTaken? LastTaken(int slot) => _lastTaken[slot];

    public WorldSetup Setup { get; }
    public RngStreams Rng { get; }
    public int Tick { get; private set; }
    public ContentSet Content => _content;

    /// <summary>The arena: bounds, obstacles, spawns.</summary>
    public ArenaLayout Arena => _arena;

    /// <summary>The enemy flow field (debug views, dynamic obstacles).</summary>
    public FlowField Flow => _flow;

    /// <summary>
    /// Direction from a point toward the nearest enemy, around walls (bots use it). Built on demand from the current
    /// state at most every few ticks; derived data, not part of the hash. (0, 0) when no enemy is reachable.
    /// </summary>
    public (float X, float Y) PathToNearestEnemy(float x, float y)
    {
        int bucket = Tick / FlowRebuildTicks;
        if (_enemyFlow == null || _enemyFlowTick != bucket)
        {
            _enemyFlow ??= new FlowField(_arena, clearance: PlayerRadius * 0.8f);
            var points = new (float X, float Y)[_enemies.Count];
            for (int i = 0; i < points.Length; i++) points[i] = (_enemies[i].X, _enemies[i].Y);
            _enemyFlow.Build(points);
            _enemyFlowTick = bucket;
        }
        return _enemyFlow.Direction(x, y);
    }

    private FlowField? _objFlow;
    private int _objFlowTick = -1;

    /// <summary>
    /// Bots (M3 Issue 17): the direction toward the nearest objective target (vents, lit terminals) around walls and doors,
    /// or (0, 0) when there is none. Read-only for the sim (bot fields aren't hashed).
    /// </summary>
    public (float X, float Y) PathToNearestObjectiveTarget(float x, float y)
    {
        bool any = false;
        foreach (EnemyState e in _enemies)
            if (!e.Dead && !ShellShut(e) && _content.EnemyList[e.Def].ObjectiveTarget) { any = true; break; }
        if (!any) return (0f, 0f);
        int bucket = Tick / FlowRebuildTicks;
        if (_objFlow == null || _objFlowTick != bucket)
        {
            var points = new List<(float X, float Y)>(); // only on a rebuild (every few ticks)
            foreach (EnemyState e in _enemies)
                if (!e.Dead && !ShellShut(e) && _content.EnemyList[e.Def].ObjectiveTarget) points.Add((e.X, e.Y));
            _objFlow ??= new FlowField(_arena, clearance: PlayerRadius * 0.8f);
            _objFlow.Build(points.ToArray());
            _objFlowTick = bucket;
        }
        return _objFlow.Direction(x, y);
    }

    /// <summary>
    /// Write the text of each hit's damage breakdown (the F3 overlay, proc logs, tests). Off in play: the numbers are
    /// identical, only the per-hit strings are skipped (perf review). Not sim state.
    /// </summary>
    public bool ExplainHits { get; set; } = true;

    /// <summary>Test switch: resolve projectile hits by checking every enemy instead of the grid. Same results, slower.</summary>
    public bool BruteForceCollisions { get; set; }

    /// <summary>Events from the last <see cref="Step"/>.</summary>
    public IReadOnlyList<SimEvent> Events => _events;

    public ReadOnlySpan<EnemyState> Enemies => CollectionsMarshal.AsSpan(_enemies);
    public ReadOnlySpan<ProjectileState> Projectiles => CollectionsMarshal.AsSpan(_projectiles);

    /// <summary>The deferred effect queue (pending events, carry-over and drop counters for debug views).</summary>
    public EffectQueue EffectQueue => _queue;

    /// <summary>The proc-chain log. Set <c>ProcLog.Enabled</c> to record.</summary>
    public ProcLog ProcLog { get; } = new();

    /// <summary>The camera rules the sim enforces (framing and the hard wall).</summary>
    public CameraRules Camera => _camera;

    public bool IsActive(int slot) => _active[slot];

    /// <summary>A player at 0 HP (M5 adds revives). Out players don't move or fire, but still get kill credit for their DoTs.</summary>
    public bool IsOut(int slot) => _out[slot];

    public (float X, float Y) Position(int slot) => (_x[slot], _y[slot]);
    public (float X, float Y) PreviousPosition(int slot) => (_prevX[slot], _prevY[slot]);
    /// <summary>The content ID of one of a player's weapons (default: the first), or "" if the slot is empty.</summary>
    public string WeaponId(int slot, int index = 0) =>
        index < _loadout[slot].Count ? _content.WeaponList[_loadout[slot][index].Weapon].Id : "";

    /// <summary>The weapon of this player's most recent hit, or "".</summary>
    public string LastHitWeapon(int slot) => _lastHitWeapon[slot] >= 0 ? _content.WeaponList[_lastHitWeapon[slot]].Id : "";

    private IReadOnlyCollection<string> WeaponTags(int slot, int index) =>
        index >= 0 && index < _loadout[slot].Count ? EffectiveTags(slot, _loadout[slot][index].Weapon) : [];

    /// <summary>
    /// A weapon's tags as this player holds it: its own tags, plus the character's element fill when the weapon has no
    /// element (progression.md §3.3, rank 1). Modifier filters, element statuses, deployables and colors all read these.
    /// </summary>
    public string[] EffectiveTags(int slot, int weaponIndex) =>
        _filledTags[slot] is string[][] filled ? filled[weaponIndex] : _content.WeaponList[weaponIndex].Tags;

    /// <summary>The element a weapon carries for this player (native, else the fill), or null.</summary>
    public ElementDef? WeaponElement(int slot, int weaponIndex)
    {
        if (_content.WeaponList[weaponIndex].HitElement is string he) return _content.ElementForTag(he);
        foreach (string tag in EffectiveTags(slot, weaponIndex))
            if (_content.ElementForTag(tag) is ElementDef e) return e;
        return null;
    }

    private readonly string[][]?[] _filledTags = new string[][]?[SimConstants.MaxPlayers];

    public string EnemyDefId(int defIndex) => _content.EnemyList[defIndex].Id;

    /// <summary>The frame the camera should show now: it fits every player, from closest zoom to max zoom-out.</summary>
    public CameraFrame CameraTarget
    {
        get
        {
            // Boss waves: a fixed arena-fit frame. Waves: the players, never less than the arena share, plus the
            // objectives this wave type frames when they fit (Hunt targets, the open Escape pad).
            if (_wave != null && _wave.Type.CameraArenaFit) return _camera.FitArea(_arena.Width, _arena.Depth);
            float floor = _wave != null ? _camera.SizeForShare(_arena.Width, _arena.Depth, _content.Camera.MinArenaShare) : 0f;
            if (_wave == null || !_wave.Type.CameraFramesObjectives) return _camera.Frame(PlayerPositions(), floor, []);
            Span<(float X, float Y)> extras = stackalloc (float X, float Y)[8];
            int n = 0;
            foreach (int id in _marked)
                if (n < extras.Length && _enemyIndexById.TryGetValue(id, out int k) && !_enemies[k].Dead) extras[n++] = (_enemies[k].X, _enemies[k].Y);
            foreach (Encounters.ObjectiveZone z in _objZones)
                if (n < extras.Length && z.Goal && z.Fill >= 1f) extras[n++] = (z.X, z.Y); // an open pad
            return _camera.Frame(PlayerPositions(), floor, extras[..n]);
        }
    }

    /// <summary>The damage breakdown of this player's most recent hit (debug overlay), or null.</summary>
    public DamageResult? LastHit(int slot) => _lastHit[slot];

    /// <summary>A stat's value for a player, in the context of one of their weapons (default: the first), so weapon-filtered modifiers show.</summary>
    public StatValue PlayerStat(int slot, StatDef stat, int weaponIndex = 0)
    {
        IReadOnlyCollection<string> tags = WeaponTags(slot, weaponIndex);
        int version = _modifiers[slot].Version;
        ref KnownStat known = ref CollectionsMarshal.GetValueRefOrAddDefault(_knownStats[slot], (stat, weaponIndex), out _);
        if (known.Version != version || !ReferenceEquals(known.Tags, tags))
            known = new KnownStat(version, tags, StatEvaluator.Evaluate(stat, _modifiers[slot], tags));
        return known.Value;
    }

    /// <summary><see cref="PlayerStat"/> worked out again from the modifiers, for the test that kept values are current.</summary>
    internal StatValue PlayerStatNow(int slot, StatDef stat, int weaponIndex = 0) =>
        StatEvaluator.Evaluate(stat, _modifiers[slot], WeaponTags(slot, weaponIndex));

    /// <summary>A stat worked out earlier: good while the player's modifiers and the weapon's tags are the same ones. A value
    /// kept only for speed: it is never hashed or saved.</summary>
    private readonly record struct KnownStat(int Version, IReadOnlyCollection<string>? Tags, StatValue Value);

    /// <summary>Stat definitions are compared by reference: a record's own equality reads every field.</summary>
    private sealed class StatKeyComparer : IEqualityComparer<(StatDef Stat, int Weapon)>
    {
        public static readonly StatKeyComparer Instance = new();
        public bool Equals((StatDef Stat, int Weapon) a, (StatDef Stat, int Weapon) b) => a.Weapon == b.Weapon && ReferenceEquals(a.Stat, b.Stat);
        public int GetHashCode((StatDef Stat, int Weapon) k) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(k.Stat) * 31 + k.Weapon;
    }

    private readonly Dictionary<(StatDef Stat, int Weapon), KnownStat>[] _knownStats =
        [new(StatKeyComparer.Instance), new(StatKeyComparer.Instance), new(StatKeyComparer.Instance), new(StatKeyComparer.Instance)];

    /// <summary>The damage stat's modifiers for one of a player's weapons, split as the damage formula uses them.</summary>
    public (float Flat, float Increased, float More) DamageModifiers(int slot, int weaponIndex = 0) =>
        DamageFormula.DamageModifiers(_content.Stats, _modifiers[slot], WeaponTags(slot, weaponIndex));

    /// <summary>Give an item: its modifiers and effects apply to the player from now on. (Shop and debug console use this.)</summary>
    public void GiveItem(int slot, string itemId)
    {
        ItemDef item = _content.Item(itemId);
        float maxBefore = MaxHp(slot);
        _ownedItems[slot].Add(item.Id);
        AddModifiers(slot, item.Modifiers);
        _itemEffects[slot].AddRange(_content.ItemEffects(itemId));
        RefreshCountModifiers(slot);
        // A purchase that raises max HP raises current HP by the same amount (riot-vest.md; BUG-0004).
        float gain = MaxHp(slot) - maxBefore;
        if (gain > 0f && _active[slot] && !_out[slot]) _hp[slot] = MathF.Min(MaxHp(slot), _hp[slot] + gain);
    }

    /// <summary>Mark a player out (or back in) at once, outside the rules (tests). At 2P+ an out body is a revive marker;
    /// back in skips the channel and spends nothing.</summary>
    public void SetPlayerOut(int slot, bool isOut)
    {
        _out[slot] = isOut && _active[slot];
        if (!_out[slot] && _active[slot] && _hp[slot] <= 0f) _hp[slot] = MaxHp(slot); // brought back (debug)
    }

    /// <summary>A down as the rules make one (console <c>out</c>, M5 Issue 2): HP 0, the out event, auras drop, and the
    /// solo second wind or the 2P+ revive marker starts.</summary>
    public void ForceOut(int slot)
    {
        if (!_active[slot] || _out[slot]) return;
        _hp[slot] = 0f;
        _out[slot] = true;
        _events.Add(new SimEvent(SimEventType.PlayerOut, slot, -1, _x[slot], _y[slot], 0f));
        OnPlayerOut(slot);
    }

    /// <summary>The player's aim state this tick (aimed weapons).</summary>
    public AimState Aim(int slot) => _aim[slot];

    /// <summary>The player's last aim direction (unit vector).</summary>
    public (float X, float Y) AimDirection(int slot) => (_aimX[slot], _aimY[slot]);

    /// <summary>True while a player is dashing.</summary>
    public bool IsDashing(int slot) => _dashLeft[slot] > 0;

    /// <summary>Ticks of hit invulnerability left (dash i-frames).</summary>
    public int IFrames(int slot) => _iframes[slot];

    /// <summary>Ticks until the dash is ready again (0 = ready).</summary>
    public int DashCooldown(int slot) => _dashCooldown[slot];

    /// <summary>The dash cooldown in ticks after the dash-cooldown-reduction stat.</summary>
    public int DashCooldownTicks(int slot)
    {
        StatDef? cdr = _content.Stats.ByRole(StatRole.DashCooldownReduction);
        float reduction = cdr != null ? PlayerStat(slot, cdr).Value : 0f;
        return Math.Max(1, (int)MathF.Round(_content.Combat.DashCooldownSeconds * SimConstants.TickRate * (1f - reduction)));
    }

    /// <summary>Every deployable (lobs in flight, mines, drones, add-on kinds), by kind (<see cref="ContentSet.DeployableKinds"/>).</summary>
    public DeployableStore Deployables => _deployables;

    /// <summary>The deployables of one kind (<c>deployable/…</c>); empty for an unknown kind.</summary>
    public ReadOnlySpan<DeployableState> DeployablesOf(string kindId)
    {
        int k = _content.DeployableIndex(kindId);
        return k >= 0 ? _deployables.Of(k) : [];
    }

    /// <summary>Presentation points weapons reported this tick (orbiting saws).</summary>
    public IReadOnlyList<(int Owner, int Weapon, float X, float Y)> WeaponMarkers => _markers;

    /// <summary>Enemy telegraphs being shown (rendering, tests).</summary>
    public ReadOnlySpan<TelegraphState> Telegraphs => CollectionsMarshal.AsSpan(_telegraphs);

    /// <summary>Enemy bullets in flight.</summary>
    public ReadOnlySpan<EnemyBulletState> EnemyBullets => CollectionsMarshal.AsSpan(_enemyBullets);

    /// <summary>Ground zones (hostile and friendly), for rendering and tests.</summary>
    public ReadOnlySpan<ZoneState> Zones => CollectionsMarshal.AsSpan(_zones);

    /// <summary>Add a rectangular zone (debug console, hazards). Returns its id.</summary>
    public int AddZone(bool hostile, float x, float y, float halfWidth, float halfDepth, float damage, int ticks = -1, int owner = -1, int weapon = -1, int status = -1, float slow = 0f) =>
        AddZone(new ZoneState { Hostile = hostile, X = x, Y = y, HalfWidth = halfWidth, HalfDepth = halfDepth, Damage = damage, RemainingTicks = ticks, Owner = owner, Weapon = weapon, Status = status, Slow = slow });

    /// <summary>Add a circular zone. Returns its id.</summary>
    public int AddCircleZone(bool hostile, float x, float y, float radius, float damage, int ticks = -1, int owner = -1, int weapon = -1, int status = -1, float slow = 0f) =>
        AddZone(new ZoneState { Hostile = hostile, X = x, Y = y, Radius = radius, Damage = damage, RemainingTicks = ticks, Owner = owner, Weapon = weapon, Status = status, Slow = slow });

    /// <summary>A pool an enemy's lob leaves: hostile, and all of them share one damage timer per player.</summary>
    internal void AddEnemyPool(float x, float y, float radius, int ticks, float damage) =>
        AddZone(new ZoneState { Hostile = true, X = x, Y = y, Radius = radius, Damage = damage, RemainingTicks = ticks, Owner = -1, Weapon = -1, Status = -1, Copy = EnemyPoolCopy });

    /// <summary>Push the enemy at an index (tests).</summary>
    internal void PushEnemyAt(int index, float fromX, float fromY, float distance) =>
        PushEnemy(ref CollectionsMarshal.AsSpan(_enemies)[index], fromX, fromY, distance);

    private int AddZone(ZoneState z)
    {
        z.Id = _nextZoneId++;
        if (z.IntervalTicks <= 0) z.IntervalTicks = _content.Combat.ZoneIntervalTicks;
        _zones.Add(z);
        return z.Id;
    }

    /// <summary>A player's current HP.</summary>
    public float Hp(int slot) => _hp[slot];

    /// <summary>The way a player last walked (a dash without a stick goes there).</summary>
    public (float X, float Y) Facing(int slot) => (_faceX[slot], _faceY[slot]);

    /// <summary>A player's max HP (the role:MaxHp stat; 100 if no pack defines one).</summary>
    public float MaxHp(int slot)
    {
        StatDef? stat = _content.Stats.ByRole(StatRole.MaxHp);
        return stat != null ? MathF.Max(1f, PlayerStat(slot, stat).Value) : 100f;
    }

    /// <summary>The unit direction from a player toward what hurt them, or (0, 0) when nothing has a place (a hazard underfoot).</summary>
    private (float X, float Y) HurtDirection(int slot, int sourceEnemyId, (float X, float Y)? from)
    {
        if (from == null && sourceEnemyId >= 0 && FindEnemy(sourceEnemyId) is EnemyState e) from = (e.X, e.Y);
        if (from is not (float fx, float fy)) return (0f, 0f);
        float dx = fx - _x[slot], dy = fy - _y[slot], d = SimMath.Sqrt(dx * dx + dy * dy);
        return d > 1e-3f ? (dx / d, dy / d) : (0f, 0f);
    }

    /// <summary>
    /// Damage a player (enemy attacks, hazards, tests). Armor and dodge apply, god mode takes nothing. At 0 HP the player
    /// is out. Returns the damage dealt. <paramref name="from"/> is where it came from, for the hurt event's direction only
    /// (default: the source enemy's position; neither = no direction, e.g. standing in fire).
    /// </summary>
    public float DamagePlayer(int slot, float amount, int sourceEnemyId = -1, DamageKind kind = DamageKind.Hit, bool targeted = false, (float X, float Y)? from = null)
    {
        if (!_active[slot] || _out[slot] || amount <= 0f) return 0f;
        if (IsInvulnerable(slot) || _exited[slot]) return 0f; // just back from a second wind, or on the exit pad: nothing hurts
        if (kind == DamageKind.Hit && _iframes[slot] > 0) return 0f; // 1. dash i-frames ignore hits, never zones
        float dealt = 0f;
        StatDef? dodge = _content.Stats.ByRole(StatRole.Dodge), armor = _content.Stats.ByRole(StatRole.Armor);
        float dodgeChance = dodge != null ? PlayerStat(slot, dodge).Value : 0f;
        bool dodged = dodgeChance > 0f && Rng.System(RngSystem.Combat).NextFloat() < dodgeChance; // 2. dodge, outside the clamp
        if (!_god[slot] && !dodged)
        {
            // 3. armor, 4. Threat DR (targeted attacks by an enemy targeting this player), 5. combined clamp, 6. min 1.
            float rA = 1f - DamageFormula.ArmorFactor(_content.Stats, armor != null ? PlayerStat(slot, armor).Value : 0f);
            float rT = targeted && TargetsPlayer(sourceEnemyId, slot) ? ThreatReduction(slot) : 0f;
            float rD = Math.Clamp(RoleStat(slot, StatRole.DamageReduction), 0f, 0.9f); // auras (Taunt Gland)
            float total = MathF.Min(_content.Combat.PlayerDrCap, 1f - (1f - rA) * (1f - rT) * (1f - rD));
            float raw = MathF.Max(MathF.Min(1f, amount), amount * (1f - total));
            dealt = MathF.Min(raw, _hp[slot]); // report HP actually lost, not overkill
            _hp[slot] -= dealt;
            _lastTaken[slot] = new PlayerDamageTaken(amount, rA, rT, total, dealt, sourceEnemyId, targeted);
            if (dealt > 0f) _queue.RaiseRoot(new EffectEvent(EngineTags.OnHurt, 0, slot, -1, sourceEnemyId, _x[slot], _y[slot], dealt, 1f));
            if (dealt > 0f) _hurtAt[slot] = Tick; // Second Heart
            if (dealt > 0f) _hurtSinceRevive[slot] = true; // a landed hit pauses the revive this player channels (Q-151)
        }
        (float hx, float hy) = HurtDirection(slot, sourceEnemyId, from);
        _events.Add(new SimEvent(SimEventType.PlayerHurt, slot, sourceEnemyId, _x[slot], _y[slot], dealt, DX: hx, DY: hy));
        if (_hp[slot] <= 0f && !LinkSaves(slot))
        {
            _hp[slot] = 0f;
            _out[slot] = true;
            _events.Add(new SimEvent(SimEventType.PlayerOut, slot, sourceEnemyId, _x[slot], _y[slot], 0f));
            OnPlayerOut(slot); // solo: a revive charge triggers the second wind
            if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(slot)} is out (enemy#{sourceEnemyId})"));
        }
        return dealt;
    }

    /// <summary>Threat DR (characters.md): min(max, per point × Threat), where 1 Threat point = +100% Threat.</summary>
    public float ThreatReduction(int slot) =>
        Math.Clamp(_content.Combat.ThreatDrPerPoint * Threat(slot), 0f, _content.Combat.ThreatDrMax);

    /// <summary>A player's Threat stat (0 = base). Enemies score targets by distance ÷ (1 + Threat).</summary>
    public float Threat(int slot) => _content.Stats.ByRole(StatRole.Threat) is StatDef t ? PlayerStat(slot, t).Value : 0f;

    /// <summary>True when the enemy currently targets this player (an enemy that is gone counts as still aiming at whoever it shot).</summary>
    private bool TargetsPlayer(int enemyId, int slot) =>
        enemyId >= 0 && (FindEnemy(enemyId) is not EnemyState e || e.Target == slot);

    /// <summary>The player an enemy targets (-1 = none), for tests and the overlay.</summary>
    public int EnemyTarget(int enemyId) => FindEnemy(enemyId)?.Target ?? -1;

    /// <summary>Re-pick an enemy's target: on its staggered tick, or when the current one is gone. Lowest distance ÷ (1 + Threat) wins.</summary>
    private void Retarget(ref EnemyState e)
    {
        int every = Math.Max(1, _content.Combat.TargetRepickTicks);
        bool valid = e.Target >= 0 && _active[e.Target] && !_out[e.Target];
        if (valid && (Tick + e.Id) % every != 0) return;
        int best = -1;
        float bestScore = float.MaxValue;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p]) continue;
            float dx = _x[p] - e.X, dy = _y[p] - e.Y;
            float score = SimMath.Sqrt(dx * dx + dy * dy) / (1f + MathF.Max(0f, Threat(p)));
            if (score < bestScore)
            {
                bestScore = score;
                best = p;
            }
        }
        e.Target = best;
    }

    /// <summary>Teleport a player (debug console, tests). The arena bounds still apply; the camera wall applies from the next move.</summary>
    public void SetPlayerPosition(int slot, float x, float y)
    {
        (x, y) = _arena.Resolve(x, y, PlayerRadius);
        _x[slot] = _prevX[slot] = x;
        _y[slot] = _prevY[slot] = y;
    }

    /// <summary>Spawn an elite with a given trait (<c>elite-trait/…</c>). Throws when the trait can't go on this archetype.</summary>
    public int SpawnElite(string enemyId, string traitId, float x, float y)
    {
        int trait = _content.EliteTraitIndex(traitId);
        if (trait < 0) throw new ArgumentException($"unknown elite trait '{traitId}'", nameof(traitId));
        if (!TraitAllowed(_content.EliteTraits[trait], _content.Enemy(enemyId)))
            throw new ArgumentException($"{traitId} can't go on {enemyId}", nameof(traitId));
        return SpawnEnemy(enemyId, x, y, trait);
    }

    /// <summary>
    /// Roll an elite trait for an archetype on the EliteTraits stream (one trait; invalid rolls reroll). Null when no
    /// trait fits. Waves call this for their elite spawns.
    /// </summary>
    public string? RollEliteTrait(string enemyId)
    {
        EnemyDef def = _content.Enemy(enemyId);
        var allowed = new List<int>();
        for (int i = 0; i < _content.EliteTraits.Count; i++)
            if (OnThisStep(_content.EliteTraits[i]) && TraitAllowed(_content.EliteTraits[i], def) && TraitInBiome(_content.EliteTraits[i])) allowed.Add(i);
        if (allowed.Count == 0) return null;
        return _content.EliteTraits[allowed[Rng.System(RngSystem.EliteTraits).NextInt(allowed.Count)]].Id;
    }

    /// <summary>Single traits or pairs, by the step's <c>eliteTraits</c>; a trait (or both of a pair) may only come from a step on.</summary>
    private bool OnThisStep(EliteTraitDef t)
    {
        if (t.Parts.Length == 0) return _scaling.Difficulty.EliteTraits < 2 && (t.FromDifficulty == null || StepReached(t.FromDifficulty));
        if (_scaling.Difficulty.EliteTraits < 2) return false;
        foreach (string part in t.Parts)
            if (_content.EliteTraits[_content.EliteTraitIndex(part)].FromDifficulty is string from && !StepReached(from)) return false;
        return true;
    }

    /// <summary>A trait with <c>biomes</c> only rolls in waves of those biomes.</summary>
    private bool TraitInBiome(EliteTraitDef t) =>
        t.Biomes.Length == 0 || (_waveIndex >= 0 && _waveIndex < _slots.Count && _slots[_waveIndex].BiomeId is string b && Array.IndexOf(t.Biomes, b) >= 0);

    private static bool TraitAllowed(EliteTraitDef t, EnemyDef e) =>
        Array.IndexOf(t.ExcludeEnemies, e.Id) < 0 && (e.Variant == null || Array.IndexOf(t.ExcludeEnemies, e.Variant.Of) < 0) && !(t.RequiresMovement && e.Stats.MoveSpeed <= 0f);

    /// <summary>An enemy's body radius: the archetype's, × the elite scale for elites.</summary>
    internal float EnemyRadius(in EnemyState e) =>
        _content.EnemyList[e.Def].Stats.Radius * (e.Elite >= 0 ? _content.Combat.EliteScale : 1f);

    private string[]?[]? _eliteTags;

    /// <summary>An enemy's tags: the archetype's, plus the elite tag for elites (resists read it).</summary>
    internal string[] EnemyTags(in EnemyState e)
    {
        string[] tags = _content.EnemyList[e.Def].Tags;
        if (e.Elite < 0) return tags;
        _eliteTags ??= new string[]?[_content.EnemyList.Count];
        return _eliteTags[e.Def] ??= Array.IndexOf(tags, _content.Combat.EliteTag) >= 0 ? tags : [.. tags, _content.Combat.EliteTag];
    }

    /// <summary>The enemy's elite trait, or null.</summary>
    public EliteTraitDef? EnemyElite(int enemyId) => FindEnemy(enemyId) is EnemyState { Elite: >= 0 } e ? _content.EliteTraits[e.Elite] : null;

    /// <summary>An enemy's max HP (elites × the elite HP multiplier).</summary>
    public float EnemyMaxHp(in EnemyState e) => e.MaxHp;

    /// <summary>Spawn an enemy by content ID. Returns its id.</summary>
    public int SpawnEnemy(string enemyId, float x, float y) => SpawnEnemy(enemyId, x, y, -1);

    internal int SpawnEnemy(string enemyId, float x, float y, int elite, float hpScale = 1f)
    {
        EnemyDef def = _content.Enemy(enemyId);
        (x, y) = _arena.Resolve(x, y, def.Stats.Radius);
        int id = _nextEnemyId++;
        _enemyIndexById[id] = _enemies.Count;
        int defIndex = _content.EnemyIndex(enemyId);
        int behaviours = _content.EnemyBehaviours(defIndex).Count;
        Enemies.BehaviourState[]? states = behaviours > 0 ? new Enemies.BehaviourState[behaviours] : null;
        if (states != null) for (int b = 0; b < states.Length; b++) states[b].Telegraph = -1;
        _enemies.Add(new EnemyState { Id = id, Def = defIndex, X = x, Y = y, PrevX = x, PrevY = y, Hp = def.Stats.Hp, SinceHit = 1000, Behaviour = states, ShieldSource = -1, FreezeStatus = -1, Target = -1, Elite = elite, Cord = -1, HealTick = -1000,
                                    Pattern = _content.EnemyPattern(defIndex) is Encounters.Patterns.CompiledPattern pat ? new Encounters.Patterns.PatternState(pat) : null });
        float maxHp = def.Stats.Hp * hpScale * (elite >= 0 ? _content.Combat.EliteHpMultiplier : 1f);
        _enemies[^1] = _enemies[^1] with { Hp = maxHp, MaxHp = maxHp };
        if (!def.CountsForQuota) _children.Add(id);
        return id;
    }

    /// <summary>
    /// Spawn a projectile directly (debug scenes, bench). It hits and resolves damage like a shot from that owner and weapon.
    /// </summary>
    public void SpawnProjectile(int owner, string weaponId, float x, float y, float vx, float vy, int lifeTicks)
    {
        if (owner < 0 || owner >= SimConstants.MaxPlayers) throw new ArgumentOutOfRangeException(nameof(owner));
        _projectiles.Add(new ProjectileState
        {
            X = x, Y = y, PrevX = x, PrevY = y, VX = vx, VY = vy,
            Life = Math.Max(1, lifeTicks), Owner = owner, Weapon = _content.WeaponIndex(weaponId), LastHit = -1, Slot = -1,
        });
    }

    /// <summary>Test hook: the enemy's vulnerability pool now (statuses, capped; §5.5).</summary>
    internal float VulnerabilityOf(int enemyId) => FindEnemy(enemyId) is EnemyState e ? Vulnerability(e) : 0f;

    /// <summary>Test hook: apply a status as a root hit of <paramref name="hitDamage"/> (after step 4) would, so reactions and snapshots run.</summary>
    internal bool ApplyStatusFromHit(int enemyId, string statusId, int owner, int stacks, float hitDamage, int weapon = -1, int depth = 0)
    {
        var cause = new EffectEvent(Triggers.OnHit, depth, owner, weapon, enemyId, 0f, 0f, hitDamage, 1f);
        return ApplyStatus(enemyId, _content.StatusIndex(statusId), owner, stacks, weapon, cause);
    }

    /// <summary>Test hook: an enemy bullet with no telegraph (only tests use this; real attacks go through telegraphs).</summary>
    internal void SpawnEnemyBulletForTest(float x, float y, float vx, float vy, float damage, int life) =>
        _enemyBullets.Add(new EnemyBulletState { X = x, Y = y, PrevX = x, PrevY = y, VX = vx, VY = vy, Radius = 0.2f, Damage = damage, Life = life, EnemyId = -1, Kind = DamageKind.Hit });

    /// <summary>Kill an enemy outright (debug console, tests), credited to <paramref name="credit"/> (-1 = nobody).</summary>
    public bool KillEnemy(int enemyId, int credit = -1)
    {
        if (!_enemyIndexById.TryGetValue(enemyId, out int i)) return false;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[i];
        if (e.Dead) return false;
        Kill(ref e, credit, -1, new EffectEvent("", 0, credit, -1, e.Id, e.X, e.Y, 0f, 0f));
        return true;
    }

    /// <summary>An enemy by id, or null if it's gone.</summary>
    public EnemyState? FindEnemy(int enemyId) =>
        _enemyIndexById.TryGetValue(enemyId, out int i) && !_enemies[i].Dead ? _enemies[i] : null;

    /// <summary>Stacks of a status on an enemy (0 if none or the enemy is gone).</summary>
    public int StatusStacks(int enemyId, string statusId)
    {
        int s = _content.StatusIndex(statusId);
        return s >= 0 && FindEnemy(enemyId) is EnemyState e ? e.StatusStacks(s) : 0;
    }

    /// <summary>
    /// Apply stacks of a status to an enemy, credited to <paramref name="owner"/> and snapshotting that player's damage
    /// scaling for <paramref name="weapon"/> (-1 = the player's current weapon). Returns false if the enemy is gone.
    /// Rules (interactions.md §4.1): one slot per status; reapplying refreshes the duration and adds stacks up to the cap;
    /// at the cap only the duration refreshes, so nobody's stack is ever overwritten.
    /// </summary>
    public bool ApplyStatus(int enemyId, string statusId, int owner, int stacks = 1, int weapon = -1)
    {
        int s = _content.StatusIndex(statusId);
        if (s < 0) throw new ArgumentException($"unknown status '{statusId}'", nameof(statusId));
        return ApplyStatus(enemyId, s, owner, stacks, weapon, null);
    }

    /// <summary>Apply a status by index; <paramref name="cause"/> is the hit that applied it (status logic sees it). <paramref name="copiedDps"/>: each stack's damage, taken from another enemy's.</summary>
    private bool ApplyStatus(int enemyId, int s, int owner, int stacks, int weapon, EffectEvent? cause, bool canReact = true, float copiedDps = 0f)
    {
        if (!_enemyIndexById.TryGetValue(enemyId, out int index)) return false;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[index];
        if (e.Dead || IsObjectiveTarget(e) || Immune(e)) return false; // vents have no status slots (§11.2); a closed shell or breather takes none

        StatusDef def = _content.Statuses[s];
        // §4.8: an application that completes a pair fires that reaction instead of adding stacks.
        if (canReact && owner >= 0 && TryReact(ref e, s, owner, weapon, cause, frozenOnly: false)) return true;
        bool wasFrozen = e.FrozenTicks > 0;
        bool freezes = _content.StatusLogic(s)?.Logic.Freezes == true;
        bool wasFrosted = freezes && e.Statuses != null && IsFrosted(e, s);
        e.Statuses ??= new StatusSlot?[_content.Statuses.Count];
        StatusSlot slot = e.Statuses[s] ??= new StatusSlot(s) { TickTimer = _statusIntervalTicks[s] };
        slot.RemainingTicks = _statusDurationTicks[s];

        if (owner >= 0 && weapon < 0 && _loadout[owner].Count > 0) weapon = _loadout[owner][0].Weapon;
        IReadOnlyCollection<string> tags = weapon >= 0 && owner >= 0 ? EffectiveTags(owner, weapon) : weapon >= 0 ? _content.WeaponList[weapon].Tags : [];
        // DoT per stack: a snapshot of the applying hit (§4.6), or the flat rate when there is no hit.
        float dps = copiedDps > 0f ? copiedDps : def.DotFraction > 0f && cause is EffectEvent hit && hit.Amount > 0f
            ? def.DotFraction * hit.Amount
            : owner >= 0 ? DamageFormula.ScaleNonHit(_content.Stats, _modifiers[owner], tags, def.DamagePerSecond) : def.DamagePerSecond;
        bool damaging = def.DotFraction > 0f || def.DamagePerSecond > 0f;
        int added = 0;
        for (int k = 0; k < stacks; k++)
        {
            if (slot.StackList.Count < def.MaxStacks)
            {
                slot.StackList.Add(new StatusStack(owner, weapon, dps, _nextStackOrder++));
                added++;
                continue;
            }
            if (!damaging) break;
            // §4.7: at the cap, a strictly stronger stack replaces the weakest (oldest among equals).
            int weakest = 0;
            for (int j = 1; j < slot.StackList.Count; j++)
                if (slot.StackList[j].DamagePerSecond < slot.StackList[weakest].DamagePerSecond ||
                    (slot.StackList[j].DamagePerSecond == slot.StackList[weakest].DamagePerSecond && slot.StackList[j].Order < slot.StackList[weakest].Order))
                    weakest = j;
            if (dps <= slot.StackList[weakest].DamagePerSecond) break;
            slot.StackList[weakest] = new StatusStack(owner, weapon, dps, _nextStackOrder++);
            added++;
        }
        if (ProcLog.Enabled)
            ProcLog.Add(Tick, cause?.Depth ?? _runner.CurrentDepth, Fmt($"{PlayerName(owner)} applies {def.Id} +{added} → enemy#{enemyId} ({slot.StackList.Count}/{def.MaxStacks} stacks, {dps:0.##}/s each)"));
        if (added > 0) // presentation: impact sparks and the first-element hint (§16.3, §16.7); no rule reads it
            _events.Add(new SimEvent(SimEventType.StatusAdded, owner, enemyId, e.X, e.Y, slot.StackList.Count, weapon, Flags: s));
        if (added > 0 && _content.StatusLogic(s) is CompiledStatusLogic logic)
            _statusRunner.Run(logic, index, s, owner, weapon, cause);
        if (freezes && !wasFrosted && !e.Dead && IsFrosted(e, s)) RaiseOnFreeze(owner, weapon, e, cause); // a boss becomes Frosted
        // A freeze that starts on an enemy holding the partner element (jolt) is a Shatter too (§4.4); so is a Frosted boss.
        if (canReact && owner >= 0 && !e.Dead && (e.FrozenTicks > 0 && !wasFrozen || IsFrosted(e, s)))
            TryReact(ref e, s, owner, weapon, cause, frozenOnly: true);
        return true;
    }

    /// <summary>A boss can't freeze; at the freezing status's cap it is "Frosted" and counts as frozen for Shatter (§5.8).</summary>
    private bool IsFrosted(in EnemyState e, int status)
    {
        if (status < 0 || e.StatusStacks(status) < _content.Statuses[status].MaxStacks) return false;
        foreach (ReactionDef r in _content.Reactions)
            if (r.RequiresFrozen && r.BossTag != null && Array.IndexOf(EnemyTags(e), r.BossTag) >= 0) return true;
        return false;
    }

    private int StatusForElement(string elementTag) =>
        _content.ElementForTag(elementTag) is ElementDef el ? _content.ElementStatus(el) : -1;

    /// <summary>
    /// §4.8: among reactions between the applied status's element and a status the enemy holds, fire the first by
    /// priority that isn't on cooldown for this target. <paramref name="frozenOnly"/>: only reactions that need a frozen
    /// target (the check right after a freeze starts).
    /// </summary>
    private bool TryReact(ref EnemyState e, int applied, int owner, int weapon, EffectEvent? cause, bool frozenOnly)
    {
        string? element = _content.Statuses[applied].Element;
        if (element == null || e.Statuses == null) return false;
        IReadOnlyList<ReactionDef> reactions = _content.Reactions;
        for (int r = 0; r < reactions.Count; r++)
        {
            ReactionDef def = reactions[r];
            int side = Array.IndexOf(def.Elements, element);
            if (side < 0 || frozenOnly && !def.RequiresFrozen) continue;
            int other = StatusForElement(def.Elements[1 - side]);
            if (other < 0 || other == applied || e.StatusStacks(other) == 0) continue;
            if (def.RequiresFrozen)
            {
                int frozenStatus = StatusForElement(def.Elements[0]); // the first element is the one that must be frozen
                if (!(e.FrozenTicks > 0 || IsFrosted(e, frozenStatus))) continue;
            }
            long key = ((long)e.Id << 8) | (uint)r;
            if (_reactionCooldown.TryGetValue(key, out int until) && Tick < until) continue; // this type is cooling down here
            FireReaction(ref e, r, def, applied, other, owner, weapon, cause);
            return true;
        }
        return false;
    }

    private void FireReaction(ref EnemyState target, int index, ReactionDef r, int applied, int other, int owner, int weapon, EffectEvent? cause)
    {
        bool boss = r.BossTag != null && Array.IndexOf(EnemyTags(target), r.BossTag) >= 0;
        float cooldown = boss && r.BossCooldownSeconds > 0f ? r.BossCooldownSeconds : r.CooldownSeconds;
        _reactionCooldown[((long)target.Id << 8) | (uint)index] = Tick + (int)MathF.Round(cooldown * SimConstants.TickRate);
        int depth = (cause?.Depth ?? 0) + 1;
        float triggerDamage = ReactionBase(cause, owner, weapon); // the triggering hit after step 4, or the floor (§16.5)
        string consumed = ProcLog.Enabled ? ConsumedText(target, other) : "";
        bool allyFirst = AllyApplied(target, other, owner);
        int owners = ConsumedOwners(target, applied) | ConsumedOwners(target, other); // §16.4 ally-combo pips (presentation only)

        // Consume both statuses; consuming the freezing status thaws a frozen enemy (§4.4).
        if (target.Statuses != null)
        {
            target.Statuses[applied] = null;
            target.Statuses[other] = null;
        }
        if (target.FrozenTicks > 0 && (target.FreezeStatus == applied || target.FreezeStatus == other)) Thaw(ref target);

        var reactionEvent = new EffectEvent(Triggers.OnReaction, depth, owner, weapon, target.Id, target.X, target.Y, triggerDamage, (cause?.ProcCoefficient ?? 1f) * 0.5f, cause?.Chain,
                                            AllyFirst: allyFirst);
        _events.Add(new SimEvent(SimEventType.Reaction, owner, target.Id, target.X, target.Y, index, weapon, Flags: owners));
        float tx = target.X, ty = target.Y;
        int targetId = target.Id;

        // Damage (and spreads, stun, strip) to the target or every enemy in the radius, at most once per type per victim per cooldown.
        var victims = new List<int>();
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i].Away) continue;
            bool inside = enemies[i].Id == targetId;
            if (!inside && r.Radius > 0f)
            {
                float dx = enemies[i].X - tx, dy = enemies[i].Y - ty;
                inside = dx * dx + dy * dy <= r.Radius * r.Radius;
            }
            if (inside) victims.Add(i);
        }
        float dealtTotal = 0f;
        foreach (int i in victims)
        {
            ref EnemyState v = ref enemies[i];
            if (v.Away) continue;
            long vkey = ((long)v.Id << 8) | (uint)index;
            bool canHit = !(_reactionVictim.TryGetValue(vkey, out int vuntil) && Tick < vuntil);
            if (r.DamageFraction > 0f && triggerDamage > 0f && canHit)
            {
                _reactionVictim[vkey] = Tick + (int)MathF.Round(r.CooldownSeconds * SimConstants.TickRate);
                bool vBoss = r.BossTag != null && Array.IndexOf(EnemyTags(v), r.BossTag) >= 0;
                float dmg = r.DamageFraction * triggerDamage * (vBoss ? r.BossDamageScale : 1f)
                            * (1f + ReactionDamageBonus(owner, cause?.Aimed ?? false)) * (1f + Vulnerability(v)); // Neural 3; Brittle, mark
                dmg = AbsorbShield(ref v, dmg * DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(v)));
                v.Hp -= dmg;
                v.SinceHit = 0;
                dealtTotal += dmg;
                _events.Add(new SimEvent(SimEventType.Hit, owner, v.Id, v.X, v.Y, dmg, weapon, Flags: SimEventFlags.ReactionHit));
                if (v.Hp <= 0f)
                {
                    Kill(ref v, owner, weapon, reactionEvent); // the triggering player gets the credit
                    continue;
                }
            }
            if (r.StunSeconds > 0f)
            {
                float scale = 1f;
                foreach ((string tag, float s) in r.StunResist)
                    if (Array.IndexOf(EnemyTags(v), tag) >= 0) scale = MathF.Min(scale, s);
                int ticks = (int)MathF.Round(r.StunSeconds * scale * SimConstants.TickRate);
                if (ticks > 0) v.StunTicks = Math.Max(v.StunTicks, ticks);
            }
            if (r.StripShields)
            {
                if (v.ShieldHp > 0f) DropShield(ref v, broken: true);
                for (int j = 0; j < enemies.Length; j++) // a stripped projector's bubbles collapse
                    if (enemies[j].ShieldSource == v.Id && enemies[j].ShieldHp > 0f) DropShield(ref enemies[j], broken: true);
            }
            if (r.SpreadStatus != null && v.Id != targetId)
                ApplyStatus(v.Id, _content.StatusIndex(r.SpreadStatus), owner, r.SpreadStacks, weapon, reactionEvent, canReact: false);
        }
        if (r.SpreadStatus != null && FindEnemy(targetId) != null)
            ApplyStatus(targetId, _content.StatusIndex(r.SpreadStatus), owner, r.SpreadStacks, weapon, reactionEvent, canReact: false);

        // Armor break on the target (strongest only).
        if (r.ArmorBreak > 0f && _enemyIndexById.TryGetValue(targetId, out int ti) && !enemies[ti].Dead && r.ArmorBreak >= enemies[ti].ArmorBreak)
        {
            enemies[ti].ArmorBreak = r.ArmorBreak;
            enemies[ti].ArmorBreakTicks = (int)MathF.Round(r.ArmorBreakSeconds * SimConstants.TickRate);
        }

        // Status jumps (Conduct): nearest enemies within range, ones holding the preferred status first. No damage.
        if (r.Jumps > 0 && r.JumpStatus != null)
        {
            int prefer = r.JumpPreferStatus != null ? _content.StatusIndex(r.JumpPreferStatus) : -1;
            var picks = new List<(bool Preferred, float D2, int Id)>();
            foreach (EnemyState o in _enemies)
            {
                if (o.Away || o.Id == targetId) continue;
                float dx = o.X - tx, dy = o.Y - ty, d2 = dx * dx + dy * dy;
                if (d2 <= r.JumpRadius * r.JumpRadius) picks.Add((prefer >= 0 && o.StatusStacks(prefer) > 0, d2, o.Id));
            }
            picks.Sort((a, b) => a.Preferred != b.Preferred ? (a.Preferred ? -1 : 1) : a.D2 != b.D2 ? a.D2.CompareTo(b.D2) : a.Id.CompareTo(b.Id));
            int js = _content.StatusIndex(r.JumpStatus);
            for (int k = 0; k < Math.Min(r.Jumps, picks.Count); k++)
                ApplyStatus(picks[k].Id, js, owner, r.JumpStacks, weapon, reactionEvent, canReact: false);
        }

        // A friendly patch (Frostbite): slows and statuses enemies inside; never touches players. Oldest ends past the cap.
        if (r.Patch != null)
        {
            int ps = r.Patch.Status != null ? _content.StatusIndex(r.Patch.Status) : -1;
            int zone = AddCircleZone(hostile: false, tx, ty, r.Patch.Radius, damage: 0f, (int)MathF.Round(r.Patch.Seconds * SimConstants.TickRate), owner, -1, ps, r.Patch.Slow);
            _patches.Add((owner, zone));
            var mine = _patches.FindAll(pz => pz.Owner == owner);
            while (mine.Count > r.Patch.MaxPerPlayer)
            {
                int oldest = mine[0].Zone;
                _zones.RemoveAll(z => z.Id == oldest);
                _patches.Remove(mine[0]);
                mine.RemoveAt(0);
            }
        }

        if (ProcLog.Enabled)
            ProcLog.Add(Tick, depth, Fmt($"{PlayerName(owner)} triggers {r.Id} on enemy#{targetId} (consumed {consumed}) · trigger {PlayerName(owner)} · credit {PlayerName(owner)}{(allyFirst ? " · ally first" : "")} → {dealtTotal:0.##} dmg to {victims.Count} enemies"));
        if (cause is EffectEvent c) _queue.RaiseFollowUp(c, reactionEvent with { Depth = c.Depth });
    }

    /// <summary>
    /// interactions.md §16.5 reaction base: max(the triggering hit after step 4, <c>reactionBaseFloor</c> × the triggering
    /// weapon's tier factor) for a <b>root</b> trigger (depth 0, or no hit at all: a weaponless trigger counts as T1). A
    /// follow-up that may react (Volt 3 chain hits) keeps its raw hit. Not scaled by steps 2–4; reaction damage bonuses,
    /// boss scale and steps 6–8 apply after it, as before. Everything the reaction seeds reads this one base.
    /// </summary>
    private float ReactionBase(EffectEvent? cause, int owner, int weapon)
    {
        float hit = cause?.Amount ?? 0f;
        float floor = _content.ReactionBaseFloor;
        if (floor <= 0f || (cause is EffectEvent c && c.Depth > 0)) return hit;
        return MathF.Max(hit, floor * ReactionTierFactor(owner, cause?.Slot ?? -1, weapon));
    }

    /// <summary>
    /// The tier factor of the reaction floor: <c>combat.json</c> <c>tierDamage[tier − 1]</c> of the triggering weapon, an
    /// Evolved weapon at level E<i>n</i> uses <c>tierDamage[n]</c> (E<i>n</i> ≈ T<i>n</i>+1); no weapon = T1.
    /// </summary>
    private float ReactionTierFactor(int owner, int slot, int weapon)
    {
        float[] curve = _content.Combat.TierDamage;
        if (owner < 0 || owner >= SimConstants.MaxPlayers || weapon < 0 || curve.Length == 0) return curve.Length > 0 ? curve[0] : 1f;
        slot = LoadoutSlotOf(owner, slot, weapon);
        if (slot < 0) return curve[0];
        int tier = _loadout[owner][slot].Tier + (IsEvolved(weapon) ? 1 : 0);
        return curve[Math.Clamp(tier, 1, curve.Length) - 1];
    }

    /// <summary>The loadout slot an event's weapon sits in: the event's own slot when it still holds that weapon, else the highest copy (-1 = none).</summary>
    private int LoadoutSlotOf(int owner, int slot, int weapon)
    {
        if (owner < 0 || owner >= SimConstants.MaxPlayers || weapon < 0) return -1;
        List<WeaponSlot> loadout = _loadout[owner];
        if (slot >= 0 && slot < loadout.Count && loadout[slot].Weapon == weapon) return slot;
        slot = -1;
        for (int i = 0; i < loadout.Count; i++)
            if (loadout[i].Weapon == weapon && (slot < 0 || loadout[i].Tier > loadout[slot].Tier)) slot = i;
        return slot;
    }

    /// <summary>Bitmask (bit = player slot) of who owns the stacks of a status about to be consumed.</summary>
    private static int ConsumedOwners(in EnemyState e, int status)
    {
        if (e.Statuses?[status] is not StatusSlot slot) return 0;
        int mask = 0;
        foreach (StatusStack st in slot.StackList)
            if (st.Owner >= 0 && st.Owner < 31) mask |= 1 << st.Owner;
        return mask;
    }

    /// <summary>"An ally applied the first element": any stack of the status already on the target has another owner.</summary>
    private static bool AllyApplied(in EnemyState e, int other, int trigger)
    {
        if (e.Statuses?[other] is not StatusSlot slot) return false;
        foreach (StatusStack st in slot.StackList)
            if (st.Owner != trigger) return true;
        return false;
    }

    private string ConsumedText(in EnemyState e, int other)
    {
        if (e.Statuses?[other] is not StatusSlot slot) return "";
        var owners = new SortedSet<string>();
        foreach (StatusStack st in slot.StackList) owners.Add(PlayerName(st.Owner));
        return $"{_content.Statuses[other].Id} from {string.Join("+", owners)}";
    }

    /// <summary>A freeze ends (duration or a reaction): the freezing status empties and the re-freeze lockout starts.</summary>
    private void Thaw(ref EnemyState e)
    {
        e.FrozenTicks = 0;
        if (e.Statuses != null && e.FreezeStatus >= 0 && e.FreezeStatus < e.Statuses.Length) e.Statuses[e.FreezeStatus] = null;
        e.FreezeLockout = Math.Max(e.RefreezeMin, e.FreezeLength);
    }

    /// <summary>
    /// interactions.md §4.3: a hit carrying an element applies that element's status (from the element registry) when its
    /// proc coefficient is above 0. Stacks = the weapon's <c>statusStacks</c> or the status's <c>stacksPerHit</c>;
    /// <c>statusEvery</c> throttles it per weapon. The coefficient gates, it doesn't scale.
    /// </summary>
    private void ApplyElementStatus(int enemyId, int owner, int weapon, in EffectEvent hit, int extraStacks = 0)
    {
        if (owner < 0 || weapon < 0 || hit.ProcCoefficient <= 0f) return;
        ElementDef? element = _elementOverride != null ? _content.ElementForTag(_elementOverride) : WeaponElement(owner, weapon);
        if (element == null) return;
        int s = _content.ElementStatus(element);
        if (s < 0) return;
        // Extra stacks per application (Cryo Failure's deep chill: +1, filtered by the element tag); the cap still holds.
        if (_content.Stats.ByRole(StatRole.ElementStacks) is StatDef more)
            extraStacks += (int)MathF.Round(StatEvaluator.Evaluate(more, _modifiers[owner], EffectiveTags(owner, weapon)).Value);
        WeaponStatsDef ws = _content.WeaponList[weapon].Stats;
        if (ws.StatusEvery > 1)
        {
            int n = _statusHitCount[owner].GetValueOrDefault(weapon) + 1;
            _statusHitCount[owner][weapon] = n;
            if (n % ws.StatusEvery != 0) return;
        }
        ApplyStatus(enemyId, s, owner, (ws.StatusStacks ?? _content.Statuses[s].StacksPerHit) + extraStacks, weapon, hit);
    }

    /// <summary>The follow-up stacks a status logic asked for (chain jumps): damage, element status, kill. Runs from the queue.</summary>
    private void ApplyFollowUpHit(in EffectEvent ev)
    {
        if (!_enemyIndexById.TryGetValue(ev.Target, out int index)) return;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[index];
        if (e.Dead || Immune(e)) return;
        float dmg = AbsorbShield(ref e, ev.FollowUpDamage * (1f + Vulnerability(e)) * DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(e)));
        e.Hp -= dmg;
        e.SinceHit = 0;
        _events.Add(new SimEvent(SimEventType.Hit, ev.Source, e.Id, e.X, e.Y, dmg, ev.Weapon));
        if (ProcLog.Enabled) ProcLog.Add(Tick, ev.Depth, Fmt($"{PlayerName(ev.Source)} chain hit → enemy#{e.Id} for {dmg:0.##}"));
        if (e.Hp <= 0f)
        {
            Kill(ref e, ev.Source, ev.Weapon, ev);
            return;
        }
        if (ev.FollowUpStatus >= 0) // follow-up applications never react (§4.3)
            ApplyStatus(e.Id, ev.FollowUpStatus, ev.Source, ev.FollowUpStacks > 0 ? ev.FollowUpStacks : _content.Statuses[ev.FollowUpStatus].StacksPerHit, ev.Weapon, ev, canReact: ev.FollowUpCanReact);
    }

    /// <summary>Damage after the enemy's bubble shield takes its share. A broken bubble starts the re-shield lockout.</summary>
    private float AbsorbShield(ref EnemyState e, float damage)
    {
        if (e.ShieldHp <= 0f || damage <= 0f) return damage;
        float absorbed = MathF.Min(e.ShieldHp, damage);
        e.ShieldHp -= absorbed;
        if (e.ShieldHp <= 0f) DropShield(ref e, broken: true);
        return damage - absorbed;
    }

    private void DropShield(ref EnemyState e, bool broken)
    {
        e.ShieldHp = 0f;
        e.ShieldMax = 0f;
        e.ShieldSource = -1;
        e.ShieldAway = 0;
        if (broken) e.ShieldLockout = Math.Max(e.ShieldLockout, _shieldLockoutDefault);
    }

    private int _shieldLockoutDefault = 300;

    /// <summary>Strip an enemy's bubble (Overload). It gets the re-shield lockout.</summary>
    public void StripShield(int enemyId)
    {
        if (!_enemyIndexById.TryGetValue(enemyId, out int i)) return;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[i];
        if (e.ShieldHp > 0f) DropShield(ref e, broken: true);
    }

    /// <summary>Bubbles: lockouts tick down; a bubble drops when its projector is gone or it strays past the leash for 60 ticks.</summary>
    private void TickShields()
    {
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.ShieldLockout > 0) e.ShieldLockout--;
            if (e.ShieldHp <= 0f) continue;
            if (!_enemyIndexById.TryGetValue(e.ShieldSource, out int s) || enemies[s].Dead)
            {
                DropShield(ref e, broken: false);
                continue;
            }
            float dx = enemies[s].X - e.X, dy = enemies[s].Y - e.Y;
            e.ShieldAway = dx * dx + dy * dy > _shieldLeash[e.ShieldSource] * _shieldLeash[e.ShieldSource] ? e.ShieldAway + 1 : 0;
            if (e.ShieldAway >= 60) DropShield(ref e, broken: false);
        }
    }

    private readonly Dictionary<int, float> _shieldLeash = [];

    /// <summary>Delayed bursts (death bursts): when their telegraph reaches impact, hit players inside and clear it.</summary>
    private void TickPendingBursts()
    {
        for (int i = _pendingBursts.Count - 1; i >= 0; i--)
        {
            (int tid, float damage, DamageKind kind) = _pendingBursts[i];
            int ti = TelegraphIndex(tid);
            if (ti < 0)
            {
                _pendingBursts.RemoveAt(i);
                continue;
            }
            TelegraphState t = _telegraphs[ti];
            if (Tick < t.ImpactTick) continue;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p] || _out[p] || _burstGrace[p] > 0 || !t.Contains(_x[p], _y[p], PlayerRadius)) continue;
                DamagePlayer(p, damage, -1, kind, from: (t.X, t.Y));
                _burstGrace[p] = _content.Combat.BurstGraceTicks; // one death burst per player per grace window
            }
            int pool = _pendingPools.FindIndex(x => x.Telegraph == tid);
            if (pool >= 0)
            {
                var land = _pendingPools[pool];
                _pendingPools.RemoveAt(pool);
                AddEnemyPool(t.X, t.Y, land.Radius, land.Ticks, land.Damage);
            }
            _telegraphs.RemoveAt(ti);
            _pendingBursts.RemoveAt(i);
        }
    }

    /// <summary>Base armor minus every status's shred (one pool per enemy), floored at 0 (interactions.md §5.5).</summary>
    private float EffectiveArmor(in EnemyState e)
    {
        float armor = BossArmor(e) ?? _content.EnemyList[e.Def].Stats.Armor;
        if (e.Elite >= 0 && _content.EliteTraits[e.Elite] is { } trait)
        {
            armor += trait.Armor;
            if (trait.ArmorCap > 0f) armor = MathF.Min(armor, trait.ArmorCap); // shred removes from the capped value
        }
        armor -= e.ArmorBreak;
        if (e.Statuses == null) return MathF.Max(0f, armor);
        for (int s = 0; s < e.Statuses.Length; s++)
            if (e.Statuses[s] is StatusSlot slot) armor -= _content.Statuses[s].ArmorShredPerStack * slot.StackList.Count;
        return MathF.Max(0f, armor);
    }

    /// <summary>The enemy's armor after shred (overlay, tests).</summary>
    public float EnemyArmor(int enemyId) => FindEnemy(enemyId) is EnemyState e ? EffectiveArmor(e) : 0f;

    /// <summary>Move-speed multiplier from slowing statuses (each capped by the enemy's tags, at most 95%).</summary>
    private float SlowFactor(in EnemyState e)
    {
        float factor = 1f;
        float zoneSlow = 0f; // friendly patches: the strongest one the enemy stands in
        foreach (ZoneState z in _zones)
            if (!z.Hostile && z.Slow > zoneSlow && z.Contains(e.X, e.Y, 0f)) zoneSlow = z.Slow;
        factor *= 1f - zoneSlow;
        if (e.Statuses == null) return factor;
        string[] tags = EnemyTags(e);
        for (int s = 0; s < e.Statuses.Length; s++)
        {
            if (e.Statuses[s] is not StatusSlot slot) continue;
            StatusDef def = _content.Statuses[s];
            if (def.SlowPerStack <= 0f) continue;
            float cap = 0.95f;
            foreach ((string tag, float c) in def.SlowCaps)
                if (Array.IndexOf(tags, tag) >= 0) cap = MathF.Min(cap, c);
            factor *= 1f - MathF.Min(cap, def.SlowPerStack * slot.StackList.Count);
        }
        return factor;
    }

    /// <summary>Advance one tick. <paramref name="commands"/> has one entry per slot (4).</summary>
    public void Step(ReadOnlySpan<PlayerCommand> commands)
    {
        if (commands.Length < SimConstants.MaxPlayers)
            throw new ArgumentException("need one command per slot", nameof(commands));

        _events.Clear();
        if (_run != null && _phase != RunPhase.Wave)
        {
            // Break (or the run is over): the arena is frozen; only break actions and the ready check run.
            if (_phase == RunPhase.Break) TickBreak();
            Tick++;
            return;
        }
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].PrevX = enemies[i].X;
            enemies[i].PrevY = enemies[i].Y;
            if (enemies[i].SinceHit < 1000) enemies[i].SinceHit++;
            if (enemies[i].FrozenTicks > 0)
            {
                if (--enemies[i].FrozenTicks == 0) Thaw(ref enemies[i]);
            }
            else enemies[i].AnimTicks++;
            if (enemies[i].FreezeLockout > 0) enemies[i].FreezeLockout--;
            if (enemies[i].StunTicks > 0) enemies[i].StunTicks--;
            if (enemies[i].ArmorBreakTicks > 0 && --enemies[i].ArmorBreakTicks == 0) enemies[i].ArmorBreak = 0f;
        }
        Span<ProjectileState> projectiles = CollectionsMarshal.AsSpan(_projectiles);
        for (int i = 0; i < projectiles.Length; i++)
        {
            projectiles[i].PrevX = projectiles[i].X;
            projectiles[i].PrevY = projectiles[i].Y;
        }

        TickTimers();
        MovePlayers(commands);
        MoveEnemies();
        ContactDamage();
        TickZones();
        UpdateAim(commands);
        TickDronePoints();
        RefreshLiveCounts();
        TickAuras(); // Taunt Gland: ally auras follow this tick's positions
        TickAllConditionals(); // "while aimed" / HP conditions see this tick's aim state
        TickMechanics();
        TickBuffs();
        RaisePulses();
        _markers.Clear();
        FireWeapons();
        UpdateDeployables(); // lobs land, then mines arm and trigger (kinds in registry order)
        UpdateProjectiles();
        UpdateEnemyBullets();
        TickPendingBursts();
        TickShields();
        TickStatuses();
        TickRegenerating();
        TickBosses(); // phase thresholds, breathers, damage windows
        TickFeatures(); // arena features: warnings that ran out go on (the live floor's bands go live) or off
        _queue.Process(_runner.Handle);

        if (_enemies.RemoveAll(e => e.Dead) > 0)
        {
            _enemyIndexById.Clear();
            for (int i = 0; i < _enemies.Count; i++) _enemyIndexById[_enemies[i].Id] = i;
            _telegraphs.RemoveAll(t => t.EnemyId >= 0 && !_enemyIndexById.ContainsKey(t.EnemyId)); // a dead enemy's attack goes with it (bursts stay)
        }
        _projectiles.RemoveAll(p => p.Dead);
        UpdatePickups();
        UpdateHealPickups();
        SettleOnFloor(); // nothing rests over a pit (World.Hazards.cs)
        if (_wave != null) TickWave(_wave);
        Tick++;
    }

    private void MovePlayers(ReadOnlySpan<PlayerCommand> commands)
    {
        StatDef? moveStat = _content.Stats.ByRole(StatRole.MoveSpeed);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _prevX[p] = _x[p];
            _prevY[p] = _y[p];
            if (!_active[p] || _out[p] || _exited[p]) continue; // exited players are locked on the pad (Escape)

            float mx = commands[p].MoveX, my = commands[p].MoveY;
            float m2 = mx * mx + my * my;
            if (m2 > 1f)
            {
                float inv = 1f / SimMath.Sqrt(m2);
                mx *= inv;
                my *= inv;
            }
            if (m2 > 1e-4f)
            {
                float inv = 1f / SimMath.Sqrt(mx * mx + my * my);
                _faceX[p] = mx * inv;
                _faceY[p] = my * inv;
            }

            // Dash (LT / Space): on press when ready; the move direction, else the last one.
            bool dashDown = (commands[p].Buttons & (uint)Input.CommandButtons.Dash) != 0;
            bool pressed = dashDown && !_dashHeld[p];
            // A press in the last frames of the cooldown is buffered (G25); earlier presses are dropped.
            if (pressed && (_dashCooldown[p] > 0 || _dashLeft[p] > 0)) _dashBuffered[p] = _dashCooldown[p] <= _content.Combat.DashBufferTicks;
            if ((pressed || _dashBuffered[p]) && _dashCooldown[p] == 0 && _dashLeft[p] == 0)
            {
                _dashBuffered[p] = false;
                _dashLeft[p] = _content.Combat.DashTicks;
                _dashX[p] = _faceX[p];
                _dashY[p] = _faceY[p];
                _iframes[p] = _content.Combat.DashIFrames;
                _dashCooldown[p] = DashCooldownTicks(p);
                _events.Add(new SimEvent(SimEventType.Dash, p, -1, _x[p], _y[p], 0f));
                _queue.RaiseRoot(new EffectEvent(EngineTags.OnDash, 0, p, -1, -1, _x[p], _y[p], 0f, 1f)); // dash mutations (M2)
                if (_mechanic[p] is { } mech)
                {
                    _mechanicRunner.Slot = p;
                    mech.Mechanic.OnDash(mech.Params, ref _mechState[p], _mechanicRunner);
                }
            }
            _dashHeld[p] = dashDown;

            float x, y;
            bool dashEnded = false;
            if (_dashLeft[p] > 0)
            {
                float step = _content.Combat.DashDistance / _content.Combat.DashTicks;
                x = _x[p] + _dashX[p] * step;
                y = _y[p] + _dashY[p] * step;
                _dashLeft[p]--;
                dashEnded = _dashLeft[p] == 0;
            }
            else
            {
                float speed = PlayerSpeed * (1f + (moveStat != null ? PlayerStat(p, moveStat).Value : 0f));
                if (_mechanic[p] is { } mech) speed *= mech.Mechanic.MoveSpeedScale(mech.Params, _mechState[p]); // a vent; never the dash
                x = _x[p] + mx * speed * SimConstants.TickSeconds;
                y = _y[p] + my * speed * SimConstants.TickSeconds;
            }

            (x, y) = HoldOnLeash(p, x, y); // Snare Vine: a dash (above) breaks it first
            // The hard camera wall (Q-059): nobody may stretch the group past the max-zoom frame inset.
            (x, y) = _camera.ClampToWall(PlayerPositions(), p, x, y);
            (x, y) = _arena.Resolve(x, y, PlayerRadius);
            (_x[p], _y[p]) = PushOutOfSolidEnemies(x, y);
            SnapLeash(p);
            if (dashEnded) _queue.RaiseRoot(new EffectEvent(EngineTags.OnDashEnd, 0, p, -1, -1, _x[p], _y[p], 0f, 1f)); // Spring Tendons
        }
    }

    private (float X, float Y) PushOutOfSolidEnemies(float x, float y)
    {
        foreach (EnemyState e in _enemies)
        {
            EnemyStatsDef st = _content.EnemyList[e.Def].Stats;
            if (e.Away || !st.Solid) continue;
            float dx = x - e.X, dy = y - e.Y, r = EnemyRadius(e) + PlayerRadius, d2 = dx * dx + dy * dy;
            if (d2 >= r * r) continue;
            float d = SimMath.Sqrt(d2);
            if (d < 1e-5f) (dx, dy, d) = (1f, 0f, 1f);
            x = e.X + dx / d * r;
            y = e.Y + dy / d * r;
        }
        return _arena.Resolve(x, y, PlayerRadius);
    }

    /// <summary>Timers that tick down once per tick: dash cooldown and i-frames, zone lifetimes.</summary>
    private void TickTimers()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (_dashCooldown[p] > 0) _dashCooldown[p]--;
            if (_iframes[p] > 0) _iframes[p]--;
            if (_contactGrace[p] > 0) _contactGrace[p]--;
            if (_burstGrace[p] > 0) _burstGrace[p]--;
        }
        Span<ZoneState> zones = CollectionsMarshal.AsSpan(_zones);
        for (int i = 0; i < zones.Length; i++)
            if (zones[i].RemainingTicks > 0) zones[i].RemainingTicks--;
        if (_zones.RemoveAll(z => z.RemainingTicks == 0) > 0)
        {
            var live = new HashSet<int>();
            foreach (ZoneState z in _zones) live.Add(z.Id);
            foreach (long key in new List<long>(_zoneNextTick.Keys))
                if (!live.Contains((int)(key >> 32))) _zoneNextTick.Remove(key);
            var copies = new HashSet<int>();
            foreach (ZoneState z in _zones) copies.Add(z.Copy);
            foreach (long key in new List<long>(_copyNextTick.Keys))
                if (!copies.Contains((int)(key >> 32))) _copyNextTick.Remove(key);
        }
    }

    /// <summary>
    /// Zones damage what is inside them on entry, then every interval while it stays (leaving resets it). Hostile zones
    /// hurt players (a zone, so dash i-frames don't help); friendly zones hurt enemies and may apply a status.
    /// </summary>
    private void TickZones()
    {
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        // By index over this tick's zones: a kill or status inside the loop can add a zone (a frost patch); it starts next tick.
        int zoneCount = _zones.Count;
        for (int zi = 0; zi < zoneCount && zi < _zones.Count; zi++)
        {
            ZoneState z = _zones[zi];
            if (z.Hostile)
            {
                for (int p = 0; p < SimConstants.MaxPlayers && z.Copy == EnemyPoolCopy; p++) // pools and acid: one timer per player
                {
                    if (!_active[p] || _out[p] || Tick < _poolNext[p] || !z.Contains(_x[p], _y[p], 0f)) continue;
                    _poolNext[p] = Tick + z.IntervalTicks;
                    DamagePlayer(p, z.Damage, -1, DamageKind.Zone);
                }
                for (int p = 0; p < SimConstants.MaxPlayers && z.Copy != EnemyPoolCopy; p++)
                    if (_active[p] && !_out[p] && ZoneTickDue(z, p, z.Contains(_x[p], _y[p], 0f)))
                        DamagePlayer(p, z.Damage, -1, DamageKind.Zone);
                if (!z.HurtsEnemies) continue;
                // The Lockdown AI's live floor hurts adds too: an environment kill credits nobody and drops nothing (digest C6).
                for (int i = 0; i < enemies.Length; i++)
                {
                    ref EnemyState e = ref enemies[i];
                    if (e.Dead || IsObjectiveTarget(e) || Immune(e) || _content.EnemyList[e.Def].Boss != null) continue;
                    if (!ZoneTickDue(z, 16 + e.Id, z.Contains(e.X, e.Y, 0f))) continue;
                    e.Hp -= z.Damage * (z.EnemyScale > 0f ? z.EnemyScale : 1f);
                    if (e.Hp > 0f) continue;
                    e.Dead = true;
                    EnvironmentDeath(e, i);
                    _events.Add(new SimEvent(SimEventType.Kill, -1, e.Id, e.X, e.Y, 0f, -1));
                }
                continue;
            }
            if (z.Copy != 0)
            {
                // A weapon copy's zones tick together: the first zone of the copy is the one that ticks; an enemy inside
                // any of them takes one tick per interval, from the first zone (in order) that holds it.
                bool firstOfCopy = true;
                for (int k = 0; k < zi; k++)
                    if (_zones[k].Copy == z.Copy) { firstOfCopy = false; break; }
                if (!firstOfCopy) continue;
                for (int i = 0; i < enemies.Length; i++)
                {
                    ref EnemyState e = ref enemies[i];
                    if (e.Away) continue;
                    int holder = -1;
                    for (int k = zi; k < zoneCount && k < _zones.Count; k++)
                        if (_zones[k].Copy == z.Copy && !_zones[k].Hostile && _zones[k].Contains(e.X, e.Y, 0f)) { holder = k; break; }
                    long key = ((long)z.Copy << 32) | (uint)e.Id;
                    if (!TickDue(_copyNextTick, key, holder >= 0, z.IntervalTicks)) continue;
                    DamageEnemyFromZone(ref e, _zones[holder]);
                }
                continue;
            }
            for (int i = 0; i < enemies.Length; i++)
            {
                ref EnemyState e = ref enemies[i];
                if (e.Away) continue;
                bool inside = z.Contains(e.X, e.Y, 0f);
                if (!ZoneTickDue(z, 16 + e.Id, inside)) continue;
                DamageEnemyFromZone(ref e, z);
            }
        }
    }

    /// <summary>Entry-or-interval bookkeeping on a timer table: true when the target should take a tick now.</summary>
    private bool TickDue(SortedDictionary<long, int> timers, long key, bool inside, int interval)
    {
        if (!inside)
        {
            timers.Remove(key);
            return false;
        }
        if (timers.TryGetValue(key, out int next) && Tick < next) return false;
        timers[key] = Tick + interval;
        return true;
    }

    /// <summary>Entry or interval bookkeeping for one zone and one target. Returns true when it should take a tick now.</summary>
    private bool ZoneTickDue(in ZoneState z, int target, bool inside)
    {
        long key = ((long)z.Id << 32) | (uint)target;
        if (!inside)
        {
            _zoneNextTick.Remove(key);
            return false;
        }
        if (_zoneNextTick.TryGetValue(key, out int next) && Tick < next) return false;
        _zoneNextTick[key] = Tick + z.IntervalTicks;
        return true;
    }

    private void DamageEnemyFromZone(ref EnemyState e, in ZoneState z)
    {
        if (ShellShut(e)) return;
        if (z.Damage > 0f)
        {
            float dmg = z.Damage * DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(e));
            if (z.Owner >= 0 && (z.Weapon >= 0 || z.Tags != null))
                dmg = DamageFormula.ScaleNonHit(_content.Stats, HitModifiers(z.Owner, z.Aimed), z.Weapon >= 0 ? EffectiveTags(z.Owner, z.Weapon) : z.Tags!, z.Damage)
                      * DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(e));
            dmg = AbsorbShield(ref e, dmg);
            if (z.Owner >= 0 && z.Weapon >= 0) Lifesteal(z.Owner, z.Weapon, z.Aimed, MathF.Min(dmg, e.Hp));
            e.Hp -= dmg;
            e.SinceHit = 0;
            _events.Add(new SimEvent(SimEventType.Hit, z.Owner, e.Id, e.X, e.Y, dmg, z.Weapon));
            // A zone tick is a root event with a low coefficient (it can apply its element; chance procs scale down).
            float proc = z.Weapon >= 0 ? _content.WeaponList[z.Weapon].Stats.ProcCoefficient : z.Proc;
            var tick = new EffectEvent(Triggers.OnHit, 0, z.Owner, z.Weapon, e.Id, e.X, e.Y, z.Damage, proc, Aimed: z.Aimed); // G16: ticks inherit the zone's flag
            if (e.Hp <= 0f)
            {
                Kill(ref e, z.Owner, z.Weapon, tick);
                return;
            }
            if (z.Weapon >= 0) ApplyElementStatus(e.Id, z.Owner, z.Weapon, tick);
        }
        if (z.Status >= 0)
            ApplyStatus(e.Id, z.Status, z.Owner, z.StatusStacks > 0 ? z.StatusStacks : _content.Statuses[z.Status].StacksPerHit, z.Weapon, null, canReact: z.StatusCanReact);
    }

    /// <summary>HP healed by lifesteal lately, per player: drains at the cap's rate, so steady healing can't pass it. Hashed when not 0.</summary>
    private readonly float[] _stolen = new float[SimConstants.MaxPlayers];

    /// <summary>
    /// Weapon damage that reached the enemy's HP (no overkill) heals its owner by their lifesteal for that weapon, up to
    /// combat.json's <c>lifestealCap</c> of max HP per second.
    /// </summary>
    private void Lifesteal(int owner, int weapon, bool aimed, float dealt)
    {
        if (dealt <= 0f || _out[owner] || _content.Stats.ByRole(StatRole.Lifesteal) is not StatDef steal) return;
        float share = Stats.StatEvaluator.Evaluate(steal, HitModifiers(owner, aimed), EffectiveTags(owner, weapon)).Value;
        if (share <= 0f) return;
        float max = MaxHp(owner), heal = MathF.Min(MathF.Min(dealt * share, max * StealRate(owner) - _stolen[owner]), max - _hp[owner]);
        if (heal <= 0f) return;
        _hp[owner] += heal;
        _stolen[owner] += heal;
    }

    /// <summary>The most weapon damage may heal this player, as a share of max HP per second.</summary>
    private float StealRate(int slot) => _content.Combat.LifestealCap * (1f + RoleStat(slot, StatRole.LifestealRate));

    /// <summary>HP regen, the max-HP clamp, and enemies touching players (contact damage is a hit).</summary>
    private void ContactDamage()
    {
        StatDef? regen = _content.Stats.ByRole(StatRole.HpRegen);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p]) continue;
            float max = MaxHp(p);
            if (_stolen[p] > 0f) _stolen[p] = MathF.Max(0f, _stolen[p] - max * StealRate(p) * SimConstants.TickSeconds);
            if (regen != null) _hp[p] += PlayerStat(p, regen).Value * SimConstants.TickSeconds;
            if (_hp[p] > max) _hp[p] = max; // current HP clamps down when max drops, never rises with it
        }

        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.ContactCooldown > 0) e.ContactCooldown--;
            EnemyStatsDef stats = _content.EnemyList[e.Def].Stats;
            if (e.Away || stats.ContactDamage <= 0f || e.ContactCooldown > 0 || e.FrozenTicks > 0 || e.StunTicks > 0) continue;
            float reach = EnemyRadius(e) + PlayerRadius + 0.05f;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p] || _out[p] || _contactGrace[p] > 0) continue; // ignored contacts don't use the enemy's delay
                float dx = _x[p] - e.X, dy = _y[p] - e.Y;
                if (dx * dx + dy * dy >= reach * reach) continue;
                DamagePlayer(p, _scaling.EnemyDamage(stats.ContactDamage), e.Id, DamageKind.Hit, targeted: true);
                _contactGrace[p] = _content.Combat.ContactGraceTicks;
                e.ContactCooldown = Math.Max(1, (int)MathF.Round(stats.ContactCooldownSeconds * SimConstants.TickRate));
                break; // one player per contact
            }
        }
    }

    /// <summary>
    /// Enemies with a move speed walk the flow field toward the nearest player (around walls), stop at contact, and push
    /// apart from each other. Behaviour plug-ins replace this built-in chase in M1 Issue 7.
    /// </summary>
    private void MoveEnemies()
    {
        Span<(float X, float Y)> targets = stackalloc (float, float)[SimConstants.MaxPlayers];
        int targetCount = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && !_out[p]) targets[targetCount++] = (_x[p], _y[p]);
        if (Tick % FlowRebuildTicks == 0) _flow.Build(targets[..targetCount]);
        if (targetCount == 0) return;
        BuildGuardFlow();
        FindRallies();

        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        _grid.Build(enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            EnemyDef def = _content.EnemyList[e.Def];
            if (e.Dead) continue;
            if (e.FrozenTicks > 0 || e.StunTicks > 0)
            {
                InterruptBehaviours(ref e); // frozen or stunned enemies don't attack: the current attack is cancelled
                continue;
            }

            if (e.BreatherTicks > 0) continue; // a boss's breather: it holds still, nothing new starts
            Retarget(ref e);
            // Behaviours claim movement; the last claim wins. No behaviours = chase.
            _enemyRunner.Begin(i);
            IReadOnlyList<Enemies.CompiledBehaviour> behaviours = _content.EnemyBehaviours(e.Def);
            if (e.Pattern != null) TickPattern(ref e); // a patterned boss: the pattern runner plays it (ADR-0004 §2)
            else if (behaviours.Count == 0) _enemyRunner.MoveAlongFlow();
            else
                for (int b = 0; b < behaviours.Count && !e.Dead; b++)
                {
                    _enemyRunner.SetBehaviour(behaviours[b].Behaviour, b);
                    behaviours[b].Behaviour.Tick(behaviours[b].Params, ref e.Behaviour![b], _enemyRunner);
                }
            if (e.Dead || def.Stats.MoveSpeed <= 0f && _enemyRunner.Claim != MoveClaim.Direction) continue;

            float speed = _enemyRunner.Claim switch
            {
                MoveClaim.Flow or MoveClaim.Guarded => def.Stats.MoveSpeed * _enemyRunner.ClaimSpeed,
                MoveClaim.Direction => _enemyRunner.ClaimSpeed,
                _ => 0f,
            } * SlowFactor(e);
            if (_bossGroup != null && !_enemyRunner.ClaimDash) speed *= GroupWalkScale(e); // a linked fight's rage
            // Haste (elite trait) joins the move-speed pool for walking only; dashes (lunges) keep their own speed.
            if (e.Elite >= 0 && !_enemyRunner.ClaimDash && _content.EliteTraits[e.Elite].MoveSpeedBonus != 0f)
                speed = MathF.Min(MathF.Max(speed * (1f + _content.EliteTraits[e.Elite].MoveSpeedBonus), speed * _content.Combat.EnemySpeedFloor),
                                  MathF.Max(speed, _content.Combat.EnemySpeedCap));
            if (!_enemyRunner.ClaimDash && RalliedBy(e) is float rally and > 0f) speed = MathF.Min(speed * (1f + rally), MathF.Max(speed, _content.Combat.EnemySpeedCap));
            // Difficulty: elites walk faster (eliteSpeedMultiplier), clamped at the speed cap; dashes keep their own speed (G07).
            if (e.Elite >= 0 && !_enemyRunner.ClaimDash) speed = _scaling.EliteSpeed(speed, _content.Combat.EnemySpeedCap);

            // Nearest living player.
            float best = float.MaxValue, px = 0f, py = 0f;
            for (int t = 0; t < targetCount; t++)
            {
                float dx = targets[t].X - e.X, dy = targets[t].Y - e.Y, d2 = dx * dx + dy * dy;
                if (d2 < best)
                {
                    best = d2;
                    (px, py) = targets[t];
                }
            }
            float contact = EnemyRadius(e) + PlayerRadius;
            float mx = 0f, my = 0f;
            if (_enemyRunner.Claim == MoveClaim.Direction)
            {
                mx = _enemyRunner.ClaimX;
                my = _enemyRunner.ClaimY;
            }
            else if (_enemyRunner.Claim == MoveClaim.Guarded)
            {
                (mx, my) = GuardDirection(e.X, e.Y);
                if (mx == 0f && my == 0f && NearestGuarded(e.X, e.Y, out _, out float gx, out float gy, out float gd) && gd > EnemyRadius(e))
                    (mx, my) = ((gx - e.X) / gd, (gy - e.Y) / gd); // beside it: up to its side
            }
            else if (_enemyRunner.Claim == MoveClaim.Flow && best > contact * contact)
            {
                (mx, my) = _flow.Direction(e.X, e.Y);
                if (mx == 0f && my == 0f)
                {
                    // Same cell as a player (or nothing better nearby): go straight at them.
                    float d = SimMath.Sqrt(best);
                    mx = (px - e.X) / d;
                    my = (py - e.Y) / d;
                }
            }

            // Separation: push out of overlapping neighbours (half each, resolved in index order: deterministic).
            float sx = 0f, sy = 0f;
            (int gc, int gr) = _grid.CellOf(e.X, e.Y);
            for (int r = Math.Max(0, gr - 1); r <= Math.Min(_grid.Rows - 1, gr + 1); r++)
                for (int c = Math.Max(0, gc - 1); c <= Math.Min(_grid.Columns - 1, gc + 1); c++)
                    foreach (int j in _grid.Cell(c, r))
                    {
                        if (j == i || enemies[j].Dead) continue;
                        float rr = EnemyRadius(e) + EnemyRadius(enemies[j]);
                        float dx = e.X - enemies[j].X, dy = e.Y - enemies[j].Y, d2 = dx * dx + dy * dy;
                        if (d2 >= rr * rr) continue;
                        if (d2 < 1e-8f)
                        {
                            // Exactly stacked: split by id so the pair separates the same way every run.
                            dx = e.Id < enemies[j].Id ? 1f : -1f;
                            dy = 0f;
                            d2 = 1f;
                            rr = 0.2f;
                        }
                        float d = SimMath.Sqrt(d2);
                        sx += dx / d * (rr - d) * 0.5f;
                        sy += dy / d * (rr - d) * 0.5f;
                    }

            float step = speed * SimConstants.TickSeconds;
            float nx = e.X + mx * step + sx, ny = e.Y + my * step + sy;
            if (_enemyRunner.ClaimFly && _arena.InBounds(nx, ny, EnemyRadius(e)) && _arena.ShotClear(e.X, e.Y, nx, ny)) (e.X, e.Y) = (nx, ny); // a leap lands on open floor: nothing low is in its way
            else (e.X, e.Y) = _arena.Resolve(nx, ny, EnemyRadius(e));
        }
    }

    private CameraPlayers PlayerPositions()
    {
        var players = new CameraPlayers();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && !_left[p] && !(_out[p] && MarkerRevivesOn && ReviveCharges <= 0)) players.Set(p, _x[p], _y[p]); // a locked marker isn't framed (Q-157); a player who left isn't either
        return players;
    }

    private void UpdateAim(ReadOnlySpan<PlayerCommand> commands)
    {
        int grace = _content.Combat.AimGraceTicks;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            float ax = commands[p].AimX, ay = commands[p].AimY, a2 = ax * ax + ay * ay;
            if (a2 > 1e-6f)
            {
                float inv = 1f / SimMath.Sqrt(a2);
                _aimX[p] = ax * inv;
                _aimY[p] = ay * inv;
                _aimIdle[p] = 0;
                _aim[p] = AimState.Aiming;
                continue;
            }
            if (_aimIdle[p] < int.MaxValue / 2) _aimIdle[p]++;
            bool fireHeld = (commands[p].Buttons & (uint)Input.CommandButtons.Fire) != 0;
            _aim[p] = fireHeld ? AimState.Focus : _aimIdle[p] <= grace ? AimState.Grace : AimState.Fallback;
        }
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            bool byHand = _aim[p] != AimState.Fallback;
            if (byHand != _wasByHand[p] && _active[p])
            {
                RescaleAimedCooldowns(p, byHand);
                // C10: the switch is an event, so the client can mark it (flash, cue) the tick it happens.
                if (!_out[p] && HoldsAimedWeapon(p)) _events.Add(new SimEvent(SimEventType.AimState, p, -1, _x[p], _y[p], byHand ? 1f : 0f));
            }
            _wasByHand[p] = byHand;
        }
    }

    private readonly bool[] _wasByHand = new bool[SimConstants.MaxPlayers];

    private bool HoldsAimedWeapon(int p)
    {
        foreach (WeaponSlot ws in _loadout[p])
        {
            string[] tags = _content.WeaponList[ws.Weapon].Tags;
            if (tags.Contains(EngineTags.ModeAimed) || tags.Contains(EngineTags.ModeHybrid)) return true;
        }
        return false;
    }

    /// <summary>
    /// G08: when a player switches between fallback and by-hand aiming, aimed weapons keep their progress through the
    /// cycle: the remaining cooldown scales by the rate ratio (× fallback rate going by hand, ÷ it going back).
    /// </summary>
    private void RescaleAimedCooldowns(int p, bool toHand)
    {
        float ratio = _content.Combat.AimFallbackRate;
        if (!(ratio > 0f)) return;
        Span<WeaponSlot> loadout = CollectionsMarshal.AsSpan(_loadout[p]);
        for (int w = 0; w < loadout.Length; w++)
        {
            loadout[w].VolleyLeft = 0; // C10: a switch drops the rest of a fallback volley
            if (!_content.WeaponList[loadout[w].Weapon].Tags.Contains(EngineTags.ModeAimed) || loadout[w].Cooldown <= 0f) continue;
            loadout[w].Cooldown = toHand ? loadout[w].Cooldown * ratio : loadout[w].Cooldown / ratio;
        }
    }

    private void FireWeapons()
    {
        StatDef? attackSpeed = _content.Stats.ByRole(StatRole.AttackSpeed);
        StatDef? rangeStat = _content.Stats.ByRole(StatRole.Range);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || WeaponsStopped(p)) continue; // a vent stops every weapon cycle
            Span<WeaponSlot> loadout = CollectionsMarshal.AsSpan(_loadout[p]);
            for (int w = 0; w < loadout.Length; w++)
            {
                // Continuous parts (orbiting saws, drones following) run every tick.
                Weapons.CompiledDelivery d = _content.WeaponDelivery(loadout[w].Weapon);
                float range = _content.WeaponList[loadout[w].Weapon].Stats.Range * (1f + (rangeStat != null ? PlayerStat(p, rangeStat, w).Value : 0f));
                _weaponRunner.Begin(p, w, loadout[w].Weapon, range, false, 0f, 0f);
                d.Delivery.Tick(d.Params, _weaponRunner);
                FireWeapon(p, w, ref loadout[w], attackSpeed, rangeStat);
                if (_content.WeaponList[loadout[w].Weapon].AutoPart is string partId)
                {
                    // The auto part: its own weapon, cadence and lock, in this slot (tier, stats and copy stay the slot's).
                    WeaponSlot part = loadout[w];
                    part.Weapon = _content.WeaponIndex(partId);
                    part.Cooldown = loadout[w].PartCooldown;
                    part.LockTarget = loadout[w].PartLock;
                    Weapons.CompiledDelivery pd = _content.WeaponDelivery(part.Weapon);
                    float partRange = _content.WeaponList[part.Weapon].Stats.Range * (1f + (rangeStat != null ? PlayerStat(p, rangeStat, w).Value : 0f));
                    _weaponRunner.Begin(p, w, part.Weapon, partRange, false, 0f, 0f);
                    pd.Delivery.Tick(pd.Params, _weaponRunner);
                    FireWeapon(p, w, ref part, attackSpeed, rangeStat);
                    loadout[w].PartCooldown = part.Cooldown;
                    loadout[w].PartLock = part.LockTarget;
                }
            }
        }
    }

    /// <summary>One weapon's cooldown and shot. Each weapon in a loadout fires on its own cadence with its own stats.</summary>
    private void FireWeapon(int p, int w, ref WeaponSlot slot, StatDef? attackSpeed, StatDef? rangeStat)
    {
        WeaponDef weapon = _content.WeaponList[slot.Weapon];
        slot.Cooldown -= 1f;
        if (slot.Cooldown > 0f) return;

        float range = weapon.Stats.Range * (1f + (rangeStat != null ? PlayerStat(p, rangeStat, w).Value : 0f));
        bool aimedWeapon = weapon.Tags.Contains(EngineTags.ModeAimed);
        bool hybrid = weapon.Tags.Contains(EngineTags.ModeHybrid);
        bool byHand = _aim[p] != AimState.Fallback;
        // A two-part hybrid's main weapon: by hand only (idle = the auto part). An auto weapon's main keeps firing next to its part.
        bool aimedPart = weapon.AutoPart != null && !weapon.Tags.Contains(EngineTags.ModeAuto);
        if (aimedPart && !byHand)
        {
            slot.Cooldown = 0f;
            return;
        }
        float dx = 0f, dy = 0f;
        int autoTarget = -1;
        if ((aimedWeapon || aimedPart) && byHand)
        {
            // Hand-aimed: full rate along the aim, whether or not anything is there.
            dx = _aimX[p];
            dy = _aimY[p];
            slot.LockTarget = -1;
        }
        else
        {
            // Auto targeting: auto weapons, the auto part of hybrids, and aimed weapons on fallback.
            int target = NearestEnemy(_x[p], _y[p], range);
            if (aimedWeapon && !hybrid) target = FallbackTarget(p, ref slot, target, range);
            else if (!aimedWeapon && !hybrid) target = PreferFocus(p, _x[p], _y[p], range, target); // Targeting Eye
            autoTarget = target;
            if (target >= 0)
            {
                EnemyState e = _enemies[target];
                dx = e.X - _x[p];
                dy = e.Y - _y[p];
                float d = SimMath.Sqrt(dx * dx + dy * dy);
                (dx, dy) = d < 1e-5f ? (1f, 0f) : (dx / d, dy / d);
            }
        }
        // Hybrids always fire their auto part; while the player aims, their hits count as aimed (the aimed bonus).
        bool aimedShot = (aimedWeapon || hybrid) && byHand;
        float rateScale = aimedWeapon && !byHand ? _content.Combat.AimFallbackRate : 1f;

        Weapons.CompiledDelivery delivery = _content.WeaponDelivery(slot.Weapon);
        _weaponRunner.Begin(p, w, slot.Weapon, range, aimedShot, dx, dy);
        // N1 Issue 23: the explicit "on fallback" flag (aimed weapon, not by hand); never autos, hybrids or auto parts.
        _weaponRunner.OnFallback = aimedWeapon && !hybrid && !aimedPart && !byHand;
        _weaponRunner.TargetEnemy = autoTarget >= 0 ? _enemies[autoTarget].Id : -1;
        int projectilesBefore = _projectiles.Count;
        _deployables.CountsInto(_deployBefore);
        // Element alternation (Napalm Lance): by hand the next element per fired cycle, on fallback the first only.
        if (weapon.ElementCycle.Length > 0)
            _elementOverride = byHand ? weapon.ElementCycle[ElementTurn(p * 8 + w) % weapon.ElementCycle.Length] : weapon.ElementCycle[0];
        bool fired = delivery.Delivery.Fire(delivery.Params, _weaponRunner);
        _elementOverride = null;
        if (!fired)
        {
            slot.Cooldown = 0f; // nothing to fire at: stay ready, don't bank shots
            slot.VolleyLeft = 0;
            return;
        }
        if (weapon.ElementCycle.Length > 0 && byHand) _elementTurn[p * 8 + w] = ElementTurn(p * 8 + w) + 1;
        if (aimedShot) RaiseOnFire(p, w, slot.Weapon, projectilesBefore); // Hydra Gland
        if (dx != 0f || dy != 0f)
        {
            slot.AimX = dx;
            slot.AimY = dy;
        }
        // Shot Amount (C10): 0 an auto weapon, 1 aimed by hand, 2 an aimed weapon on fallback.
        float shotKind = aimedWeapon || hybrid ? (byHand ? 1f : 2f) : 0f;
        _events.Add(new SimEvent(SimEventType.Shot, p, -1, _x[p], _y[p], shotKind, slot.Weapon, Flags: aimedShot ? SimEventFlags.ByHand : 0));
        WeaponCycle(p, slot.Weapon);

        float rate = weapon.Stats.AttacksPerSecond * (1f + (attackSpeed != null ? AttackSpeed(p, w) : 0f)) * rateScale;
        float interval = SimConstants.TickRate / MathF.Max(0.01f, rate);
        if (aimedWeapon && !hybrid && !byHand)
        {
            // C10: fallback fires in volleys (a pattern that reads as "auto"), keeping the same average rate.
            int n = weapon.Fallback?.Volley ?? _content.Combat.FallbackVolley, g = weapon.Fallback?.VolleyGapTicks ?? _content.Combat.FallbackVolleyGapTicks;
            if (n > 1 && g < interval)
            {
                if (slot.VolleyLeft <= 0)
                {
                    slot.VolleyLeft = n - 1;
                    slot.Cooldown += g;
                }
                else
                {
                    slot.VolleyLeft--;
                    slot.Cooldown += slot.VolleyLeft > 0 ? g : n * interval - (n - 1) * g;
                }
                return;
            }
        }
        slot.VolleyLeft = 0;
        slot.Cooldown += interval;
    }

    /// <summary>
    /// Fallback lock (M1 playtest C1): keep the locked enemy while it's alive and in range, unless the nearest enemy is
    /// inside the threat range (then switch to it); otherwise lock the nearest. Returns an index into the enemy list or -1.
    /// </summary>
    private int FallbackTarget(int p, ref WeaponSlot slot, int nearest, float range)
    {
        if (nearest >= 0)
        {
            EnemyState n = _enemies[nearest];
            float tr = _content.Combat.FallbackThreatRange;
            float nx = n.X - _x[p], ny = n.Y - _y[p];
            if (nx * nx + ny * ny <= tr * tr)
            {
                slot.LockTarget = n.Id; // a threat at your feet wins
                return nearest;
            }
        }
        if (slot.LockTarget >= 0 && _enemyIndexById.TryGetValue(slot.LockTarget, out int locked))
        {
            EnemyState e = _enemies[locked];
            float dx = e.X - _x[p], dy = e.Y - _y[p];
            if (!e.Away && dx * dx + dy * dy <= range * range) return locked;
        }
        slot.LockTarget = nearest >= 0 ? _enemies[nearest].Id : -1;
        return nearest;
    }

    private int NearestEnemy(float x, float y, float range)
    {
        // Objective targets (vents) are a strict fallback: only when no enemy is in range (interactions.md §11.2).
        float best = range * range, bestObjective = range * range;
        int found = -1, objective = -1, openBoss = -1;
        for (int i = 0; i < _enemies.Count; i++)
        {
            EnemyState e = _enemies[i];
            if (e.Dead) continue;
            float dx = e.X - x, dy = e.Y - y;
            float d2 = dx * dx + dy * dy;
            if (Immune(e) || !_arena.ShotClear(x, y, e.X, e.Y)) continue; // a valid target is one you can hit (not a closed shell or a breather)
            if (e.BossPhase >= 0 && _content.EnemyList[e.Def].Boss != null && _content.EnemyList[e.Def].ObjectiveTarget == false && e.BreatherTicks == 0 && d2 <= range * range
                && _content.EnemyList[e.Def].Stats.MoveSpeed <= 0f)
                openBoss = i; // an anchored boss with its shell open (the Lockdown AI's core): high priority (lockdown-ai.md core rules)
            if (IsObjectiveTarget(e))
            {
                if (d2 < bestObjective) { bestObjective = d2; objective = i; }
            }
            else if (d2 < best)
            {
                best = d2;
                found = i;
            }
        }
        if (openBoss >= 0) return openBoss;
        return found >= 0 ? found : objective;
    }

    private void UpdateProjectiles()
    {
        Span<ProjectileState> projectiles = CollectionsMarshal.AsSpan(_projectiles);
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        _grid.Build(enemies);

        for (int i = 0; i < projectiles.Length; i++)
        {
            ref ProjectileState pr = ref projectiles[i];
            pr.X += pr.VX * SimConstants.TickSeconds;
            pr.Y += pr.VY * SimConstants.TickSeconds;
            if (--pr.Life <= 0 || _arena.StopsShot(pr.X, pr.Y))
            {
                int cover = _arena.BreakableAt(pr.X, pr.Y);
                if (cover >= 0) DamageCover(cover, _content.WeaponList[pr.Weapon].Stats.Damage * MathF.Max(0.1f, pr.Scale));
                pr.Dead = true;
                continue;
            }

            int j = BruteForceCollisions ? FirstHitBruteForce(enemies, pr.X, pr.Y) : FirstHit(enemies, pr.X, pr.Y);
            if (j >= 0 && enemies[j].Id != pr.LastHit)
            {
                HitEnemyAt(j, pr.Owner, pr.Weapon, pr.Aimed, TierDamage(pr.Owner, pr.Slot) * (pr.Extra ? pr.Scale : 1f) * PastShield(enemies[j], pr), 0, pr.X, pr.Y, pr.Extra);
                pr.LastHit = enemies[j].Id;
                if (pr.Pierce-- <= 0) pr.Dead = true;
            }
        }
    }

    /// <summary>
    /// One weapon hit on one enemy: the damage formula (vulnerability included), the bubble, the Hit event, the on-hit
    /// root event, the element status (plus <paramref name="extraStacks"/>), and the kill. Every delivery uses it.
    /// </summary>
    private float HitEnemyAt(int index, int owner, int weaponIndex, bool aimed, float damageScale, int extraStacks, float x, float y, bool extra = false)
    {
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[index];
        if (e.Dead) return 0f;
        WeaponDef weapon = _content.WeaponList[weaponIndex];
        IReadOnlyList<ModifierDef> mods = HitModifiers(owner, aimed);
        if (_condSources[owner].Count > 0 && !extra && !Immune(e)) mods = AtHitModifiers(owner, weaponIndex, ref e, aimed, mods);
        DamageResult hit = DamageFormula.Resolve(_content.Stats, new HitInput(
            weapon.Stats.Damage * damageScale, EffectiveTags(owner, weaponIndex), mods, EffectiveArmor(e), Rng.System(RngSystem.Combat).NextFloat(), Vulnerability(e),
            ExplainHits));
        _lastHit[owner] = hit;
        _lastHitWeapon[owner] = weaponIndex;

        if (Immune(e)) return 0f; // a closed shell or a boss breather absorbs the shot: no damage, no hit, no procs
        if (IsObjectiveTarget(e))
        {
            // A vent (interactions.md §11.2): damage only; no on-hit, no status, no credit. A hand-aimed hit still sets the focus.
            e.Hp -= hit.Final;
            _events.Add(new SimEvent(SimEventType.Hit, owner, e.Id, x, y, hit.Final, weaponIndex, Flags: aimed ? SimEventFlags.ByHand : 0));
            if (aimed) SetFocus(owner, e.Id);
            if (e.Hp <= 0f) ShutObjective(ref e);
            return hit.Final;
        }
        float toHp = AbsorbShield(ref e, hit.Final);
        if (toHp < hit.Final)
        {
            // Step 8 (shield-projector spec): the bubble absorbs after the clamp; the breakdown shows it.
            hit = hit with { Final = toHp, Steps = [.. hit.Steps, new DamageStep(8, "shield", toHp, ExplainHits ? Fmt($"bubble absorbed {hit.Final - toHp:0.##}") : "")] };
            _lastHit[owner] = hit;
        }
        Lifesteal(owner, weaponIndex, aimed, MathF.Min(toHp, e.Hp));
        e.Hp -= toHp;
        e.SinceHit = 0;
        _events.Add(new SimEvent(SimEventType.Hit, owner, e.Id, x, y, hit.Final, weaponIndex, Flags: aimed ? SimEventFlags.ByHand : 0));

        // The hit is a root event (depth 0); its on-hit effects run from the queue, never inline.
        // Amount = the hit after step 4 (before crit, armor, shield): what reactions and DoT snapshots scale from.
        var hitEvent = new EffectEvent(Triggers.OnHit, 0, owner, weaponIndex, e.Id, x, y, hit.Steps[3].Value,
                                       weapon.Stats.ProcCoefficient * (extra ? 0.5f : 1f), Aimed: aimed,
                                       Crit: hit.Crit, TargetFrozen: FrozenOrFrosted(e), Extra: extra);
        if (aimed) SetFocus(owner, e.Id); // Targeting Eye: a hand-aimed hit marks the focus target
        _queue.RaiseRoot(hitEvent);
        if (e.Hp > 0f) ApplyElementStatus(e.Id, owner, weaponIndex, hitEvent, extraStacks);
        if (e.Hp <= 0f)
        {
            if (ProcLog.Enabled)
                ProcLog.Add(Tick, 0, Fmt($"{PlayerName(owner)} {weapon.Id} hit kills enemy#{e.Id} → credit {PlayerName(owner)}"));
            Kill(ref e, owner, weaponIndex, hitEvent);
        }
        return toHp;
    }

    /// <summary>Vulnerability from statuses (mark, corrode's per-stack Weaken): one pool per enemy, capped at +60% (§5.5).</summary>
    private float Vulnerability(in EnemyState e)
    {
        float v = e.Pattern?.DamageTaken ?? 0f; // a boss's damage-taken channel (Overheat, Jammed); joins the pool and its cap
        if (_bossGroup != null) v += GroupDamageTaken(e); // a linked fight's window
        if (e.Statuses == null) return MathF.Min(v, 0.6f);
        for (int s = 0; s < e.Statuses.Length; s++)
            if (e.Statuses[s] is StatusSlot slot && slot.StackList.Count > 0)
                v += _content.Statuses[s].Vulnerability + _content.Statuses[s].VulnerabilityPerStack * slot.StackList.Count; // mark; corrode Weaken (§16.5)
        return MathF.Min(v, 0.6f);
    }

    /// <summary>
    /// Every deployable runs one tick, kind by kind in registry order, each kind newest first (N1 Issue 7; it was
    /// UpdateLobs then UpdateMines). One that's done leaves the store, then has its effect (a lob lands, a mine bursts);
    /// one past its kind's lifetime expires with no effect.
    /// </summary>
    private void UpdateDeployables()
    {
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            Weapons.IDeployableBehaviour behaviour = _content.DeployableKinds[k].Behaviour;
            List<DeployableState> bucket = _deployables.Bucket(k);
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                if (i >= bucket.Count) continue; // an effect removed some (none of the core kinds do)
                DeployableState d = bucket[i];
                bool alive = behaviour.Update(ref d, _deployRunner);
                if (alive && d.Life > 0 && --d.Life == 0)
                {
                    bucket.RemoveAt(i); // expired
                    continue;
                }
                if (alive)
                {
                    bucket[i] = d;
                    continue;
                }
                bucket.RemoveAt(i);
                behaviour.End(d, _deployRunner);
            }
        }
    }

    /// <summary>A friendly zone owned by one weapon copy; past <paramref name="cap"/> the oldest of that copy ends.</summary>
    internal void AddWeaponZone(int owner, int weapon, float x, float y, float radius, float seconds, float damagePerTick, int cap, int slot, bool aimed = false)
    {
        int zone = AddCircleZone(hostile: false, x, y, radius, damagePerTick, (int)MathF.Round(seconds * SimConstants.TickRate), owner, weapon);
        ZoneState added = _zones[^1];
        added.Copy = owner * 8 + Math.Max(0, slot) + 1; // one tick timer per enemy per weapon copy (BUG-0002)
        added.Aimed = aimed; // G16: the placing shot's flag
        _zones[^1] = added;
        long key = ((long)owner << 40) | ((long)slot << 32) | (uint)weapon;
        _weaponZones.Add((key, zone));
        var mine = _weaponZones.FindAll(z => z.Key == key && _zones.Exists(live => live.Id == z.Zone));
        while (cap > 0 && mine.Count > cap)
        {
            int oldest = mine[0].Zone;
            _zones.RemoveAll(z => z.Id == oldest);
            _weaponZones.Remove(mine[0]);
            mine.RemoveAt(0);
        }
        _weaponZones.RemoveAll(z => !_zones.Exists(live => live.Id == z.Zone));
    }

    /// <summary>The weapon-delivery context: one weapon copy of one player, reused.</summary>
    private sealed class WeaponRunner(World world) : Weapons.IWeaponContext
    {
        private int _slot;

        public float AttackRate
        {
            get
            {
                float bonus = _slot < world._loadout[Owner].Count ? world.AttackSpeed(Owner, _slot) : 0f;
                return world._content.WeaponList[Weapon].Stats.AttacksPerSecond * (1f + bonus);
            }
        }

        public void Begin(int owner, int slot, int weapon, float range, bool byHand, float aimX, float aimY)
        {
            Extra = false;
            OnFallback = false;
            TargetEnemy = -1;
            Owner = owner;
            _slot = slot;
            Weapon = weapon;
            Range = range;
            ByHand = byHand;
            AimX = aimX;
            AimY = aimY;
        }

        public ContentSet Content => world._content;
        public int Tick => world.Tick;
        public int Owner { get; private set; }
        public int Weapon { get; private set; }
        public float X => world._x[Owner];
        public float Y => world._y[Owner];
        public float Range { get; private set; }
        public bool ByHand { get; private set; }
        public bool OnFallback { get; set; }
        public int TargetEnemy { get; set; }
        public bool ClearShot(float x, float y) => world._arena.ShotClear(X, Y, x, y);
        /// <summary>Hits from here are extra copies (Hydra Gland lobs): no weapon effects, half coefficient.</summary>
        public bool Extra { get; set; }
        public float AimX { get; private set; }
        public float AimY { get; private set; }
        public ref Pcg32 Random => ref world.Rng.System(RngSystem.Combat);

        private long MemoryKey(int key) => ((long)Owner << 48) | ((long)_slot << 40) | (uint)key;

        public int LastHitTick(int key) => world._weaponMemory.TryGetValue(MemoryKey(key), out int t) ? t : int.MinValue / 2;
        public void SetLastHitTick(int key, int tick) => world._weaponMemory[MemoryKey(key)] = tick;

        public void Cycle() => world.WeaponCycle(Owner, Weapon);

        public bool NearestEnemy(float range, out int enemyId, out float x, out float y)
        {
            int i = world.NearestEnemy(X, Y, range);
            if (world.IsAutoWeapon(Weapon)) i = world.PreferFocus(Owner, X, Y, range, i); // Targeting Eye
            enemyId = i >= 0 ? world._enemies[i].Id : -1;
            x = i >= 0 ? world._enemies[i].X : 0f;
            y = i >= 0 ? world._enemies[i].Y : 0f;
            return i >= 0;
        }

        public (float X, float Y) EnemyPosition(int enemyId) =>
            world._enemyIndexById.TryGetValue(enemyId, out int i) ? (world._enemies[i].X, world._enemies[i].Y) : (X, Y);

        public IReadOnlyList<int> NearestEnemies(float x, float y, float range, int count)
        {
            var found = new List<(float D2, int Id)>();
            float r2 = range * range;
            foreach (EnemyState e in world._enemies)
            {
                if (e.Away) continue;
                float dx = e.X - x, dy = e.Y - y, d2 = dx * dx + dy * dy;
                if (d2 <= r2 && world._arena.ShotClear(x, y, e.X, e.Y)) found.Add((d2, e.Id));
            }
            found.Sort((a, b) => a.D2 != b.D2 ? a.D2.CompareTo(b.D2) : a.Id.CompareTo(b.Id));
            // Targeting Eye: the focus target is always one of an auto weapon's picks when it's in reach (Tesla arcs).
            if ((world.SentAt(Owner, Weapon) ?? (world.IsAutoWeapon(Weapon) ? world.FocusOf(Owner) : null)) is int focus)
            {
                int at = found.FindIndex(f => f.Id == focus);
                if (at > 0) { var f = found[at]; found.RemoveAt(at); found.Insert(0, f); }
            }
            var ids = new List<int>(Math.Min(count, found.Count));
            for (int k = 0; k < Math.Min(count, found.Count); k++) ids.Add(found[k].Id);
            return ids;
        }

        public void Projectile(float dirX, float dirY, int pierce = 0, float fromX = float.NaN, float fromY = float.NaN)
        {
            WeaponDef weapon = world._content.WeaponList[Weapon];
            float speed = weapon.Stats.ProjectileSpeed, x = float.IsNaN(fromX) ? X : fromX, y = float.IsNaN(fromY) ? Y : fromY;
            world._projectiles.Add(new ProjectileState
            {
                X = x, Y = y, PrevX = x, PrevY = y, VX = dirX * speed, VY = dirY * speed,
                Life = (int)MathF.Ceiling(Range / speed * SimConstants.TickRate),
                Owner = Owner, Weapon = Weapon, Aimed = ByHand, Pierce = pierce, LastHit = -1, Slot = _slot,
            });
        }

        /// <summary>The firing slot's tier on the shared damage curve (M2 Issue 10).</summary>
        private float TierScale => world.TierDamage(Owner, _slot);

        public float HitEnemy(int enemyId, float damageScale = 1f, int extraStatusStacks = 0, float fromX = float.NaN, float fromY = float.NaN)
        {
            if (!world._enemyIndexById.TryGetValue(enemyId, out int i)) return 0f;
            EnemyState e = world._enemies[i];
            world._events.Add(new SimEvent(SimEventType.Attack, Owner, enemyId, float.IsNaN(fromX) ? X : fromX, float.IsNaN(fromY) ? Y : fromY, 0f, Weapon, e.X, e.Y));
            return world.HitEnemyAt(i, Owner, Weapon, ByHand, damageScale * TierScale, extraStatusStacks, e.X, e.Y);
        }

        public int HitLine(float dirX, float dirY, float length, float width, int maxTargets, float damageScale = 1f, float pull = 0f, float pullTo = 0f)
        {
            float reach = length;
            // Stop at the first wall along the line.
            for (float t = 0.5f; t <= length; t += 0.5f)
                if (world._arena.StopsShot(X + dirX * t, Y + dirY * t)) { reach = t; break; }
            if (reach < length && world._arena.BreakableAt(X + dirX * reach, Y + dirY * reach) is int cover && cover >= 0)
                world.DamageCover(cover, world._content.WeaponList[Weapon].Stats.Damage * damageScale * TierScale); // a beam chips cover too
            var hits = new List<(float Along, int Index)>();
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState e = world._enemies[i];
                if (e.Away) continue;
                float dx = e.X - X, dy = e.Y - Y, along = dx * dirX + dy * dirY, across = MathF.Abs(-dx * dirY + dy * dirX);
                float r = world.EnemyRadius(e);
                if (along >= 0f && along <= reach + r && across <= width / 2f + r) hits.Add((along, i));
            }
            hits.Sort((a, b) => a.Along != b.Along ? a.Along.CompareTo(b.Along) : a.Index.CompareTo(b.Index));
            int n = Math.Min(maxTargets, hits.Count);
            float endAlong = n > 0 && n == maxTargets ? hits[n - 1].Along : reach;
            world._events.Add(new SimEvent(SimEventType.Attack, Owner, -1, X, Y, 0f, Weapon, X + dirX * endAlong, Y + dirY * endAlong, Flags: ByHand ? SimEventFlags.ByHand : 0));
            for (int k = 0; k < n; k++) world.HitEnemyAt(hits[k].Index, Owner, Weapon, ByHand, damageScale * TierScale, 0, world._enemies[hits[k].Index].X, world._enemies[hits[k].Index].Y, Extra);
            for (int k = 0; k < n && pull > 0f; k++) world.PullEnemy(hits[k].Index, X, Y, pull, pullTo);
            return n;
        }

        public int HitCone(float dirX, float dirY, float range, float halfAngleRadians, int maxTargets, float damageScale = 1f, float knockback = 0f)
        {
            var hits = new List<(float D2, int Index)>();
            float cos = SimMath.Cos(halfAngleRadians);
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState e = world._enemies[i];
                if (e.Away) continue;
                float dx = e.X - X, dy = e.Y - Y, d2 = dx * dx + dy * dy, r = world.EnemyRadius(e);
                if (d2 > (range + r) * (range + r)) continue;
                float d = SimMath.Sqrt(d2);
                if (d > r && (dx * dirX + dy * dirY) / d < cos) continue;
                if (!world._arena.ShotClear(X, Y, e.X, e.Y)) continue;
                hits.Add((d2, i));
            }
            hits.Sort((a, b) => a.D2 != b.D2 ? a.D2.CompareTo(b.D2) : a.Index.CompareTo(b.Index));
            world._events.Add(new SimEvent(SimEventType.Attack, Owner, -1, X, Y, halfAngleRadians, Weapon, X + dirX * range, Y + dirY * range, Flags: ByHand ? SimEventFlags.ByHand : 0)); // Issue 23: the client greys fallback streaks
            int n = Math.Min(maxTargets, hits.Count);
            for (int k = 0; k < n; k++) world.HitEnemyAt(hits[k].Index, Owner, Weapon, ByHand, damageScale * TierScale, 0, world._enemies[hits[k].Index].X, world._enemies[hits[k].Index].Y);
            for (int k = 0; k < n && knockback > 0f; k++)
            {
                ref EnemyState e = ref CollectionsMarshal.AsSpan(world._enemies)[hits[k].Index];
                if (!e.Dead) world.PushEnemy(ref e, e.X - dirX, e.Y - dirY, knockback, Owner, Weapon); // everyone the same way: a lane
                else world.KnockedOver(e, e.X - dirX, e.Y - dirY, knockback, Owner);
            }
            return n;
        }

        public void Push(int enemyId, float distance)
        {
            if (!world._enemyIndexById.TryGetValue(enemyId, out int i)) return;
            ref EnemyState e = ref CollectionsMarshal.AsSpan(world._enemies)[i];
            if (!e.Dead) world.PushEnemy(ref e, X, Y, distance, Owner, Weapon);
            else world.KnockedOver(e, X, Y, distance, Owner);
        }

        public int HitCircle(float x, float y, float radius, float damageScale = 1f, float coreRadius = 0f, int coreExtraStacks = 0)
        {
            radius *= world.BlastSize(Owner);
            var hits = new List<(int Index, int Extra)>();
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState e = world._enemies[i];
                if (e.Away) continue;
                float dx = e.X - x, dy = e.Y - y, d2 = dx * dx + dy * dy, r = world.EnemyRadius(e);
                if (d2 > (radius + r) * (radius + r)) continue;
                hits.Add((i, coreRadius > 0f && d2 <= coreRadius * coreRadius ? coreExtraStacks : 0));
            }
            world._events.Add(new SimEvent(SimEventType.Attack, Owner, -1, x, y, -radius, Weapon, x, y)); // negative amount = a burst ring
            foreach ((int i, int extra) in hits) world.HitEnemyAt(i, Owner, Weapon, ByHand, damageScale * TierScale, extra, world._enemies[i].X, world._enemies[i].Y, Extra);
            return hits.Count;
        }

        public void Lob(float targetX, float targetY, float speed, Weapons.LobLanding landing, string? kind = null)
        {
            float dx = targetX - X, dy = targetY - Y, d = SimMath.Sqrt(dx * dx + dy * dy);
            (float tx, float ty) = world._arena.Resolve(targetX, targetY, 0.1f);
            world._deployables.Add(new DeployableState
            {
                Kind = world.DeployKind(kind, Weapons.LobDeployable.BehaviourId),
                FromX = X, FromY = Y, X = tx, Y = ty, Duration = Math.Max(6, (int)MathF.Round(d / MathF.Max(1f, speed) * SimConstants.TickRate)),
                Owner = Owner, Weapon = Weapon, Aimed = ByHand, Data = landing, Slot = _slot,
            });
        }

        public void Zone(float x, float y, float radius, float seconds, float damagePerTick, int cap, int intervalTicks = 0) =>
            world.AddWeaponZone(Owner, Weapon, x, y, radius * world.BlastSize(Owner), seconds, damagePerTick * TierScale, cap, _slot, ByHand);

        public void PlaceMine(float x, float y, int armTicks, float triggerRadius, float burstRadius, int cap, string? kind = null)
        {
            (x, y) = world._arena.Resolve(x, y, 0.3f);
            int k = world.DeployKind(kind, Weapons.MineDeployable.BehaviourId);
            world._deployables.Add(new DeployableState { Kind = k, Owner = Owner, Weapon = Weapon, Slot = _slot, X = x, Y = y, ArmTicks = armTicks, TriggerRadius = triggerRadius, BurstRadius = burstRadius, Aimed = ByHand });
            world._deployables.Trim(k, Owner, _slot, cap);
        }

        public (float X, float Y) Drone(float orbitRadius, string? kind = null)
        {
            int k = world.DeployKind(kind, Weapons.DroneDeployable.BehaviourId);
            float angle = (world.Tick * 0.035f) + _slot * 1.3f;
            (float cx, float cy, orbitRadius) = world.DronePost(Owner, orbitRadius); // round their owner, or round what they were sent at
            float tx = cx + SimMath.Cos(angle) * orbitRadius, ty = cy + SimMath.Sin(angle) * orbitRadius;
            int found = world._deployables.FindCopy(k, Owner * 8 + _slot);
            (float X, float Y) at = found >= 0 ? (world._deployables.Bucket(k)[found].X, world._deployables.Bucket(k)[found].Y) : (tx, ty);
            float dx = tx - at.X, dy = ty - at.Y, d = SimMath.Sqrt(dx * dx + dy * dy), step = 9f * SimConstants.TickSeconds;
            at = d <= step ? (tx, ty) : (at.X + dx / d * step, at.Y + dy / d * step);
            world._deployables.Upsert(new DeployableState { Kind = k, Owner = Owner, Weapon = Weapon, Slot = _slot, X = at.X, Y = at.Y });
            return at;
        }

        public bool Turret(float leash, int setUpTicks, string? kind, out float x, out float y)
        {
            int k = world.DeployKind(kind, Weapons.TurretDeployable.BehaviourId);
            int found = world._deployables.FindCopy(k, Owner * 8 + _slot);
            if (found >= 0)
            {
                DeployableState d = world._deployables.Bucket(k)[found];
                float dx = d.X - X, dy = d.Y - Y;
                (x, y) = (d.X, d.Y);
                if (d.Weapon == Weapon && dx * dx + dy * dy <= leash * leash) return d.ArmTicks <= 0;
            }
            float side = _slot * 2.4f; // beside its owner, each slot on its own side: two turrets never share a spot
            (x, y) = world._arena.Resolve(X + SimMath.Cos(side) * 0.8f, Y + SimMath.Sin(side) * 0.8f, 0.4f);
            world._deployables.Upsert(new DeployableState { Kind = k, Owner = Owner, Weapon = Weapon, Slot = _slot, X = x, Y = y, ArmTicks = setUpTicks, Duration = setUpTicks });
            return setUpTicks <= 0;
        }

        public bool Leech(Weapons.LeechParams leech, float x, float y, float range) => world.LaunchLeech(Owner, _slot, Weapon, leech, x, y, range);

        public void Fuse(float x, float y, int ticks, float burstRadius, string? kind = null) => world._deployables.Add(new DeployableState
        {
            Kind = world.DeployKind(kind, Weapons.FuseDeployable.BehaviourId), Owner = Owner, Weapon = Weapon, Slot = _slot, X = x, Y = y, Duration = ticks, BurstRadius = burstRadius, Aimed = ByHand,
        });

        public void FaceTurret(float dirX, float dirY, string? kind = null)
        {
            int k = world.DeployKind(kind, Weapons.TurretDeployable.BehaviourId), found = world._deployables.FindCopy(k, Owner * 8 + _slot);
            if (found < 0) return;
            List<DeployableState> bucket = world._deployables.Bucket(k);
            DeployableState d = bucket[found];
            (d.FromX, d.FromY) = (dirX, dirY);
            bucket[found] = d;
        }

        public void Marker(float x, float y) => world._markers.Add((Owner, Weapon, x, y));
    }

    /// <summary>The lowest-index living enemy overlapping a projectile at (x, y), via the grid; -1 if none.</summary>
    private int FirstHit(ReadOnlySpan<EnemyState> enemies, float x, float y)
    {
        int found = -1;
        (int gc, int gr) = _grid.CellOf(x, y);
        for (int r = Math.Max(0, gr - 1); r <= Math.Min(_grid.Rows - 1, gr + 1); r++)
            for (int c = Math.Max(0, gc - 1); c <= Math.Min(_grid.Columns - 1, gc + 1); c++)
                foreach (int j in _grid.Cell(c, r))
                {
                    if ((found >= 0 && j >= found) || enemies[j].Away) continue;
                    float reach = ProjectileRadius + EnemyRadius(enemies[j]);
                    float dx = enemies[j].X - x, dy = enemies[j].Y - y;
                    if (dx * dx + dy * dy < reach * reach) found = j;
                }
        return found;
    }

    private int FirstHitBruteForce(ReadOnlySpan<EnemyState> enemies, float x, float y)
    {
        for (int j = 0; j < enemies.Length; j++)
        {
            if (enemies[j].Away) continue;
            float reach = ProjectileRadius + EnemyRadius(enemies[j]);
            float dx = enemies[j].X - x, dy = enemies[j].Y - y;
            if (dx * dx + dy * dy < reach * reach) return j;
        }
        return -1;
    }

    /// <summary>Damage-over-time ticks. A DoT tick is a root event with proc coefficient 0: it can kill but never triggers on-hit.</summary>
    private void TickStatuses()
    {
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            StatusSlot?[]? slots = e.Statuses;
            if (e.Dead || slots == null) continue;
            for (int s = 0; s < slots.Length && !e.Dead; s++)
            {
                StatusSlot? slot = slots[s];
                if (slot == null) continue;
                if (_statusIntervalTicks[s] > 0 && --slot.TickTimer <= 0)
                {
                    slot.TickTimer += _statusIntervalTicks[s];
                    DamageTick(ref e, slot);
                }
                if (_content.Statuses[s].HoldWhileFrozen && FrozenOrFrosted(e)) slot.RemainingTicks = Math.Max(slot.RemainingTicks, _statusDurationTicks[s] + 1);
                if (--slot.RemainingTicks <= 0) slots[s] = null;
            }
        }
    }

    private void DamageTick(ref EnemyState e, StatusSlot slot)
    {
        if (Immune(e) && !e.Under) return; // statuses keep their timers but deal nothing while immune (underground they do: it can't shake them off)
        StatusDef def = _content.Statuses[slot.Status];
        float armorFactor = DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(e));
        // Per owner (index 0 = no owner, 1-4 = slots): damage this tick and their newest stack, for kill credit.
        Span<float> byOwner = stackalloc float[SimConstants.MaxPlayers + 1];
        Span<int> newest = stackalloc int[SimConstants.MaxPlayers + 1];
        Span<int> newestWeapon = stackalloc int[SimConstants.MaxPlayers + 1];
        newest.Fill(-1);
        float total = 0f;
        foreach (StatusStack st in slot.StackList)
        {
            float d = st.DamagePerSecond / def.TicksPerSecond * armorFactor;
            int o = st.Owner + 1;
            byOwner[o] += d;
            if (st.Order > newest[o])
            {
                newest[o] = st.Order;
                newestWeapon[o] = st.Weapon;
            }
            total += d;
        }
        if (total <= 0f) return;

        // Kill credit (interactions.md §5.7): the owner whose stacks dealt the most this tick; ties go to the newest stack.
        int best = -1;
        for (int o = 0; o < byOwner.Length; o++)
        {
            if (newest[o] < 0) continue;
            if (best < 0 || byOwner[o] > byOwner[best] || (byOwner[o] == byOwner[best] && newest[o] > newest[best])) best = o;
        }
        int credit = best - 1;

        total = AbsorbShield(ref e, total); // DoT hits the bubble first
        e.Hp -= total;
        _events.Add(new SimEvent(SimEventType.StatusTick, credit, e.Id, e.X, e.Y, total));
        if (e.Hp > 0f) return;

        if (ProcLog.Enabled)
        {
            var parts = new List<string>();
            for (int o = 1; o < byOwner.Length; o++)
                if (newest[o] >= 0) parts.Add(Fmt($"{PlayerName(o - 1)} {byOwner[o]:0.##}"));
            ProcLog.Add(Tick, 0, Fmt($"{def.Id} tick kills enemy#{e.Id} → credit {PlayerName(credit)}{(IsOutSafe(credit) ? " (out)" : "")} (this tick: {string.Join(", ", parts)})"));
        }
        var dotEvent = new EffectEvent("", 0, credit, credit >= 0 ? newestWeapon[best] : -1, e.Id, e.X, e.Y, total, 0f);
        Kill(ref e, credit, dotEvent.Weapon, dotEvent);
    }

    /// <summary>An enemy dies: Kill event for the credited player, then on-kill and on-death at the cause's depth + 1.</summary>
    /// <summary>An objective target breaks (a vent shuts): gone, with no credit, rewards or death effects.</summary>
    private void ShutObjective(ref EnemyState e)
    {
        if (e.Dead) return;
        e.Dead = true;
        _events.Add(new SimEvent(SimEventType.Kill, -1, e.Id, e.X, e.Y, 0f, -1));
    }

    private void Kill(ref EnemyState e, int credit, int weapon, in EffectEvent cause, bool fell = false)
    {
        if (e.Dead) return;
        if (IsObjectiveTarget(e)) { ShutObjective(ref e); return; } // follow-ups, zones, DoTs: still no credit
        if (BossHoldsThreshold(ref e)) return; // a boss with phases left (or shielded) doesn't die: it clamps
        bool frozenAtDeath = FrozenOrFrosted(e); // Shard Spine: frozen when the killing damage resolved
        e.Dead = true;
        // Death effects from behaviours (a Bloater's burst), before the enemy leaves the list.
        if (!fell && e.Behaviour != null && _enemyIndexById.TryGetValue(e.Id, out int index))
        {
            IReadOnlyList<Enemies.CompiledBehaviour> behaviours = _content.EnemyBehaviours(e.Def);
            for (int b = 0; b < behaviours.Count; b++)
            {
                _enemyRunner.Begin(index, behaviours[b].Behaviour, b);
                behaviours[b].Behaviour.OnKilled(behaviours[b].Params, ref e.Behaviour[b], _enemyRunner);
            }
        }
        if (!fell && e.Elite >= 0 && _content.EliteTraits[e.Elite].DeathBurst is EliteDeathBurstDef burst) EliteDeathBurst(e, burst);
        _events.Add(new SimEvent(SimEventType.Kill, credit, e.Id, e.X, e.Y, 0f, weapon));
        if (ProcLog.Enabled) // M5 Issue 4: who got the kill (reactions, DoTs and summons credit their owner, out or not)
            ProcLog.Add(Tick, cause.Depth, Fmt($"kill enemy#{e.Id} → credit {(credit >= 0 ? PlayerName(credit) : "none")}{(IsOutSafe(credit) ? " (out)" : "")} · via {(cause.Trigger.Length > 0 ? cause.Trigger : cause.ProcCoefficient == 0f ? "DoT" : "hit")}"));
        KillRewards(e);
        MaybeDropHeal(e, credit);
        // Amount = the killing hit after step 4 (a reaction kill: its triggering hit), for effects that scale from it.
        var follow = new EffectEvent(Triggers.OnKill, 0, credit, weapon, e.Id, e.X, e.Y, MathF.Max(0f, cause.Amount), 1f, cause.Chain,
                                     Aimed: cause.Aimed, TargetFrozen: frozenAtDeath);
        _queue.RaiseFollowUp(cause, follow);
        _queue.RaiseFollowUp(cause, follow with { Trigger = Triggers.OnDeath });
    }

    /// <summary>
    /// Explosive elite (elite-explosive.md): a ring telegraph for the fuse, then a burst on players only (untargeted).
    /// Off screen at death (centre not ≥ inset inside the sim's camera frame) → it fizzles.
    /// </summary>
    private void EliteDeathBurst(in EnemyState e, EliteDeathBurstDef b)
    {
        if (!OnScreen(e.X, e.Y)) return;
        float radius = b.Radius;
        foreach ((string tag, float r) in b.RadiusByTag)
            if (Array.IndexOf(EnemyTags(e), tag) >= 0) radius = MathF.Max(radius, r);
        int windup = _scaling.AttackTelegraph(b.FuseTicks);
        var t = new TelegraphState
        {
            Id = _nextTelegraphId++, EnemyId = -1, Shape = TelegraphShape.Circle, X = e.X, Y = e.Y, DirX = 0f, DirY = 1f,
            Length = radius, StartTick = Tick, ImpactTick = Tick + windup,
        };
        _telegraphs.Add(t);
        _pendingBursts.Add((t.Id, _scaling.EnemyDamage(b.Damage), DamageKind.Hit));
        _events.Add(new SimEvent(SimEventType.Telegraph, -1, e.Id, e.X, e.Y, windup));
    }

    /// <summary>The shared "on screen" test (G13): the point is at least the inset inside the sim's camera frame.</summary>
    public bool OnScreen(float x, float y)
    {
        CameraFrame f = CameraTarget;
        float inset = _content.Combat.OnScreenInset;
        return MathF.Abs(x - f.CenterX) <= f.Width * 0.5f - inset && MathF.Abs(y - f.CenterY) <= f.Depth * 0.5f - inset;
    }

    /// <summary>Wave timer, spawns from the pool at the arena edge, then the objective plug-in's verdict.</summary>
    private void TickWave(CompiledWave wave)
    {
        foreach (SimEvent e in _events)
            if (e.Type == SimEventType.Kill && !_children.Contains(e.EntityId)) _waveKills++; // a child (a Splitling) isn't quota
        if (_waveResult.Status != ObjectiveStatus.Running) return;
        if (++_waveTicks == 1) StartCharacterWave(); // The Gambler's bonus, Twin's link whole again

        _spawner.Tick(wave);

        TickSecondWinds();
        int revived = TickMarkerRevives(); // 2P+ channels; completions apply after the objective (a win the same tick aborts them)
        int up = PlayersUpOrReturning() + System.Numerics.BitOperations.PopCount((uint)revived); // a pending second wind or completing revive isn't a wipe
        // Same-tick order (core-loop.md, G19): the objective first, so a win and a wipe on one tick is a win; then the
        // wipe check (a core rule, never an objective's); then the hard limit. Ties go to the players.
        TickShareHurts(); // last tick's gas (share-hurting features), before the director moves it
        _objZones.Clear();
        _spots.Clear();
        if (wave.Objective is IObjectiveDirector director) director.Tick(wave.ObjectiveParams, ref _objState, _objWorld); // M3: Hunt, Hold …
        var ctx = new ObjectiveContext(_waveTicks, _waveKills, _waveSpawned, _enemies.Count, up, Setup.PlayerCount, _objState, MarkedAlive, _scaling, BossDirectorStatus(up));
        _waveResult = wave.Objective.Evaluate(wave.ObjectiveParams, ctx);
        if (_waveResult.Status == ObjectiveStatus.Running && revived != 0) ApplyMarkerRevives(revived); // ties with a wipe go to the players
        if (_waveResult.Status == ObjectiveStatus.Running && up == 0)
            _waveResult = new ObjectiveResult(ObjectiveStatus.Failed, "Everyone is out");
        if (_waveResult.Status == ObjectiveStatus.Running && _waveTicks >= wave.Def.HardLimitSeconds * SimConstants.TickRate)
        {
            // The hard limit (Q-063): the wave fails, the run goes on to the break; the branch reward is lost (Issue 9).
            _waveTimedOut = true;
            _waveResult = new ObjectiveResult(ObjectiveStatus.Failed, "Time's up: wave failed");
        }
        if (_waveResult.Status == ObjectiveStatus.Success || _waveTimedOut) EndWaveCleanup();
        if (_waveResult.Status != ObjectiveStatus.Running) OnRunWaveEnded();
    }

    /// <summary>Enemies about to appear (a floor marker shows first). They count toward the alive cap.</summary>
    public ReadOnlySpan<SpawnMarker> SpawnMarkers => _spawner.Markers;

    /// <summary>Threat the wave's budget has spent so far, and the ticks it spent at the alive cap (bots report both).</summary>
    public float WaveThreatSpent => _spawner.ThreatSpent;
    public int WaveCappedTicks => _spawner.CappedTicks;

    /// <summary>The budget's target spend now (the curve x the total), or 0 without a budget wave.</summary>
    public float WaveThreatTarget => _wave?.Def.Spawns.Budget is WaveBudgetDef ? _spawner.Target : 0f;

    /// <summary>The wave's alive cap for this run's player count.</summary>
    public int WaveAliveCap => _wave?.Def.Spawns.Budget is WaveBudgetDef b ? _scaling.ByPlayers(b.MaxAlive) : _wave?.Def.Spawns.MaxAlive ?? 0;

    /// <summary>Immune right now: a closed shell or a boss breather (interactions §11.8): no damage, hits, statuses or targeting.</summary>
    private static bool Immune(in EnemyState e) => ShellShut(e) || e.BreatherTicks > 0 || e.Under;

    /// <summary>A boss's shell is shut (its <c>immune</c> channel is set): no damage, statuses or hits; never auto-targeted.</summary>
    public static bool ShellShut(in EnemyState e) => e.Pattern?.Shell == true;

    /// <summary>
    /// Wave end (core-loop.md wave-end order): every enemy, bullet, telegraph, pending burst and spawn marker despawns
    /// with no effect, and the effect queue clears.
    /// </summary>
    private void EndWaveCleanup()
    {
        _enemies.Clear();
        _enemyIndexById.Clear();
        _enemyBullets.Clear();
        _telegraphs.Clear();
        _pendingBursts.Clear();
        _pendingPools.Clear();
        ClearLeashes();
        _spawner.ClearMarkers();
        // Every zone despawns, friendly ones too: weapon clouds and pools, Frostbite and Frost Treads patches, spore clouds
        // (core-loop.md "What stops at wave end"); their tick timers go with them.
        _zones.Clear();
        _zoneNextTick.Clear();
        _copyNextTick.Clear();
        _queue.Clear();
        PullInCurrency();
        _heals.Clear(); // floor heals go unused (Q-108)
        // Player projectiles, lobs and mines in flight despawn with no impact (core-loop.md "What stops at wave end").
        _projectiles.Clear();
        _deployables.Clear(k => !k.Behaviour.KeptBetweenWaves);
    }

    private bool IsOutSafe(int slot) => slot >= 0 && _out[slot];

    private static string PlayerName(int slot) => slot >= 0 ? $"P{slot + 1}" : "nobody";

    private static string Fmt(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    /// <summary>FNV-1a hash of the full simulation state, for replay checkpoints and determinism tests.</summary>
    public ulong ComputeHash()
    {
        ulong h = StateHash.Seed;
        StateHash.Mix(ref h, Tick);
        StateHash.Mix(ref h, _nextEnemyId);
        StateHash.Mix(ref h, _nextStackOrder);
        Rng.MixInto(ref h);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _active[p]);
            StateHash.Mix(ref h, _out[p]);
            StateHash.Mix(ref h, _god[p]);
            StateHash.Mix(ref h, _hp[p]);
            StateHash.Mix(ref h, (int)_aim[p]);
            StateHash.Mix(ref h, _aimX[p]);
            StateHash.Mix(ref h, _aimY[p]);
            StateHash.Mix(ref h, _aimIdle[p]);
            StateHash.Mix(ref h, _dashLeft[p]);
            StateHash.Mix(ref h, _dashCooldown[p]);
            StateHash.Mix(ref h, _iframes[p]);
            StateHash.Mix(ref h, _dashX[p]);
            StateHash.Mix(ref h, _dashY[p]);
            StateHash.Mix(ref h, _x[p]);
            StateHash.Mix(ref h, _y[p]);
            StateHash.Mix(ref h, _loadout[p].Count);
            foreach (WeaponSlot ws in _loadout[p])
            {
                StateHash.Mix(ref h, ws.Weapon);
                StateHash.Mix(ref h, ws.Tier);
                StateHash.Mix(ref h, ws.EvolvedPoints);
                StateHash.Mix(ref h, ws.LockTarget);
                StateHash.Mix(ref h, ws.Cooldown);
                StateHash.Mix(ref h, ws.PartCooldown);
                StateHash.Mix(ref h, ws.VolleyLeft);
            }
            StateHash.Mix(ref h, _modifiers[p].Count);
            StateHash.Mix(ref h, _itemEffects[p].Count);
        }
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _mechState[p].Gauge);
            StateHash.Mix(ref h, _mechState[p].Active);
            StateHash.Mix(ref h, _mechState[p].Lockout);
            StateHash.Mix(ref h, _mechState[p].Latched ? 1 : 0);
        }
        foreach (EnemyState e in _enemies)
        {
            StateHash.Mix(ref h, e.Id);
            StateHash.Mix(ref h, e.Def);
            StateHash.Mix(ref h, e.X);
            StateHash.Mix(ref h, e.Y);
            StateHash.Mix(ref h, e.Hp);
            StateHash.Mix(ref h, e.FrozenTicks);
            StateHash.Mix(ref h, e.ShieldHp);
            StateHash.Mix(ref h, e.ShieldSource);
            StateHash.Mix(ref h, e.ShieldLockout);
            StateHash.Mix(ref h, e.StunTicks);
            StateHash.Mix(ref h, e.FreezeLockout);
            StateHash.Mix(ref h, e.ArmorBreak);
            StateHash.Mix(ref h, e.BossPhase);
            StateHash.Mix(ref h, e.BreatherTicks);
            // The old boss fields' bytes, in their old places (N1 Issue 9: they live in the pattern now), so every non-boss hash holds.
            StateHash.Mix(ref h, e.Pattern?.DamageTakenFrames ?? 0);
            StateHash.Mix(ref h, ShellShut(e) ? 1 : 0);
            StateHash.Mix(ref h, 0);
            StateHash.Mix(ref h, e.RewardThreat);
            StateHash.Mix(ref h, e.Pattern?.DamageTaken ?? 0f);
            StateHash.Mix(ref h, e.ArmorBreakTicks);
            StateHash.Mix(ref h, e.Target);
            StateHash.Mix(ref h, e.Elite);
            if (e.Under) StateHash.Mix(ref h, 1);
            if (e.HitBy != 0) StateHash.Mix(ref h, 1000 + e.HitBy);
            if (e.Parent != 0) StateHash.Mix(ref h, e.Parent);
            if (e.Cord >= 0) { StateHash.Mix(ref h, e.Cord); StateHash.Mix(ref h, e.CordOn ? 1 : 0); }
            if (e.Hooked) { StateHash.Mix(ref h, e.HookX); StateHash.Mix(ref h, e.HookY); StateHash.Mix(ref h, e.Drag); }
            if (e.HasSpot) { StateHash.Mix(ref h, e.SpotX); StateHash.Mix(ref h, e.SpotY); StateHash.Mix(ref h, e.Weight); StateHash.Mix(ref h, e.Sits ? 1 : 0); }
            if (e.RegenSeen != 0f) { StateHash.Mix(ref h, e.RegenSeen); StateHash.Mix(ref h, e.RegenWait); }
            if (e.ShieldX != 0f || e.ShieldY != 0f) { StateHash.Mix(ref h, e.ShieldX); StateHash.Mix(ref h, e.ShieldY); }
            e.Pattern?.MixInto(ref h); // patterned bosses only, so the legacy hashes stay the same
            if (e.Behaviour != null)
                foreach (Enemies.BehaviourState b in e.Behaviour)
                {
                    StateHash.Mix(ref h, b.Phase);
                    StateHash.Mix(ref h, b.Timer);
                    StateHash.Mix(ref h, b.Cooldown);
                    StateHash.Mix(ref h, b.Telegraph);
                    StateHash.Mix(ref h, b.A);
                    StateHash.Mix(ref h, b.B);
                    StateHash.Mix(ref h, b.C);
                    StateHash.Mix(ref h, b.DirX);
                    StateHash.Mix(ref h, b.DirY);
                }
            StateHash.Mix(ref h, e.ContactCooldown);
            if (e.Statuses == null) continue;
            foreach (StatusSlot? slot in e.Statuses)
            {
                if (slot == null) continue;
                StateHash.Mix(ref h, slot.Status);
                StateHash.Mix(ref h, slot.RemainingTicks);
                StateHash.Mix(ref h, slot.TickTimer);
                foreach (StatusStack st in slot.StackList)
                {
                    StateHash.Mix(ref h, st.Owner);
                    StateHash.Mix(ref h, st.Weapon);
                    StateHash.Mix(ref h, st.DamagePerSecond);
                    StateHash.Mix(ref h, st.Order);
                }
            }
        }
        foreach (ProjectileState p in _projectiles)
        {
            StateHash.Mix(ref h, p.X);
            StateHash.Mix(ref h, p.Y);
            StateHash.Mix(ref h, p.VX);
            StateHash.Mix(ref h, p.VY);
            StateHash.Mix(ref h, p.Life);
            StateHash.Mix(ref h, p.Owner);
            StateHash.Mix(ref h, p.Weapon);
            StateHash.Mix(ref h, p.Aimed);
        }
        _queue.MixInto(ref h);
        _flow.MixInto(ref h);
        StateHash.Mix(ref h, _nextZoneId);
        StateHash.Mix(ref h, _nextTelegraphId);
        _deployables.MixInto(ref h); // lobs, mines, drones: the bytes their old lists mixed, in the same order
        foreach (TelegraphState t in _telegraphs)
        {
            StateHash.Mix(ref h, t.Id);
            StateHash.Mix(ref h, t.X);
            StateHash.Mix(ref h, t.Y);
            StateHash.Mix(ref h, t.ImpactTick);
        }
        StateHash.Mix(ref h, _telegraphHits.Count);
        foreach ((long key, int until) in _reactionCooldown)
        {
            StateHash.Mix64(ref h, (ulong)key);
            StateHash.Mix(ref h, until);
        }
        foreach (EnemyBulletState b in _enemyBullets)
        {
            StateHash.Mix(ref h, b.X);
            StateHash.Mix(ref h, b.Y);
            StateHash.Mix(ref h, b.Life);
        }
        foreach (ZoneState z in _zones)
        {
            StateHash.Mix(ref h, z.Id);
            StateHash.Mix(ref h, z.X);
            StateHash.Mix(ref h, z.Y);
            StateHash.Mix(ref h, z.RemainingTicks);
            StateHash.Mix(ref h, z.HurtsEnemies ? 1 : 0);
            if (z.Aimed) StateHash.Mix(ref h, 1); // only when set, so content without hand-placed zones hashes as before
        }
        foreach ((long key, int next) in _copyNextTick)
        {
            StateHash.Mix64(ref h, (ulong)key);
            StateHash.Mix(ref h, next);
        }
        foreach ((long key, int next) in _zoneNextTick)
        {
            StateHash.Mix64(ref h, (ulong)key);
            StateHash.Mix(ref h, next);
        }
        foreach (SortedDictionary<int, int> counts in _statusHitCount)
            foreach ((int w, int n) in counts)
            {
                StateHash.Mix(ref h, w);
                StateHash.Mix(ref h, n);
            }
        StateHash.Mix(ref h, _waveTicks);
        StateHash.Mix(ref h, _waveKills);
        StateHash.Mix(ref h, _waveSpawned);
        _spawner.MixHash(ref h);
        StateHash.Mix(ref h, (int)_waveResult.Status);
        MixRunHash(ref h);
        MixReviveHash(ref h);
        MixExchangeHash(ref h);
        MixChargeHash(ref h);
        MixLeaveHash(ref h);
        MixBossGroupHash(ref h);
        MixChoiceHash(ref h);
        MixObjectiveHash(ref h);
        MixProgressionHash(ref h);
        MixHealHash(ref h);
        MixPickHash(ref h);
        MixExtrasHash(ref h);
        MixTuningHash(ref h);
        MixMutationHash(ref h);
        MixShopHash(ref h);
        MixImplantHash(ref h);
        MixBridgeHash(ref h);
        MixHybridHash(ref h);
        MixStrainHash(ref h);
        MixKeyedStatusHash(ref h);
        MixItemHash(ref h);
        return h;
    }

    private enum MoveClaim : byte { None, Hold, Flow, Direction, Guarded }

    /// <summary>Freeze (and later stun) cancels attacks: telegraphs drop, every behaviour goes back to idle.</summary>
    private void InterruptBehaviours(ref EnemyState e)
    {
        if (e.Pattern != null) InterruptPattern(ref e);
        if (e.Behaviour == null) return;
        // Every attack decal the enemy owns goes (bosses keep beams and rings outside Telegraph); live-floor stripes are the world's.
        int owner = e.Id;
        _telegraphs.RemoveAll(t => t.EnemyId == owner && !IsFeatureTelegraph(t.Id));
        for (int b = 0; b < e.Behaviour.Length; b++)
        {
            if (e.Behaviour[b].Telegraph >= 0) RemoveTelegraph(e.Behaviour[b].Telegraph);
            if (e.Behaviour[b].Phase != 0) e.Behaviour[b].Cooldown = Math.Max(e.Behaviour[b].Cooldown, 30);
            e.Behaviour[b].Phase = 0;
            e.Behaviour[b].Telegraph = -1;
        }
        e.Under = false;
        e.Cord = -1;
        e.CordOn = false;
        (e.Hooked, e.Drag) = (false, 0f);
    }

    private void RemoveTelegraph(int id)
    {
        for (int i = 0; i < _telegraphs.Count; i++)
            if (_telegraphs[i].Id == id)
            {
                _telegraphs.RemoveAt(i);
                return;
            }
    }

    private int TelegraphIndex(int id)
    {
        for (int i = 0; i < _telegraphs.Count; i++)
            if (_telegraphs[i].Id == id) return i;
        return -1;
    }

    /// <summary>Enemy bullets: fly, stop at walls, hit players (each bullet once).</summary>
    private void UpdateEnemyBullets()
    {
        Span<EnemyBulletState> bullets = CollectionsMarshal.AsSpan(_enemyBullets);
        for (int i = 0; i < bullets.Length; i++)
        {
            ref EnemyBulletState b = ref bullets[i];
            b.PrevX = b.X;
            b.PrevY = b.Y;
            b.X += b.VX * SimConstants.TickSeconds;
            b.Y += b.VY * SimConstants.TickSeconds;
            if (--b.Life <= 0 || _arena.StopsShot(b.X, b.Y))
            {
                int cover = _arena.BreakableAt(b.X, b.Y);
                if (cover >= 0) DamageCover(cover, b.Damage); // enemy fire breaks cover too
                b.Dead = true;
                continue;
            }
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p] || _out[p]) continue;
                float dx = _x[p] - b.X, dy = _y[p] - b.Y, r = PlayerRadius + b.Radius;
                if (dx * dx + dy * dy >= r * r) continue;
                DamagePlayer(p, b.Damage, b.EnemyId, b.Kind, targeted: true, from: (_x[p] - b.VX, _y[p] - b.VY)); // back along the shot (its shooter may be gone)
                b.Dead = true;
                break;
            }
        }
        _enemyBullets.RemoveAll(b => b.Dead);
    }

    /// <summary>The <see cref="Enemies.IEnemyContext"/> behaviours see; reused, one enemy at a time.</summary>
    private sealed partial class EnemyRunner(World world) : Enemies.IEnemyContext
    {
        private int _index;

        public MoveClaim Claim { get; private set; }
        public float ClaimX { get; private set; }
        public float ClaimY { get; private set; }
        public float ClaimSpeed { get; private set; }

        private Enemies.IEnemyBehaviour? _behaviour;

        private int _slot = -1;

        public void Begin(int index, Enemies.IEnemyBehaviour? behaviour = null, int slot = -1)
        {
            _index = index;
            _behaviour = behaviour;
            _slot = slot;
            Claim = MoveClaim.None;
            ClaimFly = false;
        }

        public void SetBehaviour(Enemies.IEnemyBehaviour behaviour, int slot)
        {
            _behaviour = behaviour;
            _slot = slot;
        }

        /// <summary>Token key of the running behaviour: enemy type and slot, + 1 (0 = holds no token).</summary>
        private int TokenKey => _slot < 0 ? 0
            : world._content.EnemyBehaviours(Me.Def)[_slot].TokenGroup is string group ? GroupKey(group) : world._content.BaseOf(Me.Def) * 64 + _slot + 1;

        /// <summary>A token group's key: below 0, the same for every enemy type in it.</summary>
        private static int GroupKey(string group)
        {
            int h = 17;
            foreach (char ch in group) h = unchecked(h * 31 + ch);
            return h | int.MinValue;
        }

        public bool OnScreen => world.OnScreen(Me.X, Me.Y);

        public bool CanStartAttack
        {
            get
            {
                if (!OnScreen) return false;
                if (_slot < 0 || world._content.EnemyBehaviours(Me.Def)[_slot].TokensPerTarget is not int tokens) return true;
                int target = Me.Target, key = TokenKey, held = 0;
                if (target < 0) return true;
                foreach (TelegraphState t in world._telegraphs)
                    if (t.TokenKey == key && t.TokenTarget == target) held++;
                if (world._leash[target] != null && world._leashToken[target] == key) held++; // a leash keeps its token
                return held < tokens;
            }
        }

        private ref EnemyState Me => ref CollectionsMarshal.AsSpan(world._enemies)[_index];

        public ContentSet Content => world._content;
        public int Tick => world.Tick;
        public int EnemyId => Me.Id;
        public float X => Me.X;
        public float Y => Me.Y;
        public float Radius => world.EnemyRadius(Me);
        public ref Pcg32 Random => ref world.Rng.System(RngSystem.EnemyAi);
        public (float HalfWidth, float HalfDepth) ArenaHalfSize => (world._arena.HalfWidth, world._arena.HalfDepth);

        public int LeashedPlayer(out float x, out float y)
        {
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (world._leash[p] != null && world._active[p] && !world._out[p]) { (x, y) = (world._x[p], world._y[p]); return p; }
            (x, y) = (0f, 0f);
            return -1;
        }

        public void TargetVelocity(out float vx, out float vy) => (vx, vy) = Me.Target < 0 ? (0f, 0f) : world.WalkVelocity(Me.Target);
        public float WalkSpeed => world._content.EnemyList[Me.Def].Stats.MoveSpeed;
        public void FaceShield(float dirX, float dirY) => (Me.ShieldX, Me.ShieldY) = (dirX, dirY);

        public bool TargetPair(float range, out float x, out float y)
        {
            (x, y) = (0f, 0f);
            int t = Me.Target, other = -1;
            if (t < 0) return false;
            float best = range * range;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (p == t || !world._active[p] || world._out[p]) continue;
                float dx = world._x[p] - world._x[t], dy = world._y[p] - world._y[t], d2 = dx * dx + dy * dy;
                if (d2 <= best) (best, other) = (d2, p);
            }
            if (other < 0) return false;
            (x, y) = ((world._x[t] + world._x[other]) / 2f, (world._y[t] + world._y[other]) / 2f);
            return true;
        }

        public bool TargetPlayer(out float x, out float y, out float distance)
        {
            int t = Me.Target;
            if (t >= 0 && world._active[t] && !world._out[t])
            {
                x = world._x[t];
                y = world._y[t];
                float tx = x - Me.X, ty = y - Me.Y;
                distance = SimMath.Sqrt(tx * tx + ty * ty);
                return true;
            }
            float best = float.MaxValue;
            x = y = 0f;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!world._active[p] || world._out[p]) continue;
                float dx = world._x[p] - Me.X, dy = world._y[p] - Me.Y, d2 = dx * dx + dy * dy;
                if (d2 >= best) continue;
                best = d2;
                x = world._x[p];
                y = world._y[p];
            }
            distance = best == float.MaxValue ? float.MaxValue : SimMath.Sqrt(best);
            return best != float.MaxValue;
        }

        public bool TargetPlayerExcluding(int excludeMask, out float x, out float y, out float distance, out int slot)
        {
            int cur = Me.Target; // the enemy's own pick (Threat-weighted) stands unless it is excluded
            if (cur >= 0 && world._active[cur] && !world._out[cur] && !world._left[cur] && (excludeMask & (1 << cur)) == 0)
            {
                (x, y, slot) = (world._x[cur], world._y[cur], cur);
                float tx = x - Me.X, ty = y - Me.Y;
                distance = SimMath.Sqrt(tx * tx + ty * ty);
                return true;
            }
            for (int pass = 0; pass < 2; pass++) // pass 0 honours the mask; pass 1 (everyone excluded) takes anyone
            {
                float best = float.MaxValue;
                slot = -1;
                x = y = 0f;
                for (int p = 0; p < SimConstants.MaxPlayers; p++)
                {
                    if (!world._active[p] || world._out[p] || world._left[p]) continue;
                    if (pass == 0 && (excludeMask & (1 << p)) != 0) continue;
                    float dx = world._x[p] - Me.X, dy = world._y[p] - Me.Y, d2 = dx * dx + dy * dy;
                    if (d2 >= best) continue;
                    best = d2;
                    (x, y, slot) = (world._x[p], world._y[p], p);
                }
                if (slot >= 0)
                {
                    distance = SimMath.Sqrt(best);
                    return true;
                }
            }
            (x, y, slot, distance) = (0f, 0f, -1, float.MaxValue);
            return false;
        }

        public bool ClearShot(float x, float y) => world._arena.ShotClear(Me.X, Me.Y, x, y);

        public void MoveToGuarded(float speedScale = 1f) => (Claim, ClaimDash, ClaimSpeed) = (MoveClaim.Guarded, false, speedScale);

        public bool GuardedInReach(out float distance)
        {
            bool any = world.NearestGuarded(Me.X, Me.Y, out _, out _, out _, out distance);
            distance -= world.EnemyRadius(Me);
            return any;
        }

        public void HurtGuarded(float damage) { if (world.NearestGuarded(Me.X, Me.Y, out int g, out _, out _, out _)) world.HurtGuarded(g, damage); }
        public int TicksSinceHit => Me.SinceHit;

        public void MoveAlongFlow(float speedScale = 1f)
        {
            Claim = MoveClaim.Flow;
            ClaimDash = false;
            ClaimSpeed = speedScale;
        }

        public bool ClaimDash { get; private set; }
        public bool ClaimFly { get; private set; }
        public void FlyOver() => ClaimFly = true;

        public void MoveDirection(float dx, float dy, float speed, bool dash = false)
        {
            float len = SimMath.Sqrt(dx * dx + dy * dy);
            Claim = MoveClaim.Direction;
            ClaimDash = dash;
            ClaimX = len > 1e-6f ? dx / len : 0f;
            ClaimY = len > 1e-6f ? dy / len : 0f;
            ClaimSpeed = speed;
        }

        public void Hold() => Claim = MoveClaim.Hold;

        public int BeginTelegraph(TelegraphShape shape, float dirX, float dirY, float length, float width, int windupTicks, int count = 0)
        {
            int windup = world._scaling.AttackTelegraph(windupTicks); // × the difficulty; the floor holds even at runtime
            var t = new TelegraphState
            {
                Id = world._nextTelegraphId++, EnemyId = Me.Id, Shape = shape, X = Me.X, Y = Me.Y, DirX = dirX, DirY = dirY,
                Length = length, Width = width, Count = count, StartTick = world.Tick, ImpactTick = world.Tick + windup,
                TokenKey = TokenKey, TokenTarget = Me.Target, // the attack holds its token until the telegraph ends (G23)
            };
            world._telegraphs.Add(t);
            world._events.Add(new SimEvent(SimEventType.Telegraph, -1, Me.Id, Me.X, Me.Y, windup));
            return t.Id;
        }

        public bool TelegraphReady(int telegraph)
        {
            int i = world.TelegraphIndex(telegraph);
            return i >= 0 && world.Tick >= world._telegraphs[i].ImpactTick;
        }

        public void SetTelegraphPhase(int telegraph, TelegraphPhase phase)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0) return;
            TelegraphState t = world._telegraphs[i];
            t.Phase = phase;
            world._telegraphs[i] = t;
        }

        public void SetTelegraphRing(int telegraph, float radius)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0) return;
            TelegraphState t = world._telegraphs[i];
            t.Ring = radius;
            world._telegraphs[i] = t;
        }

        public void SetTelegraphSweep(int telegraph, float from, float turn, int beams = 1)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0) return;
            TelegraphState t = world._telegraphs[i];
            t.SweepFrom = from;
            t.SweepTurn = turn;
            t.SweepBeams = Math.Max(1, beams);
            world._telegraphs[i] = t;
        }

        public void MoveTelegraph(int telegraph, float x, float y, float dirX, float dirY)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0) return;
            TelegraphState t = world._telegraphs[i];
            t.X = x;
            t.Y = y;
            t.DirX = dirX;
            t.DirY = dirY;
            world._telegraphs[i] = t;
        }

        public void DelayedBurst(float radius, int windupTicks, float damage, DamageKind kind) => DelayedBurstAt(Me.X, Me.Y, radius, windupTicks, damage, kind);

        public void DelayedBurstAt(float x, float y, float radius, int windupTicks, float damage, DamageKind kind)
        {
            int windup = world._scaling.AttackTelegraph(windupTicks);
            var t = new TelegraphState
            {
                Id = world._nextTelegraphId++, EnemyId = -1, Shape = TelegraphShape.Circle, X = x, Y = y, DirX = 0f, DirY = 1f,
                Length = radius, StartTick = world.Tick, ImpactTick = world.Tick + windup,
            };
            world._telegraphs.Add(t);
            world._pendingBursts.Add((t.Id, world._scaling.EnemyDamage(damage), kind));
            world._events.Add(new SimEvent(SimEventType.Telegraph, -1, Me.Id, Me.X, Me.Y, windup));
        }

        public void LobAt(float x, float y, float radius, int flightTicks, float damage, DamageKind kind, float poolRadius, int poolTicks, float poolDamage)
        {
            (x, y) = world._arena.Resolve(x, y, 0.1f); // never lands outside or inside a wall
            DelayedBurstAt(x, y, radius, flightTicks, damage, kind);
            int id = world._telegraphs[^1].Id;
            SetTelegraphFlight(id, Me.X, Me.Y, int.MaxValue);
            if (poolTicks > 0) world._pendingPools.Add((id, poolRadius, poolTicks, world._scaling.EnemyDamage(poolDamage), Me.Id));
        }

        public int TelegraphTicksLeft(int telegraph)
        {
            int i = world.TelegraphIndex(telegraph);
            return i < 0 ? 0 : Math.Max(0, world._telegraphs[i].ImpactTick - world.Tick);
        }

        public void SetTelegraphFlight(int telegraph, float fromX, float fromY, int airTicks)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0) return;
            TelegraphState t = world._telegraphs[i];
            (t.FromX, t.FromY) = (fromX, fromY);
            t.AirTicks = Math.Min(airTicks, t.ImpactTick - t.StartTick);
            world._telegraphs[i] = t;
        }

        public void TargetFacing(out float dirX, out float dirY)
        {
            int t = Me.Target;
            (dirX, dirY) = t < 0 || !world._active[t] ? (0f, 1f) : world._aim[t] != AimState.Fallback ? (world._aimX[t], world._aimY[t]) : (world._faceX[t], world._faceY[t]);
        }

        public bool BreakCover(float x, float y, float radius)
        {
            bool broke = false;
            for (int i = world._arena.BreakableAt(x, y, radius); i >= 0; i = world._arena.BreakableAt(x, y, radius))
            {
                world.DamageCover(i, world._arena.BreakableHp(i) + 1f);
                broke = true;
            }
            return broke;
        }

        public float RayLength(float dirX, float dirY, float max)
        {
            float len = SimMath.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 1e-6f) return max;
            dirX /= len;
            dirY /= len;
            float lo = 0f, hi = max;
            if (world._arena.ShotClear(Me.X, Me.Y, Me.X + dirX * max, Me.Y + dirY * max) && world._arena.InBounds(Me.X + dirX * max, Me.Y + dirY * max)) return max;
            for (int i = 0; i < 16; i++) // bisect to the first blocker (0.001 u at 40 u)
            {
                float mid = (lo + hi) * 0.5f;
                float ex = Me.X + dirX * mid, ey = Me.Y + dirY * mid;
                if (world._arena.ShotClear(Me.X, Me.Y, ex, ey) && world._arena.InBounds(ex, ey)) lo = mid;
                else hi = mid;
            }
            return lo;
        }

        public bool NearestAlly(out float x, out float y, out float distance)
        {
            float best = float.MaxValue;
            x = y = 0f;
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState o = world._enemies[i];
                if (i == _index || o.Dead || SharesBehaviour(o)) continue;
                float dx = o.X - Me.X, dy = o.Y - Me.Y, d2 = dx * dx + dy * dy;
                if (d2 >= best) continue;
                best = d2;
                x = o.X;
                y = o.Y;
            }
            distance = best == float.MaxValue ? float.MaxValue : SimMath.Sqrt(best);
            return best != float.MaxValue;
        }

        private bool SharesBehaviour(in EnemyState o)
        {
            if (_behaviour == null) return false;
            IReadOnlyList<Enemies.CompiledBehaviour> list = world._content.EnemyBehaviours(o.Def);
            for (int i = 0; i < list.Count; i++) // an index loop: no boxed enumerator per ally checked (perf review)
                if (ReferenceEquals(list[i].Behaviour, _behaviour)) return true;
            return false;
        }

        public int ShieldAllies(float radius, int maxTargets, float fraction, float min, float max, int lockoutTicks, float leash, string? priorityTag, string? excludeTag)
        {
            world._shieldLockoutDefault = lockoutTicks;
            world._shieldLeash[Me.Id] = leash;
            int already = 0;
            var candidates = new List<(int Index, bool Priority, float MaxHp, float D2)>();
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState o = world._enemies[i];
                if (o.ShieldSource == Me.Id && o.ShieldHp > 0f) already++;
                if (i == _index || o.Dead || o.ShieldHp > 0f || o.ShieldLockout > 0 || SharesBehaviour(o)) continue;
                string[] tags = world.EnemyTags(o);
                if (excludeTag != null && Array.IndexOf(tags, excludeTag) >= 0) continue;
                float dx = o.X - Me.X, dy = o.Y - Me.Y, d2 = dx * dx + dy * dy;
                if (d2 > radius * radius) continue;
                candidates.Add((i, priorityTag != null && Array.IndexOf(tags, priorityTag) >= 0, world._content.EnemyList[o.Def].Stats.Hp, d2));
            }
            candidates.Sort((a, b) => a.Priority != b.Priority ? (a.Priority ? -1 : 1)
                                     : a.MaxHp != b.MaxHp ? b.MaxHp.CompareTo(a.MaxHp)
                                     : a.D2 != b.D2 ? a.D2.CompareTo(b.D2) : a.Index.CompareTo(b.Index));
            int added = 0;
            Span<EnemyState> enemies = CollectionsMarshal.AsSpan(world._enemies);
            foreach ((int index, _, float maxHp, _) in candidates)
            {
                if (already + added >= maxTargets) break;
                ref EnemyState o = ref enemies[index];
                o.ShieldMax = o.ShieldHp = Math.Clamp(maxHp * fraction, min, max);
                o.ShieldSource = Me.Id;
                o.ShieldAway = 0;
                added++;
            }
            return added;
        }

        public int HitPlayersInTelegraph(int telegraph, float damage, DamageKind kind, float knockback = 0f, bool targeted = true)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0 || world.Tick < world._telegraphs[i].ImpactTick) return 0; // never before impact
            TelegraphState t = world._telegraphs[i];
            int hits = 0;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!world._active[p] || world._out[p] || !t.Contains(world._x[p], world._y[p], PlayerRadius)) continue;
                if (!world._telegraphHits.Add(((long)t.Id << 4) | (uint)p)) continue; // once per telegraph
                world.DamagePlayer(p, world._scaling.EnemyDamage(damage), Me.Id, kind, targeted);
                if (knockback > 0f && !world._out[p])
                {
                    float dx = world._x[p] - t.X, dy = world._y[p] - t.Y, d = MathF.Max(1e-4f, SimMath.Sqrt(dx * dx + dy * dy));
                    (float kx, float ky) = world._camera.ClampToWall(world.PlayerPositions(), p, world._x[p] + dx / d * knockback, world._y[p] + dy / d * knockback);
                    (world._x[p], world._y[p]) = world._arena.Resolve(kx, ky, PlayerRadius);
                }
                hits++;
            }
            return hits;
        }

        public void FireBullet(int telegraph, float dirX, float dirY, float speed, float damage, int lifeTicks, DamageKind kind, float radius = 0.2f)
        {
            if (!TelegraphReady(telegraph)) return;
            float len = SimMath.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 1e-6f) return;
            world._enemyBullets.Add(new EnemyBulletState
            {
                X = Me.X, Y = Me.Y, PrevX = Me.X, PrevY = Me.Y, VX = dirX / len * speed, VY = dirY / len * speed,
                Radius = radius, Damage = world._scaling.EnemyDamage(damage), Life = Math.Max(1, lifeTicks), EnemyId = Me.Id, Kind = kind,
            });
        }

        public void EndTelegraph(int telegraph) => world.RemoveTelegraph(telegraph);

        public void Die()
        {
            ref EnemyState e = ref Me;
            if (e.Dead) return;
            world.Kill(ref e, -1, -1, default);
        }

        public int BossPhase => Me.BossPhase;
        public int PlayerCount => world.Setup.PlayerCount;
        public RunScaling Scaling => world._scaling;
        public int PlayersUp
        {
            get
            {
                int n = 0;
                for (int p = 0; p < SimConstants.MaxPlayers; p++) if (world._active[p] && !world._out[p]) n++;
                return n;
            }
        }

        public int HitPlayersInRing(int telegraph, float inner, float outer, float damage, DamageKind kind)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0 || world.Tick < world._telegraphs[i].ImpactTick) return 0;
            TelegraphState t = world._telegraphs[i];
            t.Ring = (inner + outer) * 0.5f; // presentation: where the ring is now
            world._telegraphs[i] = t;
            int hits = 0;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!world._active[p] || world._out[p]) continue;
                float dx = world._x[p] - t.X, dy = world._y[p] - t.Y, d = SimMath.Sqrt(dx * dx + dy * dy);
                if (d + PlayerRadius < inner || d - PlayerRadius > outer) continue;
                if (!world._telegraphHits.Add(((long)t.Id << 4) | (uint)p)) continue; // once per telegraph
                world.DamagePlayer(p, world._scaling.EnemyDamage(damage), Me.Id, kind, targeted: false);
                hits++;
            }
            return hits;
        }

        public int HitPlayersNearBody(int telegraph, float reach, float damage, DamageKind kind)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0 || world.Tick < world._telegraphs[i].ImpactTick) return 0;
            TelegraphState t = world._telegraphs[i];
            EnemyState me = Me;
            int hits = 0;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!world._active[p] || world._out[p]) continue;
                float dx = world._x[p] - me.X, dy = world._y[p] - me.Y, r = reach + PlayerRadius;
                if (dx * dx + dy * dy > r * r) continue;
                if (!world._telegraphHits.Add(((long)t.Id << 4) | (uint)p)) continue;
                world.DamagePlayer(p, world._scaling.EnemyDamage(damage), me.Id, kind, targeted: true);
                hits++;
            }
            return hits;
        }

        public void SpawnAdd(string enemyId, float x, float y, int markerTicks)
        {
            (x, y) = world._arena.Resolve(x, y, world._content.Enemy(enemyId).Stats.Radius);
            world._spawner.Queue(world._content.EnemyIndex(enemyId), -1, x, y, world._scaling.EnemyHp(1f), Math.Max(1, world._scaling.SpawnMarker(markerTicks)));
        }

        public void SpawnChild(string enemyId, float x, float y, int markerTicks)
        {
            (x, y) = world._arena.Resolve(x, y, world._content.Enemy(enemyId).Stats.Radius);
            world._spawner.Queue(world._content.EnemyIndex(enemyId), -1, x, y, world.WaveEnemyHpScale, Math.Max(markerTicks, world._scaling.SpawnMarker(markerTicks)));
        }

        public int DeathBurstTicks => world.EliteBurstTicks(Me);

        public (float X, float Y) FreePoint(float minPlayerDistance) =>
            world.InsideSpawnPoint(ref world.Rng.System(RngSystem.EnemyAi), minPlayerDistance);

        public void AddFeature(string kind, float minX, float minY, float maxX, float maxY, int warnTicks, int liveTicks, float? damage = null)
        {
            int k = world._content.FeatureKindIndex(kind);
            FeatureKindDef? def = k >= 0 ? world._content.FeatureKinds[k] : null;
            // A boss hazard: its warning is scaled like an attack (its impact moves), its damage like an enemy's.
            float? scaled = damage is float d && def?.Hurts?.DamagePerTick != null ? world._scaling.EnemyDamage(d) : damage;
            world.AddFeature(new FeatureRequest(k, minX, minY, maxX, maxY, WarnTicks: warnTicks, LiveTicks: liveTicks, Owner: Me.Id, Damage: scaled, AttackWarning: true));
        }

        public void EndFeatures() => world.EndFeatures(Me.Id);
    }

    /// <summary>The <see cref="IStatusContext"/> status logic plug-ins see; reused, one call at a time.</summary>
    private sealed class StatusRunner(World world) : IStatusContext
    {
        private int _index;
        private EffectEvent? _cause;

        public ContentSet Content => world._content;
        public int EnemyId => world._enemies[_index].Id;
        public int Status { get; private set; }
        public int Stacks => world._enemies[_index].StatusStacks(Status);
        public int Owner { get; private set; }
        public EffectEvent? Cause => _cause;
        private int Weapon { get; set; }

        public void Run(CompiledStatusLogic logic, int enemyIndex, int status, int owner, int weapon, EffectEvent? cause)
        {
            _index = enemyIndex;
            Status = status;
            Owner = owner;
            Weapon = weapon;
            _cause = cause;
            logic.Logic.OnStacksAdded(logic.Params, this);
        }

        public bool EnemyHasTag(string tag) => Array.IndexOf(world.EnemyTags(world._enemies[_index]), tag) >= 0;

        public bool IsFrozen => world._enemies[_index].FrozenTicks > 0;

        public float OwnerStat(StatRole role) => world.RoleStat(Owner, role);

        public float FreezeDurationBonus =>
            Owner >= 0 && world._content.Stats.ByRole(StatRole.FreezeDuration) is StatDef f
                ? StatEvaluator.Evaluate(f, world._modifiers[Owner], Weapon >= 0 ? world.EffectiveTags(Owner, Weapon) : []).Value : 0f;
        public bool FreezeLockedOut => world._enemies[_index].FreezeLockout > 0;

        public void SetStacks(int stacks)
        {
            if (world._enemies[_index].Statuses?[Status] is not StatusSlot slot) return;
            while (slot.StackList.Count > Math.Max(0, stacks)) slot.StackList.RemoveAt(slot.StackList.Count - 1);
        }

        public void Freeze(int ticks, int refreezeMinTicks)
        {
            ref EnemyState e = ref CollectionsMarshal.AsSpan(world._enemies)[_index];
            if (e.FrozenTicks > 0 || e.FreezeLockout > 0) return;
            e.FrozenTicks = ticks;
            e.FreezeStatus = Status;
            e.FreezeLength = ticks;
            e.RefreezeMin = refreezeMinTicks;
            world.RaiseOnFreeze(Owner, Weapon, e, _cause);
            if (world.ProcLog.Enabled) world.ProcLog.Add(world.Tick, _cause?.Depth ?? 0, Fmt($"enemy#{e.Id} frozen for {ticks} ticks"));
        }

        public void ClearStacks()
        {
            StatusSlot?[]? slots = world._enemies[_index].Statuses;
            if (slots != null) slots[Status] = null;
        }

        public void ChainHit(float radius, float damage)
        {
            if (_cause is not EffectEvent hit) return;
            EnemyState from = world._enemies[_index];
            // Nearest enemy in range, preferring ones without this status yet, so the jolt spreads instead of bouncing back.
            int best = -1;
            bool bestFresh = false;
            float bestD2 = radius * radius;
            for (int i = 0; i < world._enemies.Count; i++)
            {
                EnemyState o = world._enemies[i];
                if (i == _index || o.Dead) continue;
                float dx = o.X - from.X, dy = o.Y - from.Y, d2 = dx * dx + dy * dy;
                if (d2 >= radius * radius) continue;
                bool fresh = o.StatusStacks(Status) == 0;
                if (best < 0 || (fresh && !bestFresh) || (fresh == bestFresh && d2 < bestD2))
                {
                    bestD2 = d2;
                    best = i;
                    bestFresh = fresh;
                }
            }
            if (best < 0) return;
            EnemyState to = world._enemies[best];
            world._queue.RaiseFollowUp(hit, hit with
            {
                Trigger = Triggers.OnHit,
                Source = Owner,
                Weapon = Weapon,
                Target = to.Id,
                X = to.X,
                Y = to.Y,
                Amount = damage,
                ProcCoefficient = hit.ProcCoefficient * 0.5f,
                FollowUpDamage = damage,
                FollowUpStatus = Status,
                FollowUpCanReact = world.RoleStat(Owner, StatRole.ChainCanReact) > 0f, // Volt 3
            });
        }
    }

    /// <summary>
    /// Runs queued events: finds the effects listening for the event's trigger (the source player's weapon and items),
    /// checks conditions, and executes their verbs. It is also the <see cref="IEffectContext"/> the verbs see.
    /// </summary>
    private sealed class EffectRunner : IEffectContext
    {
        private readonly World _world;
        private EffectEvent _current;

        public EffectRunner(World world)
        {
            _world = world;
            Handle = HandleEvent;
        }

        public Action<EffectEvent> Handle { get; }

        /// <summary>Depth of the event being handled (0 outside the queue).</summary>
        public int CurrentDepth => _current.Depth;

        public ContentSet Content => _world._content;
        public int Tick => _world.Tick;
        public EffectEvent Event => _current;
        public ref Pcg32 Random => ref _world.Rng.System(RngSystem.Combat);
        public bool LogEnabled => _world.ProcLog.Enabled;

        public float PlayerStat(int slot, string statId) =>
            slot >= 0 && slot < SimConstants.MaxPlayers && _world._active[slot] && _world._content.Stats.Contains(statId)
                ? _world.PlayerStat(slot, _world._content.Stats.Get(statId)).Value
                : 0f;

        public bool ApplyStatus(int enemyId, string statusId, int owner, int weapon, int stacks) =>
            _world.ApplyStatus(enemyId, statusId, owner, stacks, weapon);

        public bool ApplyStatusLimited(string statusId, int stacks, int maxActiveTargets) =>
            _world.ApplyKeyedStatus(_current, statusId, stacks, maxActiveTargets);

        public void Raise(string trigger, int target, float amount) =>
            _world._queue.RaiseFollowUp(_current, _current with { Trigger = trigger, Target = target, Amount = amount });

        public void Log(string text) => _world.ProcLog.Add(_world.Tick, _current.Depth, text);

        public int PlayerLevel(int slot) => slot >= 0 && slot < SimConstants.MaxPlayers ? _world._level[slot] : 0;
        public float WeaponTierDamage() => _world.TierDamage(_current.Source, _world.LoadoutSlotOf(_current.Source, _current.Slot, _current.Weapon));

        public int PlayerCurrency(int slot) => slot >= 0 && slot < SimConstants.MaxPlayers ? _world._currency[slot] : 0;

        public void GrantCurrency(int slot, int amount)
        {
            if (slot >= 0 && slot < SimConstants.MaxPlayers && _world._active[slot]) _world.AddCurrency(slot, amount);
        }

        public bool BounceHit(float range, float share, int jumps = 1, float drag = 0f) => _world.BounceHit(_current, range, share, jumps, drag);

        public float HealPlayer(int slot, float amount) => _world.HealPlayer(slot, amount, _current);

        public int SpreadStatus(string? statusId, int count, float radius, int stacks) => _world.SpreadStatus(_current, statusId, count, radius, stacks);

        public int SpawnDrone(string kind, int count, int frames) => _world.SpawnDrone(_current, kind, count, frames);

        public float HealAllies(int slot, float amount, float radius, bool nearestOnly) => _world.HealAllies(slot, amount, radius, nearestOnly, _current);

        public float HealMostHurt(int slot, float self, float ally, float radius, int rest) => _world.HealMostHurt(slot, self, ally, radius, rest, _current);

        public void PlayCue(string cueId, float value) =>
            _world.RaiseCue(_world._content.CueIndex(cueId), _current.Source, _current.Target, _current.X, _current.Y, value);

        public bool AddFeature(string kind, float minX, float minY, float maxX, float maxY, float radius, int warningFrames, int frames, string? handle, float? damage)
        {
            int k = _world._content.FeatureKindIndex(kind);
            float? scaled = damage is float d && k >= 0 && _world._content.FeatureKinds[k].Hurts?.DamagePerTick != null ? _world._scaling.EnemyDamage(d) : damage;
            return _world.AddFeature(new FeatureRequest(k, minX, minY, maxX, maxY, radius, warningFrames, frames, FeatureOwnerEffect, scaled, Handle: handle));
        }

        public int SetFeature(string handle, string op) => _world.SetFeature(handle, op);

        private bool _ofWeapon;

        public int DamageArea(float x, float y, in AreaHit area)
        {
            // A weapon's own blast has its own look; an implant's or item's pulse is announced so the client can draw it.
            if (!_ofWeapon && !area.Quiet && area.MaxTargets == 0) _world.RaisePulse(_current.Source, area, x, y, area.Radius * _world.BlastSize(_current.Source));
            return _world.DamageArea(_current, x, y, area, zap: !_ofWeapon && area.MaxTargets > 0);
        }

        public void SpawnZone(float x, float y, in ZoneSpawn zone) => _world.SpawnEffectZone(_current.Source, x, y, zone, _current.Aimed);

        public int ExtraShots(int count, float spreadDegrees, float share) => _world.ExtraShots(_current, count, spreadDegrees, share);

        public int HatchLeeches(int count, Weapons.LeechParams leech) => _world.HatchLeeches(_current, count, leech);
        public int DetonateDeployables(float radius, bool onlyArmed) => _world.DetonateDeployables(_current, radius, onlyArmed);

        public int SeekHits(int count, float radius, float share, string? statusId, int stacks) =>
            _world.SeekHits(_current, count, radius, share, statusId, stacks);

        public void BuffPlayer(int slot, string key, ModifierDef modifier, int frames, int maxStacks, float radius = 0f)
        {
            if (slot < 0 || slot >= SimConstants.MaxPlayers || !_world._active[slot]) return;
            _world.BuffPlayer(slot, key, modifier, frames, maxStacks);
            if (radius <= 0f) return;
            for (int p = 0; p < SimConstants.MaxPlayers; p++) // teammates standing close enough (Hot Mic)
            {
                if (p == slot || !_world._active[p] || _world._out[p]) continue;
                float dx = _world._x[p] - _world._x[slot], dy = _world._y[p] - _world._y[slot];
                if (dx * dx + dy * dy <= radius * radius) _world.BuffPlayer(p, key, modifier, frames, maxStacks);
            }
        }

        private void HandleEvent(EffectEvent ev)
        {
            if (ev.FollowUpDamage > 0f) _world.ApplyFollowUpHit(ev); // a deferred hit (chain jump) lands first
            if (ev.Source < 0 || _world._left[ev.Source]) return; // a player who left: their on-X effects never fire again
            if (ev.Weapon >= 0 && !ev.Extra) Run(ev, _world._content.WeaponEffects(ev.Weapon)); // extra copies: no unique effects
            Run(ev, _world._itemEffects[ev.Source]);
            _current = default;
        }

        private void Run(in EffectEvent ev, IReadOnlyList<CompiledEffect> effects)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                CompiledEffect fx = effects[i];
                if (!string.Equals(fx.Trigger, ev.Trigger, StringComparison.Ordinal)) continue;
                if (EffectChain.Contains(ev.Chain, fx.Key)) continue; // no self-trigger
                if (fx.Aimed is bool needAimed && needAimed != ev.Aimed) continue; // aimed-only (or fallback-only) effects
                if (fx.Crit is bool needCrit && needCrit != ev.Crit) continue; // crit-only effects (Cryo-Lattice)
                if (fx.NeedsFrozen && !ev.TargetFrozen) continue; // frozen-target effects (Shard Spine)
                if (fx.Moving is bool needMoving && needMoving != _world.IsMoving(ev.Source)) continue;
                if (fx.SourceFilter != null && (ev.Weapon < 0 || !Stats.TagFilter.Matches(fx.SourceFilter, _world.EffectiveTags(ev.Source, ev.Weapon), out _))) continue;
                float chance = fx.Chance;
                if (ev.Trigger == Triggers.OnHit && fx.EveryNth <= 1) chance *= ev.ProcCoefficient; // proc coefficient scales on-hit chances; "every 12th hit" counts real hits
                if (chance <= 0f) continue;
                if (chance < 1f && Random.NextFloat() >= chance) continue;
                if (fx.AsksWorld && !_world.TargetAllows(fx, ev)) continue; // Q-220
                if (fx.CooldownFrames > 0 && !_world.TryStartCooldown(ev.Source, fx, ev.Weapon)) continue; // per owner (or weapon) per effect

                _current = ev with { Chain = new EffectChain(fx.Key, ev.Chain) };
                _ofWeapon = fx.SourceId.StartsWith("weapon/", StringComparison.Ordinal);
                if (LogEnabled)
                    Log(string.Create(CultureInfo.InvariantCulture,
                        $"P{ev.Source + 1} {ev.Trigger["trigger:".Length..]} → {fx.SourceId} on enemy#{ev.Target} (depth {ev.Depth})"));
                foreach (CompiledVerbCall call in fx.Calls) call.Verb.Execute(call.Params, this);
            }
        }
    }
}
