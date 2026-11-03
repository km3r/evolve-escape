using System;
using System.Collections.Generic;

namespace Evolve.Sim
{
    /// <summary>Axis-aligned blocked rectangle in world units. The arena is centered on (0, 0).</summary>
    public struct RectObstacle
    {
        public float MinX, MinY, MaxX, MaxY;

        public RectObstacle(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX; MinY = minY; MaxX = maxX; MaxY = maxY;
        }
    }

    public enum SpawnMode
    {
        /// <summary>Holds a fixed enemy and projectile count. For performance tests.</summary>
        Stress,
        /// <summary>Timed waves with a spawn rate that ramps up. Closer to the real game.</summary>
        Wave,
    }

    /// <summary>
    /// Every tunable number for one world. Spike values only; real values will come from data files (ADR-0003).
    /// Units: distances in world units (1 unit ≈ one enemy width), time in ticks at <see cref="TickRate"/>.
    /// </summary>
    public sealed class SimConfig
    {
        public int TickRate = 60;
        public ulong Seed = 12345;
        public int PlayerCount = 4;

        // Arena
        public float ArenaWidth = 64f;
        public float ArenaHeight = 40f;
        public float CellSize = 1f;
        public List<RectObstacle> Obstacles = new List<RectObstacle>();

        // Players
        public float PlayerSpeed = 6f;
        public float PlayerRadius = 0.5f;
        public float PlayerMaxHp = 100f;
        public int PlayerHurtCooldownTicks = 30;
        public bool PlayersInvulnerable = false;
        public float AimDeadzone = 0.3f;

        // Weapons: one auto + one aimed per player in the spike
        public float AutoIntervalTicks = 12f;
        public float AutoDamage = 5f;
        public float AutoRange = 12f;
        public float AimedIntervalTicks = 8f;
        public float AimedDamage = 8f;
        /// <summary>Fire-rate multiplier for aimed weapons while the right stick is idle (Q-005: −40% rate).</summary>
        public float AimedFallbackRateMultiplier = 0.6f;
        public float ProjectileSpeed = 20f;
        public int ProjectileLifeTicks = 72;
        public float ProjectileRadius = 0.15f;
        public int MaxProjectiles = 8000;

        // Enemies
        public int MaxEnemies = 2000;
        public float EnemySpeed = 3f;
        public float EnemyRadius = 0.4f;
        public float EnemyMaxHp = 10f;
        public float EnemyContactDamage = 10f;
        public int FlowFieldRebuildTicks = 10;

        // Spawning
        public SpawnMode Mode = SpawnMode.Wave;
        public int StressEnemyTarget = 300;
        /// <summary>Stress only: keep this many projectiles alive by emitting extra shots from players.</summary>
        public int StressProjectileTarget = 2000;
        public int StressMaxSpawnPerTick = 200;
        public int WaveDurationTicks = 60 * 45;
        public float WaveBaseSpawnPerSecond = 4f;

        /// <summary>Throws if the config breaks an assumption the sim relies on.</summary>
        public void Validate()
        {
            if (TickRate <= 0) throw new ArgumentException("TickRate must be positive");
            if (PlayerCount < 1 || PlayerCount > World.MaxPlayers) throw new ArgumentException("PlayerCount must be 1..4");
            if (CellSize <= 0f) throw new ArgumentException("CellSize must be positive");

            // Neighbor queries only look at the 3x3 cells around an entity, so no interaction may reach further than one cell.
            float maxReach = Math.Max(EnemyRadius * 2f, Math.Max(PlayerRadius + EnemyRadius, ProjectileRadius + EnemyRadius));
            if (maxReach > CellSize) throw new ArgumentException("CellSize must be at least the largest interaction distance (" + maxReach + ")");

            // Projectiles must not skip over an enemy in one tick.
            if (ProjectileSpeed / TickRate > (ProjectileRadius + EnemyRadius) * 2f)
                throw new ArgumentException("ProjectileSpeed too high for the tick rate: projectiles could tunnel through enemies");

            if (AimedFallbackRateMultiplier <= 0f) throw new ArgumentException("AimedFallbackRateMultiplier must be positive");
        }
    }
}
