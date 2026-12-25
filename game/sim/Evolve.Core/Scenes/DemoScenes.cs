using System;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Scenes;

/// <summary>
/// Fixed M0 test scenes shared by the runner, the client and tests, so they all run the same thing.
/// Replaced by real waves (Encounters, M1–M3).
/// </summary>
public static class DemoScenes
{
    /// <summary>One player with the default weapon, surrounded by a ring of the demo enemy (<c>presentation/defaults.json</c>).</summary>
    public static WorldSetup CrawlerRing(ContentSet content, int count = 12, float radius = 6f, ulong seed = 1) => new()
    {
        PlayerCount = 1,
        PlayerWeapons = [content.Defaults.Weapon],
        Enemies = Ring(content.Defaults.DemoEnemy, count, radius),
        Seed = seed,
    };

    public static EnemySpawn[] Ring(string enemy, int count, float radius)
    {
        var spawns = new EnemySpawn[count];
        for (int i = 0; i < count; i++)
        {
            // Precomputed with doubles once at setup; identical on every runtime for the same inputs.
            double a = 2.0 * Math.PI * i / count;
            spawns[i] = new EnemySpawn(enemy, (float)(SimMath.Cos(a) * radius), (float)(SimMath.Sin(a) * radius));
        }
        return spawns;
    }
}
