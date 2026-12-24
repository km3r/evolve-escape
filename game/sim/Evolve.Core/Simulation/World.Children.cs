using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>Enemies other enemies make: children that aren't quota (Splitter, Hive Node), and a spawner's count of its own.</summary>
public sealed partial class World
{
    /// <summary>IDs of this wave's children (<see cref="EnemyDef.CountsForQuota"/> false): their kills aren't quota.</summary>
    private readonly HashSet<int> _children = [];

    /// <summary>The wave's enemy HP multiplier for an enemy that isn't bought from the budget.</summary>
    private float WaveEnemyHpScale => _scaling.EnemyHp(_wave?.Def.Spawns.Budget is WaveBudgetDef b ? _scaling.ByPlayers(b.EnemyHpMultiplier) : 1f);

    /// <summary>A spawner about to birth children (<c>behaviour/brood</c>), for the client's glow.</summary>
    public bool Brooding(in EnemyState e)
    {
        if (e.Behaviour == null) return false;
        IReadOnlyList<Enemies.CompiledBehaviour> list = _content.EnemyBehaviours(e.Def);
        for (int i = 0; i < list.Count; i++) if (list[i].Behaviour is Enemies.BroodBehaviour && e.Behaviour[i].Phase == 1) return true;
        return false;
    }

    private sealed partial class WaveSpawner
    {
        /// <summary>The last marker queued belongs to this enemy.</summary>
        public void OwnLast(int enemyId)
        {
            if (_spawnMarkers.Count > 0) _spawnMarkers[^1] = _spawnMarkers[^1] with { Parent = enemyId + 1 };
        }

        public int OwnedBy(int enemyId)
        {
            int n = 0;
            foreach (EnemyState e in w._enemies) if (!e.Dead && e.Parent == enemyId + 1) n++;
            foreach (SpawnMarker m in _spawnMarkers) if (m.Parent == enemyId + 1) n++;
            return n;
        }

        /// <summary>The wave's alive cap is reached (no wave = no cap).</summary>
        public bool AtCap
        {
            get
            {
                if (w._wave?.Def.Spawns is not WaveSpawnsDef s) return false;
                int cap = s.Budget is WaveBudgetDef b ? Math.Min(w._scaling.ByPlayers(b.MaxAlive), w._objAliveCap) : s.MaxAlive;
                return w._enemies.Count + _spawnMarkers.Count >= cap;
            }
        }
    }

    private sealed partial class EnemyRunner
    {
        public void SpawnOwnChild(string enemyId, float x, float y, int markerTicks)
        {
            SpawnChild(enemyId, x, y, Math.Max(1, markerTicks));
            world._spawner.OwnLast(Me.Id);
        }

        public int OwnAlive => world._spawner.OwnedBy(Me.Id);
        public bool AtAliveCap => world._spawner.AtCap;
        public int AliveOf(string enemyId) => world._spawner.AliveOfType(world._content.EnemyIndex(enemyId));
    }
}
