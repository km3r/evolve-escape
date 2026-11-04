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
    /// <summary>Bubble shield (enemies.md / shield-projector spec): absorbs damage after the min-damage clamp.</summary>
    public float ShieldHp, ShieldMax;
    /// <summary>The projector that owns the bubble (-1 = none).</summary>
    public int ShieldSource;
    internal int ShieldLockout, ShieldAway;
    internal bool Dead;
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

/// <summary>One weapon in a player's loadout.</summary>
public struct WeaponSlot
{
    /// <summary>Index into <see cref="ContentSet.WeaponList"/>.</summary>
    public int Weapon;
    /// <summary>Ticks until it can fire again.</summary>
    public float Cooldown;
    /// <summary>Direction of its last shot (the client points held weapons this way).</summary>
    public float AimX, AimY;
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
public readonly record struct WaveView(string Id, string Type, ObjectiveStatus Status, string Text, int ElapsedTicks, int Kills, int Spawned);

/// <summary>Trigger tags the engine raises itself. Content reacts to them through effects (<c>"on": "trigger:on-hit"</c>).</summary>
public static class Triggers
{
    public const string OnHit = EngineTags.OnHit;
    public const string OnKill = EngineTags.OnKill;
    public const string OnDeath = EngineTags.OnDeath;
}

/// <summary>
/// The game world for one run, advanced in fixed 60 Hz ticks. Content-driven (ADR-0003): weapons, enemies, items,
/// stats, statuses and effects come from a <see cref="ContentSet"/>. Same content + setup + commands = same state
/// (<see cref="ComputeHash"/>). M0 scope: movement, the camera wall, auto weapons firing projectiles, items modifying
/// stats, the 7-step damage formula, effects through the deferred queue, statuses, kills and kill credit.
/// </summary>
public sealed class World
{
    private const float ProjectileRadius = 0.15f;
    private const float PlayerSpeed = 6f; // placeholder until characters come from content
    private const float PlayerRadius = 0.5f;

    private const int FlowRebuildTicks = 6;

    private readonly ContentSet _content;
    private readonly bool[] _active = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _out = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _god = new bool[SimConstants.MaxPlayers];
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
    private readonly float[] _faceX = new float[SimConstants.MaxPlayers];
    private readonly float[] _faceY = new float[SimConstants.MaxPlayers];
    private readonly List<ZoneState> _zones = [];
    private readonly List<TelegraphState> _telegraphs = [];
    private readonly HashSet<long> _telegraphHits = [];
    private readonly List<EnemyBulletState> _enemyBullets = [];
    private readonly EnemyRunner _enemyRunner;
    private int _nextTelegraphId;
    private readonly List<(int Telegraph, float Damage, DamageKind Kind)> _pendingBursts = [];
    private readonly SortedDictionary<long, int> _zoneNextTick = [];
    private int _nextZoneId;
    private readonly SortedDictionary<int, int>[] _statusHitCount = new SortedDictionary<int, int>[SimConstants.MaxPlayers];
    private readonly StatusRunner _statusRunner;
    private readonly float[] _x = new float[SimConstants.MaxPlayers];
    private readonly float[] _y = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevX = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevY = new float[SimConstants.MaxPlayers];
    private readonly List<WeaponSlot>[] _loadout = new List<WeaponSlot>[SimConstants.MaxPlayers];
    private readonly int[] _lastHitWeapon = new int[SimConstants.MaxPlayers];
    private readonly List<ModifierDef>[] _modifiers = new List<ModifierDef>[SimConstants.MaxPlayers];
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
    private readonly ArenaLayout _arena;
    private readonly FlowField _flow;
    private FlowField? _enemyFlow;
    private int _enemyFlowTick = -1;
    private readonly SpatialGrid _grid;
    private readonly float _maxEnemyRadius;
    private int _nextEnemyId;
    private int _nextStackOrder;
    private readonly CompiledWave? _wave;
    private int _waveTicks, _waveKills, _waveSpawned;
    private float _spawnCredit;
    private ObjectiveResult _waveResult;

    public World(ContentSet content, WorldSetup setup)
    {
        _content = content;
        Setup = setup;
        if (setup.PlayerCount < 1 || setup.PlayerCount > SimConstants.MaxPlayers)
            throw new ArgumentOutOfRangeException(nameof(setup), "PlayerCount must be 1-4");
        if (setup.PlayerWeapons.Length < setup.PlayerCount)
            throw new ArgumentException("need one starting weapon per active player", nameof(setup));

        Rng = new RngStreams(setup.Seed);
        _runner = new EffectRunner(this);
        _statusRunner = new StatusRunner(this);
        _enemyRunner = new EnemyRunner(this);
        _camera = new CameraRules(content.Camera);
        if (setup.Arena != null && !content.HasArena(setup.Arena)) throw new ArgumentException($"unknown arena '{setup.Arena}'", nameof(setup));
        _arena = setup.Arena != null ? ArenaLayout.From(content.Arena(setup.Arena)) : ArenaLayout.OpenFloor(_camera);
        _flow = new FlowField(_arena);
        _maxEnemyRadius = 0.1f;
        foreach (EnemyDef e in content.EnemyList) _maxEnemyRadius = MathF.Max(_maxEnemyRadius, e.Stats.Radius);
        // Cells at least as big as the largest reach (enemy-enemy or projectile-enemy), so a 3x3 query finds every overlap.
        _grid = new SpatialGrid(-_arena.HalfWidth, -_arena.HalfDepth, _arena.Width, _arena.Depth,
                                MathF.Max(1f, MathF.Max(2f * _maxEnemyRadius, _maxEnemyRadius + ProjectileRadius)));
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
            _modifiers[p] = [];
            _itemEffects[p] = [];
            _loadout[p] = [];
            _statusHitCount[p] = [];
            _lastHitWeapon[p] = -1;
        }
        for (int p = 0; p < setup.PlayerCount; p++)
        {
            _active[p] = true;
            string[] start = p < setup.PlayerLoadouts.Length && setup.PlayerLoadouts[p].Length > 0 ? setup.PlayerLoadouts[p] : [setup.PlayerWeapons[p]];
            if (start.Length > setup.WeaponSlots)
                throw new ArgumentException($"slot {p} starts with {start.Length} weapons but has {setup.WeaponSlots} weapon slots", nameof(setup));
            foreach (string w in start)
            {
                if (!content.HasWeapon(w)) throw new ArgumentException($"unknown weapon '{w}' for slot {p}", nameof(setup));
                _loadout[p].Add(new WeaponSlot { Weapon = content.WeaponIndex(w), AimX = 0f, AimY = 1f });
            }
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
        }
    }

