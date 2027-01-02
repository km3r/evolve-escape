using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evolve.Core.Content;

namespace Evolve.Core.Telemetry;

/// <summary>
/// One line of a playtest session's <c>log.jsonl</c> (docs/tech/playtest-tools.md). Kinds: <c>note</c> (a feedback card),
/// <c>mark</c> (a quick marker), <c>pulse</c> (the after-wave survey), <c>answer</c> (a scenario question), <c>rate</c> (feel ratings of pieces), <c>run-start</c>,
/// <c>run-end</c>, <c>console</c>, <c>tune</c>, <c>pause</c>, <c>perf</c>, <c>session</c>. Every line says where in the run it
/// happened, so a note is never just "it felt bad somewhere".
/// </summary>
public sealed record PlaytestEntry
{
    public required string Kind { get; init; }
    public DateTime Utc { get; init; } = DateTime.UtcNow;
    /// <summary>Seconds since the session started (wall clock).</summary>
    public double At { get; init; }
    /// <summary>1-based run number in the session (0 = outside a run: menu, select).</summary>
    public int Run { get; init; }
    public int Tick { get; init; } = -1;
    /// <summary>0-based wave index in the run (−1 = none).</summary>
    public int Wave { get; init; } = -1;
    public string? WaveId { get; init; }
    /// <summary>"wave" · "break" · "results" · "menu" · "select".</summary>
    public string? Phase { get; init; }
    public float WaveSeconds { get; init; }
    /// <summary>The player it's from (0-based; −1 = the team or nobody in particular).</summary>
    public int Slot { get; init; } = -1;
    public string[]? Tags { get; init; }
    /// <summary>−2 (bad) … +2 (good); null = not rated.</summary>
    public int? Rating { get; init; }
    public string? Text { get; init; }
    /// <summary>Survey answers: question ID → the chosen option's text.</summary>
    public Dictionary<string, string>? Answers { get; init; }
    /// <summary>What was on screen: HP, build, enemies alive, difficulty, tuning … (strings, for reading).</summary>
    public Dictionary<string, string>? Context { get; init; }
    /// <summary>A screenshot next to the log (<c>shots/…png</c>), when one was taken.</summary>
    public string? Screenshot { get; init; }
    /// <summary>A replay saved at that moment (bug notes), relative to the session folder.</summary>
    public string? Replay { get; init; }
}

/// <summary>What a run was set up as (<c>session.json</c>).</summary>
public sealed record PlaytestRunInfo
{
    public int Index { get; init; }
    public DateTime StartedUtc { get; init; }
    public string? Scenario { get; init; }
    public string? ScenarioTitle { get; init; }
    /// <summary>Blind A/B: the variant the scenario rolled (the tester isn't told).</summary>
    public string? Variant { get; init; }
    public int Players { get; init; }
    public string[] Characters { get; init; } = [];
    public string? Difficulty { get; init; }
    public string? RunId { get; init; }
    public ulong Seed { get; init; }
    /// <summary>Start-of-run content patches (tuning knobs, scenario tuning).</summary>
    public List<ContentPatch> Patches { get; init; } = [];
    public string? Outcome { get; init; }
    public float Seconds { get; init; }
    public string? Replay { get; init; }
    public string? Telemetry { get; init; }
}

public sealed record PlaytestSessionInfo
{
    public int Format { get; init; } = 1;
    public DateTime StartedUtc { get; init; }
    public string Build { get; init; } = "";
    public string ContentFingerprint { get; init; } = "";
    public string Machine { get; init; } = "";
    public List<PlaytestRunInfo> Runs { get; init; } = [];
}

