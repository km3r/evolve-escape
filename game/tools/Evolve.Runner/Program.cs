using System;
using System.Runtime.InteropServices;
using Evolve.Core.Simulation;

// evolve-runner: headless entry point for agents and CI-style checks.
//   evolve-runner smoke     run the walking-skeleton world for 10 s and print the result (exit 0 = ok)
// Later M0 issues add: validate, run --seeds N --players 1..4, bench, golden.

string command = args.Length > 0 ? args[0] : "help";

switch (command)
{
    case "smoke":
        return Smoke();
    default:
        Console.WriteLine("usage: evolve-runner smoke");
        return command == "help" ? 0 : 2;
}

static int Smoke()
{
    Console.WriteLine($"runtime: {RuntimeInformation.FrameworkDescription}");
    var world = new World(playerCount: 4);
    var commands = new PlayerCommand[SimConstants.MaxPlayers];
    for (int t = 0; t < 10 * SimConstants.TickRate; t++)
    {
        SkeletonInput.Fill(world.Tick, commands);
        world.Step(commands);
    }
    var (x, y) = world.Position(0);
    Console.WriteLine($"ticks: {world.Tick}  P1: ({x:0.00}, {y:0.00})  hash: {world.ComputeHash():X16}");
    // Skeleton input: 2 s right, 2 s left at 6 units/s, so after 10 s P1 is back at +12.
    bool ok = world.Tick == 600 && MathF.Abs(x - 12f) < 0.01f && MathF.Abs(y) < 0.01f;
    Console.WriteLine(ok ? "SMOKE PASS" : "SMOKE FAIL");
    return ok ? 0 : 1;
}
