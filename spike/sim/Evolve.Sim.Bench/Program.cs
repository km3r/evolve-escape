using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Evolve.Sim;
using Evolve.Sim.Testing;

// Headless sim-core benchmark (spike plan P1, P4, T4).
//
//   dotnet run -c Release -f net8.0 -- suite          all stress levels + determinism (default)
//   dotnet run -c Release -f net8.0 -- stress 300 2000 [ticks]
//   dotnet run -c Release -f net8.0 -- determinism
//
// Output is Markdown, ready to paste into spike/results/.

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string mode = args.Length > 0 ? args[0] : "suite";

Console.WriteLine($"Runtime: {RuntimeInformation.FrameworkDescription} | OS: {RuntimeInformation.OSDescription} | CPU cores: {Environment.ProcessorCount}");
Console.WriteLine($"Build: {(IsOptimized() ? "Release" : "DEBUG (numbers not valid)")} | Tiered PGO: {Environment.GetEnvironmentVariable("DOTNET_TieredPGO") ?? "default"}");
Console.WriteLine();

switch (mode)
{
    case "stress":
        int enemies = args.Length > 1 ? int.Parse(args[1]) : 300;
        int projectiles = args.Length > 2 ? int.Parse(args[2]) : 2000;
        int ticks = args.Length > 3 ? int.Parse(args[3]) : 3600;
        PrintHeader();
        PrintRow(RunStress(enemies, projectiles, ticks));
        break;
    case "determinism":
        Determinism();
        break;
    default:
        Suite();
        break;
}

static void Suite()
{
    Console.WriteLine("## Stress levels (60 s = 3,600 ticks measured after 300 warm-up ticks, 4 bot players)");
    Console.WriteLine();
    PrintHeader();
    var results = new List<StressResult>();
    foreach (var (e, p) in new[] { (300, 2000), (600, 2000), (1000, 2000), (1000, 4000), (2000, 4000) })
    {
        var r = RunStress(e, p, 3600);
        results.Add(r);
        PrintRow(r);
    }
    Console.WriteLine();

    Console.WriteLine("## Worst case: players stand still, so enemies pile up around them (densest separation work)");
    Console.WriteLine();
    PrintHeader();
    foreach (var (e, p) in new[] { (300, 2000), (1000, 4000), (2000, 4000) }) PrintRow(RunStress(e, p, 3600, stationary: true));
    Console.WriteLine();

    Console.WriteLine("## Time per phase (ms per tick, average)");
    Console.WriteLine();
    Console.WriteLine("| Target | " + string.Join(" | ", Enum.GetNames<SimPhase>().Where(n => n != "Count")) + " |");
    Console.WriteLine("|---|" + string.Concat(Enumerable.Repeat("---|", (int)SimPhase.Count)));
    foreach (var r in results)
    {
        Console.Write($"| {r.EnemyTarget}e / {r.ProjectileTarget}p |");
        for (int i = 0; i < (int)SimPhase.Count; i++) Console.Write($" {r.PhaseMs[i]:0.000} |");
        Console.WriteLine();
    }
    Console.WriteLine();

    var bar = results[0];
    bool p1 = bar.AvgMs <= 2.0 && bar.P99Ms <= 3.0;
    Console.WriteLine($"**P1 (300 enemies, 2,000 projectiles: avg ≤ 2 ms, p99 ≤ 3 ms): {(p1 ? "PASS" : "FAIL")}** (avg {bar.AvgMs:0.000} ms, p99 {bar.P99Ms:0.000} ms)");
    var ceiling = results.LastOrDefault(r => r.AvgMs <= 2.0 && r.P99Ms <= 3.0);
    Console.WriteLine($"**P4 headroom: highest level inside the P1 budget: {(ceiling == null ? "none" : $"{ceiling.EnemyTarget} enemies / {ceiling.ProjectileTarget} projectiles")}**");
    Console.WriteLine();

    Determinism();
}

