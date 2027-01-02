using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Evolve.Client.Playtest;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Menus;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Evolve.Core.Telemetry;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Playtest tools in the client (docs/tech/playtest-tools.md): the session log (<see cref="PlaytestRecorder"/>), the note
/// card (F2 / Start › NOTE), quick marks (View / F1 in a wave), the after-wave pulse and scenario questions, live stats
/// (F4), live tuning (F6), start-of-run tuning (SCENARIOS › TUNING &amp; TOOLS and scenarios) and blind A/B variants.
///   --playtest-log          record even in agents' scripted runs (screenshots, --fake-pads, --menu-keys)
///   --no-playtest-log       never record
///   --playtest-dir &lt;dir&gt;   session folders go here (default: user://playtests)
///   --tune knob:&lt;id&gt;=&lt;v&gt; / --tune &lt;files&gt;:&lt;path&gt;=&lt;v&gt;   start-of-run tuning for this launch (repeatable)
///   --note-at &lt;s&gt;            agents: open the note card at that time (screenshots)
///   --tune-at &lt;s&gt;            agents: open the live tuning panel at that time
///   --scenario &lt;id&gt;         agents: straight to select with that scenario (playtest/review-weapons-sprays)
///   --survey-keys "right A" agents: scripted presses on the pulse, rating and question cards
///   --stats-panel           start with the F4 stats panel shown
/// </summary>
public partial class Main
{
    private PlaytestRecorder _recorder = null!;
    /// <summary>The run's numbers for the results screen when no playtest log counts them (recording off, or the demo).</summary>
    private RunTelemetry? _ownStats;
    private RunTelemetry? RunStats => _recorder.Telemetry ?? _ownStats;
    private PlaytestPrefs _prefs = new();
    private string _prefsPath = "";
    private Ui.FeedbackCard _note = null!;
    private Ui.SurveyCard _survey = null!;
    private StatsPanel _stats = null!;
    private TunePanel _tune = null!;
    private PlaytestDoc _ptDoc = new();
    private TuningDoc _tuningDoc = new();
    private Label _ptToast = null!;
    private double _ptToastUntil, _noteAt = -1, _tuneAt = -1;
    private readonly KeyEdgesLite _ptKeys = new();
    private readonly bool[] _viewPrev = new bool[SimConstants.MaxPlayers];
    private int _pulseWave = -1, _ptWaveSeen = -1;
    /// <summary>Review scenarios: the station being played, and the one whose wave just ended (−1 = none).</summary>
    private int _station, _stationEnded = -1;
    /// <summary>What each player held when the last station's wave ended (the next station's build replaces it at once).</summary>
    private PlaytestRater[] _raters = [];
    private bool _noteFromPause, _questionsAsked;
    /// <summary>An overlay just closed: the keyboard stays suppressed until its closing key (Enter, Esc …) is up, so the
    /// menu, select or pause underneath never reads it as a fresh press.</summary>
    private bool _ptKeyRelease;
    private static readonly Key[] ClosingKeys = [Key.Enter, Key.KpEnter, Key.Escape, Key.Space, Key.Backspace, Key.Tab, Key.F2, Key.F6];
    /// <summary>Start-of-run patches for the run being played (prefs knobs + scenario + variant + --tune).</summary>
    private List<ContentPatch> _runPatches = [];
    private List<ContentPatch> _cliPatches = [];
    private List<ContentPatch> _scenarioPatches = [];
    private PlaytestVariantDef? _variant;
    private readonly Dictionary<string, ContentSet> _tunedContent = new(StringComparer.Ordinal);

    private bool PlaytestOverlayOpen => _note.Visible || _survey.Visible || _tune.Visible;

