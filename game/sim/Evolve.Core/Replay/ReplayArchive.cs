using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evolve.Core.Profile;
using Evolve.Core.Simulation;

namespace Evolve.Core.Replay;

/// <summary>
/// A small JSON note written next to each kept replay (N1 Issue 2): who played what, how it ended and how far it got,
/// plus the full <see cref="RunResult"/> (per-wave builds) for runs. Playtest calibration reads these, not a
/// re-simulation, so later sim changes don't spoil old playtest data. Local only; nothing is sent anywhere.
/// </summary>
public sealed record ReplaySummary
{
    public const int CurrentFormat = 1;

    public int Format { get; init; } = CurrentFormat;
    /// <summary>When the replay was saved (UTC, ISO 8601).</summary>
    public required string SavedUtc { get; init; }
    /// <summary>The replay's file name, in the same folder.</summary>
    public required string Replay { get; init; }
    public required string ContentFingerprint { get; init; }
    public int SimVersion { get; init; } = SimConstants.SimVersion;
    /// <summary>The build that played it; null in summaries from 0.1.1 and older (show it with <see cref="BuildLabel.Of"/>).</summary>
    public string? Build { get; init; }
    public required ulong Seed { get; init; }
    public required int PlayerCount { get; init; }
    /// <summary>Each joined player's character ID (null: none), by slot.</summary>
    public required string?[] Characters { get; init; }
    /// <summary>The difficulty ID (null: the default).</summary>
    public string? Difficulty { get; init; }
    /// <summary>The run ID, or null for a single-wave scene.</summary>
    public string? Run { get; init; }
    /// <summary>The playtest scenario ID, or null for a normal run.</summary>
    public string? Scenario { get; init; }
    /// <summary><c>cleared</c>, <c>survived</c>, <c>lost</c>, <c>abandoned</c>, <c>running</c> (the game closed mid-run) or <c>scene</c> (no run).</summary>
    public required string Result { get; init; }
    /// <summary>The fight reached (1-based, every slot of the run counts), or 0 for a scene.</summary>
    public required int WaveReached { get; init; }
    /// <summary>Fights in the run, or 0 for a scene.</summary>
    public required int WaveCount { get; init; }
    /// <summary>The wave ID reached (the scene's wave for a single-wave scene).</summary>
    public string? Wave { get; init; }
    /// <summary>Recorded ticks (pauses excluded).</summary>
    public required int Ticks { get; init; }
    /// <summary>A debug console line ran: not a clean run.</summary>
    public bool Debug { get; init; }
    public string? Note { get; init; }
    /// <summary>The profile's run result (per-wave builds), for runs; null for scenes.</summary>
    public RunResult? RunResult { get; init; }

    /// <summary>The summary of a session as it stands now.</summary>
    public static ReplaySummary From(RunSession session, string replayFile, DateTime utc, string? scenario = null, bool abandoned = false, string? note = null)
    {
        World w = session.World;
        RunView? run = w.Run;
        RunResult? result = run != null ? session.BuildRunResult() with { Scenario = scenario != null, Abandoned = abandoned } : null;
        string outcome = run == null ? "scene"
            : abandoned && w.RunOutcome == RunOutcome.Running ? "abandoned"
            : w.RunOutcome.ToString().ToLowerInvariant();
        return new ReplaySummary
        {
            SavedUtc = utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            Replay = replayFile,
            ContentFingerprint = session.BuildReplay().ContentFingerprint,
            Build = session.Build,
            Seed = w.Setup.Seed,
            PlayerCount = w.Setup.PlayerCount,
            Characters = result?.Characters ?? (w.Setup.PlayerCharacters.Length > 0 ? w.Setup.PlayerCharacters : new string?[w.Setup.PlayerCount]),
            Difficulty = result?.Difficulty ?? w.Setup.Difficulty,
            Run = run?.Id,
            Scenario = scenario,
            Result = outcome,
            WaveReached = run is RunView r ? Math.Min(r.WaveIndex + 1, r.WaveCount) : 0,
            WaveCount = run?.WaveCount ?? 0,
            Wave = run is RunView rv ? w.WaveIdAt(Math.Min(rv.WaveIndex, rv.WaveCount - 1)) : w.Setup.Wave,
            Ticks = w.Tick,
            Debug = session.Tainted,
            Note = note,
            RunResult = result,
        };
    }
}

