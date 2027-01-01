using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Simulation;

namespace Evolve.Core.Replay;

public sealed record RunSessionOptions
{
    /// <summary>Ticks between checkpoint hashes.</summary>
    public int CheckpointInterval { get; init; } = SimConstants.TickRate;

    /// <summary>Where crash bundles go. Null = no bundle (the exception still surfaces).</summary>
    public string? CrashDirectory { get; init; }

    /// <summary>The build that runs the session, stored in its replay, run result and crash bundle (never in the world or its hash). Null = unknown.</summary>
    public string? Build { get; init; }

    /// <summary>The content patches the session's content was loaded with (playtest tuning), stored in its replay.</summary>
    public System.Collections.Generic.IReadOnlyList<ContentPatch> Tuning { get; init; } = [];

    /// <summary>Debug/test hook, called with the tick number before each step (e.g. to inject a fault).</summary>
    public Action<int>? BeforeStep { get; init; }
}

/// <summary>Thrown when a step fails; <see cref="BundlePath"/> holds the log, seed and replay (PRD story 58).</summary>
public sealed class SimCrashException(string? bundlePath, int tick, Exception inner)
    : Exception($"simulation crashed at tick {tick}" + (bundlePath != null ? $"; crash bundle: {bundlePath}" : ""), inner)
{
    public string? BundlePath { get; } = bundlePath;
    public int Tick { get; } = tick;
}

/// <summary>
/// A world plus its replay recorder: the one way clients, bots and the runner drive the sim.
/// Every step is recorded; checkpoints are hashed; a crash writes a bundle that reproduces it.
/// </summary>
public sealed class RunSession
{
    private readonly ContentSet _content;
    private readonly RunSessionOptions _options;
    private readonly ReplayRecorder _recorder = new();

    public RunSession(ContentSet content, WorldSetup setup, RunSessionOptions? options = null)
    {
        _content = content;
        _options = options ?? new RunSessionOptions();
        World = new World(content, setup);
    }

    public World World { get; }

    /// <summary>The build that runs this session (<see cref="RunSessionOptions.Build"/>).</summary>
    public string? Build => _options.Build;

    public void Step(ReadOnlySpan<PlayerCommand> commands)
    {
        int tick = World.Tick;
        _recorder.RecordCommands(tick, commands);
        try
        {
            _options.BeforeStep?.Invoke(tick);
            World.Step(commands);
        }
        catch (Exception ex)
        {
            string? bundle = _options.CrashDirectory != null ? CrashBundle.Write(_options.CrashDirectory, ex, BuildReplay("crash"), tick) : null;
            throw new SimCrashException(bundle, tick, ex);
        }

        if (World.Tick % _options.CheckpointInterval == 0) _recorder.RecordCheckpoint(World.Tick, World.ComputeHash());
    }

    /// <summary>
    /// Run a debug console line now, between ticks. Successful lines are recorded, so replays and crash bundles
    /// reproduce them; failed lines change nothing and aren't recorded.
    /// </summary>
    public DebugResult Console(string line)
    {
        DebugResult result = DebugConsole.Execute(World, line);
        if (result.Ok)
        {
            _recorder.RecordConsole(World.Tick, line.Trim());
            Tainted = true;
        }
        return result;
    }

    /// <summary>A debug console line ran in this session (god, give, set …): the run doesn't count for the profile.</summary>
    public bool Tainted { get; private set; }

    /// <summary>A debug line outside the sim ran (a profile command such as <c>unlock</c>): the run doesn't count either.</summary>
    public void MarkTainted() => Tainted = true;

    /// <summary>The run's result for the profile, with the session's debug flag (M4 Issue 3) and build.</summary>
    public Profile.RunResult BuildRunResult() => World.BuildRunResult() with { Tainted = Tainted, Build = Build };

    /// <summary>
    /// Run a break action now, between ticks (M2 Issue 2). Successful actions are recorded; rejected ones change
    /// nothing and aren't recorded.
    /// </summary>
    public Runs.ActionResult Act(in Runs.BreakCommand command)
    {
        Runs.ActionResult result = World.Act(command);
        if (result.Ok) _recorder.RecordAction(World.Tick, command);
        return result;
    }

    public ReplayData BuildReplay(string? note = null) => _recorder.Build(_content.Fingerprint, World.Setup, World.Tick, note) with { Build = Build, Tuning = [.. _options.Tuning] };
}

/// <summary>Writes <c>crash.log</c> + <c>replay.json</c> into a new folder.</summary>
public static class CrashBundle
{
    public static string Write(string directory, Exception ex, ReplayData replay, int tick)
    {
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        // The seed keeps parallel runner jobs (N1 Issue 14) that crash in the same second at the same tick apart.
        string dir = Path.Combine(directory, $"crash-{stamp}-seed{replay.Setup.Seed}-tick{tick}");
        Directory.CreateDirectory(dir);
        ReplayFile.Save(Path.Combine(dir, "replay.json"), replay);
        File.WriteAllText(Path.Combine(dir, "crash.log"),
            $"crash at tick {tick}\n" +
            $"build: {BuildLabel.Of(replay.Build)}\n" +
            $"seed: {replay.Setup.Seed}\n" +
            $"content fingerprint: {replay.ContentFingerprint}\n" +
            $"runtime: {RuntimeInformation.FrameworkDescription} on {RuntimeInformation.OSDescription}\n" +
            $"utc: {DateTime.UtcNow:O}\n\n" +
            ex);
        return dir;
    }
}