    private void InitPlaytest(string[] args)
    {
        bool scripted = _screenshotPath != null || _menuKeys.Length > 0 || _fakePads > 0 || _selectKeys.Length > 0 || Array.IndexOf(args, "--bench") >= 0;
        bool enabled = Array.IndexOf(args, "--no-playtest-log") < 0 && (!scripted || Array.IndexOf(args, "--playtest-log") >= 0);
        string root = Arg(args, "--playtest-dir") ?? ContentPaths.UserDir("playtests");
        _recorder = new PlaytestRecorder(root, BuildInfo.Version, _content.Fingerprint, enabled);
        _prefsPath = PlaytestPrefs.PathFor(Arg(args, "--playtest-dir"));
        _prefs = scripted && Arg(args, "--playtest-dir") == null ? new PlaytestPrefs() : PlaytestPrefs.Load(_prefsPath); // agents never see the tester's knobs
        try
        {
            _ptDoc = PlaytestDoc.Load(MenuFile("playtest.json"));
            _tuningDoc = TuningDoc.Load(MenuFile("tuning.json"));
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException) { GD.PrintErr($"playtest data: {e.Message}"); }
        foreach (string spec in Args(args, "--tune"))
        {
            try
            {
                if (spec.StartsWith("knob:", StringComparison.Ordinal) && spec.IndexOf('=') is int eq && eq > 5)
                    _cliPatches.AddRange(new PlaytestTuneDef { Knob = spec[5..eq], Value = double.Parse(spec[(eq + 1)..], CultureInfo.InvariantCulture) }.Resolve(_tuningDoc, _content));
                else if (ContentPatch.Parse(spec, out string? err) is ContentPatch p) _cliPatches.Add(p);
                else GD.PrintErr($"--tune: {err}");
            }
            catch (Exception e) when (e is ArgumentException or FormatException) { GD.PrintErr($"--tune {spec}: {e.Message}"); }
        }
        if (Arg(args, "--note-at") is string na) _noteAt = double.Parse(na, CultureInfo.InvariantCulture);
        if (Arg(args, "--tune-at") is string ta) _tuneAt = double.Parse(ta, CultureInfo.InvariantCulture);
        _note = new Ui.FeedbackCard(this);
        _survey = new Ui.SurveyCard(this);
        foreach (string keys in Args(args, "--survey-keys")) _survey.Script(keys);
        _stats = new StatsPanel(this) { Shown = Array.IndexOf(args, "--stats-panel") >= 0 };
        _tune = new TunePanel(this);
        _pause.NotesEnabled = enabled;
        var layer = new CanvasLayer { Layer = 9 };
        AddChild(layer);
        _ptToast = new Label { Position = new Vector2(0, 64), Size = new Vector2(1280, 40), HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
        _ptToast.AddThemeFontSizeOverride("font_size", 22);
        _ptToast.AddThemeColorOverride("font_outline_color", Colors.Black);
        _ptToast.AddThemeConstantOverride("outline_size", 6);
        layer.AddChild(_ptToast);
        if (enabled) GD.Print($"playtest log: on (folder {root}); F2 note · F1 / View mark · F4 stats · F6 live tuning");
    }

    /// <summary><c>--scenario</c>: skip the menu. False when there is no such scenario, or it can't run.</summary>
    private bool LaunchScenarioFlag(string id)
    {
        PlaytestScenarioDef? s = EnsureMenu().Playtest.Scenarios.FirstOrDefault(x => x.Id == id);
        if (s == null || s.Unavailable(_content) is not null) { GD.PrintErr($"--scenario {id}: {s?.Unavailable(_content) ?? "no such scenario"}"); return false; }
        StartScenario(s);
        _mode = Mode.Joining;
        return true;
    }

    private void PtToast(string text, double seconds = 2.5)
    {
        _ptToast.Text = text;
        _ptToast.Visible = true;
        _ptToastUntil = _elapsed + seconds;
    }

    private void SavePrefs() { if (_saveSettings || Arg(OS.GetCmdlineUserArgs(), "--playtest-dir") != null) _prefs.Save(_prefsPath); }

    // ---------------------------------------------------------------- per frame

    /// <summary>Per frame, before anything else reads input. Returns true while an overlay holds the game.</summary>
    private bool UpdatePlaytest(double delta)
    {
        if (_ptToast.Visible && _elapsed > _ptToastUntil) _ptToast.Visible = false;
        _ptKeys.Update();
        World? w = _session?.World;
        bool playing = _mode == Mode.Playing && _session != null;
        bool typing = _console.IsOpen;
        if (playing && _stationEnded >= 0) NextStation();
        if (_note.Visible) _note.Update(delta);
        else if (_survey.Visible) _survey.Update(delta);
        else if (_tune.Visible) _tune.Update(delta, _input.Devices);
        else if (!typing)
        {
            // F2: a note from the keyboard, anywhere (menu, select, wave, break, results).
            if (_ptKeys.Pressed(Key.F2) || _noteAt >= 0 && _elapsed >= _noteAt)
            {
                _noteAt = -1;
                int slot = playing ? Math.Max(-1, _input.Router.SlotOf(DeviceId.KeyboardMouse)) : -1;
                if (playing && slot < 0) slot = 0;
                OpenNote(slot, DeviceId.KeyboardMouse, fromPause: false);
            }
            else if (playing && w != null && (_ptKeys.Pressed(Key.F6) || _tuneAt >= 0 && _elapsed >= _tuneAt)) { _tuneAt = -1; _tune.Open(w, line => RunConsole(line).Ok); }
            else if (playing && w != null && InWavePhase(w) && !_pause.Holding && !_input.Router.Paused) QuickMarks(w);
            // The pulse: once the break is up and nothing else is.
            if (playing && _pulseWave >= 0 && w is { InBreak: true } && !_pause.Holding && !_results.Visible && !_input.Router.Paused) OpenPulse(w);
        }
        _stats.Update(w, _recorder.Telemetry, delta, typing || _note.Visible);
        if (PlaytestOverlayOpen) _ptKeyRelease = true;
        else if (_ptKeyRelease && !ClosingKeys.Any(Input.IsPhysicalKeyPressed)) _ptKeyRelease = false;
        return PlaytestOverlayOpen;
    }

    private static bool InWavePhase(World w) => w.Run is not RunView r || r.Phase == RunPhase.Wave;

    private void QuickMarks(World w)
    {
        int who = -2;
        if (_ptKeys.Pressed(Key.F1)) who = Math.Max(0, _input.Router.SlotOf(DeviceId.KeyboardMouse));
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
        {
            bool down = _input.Router.DeviceInSlot(s) is DeviceId d && d.Kind == DeviceKind.Pad && Input.IsJoyButtonPressed(d.Index, JoyButton.Back);
            if (down && !_viewPrev[s] && who == -2) who = s;
            _viewPrev[s] = down;
        }
        if (who == -2 || !_recorder.Enabled) return;
        string? shot = _recorder.SaveShot(GetViewport().GetTexture().GetImage(), "mark");
        PlaytestEntry e = _recorder.Here("mark", who) with { Context = _recorder.Context(who, Engine.GetFramesPerSecond()), Screenshot = shot };
        _recorder.Log(e);
        _recorder.Telemetry?.AddTimeline("mark", who, $"P{who + 1} quick mark");
        PtToast($"P{who + 1}: marked {Clock(e.WaveSeconds)} (explain it later with F2 / Start › NOTE)");
    }

    private static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

    // ---------------------------------------------------------------- the note card

    private void OpenNote(int slot, DeviceId? device, bool fromPause)
    {
        if (!_recorder.Enabled) { PtToast("Playtest notes are off for this launch (--no-playtest-log or a scripted run)"); if (fromPause) _pause.SubPageClosed(false, true); return; }
        Image shot = GetViewport().GetTexture().GetImage(); // the frame before the card
        string phase = _mode switch { Mode.Menu => "menu", Mode.Joining => "select", _ => _results.Visible ? "results" : null! };
        PlaytestEntry here = _recorder.Here("note", slot, phase);
        string where = (here.Run > 0 ? $"Run {here.Run} · " : "") + (here.Wave >= 0 && here.WaveId != null ? $"W{here.Wave + 1} {here.WaveId[(here.WaveId.IndexOf('/') + 1)..]} · " : "") +
                       (here.Phase == "wave" ? Clock(here.WaveSeconds) : here.Phase) + (_scenario != null ? $" · {_scenario.Title}" : "");
        _noteFromPause = fromPause;
        _input.BlockHeldActions();
        _note.Open(slot, device, where, _ptDoc.NoteTags, shot, r => SaveNote(r, here));
    }

    private void SaveNote(Ui.NoteResult r, PlaytestEntry here)
    {
        string? shotPath = _recorder.SaveShot(r.Shot, "note");
        bool bug = r.Tags.Any(t => t.Equals("Bug", StringComparison.OrdinalIgnoreCase));
        string? replay = bug ? _recorder.SaveSnapshot() : null;
        PlaytestEntry e = here with
        {
            Tags = r.Tags.Length > 0 ? r.Tags : null,
            Rating = r.Rating,
            Text = r.Text.Length > 0 ? r.Text : null,
            Context = _recorder.Context(r.Slot, Engine.GetFramesPerSecond()),
            Screenshot = shotPath,
            Replay = replay,
        };
        _recorder.Log(e);
        _recorder.Telemetry?.AddTimeline("note", r.Slot, $"note: {(r.Tags.Length > 0 ? "[" + string.Join(", ", r.Tags) + "] " : "")}{r.Text}");
        PtToast($"Note saved{(bug ? " with a replay snapshot" : "")}: {_recorder.Dir}");
        GD.Print($"playtest note: [{string.Join(", ", r.Tags)}] {r.Rating} {r.Text}");
        _recorder.WriteReports();
    }

    /// <summary>Called every frame: a card that closed from the pause menu hands the pause card back.</summary>
    private void NoteClosedCheck(bool inWave)
    {
        if (!_noteFromPause || _note.Visible) return;
        _noteFromPause = false;
        _pause.SubPageClosed(resume: false, inWave);
    }

    // ---------------------------------------------------------------- surveys

    private IEnumerable<(int Slot, DeviceId Device)> SurveyPlayers()
    {
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
            if (_session?.World.IsActive(s) == true && !_session.World.HasLeft(s) && _input.Router.DeviceInSlot(s) is DeviceId d && _input.Router.IsConnected(s))
                yield return (s, d);
    }

    private void OpenPulse(World w)
    {
        int wave = _pulseWave;
        _pulseWave = -1;
        if (_scenario is { Stations.Length: > 0 }) { AskRatings(wave, _ => { }); return; } // a review scenario asks for its own ratings
        bool on = _prefs.Pulse == PlaytestPrefs.PulseAlways || _prefs.Pulse == PlaytestPrefs.PulseScenarios && _scenario != null;
        if (!on || !_recorder.Recording || _ptDoc.Pulse.Length == 0 || !SurveyPlayers().Any()) return;
        string id = w.WaveIdAt(wave);
        _survey.Open($"QUICK PULSE · W{wave + 1} {(w.Content.HasWave(id) ? id[(id.IndexOf('/') + 1)..] : "")}", _ptDoc.Pulse, SurveyPlayers(), answers =>
        {
            foreach (var (slot, a) in answers)
                _recorder.Log(_recorder.Here("pulse", slot, "break") with { Wave = wave, WaveId = id, Answers = a });
            if (answers.Count > 0) PtToast("Thanks: pulse saved");
        });
    }

    /// <summary>Results opened: the run is saved; a scenario's questions are asked once.</summary>
    private void PlaytestRunEnded()
    {
        // The last station is rated before the run's file closes: the ratings belong to this run.
        bool review = _scenario is { Stations.Length: > 0 } && !_questionsAsked && _recorder.Recording;
        _raters = Raters();
        if (review && AskRatings(_station, _ => EndAndAsk())) return;
        EndAndAsk();
    }

    private void EndAndAsk()
    {
        _recorder.EndRun(_session?.World.RunOutcome.ToString().ToLowerInvariant() ?? "ended");
        if (_questionsAsked || _scenario is not { Questions.Length: > 0 } s || !_recorder.Enabled) return;
        _questionsAsked = true;
        int run = _recorder.RunIndex;
        _survey.Open($"{s.Title.ToUpperInvariant()} · YOUR TAKE", s.Questions, SurveyPlayers(), answers =>
        {
            foreach (var (slot, a) in answers)
                _recorder.Log(new PlaytestEntry { Kind = "answer", Run = run, Slot = slot, Phase = "results", Answers = a, Text = _variant != null ? $"variant {_variant.Id}" : null });
            _recorder.WriteReports();
        });
    }

    // ---------------------------------------------------------------- review scenarios (0.2 Issue 11)

    /// <summary>A station's wave ended: everyone gets the next station's build at once, so the break already shows it.</summary>
    private void NextStation()
    {
        int next = _stationEnded + 1;
        _stationEnded = -1;
        _raters = Raters();
        if (_scenario is not { } s || next >= s.Stations.Length || _session!.World.Run is not { Phase: RunPhase.Break }) return;
        _station = next;
        foreach (string line in s.Stations[next].Lines())
            if (RunConsole(line) is { Ok: false } r)
            {
                GD.PrintErr($"review scenario {s.Id}, station {next + 1}: '{line}' failed: {r.Output.Split('\n')[0]}");
                PtToast($"Station {next + 1}: '{line}' failed", 5);
                return;
            }
    }

    private PlaytestRater[] Raters()
    {
        if (_session?.World is not { } w) return [];
        return [.. Enumerable.Range(0, SimConstants.MaxPlayers).Select(p => !w.IsActive(p) ? new PlaytestRater("", [])
            : new PlaytestRater(w.Character(p)?.Id ?? "", [.. Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.WeaponId(p, i)), .. w.Items(p), .. w.Mutations(p)]))];
    }

