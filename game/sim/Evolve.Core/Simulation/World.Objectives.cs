using System;
using System.Collections.Generic;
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

    private void ResetObjectiveState()
    {
        _objState = default;
        _marked.Clear();
        _objZones.Clear();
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

    private void MixObjectiveHash(ref ulong h)
    {
        StateHash.Mix(ref h, _objState.Spawned);
        StateHash.Mix(ref h, _objState.NextTick);
        StateHash.Mix(ref h, _objState.Counter);
        StateHash.Mix(ref h, _objState.Charge);
        if (_objState.Meters != null) foreach (float m in _objState.Meters) StateHash.Mix(ref h, m);
        foreach (int id in _marked) StateHash.Mix(ref h, id);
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

        public void ShowZone(float x, float y, float radius, float fill) => w._objZones.Add(new ObjectiveZone(x, y, radius, fill));
        public ref Pcg32 Random => ref w.Rng.System(RngSystem.Encounters);

        public int SpawnTarget(string enemyId, float hp, float minPlayerDistance)
        {
            ref Pcg32 rng = ref w.Rng.System(RngSystem.Encounters);
            (float x, float y) = w.InsideSpawnPoint(ref rng, minPlayerDistance);
            string? trait = w.RollEliteTrait(enemyId);
            int elite = trait != null ? w._content.EliteTraitIndex(trait) : -1;
            EnemyDef def = w._content.Enemy(enemyId);
            float baseHp = def.Stats.Hp * (elite >= 0 ? w._content.Combat.EliteHpMultiplier : 1f);
            int id = w.SpawnEnemy(enemyId, x, y, elite, hp / MathF.Max(1f, baseHp));
            w._marked.Add(id);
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
