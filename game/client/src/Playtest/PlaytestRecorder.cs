using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Evolve.Core.Telemetry;
using Godot;

namespace Evolve.Client.Playtest;

/// <summary>
/// The client side of the playtest tools (docs/tech/playtest-tools.md): one session folder per launch, opened on the
/// first run. Each run gets <see cref="RunTelemetry"/>, its replay and telemetry are kept as <c>run-NN.*</c> (never
/// overwritten), and notes, marks, surveys, console lines and frame times go to <c>log.jsonl</c> with where in the run
/// they happened. Reports are rebuilt after every run and on exit. Never touches the sim.
/// </summary>
public sealed class PlaytestRecorder
{
    private readonly string _root;
    private readonly string _build;
    private readonly string _fingerprint;
    private PlaytestSession? _session;
    private RunTelemetry? _telemetry;
    private RunSession? _run;
    private PlaytestRunInfo? _runInfo;
    // Frame times per wave (perf lines in the log): count, sum, worst, frames over 1/30 s.
    private int _frames, _slow;
    private double _frameSum, _frameWorst;
    private int _perfWave = -1;

    public PlaytestRecorder(string root, string build, string contentFingerprint, bool enabled)
    {
        _root = root;
        _build = build;
        _fingerprint = contentFingerprint;
        Enabled = enabled;
    }

    /// <summary>Off for agents' scripted runs (screenshots, benches) unless <c>--playtest-log</c>.</summary>
    public bool Enabled { get; }

    public string Root => _root;

    /// <summary>The session folder (null until the first run starts).</summary>
    public string? Dir => _session?.Dir;

    public RunTelemetry? Telemetry => _telemetry;
    public PlaytestRunInfo? RunInfo => _runInfo;
    public int RunIndex => _session?.RunIndex ?? 0;
    public bool Recording => Enabled && _telemetry != null;

    private PlaytestSession Session => _session ??= PlaytestSession.Start(_root, _build, _fingerprint);

    /// <summary>A run started (after its setup console lines ran).</summary>
    public void BeginRun(RunSession run, PlaytestRunInfo info, IEnumerable<string> setupLines)
    {
        if (!Enabled || _failed) return;
        try { BeginRunCore(run, info, setupLines); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            // A full disk or a read-only folder never stops a run: recording just turns off for this launch.
            GD.PrintErr($"playtest log: can't write to {_root} ({e.Message}); recording off for this launch");
            _failed = true;
            _telemetry = null;
            _run = null;
        }
    }

    /// <summary>The folder couldn't be written: nothing more is recorded this launch.</summary>
    private bool _failed;

    private void BeginRunCore(RunSession run, PlaytestRunInfo info, IEnumerable<string> setupLines)
    {
        if (_telemetry != null) EndRun("replaced");
        _run = run;
        _telemetry = new RunTelemetry(run.World);
        foreach (string line in setupLines) _telemetry.NoteConsole(line);
        _runInfo = info with
        {
            Players = run.World.Setup.PlayerCount,
            Seed = run.World.Setup.Seed,
            Difficulty = run.World.DifficultyId,
            RunId = run.World.Setup.Run ?? run.World.Setup.Wave,
            Characters = [.. Enumerable.Range(0, run.World.Setup.PlayerCount).Select(p => run.World.Character(p)?.Id ?? "")],
        };
        Session.BeginRun(_runInfo);
        ResetPerf(-1);
        GD.Print($"playtest log: run {Session.RunIndex} → {Session.Dir}");
    }

    /// <summary>After every sim step of the run being recorded.</summary>
    public void OnStep(World w)
    {
        if (_telemetry == null || !ReferenceEquals(w, _run?.World)) return;
        _telemetry.Observe();
        int wave = w.Run is RunView r && r.Phase == RunPhase.Wave ? r.WaveIndex : w.Run == null ? 0 : -1;
        if (wave != _perfWave) { FlushPerf(); ResetPerf(wave); }
    }

    /// <summary>Every rendered frame while a run is up (frame-time stats per wave).</summary>
    public void OnFrame(double delta, bool paused)
    {
        if (_telemetry == null || paused || _perfWave < 0) return;
        _frames++;
        _frameSum += delta;
        _frameWorst = Math.Max(_frameWorst, delta);
        if (delta > 1.0 / 30) _slow++;
    }

    private void ResetPerf(int wave) { _perfWave = wave; _frames = _slow = 0; _frameSum = _frameWorst = 0; }

    private void FlushPerf()
    {
        if (_perfWave < 0 || _frames < 30 || _session == null) return;
        Log(new PlaytestEntry
        {
            Kind = "perf", Wave = _perfWave,
            Text = string.Create(CultureInfo.InvariantCulture, $"avg {_frames / _frameSum:0} fps, worst frame {_frameWorst * 1000:0} ms, {_slow} frames under 30 fps"),
        });
    }

    public void NoteConsole(string line, bool ok)
    {
        if (!ok || _telemetry == null) return;
        _telemetry.NoteConsole(line);
        Log(Here(line.TrimStart().StartsWith("tune", StringComparison.OrdinalIgnoreCase) ? "tune" : "console", -1) with { Text = line });
    }

    public void NoteAction(int slot, string action, string? target, int index, string? what) => _telemetry?.NoteAction(slot, action, target, index, what);

