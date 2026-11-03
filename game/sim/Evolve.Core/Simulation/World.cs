using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>Read-only view of one enemy for rendering and tests. Indices change between ticks; use <see cref="Id"/>.</summary>
public struct EnemyState
{
    public int Id;
    /// <summary>Index into <see cref="ContentSet.EnemyList"/>.</summary>
    public int Def;
    public float X, Y, PrevX, PrevY, Hp;
    internal bool Dead;
}

/// <summary>Read-only view of one projectile.</summary>
public struct ProjectileState
{
    public float X, Y, PrevX, PrevY, VX, VY, Damage;
    public int Life;
    public int Owner;
    internal bool Dead;
}

/// <summary>
/// The game world for one run, advanced in fixed 60 Hz ticks. Content-driven (ADR-0003): weapons and enemies come
/// from a <see cref="ContentSet"/>. Same content + setup + commands = same state (<see cref="ComputeHash"/>).
/// M0 scope: movement, auto weapons firing projectiles, hits and kills. Effects, stats, encounters come later.
/// </summary>
public sealed class World
{
    private const float ProjectileRadius = 0.15f;
    private const float PlayerSpeed = 6f; // placeholder until characters come from content

    private static readonly float[] SpawnX = [0f, 2f, -2f, 0f];
    private static readonly float[] SpawnY = [0f, 0f, 0f, 2f];

    private readonly ContentSet _content;
    private readonly bool[] _active = new bool[SimConstants.MaxPlayers];
    private readonly float[] _x = new float[SimConstants.MaxPlayers];
    private readonly float[] _y = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevX = new float[SimConstants.MaxPlayers];
    private readonly float[] _prevY = new float[SimConstants.MaxPlayers];
    private readonly int[] _weapon = new int[SimConstants.MaxPlayers];
    private readonly float[] _cooldown = new float[SimConstants.MaxPlayers];
    private readonly List<EnemyState> _enemies = [];
    private readonly List<ProjectileState> _projectiles = [];
    private readonly List<SimEvent> _events = [];
    private int _nextEnemyId;

    public World(ContentSet content, WorldSetup setup)
    {
        _content = content;
        Setup = setup;
        if (setup.PlayerCount < 1 || setup.PlayerCount > SimConstants.MaxPlayers)
            throw new ArgumentOutOfRangeException(nameof(setup), "PlayerCount must be 1-4");
        if (setup.PlayerWeapons.Length < setup.PlayerCount)
            throw new ArgumentException("need one starting weapon per active player", nameof(setup));

        Rng = new RngStreams(setup.Seed);
        for (int p = 0; p < setup.PlayerCount; p++)
        {
            if (!content.HasWeapon(setup.PlayerWeapons[p]))
                throw new ArgumentException($"unknown weapon '{setup.PlayerWeapons[p]}' for slot {p}", nameof(setup));
            _active[p] = true;
            _x[p] = _prevX[p] = SpawnX[p];
            _y[p] = _prevY[p] = SpawnY[p];
            _weapon[p] = content.WeaponIndex(setup.PlayerWeapons[p]);
        }
        foreach (EnemySpawn spawn in setup.Enemies) SpawnEnemy(spawn.Enemy, spawn.X, spawn.Y);
    }

    public WorldSetup Setup { get; }
    public RngStreams Rng { get; }
    public int Tick { get; private set; }

    /// <summary>Events from the last <see cref="Step"/>.</summary>
    public IReadOnlyList<SimEvent> Events => _events;

    public ReadOnlySpan<EnemyState> Enemies => CollectionsMarshal.AsSpan(_enemies);
    public ReadOnlySpan<ProjectileState> Projectiles => CollectionsMarshal.AsSpan(_projectiles);

    public bool IsActive(int slot) => _active[slot];
    public (float X, float Y) Position(int slot) => (_x[slot], _y[slot]);
    public (float X, float Y) PreviousPosition(int slot) => (_prevX[slot], _prevY[slot]);
    public string WeaponId(int slot) => _content.WeaponList[_weapon[slot]].Id;
    public string EnemyDefId(int defIndex) => _content.EnemyList[defIndex].Id;

