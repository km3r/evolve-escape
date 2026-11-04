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
    internal bool Dead;
    /// <summary>One slot per status (index = <see cref="ContentSet.Statuses"/>), allocated on the first status.</summary>
    internal StatusSlot?[]? Statuses;

    /// <summary>The enemy's slot for a status, or null.</summary>
    public readonly StatusSlot? Status(int statusIndex) =>
        Statuses != null && statusIndex < Statuses.Length ? Statuses[statusIndex] : null;

    /// <summary>Stacks of a status on this enemy (0 if none).</summary>
    public readonly int StatusStacks(int statusIndex) => Status(statusIndex)?.Stacks.Count ?? 0;
}

/// <summary>Read-only view of one projectile.</summary>
public struct ProjectileState
{
    public float X, Y, PrevX, PrevY, VX, VY;
    public int Life;
    public int Owner;
    /// <summary>Index into <see cref="ContentSet.WeaponList"/>; damage is resolved on hit with the owner's stats.</summary>
    public int Weapon;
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

    private static readonly float[] SpawnX = [0f, 2f, -2f, 0f];
    private static readonly float[] SpawnY = [0f, 0f, 0f, 2f];

    private readonly ContentSet _content;
    private readonly bool[] _active = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _out = new bool[SimConstants.MaxPlayers];
    private readonly bool[] _god = new bool[SimConstants.MaxPlayers];
    private readonly float[] _x = new float[SimConstants.MaxPlayers];
    private readonly float[] _y = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevX = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevY = new float[SimConstants.MaxPlayers];
    private readonly int[] _weapon = new int[SimConstants.MaxPlayers];
    private readonly float[] _cooldown = new float[SimConstants.MaxPlayers];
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
        _camera = new CameraRules(content.Camera);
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
        }
        for (int p = 0; p < setup.PlayerCount; p++)
        {
            if (!content.HasWeapon(setup.PlayerWeapons[p]))
                throw new ArgumentException($"unknown weapon '{setup.PlayerWeapons[p]}' for slot {p}", nameof(setup));
            _active[p] = true;
            _x[p] = _prevX[p] = SpawnX[p];
            _y[p] = _prevY[p] = SpawnY[p];
            _weapon[p] = content.WeaponIndex(setup.PlayerWeapons[p]);
            if (p < setup.PlayerItems.Length)
                foreach (string itemId in setup.PlayerItems[p]) GiveItem(p, itemId);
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

    /// <summary>Replace a player's weapon (debug console; the shop replaces this in M2).</summary>
    public void SetWeapon(int slot, string weaponId)
    {
        if (!_active[slot]) throw new ArgumentException($"slot {slot} is not active", nameof(slot));
        _weapon[slot] = _content.WeaponIndex(weaponId);
        _cooldown[slot] = 0f;
    }

    public WorldSetup Setup { get; }
    public RngStreams Rng { get; }
    public int Tick { get; private set; }
    public ContentSet Content => _content;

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
    public string WeaponId(int slot) => _content.WeaponList[_weapon[slot]].Id;
    public string EnemyDefId(int defIndex) => _content.EnemyList[defIndex].Id;

    /// <summary>The frame the camera should show now: it fits every player, from closest zoom to max zoom-out.</summary>
    public CameraFrame CameraTarget => _camera.Frame(PlayerPositions());

    /// <summary>The damage breakdown of this player's most recent hit (debug overlay), or null.</summary>
    public DamageResult? LastHit(int slot) => _lastHit[slot];

    /// <summary>A stat's value for a player, in the context of their current weapon (so weapon-filtered modifiers show).</summary>
    public StatValue PlayerStat(int slot, StatDef stat) =>
        StatEvaluator.Evaluate(stat, _modifiers[slot], _content.WeaponList[_weapon[slot]].Tags);

    /// <summary>The damage stat's modifiers for a player's current weapon, split as the damage formula uses them.</summary>
    public (float Flat, float Increased, float More) DamageModifiers(int slot) =>
        DamageFormula.DamageModifiers(_content.Stats, _modifiers[slot], _content.WeaponList[_weapon[slot]].Tags);

    /// <summary>Give an item: its modifiers and effects apply to the player from now on. (Shop and debug console use this.)</summary>
    public void GiveItem(int slot, string itemId)
    {
        ItemDef item = _content.Item(itemId);
        _modifiers[slot].AddRange(item.Modifiers);
        _itemEffects[slot].AddRange(_content.ItemEffects(itemId));
    }

    /// <summary>Mark a player out (or back in). Revives arrive in M5; tests and the debug console use this.</summary>
    public void SetPlayerOut(int slot, bool isOut) => _out[slot] = isOut && _active[slot];

    /// <summary>Teleport a player (debug console, tests). The arena bounds still apply; the camera wall applies from the next move.</summary>
    public void SetPlayerPosition(int slot, float x, float y)
    {
        float halfW = Setup.ArenaWidth * 0.5f - PlayerRadius, halfD = Setup.ArenaDepth * 0.5f - PlayerRadius;
        _x[slot] = _prevX[slot] = Math.Clamp(x, -halfW, halfW);
        _y[slot] = _prevY[slot] = Math.Clamp(y, -halfD, halfD);
    }

    /// <summary>Spawn an enemy by content ID. Returns its id.</summary>
    public int SpawnEnemy(string enemyId, float x, float y)
    {
        EnemyDef def = _content.Enemy(enemyId);
        int id = _nextEnemyId++;
        _enemyIndexById[id] = _enemies.Count;
        _enemies.Add(new EnemyState { Id = id, Def = _content.EnemyIndex(enemyId), X = x, Y = y, PrevX = x, PrevY = y, Hp = def.Stats.Hp, SinceHit = 1000 });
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
        if (!_enemyIndexById.TryGetValue(enemyId, out int index)) return false;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[index];
        if (e.Dead) return false;

        StatusDef def = _content.Statuses[s];
        e.Statuses ??= new StatusSlot?[_content.Statuses.Count];
        StatusSlot slot = e.Statuses[s] ??= new StatusSlot(s) { TickTimer = _statusIntervalTicks[s] };
        slot.RemainingTicks = _statusDurationTicks[s];

        if (owner >= 0 && weapon < 0) weapon = _weapon[owner];
        float dps = owner >= 0
            ? DamageFormula.ScaleNonHit(_content.Stats, _modifiers[owner], _content.WeaponList[weapon].Tags, def.DamagePerSecond)
            : def.DamagePerSecond;
        int added = 0;
        while (added < stacks && slot.StackList.Count < def.MaxStacks)
        {
            slot.StackList.Add(new StatusStack(owner, weapon, dps, _nextStackOrder++));
            added++;
        }
        if (ProcLog.Enabled)
            ProcLog.Add(Tick, _runner.CurrentDepth, Fmt($"{PlayerName(owner)} applies {def.Id} +{added} → enemy#{enemyId} ({slot.StackList.Count}/{def.MaxStacks} stacks, {dps:0.##}/s each)"));
        return true;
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
        }
        Span<ProjectileState> projectiles = CollectionsMarshal.AsSpan(_projectiles);
        for (int i = 0; i < projectiles.Length; i++)
        {
            projectiles[i].PrevX = projectiles[i].X;
            projectiles[i].PrevY = projectiles[i].Y;
        }

        MovePlayers(commands);
        FireWeapons();
        UpdateProjectiles();
        TickStatuses();
        _queue.Process(_runner.Handle);

        if (_enemies.RemoveAll(e => e.Dead) > 0)
        {
            _enemyIndexById.Clear();
            for (int i = 0; i < _enemies.Count; i++) _enemyIndexById[_enemies[i].Id] = i;
        }
        _projectiles.RemoveAll(p => p.Dead);
        if (_wave != null) TickWave(_wave);
        Tick++;
    }

    private void MovePlayers(ReadOnlySpan<PlayerCommand> commands)
    {
        StatDef? moveStat = _content.Stats.ByRole(StatRole.MoveSpeed);
        float halfW = Setup.ArenaWidth * 0.5f - PlayerRadius, halfD = Setup.ArenaDepth * 0.5f - PlayerRadius;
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
            float speed = PlayerSpeed * (1f + (moveStat != null ? PlayerStat(p, moveStat).Value : 0f));
            float x = _x[p] + mx * speed * SimConstants.TickSeconds;
            float y = _y[p] + my * speed * SimConstants.TickSeconds;

            // The hard camera wall (Q-059): nobody may stretch the group past the max-zoom frame inset.
            (x, y) = _camera.ClampToWall(PlayerPositions(), p, x, y);
            _x[p] = Math.Clamp(x, -halfW, halfW);
            _y[p] = Math.Clamp(y, -halfD, halfD);
        }
    }

    private CameraPlayers PlayerPositions()
    {
        var players = new CameraPlayers();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) players.Set(p, _x[p], _y[p]);
        return players;
    }

    private void FireWeapons()
    {
        StatDef? attackSpeed = _content.Stats.ByRole(StatRole.AttackSpeed);
        StatDef? rangeStat = _content.Stats.ByRole(StatRole.Range);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p]) continue;
            WeaponDef weapon = _content.WeaponList[_weapon[p]];
            _cooldown[p] -= 1f;
            if (_cooldown[p] > 0f) continue;

            float range = weapon.Stats.Range * (1f + (rangeStat != null ? PlayerStat(p, rangeStat).Value : 0f));
            int target = NearestEnemy(_x[p], _y[p], range);
            if (target < 0)
            {
                _cooldown[p] = 0f; // stay ready; don't bank shots
                continue;
            }

            EnemyState e = _enemies[target];
            float dx = e.X - _x[p], dy = e.Y - _y[p];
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

            float speed = weapon.Stats.ProjectileSpeed;
            _projectiles.Add(new ProjectileState
            {
                X = _x[p], Y = _y[p], PrevX = _x[p], PrevY = _y[p],
                VX = dx * speed, VY = dy * speed,
                Life = (int)MathF.Ceiling(range / speed * SimConstants.TickRate),
                Owner = p,
                Weapon = _weapon[p],
            });
            _events.Add(new SimEvent(SimEventType.Shot, p, -1, _x[p], _y[p], 0f));

            float rate = weapon.Stats.AttacksPerSecond * (1f + (attackSpeed != null ? PlayerStat(p, attackSpeed).Value : 0f));
            _cooldown[p] += SimConstants.TickRate / MathF.Max(0.01f, rate);
        }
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
            if (d2 < best)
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

        for (int i = 0; i < projectiles.Length; i++)
        {
            ref ProjectileState pr = ref projectiles[i];
            pr.X += pr.VX * SimConstants.TickSeconds;
            pr.Y += pr.VY * SimConstants.TickSeconds;
            if (--pr.Life <= 0)
            {
                pr.Dead = true;
                continue;
            }

            for (int j = 0; j < enemies.Length; j++)
            {
                ref EnemyState e = ref enemies[j];
                if (e.Dead) continue;
                EnemyDef def = _content.EnemyList[e.Def];
                float reach = ProjectileRadius + def.Stats.Radius;
                float dx = e.X - pr.X, dy = e.Y - pr.Y;
                if (dx * dx + dy * dy >= reach * reach) continue;

                WeaponDef weapon = _content.WeaponList[pr.Weapon];
                DamageResult hit = DamageFormula.Resolve(_content.Stats, new HitInput(
                    weapon.Stats.Damage, weapon.Tags, _modifiers[pr.Owner], def.Stats.Armor, Rng.System(RngSystem.Combat).NextFloat()));
                _lastHit[pr.Owner] = hit;

                e.Hp -= hit.Final;
                e.SinceHit = 0;
                _events.Add(new SimEvent(SimEventType.Hit, pr.Owner, e.Id, pr.X, pr.Y, hit.Final));

                // The hit is a root event (depth 0); its on-hit effects run from the queue, never inline.
                var hitEvent = new EffectEvent(Triggers.OnHit, 0, pr.Owner, pr.Weapon, e.Id, pr.X, pr.Y, hit.Final, weapon.Stats.ProcCoefficient);
                _queue.RaiseRoot(hitEvent);
                if (e.Hp <= 0f)
                {
                    if (ProcLog.Enabled)
                        ProcLog.Add(Tick, 0, Fmt($"{PlayerName(pr.Owner)} hit kills enemy#{e.Id} → credit {PlayerName(pr.Owner)}"));
                    Kill(ref e, pr.Owner, pr.Weapon, hitEvent);
                }
                pr.Dead = true;
                break;
            }
        }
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
        float armorFactor = DamageFormula.ArmorFactor(_content.Stats, _content.EnemyList[e.Def].Stats.Armor);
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
        e.Dead = true;
        _events.Add(new SimEvent(SimEventType.Kill, credit, e.Id, e.X, e.Y, 0f));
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
        float halfW = Setup.ArenaWidth * 0.5f - 1f, halfD = Setup.ArenaDepth * 0.5f - 1f;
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
            bool clear = true;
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
            StateHash.Mix(ref h, _x[p]);
            StateHash.Mix(ref h, _y[p]);
            StateHash.Mix(ref h, _weapon[p]);
            StateHash.Mix(ref h, _cooldown[p]);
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
        }
        _queue.MixInto(ref h);
        StateHash.Mix(ref h, _waveTicks);
        StateHash.Mix(ref h, _waveKills);
        StateHash.Mix(ref h, _waveSpawned);
        StateHash.Mix(ref h, _spawnCredit);
        StateHash.Mix(ref h, (int)_waveResult.Status);
        return h;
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
