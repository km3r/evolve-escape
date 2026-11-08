using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Encounters;

namespace Evolve.Core.Simulation;

/// <summary>
/// The world side of objective directors (M3 Issues 5–8): the objective's per-wave state and its marked targets.
/// </summary>
public sealed partial class World
{
    private ObjectiveState _objState;
    private readonly List<ObjectiveZone> _objZones = [];
    private readonly List<(float X, float Y)> _objSpawnPoints = [];
    private float _objSpawnScale = 1f;
    private readonly List<ObjectiveArea> _gas = [], _gasWarning = [];
    private float _gasShare;
    private readonly bool[] _exited = new bool[SimConstants.MaxPlayers];
    private readonly List<ObjectiveArea> _doorWarnings = [];
    private readonly List<Rect> _doorsApplied = [];

    private readonly record struct PendingHazard(int Telegraph, Rect Area, int ImpactTick, int LiveTicks, float Damage);
    private readonly List<PendingHazard> _pendingHazards = [];

    /// <summary>Live-floor bands whose warning has run out become hostile zones (players take zone damage inside).</summary>
    private void TickPendingHazards()
    {
        for (int i = _pendingHazards.Count - 1; i >= 0; i--)
        {
            PendingHazard h = _pendingHazards[i];
            if (Tick < h.ImpactTick) continue;
            _pendingHazards.RemoveAt(i);
            RemoveTelegraph(h.Telegraph);
            AddZone(new ZoneState
            {
                Hostile = true, HurtsEnemies = true, X = (h.Area.MinX + h.Area.MaxX) * 0.5f, Y = (h.Area.MinY + h.Area.MaxY) * 0.5f,
                HalfWidth = (h.Area.MaxX - h.Area.MinX) * 0.5f, HalfDepth = (h.Area.MaxY - h.Area.MinY) * 0.5f,
                Damage = h.Damage, RemainingTicks = h.LiveTicks, Owner = -1, Weapon = -1, Status = -1,
            });
        }
    }

    /// <summary>Doors about to rise or drop (striped warning, at least 60 f ahead), for the HUD.</summary>
    public IReadOnlyList<ObjectiveArea> DoorWarnings => _doorWarnings;

    /// <summary>Closed doors (the arena's runtime walls that block bodies, not shots).</summary>
    public IReadOnlyList<Rect> Doors => _arena.Doors;

    private bool IsPendingHazard(int telegraph)
    {
        foreach (PendingHazard ph in _pendingHazards) if (ph.Telegraph == telegraph) return true;
        return false;
    }

    /// <summary>A new arena (and flow field) has no doors: forget the old arena's.</summary>
    private void ClearAppliedDoors() => _doorsApplied.Clear();