static StressResult RunStress(int enemyTarget, int projectileTarget, int ticks, bool stationary = false)
{
    const int warmup = 300;
    var world = new World(Scenarios.Stress(enemyTarget, projectileTarget));
    var bots = new BotInputs(1, stationary);
    for (int t = 0; t < warmup; t++) world.Step(bots.Next(world));

    var samples = new double[ticks];
    long enemySum = 0, projSum = 0, eventSum = 0;
    double toMs = 1000.0 / Stopwatch.Frequency;
    world.Profile.Reset();
    world.Profile.Enabled = true;

    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    int gen0Before = GC.CollectionCount(0);
    long allocBefore = GC.GetAllocatedBytesForCurrentThread();

    for (int t = 0; t < ticks; t++)
    {
        var inputs = bots.Next(world);
        long start = Stopwatch.GetTimestamp();
        world.Step(inputs);
        samples[t] = (Stopwatch.GetTimestamp() - start) * toMs;
        enemySum += world.EnemyCount;
        projSum += world.ProjectileCount;
        eventSum += world.Events.Count;
    }

    long allocated = GC.GetAllocatedBytesForCurrentThread() - allocBefore;
    int gcs = GC.CollectionCount(0) - gen0Before;
    Array.Sort(samples);

    var phase = new double[(int)SimPhase.Count];
    for (int i = 0; i < phase.Length; i++) phase[i] = world.Profile.AverageMs((SimPhase)i);

    return new StressResult(
        enemyTarget, projectileTarget,
        enemySum / (double)ticks, projSum / (double)ticks, eventSum / (double)ticks,
        samples.Average(), Percentile(samples, 0.50), Percentile(samples, 0.99), samples[^1],
        allocated / (double)ticks, gcs, phase);
}

static void Determinism()
{
    Console.WriteLine("## Determinism (T4)");
    Console.WriteLine();
    Console.WriteLine("| Scenario | Ticks | Run A hash | Run B hash | Match |");
    Console.WriteLine("|---|---|---|---|---|");
    foreach (var (name, make, ticks) in new (string, Func<SimConfig>, int)[]
             {
                 ("Wave, seed 12345", () => Scenarios.Wave(12345), 3600),
                 ("Stress 300/2000, seed 12345", () => Scenarios.Stress(300, 2000, 12345), 3600),
             })
    {
        ulong a = RunHash(make(), ticks), b = RunHash(make(), ticks);
        Console.WriteLine($"| {name} | {ticks} | `{a:X16}` | `{b:X16}` | {(a == b ? "yes" : "**NO**")} |");
    }
    Console.WriteLine();
    Console.WriteLine("Engines must reproduce these hashes with the same scenario, seed and bot seed (1) to pass the cross-engine check.");
}

static ulong RunHash(SimConfig config, int ticks)
{
    var world = new World(config);
    var bots = new BotInputs(1);
    for (int t = 0; t < ticks; t++) world.Step(bots.Next(world));
    return world.ComputeHash();
}

static double Percentile(double[] sorted, double p)
{
    int i = (int)Math.Ceiling(p * sorted.Length) - 1;
    return sorted[Math.Clamp(i, 0, sorted.Length - 1)];
}

static void PrintHeader()
{
    Console.WriteLine("| Target enemies / projectiles | Avg alive (e / p) | Events/tick | Avg ms | p50 ms | p99 ms | Max ms | Alloc B/tick | Gen0 GCs |");
    Console.WriteLine("|---|---|---|---|---|---|---|---|---|");
}

static void PrintRow(StressResult r)
{
    Console.WriteLine($"| {r.EnemyTarget} / {r.ProjectileTarget} | {r.AvgEnemies:0} / {r.AvgProjectiles:0} | {r.AvgEvents:0} | {r.AvgMs:0.000} | {r.P50Ms:0.000} | {r.P99Ms:0.000} | {r.MaxMs:0.000} | {r.AllocPerTick:0} | {r.Gen0Gcs} |");
}

static bool IsOptimized()
{
    var attr = typeof(World).Assembly.GetCustomAttributes(typeof(DebuggableAttribute), false).OfType<DebuggableAttribute>().FirstOrDefault();
    return attr == null || !attr.IsJITOptimizerDisabled;
}

record StressResult(
    int EnemyTarget, int ProjectileTarget,
    double AvgEnemies, double AvgProjectiles, double AvgEvents,
    double AvgMs, double P50Ms, double P99Ms, double MaxMs,
    double AllocPerTick, int Gen0Gcs, double[] PhaseMs);
