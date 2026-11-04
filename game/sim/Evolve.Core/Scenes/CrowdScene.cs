using System;
using Evolve.Core.Simulation;

namespace Evolve.Core.Scenes;

/// <summary>
/// A stress scene for rendering checks (M0 Issue 10) and later the bench (Issue 13): four players, a crowd of crawlers
/// kept at a target count, and a constant stream of projectiles from all four owners (Thermal and element-less weapons,
/// so element cores, owner trails and burn tints all show). Driven by the Spawns random stream, so it is deterministic.
/// The middle of the arena around the players stays clear.
/// </summary>
public static class CrowdScene
{
    public const int DefaultEnemies = 300;
    public const int DefaultProjectiles = 2000;

    private static readonly string[] Weapons = ["weapon/flare-pistol", "weapon/security-smg", "weapon/flare-pistol", "weapon/security-smg"];

    public static WorldSetup Setup(ulong seed = 7) => new()
    {
        PlayerCount = SimConstants.MaxPlayers,
        PlayerWeapons = Weapons,
        Seed = seed,
    };

    /// <summary>Spawn enemies and projectiles until the world holds the target counts. Call before each step.</summary>
    public static void TopUp(World world, int enemies = DefaultEnemies, int projectiles = DefaultProjectiles)
    {
        ref Pcg32 rng = ref world.Rng.System(RngSystem.Spawns);
        float halfW = world.Setup.ArenaWidth * 0.5f - 1f, halfD = world.Setup.ArenaDepth * 0.5f - 1f;

        for (int n = world.Enemies.Length; n < enemies; n++)
        {
            float x, y;
            do
            {
                x = (rng.NextFloat() * 2f - 1f) * halfW;
                y = (rng.NextFloat() * 2f - 1f) * halfD;
            }
            while (MathF.Abs(x) < 7f && MathF.Abs(y) < 5f);
            world.SpawnEnemy("enemy/crawler", x, y);
        }

        // Spread the stream over ticks: at most 1/15 of the target per tick (life is 40–100 ticks).
        int budget = Math.Max(1, projectiles / 15);
        for (int n = world.Projectiles.Length; n < projectiles && budget > 0; n++, budget--)
        {
            int owner = (int)(rng.NextFloat() * SimConstants.MaxPlayers) % SimConstants.MaxPlayers;
            float x = (rng.NextFloat() * 2f - 1f) * halfW, y = (rng.NextFloat() * 2f - 1f) * halfD;
            float a = rng.NextFloat() * MathF.Tau, speed = 6f + rng.NextFloat() * 10f;
            world.SpawnProjectile(owner, Weapons[owner], x, y, MathF.Cos(a) * speed, MathF.Sin(a) * speed, 40 + (int)(rng.NextFloat() * 60f));
        }
    }
}