    /// <summary>Apply a new set of closed doors: flow field cells, then push every body out of a door that rose.</summary>
    private void ApplyDoors(IReadOnlyList<ObjectiveArea> closed)
    {
        if (closed.Count == _doorsApplied.Count)
        {
            bool same = true;
            for (int i = 0; i < closed.Count && same; i++)
                same = _doorsApplied.Contains(new Rect(closed[i].MinX, closed[i].MinY, closed[i].MaxX, closed[i].MaxY, false));
            if (same) return; // unchanged: no allocation on the common tick
        }
        var next = new List<Rect>();
        foreach (ObjectiveArea a in closed) next.Add(new Rect(a.MinX, a.MinY, a.MaxX, a.MaxY, false));
        foreach (Rect r in _doorsApplied) _flow.SetDynamic(r, false);
        foreach (Rect r in next) _flow.SetDynamic(r, true);
        _enemyFlow = _objFlow = null; // the bots' fields rebuild with the new doors
        _doorsApplied.Clear();
        _doorsApplied.AddRange(next);
        _arena.SetDoors(next);
        // Push-out (lockdown-ai.md door rules): nobody stays inside a door that went solid.
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) (_x[p], _y[p]) = _arena.Resolve(_x[p], _y[p], PlayerRadius);
        System.Span<EnemyState> enemies = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
            if (!enemies[i].Dead) (enemies[i].X, enemies[i].Y) = _arena.Resolve(enemies[i].X, enemies[i].Y, EnemyRadius(enemies[i]));
    }

    /// <summary>Sealed gas areas and the next step's warning this tick (Escape), for the HUD.</summary>
    public IReadOnlyList<ObjectiveArea> GasAreas => _gas;
    public IReadOnlyList<ObjectiveArea> GasWarnings => _gasWarning;

    /// <summary>True for a player locked on the exit pad (Escape): no movement, invulnerable, still firing.</summary>
    public bool IsExited(int slot) => _exited[slot];

    private bool InGas(float x, float y)
    {
        foreach (ObjectiveArea a in _gas) if (a.Contains(x, y)) return true;
        return false;
    }

    /// <summary>The gas, 4 times a second (interactions.md §11.5): % max HP, ignores armor, dodge and DR, never fires on-hurt.
    /// Enemies take the same share; a gas kill credits nobody and drops nothing.</summary>
    private void TickGas()
    {
        if (_gas.Count == 0 || _waveTicks % (SimConstants.TickRate / 4) != 0) return;
        float share = _gasShare / 4f;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || _exited[p] || _god[p] || IsInvulnerable(p) || !InGas(_x[p], _y[p])) continue;
            _hp[p] -= MaxHp(p) * share;
            _events.Add(new SimEvent(SimEventType.PlayerHurt, p, -1, _x[p], _y[p], MaxHp(p) * share));
            if (_hp[p] <= 0f)
            {
                _hp[p] = 0f;
                _out[p] = true;
                _events.Add(new SimEvent(SimEventType.PlayerOut, p, -1, _x[p], _y[p], 0f));
                OnPlayerOut(p);
            }
        }
        System.Span<EnemyState> enemies = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.Dead || IsObjectiveTarget(e) || !InGas(e.X, e.Y)) continue;
            e.Hp -= e.MaxHp * share;
            if (e.Hp > 0f) continue;
            e.Dead = true; // an environment kill: no credit, no drops (digest C6)
            _events.Add(new SimEvent(SimEventType.Kill, -1, e.Id, e.X, e.Y, 0f, -1));
        }
    }

    /// <summary>A safe point for a second wind in the gas: straight out of the gas and its warning, toward open floor.</summary>
    private (float X, float Y) OutOfGas(float x, float y)
    {
        for (int i = 0; i < 4; i++)
        {
            bool moved = false;
            foreach (ObjectiveArea a in _gas.Concat(_gasWarning))
                if (a.Contains(x, y))
                {
                    x = a.MinX <= -_arena.HalfWidth + 0.01f ? a.MaxX + 1f : a.MinX - 1f;
                    moved = true;
                }
            if (!moved) break;
        }
        return _arena.Resolve(x, y, PlayerRadius);
    }

    /// <summary>True for an objective target (a vent): damage only (interactions.md §11.2).</summary>
    internal bool IsObjectiveTarget(in EnemyState e) => _content.EnemyList[e.Def].ObjectiveTarget;

    /// <summary>The zones the objective shows this tick (Hold), for the HUD.</summary>
    public IReadOnlyList<ObjectiveZone> ObjectiveZones => _objZones;
    private readonly List<int> _marked = [];
    private ObjectiveWorld? _objWorldInstance;
    private ObjectiveWorld _objWorld => _objWorldInstance ??= new ObjectiveWorld(this);

    /// <summary>True for an objective's marked target (Hunt), for the HUD marker.</summary>
    public bool IsMarked(int enemyId) => _marked.Contains(enemyId);

    /// <summary>The marked targets (enemy IDs, spawn order; dead ones included until the wave ends).</summary>
    public IReadOnlyList<int> MarkedTargets => _marked;

    private int MarkedAlive
    {
        get
        {
            int n = 0;
            foreach (int id in _marked)
                if (_enemyIndexById.TryGetValue(id, out int i) && !_enemies[i].Dead) n++;
            return n;
        }
    }

    private int _objAliveCap = int.MaxValue;
    private int _spawnBurstTicks;

    /// <summary>
    /// A Hunt socket (containment.md): among free sockets (no live marked target within 2 u), the one farthest from the
    /// team's centroid that is at least <paramref name="minDistance"/> from every player; if none is, the free one farthest
    /// from the nearest player.
    /// </summary>
    private (float X, float Y) SocketPoint(float[][] sockets, float minDistance)
    {
        float cx = 0f, cy = 0f;
        int n = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && !_out[p]) { cx += _x[p]; cy += _y[p]; n++; }
        if (n > 0) { cx /= n; cy /= n; }
        int best = -1, fallback = -1;
        float bestD = -1f, fallbackD = -1f;
        for (int i = 0; i < sockets.Length; i++)
        {
            float sx = sockets[i][0], sy = sockets[i][1];
            bool taken = false;
            foreach (int id in _marked)
                if (_enemyIndexById.TryGetValue(id, out int k) && !_enemies[k].Dead)
                {
                    float tx = _enemies[k].X - sx, ty = _enemies[k].Y - sy;
                    taken |= tx * tx + ty * ty < 4f;
                }
            if (taken) continue;
            float near = float.MaxValue;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p] || _out[p]) continue;
                float dx = sx - _x[p], dy = sy - _y[p];
                near = MathF.Min(near, MathF.Sqrt(dx * dx + dy * dy));
            }
            float fromTeam = (sx - cx) * (sx - cx) + (sy - cy) * (sy - cy);
            if (near >= minDistance && fromTeam > bestD) { bestD = fromTeam; best = i; }
            if (near > fallbackD) { fallbackD = near; fallback = i; }
        }
        int pick = best >= 0 ? best : fallback >= 0 ? fallback : 0;
        return _arena.Resolve(sockets[pick][0], sockets[pick][1], _maxEnemyRadius);
    }

    /// <summary>A spawn vent or gate from the wave's data (≥ the point distance from every player; else the farthest), jittered.</summary>
    private (float X, float Y) DataSpawnPoint(ref Pcg32 rng, WaveSpawnsDef spawns)
    {
        float[][] pts = spawns.Points;
        Span<int> ok = stackalloc int[pts.Length];
        int count = 0, far = 0;
        float farD = -1f;
        for (int i = 0; i < pts.Length; i++)
        {
            float near = float.MaxValue;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p]) continue;
                float dx = pts[i][0] - _x[p], dy = pts[i][1] - _y[p];
                near = MathF.Min(near, MathF.Sqrt(dx * dx + dy * dy));
            }
            if (near >= spawns.PointMinPlayerDistance) ok[count++] = i;
            if (near > farD) { farD = near; far = i; }
        }
        int pick = count > 0 ? ok[rng.NextInt(count)] : far;
        float a = rng.NextFloat() * MathF.Tau;
        return _arena.Resolve(pts[pick][0] + MathF.Cos(a) * 1.2f, pts[pick][1] + MathF.Sin(a) * 1.2f, _maxEnemyRadius);
    }

    private void ResetObjectiveState()
    {
        _objState = default;
        _objAliveCap = int.MaxValue;
        _spawnBurstTicks = 0;
        _marked.Clear();
        _objZones.Clear();
        _objSpawnPoints.Clear();
        _objSpawnScale = 1f;
        _gas.Clear();
        _gasWarning.Clear();
        Array.Clear(_exited);
        _doorWarnings.Clear();
        ApplyDoors([]);
        _pendingHazards.Clear();
    }

    /// <summary>A point inside the frame, at least <paramref name="minDistance"/> from every player (else the farthest tried).</summary>
    private (float X, float Y) InsideSpawnPoint(ref Pcg32 rng, float minDistance)
    {
        float halfW = (_arena.HalfWidth - 2f) * 0.8f, halfD = (_arena.HalfDepth - 2f) * 0.8f;
        (float X, float Y) best = (0f, 0f);
        float bestD = -1f;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float x = (rng.NextFloat() * 2f - 1f) * halfW, y = (rng.NextFloat() * 2f - 1f) * halfD;
            if (_arena.Blocked(x, y, _maxEnemyRadius)) continue;
            float near = float.MaxValue;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p]) continue;
                float dx = x - _x[p], dy = y - _y[p];
                near = MathF.Min(near, MathF.Sqrt(dx * dx + dy * dy));
            }
            if (near >= minDistance) return (x, y);
            if (near > bestD) { bestD = near; best = (x, y); }
        }
        return best;
    }

    /// <summary>A spawn point next to one of the open vents (the objective's spawn points), jittered.</summary>
    private (float X, float Y) VentSpawnPoint(ref Pcg32 rng)
    {
        (float x, float y) = _objSpawnPoints[rng.NextInt(_objSpawnPoints.Count)];
        float a = rng.NextFloat() * MathF.Tau;
        return _arena.Resolve(x + MathF.Cos(a) * 1.5f, y + MathF.Sin(a) * 1.5f, _maxEnemyRadius);
    }

    private void MixObjectiveHash(ref ulong h)
    {
        StateHash.Mix(ref h, _objState.Spawned);
        StateHash.Mix(ref h, _objState.NextTick);
        StateHash.Mix(ref h, _objState.Counter);
        StateHash.Mix(ref h, _objState.Charge);
        if (_objState.Meters != null) foreach (float m in _objState.Meters) StateHash.Mix(ref h, m);
        foreach (int id in _marked) StateHash.Mix(ref h, id);
        StateHash.Mix(ref h, _objSpawnScale);
        StateHash.Mix(ref h, _objAliveCap);
        StateHash.Mix(ref h, _spawnBurstTicks);
        foreach (ObjectiveArea a in _gas) { StateHash.Mix(ref h, a.MinX); StateHash.Mix(ref h, a.MaxX); }
        for (int p = 0; p < SimConstants.MaxPlayers; p++) StateHash.Mix(ref h, _exited[p] ? 1 : 0);
        foreach (PendingHazard ph in _pendingHazards) { StateHash.Mix(ref h, ph.Telegraph); StateHash.Mix(ref h, ph.ImpactTick); }
        foreach ((float x, float y) in _objSpawnPoints) { StateHash.Mix(ref h, x); StateHash.Mix(ref h, y); }
    }

    private sealed class ObjectiveWorld(World w) : IObjectiveWorld
    {
        public int ElapsedTicks => w._waveTicks;
        public int PlayerCount => w.Setup.PlayerCount;
        public int PlayersUp
        {
            get
            {
                int n = 0;
                for (int p = 0; p < SimConstants.MaxPlayers; p++) if (w._active[p] && !w._out[p]) n++;
                return n;
            }
        }
        public int MarkedAlive => w.MarkedAlive;

        public int PlayersInside(float x, float y, float radius)
        {
            int n = 0;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!w._active[p] || w._out[p]) continue;
                float dx = w._x[p] - x, dy = w._y[p] - y;
                if (dx * dx + dy * dy <= radius * radius) n++;
            }
            return n;
        }

        public void ShowZone(float x, float y, float radius, float fill, bool goal = true) => w._objZones.Add(new ObjectiveZone(x, y, radius, fill, goal));

        public (float HalfWidth, float HalfDepth) ArenaHalf => (w._arena.HalfWidth, w._arena.HalfDepth);

        public void SetGas(IReadOnlyList<ObjectiveArea> sealedAreas, IReadOnlyList<ObjectiveArea> warning, float maxHpShare)
        {
            w._gas.Clear();
            w._gas.AddRange(sealedAreas);
            w._gasWarning.Clear();
            w._gasWarning.AddRange(warning);
            w._gasShare = maxHpShare;
        }

        public (float X, float Y) PlayerAt(int slot) => (w._x[slot], w._y[slot]);
        public bool IsUpPlayer(int slot) => w._active[slot] && !w._out[slot];
        public bool IsReturningPlayer(int slot) => w._active[slot] && w._out[slot] && w._secondWindAt[slot] >= 0;
        public void Exit(int slot) { if (IsUpPlayer(slot)) w._exited[slot] = true; }
        public bool IsExited(int slot) => w._exited[slot];

        public int BossPhaseOf(int enemyId) => w._enemyIndexById.TryGetValue(enemyId, out int i) ? w._enemies[i].BossPhase : 0;
        public bool InBreather(int enemyId) => w._enemyIndexById.TryGetValue(enemyId, out int i) && w._enemies[i].BreatherTicks > 0;

        public void SetShelled(int enemyId, bool closed)
        {
            if (!w._enemyIndexById.TryGetValue(enemyId, out int i)) return;
            ref EnemyState e = ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(w._enemies)[i];
            if (closed && !e.Shelled) e.ShellJustClosed = true; // a window ended
            e.Shelled = closed;
        }

        public void SetDoors(IReadOnlyList<ObjectiveArea> closed, IReadOnlyList<ObjectiveArea> warning)
        {
            w.ApplyDoors(closed);
            w._doorWarnings.Clear();
            w._doorWarnings.AddRange(warning);
        }

        public int SpawnUnmarked(string enemyId, float x, float y, float hp)
        {
            EnemyDef def = w._content.Enemy(enemyId);
            return w.SpawnEnemy(enemyId, x, y, -1, hp / MathF.Max(1f, def.Stats.Hp));
        }

        public void Remove(int enemyId)
        {
            if (!w._enemyIndexById.TryGetValue(enemyId, out int i)) return;
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(w._enemies)[i].Dead = true;
        }

        public int SpawnBoss(string enemyId, float x, float y)
        {
            int id = w.SpawnBoss(enemyId, x, y);
            w._marked.Add(id);
            return id;
        }

        public float BossHpShare(int enemyId) =>
            enemyId >= 0 && w._enemyIndexById.TryGetValue(enemyId, out int i) && !w._enemies[i].Dead ? MathF.Max(0f, w._enemies[i].Hp / MathF.Max(1f, w._enemies[i].MaxHp)) : 0f;

        public int SpawnObjective(string enemyId, float x, float y, float hp)
        {
            EnemyDef def = w._content.Enemy(enemyId);
            int id = w.SpawnEnemy(enemyId, x, y, -1, hp / MathF.Max(1f, def.Stats.Hp));
            w._marked.Add(id);
            return id;
        }

        public int MarkedId(int index) => index >= 0 && index < w._marked.Count ? w._marked[index] : -1;

        public bool IsUp(int enemyId) => w._enemyIndexById.TryGetValue(enemyId, out int i) && !w._enemies[i].Dead;

        public void SetSpawns(IReadOnlyList<(float X, float Y)> points, float scale)
        {
            w._objSpawnPoints.Clear();
            w._objSpawnPoints.AddRange(points);
            w._objSpawnScale = MathF.Max(0f, scale);
        }

        public bool PlayerNear(float x, float y, float radius) => PlayersInside(x, y, radius) > 0;
        public ref Pcg32 Random => ref w.Rng.System(RngSystem.Encounters);

        public int Kills => w._waveKills;

        public void LimitAlive(int maxAlive) => w._objAliveCap = Math.Max(0, maxAlive);

        public System.Collections.Generic.IReadOnlyList<float[]> SpawnPoints => w._wave?.Def.Spawns.Points ?? [];
        public int AliveCap => w.WaveAliveCap;
        public void SetSpawnBurst(int ticks) => w._spawnBurstTicks = Math.Max(0, ticks);
        public IReadOnlyList<ObjectiveZone> Zones => w._objZones;

        public int SpawnTarget(string enemyId, float hp, float minPlayerDistance, float[][]? sockets = null, float rewardThreat = 0f)
        {
            ref Pcg32 rng = ref w.Rng.System(RngSystem.Encounters);
            (float x, float y) = sockets != null ? w.SocketPoint(sockets, minPlayerDistance) : w.InsideSpawnPoint(ref rng, minPlayerDistance);
            string? trait = w.RollEliteTrait(enemyId);
            int elite = trait != null ? w._content.EliteTraitIndex(trait) : -1;
            EnemyDef def = w._content.Enemy(enemyId);
            float baseHp = def.Stats.Hp * (elite >= 0 ? w._content.Combat.EliteHpMultiplier : 1f);
            int id = w.SpawnEnemy(enemyId, x, y, elite, hp / MathF.Max(1f, baseHp));
            w._marked.Add(id);
            if (rewardThreat > 0f && w._enemyIndexById.TryGetValue(id, out int k))
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(w._enemies)[k].RewardThreat = rewardThreat;
            return id;
        }

        public void SpawnNear(string enemyId, int count, int nearEnemyId, float radius)
        {
            if (count <= 0 || !w._enemyIndexById.TryGetValue(nearEnemyId, out int i)) return;
            EnemyState near = w._enemies[i];
            for (int k = 0; k < count; k++)
            {
                float a = k * MathF.Tau / count;
                w.SpawnEnemy(enemyId, near.X + MathF.Cos(a) * radius, near.Y + MathF.Sin(a) * radius, -1);
            }
        }
    }
}