    /// <summary>The run ended (results, abandon, restart, quit): its replay and telemetry are saved, reports rebuilt.</summary>
    public void EndRun(string why)
    {
        if (_telemetry == null || _run == null || _session == null) return;
        FlushPerf();
        try
        {
            _session.EndRun(_telemetry.Build(why), _run.BuildReplay($"playtest run {_session.RunIndex} ({why})"));
            GD.Print($"playtest log: run {_session.RunIndex} saved ({why}); report {System.IO.Path.Combine(_session.Dir, "report.html")}");
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            GD.PrintErr($"playtest log: run not saved: {e.Message}");
        }
        _telemetry = null;
        _run = null;
        ResetPerf(-1);
    }

    /// <summary>Write a log line (no-op when disabled or before the first run).</summary>
    public PlaytestEntry? Log(PlaytestEntry e)
    {
        if (!Enabled || _failed) return null;
        try { return Session.Log(e); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { GD.PrintErr($"playtest log: {ex.Message}"); return null; }
    }

    /// <summary>An entry stamped with where the run is now (run, tick, wave, phase, wave clock).</summary>
    public PlaytestEntry Here(string kind, int slot, string? phaseOverride = null)
    {
        World? w = _run?.World;
        int wave = -1;
        string? waveId = null, phase = phaseOverride;
        float waveSeconds = 0;
        if (w != null)
        {
            wave = w.Run is RunView r ? r.WaveIndex : 0;
            waveId = w.Wave?.Id ?? (w.Run != null ? w.WaveIdAt(Math.Max(0, wave)) : null);
            phase ??= w.Run is RunView rv ? rv.Phase switch { RunPhase.Wave => "wave", RunPhase.Break => "break", _ => "results" } : "wave";
            waveSeconds = (w.Wave?.ElapsedTicks ?? 0) / (float)SimConstants.TickRate;
        }
        return new PlaytestEntry { Kind = kind, Run = _telemetry != null ? Session.RunIndex : 0, Tick = w?.Tick ?? -1, Wave = wave, WaveId = waveId, Phase = phase ?? "menu", WaveSeconds = MathF.Round(waveSeconds, 1), Slot = slot };
    }

    /// <summary>What's on screen for a note: HP, build, enemies, difficulty, tuning, scenario. Strings, for reading.</summary>
    public Dictionary<string, string> Context(int slot, double fps)
    {
        var ctx = new Dictionary<string, string>(StringComparer.Ordinal);
        World? w = _run?.World;
        if (w == null) return ctx;
        ContentSet c = w.Content;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p)) ctx[$"P{p + 1} HP"] = w.IsOut(p) ? "out" : $"{w.Hp(p):0}/{w.MaxHp(p):0}";
        if (slot >= 0 && w.IsActive(slot))
        {
            ctx["character"] = w.Character(slot)?.Display ?? "";
            ctx["weapons"] = string.Join(", ", Enumerable.Range(0, w.WeaponCount(slot)).Select(i => $"{c.WeaponList[w.WeaponAt(slot, i).Weapon].Display} T{w.WeaponAt(slot, i).Tier}"));
            ctx["mutations"] = string.Join(", ", w.Mutations(slot).Select(m => m[(m.IndexOf('/') + 1)..]));
            ctx["level"] = w.Level(slot).ToString(CultureInfo.InvariantCulture);
            if (_telemetry != null) ctx["dps (5 s)"] = _telemetry.RecentDps(slot).ToString("0", CultureInfo.InvariantCulture);
        }
        ctx["enemies"] = w.Enemies.Length.ToString(CultureInfo.InvariantCulture);
        if (w.DifficultyId != null) ctx["difficulty"] = w.DifficultyId[(w.DifficultyId.IndexOf('/') + 1)..];
        if (w.Tuning.Count > 0) ctx["live tuning"] = string.Join(", ", w.Tuning.Select(k => $"{k.Key} {k.Value:0.##}"));
        if (_runInfo?.Patches.Count > 0) ctx["tuning"] = $"{_runInfo.Patches.Count} patch(es)";
        if (_runInfo?.Scenario != null) ctx["scenario"] = _runInfo.ScenarioTitle ?? _runInfo.Scenario;
        ctx["fps"] = fps.ToString("0", CultureInfo.InvariantCulture);
        return ctx;
    }

    /// <summary>Save a screenshot for a note or mark; returns its path relative to the session (null on failure).</summary>
    public string? SaveShot(Image? image, string kind)
    {
        if (!Enabled || _failed || image == null) return null;
        var (full, rel) = Session.NextShot(kind);
        if (image.GetWidth() > 960) image.Resize(960, image.GetHeight() * 960 / image.GetWidth(), Image.Interpolation.Bilinear); // small enough to send
        return image.SavePng(full) == Error.Ok ? rel : null;
    }

    /// <summary>A replay of the run up to now (bug notes), saved next to the log.</summary>
    public string? SaveSnapshot()
    {
        if (_run == null || _session == null) return null;
        try { return _session.SaveSnapshot(_run.BuildReplay($"bug note at tick {_run.World.Tick}")); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { GD.PrintErr($"playtest log: snapshot not saved: {e.Message}"); return null; }
    }

    public void WriteReports()
    {
        if (_session == null) return;
        try { _session.WriteReports(); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { GD.PrintErr($"playtest report: {e.Message}"); }
    }

    /// <summary>On exit: the run in progress is saved, the reports rebuilt.</summary>
    public void Close()
    {
        EndRun("closed");
        if (_session == null) return;
        Log(new PlaytestEntry { Kind = "session", Text = "session closed" });
        WriteReports();
    }
}
