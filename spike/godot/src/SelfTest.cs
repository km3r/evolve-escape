using System;
using Evolve.Sim;
using Evolve.Sim.Testing;
using Godot;

namespace EvolveGodot;

/// <summary>
/// Engine-level checks that run headless (spike tests T2 + T4):
///  1. The sim core reproduces the golden hashes inside Godot's runtime.
///  2. The renderer can be built and fed frames without errors (in headless mode Godot uses a dummy renderer).
/// Returns a process exit code: 0 = all passed.
/// </summary>
public static class SelfTest
{
    // From spike/results/sim.md (Evolve.Sim.Bench on .NET 8 and .NET 10).
    private const ulong GoldenWave = 0xAB7D8DECC379FE71UL;
    private const ulong GoldenStress = 0xCA76981C96979F0EUL;

    public static int Run(Node3D host)
    {
        int failures = 0;
        GD.Print("SELFTEST runtime: ", System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);

        failures += Check("determinism: Wave(12345), 3600 ticks", RunHash(Scenarios.Wave(12345), 3600), GoldenWave);
        failures += Check("determinism: Stress(300, 2000, 12345), 3600 ticks", RunHash(Scenarios.Stress(300, 2000, 12345), 3600), GoldenStress);

        try
        {
            var world = new World(Scenarios.Stress(300, 2000));
            var bots = new BotInputs(1);
            var view = new WorldView(host, world, shadows: true);
            for (int t = 0; t < 120; t++)
            {
                world.Step(bots.Next(world));
                view.Render(world, 0.5f);
            }
            bool ok = view.VisibleEnemies == world.EnemyCount && world.EnemyCount > 0;
            GD.Print($"{(ok ? "PASS" : "FAIL")}  renderer smoke test: {view.VisibleEnemies} enemy instances for {world.EnemyCount} enemies");
            if (!ok) failures++;
        }
        catch (Exception e)
        {
            GD.PrintErr("FAIL  renderer smoke test threw: ", e);
            failures++;
        }

        GD.Print(failures == 0 ? "SELFTEST PASS" : $"SELFTEST FAIL ({failures} failed)");
        return failures == 0 ? 0 : 1;
    }

    private static int Check(string name, ulong actual, ulong expected)
    {
        bool ok = actual == expected;
        GD.Print($"{(ok ? "PASS" : "FAIL")}  {name}: {actual:X16} (expected {expected:X16})");
        return ok ? 0 : 1;
    }

    private static ulong RunHash(SimConfig config, int ticks)
    {
        var world = new World(config);
        var bots = new BotInputs(1);
        for (int t = 0; t < ticks; t++) world.Step(bots.Next(world));
        return world.ComputeHash();
    }
}