    private void StationToast()
    {
        if (_scenario is { Stations.Length: > 0 } s)
            PtToast($"{_station + 1} of {s.Stations.Length}: {s.Stations[_station].TitleFor(_content)}", 4);
    }

    /// <summary>
    /// The feel ratings of one station, each player on their own device. Every rating is logged with the build, the
    /// content and the piece's own fingerprint, so the review page knows what it was given for. False = nothing to ask.
    /// </summary>
    private bool AskRatings(int station, Action<bool> done)
    {
        if (_scenario is not { } s || _session is not { } run || !_recorder.Recording) return false;
        PlaytestRater[] who = _raters;
        SurveyQuestionDef[] questions = s.RatingQuestions(station, _content, who);
        List<(int Slot, DeviceId Device)> players = [.. SurveyPlayers().Where(p => questions.Any(q => s.CanRate(station, q.Id, who[p.Slot])))];
        if (players.Count == 0)
        {
            if (s.Stations[station].Rated.Any()) PtToast($"Not rated: nobody held {s.Stations[station].TitleFor(_content)}. This scenario is for {PlaytestStationDef.NameOf(_content, s.Launch.Character ?? "")}", 5);
            return false;
        }
        PlaytestEntry here = _recorder.Here("rate", -1);
        _survey.Open("HOW DID IT FEEL?   1 bad · 5 great · ? couldn't tell", questions, players, answers =>
        {
            foreach (var (slot, given) in answers)
            {
                // The card is the same for everyone; only what this player held (or played) counts.
                Dictionary<string, string> a = given.Where(x => s.CanRate(station, x.Key, who[slot])).ToDictionary(x => x.Key, x => x.Value);
                if (a.Count == 0) continue;
                var about = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["build"] = BuildInfo.Version,
                    ["content"] = _content.Fingerprint,
                    ["scenario"] = s.Id,
                    ["character"] = who[slot].Character,
                };
                if (_runPatches.Count > 0 || run.World.Tuning.Any(k => !s.Tunes(k.Key, k.Value))) about["tuned"] = "yes"; // not the numbers the files have
                foreach (string id in a.Keys)
                    if (PieceFingerprint.Of(ContentPaths.ContentRoot(), id) is string print) about["piece:" + id] = print;
                _recorder.Log(here with { Slot = slot, Answers = a, Context = about });
            }
            if (answers.Count > 0) PtToast("Ratings saved");
            done(answers.Count > 0);
        });
        return true;
    }

    // ---------------------------------------------------------------- hooks from the main loop

    private void PlaytestAfterStep(World w)
    {
        _recorder.OnStep(w);
        if (_ownStats != null && ReferenceEquals(_ownStats.World, w)) _ownStats.Observe();
        // The pulse follows a wave → break change (however the wave ended); not after the last wave: results ask instead.
        if (w.Run is not RunView r) return;
        if (r.Phase == RunPhase.Wave)
        {
            if (_ptWaveSeen != r.WaveIndex) StationToast();
            _ptWaveSeen = r.WaveIndex;
        }
        else if (r.Phase == RunPhase.Break && _ptWaveSeen >= 0) { _pulseWave = _stationEnded = _ptWaveSeen; _ptWaveSeen = -1; }
        else if (r.Phase is RunPhase.Won or RunPhase.Lost) _ptWaveSeen = -1;
    }

    private Evolve.Core.Runs.ActionResult ActAndLog(in Evolve.Core.Runs.BreakCommand c)
    {
        Evolve.Core.Runs.ActionResult r = _session!.Act(c);
        if (r.Ok) _recorder.NoteAction(c.Slot, c.Action, c.Target, c.Index, null);
        return r;
    }

    /// <summary>Right after a run's session was made and its setup lines ran.</summary>
    private void BeginPlaytestRun()
    {
        _pulseWave = _ptWaveSeen = _stationEnded = -1;
        _station = 0;
        _questionsAsked = false;
        Ui.Ui.Content = _session!.World.Content; // shop and details show the tuned numbers
        _ownStats = _mode == Mode.Demo ? new RunTelemetry(_session.World) : null;
        if (_mode != Mode.Playing) return;
        _recorder.BeginRun(_session, new PlaytestRunInfo
        {
            Scenario = _scenario?.Id, ScenarioTitle = _scenario?.Title ?? (_session.World.Setup.Run ?? "scene"),
            Variant = _variant?.Id, Patches = [.. _runPatches],
        }, _consoleLines);
        if (_recorder.Telemetry == null) _ownStats = new RunTelemetry(_session.World);
        if (_recorder.Enabled && _recorder.RunIndex == 1) PtToast("Playtest log on · F2 note · View / F1 mark · F4 stats · F6 tuning", 5);
        else if (_runPatches.Count > 0) PtToast($"Tuned run: {_runPatches.Count} change(s) (SCENARIOS › TUNING)", 4);
    }

    /// <summary>The content for the next run: the base set, or a tuned load (cached per patch list).</summary>
    private ContentSet RunContent()
    {
        _runPatches = [];
        foreach (var (id, value) in _prefs.Knobs)
            if (_tuningDoc.Find(id, _content) is TuningKnobDef k) _runPatches.AddRange(k.PatchesFor(value));
        _runPatches.AddRange(_cliPatches);
        _runPatches.AddRange(_scenarioPatches);
        if (_runPatches.Count == 0) return _content;
        string key = ContentPatch.Describe(_runPatches);
        if (_tunedContent.TryGetValue(key, out ContentSet? cached)) return cached;
        LoadResult r = ContentLoader.Load(ContentPaths.ContentRoot(), null, _runPatches);
        if (!r.Ok)
        {
            GD.PrintErr($"tuning failed to load; playing untuned:\n{r.Report}");
            PtToast("Tuning failed to load: playing untuned (see the log)", 5);
            _runPatches = [];
            return _content;
        }
        GD.Print($"tuned content: {string.Join("; ", _runPatches)} (fingerprint {r.Content!.Fingerprint})");
        return _tunedContent[key] = r.Content!;
    }

    /// <summary>A scenario launches: its tuning, and for a blind A/B the next variant in turn (never shown in game).</summary>
    private void PlaytestScenarioStart(PlaytestScenarioDef s)
    {
        _variant = null;
        var tunes = new List<PlaytestTuneDef>(s.Launch.Tuning);
        if (s.Launch.Variants.Length > 0)
        {
            int next = _prefs.NextVariant.GetValueOrDefault(s.Id);
            _variant = s.Launch.Variants[next % s.Launch.Variants.Length];
            _prefs.NextVariant[s.Id] = next + 1;
            SavePrefs();
            tunes.AddRange(_variant.Tuning);
            _consoleLines = [.. _consoleLines, .. _variant.Console];
            GD.Print($"playtest scenario {s.Id}: blind variant {_variant.Id}");
        }
        try { _scenarioPatches = [.. tunes.SelectMany(t => t.Resolve(_tuningDoc, _content))]; }
        catch (ArgumentException e) { GD.PrintErr($"scenario tuning: {e.Message}"); _scenarioPatches = []; }
    }

    private void PlaytestScenarioEnd()
    {
        _variant = null;
        _scenarioPatches = [];
    }

    private static string? TunedHudLine(World w, IReadOnlyCollection<ContentPatch> patches) =>
        patches.Count == 0 && w.Tuning.Count == 0 ? null
        : "TUNED" + (patches.Count > 0 ? $" · {patches.Count} start change(s)" : "") + (w.Tuning.Count > 0 ? " · live: " + string.Join(", ", w.Tuning.Select(k => $"{k.Key} {k.Value:0.##}")) : "");

    /// <summary>Edge detection for the playtest hotkeys (F1, F2, F6).</summary>
    private sealed class KeyEdgesLite
    {
        private readonly Ui.KeyEdges _edges = new();
        public void Update() => _edges.Update();
        public bool Pressed(Key k) => _edges.Pressed(k);
    }
}
