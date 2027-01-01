using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Evolve.Core.Simulation;

namespace Evolve.Core.Replay;

/// <summary>
/// A replay: the content fingerprint, the world setup (with seed), every command change, and periodic state hashes.
/// Playing the commands back on the same content must reproduce every checkpoint hash (PRD story 55).
/// </summary>
public sealed record ReplayData
{
    public const int CurrentFormat = 1;

    public int Format { get; init; } = CurrentFormat;
    public required string ContentFingerprint { get; init; }
    /// <summary><see cref="SimConstants.SimVersion"/> at recording; 0 in replays made before it existed.</summary>
    public int SimVersion { get; init; }
    /// <summary>The build that recorded it; null in replays from 0.1.1 and older (show it with <see cref="BuildLabel.Of"/>).</summary>
    public string? Build { get; init; }
    public required WorldSetup Setup { get; init; }
    /// <summary>Number of completed ticks.</summary>
    public required int EndTick { get; init; }
    /// <summary>Only changes are stored: a slot's command applies until its next change.</summary>
    public required List<CommandChange> Commands { get; init; }
    public required List<Checkpoint> Checkpoints { get; init; }
    /// <summary>Debug console lines, each run before the step of its tick (M0 Issue 12).</summary>
    public List<ConsoleCommand> Console { get; init; } = [];
    /// <summary>Break actions (M2 Issue 2), each run before the step of its tick; <c>order</c> interleaves them with console lines.</summary>
    public List<ActionRecord> Actions { get; init; } = [];
    public string? Note { get; init; }
    /// <summary>Start-of-run content patches (playtest tuning): load the content with these to play it back. Empty = untuned.</summary>
    public List<Content.ContentPatch> Tuning { get; init; } = [];
}

/// <summary>From <see cref="Tick"/> on, slot <see cref="Slot"/> sends this command.</summary>
public sealed record CommandChange(int Tick, int Slot, float MoveX, float MoveY, float AimX, float AimY, uint Buttons)
{
    public PlayerCommand ToCommand() => new(MoveX, MoveY, AimX, AimY, Buttons);
}

/// <summary>A debug console line that ran before tick <see cref="Tick"/> was stepped. <see cref="Order"/>: its place among the tick's lines and actions.</summary>
public sealed record ConsoleCommand(int Tick, string Line, int Order = 0);

/// <summary>A break action that succeeded before tick <see cref="Tick"/> was stepped.</summary>
public sealed record ActionRecord(int Tick, int Slot, string Action, string? Target, int Index, int Order)
{
    public Runs.BreakCommand ToCommand() => new(Slot, Action, Target, Index);
}

/// <summary>State hash after <see cref="Tick"/> completed ticks.</summary>
public sealed record Checkpoint(int Tick, string Hash);

public static class ReplayFile
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // 0.1.1+57 stays readable (not \u002B); these files never go in a web page
    };

    public static void Save(string path, ReplayData replay)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir != null) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(replay, Json));
    }

    public static ReplayData Load(string path) =>
        JsonSerializer.Deserialize<ReplayData>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException($"replay file '{path}' is empty");
}