    /// <summary>The wave, or null when the setup has none.</summary>
    public WaveView? Wave => _wave == null ? null
        : new WaveView(_wave.Def.Id, _wave.Type.Id, _waveResult.Status, _waveResult.Text, _waveTicks, _waveKills, _waveSpawned);

    /// <summary>God mode (debug console). Players take no damage yet in M0; the combat world (M1) respects this flag.</summary>
    public bool IsGod(int slot) => _god[slot];

    public void SetGodMode(int slot, bool on) => _god[slot] = on && _active[slot];

    /// <summary>Add a weapon to a player's first free slot (debug console; the shop does this in M2). False when the loadout is full.</summary>
    public bool AddWeapon(int slot, string weaponId)
    {
        if (!_active[slot]) throw new ArgumentException($"slot {slot} is not active", nameof(slot));
        if (_loadout[slot].Count >= Setup.WeaponSlots) return false;
        _loadout[slot].Add(new WeaponSlot { Weapon = _content.WeaponIndex(weaponId), AimX = 0f, AimY = 1f });
        return true;
    }

    /// <summary>Remove the weapon at <paramref name="index"/> (0-based). False if there is none.</summary>
    public bool RemoveWeapon(int slot, int index)
    {
        if (index < 0 || index >= _loadout[slot].Count) return false;
        _loadout[slot].RemoveAt(index);
        return true;
    }

    /// <summary>How many weapons a player holds.</summary>
    public int WeaponCount(int slot) => _loadout[slot].Count;

    /// <summary>One of a player's weapons (index 0-based, in slot order).</summary>
    public WeaponSlot WeaponAt(int slot, int index) => _loadout[slot][index];

    /// <summary>The player's weapon slots (characters change it later).</summary>
    public int WeaponSlotCount => Setup.WeaponSlots;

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
        index >= 0 && index < _loadout[slot].Count ? _content.WeaponList[_loadout[slot][index].Weapon].Tags : [];
    public string EnemyDefId(int defIndex) => _content.EnemyList[defIndex].Id;

    /// <summary>The frame the camera should show now: it fits every player, from closest zoom to max zoom-out.</summary>
    public CameraFrame CameraTarget => _camera.Frame(PlayerPositions());

    /// <summary>The damage breakdown of this player's most recent hit (debug overlay), or null.</summary>
    public DamageResult? LastHit(int slot) => _lastHit[slot];

    /// <summary>A stat's value for a player, in the context of one of their weapons (default: the first), so weapon-filtered modifiers show.</summary>
    public StatValue PlayerStat(int slot, StatDef stat, int weaponIndex = 0) =>
        StatEvaluator.Evaluate(stat, _modifiers[slot], WeaponTags(slot, weaponIndex));

    /// <summary>The damage stat's modifiers for one of a player's weapons, split as the damage formula uses them.</summary>
    public (float Flat, float Increased, float More) DamageModifiers(int slot, int weaponIndex = 0) =>
        DamageFormula.DamageModifiers(_content.Stats, _modifiers[slot], WeaponTags(slot, weaponIndex));

    /// <summary>Give an item: its modifiers and effects apply to the player from now on. (Shop and debug console use this.)</summary>
    public void GiveItem(int slot, string itemId)
    {
        ItemDef item = _content.Item(itemId);
        _modifiers[slot].AddRange(item.Modifiers);
        _itemEffects[slot].AddRange(_content.ItemEffects(itemId));
    }

    /// <summary>Mark a player out (or back in). Revives arrive in M5; tests and the debug console use this.</summary>
    public void SetPlayerOut(int slot, bool isOut)
    {
        _out[slot] = isOut && _active[slot];
        if (!_out[slot] && _active[slot] && _hp[slot] <= 0f) _hp[slot] = MaxHp(slot); // brought back (debug; revives in M5)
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

    private int AddZone(ZoneState z)
    {
        z.Id = _nextZoneId++;
        if (z.IntervalTicks <= 0) z.IntervalTicks = _content.Combat.ZoneIntervalTicks;
        _zones.Add(z);
        return z.Id;
    }

    /// <summary>A player's current HP.</summary>
    public float Hp(int slot) => _hp[slot];

    /// <summary>A player's max HP (the role:MaxHp stat; 100 if no pack defines one).</summary>
    public float MaxHp(int slot)
    {
        StatDef? stat = _content.Stats.ByRole(StatRole.MaxHp);
        return stat != null ? MathF.Max(1f, PlayerStat(slot, stat).Value) : 100f;
    }

    /// <summary>
    /// Damage a player (enemy attacks, hazards, tests). Armor and dodge apply, god mode takes nothing. At 0 HP the player
    /// is out. Returns the damage dealt.
    /// </summary>
    public float DamagePlayer(int slot, float amount, int sourceEnemyId = -1, DamageKind kind = DamageKind.Hit)
    {
        if (!_active[slot] || _out[slot] || amount <= 0f) return 0f;
        if (kind == DamageKind.Hit && _iframes[slot] > 0) return 0f; // dash i-frames ignore hits, never zones
        float dealt = 0f;
        StatDef? dodge = _content.Stats.ByRole(StatRole.Dodge), armor = _content.Stats.ByRole(StatRole.Armor);
        float dodgeChance = dodge != null ? PlayerStat(slot, dodge).Value : 0f;
        bool dodged = dodgeChance > 0f && Rng.System(RngSystem.Combat).NextFloat() < dodgeChance;
        if (!_god[slot] && !dodged)
        {
            dealt = amount * DamageFormula.ArmorFactor(_content.Stats, armor != null ? PlayerStat(slot, armor).Value : 0f);
            dealt = MathF.Min(dealt, _hp[slot]); // report HP actually lost, not overkill
            _hp[slot] -= dealt;
        }
        _events.Add(new SimEvent(SimEventType.PlayerHurt, slot, sourceEnemyId, _x[slot], _y[slot], dealt));
        if (_hp[slot] <= 0f)
        {
            _hp[slot] = 0f;
            _out[slot] = true;
            _events.Add(new SimEvent(SimEventType.PlayerOut, slot, sourceEnemyId, _x[slot], _y[slot], 0f));
            if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(slot)} is out (enemy#{sourceEnemyId})"));
        }
        return dealt;
    }

    /// <summary>Teleport a player (debug console, tests). The arena bounds still apply; the camera wall applies from the next move.</summary>
    public void SetPlayerPosition(int slot, float x, float y)
    {
        (x, y) = _arena.Resolve(x, y, PlayerRadius);
        _x[slot] = _prevX[slot] = x;
        _y[slot] = _prevY[slot] = y;
    }

    /// <summary>Spawn an enemy by content ID. Returns its id.</summary>
    public int SpawnEnemy(string enemyId, float x, float y)
    {
        EnemyDef def = _content.Enemy(enemyId);
        (x, y) = _arena.Resolve(x, y, def.Stats.Radius);
        int id = _nextEnemyId++;
        _enemyIndexById[id] = _enemies.Count;
        int defIndex = _content.EnemyIndex(enemyId);
        int behaviours = _content.EnemyBehaviours(defIndex).Count;
        Enemies.BehaviourState[]? states = behaviours > 0 ? new Enemies.BehaviourState[behaviours] : null;
        if (states != null) for (int b = 0; b < states.Length; b++) states[b].Telegraph = -1;
        _enemies.Add(new EnemyState { Id = id, Def = defIndex, X = x, Y = y, PrevX = x, PrevY = y, Hp = def.Stats.Hp, SinceHit = 1000, Behaviour = states, ShieldSource = -1 });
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
            Life = Math.Max(1, lifeTicks), Owner = owner, Weapon = _content.WeaponIndex(weaponId),
        });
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