    /// <summary>Spawn an enemy by content ID. Returns its id.</summary>
    public int SpawnEnemy(string enemyId, float x, float y)
    {
        EnemyDef def = _content.Enemy(enemyId);
        int id = _nextEnemyId++;
        _enemies.Add(new EnemyState { Id = id, Def = _content.EnemyIndex(enemyId), X = x, Y = y, PrevX = x, PrevY = y, Hp = def.Stats.Hp });
        return id;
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
        _enemies.RemoveAll(e => e.Dead);
        _projectiles.RemoveAll(p => p.Dead);
        Tick++;
    }

    private void MovePlayers(ReadOnlySpan<PlayerCommand> commands)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _prevX[p] = _x[p];
            _prevY[p] = _y[p];
            if (!_active[p]) continue;

            float mx = commands[p].MoveX, my = commands[p].MoveY;
            float m2 = mx * mx + my * my;
            if (m2 > 1f)
            {
                float inv = 1f / MathF.Sqrt(m2);
                mx *= inv;
                my *= inv;
            }
            _x[p] += mx * PlayerSpeed * SimConstants.TickSeconds;
            _y[p] += my * PlayerSpeed * SimConstants.TickSeconds;
        }
    }

    private void FireWeapons()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p]) continue;
            WeaponDef weapon = _content.WeaponList[_weapon[p]];
            _cooldown[p] -= 1f;
            if (_cooldown[p] > 0f) continue;

            int target = NearestEnemy(_x[p], _y[p], weapon.Stats.Range);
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
                Damage = weapon.Stats.Damage,
                Life = (int)MathF.Ceiling(weapon.Stats.Range / speed * SimConstants.TickRate),
                Owner = p,
            });
            _events.Add(new SimEvent(SimEventType.Shot, p, -1, _x[p], _y[p], 0f));
            _cooldown[p] += SimConstants.TickRate / weapon.Stats.AttacksPerSecond;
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
                float reach = ProjectileRadius + _content.EnemyList[e.Def].Stats.Radius;
                float dx = e.X - pr.X, dy = e.Y - pr.Y;
                if (dx * dx + dy * dy >= reach * reach) continue;

                e.Hp -= pr.Damage;
                _events.Add(new SimEvent(SimEventType.Hit, pr.Owner, e.Id, pr.X, pr.Y, pr.Damage));
                if (e.Hp <= 0f)
                {
                    e.Dead = true;
                    _events.Add(new SimEvent(SimEventType.Kill, pr.Owner, e.Id, e.X, e.Y, 0f));
                }
                pr.Dead = true;
                break;
            }
        }
    }

    /// <summary>FNV-1a hash of the full simulation state, for replay checkpoints and determinism tests.</summary>
    public ulong ComputeHash()
    {
        ulong h = StateHash.Seed;
        StateHash.Mix(ref h, Tick);
        StateHash.Mix(ref h, _nextEnemyId);
        Rng.MixInto(ref h);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _active[p]);
            StateHash.Mix(ref h, _x[p]);
            StateHash.Mix(ref h, _y[p]);
            StateHash.Mix(ref h, _weapon[p]);
            StateHash.Mix(ref h, _cooldown[p]);
        }
        foreach (EnemyState e in _enemies)
        {
            StateHash.Mix(ref h, e.Id);
            StateHash.Mix(ref h, e.Def);
            StateHash.Mix(ref h, e.X);
            StateHash.Mix(ref h, e.Y);
            StateHash.Mix(ref h, e.Hp);
        }
        foreach (ProjectileState p in _projectiles)
        {
            StateHash.Mix(ref h, p.X);
            StateHash.Mix(ref h, p.Y);
            StateHash.Mix(ref h, p.VX);
            StateHash.Mix(ref h, p.VY);
            StateHash.Mix(ref h, p.Damage);
            StateHash.Mix(ref h, p.Life);
            StateHash.Mix(ref h, p.Owner);
        }
        return h;
    }
}