/// <summary>
/// A playtest session folder (<c>playtests/&lt;yyyy-MM-dd_HHmmss&gt;/</c>): <c>session.json</c>, <c>log.jsonl</c>, each run's
/// replay and telemetry (never overwritten), screenshots for notes, and <c>report.md</c> + <c>report.html</c>, rewritten
/// after every run and when the session closes. Engine-free, so the runner can rebuild reports from a folder.
/// </summary>
public sealed class PlaytestSession
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = null,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly DateTime _started;
    private int _shots;
    private PlaytestSessionInfo _info;

    private PlaytestSession(string dir, PlaytestSessionInfo info)
    {
        Dir = dir;
        _info = info;
        _started = info.StartedUtc;
    }

    public string Dir { get; }
    public PlaytestSessionInfo Info => _info;
    /// <summary>The current run's 1-based number (0 before the first run).</summary>
    public int RunIndex { get; private set; }
    public bool InRun { get; private set; }

    /// <summary>Make a new session folder under <paramref name="root"/>.</summary>
    public static PlaytestSession Start(string root, string build, string contentFingerprint, DateTime? nowUtc = null)
    {
        DateTime now = nowUtc ?? DateTime.UtcNow;
        string name = now.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        string dir = Path.Combine(root, name);
        for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(root, $"{name}-{i}");
        Directory.CreateDirectory(dir);
        var s = new PlaytestSession(dir, new PlaytestSessionInfo { StartedUtc = now, Build = build, ContentFingerprint = contentFingerprint, Machine = Environment.OSVersion.Platform.ToString() });
        s.SaveInfo();
        s.Log(new PlaytestEntry { Kind = "session", Utc = now, Text = $"session started · build {build} · content {contentFingerprint}" });
        return s;
    }

    public double Seconds(DateTime? nowUtc = null) => ((nowUtc ?? DateTime.UtcNow) - _started).TotalSeconds;

    /// <summary>A run starts: it gets the next number; its setup goes into <c>session.json</c>.</summary>
    public int BeginRun(PlaytestRunInfo info)
    {
        RunIndex++;
        InRun = true;
        _info = _info with { Runs = [.. _info.Runs, info with { Index = RunIndex, StartedUtc = DateTime.UtcNow }] };
        SaveInfo();
        Log(new PlaytestEntry
        {
            Kind = "run-start", Run = RunIndex, Tick = 0,
            Text = $"{info.ScenarioTitle ?? info.RunId ?? "scene"} · {info.Players}P · {info.Difficulty ?? "default"} · seed {info.Seed}" +
                   (info.Variant != null ? $" · variant {info.Variant}" : "") + (info.Patches.Count > 0 ? $" · {info.Patches.Count} tuning patch(es)" : ""),
        });
        return RunIndex;
    }

    /// <summary>The run ended (or was left): its replay and telemetry are written as <c>run-NN.*</c>, and the reports refresh.</summary>
    public void EndRun(TelemetryReport report, Replay.ReplayData? replay)
    {
        if (!InRun) return;
        InRun = false;
        string stem = $"run-{RunIndex:00}";
        report.Save(Path.Combine(Dir, stem + ".telemetry.json"));
        if (replay != null) Replay.ReplayFile.Save(Path.Combine(Dir, stem + ".replay.json"), replay);
        _info = _info with
        {
            Runs = [.. _info.Runs.Select(r => r.Index == RunIndex ? r with
            {
                Outcome = report.Outcome, Seconds = report.Seconds, Telemetry = stem + ".telemetry.json", Replay = replay != null ? stem + ".replay.json" : null,
            } : r)],
        };
        SaveInfo();
        Log(new PlaytestEntry { Kind = "run-end", Run = RunIndex, Tick = report.Ticks, Text = $"{report.Outcome} · reached W{report.WavesReached}/{report.WaveCount} · {report.Seconds:0}s" });
        WriteReports();
    }

    /// <summary>Append one line to <c>log.jsonl</c> (stamped with the session clock).</summary>
    public PlaytestEntry Log(PlaytestEntry e)
    {
        PlaytestEntry stamped = e with { At = Math.Round(Seconds(e.Utc), 2) };
        File.AppendAllText(Path.Combine(Dir, "log.jsonl"), JsonSerializer.Serialize(stamped, Json) + "\n");
        return stamped;
    }

    /// <summary>The next screenshot path (<c>shots/note-NNN.png</c>), with its folder made; and its path relative to the session.</summary>
    public (string Full, string Relative) NextShot(string kind = "note")
    {
        _shots++;
        string rel = $"shots/{kind}-{_shots:000}.png";
        string full = Path.Combine(Dir, "shots", $"{kind}-{_shots:000}.png");
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        return (full, rel);
    }

    /// <summary>A replay snapshot for a bug note (<c>bugs/run-NN-tickT.replay.json</c>); returns its relative path.</summary>
    public string SaveSnapshot(Replay.ReplayData replay)
    {
        string rel = $"bugs/run-{RunIndex:00}-tick{replay.EndTick}.replay.json";
        Replay.ReplayFile.Save(Path.Combine(Dir, rel), replay);
        return rel;
    }

    /// <summary>Rewrite <c>report.md</c> and <c>report.html</c> from what's in the folder.</summary>
    public void WriteReports() => PlaytestReport.Write(Dir);

    private void SaveInfo() =>
        File.WriteAllText(Path.Combine(Dir, "session.json"), JsonSerializer.Serialize(_info, new JsonSerializerOptions(Json) { WriteIndented = true }));

    // ---------------------------------------------------------------- reading a folder back

    public static PlaytestSessionInfo? LoadInfo(string dir)
    {
        string p = Path.Combine(dir, "session.json");
        if (!File.Exists(p)) return null;
        try { return JsonSerializer.Deserialize<PlaytestSessionInfo>(File.ReadAllText(p), Json); }
        catch (JsonException) { return null; } // torn by a crash mid-write: the report still builds from the log
    }

    public static List<PlaytestEntry> LoadLog(string dir)
    {
        string p = Path.Combine(dir, "log.jsonl");
        var list = new List<PlaytestEntry>();
        if (!File.Exists(p)) return list;
        foreach (string line in File.ReadAllLines(p))
        {
            if (line.Trim().Length == 0) continue;
            try { if (JsonSerializer.Deserialize<PlaytestEntry>(line, Json) is PlaytestEntry e) list.Add(e); }
            catch (JsonException) { } // a torn last line (crash mid-write) is skipped
        }
        return list;
    }
}
