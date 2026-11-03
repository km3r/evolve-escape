using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;

// evolve-runner: headless entry point for agents.
//   evolve-runner validate [--content <dir>]          list every content error and warning (exit 1 on errors)
//   evolve-runner smoke  [--content <dir>]            load content, run the crawler-ring scene, verify its replay
//   evolve-runner replay <file> [--content <dir>]     re-simulate a replay and check every checkpoint hash
// Exit codes: 0 ok, 1 check failed, 2 bad content or arguments, 3 sim crash (bundle written).
// Later M0 issues add: validate, run --seeds N --players 1..4, bench, golden.

try
{
    string command = args.Length > 0 ? args[0] : "help";
    return command switch
    {
        "validate" => Validate(args),
        "smoke" => Smoke(args),
        "replay" => Replay(args),
        _ => Usage(command == "help" ? 0 : 2),
    };
}
catch (SimCrashException crash)
{
    Console.Error.WriteLine($"CRASH at tick {crash.Tick}: {crash.InnerException?.Message}");
    Console.Error.WriteLine($"crash bundle: {crash.BundlePath}");
    return 3;
}

static int Usage(int code)
{
    Console.WriteLine("usage: evolve-runner validate [--content <dir>] | smoke [--content <dir>] | replay <file> [--content <dir>]");
    return code;
}

// Lists every content problem (errors and warnings) in one run. Exit 0 = no errors, 1 = errors, 2 = folder not found.
static int Validate(string[] args)
{
    string? root = ContentRoot(args);
    if (root == null)
    {
        Console.Error.WriteLine("content folder not found (pass --content <dir>)");
        return 2;
    }
    LoadResult result = ContentLoader.Load(root);
    Console.WriteLine($"validating {Path.GetFullPath(root)}");
    Console.WriteLine(result.Report);
    if (result.Ok)
        Console.WriteLine($"OK: {result.Content!.WeaponList.Count} weapons, {result.Content.EnemyList.Count} enemies, fingerprint {result.Content.Fingerprint}");
    return result.Report.HasErrors ? 1 : 0;
}

static int Smoke(string[] args)
{
    Console.WriteLine($"runtime: {RuntimeInformation.FrameworkDescription}");
    if (!TryLoad(args, out ContentSet content, out string contentRoot)) return 2;

    WorldSetup setup = DemoScenes.CrawlerRing();
    var session = new RunSession(content, setup, new RunSessionOptions { CrashDirectory = CrashDir(contentRoot) });
    var commands = new PlayerCommand[SimConstants.MaxPlayers];
    int kills = 0, creditedToP1 = 0;
    for (int t = 0; t < 20 * SimConstants.TickRate; t++)
    {
        SkeletonInput.Fill(session.World.Tick, commands);
        session.Step(commands);
        foreach (SimEvent e in session.World.Events)
            if (e.Type == SimEventType.Kill)
            {
                kills++;
                if (e.Owner == 0) creditedToP1++;
            }
    }

    ReplayVerifyResult verify = ReplayVerifier.Verify(content, session.BuildReplay());
    Console.WriteLine($"content: {content.WeaponList.Count} weapons, {content.EnemyList.Count} enemies (fingerprint {content.Fingerprint})");
    Console.WriteLine($"scene: {setup.Enemies.Length} crawlers; killed {kills} (P1 credited {creditedToP1}); left {session.World.Enemies.Length}");
    Console.WriteLine(verify);

    bool ok = kills == setup.Enemies.Length && creditedToP1 == kills && session.World.Enemies.Length == 0 && verify.Ok;
    Console.WriteLine(ok ? "SMOKE PASS" : "SMOKE FAIL");
    return ok ? 0 : 1;
}

static int Replay(string[] args)
{
    if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal)) return Usage(2);
    if (!TryLoad(args, out ContentSet content, out _)) return 2;
    ReplayVerifyResult result = ReplayVerifier.Verify(content, ReplayFile.Load(args[1]));
    Console.WriteLine(result);
    return result.Ok ? 0 : 1;
}

static bool TryLoad(string[] args, out ContentSet content, out string root)
{
    root = ContentRoot(args) ?? "";
    content = null!;
    if (root == "")
    {
        Console.Error.WriteLine("content folder not found (pass --content <dir>)");
        return false;
    }
    LoadResult result = ContentLoader.Load(root);
    foreach (ValidationIssue w in result.Report.Warnings) Console.WriteLine(w);
    if (!result.Ok)
    {
        Console.Error.WriteLine(result.Report);
        return false;
    }
    content = result.Content!;
    return true;
}

static string? ContentRoot(string[] args)
{
    int i = Array.IndexOf(args, "--content");
    if (i >= 0 && i + 1 < args.Length) return args[i + 1];

    // Next to the executable (shipped tools), else search upward from the working directory for game/content.
    string beside = Path.Combine(AppContext.BaseDirectory, "content");
    if (File.Exists(Path.Combine(beside, "manifest.json"))) return beside;
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir != null)
    {
        foreach (string candidate in new[] { Path.Combine(dir.FullName, "game", "content"), Path.Combine(dir.FullName, "content") })
            if (File.Exists(Path.Combine(candidate, "manifest.json"))) return candidate;
        dir = dir.Parent;
    }
    return null;
}

static string CrashDir(string contentRoot) =>
    Path.Combine(Path.GetDirectoryName(Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar)) ?? ".", "build", "crashes");