    /// <summary>Apply a status by index; <paramref name="cause"/> is the hit that applied it (status logic sees it).</summary>
    private bool ApplyStatus(int enemyId, int s, int owner, int stacks, int weapon, EffectEvent? cause)
    {
        if (!_enemyIndexById.TryGetValue(enemyId, out int index)) return false;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[index];
        if (e.Dead) return false;

        StatusDef def = _content.Statuses[s];
        e.Statuses ??= new StatusSlot?[_content.Statuses.Count];
        StatusSlot slot = e.Statuses[s] ??= new StatusSlot(s) { TickTimer = _statusIntervalTicks[s] };
        slot.RemainingTicks = _statusDurationTicks[s];

        if (owner >= 0 && weapon < 0 && _loadout[owner].Count > 0) weapon = _loadout[owner][0].Weapon;
        IReadOnlyCollection<string> tags = weapon >= 0 ? _content.WeaponList[weapon].Tags : [];
        float dps = owner >= 0
            ? DamageFormula.ScaleNonHit(_content.Stats, _modifiers[owner], tags, def.DamagePerSecond)
            : def.DamagePerSecond;
        int added = 0;
        while (added < stacks && slot.StackList.Count < def.MaxStacks)
        {
            slot.StackList.Add(new StatusStack(owner, weapon, dps, _nextStackOrder++));
            added++;
        }
        if (ProcLog.Enabled)
            ProcLog.Add(Tick, cause?.Depth ?? _runner.CurrentDepth, Fmt($"{PlayerName(owner)} applies {def.Id} +{added} → enemy#{enemyId} ({slot.StackList.Count}/{def.MaxStacks} stacks, {dps:0.##}/s each)"));
        if (added > 0 && _content.StatusLogic(s) is CompiledStatusLogic logic)
            _statusRunner.Run(logic, index, s, owner, weapon, cause);
        return true;
    }

    /// <summary>
    /// interactions.md §4.3: a hit carrying an element applies that element's status (from the element registry) when its
    /// proc coefficient is above 0. Stacks = the weapon's <c>statusStacks</c> or the status's <c>stacksPerHit</c>;
    /// <c>statusEvery</c> throttles it per weapon. The coefficient gates, it doesn't scale.
    /// </summary>
    private void ApplyElementStatus(int enemyId, int owner, int weapon, in EffectEvent hit)
    {
        if (owner < 0 || weapon < 0 || hit.ProcCoefficient <= 0f) return;
        if (_content.WeaponElement(weapon) is not ElementDef element) return;
        int s = _content.ElementStatus(element);
        if (s < 0) return;
        WeaponStatsDef ws = _content.WeaponList[weapon].Stats;
        if (ws.StatusEvery > 1)
        {
            int n = _statusHitCount[owner].GetValueOrDefault(weapon) + 1;
            _statusHitCount[owner][weapon] = n;
            if (n % ws.StatusEvery != 0) return;
        }
        ApplyStatus(enemyId, s, owner, ws.StatusStacks ?? _content.Statuses[s].StacksPerHit, weapon, hit);
    }