/// <summary>
/// The kept-replays folder (N1 Issue 2): one <c>&lt;stem&gt;.replay.json</c> and one <c>&lt;stem&gt;.summary.json</c> per
/// play session, never overwritten by a later session, plus <c>last.replay.json</c> (a copy of the newest, for old
/// tooling). Saving the same session again (its run ended, then the game closed) rewrites that session's own pair.
/// The oldest pairs beyond the keep cap are deleted (cap 0 = keep all).
/// </summary>
public static class ReplayArchive
{
    public const string ReplaySuffix = ".replay.json", SummarySuffix = ".summary.json", LastFile = "last.replay.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // 0.1.1+57 stays readable (not \u002B); these files never go in a web page
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>A session's file stem: local date and time to the second (sorts by time), e.g. <c>2026-11-24_153012</c>.</summary>
    public static string Stamp(DateTime local) => local.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);

    /// <summary>A stem not yet used in <paramref name="dir"/>: <paramref name="stamp"/>, else <c>stamp-2</c>, <c>stamp-3</c> …</summary>
    public static string FreeStem(string dir, string stamp)
    {
        string stem = stamp;
        for (int i = 2; File.Exists(Path.Combine(dir, stem + ReplaySuffix)) || File.Exists(Path.Combine(dir, stem + SummarySuffix)); i++)
            stem = $"{stamp}-{i}";
        return stem;
    }

    /// <summary>Writes the session's replay and summary under <paramref name="stem"/>, copies the replay to <see cref="LastFile"/>, then prunes.</summary>
    public static string Save(string dir, string stem, RunSession session, DateTime utc, int keep, string? scenario = null, bool abandoned = false, string? note = null)
    {
        Directory.CreateDirectory(dir);
        string replayPath = Path.Combine(dir, stem + ReplaySuffix);
        ReplayFile.Save(replayPath, session.BuildReplay(note));
        ReplaySummary summary = ReplaySummary.From(session, stem + ReplaySuffix, utc, scenario, abandoned, note);
        File.WriteAllText(Path.Combine(dir, stem + SummarySuffix), JsonSerializer.Serialize(summary, Json));
        // The copy is a convenience: another running game may hold it, and that must not cost this session its own files.
        try { File.Copy(replayPath, Path.Combine(dir, LastFile), overwrite: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Prune(dir, keep);
        return replayPath;
    }

    /// <summary>The kept stems, oldest first.</summary>
    public static IReadOnlyList<string> Stems(string dir) =>
        !Directory.Exists(dir) ? [] :
        [.. Directory.EnumerateFiles(dir, "*" + ReplaySuffix)
            .Select(f => Path.GetFileName(f))
            .Where(f => f != LastFile)
            .Select(f => f[..^ReplaySuffix.Length])
            .OrderBy(s => s, StringComparer.Ordinal)];

    /// <summary>Deletes the oldest replay + summary pairs until at most <paramref name="keep"/> remain (0 or less: keep all). Returns how many went.</summary>
    public static int Prune(string dir, int keep)
    {
        if (keep <= 0) return 0;
        IReadOnlyList<string> stems = Stems(dir);
        int drop = Math.Max(0, stems.Count - keep);
        for (int i = 0; i < drop; i++)
        {
            File.Delete(Path.Combine(dir, stems[i] + ReplaySuffix));
            File.Delete(Path.Combine(dir, stems[i] + SummarySuffix));
        }
        return drop;
    }

    public static ReplaySummary LoadSummary(string path) =>
        JsonSerializer.Deserialize<ReplaySummary>(File.ReadAllText(path), Json) ?? throw new InvalidDataException($"summary '{path}' is empty");
}
