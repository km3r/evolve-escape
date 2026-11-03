using System;
using System.Collections.Generic;

namespace Evolve.Sim
{
    /// <summary>
    /// Shared scenario definitions, so the benchmark, the tests, and both engine clients
    /// run exactly the same setups.
    /// </summary>
    public static class Scenarios
    {
        /// <summary>The spike arena: four pillars and two side walls. Players start in the open center.</summary>
        public static List<RectObstacle> SpikeArenaObstacles()
        {
            return new List<RectObstacle>
            {
                new RectObstacle(-15.5f, 6.5f, -12.5f, 9.5f),
                new RectObstacle(12.5f, 6.5f, 15.5f, 9.5f),
                new RectObstacle(-15.5f, -9.5f, -12.5f, -6.5f),
                new RectObstacle(12.5f, -9.5f, 15.5f, -6.5f),
                new RectObstacle(-24f, -0.5f, -18f, 0.5f),
                new RectObstacle(18f, -0.5f, 24f, 0.5f),
            };
        }

        /// <summary>Fixed enemy and projectile counts, invulnerable players. Used for the performance bars.</summary>
        public static SimConfig Stress(int enemies, int projectiles, ulong seed = 12345)
        {
            var c = new SimConfig
            {
                Seed = seed,
                Mode = SpawnMode.Stress,
                StressEnemyTarget = enemies,
                StressProjectileTarget = projectiles,
                PlayersInvulnerable = true,
                MaxEnemies = Math.Max(2000, enemies),
                MaxProjectiles = Math.Max(8000, projectiles + 1000),
            };
            c.Obstacles.AddRange(SpikeArenaObstacles());
            return c;
        }

        /// <summary>Timed waves with ramping spawns. Closer to real play; used for determinism checks.</summary>
        public static SimConfig Wave(ulong seed = 12345)
        {
            var c = new SimConfig
            {
                Seed = seed,
                Mode = SpawnMode.Wave,
                WaveDurationTicks = 60 * 30,
                WaveBaseSpawnPerSecond = 8f,
            };
            c.Obstacles.AddRange(SpikeArenaObstacles());
            return c;
        }
    }
}