    /// <summary>The follow-up stacks a status logic asked for (chain jumps): damage, element status, kill. Runs from the queue.</summary>
    private void ApplyFollowUpHit(in EffectEvent ev)
    {
        if (!_enemyIndexById.TryGetValue(ev.Target, out int index)) return;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[index];
        if (e.Dead) return;
        float dmg = AbsorbShield(ref e, ev.FollowUpDamage * DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(e)));
        e.Hp -= dmg;
        e.SinceHit = 0;
        _events.Add(new SimEvent(SimEventType.Hit, ev.Source, e.Id, e.X, e.Y, dmg, ev.Weapon));
        if (ProcLog.Enabled) ProcLog.Add(Tick, ev.Depth, Fmt($"{PlayerName(ev.Source)} chain hit → enemy#{e.Id} for {dmg:0.##}"));
        if (e.Hp <= 0f)
        {
            Kill(ref e, ev.Source, ev.Weapon, ev);
            return;
        }
        if (ev.FollowUpStatus >= 0)
            ApplyStatus(e.Id, ev.FollowUpStatus, ev.Source, _content.Statuses[ev.FollowUpStatus].StacksPerHit, ev.Weapon, ev);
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
                if (_active[p] && !_out[p] && t.Contains(_x[p], _y[p], PlayerRadius)) DamagePlayer(p, damage, -1, kind);
            _telegraphs.RemoveAt(ti);
            _pendingBursts.RemoveAt(i);
        }
    }

    /// <summary>Base armor minus every status's shred (one pool per enemy), floored at 0 (interactions.md §5.5).</summary>
    private float EffectiveArmor(in EnemyState e)
    {
        float armor = _content.EnemyList[e.Def].Stats.Armor;
        if (e.Statuses == null) return armor;
        for (int s = 0; s < e.Statuses.Length; s++)
            if (e.Statuses[s] is StatusSlot slot) armor -= _content.Statuses[s].ArmorShredPerStack * slot.StackList.Count;
        return MathF.Max(0f, armor);
    }

    /// <summary>The enemy's armor after shred (overlay, tests).</summary>
    public float EnemyArmor(int enemyId) => FindEnemy(enemyId) is EnemyState e ? EffectiveArmor(e) : 0f;

    /// <summary>Move-speed multiplier from slowing statuses (each capped by the enemy's tags, at most 95%).</summary>
    private float SlowFactor(in EnemyState e)
    {
        if (e.Statuses == null) return 1f;
        float factor = 1f;
        string[] tags = _content.EnemyList[e.Def].Tags;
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
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].PrevX = enemies[i].X;
            enemies[i].PrevY = enemies[i].Y;
            if (enemies[i].SinceHit < 1000) enemies[i].SinceHit++;
            if (enemies[i].FrozenTicks > 0) enemies[i].FrozenTicks--;
            else enemies[i].AnimTicks++;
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
        FireWeapons();
        UpdateProjectiles();
        UpdateEnemyBullets();
        TickPendingBursts();
        TickShields();
        TickStatuses();
        _queue.Process(_runner.Handle);

        if (_enemies.RemoveAll(e => e.Dead) > 0)
        {
            _enemyIndexById.Clear();
            for (int i = 0; i < _enemies.Count; i++) _enemyIndexById[_enemies[i].Id] = i;
            _telegraphs.RemoveAll(t => t.EnemyId >= 0 && !_enemyIndexById.ContainsKey(t.EnemyId)); // a dead enemy's attack goes with it (bursts stay)
        }
        _projectiles.RemoveAll(p => p.Dead);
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
            if (!_active[p] || _out[p]) continue;

            float mx = commands[p].MoveX, my = commands[p].MoveY;
            float m2 = mx * mx + my * my;
            if (m2 > 1f)
            {
                float inv = 1f / MathF.Sqrt(m2);
                mx *= inv;
                my *= inv;
            }
            if (m2 > 1e-4f)
            {
                float inv = 1f / MathF.Sqrt(mx * mx + my * my);
                _faceX[p] = mx * inv;
                _faceY[p] = my * inv;
            }

            // Dash (LT / Space): on press when ready; the move direction, else the last one.
            bool dashDown = (commands[p].Buttons & (uint)Input.CommandButtons.Dash) != 0;
            if (dashDown && !_dashHeld[p] && _dashCooldown[p] == 0 && _dashLeft[p] == 0)
            {
                _dashLeft[p] = _content.Combat.DashTicks;
                _dashX[p] = _faceX[p];
                _dashY[p] = _faceY[p];
                _iframes[p] = _content.Combat.DashIFrames;
                _dashCooldown[p] = DashCooldownTicks(p);
                _events.Add(new SimEvent(SimEventType.Dash, p, -1, _x[p], _y[p], 0f));
            }
            _dashHeld[p] = dashDown;

            float x, y;
            if (_dashLeft[p] > 0)
            {
                float step = _content.Combat.DashDistance / _content.Combat.DashTicks;
                x = _x[p] + _dashX[p] * step;
                y = _y[p] + _dashY[p] * step;
                _dashLeft[p]--;
            }
            else
            {
                float speed = PlayerSpeed * (1f + (moveStat != null ? PlayerStat(p, moveStat).Value : 0f));
                x = _x[p] + mx * speed * SimConstants.TickSeconds;
                y = _y[p] + my * speed * SimConstants.TickSeconds;
            }

            // The hard camera wall (Q-059): nobody may stretch the group past the max-zoom frame inset.
            (x, y) = _camera.ClampToWall(PlayerPositions(), p, x, y);
            (x, y) = _arena.Resolve(x, y, PlayerRadius);
            (_x[p], _y[p]) = PushOutOfSolidEnemies(x, y);
        }
    }

    private (float X, float Y) PushOutOfSolidEnemies(float x, float y)
    {
        foreach (EnemyState e in _enemies)
        {
            EnemyStatsDef st = _content.EnemyList[e.Def].Stats;
            if (e.Dead || !st.Solid) continue;
            float dx = x - e.X, dy = y - e.Y, r = st.Radius + PlayerRadius, d2 = dx * dx + dy * dy;
            if (d2 >= r * r) continue;
            float d = MathF.Sqrt(d2);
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
        }
    }

    /// <summary>
    /// Zones damage what is inside them on entry, then every interval while it stays (leaving resets it). Hostile zones
    /// hurt players (a zone, so dash i-frames don't help); friendly zones hurt enemies and may apply a status.
    /// </summary>
    private void TickZones()
    {
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        foreach (ZoneState z in _zones)
        {
            if (z.Hostile)
            {
                for (int p = 0; p < SimConstants.MaxPlayers; p++)
                    if (_active[p] && !_out[p] && ZoneTickDue(z, p, z.Contains(_x[p], _y[p], 0f)))
                        DamagePlayer(p, z.Damage, -1, DamageKind.Zone);
                continue;
            }
            for (int i = 0; i < enemies.Length; i++)
            {
                ref EnemyState e = ref enemies[i];
                if (e.Dead) continue;
                bool inside = z.Contains(e.X, e.Y, 0f);
                if (!ZoneTickDue(z, 16 + e.Id, inside)) continue;
                DamageEnemyFromZone(ref e, z);
            }
        }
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
        if (z.Damage > 0f)
        {
            float dmg = z.Damage * DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(e));
            if (z.Owner >= 0 && z.Weapon >= 0)
                dmg = DamageFormula.ScaleNonHit(_content.Stats, _modifiers[z.Owner], _content.WeaponList[z.Weapon].Tags, z.Damage)
                      * DamageFormula.ArmorFactor(_content.Stats, EffectiveArmor(e));
            dmg = AbsorbShield(ref e, dmg);
            e.Hp -= dmg;
            e.SinceHit = 0;
            _events.Add(new SimEvent(SimEventType.Hit, z.Owner, e.Id, e.X, e.Y, dmg, z.Weapon));
            // A zone tick is a root event with a low coefficient (it can apply its element; chance procs scale down).
            var tick = new EffectEvent(Triggers.OnHit, 0, z.Owner, z.Weapon, e.Id, e.X, e.Y, dmg, 0.2f);
            if (e.Hp <= 0f)
            {
                Kill(ref e, z.Owner, z.Weapon, tick);
                return;
            }
            if (z.Weapon >= 0) ApplyElementStatus(e.Id, z.Owner, z.Weapon, tick);
        }
        if (z.Status >= 0) ApplyStatus(e.Id, z.Status, z.Owner, _content.Statuses[z.Status].StacksPerHit, z.Weapon, null);
    }

    /// <summary>HP regen, the max-HP clamp, and enemies touching players (contact damage is a hit).</summary>
    private void ContactDamage()
    {
        StatDef? regen = _content.Stats.ByRole(StatRole.HpRegen);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p]) continue;
            float max = MaxHp(p);
            if (regen != null) _hp[p] += PlayerStat(p, regen).Value * SimConstants.TickSeconds;
            if (_hp[p] > max) _hp[p] = max; // current HP clamps down when max drops, never rises with it
        }

        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.ContactCooldown > 0) e.ContactCooldown--;
            EnemyStatsDef stats = _content.EnemyList[e.Def].Stats;
            if (e.Dead || stats.ContactDamage <= 0f || e.ContactCooldown > 0 || e.FrozenTicks > 0) continue;
            float reach = stats.Radius + PlayerRadius + 0.05f;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p] || _out[p]) continue;
                float dx = _x[p] - e.X, dy = _y[p] - e.Y;
                if (dx * dx + dy * dy >= reach * reach) continue;
                DamagePlayer(p, stats.ContactDamage, e.Id);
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

        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        _grid.Build(enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            EnemyDef def = _content.EnemyList[e.Def];
            if (e.Dead) continue;
            if (e.FrozenTicks > 0)
            {
                InterruptBehaviours(ref e); // frozen enemies don't attack: the current attack is cancelled
                continue;
            }

            // Behaviours claim movement; the last claim wins. No behaviours = chase.
            _enemyRunner.Begin(i);
            IReadOnlyList<Enemies.CompiledBehaviour> behaviours = _content.EnemyBehaviours(e.Def);
            if (behaviours.Count == 0) _enemyRunner.MoveAlongFlow();
            else
                for (int b = 0; b < behaviours.Count && !e.Dead; b++)
                {
                    _enemyRunner.SetBehaviour(behaviours[b].Behaviour);
                    behaviours[b].Behaviour.Tick(behaviours[b].Params, ref e.Behaviour![b], _enemyRunner);
                }
            if (e.Dead || def.Stats.MoveSpeed <= 0f && _enemyRunner.Claim != MoveClaim.Direction) continue;

            float speed = _enemyRunner.Claim switch
            {
                MoveClaim.Flow => def.Stats.MoveSpeed * _enemyRunner.ClaimSpeed,
                MoveClaim.Direction => _enemyRunner.ClaimSpeed,
                _ => 0f,
            } * SlowFactor(e);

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
            float contact = def.Stats.Radius + PlayerRadius;
            float mx = 0f, my = 0f;
            if (_enemyRunner.Claim == MoveClaim.Direction)
            {
                mx = _enemyRunner.ClaimX;
                my = _enemyRunner.ClaimY;
            }
            else if (_enemyRunner.Claim == MoveClaim.Flow && best > contact * contact)
            {
                (mx, my) = _flow.Direction(e.X, e.Y);
                if (mx == 0f && my == 0f)
                {
                    // Same cell as a player (or nothing better nearby): go straight at them.
                    float d = MathF.Sqrt(best);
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
                        float rr = def.Stats.Radius + _content.EnemyList[enemies[j].Def].Stats.Radius;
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
                        float d = MathF.Sqrt(d2);
                        sx += dx / d * (rr - d) * 0.5f;
                        sy += dy / d * (rr - d) * 0.5f;
                    }

            float step = speed * SimConstants.TickSeconds;
            (e.X, e.Y) = _arena.Resolve(e.X + mx * step + sx, e.Y + my * step + sy, def.Stats.Radius);
        }
    }

    private CameraPlayers PlayerPositions()
    {
        var players = new CameraPlayers();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) players.Set(p, _x[p], _y[p]);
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
                float inv = 1f / MathF.Sqrt(a2);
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
    }

    private void FireWeapons()
    {
        StatDef? attackSpeed = _content.Stats.ByRole(StatRole.AttackSpeed);
        StatDef? rangeStat = _content.Stats.ByRole(StatRole.Range);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p]) continue;
            Span<WeaponSlot> loadout = CollectionsMarshal.AsSpan(_loadout[p]);
            for (int w = 0; w < loadout.Length; w++)
                FireWeapon(p, w, ref loadout[w], attackSpeed, rangeStat);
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
        float dx, dy;
        if (aimedWeapon && byHand)
        {
            // Hand-aimed: full rate along the aim, whether or not anything is there.
            dx = _aimX[p];
            dy = _aimY[p];
        }
        else
        {
            // Auto targeting: auto weapons, the auto part of hybrids, and aimed weapons on fallback.
            int target = NearestEnemy(_x[p], _y[p], range);
            if (target < 0)
            {
                slot.Cooldown = 0f; // stay ready; don't bank shots
                return;
            }
            EnemyState e = _enemies[target];
            dx = e.X - _x[p];
            dy = e.Y - _y[p];
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < 1e-5f)
            {
                dx = 1f;
                dy = 0f;
            }
            else
            {
                dx /= d;
                dy /= d;
            }
        }
        // Hybrids always fire their auto part; while the player aims, their hits count as aimed (the aimed bonus).
        bool aimedShot = (aimedWeapon || hybrid) && byHand;
        float rateScale = aimedWeapon && !byHand ? _content.Combat.AimFallbackRate : 1f;

        float speed = weapon.Stats.ProjectileSpeed;
        _projectiles.Add(new ProjectileState
        {
            X = _x[p], Y = _y[p], PrevX = _x[p], PrevY = _y[p],
            VX = dx * speed, VY = dy * speed,
            Life = (int)MathF.Ceiling(range / speed * SimConstants.TickRate),
            Owner = p,
            Weapon = slot.Weapon,
            Aimed = aimedShot,
        });
        slot.AimX = dx;
        slot.AimY = dy;
        _events.Add(new SimEvent(SimEventType.Shot, p, -1, _x[p], _y[p], 0f, slot.Weapon));

        float rate = weapon.Stats.AttacksPerSecond * (1f + (attackSpeed != null ? PlayerStat(p, attackSpeed, w).Value : 0f)) * rateScale;
        slot.Cooldown += SimConstants.TickRate / MathF.Max(0.01f, rate);
    }

    private int NearestEnemy(float x, float y, float range)
    {
        float best = range * range;
        int found = -1;
        for (int i = 0; i < _enemies.Count; i++)
        {
            EnemyState e = _enemies[i];
            if (e.Dead) continue;
            float dx = e.X - x, dy = e.Y - y;
            float d2 = dx * dx + dy * dy;
            if (d2 < best && _arena.ShotClear(x, y, e.X, e.Y)) // a valid target is one you can hit
            {
                best = d2;
                found = i;
            }
        }
        return found;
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
                pr.Dead = true;
                continue;
            }

            int j = BruteForceCollisions ? FirstHitBruteForce(enemies, pr.X, pr.Y) : FirstHit(enemies, pr.X, pr.Y);
            if (j >= 0)
            {
                ref EnemyState e = ref enemies[j];
                EnemyDef def = _content.EnemyList[e.Def];

                WeaponDef weapon = _content.WeaponList[pr.Weapon];
                DamageResult hit = DamageFormula.Resolve(_content.Stats, new HitInput(
                    weapon.Stats.Damage, weapon.Tags, _modifiers[pr.Owner], EffectiveArmor(e), Rng.System(RngSystem.Combat).NextFloat()));
                _lastHit[pr.Owner] = hit;
                _lastHitWeapon[pr.Owner] = pr.Weapon;

                float toHp = AbsorbShield(ref e, hit.Final);
                if (toHp < hit.Final)
                {
                    // Step 8 (shield-projector spec): the bubble absorbs after the clamp; the breakdown shows it.
                    hit = hit with { Final = toHp, Steps = [.. hit.Steps, new DamageStep(8, "shield", toHp, Fmt($"bubble absorbed {hit.Final - toHp:0.##}"))] };
                    _lastHit[pr.Owner] = hit;
                }
                e.Hp -= toHp;
                e.SinceHit = 0;
                _events.Add(new SimEvent(SimEventType.Hit, pr.Owner, e.Id, pr.X, pr.Y, hit.Final, pr.Weapon));

                // The hit is a root event (depth 0); its on-hit effects run from the queue, never inline.
                var hitEvent = new EffectEvent(Triggers.OnHit, 0, pr.Owner, pr.Weapon, e.Id, pr.X, pr.Y, hit.Final, weapon.Stats.ProcCoefficient, Aimed: pr.Aimed);
                _queue.RaiseRoot(hitEvent);
                if (e.Hp > 0f) ApplyElementStatus(e.Id, pr.Owner, pr.Weapon, hitEvent);
                if (e.Hp <= 0f)
                {
                    if (ProcLog.Enabled)
                        ProcLog.Add(Tick, 0, Fmt($"{PlayerName(pr.Owner)} {weapon.Id} hit kills enemy#{e.Id} → credit {PlayerName(pr.Owner)}"));
                    Kill(ref e, pr.Owner, pr.Weapon, hitEvent);
                }
                pr.Dead = true;
            }
        }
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
                    if ((found >= 0 && j >= found) || enemies[j].Dead) continue;
                    float reach = ProjectileRadius + _content.EnemyList[enemies[j].Def].Stats.Radius;
                    float dx = enemies[j].X - x, dy = enemies[j].Y - y;
                    if (dx * dx + dy * dy < reach * reach) found = j;
                }
        return found;
    }

    private int FirstHitBruteForce(ReadOnlySpan<EnemyState> enemies, float x, float y)
    {
        for (int j = 0; j < enemies.Length; j++)
        {
            if (enemies[j].Dead) continue;
            float reach = ProjectileRadius + _content.EnemyList[enemies[j].Def].Stats.Radius;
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
                if (--slot.RemainingTicks <= 0) slots[s] = null;
            }
        }
    }

    private void DamageTick(ref EnemyState e, StatusSlot slot)
    {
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
    private void Kill(ref EnemyState e, int credit, int weapon, in EffectEvent cause)
    {
        if (e.Dead) return;
        e.Dead = true;
        // Death effects from behaviours (a Bloater's burst), before the enemy leaves the list.
        if (e.Behaviour != null && _enemyIndexById.TryGetValue(e.Id, out int index))
        {
            IReadOnlyList<Enemies.CompiledBehaviour> behaviours = _content.EnemyBehaviours(e.Def);
            for (int b = 0; b < behaviours.Count; b++)
            {
                _enemyRunner.Begin(index, behaviours[b].Behaviour);
                behaviours[b].Behaviour.OnKilled(behaviours[b].Params, ref e.Behaviour[b], _enemyRunner);
            }
        }
        _events.Add(new SimEvent(SimEventType.Kill, credit, e.Id, e.X, e.Y, 0f, weapon));
        var follow = new EffectEvent(Triggers.OnKill, 0, credit, weapon, e.Id, e.X, e.Y, 0f, 1f, cause.Chain);
        _queue.RaiseFollowUp(cause, follow);
        _queue.RaiseFollowUp(cause, follow with { Trigger = Triggers.OnDeath });
    }

    /// <summary>Wave timer, spawns from the pool at the arena edge, then the objective plug-in's verdict.</summary>
    private void TickWave(CompiledWave wave)
    {
        foreach (SimEvent e in _events)
            if (e.Type == SimEventType.Kill) _waveKills++;
        if (_waveResult.Status != ObjectiveStatus.Running) return;
        _waveTicks++;

        WaveSpawnsDef spawns = wave.Def.Spawns;
        if (_waveTicks >= spawns.StartDelaySeconds * SimConstants.TickRate)
        {
            _spawnCredit += spawns.PerSecond * SimConstants.TickSeconds;
            ref Pcg32 rng = ref Rng.System(RngSystem.Spawns);
            while (_spawnCredit >= 1f && _enemies.Count < spawns.MaxAlive)
            {
                _spawnCredit -= 1f;
                (float x, float y) = EdgeSpawnPoint(ref rng, spawns.MinPlayerDistance);
                SpawnEnemy(_content.EnemyList[wave.Pool[rng.NextInt(wave.Pool.Length)]].Id, x, y);
                _waveSpawned++;
            }
            if (_spawnCredit > 1f) _spawnCredit = 1f; // at the alive cap: don't bank a burst
        }

        int up = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && !_out[p]) up++;
        var ctx = new ObjectiveContext(_waveTicks, _waveKills, _waveSpawned, _enemies.Count, up, Setup.PlayerCount);
        _waveResult = wave.Objective.Evaluate(wave.ObjectiveParams, ctx);
        if (_waveResult.Status == ObjectiveStatus.Running && _waveTicks >= wave.Def.HardLimitSeconds * SimConstants.TickRate)
            _waveResult = new ObjectiveResult(ObjectiveStatus.Failed, "Time's up (hard limit)");
    }

    private (float X, float Y) EdgeSpawnPoint(ref Pcg32 rng, float minDistance)
    {
        float halfW = _arena.HalfWidth - 1f, halfD = _arena.HalfDepth - 1f;
        float x = 0f, y = 0f;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int side = rng.NextInt(4);
            float t = rng.NextFloat() * 2f - 1f;
            (x, y) = side switch
            {
                0 => (t * halfW, halfD),
                1 => (t * halfW, -halfD),
                2 => (halfW, t * halfD),
                _ => (-halfW, t * halfD),
            };
            bool clear = !_arena.Blocked(x, y, _maxEnemyRadius);
            for (int p = 0; p < SimConstants.MaxPlayers && clear; p++)
            {
                if (!_active[p]) continue;
                float dx = x - _x[p], dy = y - _y[p];
                clear = dx * dx + dy * dy >= minDistance * minDistance;
            }
            if (clear) break;
        }
        return (x, y);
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
                StateHash.Mix(ref h, ws.Cooldown);
            }
            StateHash.Mix(ref h, _modifiers[p].Count);
            StateHash.Mix(ref h, _itemEffects[p].Count);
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
            if (e.Behaviour != null)
                foreach (Enemies.BehaviourState b in e.Behaviour)
                {
                    StateHash.Mix(ref h, b.Phase);
                    StateHash.Mix(ref h, b.Timer);
                    StateHash.Mix(ref h, b.Cooldown);
                    StateHash.Mix(ref h, b.Telegraph);
                    StateHash.Mix(ref h, b.A);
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
        foreach (TelegraphState t in _telegraphs)
        {
            StateHash.Mix(ref h, t.Id);
            StateHash.Mix(ref h, t.X);
            StateHash.Mix(ref h, t.Y);
            StateHash.Mix(ref h, t.ImpactTick);
        }
        StateHash.Mix(ref h, _telegraphHits.Count);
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
        StateHash.Mix(ref h, _spawnCredit);
        StateHash.Mix(ref h, (int)_waveResult.Status);
        return h;
    }

    private enum MoveClaim : byte { None, Hold, Flow, Direction }

    /// <summary>Freeze (and later stun) cancels attacks: telegraphs drop, every behaviour goes back to idle.</summary>
    private void InterruptBehaviours(ref EnemyState e)
    {
        if (e.Behaviour == null) return;
        for (int b = 0; b < e.Behaviour.Length; b++)
        {
            if (e.Behaviour[b].Telegraph >= 0) RemoveTelegraph(e.Behaviour[b].Telegraph);
            if (e.Behaviour[b].Phase != 0) e.Behaviour[b].Cooldown = Math.Max(e.Behaviour[b].Cooldown, 30);
            e.Behaviour[b].Phase = 0;
            e.Behaviour[b].Telegraph = -1;
        }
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
                b.Dead = true;
                continue;
            }
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p] || _out[p]) continue;
                float dx = _x[p] - b.X, dy = _y[p] - b.Y, r = PlayerRadius + b.Radius;
                if (dx * dx + dy * dy >= r * r) continue;
                DamagePlayer(p, b.Damage, b.EnemyId, b.Kind);
                b.Dead = true;
                break;
            }
        }
        _enemyBullets.RemoveAll(b => b.Dead);
    }

    /// <summary>The <see cref="Enemies.IEnemyContext"/> behaviours see; reused, one enemy at a time.</summary>
    private sealed class EnemyRunner(World world) : Enemies.IEnemyContext
    {
        private int _index;

        public MoveClaim Claim { get; private set; }
        public float ClaimX { get; private set; }
        public float ClaimY { get; private set; }
        public float ClaimSpeed { get; private set; }

        private Enemies.IEnemyBehaviour? _behaviour;

        public void Begin(int index, Enemies.IEnemyBehaviour? behaviour = null)
        {
            _index = index;
            _behaviour = behaviour;
            Claim = MoveClaim.None;
        }

        public void SetBehaviour(Enemies.IEnemyBehaviour behaviour) => _behaviour = behaviour;

        private ref EnemyState Me => ref CollectionsMarshal.AsSpan(world._enemies)[_index];

        public ContentSet Content => world._content;
        public int Tick => world.Tick;
        public int EnemyId => Me.Id;
        public float X => Me.X;
        public float Y => Me.Y;
        public float Radius => world._content.EnemyList[Me.Def].Stats.Radius;
        public ref Pcg32 Random => ref world.Rng.System(RngSystem.EnemyAi);
        public (float HalfWidth, float HalfDepth) ArenaHalfSize => (world._arena.HalfWidth, world._arena.HalfDepth);

        public bool NearestPlayer(out float x, out float y, out float distance)
        {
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
            distance = best == float.MaxValue ? float.MaxValue : MathF.Sqrt(best);
            return best != float.MaxValue;
        }

        public bool ClearShot(float x, float y) => world._arena.ShotClear(Me.X, Me.Y, x, y);

        public void MoveAlongFlow(float speedScale = 1f)
        {
            Claim = MoveClaim.Flow;
            ClaimSpeed = speedScale;
        }

        public void MoveDirection(float dx, float dy, float speed)
        {
            float len = MathF.Sqrt(dx * dx + dy * dy);
            Claim = MoveClaim.Direction;
            ClaimX = len > 1e-6f ? dx / len : 0f;
            ClaimY = len > 1e-6f ? dy / len : 0f;
            ClaimSpeed = speed;
        }

        public void Hold() => Claim = MoveClaim.Hold;

        public int BeginTelegraph(TelegraphShape shape, float dirX, float dirY, float length, float width, int windupTicks, int count = 0)
        {
            int windup = Math.Max(windupTicks, world._content.Combat.TelegraphFloorTicks); // the floor holds even at runtime
            var t = new TelegraphState
            {
                Id = world._nextTelegraphId++, EnemyId = Me.Id, Shape = shape, X = Me.X, Y = Me.Y, DirX = dirX, DirY = dirY,
                Length = length, Width = width, Count = count, StartTick = world.Tick, ImpactTick = world.Tick + windup,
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

        public void DelayedBurst(float radius, int windupTicks, float damage, DamageKind kind)
        {
            int windup = Math.Max(windupTicks, world._content.Combat.TelegraphFloorTicks);
            var t = new TelegraphState
            {
                Id = world._nextTelegraphId++, EnemyId = -1, Shape = TelegraphShape.Circle, X = Me.X, Y = Me.Y, DirX = 0f, DirY = 1f,
                Length = radius, StartTick = world.Tick, ImpactTick = world.Tick + windup,
            };
            world._telegraphs.Add(t);
            world._pendingBursts.Add((t.Id, damage, kind));
            world._events.Add(new SimEvent(SimEventType.Telegraph, -1, Me.Id, Me.X, Me.Y, windup));
        }

        public float RayLength(float dirX, float dirY, float max)
        {
            float len = MathF.Sqrt(dirX * dirX + dirY * dirY);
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
            distance = best == float.MaxValue ? float.MaxValue : MathF.Sqrt(best);
            return best != float.MaxValue;
        }

        private bool SharesBehaviour(in EnemyState o)
        {
            if (_behaviour == null) return false;
            foreach (Enemies.CompiledBehaviour b in world._content.EnemyBehaviours(o.Def))
                if (ReferenceEquals(b.Behaviour, _behaviour)) return true;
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
                string[] tags = world._content.EnemyList[o.Def].Tags;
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

        public int HitPlayersInTelegraph(int telegraph, float damage, DamageKind kind, float knockback = 0f)
        {
            int i = world.TelegraphIndex(telegraph);
            if (i < 0 || world.Tick < world._telegraphs[i].ImpactTick) return 0; // never before impact
            TelegraphState t = world._telegraphs[i];
            int hits = 0;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!world._active[p] || world._out[p] || !t.Contains(world._x[p], world._y[p], PlayerRadius)) continue;
                if (!world._telegraphHits.Add(((long)t.Id << 4) | (uint)p)) continue; // once per telegraph
                world.DamagePlayer(p, damage, Me.Id, kind);
                if (knockback > 0f && !world._out[p])
                {
                    float dx = world._x[p] - t.X, dy = world._y[p] - t.Y, d = MathF.Max(1e-4f, MathF.Sqrt(dx * dx + dy * dy));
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
            float len = MathF.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 1e-6f) return;
            world._enemyBullets.Add(new EnemyBulletState
            {
                X = Me.X, Y = Me.Y, PrevX = Me.X, PrevY = Me.Y, VX = dirX / len * speed, VY = dirY / len * speed,
                Radius = radius, Damage = damage, Life = Math.Max(1, lifeTicks), EnemyId = Me.Id, Kind = kind,
            });
        }

        public void EndTelegraph(int telegraph) => world.RemoveTelegraph(telegraph);

        public void Die()
        {
            ref EnemyState e = ref Me;
            if (e.Dead) return;
            world.Kill(ref e, -1, -1, default);
        }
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

        public bool EnemyHasTag(string tag) => Array.IndexOf(world._content.EnemyList[world._enemies[_index].Def].Tags, tag) >= 0;

        public void Freeze(int ticks)
        {
            ref EnemyState e = ref CollectionsMarshal.AsSpan(world._enemies)[_index];
            e.FrozenTicks = Math.Max(e.FrozenTicks, ticks);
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

        public void Raise(string trigger, int target, float amount) =>
            _world._queue.RaiseFollowUp(_current, _current with { Trigger = trigger, Target = target, Amount = amount });

        public void Log(string text) => _world.ProcLog.Add(_world.Tick, _current.Depth, text);

        private void HandleEvent(EffectEvent ev)
        {
            if (ev.FollowUpDamage > 0f) _world.ApplyFollowUpHit(ev); // a deferred hit (chain jump) lands first
            if (ev.Source < 0) return;
            if (ev.Weapon >= 0) Run(ev, _world._content.WeaponEffects(ev.Weapon));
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
                float chance = fx.Chance;
                if (ev.Trigger == Triggers.OnHit) chance *= ev.ProcCoefficient; // proc coefficient scales on-hit chances
                if (chance <= 0f) continue;
                if (chance < 1f && Random.NextFloat() >= chance) continue;

                _current = ev with { Chain = new EffectChain(fx.Key, ev.Chain) };
                if (LogEnabled)
                    Log(string.Create(CultureInfo.InvariantCulture,
                        $"P{ev.Source + 1} {ev.Trigger["trigger:".Length..]} → {fx.SourceId} on enemy#{ev.Target} (depth {ev.Depth})"));
                foreach (CompiledVerbCall call in fx.Calls) call.Verb.Execute(call.Params, this);
            }
        }
    }
}
