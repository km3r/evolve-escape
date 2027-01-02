using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Input;
using Evolve.Core.Replay;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;
using GS = Evolve.Ui.GameSettings;

namespace Evolve.Client;

/// <summary>
/// Client entry point (M0). Loads content, drives a <see cref="RunSession"/> at a fixed 60 Hz, draws it with
/// <see cref="WorldView"/>, saves a replay on exit, and can play replays back.
///   godot --path game/client                              main menu (ui-ux §18): Play → join/character select, Help, Settings, Quit
///   godot --path game/client -- --skip-menu               straight to join/character select (agents)
///   ... -- --menu-keys "down down A"                    scripted main-menu presses (agents' screenshots; settings aren't saved unless --profile)
///   ... -- --profile <file>                            use a scratch profile file (agents: settings persistence checks)
///   godot --path game/client -- --demo                    skip joining; P1 follows a scripted path (for agents)
///   godot --path game/client -- --character character/bulwark   P1 plays this character (joined play skips character select)
///   godot --path game/client -- --replay &lt;file&gt;            watch a replay (verified first)
///   godot --headless --path game/client -- --selftest     exit code 0 = pass
///   ... -- --screenshot &lt;png&gt; [--screenshot-at &lt;s&gt;]        save one frame
///   ... -- --overlay                                   show the debug overlay (F3 toggles)
///   ... -- --item &lt;id&gt; [--item &lt;id&gt; ...]              give P1 items (testing)
///   ... -- --weapon &lt;id&gt; [--weapon &lt;id&gt; ...]          P1's starting loadout, up to 4 (default: Security SMG)
///   ... -- --demo --aim-sheet [railgun,incinerator]         Issue 23 A8: P1/P3 Live, P2/P4 Idle, 4 players at max zoom
///   ... -- --arena &lt;id&gt;                              play or demo in an arena (play mode default: arena/cellblock-a with the placeholder wave)
///   ... -- --console "spawn lunger 6" [--console ...]   run debug console lines when the session starts (agents, screenshots)
///   ... -- --boss warden-unit [--phase 2]               fight a boss directly in its own wave and arena, from phase n (N1 Issue 13; with --demo: scripted P1)
///   ... -- --console-at "3:boss phase 2" [...]          run a console line once the session has run that many seconds (N1 Issue 8 screenshots)
///   ... -- --bench --bench-run <scene>                 a real 4P Biome 1 scene instead of the crowd (w3-survive, w5-hold, warden, escape, lockdown-ai, break)
///   ... -- --demo --crash-at 3                         force a sim crash after that many seconds (checks the crash bundle; exit code 3)
///   ... -- --crowd                                     render stress scene: 300 enemies, 2,000 projectiles, ground-effect edge rule
///   ... -- --bench [--bench-seconds 20] [--bench-warmup 5] [--bench-label x] [--bench-out file.md] [--bench-art]
///                                                      crowd scene with bots; writes a Markdown row + CSV, then quits.
///                                                      Engine args pick the GPU and size: --gpu-index 1 --resolution 1280x800
///   the backquote key (`) opens the debug console in play and demo sessions
/// Exit codes: 0 ok, 1 selftest failed, 2 bad content, 3 sim crash (bundle written).
/// </summary>
public partial class Main : Node3D
{
    private enum Mode { Menu, Joining, Playing, Demo, Replay, Crowd, Bench }
    private (float X, float Y)? _demoAim;
    private string[]? _aimSheet; // --aim-sheet [a,b] (Issue 23 A8): 4 players, Live vs Idle, at max zoom

    private readonly PlayerCommand[] _commands = new PlayerCommand[SimConstants.MaxPlayers];
    private ContentSet _content = null!;
    private Mode _mode;
    private RunSession? _session;
    private Ui.BreakScreen _breaks = null!;
    private int _demoPlayers = 1;
    private string[] _uiKeys = [];
    private string? _runId;
    private World? _replayWorld;
    private World? _crowdWorld;
    private string[] _loadout = [];
    private string[] _characters = []; // picks per slot (character select or --character)
    private string[] _starts = []; // each slot's chosen starting weapon ("" = the character's own); kept for retry and the same team
    private Ui.SelectScreen? _select;
    private Ui.MainMenu? _menu;
    private MenuScene? _menuScene; // the live 3D backdrop (presentation/menu-scene.json); null = flat background
    private bool _menuSceneTried;
    private IEnumerator<string>? _menuPrepare; // building the backdrop, a step a frame, behind the title
    private GS _settings = new();
    private bool _saveSettings = true, _applyVideo = true;
    private string[] _menuKeys = [];
    private int _fakePads;
    private string[] _selectKeys = [];
    private string? _cliCharacter;
    /// <summary>The team's difficulty (select's run setup, or --difficulty); null = the registry default. Kept for retry and the next select.</summary>
    private string? _difficulty;
    private string[] _consoleLines = [];
    private (double At, string Line)[] _consoleAt = [];
    private int _consoleAtNext;
    private string? _arenaId;
    private string? _waveId;
    private string? _bossId; // --boss <id> --phase n (N1 Issue 13)
    private int _bossPhase = 1;
    private bool _bossPhasePending;
    private CommandStream? _replayStream;
    private int _replayEnd;
    private WorldView _view = null!;
    private GodotInput _input = null!;
    private Label _hud = null!;
    private Label _objective = null!;
    private DebugOverlay _overlay = null!;
    private ConsoleView _console = null!;
    private Ui.WaveHud _panels = null!;
    private Ui.ResultsScreen _results = null!;
    private Ui.DisconnectOverlay _disconnect = null!;
    private Ui.PauseMenu _pause = null!;
    private Ui.BuildsPage? _pauseSheets; // Pause › BUILDS: every player's Breakdown
    /// <summary>This run's result is in the profile (once per run: the results path, an abandon or a window close; G04).</summary>
    private bool _runRecorded;
    /// <summary>The current play session's replay file stem (N1 Issue 2); null until its first save.</summary>
    private string? _replayStem;
    /// <summary>The run was abandoned from the pause menu: the sim stays held behind the results (pause-menu §7).</summary>
    private bool _abandoned;
    /// <summary>Auto-pause (pause-menu §5): a frame longer than this pauses (Deck suspend, a debugger, an OS hitch).</summary>
    private const double LongFrameSeconds = 0.5; // TBD (tech-architect): move to presentation data with the other client tunables
    /// <summary>The long-frame check arms only after this many steady frames in a run, so a load or RESTART never trips it (G05).</summary>
    private const int SteadyFramesToArm = 30;
    private int _steadyFrames;
    /// <summary>Agents: --fake-hitch &lt;s&gt; makes one frame at that time 2 s long; --fake-focus-out &lt;s&gt; sends a focus loss then.</summary>
    private double _fakeHitchAt = -1, _fakeFocusOutAt = -1;
    private string _autoPause = ""; // a reason waiting for the next frame (focus loss arrives as a notification)
    /// <summary>Agents: --pause-at &lt;seconds&gt;[:&lt;player&gt;[:abandon|restart|tips]] opens the pause menu then, as that player (default 1), optionally on a confirm card.</summary>
    private double _pauseAt = -1;
    private int _pauseAtSlot;
    private string _pauseAtCard = ""; // "abandon" / "restart": open that confirm card too (screenshots)
    private int _scriptedBreak = -1;
    private ulong _runSeed = 1;
    private bool _prevRestart;
    private BenchRecorder? _bench;
    private bool _benchArt;
    private string _benchLabel = "bench", _benchOut = "";
    private Rid _viewportRid;
    private double _simMs;
    private int _simSteps;
    private string[] _items = [];
    private double _accumulator, _elapsed;
    private string? _screenshotPath;
    private double _screenshotAt = 1.5;
    // Art review: --screenshot-series "2,2.2,2.4" saves <path>_00.png, _01.png, ... at those times (one run, many frames).
    private double[] _screenshotSeries = [];
    private int _seriesIndex;
    private bool _motionDemo;
    private bool _enemyDemo;
    /// <summary>Agents: --drop-slot &lt;n&gt; &lt;seconds&gt; unplugs player n's device at that time (fake pads never unplug).</summary>
    private int _dropSlot = -1;
    private double _dropAt;
    private bool _stopped;

    /// <summary>
    /// The whole launch, up to the first menu or scene. Each <c>yield</c> lets a frame draw (Main.Boot.cs), so keep long work
    /// between them short, or off this thread.
    /// </summary>
    private IEnumerable<string> Boot(string[] args)
    {
        // Content is read and checked on a worker, beside the models: neither holds a frame.
        string root = ContentPaths.ContentRoot(), cache = ContentPaths.UserDir("content-last-valid");
        bool release = !OS.IsDebugBuild();
        var loading = System.Threading.Tasks.Task.Run(() => ContentStartup.Load(root, cache, release));
        if (_loading != null) yield return "loading screen"; // on screen before anything on this thread takes long
        _ = Feedback.Prepare(); // the sounds too
        // Not without a window: a headless launch builds every model at once on this thread, and the headless renderer crashes
        // at random when worker threads create meshes at the same time (BUG-0017).
        if (DisplayServer.GetName() != "headless" && Array.IndexOf(args, "--selftest") < 0) PreloadModels();
        while (_loading != null && !loading.IsCompleted) { _loading.At(0.25f, "Reading content"); yield return "content"; }
        LoadResult load = loading.GetAwaiter().GetResult();
        foreach (ValidationIssue w in load.Report.Warnings) GD.Print(w.ToString());
        if (!load.Ok)
        {
            _stopped = true;
            ContentStartup.ShowErrors(this, load);
            yield break;
        }
        _content = load.Content!;
        if (!ContentStartup.CheckPresentation(this, _content)) { _stopped = true; yield break; } // N1 Issue 11: e.g. a typo'd field, a weapon with no model
        Ui.Ui.Content = _content;
        // Settings rows are data (presentation/settings.json, N1 Issue 20); load them before anything reads a setting.
        var settingsBook = Evolve.Ui.SettingsBook.Load(ContentPaths.ContentRoot());
        foreach (string e in settingsBook.Errors) GD.PrintErr(e);
        foreach (string w in settingsBook.Warnings) GD.Print(w);
        GS.Use(settingsBook);

        GD.Print($"Evolve Escape {BuildInfo.Version}"); // CI looks for this line
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            _stopped = true; // _Process runs only the frame checks (text fit, flash rules) after the synchronous part.
            OS.LowProcessorUsageModeSleepUsec = 0; // headless sleeps after every frame (7 ms, 16 on Windows): over 2,000 frames of waiting
            StartFrameChecks(Arg(args, "--probe-only") != null ? 0 : SelfTest()); // pictures of single screens skip the simulated part
            yield break;
        }

        string? replayPath = Arg(args, "--replay");
        _screenshotPath = Arg(args, "--screenshot");
        if (Arg(args, "--screenshot-at") is string at) _screenshotAt = double.Parse(at, CultureInfo.InvariantCulture);
        if (Arg(args, "--screenshot-series") is string series)
            _screenshotSeries = Array.ConvertAll(series.Split(','), v => double.Parse(v, CultureInfo.InvariantCulture));
        _motionDemo = Array.IndexOf(args, "--motion-demo") >= 0; // art review: every demo player runs MotionDemo's loop
        _enemyDemo = Array.IndexOf(args, "--enemy-demo") >= 0; // art review: P1 walks a slow circle; enemies come from --console spawn
        if (Arg(args, "--fake-hitch") is string fh) _fakeHitchAt = double.Parse(fh, CultureInfo.InvariantCulture);
        if (Arg(args, "--fake-focus-out") is string ff) _fakeFocusOutAt = double.Parse(ff, CultureInfo.InvariantCulture);
        if (Arg(args, "--pause-at") is string pa)
        {
            string[] parts = pa.Split(':');
            _pauseAt = double.Parse(parts[0], CultureInfo.InvariantCulture);
            _pauseAtSlot = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) - 1 : 0;
            _pauseAtCard = parts.Length > 2 ? parts[2] : "";
        }
        int dropI = Array.IndexOf(args, "--drop-slot");
        if (dropI >= 0 && dropI + 2 < args.Length)
        {
            _dropSlot = int.Parse(args[dropI + 1], CultureInfo.InvariantCulture) - 1;
            _dropAt = double.Parse(args[dropI + 2], CultureInfo.InvariantCulture);
        }

        LaunchMark("content");
        foreach (string step in WaitForModels(0.3f, 0.5f)) yield return step;
        LaunchMark("models read");
        var presentation = Presentation.Load(ContentPaths.ContentRoot());
        foreach (string step in StyleModels(presentation, 0.5f, 0.85f)) yield return step;
        LaunchMark("models built");
        _loading?.At(0.85f, "Setting up the lab");
        yield return "game view";
        _view = new WorldView(this, _content, presentation: presentation);
        LaunchMark("game view");
        Ui.Portraits.Init(this, _view.Presentation); // live 3D models in character select and the Lab (Q-123)
        Ui.BuildModels.Init(this, _view); // the 3-4P BUILD screen's body and weapon pictures (Q-195)
        if (Array.IndexOf(args, "--no-gait") >= 0) _view.GaitEnabled = false; // art review: the old motion, for before/after
        if (Array.IndexOf(args, "--no-creature") >= 0) _view.CreatureMotion = false; // art review: rigid enemies, for before/after
        if (Array.IndexOf(args, "--camera-enemy") >= 0) _view.CameraFollowEnemy = true; // art review: the camera follows the first enemy
        if (Arg(args, "--camera-pitch") is string cpitch) _view.CameraPitchOverride = float.Parse(cpitch, CultureInfo.InvariantCulture); // art review: side views
        if (Arg(args, "--camera-size") is string cs) _view.CameraSizeOverride = float.Parse(cs, CultureInfo.InvariantCulture); // art review shots
        if (Array.IndexOf(args, "--vfx-lineup") >= 0) // art review (M6 B5): "elements" (default) or "reactions"
        {
            _view.VfxLineup = true;
            if (Arg(args, "--vfx-lineup") is string page && !page.StartsWith("--", StringComparison.Ordinal)) _view.VfxLineupPage = page;
        }
        if (Arg(args, "--implant-kit") is string kitStrain) _view.ImplantKitOverride = kitStrain; // art review: every player wears that strain's kit
        // Feedback settings (Q-043 shake slider 0-1; mute for agents and quiet testing).
        _forceMute = Array.IndexOf(args, "--mute") >= 0;
        WorldView.DirtOff = Array.IndexOf(args, "--no-dirt") >= 0; // stage dirt (G10) off, to compare screenshots
        _input = new GodotInput { CursorDirectionForSlot = CursorDirection };
        _input.Router.AimDeadzone = _content.Combat.AimDeadzone;
        _loading?.At(0.95f, "Setting up the lab");
        yield return "interface";
        _hud = Hud.Create(this);
        _objective = Hud.CreateObjective(this);
        _hud.Position = new Vector2(64, 230); // dev text, below the P1 corner panel and its build strip
        _panels = new Ui.WaveHud(this, _view);
        _disconnect = new Ui.DisconnectOverlay(this);
        _pause = new Ui.PauseMenu(this) { Preview = AbandonPreview, RestartBlocked = RestartBlocked, TipsOn = TipsOn, SetTips = SetTips };
        _results = new Ui.ResultsScreen(this) { StatsOf = p => RunStats?.LivePlayer(p), DeviceOf = slot => _input.Router.DeviceInSlot(slot), IsConnected = slot => _mode != Mode.Playing || _input.Router.IsConnected(slot) }; // only joined play has controllers to lose
        // --ui-keyboard: show keyboard glyphs for P1 in the demo (agents' screenshots of the keyboard layout).
        bool kbGlyphs = Array.IndexOf(args, "--ui-keyboard") >= 0;
        _breaks = new Ui.BreakScreen(this) { DeviceOf = slot => kbGlyphs && slot == 0 ? Evolve.Core.Input.DeviceId.KeyboardMouse : _input.Router.DeviceInSlot(slot), TipsOn = slot => TipsOn(_input.Router.DeviceInSlot(slot)), Tips = TipTexts };
        LoadProfile();
        _menuKeys = Args(args, "--menu-keys");
        // Agents' runs never touch the player's saved settings, and screenshots/bench keep their own window size.
        _saveSettings = _menuKeys.Length == 0 || Arg(args, "--profile") != null;
        _applyVideo = _screenshotPath == null && Array.IndexOf(args, "--bench") < 0 && DisplayServer.GetName() != "headless";
        _shakeOverride = Arg(args, "--shake") is string sh ? float.Parse(sh, CultureInfo.InvariantCulture) : null;
        ApplySettings();
        _launchProbe = Array.IndexOf(args, "--launch-probe") >= 0; // N1 Issue 29: log the frames from launch to reveal
        _fakePads = Arg(args, "--fake-pads") is string fp ? Math.Clamp(int.Parse(fp, CultureInfo.InvariantCulture), 0, 4) : 0; // virtual joined pads (agents)
        _selectKeys = Args(args, "--select-keys"); // "1:right A": scripted select presses per player
        _uiKeys = Args(args, "--ui-keys"); // "1:RB Y": scripted break presses per player (agents' screenshots)
        if (Array.IndexOf(args, "--aim-sheet") is int asi and >= 0)
        {
            string? list = asi + 1 < args.Length && !args[asi + 1].StartsWith("--", StringComparison.Ordinal) ? args[asi + 1] : null;
            _aimSheet = list?.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Contains('/') ? x : "weapon/" + x).ToArray() ?? [];
            _demoPlayers = 4;
        }
        ParseTrailerArgs(args); // --trailer, --quit-at (marketing/trailer capture)
        InitPlaytest(args); // playtest tools: session log, notes, surveys, stats, tuning (docs/tech/playtest-tools.md)
        if (Arg(args, "--demo-players") is string dp) _demoPlayers = Math.Clamp(int.Parse(dp, CultureInfo.InvariantCulture), 1, 4);
        // "--demo-aim 0.6,0.8": every demo player holds the right stick that way (agents' screenshots of hand-aim looks).
        if (Arg(args, "--demo-aim") is string da && da.Split(',') is [string ax, string ay])
            _demoAim = (float.Parse(ax, CultureInfo.InvariantCulture), float.Parse(ay, CultureInfo.InvariantCulture));
        _overlay = new DebugOverlay(this, visible: Array.IndexOf(args, "--overlay") >= 0);
        _console = new ConsoleView(this, RunConsole);
        _viewportRid = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewportRid, true);
        _items = Args(args, "--item");
        _arenaId = Arg(args, "--arena");
        _waveId = Arg(args, "--wave");
        _runId = Arg(args, "--run"); // M2: a run of waves with breaks (run/test-3)
        if (_runId != null && !_content.HasRun(_runId))
        {
            GD.PrintErr($"unknown run '{_runId}'");
            _stopped = true;
            GetTree().Quit(2);
            yield break;
        }
        if (_waveId != null && !_content.HasWave(_waveId))
        {
            GD.PrintErr($"unknown wave '{_waveId}'");
            _stopped = true;
            GetTree().Quit(2);
            yield break;
        }
        _consoleLines = Args(args, "--console");
        _consoleAt = [.. Args(args, "--console-at").Select(a => a.Split(':', 2)).Where(a => a.Length == 2)
                        .Select(a => (double.Parse(a[0], CultureInfo.InvariantCulture), a[1])).OrderBy(a => a.Item1)];
        if (_arenaId != null && !_content.HasArena(_arenaId))
        {
            GD.PrintErr($"unknown arena '{_arenaId}'");
            _stopped = true;
            GetTree().Quit(2);
            yield break;
        }
        if (Arg(args, "--boss") is string bossArg) // N1 Issue 13: --boss <id> [--phase n]: the boss's own wave and arena, from phase n
        {
            _bossId = bossArg.Contains('/') ? bossArg : "enemy/" + bossArg;
            _bossPhase = Arg(args, "--phase") is string ph && int.TryParse(ph, NumberStyles.Integer, CultureInfo.InvariantCulture, out int phn) ? phn : 1;
            if (Evolve.Core.Runs.BossStart.Problem(_content, _bossId, _bossPhase) is string why)
            {
                GD.PrintErr($"--boss {bossArg} --phase {_bossPhase}: {why}");
                _stopped = true;
                GetTree().Quit(2);
                yield break;
            }
            WorldSetup bossSetup = Evolve.Core.Runs.BossStart.Setup(_content, _bossId);
            _waveId = bossSetup.Wave;
            _arenaId = bossSetup.Arena;
        }
        if (Args(args, "--character") is { Length: > 0 } characters)
        {
            foreach (string character in characters)
            {
                if (_content.HasCharacter(character)) continue;
                GD.PrintErr($"unknown character '{character}'");
                _stopped = true;
                GetTree().Quit(2);
                yield break;
            }
            // P1's character in the demo; repeat the flag for P2..P4 (art lineups). In joined play the first overrides P1's pick.
            _characters = characters;
            _cliCharacter = characters[0];
        }
        if (Arg(args, "--difficulty") is string difficulty) // M4 Issue 4: a difficulty for demo runs and select's starting value
        {
            if (_content.Difficulty(difficulty) == null)
            {
                GD.PrintErr($"unknown difficulty '{difficulty}'");
                _stopped = true;
                GetTree().Quit(2);
                yield break;
            }
            _difficulty = difficulty;
        }
        _loadout = Args(args, "--weapon"); // repeatable: P1's starting loadout, up to 4
        foreach (string weapon in _loadout)
        {
            if (_content.HasWeapon(weapon)) continue;
            GD.PrintErr($"unknown weapon '{weapon}'");
            _stopped = true;
            GetTree().Quit(2);
            yield break;
        }
        if (_loadout.Length > 4)
        {
            GD.PrintErr("at most 4 --weapon flags (4 weapon slots)");
            _stopped = true;
            GetTree().Quit(2);
            yield break;
        }

        StartWarmUp(args);
        LaunchMark("interface");
        if (StartScreenFlags(args)) { } // N1 Issue 21: --gallery ui, --screen <id>, --ui-matrix <dir>
        else if (replayPath != null) StartReplay(replayPath);
        else if (Array.IndexOf(args, "--bench") >= 0) StartBench(args);
        else if (Array.IndexOf(args, "--crowd") >= 0) StartCrowd();
        else if (Array.IndexOf(args, "--demo") >= 0) StartRun(_demoPlayers, Mode.Demo);
        else if (_bossId != null) _mode = Mode.Joining; // --boss without --demo: select, then the fight
        // Agents' select runs (--fake-pads, --select-keys, --fake-keyboard) go straight to select, unless --menu-keys drives the menu first.
        else if (Arg(args, "--scenario") is string scenario && LaunchScenarioFlag(scenario)) { }
        else if (Array.IndexOf(args, "--skip-menu") >= 0 || _menuKeys.Length == 0 && (_fakePads > 0 || _selectKeys.Length > 0 || Array.IndexOf(args, "--fake-keyboard") >= 0)) _mode = Mode.Joining;
        else OpenMenu(title: true);
        LaunchMark("menu scene");

        GD.Print($"Evolve | runtime {RuntimeInformation.FrameworkDescription} | {RenderingServer.GetVideoAdapterName()} | content {_content.Fingerprint} | {_mode}");
    }

    public override void _Process(double delta)
    {
        HitchLogFrame();
        if (StepBoot(delta)) return; // the launch, a step a frame (Main.Boot.cs)
        if (StepFrameChecks()) return;
        if (_stopped || _content == null) return;
        if (StepQaProbe(delta)) return; // --qa-probe: a check of the running game, then quit
        if (StepWarmUp(delta)) return; // BUG-0012: effects are drawn once before anything starts (behind the title, when that's what opens)
        _elapsed += delta;
        if (TrailerQuitDue()) return;
        long frameStart = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!PlaytestOverlayOpen) _console.Update(); // a backquote typed into a note never opens the console
        _input.KeyboardSuppressed = _console.IsOpen;
        Ui.Ui.WatchDevices(); // which button pictures to show where no player asked
        bool ptHold = UpdatePlaytest(delta); // a note, survey or tuning panel holds the game and takes the input
        _input.KeyboardSuppressed |= PlaytestOverlayOpen || _ptKeyRelease; // and the key that closed it must be released first
        // Menu sounds (M6 SFX, docs/audio/direction.md §2.7): any open menu, from any connected device, on real time.
        _view.Feedback.UiFrame(delta, MenuOpen(), _mode == Mode.Playing && _pause.IsOpen, _input.Devices, _input.KeyboardSuppressed);
        UpdateMusic(delta);

        if (_mode == Mode.Menu)
        {
            if (ptHold) { MaybeScreenshot(); return; }
            if (UpdateGallery(delta)) return;
            UpdateMenu(delta);
            MenuProbeFrame(delta);
            MaybeScreenshot();
            return;
        }
        if (_mode == Mode.Joining)
        {
            if (ptHold) { MaybeScreenshot(); return; }
            UpdateSelect(delta);
            // N1 Issue 29 (ui-ux §23.1): the launch frame draws select or the prep cover, never neither. A run that
            // launched this frame goes on to the break update below, which puts the cover up in this same frame.
            if (_mode != Mode.Playing)
            {
                UpdateHud();
                MaybeScreenshot();
                return;
            }
        }

        if (_mode == Mode.Playing) _input.Poll();
        if (_mode == Mode.Playing && _session?.World.Run == null && RunOver(out _) && RestartPressed())
        {
            SaveReplay(); // the finished scene's replay, as the results flow does
            _runSeed++;
            StartRun(_input.Router.JoinedCount, Mode.Playing); // a single-wave scene: same players, new seed
        }
        if (_dropSlot >= 0 && _elapsed >= _dropAt && _mode == Mode.Playing && _input.Router.DeviceInSlot(_dropSlot) is DeviceId dropped)
        {
            _input.Router.DeviceDisconnected(dropped);
            _dropSlot = -1;
        }
        // The disconnect pause (§19.5): the overlay holds the sim while a slot is dropped and through the resume countdown.
        bool held = _mode == Mode.Playing && _session != null
            && _disconnect.Update(delta, _input.Router, _input.Devices, _session.World.Run is not RunView pr || pr.Phase == RunPhase.Wave, _input.KeyboardSuppressed,
                                  _session.World, slot => { _session.Console($"leave {slot + 1}"); _input.Router.Release(slot); }); // M5 Issue 8: continue without
        // The pause menu (design/ui/pause-menu.md): any joined player's Start / Esc in a wave or the break. It waits under
        // the disconnect overlay; while it's up (and through its 1 s READY in waves) the sim, UI timers and presentation hold.
        bool pausing = false;
        if (_mode == Mode.Playing && _session != null)
        {
            World pw = _session.World;
            bool canPause = !_results.Visible && !RunOver(out _) && !ptHold;
            bool inWave = pw.Run is not RunView rv || rv.Phase == RunPhase.Wave;
            bool before = _pause.Holding;
            // Auto-pause (§5): focus loss (setting) and long frames (always). A long frame's time is dropped: the sim
            // doesn't step this frame, and the accumulator starts again from 0.
            if (_fakeHitchAt >= 0 && _elapsed >= _fakeHitchAt) { delta = 2.0; _fakeHitchAt = -1; GD.Print($"fake hitch: a 2 s frame at tick {pw.Tick}"); }
            if (_fakeFocusOutAt >= 0 && _elapsed >= _fakeFocusOutAt) { _fakeFocusOutAt = -1; _Notification((int)NotificationApplicationFocusOut); }
            bool longFrame = delta > LongFrameSeconds && _steadyFrames >= SteadyFramesToArm;
            _steadyFrames = delta > LongFrameSeconds ? 0 : _steadyFrames + 1;
            if (longFrame) { _autoPause = "resumed from sleep"; _accumulator = 0; }
            if (_autoPause.Length > 0)
            {
                if (canPause && !_pause.Holding && !held && !_input.Router.Paused) _pause.OpenBy(-1, null, _autoPause);
                else _pause.CancelCountdown(); // a hold or countdown on the confirm card cancels (G06)
                _autoPause = "";
            }
            if (_pauseAt >= 0 && _elapsed >= _pauseAt && canPause) { _pause.ProbeShow(pw, Math.Clamp(_pauseAtSlot, 0, SimConstants.MaxPlayers - 1), abandon: _pauseAtCard == "abandon", restart: _pauseAtCard == "restart", tipsOff: _pauseAtCard == "tips"); _pauseAt = -1; if (_pauseAtCard is "help" or "settings") _pause.ProbeSub(_pauseAtCard == "settings"); if (_pauseAtCard is "builds" or "wave") _pause.ProbeItem(_pauseAtCard); if (_pauseAtCard is "abandon-now" or "restart-now") { AbandonRun(_pauseAtCard == "restart-now"); return; } } // "-now": confirmed at once (agents, with --profile <scratch>)
            pausing = _pause.Update(delta, _input.Router, _input.KeyboardSuppressed, canPause, inWave, pw, held || _input.Router.Paused);
            if (pausing != before) GD.Print(pausing ? $"pause: game held at tick {pw.Tick}" : $"pause: resumed at tick {pw.Tick}");
            switch (_pause.Take())
            {
                case Ui.PauseAction.Abandon: AbandonRun(restart: false); return;
                case Ui.PauseAction.Restart: // Issue 29: the new run's prep cover goes up this frame (the old arena never shows)
                    AbandonRun(restart: true);
                    if (_mode != Mode.Playing || _session == null || _results.Visible) return;
                    break;
                case Ui.PauseAction.Leave: // M5 Issue 8: recorded like any sim command; their pad becomes free
                    if (_session.Console($"leave {_pause.LeaveSlot + 1}").Ok) _input.Router.Release(_pause.LeaveSlot);
                    break;
                case Ui.PauseAction.Builds:
                    _pauseSheets ??= new Ui.BuildsPage(this) { DeviceOf = slot => _input.Router.DeviceInSlot(slot), IsConnected = slot => _mode == Mode.Demo || _input.Router.IsConnected(slot) };
                    _pauseSheets.Show(pw);
                    foreach (string keys in _uiKeys) // agents' screenshots: --pause-at 4:1:builds --ui-keys "1:RB"
                        if (keys.IndexOf(':') is int ka and > 0 && int.TryParse(keys[..ka], out int ks) && ks is >= 1 and <= 4) _pauseSheets.Script(ks - 1, keys[(ka + 1)..]);
                    break;
                case Ui.PauseAction.Note: OpenNote(_pause.ActingSlot, _input.Router.DeviceInSlot(Math.Max(0, _pause.ActingSlot)), fromPause: true); break;
                case Ui.PauseAction.Help: EnsureMenu().OpenPage(settings: false, pw.Setup.PlayerCount); break;
                case Ui.PauseAction.Settings: EnsureMenu().OpenPage(settings: true, pw.Setup.PlayerCount); break;
            }
            if (_pause.SubPage && _pauseSheets is { Visible: true } && !(held || _input.Router.Paused))
            {
                int r = _pauseSheets.Update(pw, delta, MenuButtonsFor);
                if (r != 0) _pause.SubPageClosed(resume: r == 2, inWave);
            }
            // Pause › HELP / SETTINGS: the main menu's page, driven by the joined players (free pads do nothing).
            if (_pause.SubPage && _menu is { Visible: true } && !(held || _input.Router.Paused))
            {
                var joined = Enumerable.Range(0, SimConstants.MaxPlayers)
                    .Where(s => _input.Router.DeviceInSlot(s) != null && _input.Router.IsConnected(s))
                    .Select(s => _input.Router.DeviceInSlot(s)!.Value).ToList();
                Ui.MenuAction sub = _menu.Update(delta, joined, _input.KeyboardSuppressed);
                if (sub is Ui.MenuAction.Back or Ui.MenuAction.Resume)
                {
                    _menu.Close();
                    _pause.SubPageClosed(resume: sub == Ui.MenuAction.Resume, inWave);
                }
            }
        }
        if (_mode == Mode.Playing) NoteClosedCheck(_session?.World is World nw && InWavePhase(nw));
        bool uiPaused = _mode == Mode.Playing && (_input.Router.Paused || pausing || ptHold); // a disconnect, menu pause or playtest card freezes the UI's timers too (§12.4, §15.4)
        double uiDelta = uiPaused ? 0 : delta;
        if (_results.Visible)
        {
            // A playtest survey over results: suppressed (not just empty), so the A that answers its last question can't press a results button.
            Ui.ResultsAction chosen = _results.Update(uiDelta, ptHold ? _ => new Ui.MenuButtons { Suppressed = true } : uiPaused ? _ => default : MenuButtonsFor);
            if (_mode == Mode.Playing) switch (chosen)
            {
                case Ui.ResultsAction.SameTeam: BackToSelect(sameTeam: true); return;
                case Ui.ResultsAction.Retry: Retry(); break; // Issue 29: on into this frame's break update (prep cover, no old arena)
                case Ui.ResultsAction.MainMenu: BackToMenu(); return;
            }
        }
        bool paused = _mode == Mode.Playing && (_input.Router.Paused || held || pausing || _abandoned || ptHold);
        if (_mode == Mode.Playing) _recorder.OnFrame(delta, paused);
        if (paused) _input.BlockHeldActions(); // fire / dash held through a pause are ignored until released (pause-menu §4, G08)
        _view.Feedback.Paused = paused; // game sounds hold where they are

        World? world = _session?.World ?? _replayWorld ?? _crowdWorld;
        if (world == null) return;
        if (!paused)
        {
            long allocSim0 = GC.GetAllocatedBytesForCurrentThread();
            _accumulator = Math.Min(_accumulator + delta, 0.25);
            _simMs = 0;
            _simSteps = 0;
            while (_accumulator >= SimConstants.TickSeconds)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                if (!StepOnce()) break;
                _simMs += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                _simSteps++;
                _accumulator -= SimConstants.TickSeconds;
            }
            if (_bench?.Recording == true) _bench.AllocSim += GC.GetAllocatedBytesForCurrentThread() - allocSim0;
        }

        long r0 = System.Diagnostics.Stopwatch.GetTimestamp(), allocView0 = GC.GetAllocatedBytesForCurrentThread();
        _view.Render(world, (float)(_accumulator / SimConstants.TickSeconds), paused ? 0f : (float)delta); // presentation freezes with the sim (pause-menu §4)
        double uploadMs = System.Diagnostics.Stopwatch.GetElapsedTime(r0).TotalMilliseconds;
        long allocUi0 = GC.GetAllocatedBytesForCurrentThread();
        if (_bench?.Recording == true) _bench.AllocView += allocUi0 - allocView0;
        _overlay.Update(world);
        _panels.Update(world, uiDelta);
        if (_session?.World is World lw && lw.Run is RunView lr) // results say where someone left (the sim keeps only that they did)
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (_results.LeftAt[p].Length == 0 && lw.HasLeft(p)) _results.LeftAt[p] = Ui.ObjectiveHud.SlotLabel(lw, lr.WaveIndex);
        if (_session?.World is World rw && rw.Run != null && !_results.Visible && _panels.Objectives.RunEndShown(rw))
        {
            _results.BossName = _panels.Objectives.BossName;
            _results.Open(rw);
            RecordRunInProfile(_session);
            PlaytestRunEnded();
            ScriptResults();
        }
        UpdateBreak(uiDelta, uiPaused);
        UpdateHud();
        bool breakOpen = _breaks.Visible; // the break panels replace the corner HUD (ui-ux §5.1)
        _hud.Visible = !breakOpen;
        _objective.Visible = false; // drawn by the HUD now (window-centred, scaled)
        _panels.Objective = _objective.Text;
        _panels.ObjectiveProgress = -1f; // waves draw their own block (ui-ux §11)
        _panels.Visible = !breakOpen && !_results.Visible && !_noHud;
        if (_noHud) _hud.Visible = false;
        LaunchProbe(world);
        while (_session != null && _consoleAtNext < _consoleAt.Length && _elapsed >= _consoleAt[_consoleAtNext].At) // --console-at
        {
            string line = _consoleAt[_consoleAtNext++].Line;
            GD.Print($"console@{_elapsed:0.00}> {line}: {_session.Console(line).Output.Split('\n')[0]}");
        }
        MaybeScreenshot();

        _firstUse?.Frame(this, _elapsed, delta * 1000.0); // --trace-first-use (BUG-0012)
        BenchOverdrawFrame();
        if (_bench != null)
        {
            if (_bench.Recording) _bench.AllocUi += GC.GetAllocatedBytesForCurrentThread() - allocUi0;
            Viewport rvp = GetViewport();
            _bench.RenderInfo((long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
                (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
                (long)rvp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.DrawCallsInFrame),
                (long)rvp.GetRenderInfo(Viewport.RenderInfoType.Shadow, Viewport.RenderInfo.DrawCallsInFrame),
                (long)rvp.GetRenderInfo(Viewport.RenderInfoType.Canvas, Viewport.RenderInfo.DrawCallsInFrame),
                (long)rvp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.ObjectsInFrame));
            // Renderer timings are for the previous frame; fine for averages.
            double processMs = System.Diagnostics.Stopwatch.GetElapsedTime(frameStart).TotalMilliseconds;
            _bench.Record(delta, processMs, uploadMs, _simMs, _simSteps,
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewportRid), RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewportRid),
                world.Enemies.Length, world.Projectiles.Length);
            if (_bench.Done) FinishBench();
        }
    }

    private Music? _music;

    /// <summary>The music follows the run on screen (docs/audio/direction.md): menus, select and benches have none.</summary>
    private void UpdateMusic(double delta)
    {
        _music ??= new Music(this);
        World? w = _mode is Mode.Playing or Mode.Demo ? _session?.World : _mode == Mode.Replay ? _replayWorld : null;
        (string? biome, string? state) = w == null ? default : Music.Where(w);
        bool paused = _view.Feedback.Paused;
        _music.Frame(biome, state, paused, duck: w != null && !paused && _view.Feedback.MustHear(w.Tick), delta);
    }

    private readonly FirstUse? _firstUse = Array.IndexOf(OS.GetCmdlineUserArgs(), "--trace-first-use") >= 0 ? new FirstUse() : null;

    private string _profilePath = "";
    private readonly System.Collections.Generic.HashSet<string> _seenTypes = new(StringComparer.Ordinal);
    private Evolve.Core.Profile.ProfileData _profile = new();
    private string[] _profileNotices = [];
    private bool _profileReadOnly; // the file is from a newer build: never written (M4 Issue 3)

    /// <summary>The player profile (recipe discovery, Issue 13): IDs only; removed content is skipped with a notice.</summary>
    private void LoadProfile()
    {
        // --profile <file>: a scratch profile for agents (saves go there, never to the player's own).
        _profilePath = Arg(OS.GetCmdlineUserArgs(), "--profile") ?? Path.Combine(ContentPaths.UserDir("profile"), "profile.json");
        var loaded = Evolve.Core.Profile.ProfileStore.Load(_profilePath, _content);
        _profile = loaded.Profile;
        _profileReadOnly = loaded.ReadOnly;
        _settings = new GS(_profile.Settings);
        _profileNotices = [.. loaded.Notices];
        if (File.Exists(_profilePath)) GD.Print("profile: " + Evolve.Core.Profile.ProfileStore.Describe(_profile));
        foreach (string notice in loaded.Notices) GD.Print("profile: " + notice);
        _breaks.Discovered.UnionWith(Evolve.Core.Profile.ProfileStore.Installed(_profile.DiscoveredRecipes, _content)); // dormant ones stay in _profile (Q-102)
        _seenTypes.UnionWith(_profile.SeenWaveTypes);
        _seenHints.UnionWith(_profile.SeenHints); // once per profile: seen before this session = never again
        _panels.Objectives.SeenBefore = _seenTypes.Contains;
        _panels.Objectives.MarkSeen = id =>
        {
            if (!_seenTypes.Add(id)) return;
            _profile = _profile with { SeenWaveTypes = [.. _seenTypes.OrderBy(x => x, StringComparer.Ordinal)] };
            if (_mode != Mode.Demo && _scenario == null) SaveProfile(); // Q-107: scenarios don't count
        };
    }

    private Evolve.Ui.HintBook? _hintBook;
    private readonly bool _noHints = Array.IndexOf(OS.GetCmdlineUserArgs(), "--no-hints") >= 0;

    /// <summary>--no-hud: no corner panels, objective or HUD text in play (N1 Issue 22: the arena backdrop capture under the HUD mock-ups).</summary>
    private readonly bool _noHud = Array.IndexOf(OS.GetCmdlineUserArgs(), "--no-hud") >= 0;
    private readonly System.Collections.Generic.HashSet<string> _seenHints = new(StringComparer.Ordinal);
    private readonly System.Collections.Generic.HashSet<(int, string)> _hintShown = [];

    /// <summary>
    /// Contextual hints (Q-168 (b), N1 Issue 24 H1, interactions.md §16.7): the first time a weapon a player holds applies
    /// an element status, that player's panel shows the element's line from <c>presentation/hints.json</c>. Per player,
    /// once per profile (other players in the same session still get theirs), never pausing. <c>--no-hints</c> turns
    /// them off (the greyscale test is judged without hints); scenarios and the demo don't mark the profile.
    /// </summary>
    private void WatchHints(World w)
    {
        _hintBook ??= Evolve.Ui.HintBook.Load(ContentPaths.ContentRoot());
        if (_hintBook.For("trigger/first-element") is not Evolve.Ui.HintDef h || _seenHints.Contains(h.Id) || _noHints) return;
        foreach (SimEvent e in w.Events)
        {
            if (e.Type != SimEventType.StatusAdded || e.Owner < 0 || e.Weapon < 0 || e.Flags < 0 || e.Flags >= _content.Statuses.Count) continue;
            if (_content.Statuses[e.Flags].Element is not string tag || _content.ElementForTag(tag) is not ElementDef el) continue;
            if (!_hintShown.Add((e.Owner, h.Id))) continue;
            var fields = Evolve.Ui.HintBook.ElementFields(el);
            fields["glyph"] = ""; // drawn as the element's icon beside the text
            _panels.ShowHint(e.Owner, tag, Evolve.Ui.HintBook.Format(h.Text, fields).Trim(), h.Seconds);
            GD.Print($"hint: {h.Id} for P{e.Owner + 1} ({el.Id})");
            if (_mode != Mode.Demo && _scenario == null)
            {
                _profile = _profile with { SeenHints = [.. _profile.SeenHints.Union([h.Id], StringComparer.Ordinal).Order(StringComparer.Ordinal)] };
                SaveProfile();
            }
        }
    }

    /// <summary>Write the profile, unless it's read-only (a newer build's file, which is never overwritten).</summary>
    private bool SaveProfile()
    {
        if (_profileReadOnly || _profilePath == "") return false;
        if (Evolve.Core.Profile.ProfileStore.Save(_profilePath, _profile, BuildInfo.Version)) return true;
        GD.Print("profile: not saved (the file is from a newer version of the game)");
        return false;
    }

    /// <summary>
    /// M4 Issue 3: a finished run updates the profile once, when its results open (ProfileRules). Scenario and debug
    /// runs change nothing (Q-107 (a)); the demo never saves.
    /// </summary>
    private void RecordRunInProfile(RunSession? s, bool abandoned = false)
    {
        if (s == null || _runRecorded) return;
        _runRecorded = true;
        var result = s.BuildRunResult() with { Scenario = _scenario != null || _mode == Mode.Demo, Abandoned = abandoned };
        var applied = Evolve.Core.Profile.ProfileRules.Apply(_profile, result, DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), _content);
        int before = _profile.ResearchData;
        bool saved = true;
        if (!ReferenceEquals(applied.Profile, _profile) && _mode != Mode.Demo) // the demo never saves
        {
            _profile = applied.Profile;
            saved = SaveProfile();
        }
        _results.Research = new Ui.ResearchView(applied, before, _profile.ResearchData, saved, _profileReadOnly,
            _profileReadOnly ? null : Evolve.Core.Profile.LabRules.Next(_content, _profile)); // M4 Issue 7: the "Next:" goal
    }

    /// <summary>A fusion discovers its recipe for good (presentation-only meta, saved at once).</summary>
    private void NoteDiscoveries(World w)
    {
        foreach (SimEvent e in w.Events)
        {
            if (e.Type != SimEventType.Fused) continue;
            if (Evolve.Core.Runs.RecipeHints.MadeBy(_content, _content.WeaponList[e.EntityId].Id) is not RecipeDef r || !_breaks.Discovered.Add(r.Id)) continue;
            if (_mode == Mode.Demo || _scenario != null) continue; // Q-107: scenarios don't count (and the codex reads the profile)
            _profile = _profile with { DiscoveredRecipes = [.. _profile.DiscoveredRecipes.Union(_breaks.Discovered).Distinct().OrderBy(x => x, StringComparer.Ordinal)] }; // keeps dormant IDs
            SaveProfile();
        }
    }

    /// <summary>Break panels (M2): joined players act through the session; the scripted demo readies up like a bot.</summary>
    private void UpdateBreak(double delta, bool paused = false)
    {
        if (_session == null) return;
        bool scripted = _uiKeys.Length > 0;
        if (_mode == Mode.Demo && !scripted && _session.World.Run?.BreakTicks > 4 * SimConstants.TickRate) BotBreak.Act(_session); // 4 s so screenshots see the panel
        if (_session.World.InBreak && _session.World.Run is RunView sr && sr.WaveIndex != _scriptedBreak)
        {
            _scriptedBreak = sr.WaveIndex;
            foreach (string keys in _uiKeys) // "<player>:<keys>", once per break
                if (keys.IndexOf(':') is int at && at > 0 && int.TryParse(keys[..at], out int who) && who is >= 1 and <= 4) _breaks.Script(who - 1, keys[(at + 1)..]);
        }
        // Paused: the break's edges are suppressed, so a button held through the pause (the B / Start that closed it)
        // must be released before it counts (pause-menu §4, G07); running holds cancel.
        _breaks.Update(_session.World, delta, paused ? _ => new Ui.MenuButtons { Suppressed = true } : MenuButtonsFor,
                       c => _view.Feedback.Act(_session.World, c, a => ActAndLog(a))); // each action with its sound (M6 SFX), logged for playtests
    }

    /// <summary>A menu has focus (its button presses click): the title and select, the break, results, pause and its pages.</summary>
    private bool MenuOpen() =>
        _mode is Mode.Menu or Mode.Joining || (_mode == Mode.Playing && (_breaks.Visible || _results.Visible || _pause.IsOpen || _menu is { Visible: true }));

    /// <summary>Held menu buttons for a slot's device (none in the scripted demo or for an empty slot).</summary>
    private Ui.MenuButtons MenuButtonsFor(int slot) =>
        _mode != Mode.Demo && _input.Router.DeviceInSlot(slot) is Evolve.Core.Input.DeviceId d ? Ui.MenuButtons.Read(d, _input.KeyboardSuppressed) : default;

    /// <summary>Solo (and for now co-op): the run ends when everyone is out or the wave is over.</summary>
    private bool RunOver(out string why)
    {
        why = "";
        if (_session == null) return false;
        World w = _session.World;
        bool anyUp = false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) anyUp |= w.IsActive(p) && !w.IsOut(p);
        if (w.Run is RunView run)
            why = run.Phase switch
            {
                RunPhase.Won => $"RUN COMPLETE: {run.WaveCount} waves cleared",
                RunPhase.Lost => $"RUN OVER on wave {run.WaveIndex + 1}: {w.Wave?.Text}",
                _ => "",
            };
        else if (!anyUp) why = "RUN OVER: everyone is out";
        else if (w.Wave is WaveView wave && wave.Status != Evolve.Core.Encounters.ObjectiveStatus.Running)
            why = wave.Status == Evolve.Core.Encounters.ObjectiveStatus.Success ? "WAVE CLEARED" : $"WAVE FAILED: {wave.Text}";
        return why != "";
    }

    /// <summary>A or Start on any pad, or Enter (edge-triggered).</summary>
    private bool RestartPressed()
    {
        bool down = !_input.KeyboardSuppressed && Input.IsPhysicalKeyPressed(Key.Enter); // Enter in the console isn't a restart
        foreach (int pad in Input.GetConnectedJoypads())
            down |= Input.IsJoyButtonPressed(pad, JoyButton.A) || Input.IsJoyButtonPressed(pad, JoyButton.Start);
        bool pressed = down && !_prevRestart;
        _prevRestart = down;
        return pressed;
    }

    private DebugResult RunConsole(string line)
    {
        // Profile lines (research add, unlock, lock; meta-unlocks.md §4): they change the profile, not the sim, so they
        // aren't in the replay; they apply from the next run and mark this one as a debug run.
        if (Evolve.Core.Profile.ProfileConsole.Execute(_content, _profile, line) is var (ok, next, output))
        {
            if (!ok) return new DebugResult(false, output);
            if (_profileReadOnly) return new DebugResult(false, "the profile is read-only (a newer version's save)");
            _profile = next;
            _session?.MarkTainted();
            SaveProfile();
            return new DebugResult(true, output);
        }
        if (_session == null) return new DebugResult(false, "the console needs a play session (join, or --demo); replays and the crowd scene have none");
        DebugResult result = _session.Console(line);
        _recorder.NoteConsole(line, result.Ok);
        return line.Trim() == "help" && result.Ok ? result with { Output = result.Output + "\nprofile (not recorded in replays):\n" + Evolve.Core.Profile.ProfileConsole.Usage } : result;
    }

    /// <summary>Bench mode (M0 Issue 13): the crowd scene with bots in every slot, recorded after a warm-up.</summary>
    private void StartBench(string[] args)
    {
        double seconds = Arg(args, "--bench-seconds") is string s ? double.Parse(s, CultureInfo.InvariantCulture) : 20;
        double warmup = Arg(args, "--bench-warmup") is string w ? double.Parse(w, CultureInfo.InvariantCulture) : 5;
        _benchLabel = Arg(args, "--bench-label") ?? "bench";
        _benchOut = Arg(args, "--bench-out") ?? Path.Combine(
            OS.HasFeature("editor") || !OS.HasFeature("template") ? ProjectSettings.GlobalizePath("res://../build/bench") : ContentPaths.UserDir("bench"),
            "bench.md");
        _bench = new BenchRecorder(warmup, seconds);
        _benchOverdraw = Array.IndexOf(args, "--bench-overdraw") >= 0; // M6 step 7: sample the overdraw view while recording
        _benchArt = Array.IndexOf(args, "--bench-art") >= 0; // Bulwarks + Brutes: the first models on screen (Issue 24)
        // M6 B5 lock (style guide §16): VFX-heavy loadouts + the client-side VFX load; "base", "powercut" or "boss".
        if (Arg(args, "--bench-vfx") is string vfx && !vfx.StartsWith("--", StringComparison.Ordinal)) _view.BenchVfx = vfx;
        try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.High; } catch (Exception) { } // fewer scheduler stalls from other apps in the numbers
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // measure the real frame cost
        Engine.MaxFps = 0;
        if (Arg(args, "--bench-run") is string scene && !scene.StartsWith("--", StringComparison.Ordinal)) StartBenchRun(scene); // M6 step 7: a real 4P run scene
        else StartCrowd();
        _mode = Mode.Bench;
        GD.Print($"BENCH {_benchLabel}: warm-up {warmup}s, recording {seconds}s on {RenderingServer.GetVideoAdapterName()}");
    }

    private void FinishBench()
    {
        Vector2I size = DisplayServer.WindowGetSize();
        string adapter = RenderingServer.GetVideoAdapterName();
        string row = _bench!.SummaryRow(_benchLabel, adapter, $"{size.X}x{size.Y}", shadows: true);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_benchOut))!);
        bool fresh = !File.Exists(_benchOut);
        File.AppendAllText(_benchOut, (fresh ? BenchRecorder.Header + "\n" : "") + row + "\n");
        string csv = Path.ChangeExtension(_benchOut, null) + "-" + _benchLabel + ".csv";
        _bench.WriteCsv(csv);
        GD.Print(BenchRecorder.Header);
        GD.Print(row);
        GD.Print("BENCH GC: " + _bench.GcSummary());
        GD.Print("BENCH RENDER: " + _bench.RenderInfoSummary());
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--bench-census") >= 0) GD.Print(_view.NodeCensus());
        if (_benchOverdraw) GD.Print(OverdrawSummary());
        GD.Print($"bench report: {_benchOut} (+ {csv})");
        _stopped = true;
        GetTree().Quit(0);
    }

    /// <summary>
    /// Title-less join + character select on one screen (ui-ux §6): free devices join with A / Enter, the run starts by
    /// itself after the countdown once everyone joined is ready (Q-090). The player count locks there (Q-053).
    /// </summary>
    private void UpdateSelect(double delta)
    {
        if (_select == null)
        {
            _input.ManualJoin = true;
            _select = new Ui.SelectScreen(this, _content, _input.Router, SelectProfile, OpenSteps) { Seen = id => MarkSeen([id]), TipsOn = TipsOn, SetTips = SetTips, StartOn = _scenario?.Launch.Character };
            if (_scenario?.Launch.Difficulty is string sd) _select.State.SetDifficulty(sd); // a scenario presets it
            else if ((_difficulty ?? FirstStep) is string step) _select.State.SetDifficulty(step); // the last used (§20.2), else the highest open step
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--fake-keyboard") >= 0) _select.Join(Evolve.Core.Input.DeviceId.KeyboardMouse);
            for (int i = 0; i < _fakePads; i++) _select.Join(Evolve.Core.Input.DeviceId.Pad(90 + i));
            foreach (DeviceId d in _joinOnSelect) _select.Join(d); // joining resets its edges: the PLAY press is swallowed
            _joinOnSelect.Clear();
            _select.Banner = ScenarioBanner;
            foreach (string keys in _selectKeys)
                if (keys.IndexOf(':') is int at && at > 0 && int.TryParse(keys[..at], out int who) && who is >= 1 and <= 4) _select.Script(who - 1, keys[(at + 1)..]);
        }
        _input.Poll(); // hotplug only (ManualJoin)
        _select.KeyboardSuppressed = _input.KeyboardSuppressed;
        if (!_select.Update(delta, _input.Devices))
        {
            if (!_select.MainMenuChosen) return;
            _select.Close(); // run setup › Main menu (hold A): everyone joined leaves
            _select = null;
            _input.Router.EndRun(); // frees every slot
            _input.ManualJoin = false;
            EndScenario();
            OpenMenu();
            return;
        }
        _characters = _select.State.Picks;
        _difficulty = _select.State.DifficultyId;
        _starts = _select.State.StartPicks;
        if (_cliCharacter != null) (_characters[0], _starts[0]) = (_cliCharacter, "");
        _select.Close();
        _select = null;
        _input.ManualJoin = false;
        _input.Router.Start();
        StartRun(_input.Router.JoinedCount, Mode.Playing);
    }

    /// <summary>The ladder counts (Q-230) unless a playtest scenario, <c>--run</c>, <c>--wave</c> or <c>--arena</c> already says what is played.</summary>
    private bool OnLadder => _scenario == null && _runId == null && _waveId == null && _arenaId == null;

    /// <summary>The steps this profile may play; null = all of them (scenarios and test flags).</summary>
    private string[]? OpenSteps => OnLadder ? Evolve.Core.Profile.LadderRules.Open(_content, _profile, _settings.On(GS.OpenAllSteps)) : null;

    /// <summary>Where a profile starts: the highest step it has earned.</summary>
    private string? FirstStep => OnLadder ? Evolve.Core.Profile.LadderRules.Start(_content, _profile) : null;

    private void StartRun(int players, Mode mode)
    {
        _steadyFrames = 0;
        _autoPause = "";
        _runRecorded = false;
        _replayStem = null; // a new session gets its own replay file
        _abandoned = false;
        _results.Abandoned = false;
        Array.Fill(_results.LeftAt, "");
        _mode = mode;
        bool picked = _characters.Length > 0;
        DefaultsDef defaults = _content.Defaults; // presentation/defaults.json (N1 Issue 10)
        WorldSetup setup = DemoScenes.CrawlerRing(_content) with
        {
            Seed = _scenario?.Launch.Seed ?? _runSeed, // a fixed-seed scenario plays the same spawns and shops every time
            PlayerCount = players,
            // With characters, each starts with its own weapons, or the one picked at select (--weapon still overrides P1's loadout).
            PlayerWeapons = picked ? mode == Mode.Playing ? _starts : [] : Enumerable.Repeat(defaults.Weapon, players).ToArray(),
            // --character sets P1 (repeat it for P2..P4); extra demo players reuse the last one (joined play has a pick per player).
            PlayerCharacters = picked ? Enumerable.Range(0, players).Select(i => _characters[Math.Min(i, _characters.Length - 1)]).ToArray() : [],
            PlayerLoadouts = [_loadout], // --weapon <id> (repeatable) sets P1's loadout
            PlayerItems = [_items], // --item <id> (repeatable) gives P1 items for testing
            Difficulty = _difficulty, // the team's pick (select's run setup); null = the default
            // M4 Issue 6: the profile's unlock snapshot, fixed for the run and recorded in the replay.
            Available = _scenario?.Launch.AllUnlocked == true ? null : Evolve.Core.Profile.UnlockRules.Available(_content, _profile.Unlocks, OnLadder ? _difficulty : null), // null = everything; a step closes systems (Q-230)
        };
        // Joined play: the default run (Biome 1) unless --run, --wave or --arena picks a scene. Demo stays the fixed crawler ring
        // unless --wave or --arena is given.
        if (mode == Mode.Playing && _runId == null && _waveId == null && _arenaId == null) setup = setup with { Arena = null, Enemies = [], Wave = null, Run = (_difficulty != null ? _content.Difficulty(_difficulty)?.Run : null) ?? defaults.Run };
        else if (_runId != null)
            setup = setup with { Arena = _arenaId, Enemies = [], Wave = null, Run = _runId }; // the run's arena unless --arena
        else if (mode == Mode.Playing || _waveId != null)
            setup = setup with { Arena = _arenaId ?? defaults.Arena, Enemies = [], Wave = _waveId ?? defaults.Wave };
        else if (_arenaId != null)
            setup = setup with { Arena = _arenaId };
        if (mode == Mode.Demo && _aimSheet != null) setup = AimSheet.Setup(_content, setup, _aimSheet);
        if (mode == Mode.Demo && (_motionDemo || _enemyDemo) && _waveId == null) setup = setup with { Enemies = [] }; // motion review: no crowd in the way
        if (mode == Mode.Demo && _motionDemo) _view.ReviewOut = p => _session != null && MotionDemo.IsOut(_session.World.Tick, p);
        ContentSet runContent = mode == Mode.Playing ? RunContent() : _content; // playtest tuning (start-of-run patches)
        if (mode != Mode.Playing) _runPatches = [];
        _session = new RunSession(runContent, setup, SessionOptions());
        _bossPhasePending = _bossId != null && _bossPhase > 1; // every (re)start of a --boss session enters the phase again
        _panels.Objectives.Reset(); // a new run's HUD starts clean (no banner or results from the last one)
        if (mode == Mode.Demo) _session.Console("god on"); // scripted demo for screenshots: P1 must not die
        _scenarioFailed = null;
        foreach (string line in _consoleLines) // --console "<line>" (repeatable): set up a scene for agents
        {
            Evolve.Core.Debug.DebugResult result = _session.Console(line);
            GD.Print($"console> {line}: {result.Output.Split('\n')[0]}");
            if (!result.Ok && _scenario != null) { _scenarioFailed = line; break; }
        }
        if (_scenarioFailed != null)
        {
            // §18.10: a scenario whose setup fails starts plainly instead (the HUD line says which line failed).
            _session = new RunSession(runContent, setup, SessionOptions());
            GD.PrintErr($"playtest scenario {_scenario!.Id}: '{_scenarioFailed}' failed; starting plainly");
        }
        BeginPlaytestRun();
    }

    /// <summary>
    /// Results → select (ui-ux §15.1): "Same team again" re-joins the same devices in slot order with their last
    /// characters hovered, not ready; the main menu returns to an empty select. The finished run's replay is saved first.
    /// </summary>
    private void BackToSelect(bool sameTeam)
    {
        // Only connected controllers re-join (a pad that died at results would block the launch, §15.4).
        var devices = Enumerable.Range(0, SimConstants.MaxPlayers)
            .Where(s => _input.Router.DeviceInSlot(s) != null && _input.Router.IsConnected(s))
            .Select(s => _input.Router.DeviceInSlot(s)!.Value).ToList();
        string[] last = _characters, starts = _starts;
        EndSession();
        _mode = Mode.Joining;
        _input.ManualJoin = true;
        _select = new Ui.SelectScreen(this, _content, _input.Router, SelectProfile, OpenSteps) { Banner = ScenarioBanner, Seen = id => MarkSeen([id]), TipsOn = TipsOn, SetTips = SetTips }; // same team keeps the scenario
        if (_difficulty != null) _select.State.SetDifficulty(_difficulty); // and the difficulty (last used)
        if (!sameTeam) return;
        for (int i = 0; i < devices.Count; i++)
        {
            int slot = _select.Join(devices[i]);
            if (slot < 0 || i >= last.Length) continue;
            _select.ShowCharacter(slot, last[i]);
            if (i < starts.Length && starts[i].Length > 0) _select.State.SetStart(slot, starts[i]);
        }
    }

    /// <summary>
    /// Results › Retry (ui-ux §19.3): the same slots, devices, characters and scenario, a new seed, straight into the run
    /// (no select). The finished run's replay is saved first.
    /// </summary>
    private void Retry(bool keepSeed = false)
    {
        var devices = Enumerable.Range(0, SimConstants.MaxPlayers)
            .Where(s => _input.Router.DeviceInSlot(s) != null)
            .Select(s => _input.Router.DeviceInSlot(s)!.Value).ToList();
        EndSession(); // frees every slot (and bumps the seed)
        if (keepSeed) _runSeed--; // a playtest scenario restarts on its own seed (pause-menu §7, G09)
        foreach (DeviceId d in devices) _input.Router.TryJoin(d);
        _input.ManualJoin = false;
        _input.Router.Start();
        StartRun(_input.Router.JoinedCount, Mode.Playing);
    }

    /// <summary>The finished run's replay is saved, its screens close, and every slot frees.</summary>
    private void EndSession()
    {
        if (_pause.SubPage) _menu?.Close(); // a pause page never outlives its run
        _pauseSheets?.Hide();
        _disconnect.Hide();
        _pause.Hide();
        SaveReplay();
        SaveMet();
        _results.Close();
        _breaks.Close(); // a run left from its shop: the panels go with it
        _session = null;
        _panels.Visible = false;
        _panels.Update(null, 0);
        _panels.Objectives.Reset();
        _input.Router.EndRun();
        _runSeed++;
        _scriptedBreak = -1;
    }

    /// <summary>
    /// Pause › ABANDON or RESTART confirmed (pause-menu §6–§7): the run is recorded as abandoned (no outcome bonus, no
    /// floor, nothing without a finished fight), its replay saved with an end marker. Abandon opens results as "RUN
    /// ABANDONED" (Q-132) with the sim held behind it; restart goes straight into a new run with the same team.
    /// </summary>
    private void AbandonRun(bool restart)
    {
        if (_session == null) return;
        World w = _session.World;
        _pause.Hide();
        _abandoned = true;
        GD.Print($"pause: run {(restart ? "restarted" : "abandoned")} at tick {w.Tick}");
        if (w.Run == null) { if (restart) Retry(); else BackToMenu(); return; } // a single-wave scene: nothing to record
        if (restart)
        {
            RecordRunInProfile(_session, abandoned: true);
            Retry(keepSeed: _scenario != null);
            return;
        }
        _results.Abandoned = true;
        _results.BossName = _panels.Objectives.BossName;
        _results.Open(w);
        RecordRunInProfile(_session, abandoned: true);
        ScriptResults();
    }

    /// <summary><c>--results-keys "&lt;player&gt;:&lt;keys&gt;"</c>: scripted presses on the results screen (agents' screenshots and checks).</summary>
    private void ScriptResults()
    {
        foreach (string keys in Args(OS.GetCmdlineUserArgs(), "--results-keys"))
            if (keys.IndexOf(':') is int at && at > 0 && int.TryParse(keys[..at], out int who) && who is >= 1 and <= 4) _results.Script(who - 1, keys[(at + 1)..]);
    }

    /// <summary>Every played session: where its crash bundle goes and the build it names (0.2 Issue 2); <c>--crash-at</c> forces a crash.</summary>
    private RunSessionOptions SessionOptions() => new()
    {
        CrashDirectory = ContentPaths.UserDir("crashes"),
        Build = BuildInfo.Version,
        Tuning = _runPatches,
        BeforeStep = Arg(OS.GetCmdlineUserArgs(), "--crash-at") is string at && double.Parse(at, System.Globalization.CultureInfo.InvariantCulture) * SimConstants.TickRate is double tick
            ? t => { if (t >= tick) throw new InvalidOperationException("forced by --crash-at"); }
            : null,
    };

    /// <summary>The confirm card's research line (pause-menu §6): the profile rules on this run as if abandoned now.</summary>
    private (string Headline, string Breakdown, bool Scored) AbandonPreview()
    {
        if (_session == null) return ("", "", false);
        var result = _session.BuildRunResult() with { Scenario = _scenario != null || _mode == Mode.Demo, Abandoned = true };
        var applied = Evolve.Core.Profile.ProfileRules.Apply(_profile, result, "preview", _content); // pure: nothing is saved
        if (applied.NoResearch is string why && applied.Research == 0) return (why, "", false);
        return ($"Research data +{applied.Research}", string.Join(" · ", applied.Lines.Select(l => $"{l.Label} {l.Amount:+0;-0;0}")), true);
    }

    /// <summary>RESTART needs every slot's controller (as results › RETRY, ui-ux §19.3).</summary>
    private string? RestartBlocked()
    {
        for (int s = 0; s < SimConstants.MaxPlayers; s++)
            if (_input.Router.DeviceInSlot(s) != null && !_input.Router.IsConnected(s)) return $"P{s + 1} is disconnected";
        return null;
    }

    /// <summary>Results › Main menu (ui-ux §15.3, §18.1): the run ends and the main menu opens on PLAY.</summary>
    private void BackToMenu()
    {
        EndSession();
        _input.ManualJoin = false;
        EndScenario();
        OpenMenu();
    }

    // ------------------------------------------------------------------ main menu and settings (ui-ux §18)

    private bool _forceMute, _settingsDirty;
    private float? _shakeOverride;
    private readonly System.Collections.Generic.List<DeviceId> _joinOnSelect = [];
    private Evolve.Core.Menus.PlaytestScenarioDef? _scenario;
    private (string? Run, string? Wave, string? Arena, string[] Console) _cliScene;

    private static string MenuFile(string name) => Path.Combine(ContentPaths.ContentRoot(), "base", "presentation", name);

    private void OpenMenu(bool title = false)
    {
        _mode = Mode.Menu;
        Ui.Ui.Content = _content; // a tuned run's content stays with that run
        EnsureMenu();
        if (_menuPrepare == null) _menuScene?.Show(); // the first time, StepMenuScene builds it behind the title
        _menu!.SceneBehind = () => _menuScene is { Visible: true } || _loading is { HasPicture: true } && MenuSceneComing; // the live scene, or its picture
        _menu.SceneComing = () => MenuSceneComing;
        _menu.SceneProgress = () => MenuSceneProgress;
        if (title) _menu!.OpenTitle();
        else _menu!.Open();
        foreach (string keys in _menuKeys) _menu.Script(keys);
        _menuKeys = []; // once per launch
    }

    /// <summary>The main menu, built once (also for the pause menu's HELP / SETTINGS in runs that skipped it).</summary>
    private Ui.MainMenu EnsureMenu()
    {
        if (_menu == null)
        {
            _cliScene = (_runId, _waveId, _arenaId, _consoleLines); // a playtest scenario replaces these, then restores them
            _menu = new Ui.MainMenu(this, _settings)
            {
                Changed = OnSettingChanged,
                LeftSettings = SaveSettings,
                FitsScreen = FitsScreen,
                BuildLine = $"v{BuildInfo.Version} · content {_content.Fingerprint[..Math.Min(8, _content.Fingerprint.Length)]}",
                Unavailable = s => s.Unavailable(_content),
                PtKnobs = _tuningDoc.Expand(_content),
                PtPrefs = _prefs,
                PtPrefsChanged = SavePrefs,
                PtFolder = _recorder.Root,
            };
            try
            {
                _menu.Topics = Evolve.Core.Menus.HelpBook.Build(Evolve.Core.Menus.HelpDoc.Load(MenuFile("help.json")), _content);
                _menu.Playtest = Evolve.Core.Menus.PlaytestDoc.Load(MenuFile("playtest.json"));
            }
            catch (Exception e) when (e is System.Text.Json.JsonException or IOException)
            {
                GD.PrintErr($"menu data: {e.Message}"); // help/playtest fall back to a "missing" page; the menu still works
            }
            _menu.Notices.AddRange(_profileNotices); // shown once, on the first home visit (§18.7)
            _menu.Lab = new Ui.LabHost // M4 Issue 7: the Lab spends the live profile's research; every purchase saves at once
            {
                Content = _content,
                Profile = () => _profile,
                ReadOnly = () => _profileReadOnly,
                Buy = LabBuy,
                Seen = MarkSeen,
            };
            _menu.Codex = NewCodex(_content, () => _profile);
        }
        return _menu;
    }

    /// <summary>
    /// The Lab's atomic purchase (ui-ux §20.5, QA G10): deduct + unlock + save as one step; the new profile is swapped in
    /// only after the save succeeded, so a failed save spends nothing. Scripted menu runs without --profile never write
    /// the player's own file (the purchase stays in memory); --profile-save-fails is the fault hook (TP-m4-39).
    /// </summary>
    private Evolve.Core.Profile.BuyResult LabBuy(string id)
    {
        bool failSaves = Array.IndexOf(OS.GetCmdlineUserArgs(), "--profile-save-fails") >= 0;
        var r = Evolve.Core.Profile.LabRules.Purchase(_content, _profile, id, next =>
        {
            if (failSaves || _profilePath == "") return false;
            if (!_saveSettings) { GD.Print("lab: purchase kept in memory (scripted run without --profile)"); return true; }
            return Evolve.Core.Profile.ProfileStore.Save(_profilePath, next, BuildInfo.Version);
        }, _profileReadOnly);
        if (r.Ok) _profile = r.Profile;
        GD.Print($"lab: {id}: {(r.Ok ? "unlocked and saved" : r.Reason)}");
        return r;
    }

    /// <summary>NEW seen in the Lab or select (§20.1): cleared in the profile and saved.</summary>
    private void MarkSeen(System.Collections.Generic.IEnumerable<string> ids)
    {
        var next = Evolve.Core.Profile.LabRules.MarkSeen(_profile, ids);
        if (ReferenceEquals(next, _profile)) return;
        _profile = next;
        if (_saveSettings && _scenario == null) SaveProfile();
    }

    private void UpdateMenu(double delta)
    {
        // Hotplug only: nobody joins in the menu. Without ManualJoin, Poll joined whoever pressed A / Enter here into the
        // router, and select then skipped that device as "already joined" while its own state never had it (playtest 2026-11-13).
        _input.ManualJoin = true;
        _input.Poll();
        // --fake-pads with --menu-keys: virtual pads show as connected devices (agents' 1–4 pad screenshots of the menu and Lab).
        var devices = _fakePads > 0 ? _input.Devices.Concat(Enumerable.Range(0, _fakePads).Select(i => DeviceId.Pad(90 + i))).ToList() : _input.Devices.ToList();
        StepMenuScene();
        StepStill();
        _menuScene?.Update(delta);
        Ui.MenuAction action = _menu!.Update(delta, devices, _input.KeyboardSuppressed);
        if (action is Ui.MenuAction.Play or Ui.MenuAction.Playtest)
        {
            _menu.Close();
            _menuScene?.Hide();
            if (_loading != null) _loading.Behind = 0f; // still loading: the picture belongs to the menu
            // The title's device joins as P1 (Q-104); the device that confirmed joins next if it's a different one (Q-105).
            _joinOnSelect.Clear();
            foreach (DeviceId? d in new[] { _menu.TitleDevice, _menu.ActedBy })
                if (d is DeviceId id && _input.Devices.Contains(id) && !_joinOnSelect.Contains(id)) _joinOnSelect.Add(id);
            if (action == Ui.MenuAction.Playtest && _menu.ChosenScenario is { } s) StartScenario(s);
            _mode = Mode.Joining; // UpdateSelect builds the select screen next frame
        }
        else if (action == Ui.MenuAction.Quit)
        {
            SaveSettings();
            _stopped = true;
            GetTree().Quit(0);
        }
    }

    /// <summary>A playtest scenario (ui-ux §18.10): select as usual, then the run starts with its setup and console lines.</summary>
    private void StartScenario(Evolve.Core.Menus.PlaytestScenarioDef s)
    {
        _scenario = s;
        _profileSnapshot = ([.. _breaks.Discovered], [.. _seenTypes]); // Q-107 (a): restored when the scenario ends
        _runId = s.Launch.Run;
        _waveId = s.Launch.Wave;
        _arenaId = s.Launch.Arena;
        _consoleLines = s.StartLines;
        PlaytestScenarioStart(s); // tuning, and a blind A/B variant (adds its console lines)
        GD.Print($"playtest scenario: {s.Id}");
    }

    private void EndScenario()
    {
        if (_scenario == null) return;
        _scenario = null;
        PlaytestScenarioEnd();
        _breaks.Discovered.Clear();
        _breaks.Discovered.UnionWith(_profileSnapshot.Recipes);
        _seenTypes.Clear();
        _seenTypes.UnionWith(_profileSnapshot.Seen);
        (_runId, _waveId, _arenaId, _consoleLines) = _cliScene;
    }

    private string? _scenarioFailed;

    /// <summary>The profile select reads: an "all unlocks" playtest scenario sees every character (nothing is saved).</summary>
    private Evolve.Core.Profile.ProfileData SelectProfile => _scenario?.Launch.AllUnlocked == true
        ? _profile with { Unlocks = [.. _profile.Unlocks.Union(_content.CharacterList.Select(c => c.Id))] }
        : _profile;
    private (string[] Recipes, string[] Seen) _profileSnapshot = ([], []);

    private string? ScenarioBanner => _scenario == null ? null
        : $"SCENARIO · {_scenario.Title}" + (_scenarioFailed != null ? $"  (setup line '{_scenarioFailed}' failed: started plainly)" : "");

    /// <summary>Break tips per device (build legibility round 3): on unless this device turned them off at select.</summary>
    private bool TipsOn(Evolve.Core.Input.DeviceId? d) => _settings.TipsFor(Ui.Ui.DeviceKey(d));

    private void SetTips(Evolve.Core.Input.DeviceId? d, bool on)
    {
        _settings.SetTips(Ui.Ui.DeviceKey(d), on);
        GD.Print($"tips: {Ui.Ui.DeviceKey(d)} {(on ? "on" : "off")}");
        _settingsDirty = true;
        SaveSettings();
    }

    private System.Collections.Generic.IReadOnlyDictionary<string, string>? _tipTexts;
    private System.Collections.Generic.IReadOnlyDictionary<string, string> TipTexts => _tipTexts ??= Evolve.Core.Menus.HelpDoc.Load(MenuFile("help.json")).Tips;

    private void OnSettingChanged(string key)
    {
        ApplySettings(key == "" ? null : key);
        _settingsDirty = true; // saved on leaving Settings, on quit and on window close (§18.5)
    }

    private void SaveSettings()
    {
        if (!_settingsDirty || !_saveSettings || _profilePath == "") return;
        _settingsDirty = false;
        RememberWindowMode();
        _profile = _profile with { Settings = _settings.ToDictionary() };
        if (SaveProfile()) GD.Print("settings saved");
    }

    /// <summary>F11 / Alt+Enter toggles fullscreen anywhere and writes the setting (§18.5).</summary>
    public override void _Input(InputEvent e)
    {
        if (_stopped || _boot != null || _content == null || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode != Key.F11 && !(k.AltPressed && k.PhysicalKeycode is Key.Enter or Key.KpEnter)) return;
        _settings.Set(GS.Fullscreen, _settings.On(GS.Fullscreen) ? "false" : "true");
        OnSettingChanged(GS.Fullscreen);
        SaveSettings();
        GetViewport().SetInputAsHandled();
    }

    private bool FitsScreen(string size)
    {
        if (GS.ParseResolution(size) is not (int w, int h)) return false;
        if (DisplayServer.GetName() == "headless") return true;
        Vector2I usable = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen()).Size;
        return w <= usable.X && h <= usable.Y;
    }

    /// <summary>Apply one setting (or all, at start-up) to the engine and the HUD. CLI flags (--mute, --shake) win for the session.</summary>
    private void ApplySettings(string? key = null)
    {
        bool All(string k) => key == null || key == k;
        GS s = _settings;
        if (All(GS.Master) || All(GS.Mute))
        {
            float v = s.Fraction(GS.Master);
            bool muted = _forceMute || s.On(GS.Mute) || v <= 0f;
            AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Math.Max(v, 0.0001f)));
            AudioServer.SetBusMute(0, muted);
            _view.Feedback.Muted = muted; // also skips picking voices
        }
        if (All(GS.Effects)) AudioBuses.SetVolume(AudioBuses.Effects, s.Fraction(GS.Effects));
        if (All(GS.Interface)) AudioBuses.SetVolume(AudioBuses.Interface, s.Fraction(GS.Interface));
        if (All(GS.Music)) AudioBuses.SetVolume(AudioBuses.Music, s.Fraction(GS.Music));
        if (All(GS.Shake)) _view.Feedback.ShakeSetting = _shakeOverride ?? s.Fraction(GS.Shake);
        // M4 Issue 9 (ui-ux §20.7): global comfort settings, read by every screen and effect; text size applies live.
        if (All(GS.FlashReduction)) A11y.FlashReduction = s.On(GS.FlashReduction);
        if (All(GS.ReducedMotion)) A11y.ReducedMotion = s.On(GS.ReducedMotion);
        if (All(GS.TextScale)) Ui.Ui.TextScale = int.Parse(s.Get(GS.TextScale), CultureInfo.InvariantCulture) / 100f;
        if (All(GS.BuildStrip)) _panels.BuildStrip = s.Get(GS.BuildStrip) == "on";
        if (All(GS.BossHp)) _panels.Objectives.BossHpPercent = s.On(GS.BossHp);
        if (_applyVideo && (All(GS.Fullscreen) || All(GS.WindowSize))) ApplyVideo();
    }

    private void ApplyVideo()
    {
        if (_settings.On(GS.Fullscreen))
        {
            if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Fullscreen) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen); // borderless at the screen's own resolution
            return;
        }
        if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Windowed) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        if (GS.ParseResolution(_settings.Get(GS.WindowSize)) is not (int w, int h)) return;
        // Never bigger than the screen's usable area (a saved 1440p window on a 1080p screen would hang off it).
        Rect2I usable = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
        var size = new Vector2I(Math.Min(w, usable.Size.X), Math.Min(h, usable.Size.Y));
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(usable.Position + (usable.Size - size) / 2);
    }

    /// <summary>One sim tick in the current mode. Returns false when there is nothing more to step.</summary>
    private bool StepOnce()
    {
        if (_session != null)
        {
            if (_mode == Mode.Bench) BenchRunStep(_session.World); // M6 step 7: a real-run bench scene (bots in every slot)
            else if (_mode == Mode.Demo && _motionDemo) MotionDemo.Fill(_session.World.Tick, _commands);
            else if (_mode == Mode.Demo && _enemyDemo) MotionDemo.FillCircle(_session.World.Tick, _commands);
            else if (_mode == Mode.Demo && _aimSheet != null) AimSheet.Fill(_session.World, _commands);
            else if (_mode == Mode.Demo && _trailer) TrailerStep(_session.World); // --trailer: bots in every slot
            else if (_mode == Mode.Demo) SkeletonInput.Fill(_session.World.Tick, _commands);
            if (_mode == Mode.Demo && (_aimSheet != null || _trailer)) { } // their own input, no device gather
            else if (_mode == Mode.Demo && _demoAim is (float dax, float day))
                for (int i = 0; i < _commands.Length; i++) _commands[i] = _commands[i] with { AimX = dax, AimY = day };
            else _input.Gather(_commands);
            try
            {
                _session.Step(_commands);
                _view.OnStep(_session.World);
                NoteDiscoveries(_session.World);
                NoteMet(_session.World);
                WatchHints(_session.World);
                if (_bossPhasePending && Evolve.Core.Runs.BossStart.TryEnterPhase(_session, _bossPhase)) // --boss <id> --phase n (N1 Issue 13): once the boss is in
                {
                    _bossPhasePending = false;
                    GD.Print($"boss: {_bossId} in phase {_session.World.BossBar?.Phase + 1} at tick {_session.World.Tick}");
                }
                PlaytestAfterStep(_session.World);
            }
            catch (SimCrashException crash)
            {
                GD.PrintErr($"SIM CRASH in {BuildInfo.Version} at tick {crash.Tick}: {crash.InnerException?.Message}\ncrash bundle: {crash.BundlePath}");
                _stopped = true;
                GetTree().Quit(3);
                return false;
            }
            return true;
        }

        if (_crowdWorld != null)
        {
            CrowdScene.TopUp(_crowdWorld, brutes: _benchArt ? CrowdScene.ArtBrutes : 0);
            if (_bench != null) BotInput.Fill(_crowdWorld, _commands); // bench: bots in every slot
            _crowdWorld.Step(_commands); // crowd: idle commands, the four players stand still and fire
            _view.OnStep(_crowdWorld);
            return true;
        }

        if (_replayWorld == null || _replayStream == null || _replayWorld.Tick >= _replayEnd) return false;
        _replayStream.Step(_replayWorld, _commands); // includes recorded console commands
        _view.OnStep(_replayWorld);
        if (_replayWorld.Tick == _replayEnd) GD.Print($"replay finished at tick {_replayEnd}");
        return true;
    }

    /// <summary>Render stress scene (M0 Issue 10): no replay, no input; also shows one friendly and one hostile ground effect.</summary>
    private void StartCrowd()
    {
        _mode = Mode.Crowd;
        WorldSetup setup = _benchArt ? CrowdScene.ArtSetup(_content) : CrowdScene.Setup(_content);
        // §16: each player with 4 VFX-heavy weapons (2 auras, 1 beam, 1 spray): bench builds 1 and 2 (defaults.json), alternating.
        string[][] builds = _content.Defaults.Bench.Builds;
        if (_view.BenchVfx != null && builds.Length > 0) setup = setup with { PlayerLoadouts = [.. Enumerable.Range(0, 4).Select(p => builds[p % Math.Min(2, builds.Length)])] };
        _crowdWorld = new World(_content, setup);
        _view.AddGroundEffect(-3.2f, -3.2f, 2.4f, hostile: false, new Color("#9BE03A"));
        _view.AddGroundEffect(3.2f, -3.2f, 2.4f, hostile: true, Colors.White);
    }

    private void StartReplay(string path)
    {
        _mode = Mode.Replay;
        ReplayData replay = ReplayFile.Load(path);
        ContentSet rc = _content;
        if (replay.Tuning.Count > 0) // a tuned playtest run: play it back on the same numbers
        {
            LoadResult tuned = ContentLoader.Load(ContentPaths.ContentRoot(), null, replay.Tuning);
            if (tuned.Ok) rc = tuned.Content!;
            else GD.PrintErr($"replay tuning failed to load:\n{tuned.Report}");
            GD.Print($"replay tuning: {string.Join("; ", replay.Tuning)}");
        }
        GD.Print(ReplayVerifier.Verify(rc, replay, BuildInfo.Version).ToString());
        _replayWorld = new World(rc, replay.Setup);
        _replayStream = new CommandStream(replay);
        _replayEnd = replay.EndTick;
    }

    /// <summary>Direction from a slot's player to the mouse cursor on the ground plane, in sim coordinates.</summary>
    private (float X, float Y)? CursorDirection(int slot)
    {
        if (_session == null || !_session.World.IsActive(slot)) return null;
        Vector2 mouse = GetViewport().GetMousePosition();
        Camera3D cam = _view.Camera;
        Vector3 origin = cam.ProjectRayOrigin(mouse), dir = cam.ProjectRayNormal(mouse);
        if (Math.Abs(dir.Y) < 1e-4f) return null;
        float t = -origin.Y / dir.Y;
        float gx = origin.X + dir.X * t, gy = -(origin.Z + dir.Z * t);
        var (px, py) = _session.World.Position(slot);
        float dx = gx - px, dy = gy - py, d = MathF.Sqrt(dx * dx + dy * dy);
        return d < 0.5f ? null : (dx / d, dy / d);
    }

    private void UpdateHud()
    {
        var sb = new StringBuilder();
        SlotRouter r = _input?.Router ?? new SlotRouter();
        switch (_mode)
        {
            case Mode.Joining: // the select screen draws everything
                break;
            case Mode.Playing:
                if (_scenario != null) sb.AppendLine(ScenarioBanner);
                if (_session?.World is World tw && TunedHudLine(tw, _runPatches) is string tl) sb.AppendLine(tl);
                break;
            case Mode.Demo:
                if (!_trailer) sb.AppendLine("DEMO (scripted input)");
                break;
            case Mode.Bench:
                sb.AppendLine($"BENCH {_benchLabel}  {(_bench!.Recording ? "recording" : "warming up")}  {_bench.Elapsed:0.0}s  enemies {(_session?.World ?? _crowdWorld)?.Enemies.Length}  projectiles {(_session?.World ?? _crowdWorld)?.Projectiles.Length}");
                break;
            case Mode.Crowd:
                sb.AppendLine($"CROWD  enemies {_crowdWorld?.Enemies.Length}  projectiles {_crowdWorld?.Projectiles.Length}  {Engine.GetFramesPerSecond()} fps");
                sb.AppendLine("ground effects: friendly (left, soft edge)  hostile (right, hard edge + dark rim)");
                break;
            case Mode.Replay:
                sb.AppendLine($"REPLAY tick {_replayWorld?.Tick}/{_replayEnd}");
                break;
        }
        _objective.Text = ""; // waves draw the objective block (ui-ux §11); scenes without a wave show nothing
        if (_mode == Mode.Playing && _session?.World.Run == null && RunOver(out string why)) sb.Insert(0, why + "  (A / Enter: restart)\n");
        _hud.Text = sb.ToString().Replace("\r\n", "\n"); // Godot treats '\r' as a line break too
    }

    private void MaybeScreenshot()
    {
        if (_screenshotPath != null && _seriesIndex < _screenshotSeries.Length)
        {
            if (_elapsed < _screenshotSeries[_seriesIndex]) return;
            string framePath = $"{System.IO.Path.ChangeExtension(_screenshotPath, null)}_{_seriesIndex:00}.png";
            Error frameErr = GetViewport().GetTexture().GetImage().SavePng(framePath);
            GD.Print($"screenshot {(frameErr == Error.Ok ? "saved" : "FAILED " + frameErr)}: {framePath} at {_elapsed:0.000} tick {_session?.World.Tick}");
            for (int p = 0; p < SimConstants.MaxPlayers; p++) // review sheets crop each player from these
                if (_view.PlayerScreen(p) is Vector2 at) GD.Print(FormattableString.Invariant($"frame {_seriesIndex} player {p} screen {at.X:0} {at.Y:0}"));
            if (_session != null && _session.World.Enemies.Length > 0) // enemy review (--enemy-demo) crops the first enemy
                GD.Print(FormattableString.Invariant($"frame {_seriesIndex} enemy screen {_view.WorldScreen(_session.World.Enemies[0].X, _session.World.Enemies[0].Y).X:0} {_view.WorldScreen(_session.World.Enemies[0].X, _session.World.Enemies[0].Y).Y:0}"));
            if (++_seriesIndex < _screenshotSeries.Length) return;
            _screenshotPath = null;
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--quit") >= 0) { _stopped = true; GetTree().Quit(0); }
            return;
        }
        if (_screenshotPath == null || _elapsed < _screenshotAt) return;
        if (_mode == Mode.Menu && (MenuSceneComing || _menuScene is { Visible: true, Shown: < 1f })) return; // the picture waits for the backdrop
        if (_menuScene is { Visible: true }) GD.Print(_menuScene.Cost());
        Error err = GetViewport().GetTexture().GetImage().SavePng(_screenshotPath);
        GD.Print($"screenshot {(err == Error.Ok ? "saved" : "FAILED " + err)}: {_screenshotPath}");
        _screenshotPath = null;
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--quit") >= 0) // agents: one screenshot, then exit
        {
            _stopped = true;
            GetTree().Quit(0);
        }
    }

    /// <summary>
    /// Window close / Alt+F4 / Steam "Exit" mid-run counts as abandoning (pause-menu §8); after the run ended it records
    /// the real outcome, once (G04). Only a real close request: scripted <c>--quit</c> runs and the self-test never write
    /// a run into the profile.
    /// </summary>
    public override void _Notification(int what)
    {
        if (_boot != null) return; // still launching: nothing to pause or save
        if (what == NotificationApplicationFocusOut && _settings.On(GS.PauseOnFocusLoss)) _autoPause = "window lost focus"; // also the Steam overlay today
        if (what != NotificationWMCloseRequest) return;
        if (_mode == Mode.Playing && _session?.World is World ew && ew.Run != null && !_runRecorded)
        {
            _abandoned = ew.RunOutcome == RunOutcome.Running;
            RecordRunInProfile(_session, _abandoned);
        }
    }

    public override void _ExitTree()
    {
        if (_boot != null) return;
        SaveReplay();
        _recorder?.Close(); // the run in progress, the log and the reports
        SaveSettings(); // Alt+F4 / window close / Steam "Exit" (§18.7): only if something changed
    }

    private bool _launchProbe;
    private int _launchProbeFrames, _launchProbeBad;
    private World? _launchProbeWorld;

    /// <summary>
    /// N1 Issue 29 frame-order probe (<c>--launch-probe</c>, ui-ux §23.5): from a run's launch frame until its reveal,
    /// every frame must have the opaque prep cover up while the sim is in the prep break, and the corner HUD hidden.
    /// Prints one line per frame and a PASS/FAIL summary per launch (Retry and Restart count as launches too).
    /// </summary>
    private void LaunchProbe(World world)
    {
        if (!_launchProbe || _mode != Mode.Playing || world.Run == null) return;
        if (!ReferenceEquals(world, _launchProbeWorld)) { _launchProbeWorld = world; _launchProbeFrames = 0; _launchProbeBad = 0; }
        if (_launchProbeFrames < 0) return; // this launch is done
        bool prep = world.InBreak && world.IsPrepBreak;
        float cover = _breaks.CoverAlpha;
        bool bad = prep && (cover < 1f || _panels.Visible || _hud.Visible);
        if (bad) _launchProbeBad++;
        GD.Print($"launch-probe frame {_launchProbeFrames} tick {world.Tick}: prep={prep} cover={cover:0.00} break={_breaks.Visible} hud={_panels.Visible}{(bad ? "  BAD: the stage or HUD can show before the picks" : "")}");
        _launchProbeFrames++;
        if (!prep && cover <= 0f)
        {
            GD.Print($"{(_launchProbeBad == 0 ? "PASS" : "FAIL")}  launch order: {_launchProbeFrames} frame(s) from launch to reveal, {_launchProbeBad} bad");
            _launchProbeFrames = -1;
        }
    }

    /// <summary>
    /// N1 Issue 2: every joined play session keeps its own dated replay plus a run summary (never overwritten by a later
    /// session; the Replays-kept setting drops the oldest). Demo and replay views only refresh <c>last.replay.json</c>.
    /// </summary>
    private void SaveReplay()
    {
        // Never stops what comes after it: leaving the results screen, or saving the settings on the way out.
        try { WriteReplay(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PrintErr($"replay not saved: {e.Message}"); }
    }

    private void WriteReplay()
    {
        if (_session == null) return;
        _recorder?.EndRun(_abandoned ? "abandoned" : _session.World.RunOutcome.ToString().ToLowerInvariant()); // kept as run-NN in the session folder
        string dir = ContentPaths.UserDir("replays");
        string note = $"client {_mode} session" + (_abandoned ? " · ended: abandoned" : "");
        if (_mode != Mode.Playing)
        {
            string last = Path.Combine(dir, ReplayArchive.LastFile);
            ReplayFile.Save(last, _session.BuildReplay(note));
            GD.Print($"replay saved ({_session.World.Tick} ticks): {last}");
            return;
        }
        _replayStem ??= ReplayArchive.FreeStem(dir, ReplayArchive.Stamp(DateTime.Now));
        string path = ReplayArchive.Save(dir, _replayStem, _session, DateTime.UtcNow, _settings.ReplayKeep, _scenario?.Id, _abandoned, note);
        GD.Print($"replay saved ({_session.World.Tick} ticks): {path} (+ summary)");
    }

    /// <summary>Headless engine smoke test: content loads in Godot's runtime, the scene plays out, and its replay verifies.</summary>
    private int SelfTest()
    {
        ContentSet content = _content;
        GD.Print($"SELFTEST runtime: {RuntimeInformation.FrameworkDescription} | content {content.Fingerprint}");
        WorldSetup setup = DemoScenes.CrawlerRing(content);
        var session = new RunSession(content, setup);
        session.Console("god on"); // checks content and replays, not survival
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int kills = 0;
        for (int t = 0; t < 20 * SimConstants.TickRate; t++)
        {
            SkeletonInput.Fill(session.World.Tick, commands);
            session.Step(commands);
            foreach (SimEvent e in session.World.Events)
                if (e.Type == SimEventType.Kill && e.Owner == 0) kills++;
        }
        ReplayVerifyResult verify = ReplayVerifier.Verify(content, session.BuildReplay());

        bool killsOk = kills == setup.Enemies.Length;
        GD.Print($"{(killsOk ? "PASS" : "FAIL")}  content round-trip: P1 killed {kills}/{setup.Enemies.Length} crawlers");
        GD.Print($"{(verify.Ok ? "PASS" : "FAIL")}  {verify}");
        bool renderOk = SelfTestRender(content);
        renderOk &= SelfTestMenuScene(content);
        ulong lap60 = _menuLap;
        renderOk &= SelfTestMenuScene(content, 1.0 / 37.0);
        bool sameLap = lap60 == _menuLap;
        renderOk &= sameLap;
        GD.Print($"{(sameLap ? "PASS" : "FAIL")}  menu scene: the same lap at 60 and 37 fps (state {lap60:X16} and {_menuLap:X16})");
        bool motion = A11y.ReducedMotion;
        A11y.ReducedMotion = true; // a still camera makes a different fight: it has to loop too
        renderOk &= SelfTestMenuScene(content);
        A11y.ReducedMotion = motion;
        renderOk &= SelfTestRigs(content);

        // Presentation data (Issue 24): a missing model falls back to greybox with a warning, never an error.
        var pres = new Presentation();
        pres.Add(new PresentationEntry { Id = "enemy/brute", Model = "res://art/missing/brute.glb" });
        bool fallbackOk = pres.MeshFor("enemy/brute") == null && pres.MeshFor("enemy/brute") == null && pres.Warnings.Count == 1;
        GD.Print($"{(fallbackOk ? "PASS" : "FAIL")}  presentation: a missing model draws greybox with one warning");
        // Every shipped model loads (an import or path mistake would otherwise just show greybox).
        Presentation shipped = Presentation.Load(ContentPaths.ContentRoot());
        var models = new System.Collections.Generic.List<string>();
        foreach (PresentationEntry e in shipped.Entries)
            if (e.Model != null && shipped.MeshFor(e.Id) != null) models.Add(e.Id);
        bool modelsOk = shipped.Warnings.Count == 0;
        GD.Print($"{(modelsOk ? "PASS" : "FAIL")}  presentation: {models.Count} model(s) load ({string.Join(", ", models)}){(modelsOk ? "" : "; " + string.Join("; ", shipped.Warnings))}");
        // G9 (playtest 2026-11-17, "just an orbiting cube"): every weapon, character and enemy has a model (or a parts scene),
        // so none can fall back to the greybox box unnoticed; and every weapon look names known shapes and styles (G6).
        // N1 Issue 13: an entry that says "greybox": true (a scaffold, evolve-runner new) is greybox on purpose, as the lint allows; listed, not failed.
        var noModel = new System.Collections.Generic.List<string>();
        var onPurpose = new System.Collections.Generic.List<string>();
        foreach (string id in content.WeaponList.Select(d => d.Id).Concat(content.CharacterList.Select(d => d.Id)).Concat(content.EnemyList.Select(d => d.Id)))
            if (shipped.MeshFor(id) == null && shipped.PartsFor(id) == null) (shipped.Entry(id) is { Greybox: true, Model: null } ? onPurpose : noModel).Add(id);
        bool coverOk = noModel.Count == 0;
        GD.Print($"{(coverOk ? "PASS" : "FAIL")}  presentation: every weapon, character and enemy has a model{(coverOk ? "" : " (greybox: " + string.Join(", ", noModel) + ")")}{(onPurpose.Count > 0 ? " (greybox on purpose: " + string.Join(", ", onPurpose) + ")" : "")}");
        System.Collections.Generic.List<string> lookProblems = WorldView.LookProblems(content, shipped);
        bool looksOk = lookProblems.Count == 0;
        GD.Print($"{(looksOk ? "PASS" : "FAIL")}  presentation: weapon looks use known shapes and styles{(looksOk ? "" : " (" + string.Join("; ", lookProblems) + ")")}");
        bool uiOk = SelfTestUi(content);
        // M6 SFX (docs/audio/direction.md §6): every event the game can raise has a sound, and every recipe rendered.
        var soundRoot = new Node3D(); // the self-test runs before the world view exists: a detached player of its own
        var sound = new Feedback(soundRoot, content);
        (System.Collections.Generic.List<string> noSound, System.Collections.Generic.List<string> soundWarnings) = sound.Coverage();
        int audible = sound.AudibleCues;
        (int tracks, List<string> musicProblems) = new Music(soundRoot).Check();
        soundRoot.Free();
        bool soundOk = noSound.Count == 0 && audible > 0 && musicProblems.Count == 0;
        GD.Print($"{(musicProblems.Count == 0 ? "PASS" : "FAIL")}  music: {tracks} track(s) play through their loop point{(musicProblems.Count > 0 ? " (" + string.Join("; ", musicProblems) + ")" : "")}");
        GD.Print($"{(soundOk ? "PASS" : "FAIL")}  sound: {audible} cues render, every event mapped{(noSound.Count > 0 ? " (missing: " + string.Join("; ", noSound) + ")" : "")}{(soundWarnings.Count > 0 ? $"; {soundWarnings.Count} warning(s): " + string.Join("; ", soundWarnings) : "")}");
        bool aimCuesOk = SelfTestAimCues(content);
        // N1 Issue 21: every core screen, action and break section is registered, and the router data loads clean.
        List<string> routerProblems = Ui.UiHost.Problems();
        bool routerOk = routerProblems.Count == 0;
        GD.Print($"{(routerOk ? "PASS" : "FAIL")}  ui router: {Evolve.Ui.Router.CoreUi.Screens.Length} screens, {Evolve.Ui.Router.CoreUi.Actions.Length} actions, {Evolve.Ui.Router.CoreUi.Sections.Length} break sections registered; screens.json, break-sections.json, menu.json, pause.json load{(routerOk ? "" : ": " + string.Join("; ", routerProblems))}");
        bool bossOk = SelfTestBossStart(content);
        bool galleryOk = SelfTestContentGallery(content, shipped);
        bool ok = killsOk && verify.Ok && renderOk && fallbackOk && modelsOk && coverOk && looksOk && uiOk && soundOk && aimCuesOk && routerOk && bossOk && galleryOk;
        GD.Print(ok ? "sync checks PASS (frame checks next)" : "sync checks FAIL (frame checks next)");
        return ok ? 0 : 1;
    }

    /// <summary>
    /// The break screen builds every section, card, modal and craft preview at 1–4 players, and select runs join →
    /// ready → launch (ui-ux §5–§6). Drawing isn't covered: the self-test runs no frames.
    /// </summary>
    private bool SelfTestUi(ContentSet content)
    {
        try
        {
            int checks = 0;
            for (int n = 1; n <= 4; n++)
            {
                var s = new RunSession(content, new WorldSetup { PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/test-3" });
                foreach (string line in new[] { "give currency 300", "give weapon railgun 1 2", "give weapon tesla-coil 1 2", "give weapon security-smg 1", "give mutation hydra-gland 1", "level", "level", "wave win" })
                    s.Console(line);
                var screen = new Ui.BreakScreen(this) { OpenDelay = 0 };
                screen.Update(s.World, 0.1, _ => default, c => s.Act(c));
                bool opened = screen.Visible;
                screen.Close(); // leaving a run from its shop takes the shop along (user, 2026-12-25)
                if (!opened || screen.Visible) throw new InvalidOperationException($"{n}P: the break screen {(opened ? "stayed up after Close" : "did not open")}");
                checks += screen.Exercise(s.World, c => s.Act(c));
                // BUILD with a long run's serums and items: the stick gets to every one of them.
                s = new RunSession(content, new WorldSetup { PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = "run/test-3" });
                foreach (string line in content.MutationList.Where(m => m.Kind == MutationKind.Serum).Select(m => $"give mutation {m.Id} 1").Concat(content.ItemList.Select(i => $"give item {i.Id} 1")).Concat(["give weapon tesla-coil 1 2", "wave win"]))
                    s.Console(line);
                screen = new Ui.BreakScreen(this) { OpenDelay = 0 };
                screen.Update(s.World, 1.0 / 60.0, _ => default, c => s.Act(c));
                if (screen.ReachesAll(s.World) is string lost) throw new InvalidOperationException($"{n}P: {lost}");
                screen.ProbeHide();
            }
            // M3 (ui-ux §12, §15): the vote board at the first choice break, and the results screen after a loss, at 1–4P.
            int boards = 0, results = 0;
            for (int n = 1; n <= 4; n++)
            {
                var s = new RunSession(content, new WorldSetup { PlayerCount = n, PlayerWeapons = Enumerable.Repeat(content.Defaults.Weapon, n).ToArray(), Run = content.Defaults.Run });
                s.Console("god all on");
                s.Console("wave win");
                for (int p = 0; p < n; p++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/ready"));
                s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
                s.Console("wave win"); // the break before Choice 1
                var screen = new Ui.BreakScreen(this);
                if (screen.ExerciseBoard(s.World, c => s.Act(c)) == 2 * n + 1) boards++;
                for (int p = 0; p < n; p++) s.Act(new Evolve.Core.Runs.BreakCommand(p, "action/ready"));
                s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
                s.Console("wave lose");
                var res = new Ui.ResultsScreen(this);
                res.Open(s.World);
                // M4 Issue 5: the research row from the profile rules (as if untainted), lines summing to the award.
                var applied = Evolve.Core.Profile.ProfileRules.Apply(new Evolve.Core.Profile.ProfileData(), s.BuildRunResult() with { Tainted = false }, "2026-11-14", content);
                res.Research = new Ui.ResearchView(applied, 0, applied.Profile.ResearchData, true, false);
                bool researchOk = applied.Research > 0 && applied.Lines.Sum(l => l.Amount) == applied.Research;
                // M4 Issue 8: a completed challenge adds its line, the NEW UNLOCK line and the card.
                res.Research = new Ui.ResearchView(applied with { Challenges = [] }, 0, applied.Profile.ResearchData, true, false);
                int plain = res.Exercise(s.World);
                var done = new Evolve.Core.Profile.ChallengeOutcome("challenge/steady-hand", "Steady Hand", true, n - 1, ["character/sightline"],
                    [Evolve.Core.Profile.UnlockRules.UnlockLine(content, "character/sightline")], new(1, 2), new(2, 2), "2/2");
                res.Research = new Ui.ResearchView(applied with { Challenges = [done] }, 0, applied.Profile.ResearchData, true, false);
                researchOk &= res.Exercise(s.World) >= plain + 4;
                res.Research = new Ui.ResearchView(applied, 0, applied.Profile.ResearchData, true, false);
                if (researchOk && s.World.RunOutcome == RunOutcome.Lost && res.Exercise(s.World) >= (n == 1 ? 4 : 4 + n) && s.World.SlotOutcomes[2].Result == SlotResult.Lost) results++;
            }
            var gone = new RunSession(content, new WorldSetup { PlayerCount = 2, PlayerWeapons = [content.Defaults.Weapon, content.Defaults.Weapon], Run = content.Defaults.Run });
            foreach (string line in new[] { "god all on", "run goto 5", "wave win" }) gone.Console(line); // the break whose vote has the Exchange (2+ players)
            string? boardLeave = new Ui.BreakScreen(this).ExerciseBoardLeave(gone.World, c => gone.Act(c), () => gone.Console("leave 2"));
            GD.Print($"{(boardLeave == null ? "PASS" : "FAIL")}  ui: a player leaves during the vote{(boardLeave == null ? "" : ": " + boardLeave)}");
            bool m3Ok = boards == 4 && results == 4 && boardLeave == null;
            GD.Print($"{(m3Ok ? "PASS" : "FAIL")}  ui: vote board voted at {boards}/4 player counts; results screen built at {results}/4");
            var router = new SlotRouter();
            router.TryJoin(Evolve.Core.Input.DeviceId.Pad(90)); // a stale router join (e.g. from the menu) must not block select
            var select = new Ui.SelectScreen(this, content, router);
            for (int i = 0; i < 4; i++) select.Join(Evolve.Core.Input.DeviceId.Pad(90 + i));
            // Each moves right to the next open character (some tiles are locked on a fresh profile), then readies.
            int NextOpen(int from) => Enumerable.Range(1, content.CharacterList.Count).First(k => !select.State.IsLocked(content.CharacterList[(from + k) % content.CharacterList.Count]));
            for (int i = 0; i < 4; i++) select.Script(i, string.Concat(Enumerable.Repeat("right ", NextOpen(select.State.Cursor(i)))) + "A");
            bool launched = false;
            for (int f = 0; f < 600 && !launched; f++) launched = select.Update(1.0 / 60.0, []);
            select.Close();
            // Run setup's ladder (Q-230): a new profile starts on the first step and can't go past it; one win opens the next.
            var fresh = new Evolve.Core.Profile.ProfileData();
            var closedSelect = new Ui.SelectScreen(this, content, new SlotRouter(), fresh, Evolve.Core.Profile.LadderRules.Open(content, fresh));
            closedSelect.Join(Evolve.Core.Input.DeviceId.Pad(90));
            closedSelect.Script(0, "Start right right");
            for (int f = 0; f < 60; f++) closedSelect.Update(1.0 / 60.0, []);
            string? stuck = closedSelect.State.DifficultyId;
            closedSelect.Close();
            var beaten = fresh with { StepsBeaten = [content.Difficulties[0].Id] };
            var runSelect = new Ui.SelectScreen(this, content, new SlotRouter(), beaten, Evolve.Core.Profile.LadderRules.Open(content, beaten));
            runSelect.State.SetDifficulty(content.Difficulties[0].Id);
            runSelect.Join(Evolve.Core.Input.DeviceId.Pad(90));
            runSelect.Script(0, "A wait:1 Start right right");
            bool early = false;
            for (int f = 0; f < 120; f++) early |= runSelect.Update(1.0 / 60.0, []);
            bool runOk = stuck == content.Difficulties[0].Id && runSelect.State.DifficultyId == content.Difficulties[1].Id && !early && runSelect.State.Countdown > 1.9f;
            GD.Print($"{(runOk ? "PASS" : "FAIL")}  ui: the ladder in run setup: new profile stays on {stuck}, one win reaches {runSelect.State.DifficultyId}, countdown {runSelect.State.Countdown:0.0} s");
            runSelect.Close();
            // The way back to the menu: B for a player alone; with two in, a tap does nothing (a hold leaves).
            var backSelect = new Ui.SelectScreen(this, content, new SlotRouter());
            backSelect.Join(Evolve.Core.Input.DeviceId.Pad(90));
            backSelect.Join(Evolve.Core.Input.DeviceId.Pad(91));
            backSelect.Script(0, "B");
            for (int f = 0; f < 60; f++) backSelect.Update(1.0 / 60.0, []);
            bool stayed = !backSelect.MainMenuChosen && backSelect.State.Players == 2;
            backSelect.Close();
            var soloSelect = new Ui.SelectScreen(this, content, new SlotRouter());
            soloSelect.Join(Evolve.Core.Input.DeviceId.Pad(90));
            soloSelect.Script(0, "A wait:0.2 B wait:0.2");
            for (int f = 0; f < 60; f++) soloSelect.Update(1.0 / 60.0, []);
            bool unready = !soloSelect.MainMenuChosen && !soloSelect.State.IsReady(0);
            soloSelect.Script(0, "B");
            for (int f = 0; f < 60 && !soloSelect.MainMenuChosen; f++) soloSelect.Update(1.0 / 60.0, []);
            bool backOk = stayed && unready && soloSelect.MainMenuChosen;
            GD.Print($"{(backOk ? "PASS" : "FAIL")}  ui: back to the menu from select: B un-readies ({unready}), then leaves ({soloSelect.MainMenuChosen}); with two in it stays ({stayed})");
            soloSelect.Close();
            // Select by mouse (ui-ux §6.6, BUG-0009): a click joins the keyboard/mouse, hover moves its bracket, a click on a tile readies.
            var mouseRouter = new SlotRouter();
            var mouseSelect = new Ui.SelectScreen(this, content, mouseRouter);
            void Frames(int n) { for (int f = 0; f < n; f++) mouseSelect.Update(1.0 / 60.0, []); }
            mouseSelect.FakeMouse(new Vector2(640, 600)); Frames(2);
            mouseSelect.FakeMouse(new Vector2(640, 600), left: true); Frames(2);
            mouseSelect.FakeMouse(new Vector2(640, 600)); Frames(2);
            int mouseSlot = mouseRouter.SlotOf(Evolve.Core.Input.DeviceId.KeyboardMouse);
            int openTile = 2;
            while (mouseSelect.State.IsLocked(content.CharacterList[openTile])) openTile++;
            Vector2 tile2 = mouseSelect.TileCentre(openTile);
            mouseSelect.FakeMouse(tile2); Frames(2);
            bool hovered = mouseSlot == 0 && mouseSelect.State.Cursor(0) == openTile;
            mouseSelect.FakeMouse(tile2, left: true); Frames(2);
            mouseSelect.FakeMouse(tile2); Frames(2);
            bool mouseOk = hovered && mouseSelect.State.IsReady(0);
            mouseSelect.Close();
            // The title row's hints by mouse: Run setup opens and closes on a click, and holding Menu leaves, as holding B does.
            var titleRouter = new SlotRouter();
            var titleSelect = new Ui.SelectScreen(this, content, titleRouter);
            void Mouse(Vector2 at, bool down, int frames) { titleSelect.FakeMouse(at, left: down); for (int f = 0; f < frames; f++) titleSelect.Update(1.0 / 60.0, []); }
            void Click(Vector2 at) { Mouse(at, false, 2); Mouse(at, true, 2); Mouse(at, false, 2); }
            Click(new Vector2(640, 600));
            Mouse(new Vector2(640, 600), false, 1); // the hints' places follow who is here
            Click(titleSelect.SetupHint);
            bool setupOpened = titleSelect.SetupOpen;
            Click(new Vector2(640, 600)); // beside it
            bool setupClosed = !titleSelect.SetupOpen;
            titleSelect.Join(Evolve.Core.Input.DeviceId.Pad(90));
            Mouse(new Vector2(640, 600), false, 1); // two in: the hint says hold
            Mouse(titleSelect.MenuHint, false, 2);
            Mouse(titleSelect.MenuHint, true, 10);
            bool stays = titleSelect.State.Players == 2;
            Mouse(titleSelect.MenuHint, true, 50);
            Mouse(titleSelect.MenuHint, false, 2);
            bool left_ = titleSelect.State.Players == 1 && !titleSelect.MainMenuChosen;
            titleSelect.Close();
            GD.Print($"{(setupOpened && setupClosed && stays && left_ ? "PASS" : "FAIL")}  ui: select's title row by mouse: run setup opens {setupOpened}, closes {setupClosed}; Menu needs a hold {stays}, then leaves {left_}");
            mouseOk &= setupOpened && setupClosed && stays && left_;
            GD.Print($"{(mouseOk ? "PASS" : "FAIL")}  ui: select by mouse (click joins, hover moves, click readies): slot {mouseSlot}, hovered {hovered}, ready {mouseSelect.State.IsReady(Math.Max(0, mouseSlot))}");
            // Main menu (ui-ux §18): the title and every page build, and the scripted walk (every help topic and page, every
            // playtest entry, settings, reset, quit, play) works at 0–4 pads. The shipped help and playtest files load and fit.
            Evolve.Core.Menus.HelpDoc help = Evolve.Core.Menus.HelpDoc.Load(MenuFile("help.json"));
            Evolve.Core.Menus.PlaytestDoc playtest = Evolve.Core.Menus.PlaytestDoc.Load(MenuFile("playtest.json"));
            var topics = Evolve.Core.Menus.HelpBook.Build(help, content);
            var issues = Evolve.Core.Menus.HelpBook.Check(help);
            issues.AddRange(playtest.Scenarios.Where(sc => sc.Unavailable(content) != null).Select(sc => $"{sc.Id}: {sc.Unavailable(content)}"));
            if (help.Groups.Length == 0) issues.Add("help.json missing or empty");
            if (playtest.Scenarios.Length == 0) issues.Add("playtest.json missing or empty");
            int menus = 0, menuChecks = 0;
            for (int pads = 0; pads <= 4; pads++)
            {
                var menu = new Ui.MainMenu(this, new GS()) { Topics = topics, Playtest = playtest, Unavailable = sc => sc.Unavailable(content) };
                (int got, int want) = menu.Exercise(pads);
                menuChecks += got;
                if (got == want) menus++;
            }
            // The Lab (M4 Issue 7, ui-ux §20.5): built from the menu and walked at 1–4 pads on a scratch profile (tabs, a
            // refused short buy, a challenge card, press-twice and hold buys, back to LAB); read-only and save-fail refuse.
            int labs = 0, labChecks = 0;
            for (int pads = 1; pads <= 4; pads++)
            {
                var labProfile = new Evolve.Core.Profile.ProfileData { ResearchData = 60 };
                var menu = new Ui.MainMenu(this, new GS()) { Topics = topics, Playtest = playtest, Unavailable = sc => sc.Unavailable(content) };
                menu.Lab = new Ui.LabHost
                {
                    Content = content,
                    Profile = () => labProfile,
                    Buy = id =>
                    {
                        var r = Evolve.Core.Profile.LabRules.Purchase(content, labProfile, id, _ => true);
                        if (r.Ok) labProfile = r.Profile;
                        return r;
                    },
                    Seen = ids => labProfile = Evolve.Core.Profile.LabRules.MarkSeen(labProfile, ids),
                };
                (int got, int want) = menu.ExerciseLab(pads);
                labChecks += got;
                if (got == want && want >= 9) labs++;
            }
            var richProfile = new Evolve.Core.Profile.ProfileData { ResearchData = 500 };
            Ui.LabHost Refusing(bool readOnly) => new()
            {
                Content = content,
                Profile = () => richProfile,
                ReadOnly = () => readOnly,
                Buy = id => Evolve.Core.Profile.LabRules.Purchase(content, richProfile, id, _ => false, readOnly),
            };
            bool readOnlyOk = new Ui.MainMenu(this, new GS()) { Lab = Refusing(true) }.ExerciseLabRefusal(Evolve.Core.Profile.LabRules.Reason(Evolve.Core.Profile.BuyStatus.ReadOnly, 0));
            bool saveFailOk = new Ui.MainMenu(this, new GS()) { Lab = Refusing(false) }.ExerciseLabRefusal(Evolve.Core.Profile.LabRules.Reason(Evolve.Core.Profile.BuyStatus.SaveFailed, 0));
            // The codex (ui-ux §25): walked at 0-4 pads on a fresh profile and one that has everything: every category, its last
            // entry, and no locked entry that names itself.
            int codexes = 0, codexChecks = 0;
            foreach (var codexProfile in new[] { new Evolve.Core.Profile.ProfileData(), EverythingFound(content) })
                for (int pads = 0; pads <= 4; pads++)
                {
                    (int got, int want) = new Ui.MainMenu(this, new GS()) { Codex = NewCodex(content, () => codexProfile) }.ExerciseCodex(pads);
                    codexChecks += got;
                    if (got == want && want > 20) codexes++;
                }
            issues.AddRange(NewCodex(content, () => new()).Book.Errors);
            GD.Print($"{(codexes == 10 ? "PASS" : "FAIL")}  ui: the codex walked in {codexes}/10 states (0-4 pads, a fresh and a full profile), {codexChecks} checks");
            bool labOk = labs == 4 && readOnlyOk && saveFailOk;
            GD.Print($"{(labOk ? "PASS" : "FAIL")}  ui: the Lab walked at {labs}/4 pad counts (1–4), {labChecks} checks; read-only refuses {readOnlyOk}; a failed save spends nothing {saveFailOk}");
            // ui-ux §21.1: every pictogram name content may use is drawn (else it falls back to a letter).
            // N1 Issue 20: glyphs are data (glyphs.json + SVGs, rasterized at runtime): every glyph the UI or content
            // names exists, and every glyph in the index rasterizes (runtime SVG works in this build, ADR-0006 §5).
            foreach (string g in Ui.G.All)
                if (!Ui.Theme.Glyphs.Has(g)) issues.Add($"glyph '{g}' (the UI's own) is not in glyphs.json");
            foreach (string w in Ui.Theme.Glyphs.MissingFrom(content)) issues.Add(w);
            foreach (string e in Ui.Theme.Glyphs.Errors.Concat(Ui.Theme.Data.Errors)) issues.Add(e);
            int rastered = Ui.Theme.Glyphs.Names.Count(n => Ui.GlyphAtlas.Warm(n, 26) && Ui.GlyphAtlas.Warm(n, 70));
            bool atlasOk = rastered == Ui.Theme.Glyphs.Glyphs.Count && Ui.GlyphAtlas.Failures == 0;
            if (!atlasOk) issues.Add($"glyph atlas: {rastered}/{Ui.Theme.Glyphs.Glyphs.Count} glyphs rasterized, {Ui.GlyphAtlas.Failures} SVG failures");
            if (!Ui.Theme.FontsLoaded) issues.Add("the bundled UI font didn't load (ui-theme.json font, assets/fonts/)");
            GD.Print($"{(atlasOk && Ui.Theme.FontsLoaded ? "PASS" : "FAIL")}  ui tokens: {Ui.Theme.Data.Colors.Count} colours, {Ui.Theme.Data.Type.Count} type styles (floor {Ui.Ui.MinPx} px); font {(Ui.Theme.FontsLoaded ? "Barlow loaded" : "MISSING")}; glyph atlas {rastered}/{Ui.Theme.Glyphs.Glyphs.Count} glyphs from SVG at 26 and 70 px in a {Ui.GlyphAtlas.Side}² texture, {Ui.GlyphAtlas.Failures} failures");
            bool menuOk = menus == 5 && issues.Count == 0 && labOk && codexes == 10;
            GD.Print($"{(menuOk ? "PASS" : "FAIL")}  ui: title + main menu walked at {menus}/5 pad counts (0–4), {menuChecks} checks; help {topics.Count} topics / {topics.Sum(t => t.Pages.Count)} pages; playtest {playtest.Scenarios.Length} scenarios{(issues.Count > 0 ? "; " + string.Join("; ", issues) : "")}");
            bool ok = checks > 50 && launched && select.State.Picks.Length == 4 && m3Ok && menuOk && mouseOk && runOk;
            GD.Print($"{(ok ? "PASS" : "FAIL")}  ui: break screen {checks} checks at 1–4P; select joined 4, readied and launched ({string.Join(", ", select.State.Picks)})");
            return ok;
        }
        catch (Exception e)
        {
            GD.Print($"FAIL  ui: {e}");
            return false;
        }
    }

    /// <summary>
    /// N1 Issue 13: <c>--boss warden-unit --phase 2</c> as the client starts it (the boss's wave and arena, the phase entered
    /// through the recorded <c>boss phase n</c> once the boss is in): the fight is in phase 2, and its replay verifies.
    /// </summary>
    private bool SelfTestBossStart(ContentSet content)
    {
        const string boss = "enemy/warden-unit";
        const int phase = 2;
        string? problem = Evolve.Core.Runs.BossStart.Problem(content, boss, phase);
        if (problem != null)
        {
            GD.Print($"FAIL  --boss {boss} --phase {phase}: {problem}");
            return false;
        }
        WorldSetup setup = Evolve.Core.Runs.BossStart.Setup(content, boss, new WorldSetup { PlayerCount = 1, PlayerWeapons = [content.Defaults.Weapon], Seed = 1 });
        var session = new RunSession(content, setup);
        session.Console("god all on");
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int enteredAt = -1;
        for (int t = 0; t < 3 * SimConstants.TickRate; t++)
        {
            SkeletonInput.Fill(session.World.Tick, commands);
            session.Step(commands);
            if (enteredAt < 0 && Evolve.Core.Runs.BossStart.TryEnterPhase(session, phase)) enteredAt = session.World.Tick;
        }
        int now = session.World.BossBar is { } bar ? bar.Phase + 1 : 0;
        bool replayOk = ReplayVerifier.Verify(content, session.BuildReplay()).Ok;
        bool ok = now == phase && enteredAt >= 1 && enteredAt <= 2 && setup.Arena == "arena/warden-yard" && replayOk;
        GD.Print($"{(ok ? "PASS" : "FAIL")}  --boss {boss} --phase {phase}: {setup.Wave} in {setup.Arena}, phase {phase} entered at tick {enteredAt}, phase {now} after 3 s; replay {(replayOk ? "verifies" : "FAILS")}");
        return ok;
    }

    /// <summary>N1 Issue 13: every content gallery kind lists its IDs (weapons = every weapon) and pages them.</summary>
    private bool SelfTestContentGallery(ContentSet content, Presentation shipped)
    {
        var counts = new List<string>();
        bool ok = true;
        foreach (string kind in Evolve.Ui.GalleryKinds.Names)
        {
            var g = new ContentGallery(this, content, shipped, kind);
            counts.Add($"{kind} {g.Ids.Count}");
            ok &= g.Ids.Count > 0 && g.Pages == Evolve.Ui.GalleryKinds.PageCount(g.Ids.Count);
            if (kind == "weapons") ok &= g.Ids.SequenceEqual(content.WeaponList.Select(w => w.Id).OrderBy(x => x, StringComparer.Ordinal));
        }
        ok &= Evolve.Ui.GalleryKinds.Normalize("weapon") == "weapons" && Evolve.Ui.GalleryKinds.Normalize("boss") == "bosses" && Evolve.Ui.GalleryKinds.Normalize("ui") == null;
        GD.Print($"{(ok ? "PASS" : "FAIL")}  content gallery (--gallery <kind>): {string.Join(", ", counts)}");
        return ok;
    }

    /// <summary>The instanced renderer shows exactly what the sim holds (M0 Issue 10).</summary>
    private bool SelfTestRender(ContentSet content)
    {
        var world = new World(content, CrowdScene.Setup(content));
        var view = new WorldView(this, content);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        bool ok = true;
        for (int t = 0; t < 180; t++)
        {
            CrowdScene.TopUp(world);
            world.Step(commands);
            view.Render(world, 1f, (float)SimConstants.TickSeconds);
            ok &= view.VisibleEnemies == world.Enemies.Length && view.VisibleProjectiles == world.Projectiles.Length
                  && view.VisibleTrails == world.Projectiles.Length;
        }
        int burning = 0;
        foreach (EnemyState e in world.Enemies)
            for (int st = 0; st < content.Statuses.Count; st++)
                if (e.StatusStacks(st) > 0) { burning++; break; }
        GD.Print($"{(ok ? "PASS" : "FAIL")}  instanced render: {view.VisibleEnemies} enemies, {view.VisibleProjectiles} projectiles (+trails) match the sim every frame; {burning} enemies with a status");
        return ok;
    }

    /// <summary>
    /// Every enemy with limbs ("creature.limbs"), as its game and its hero model: the bones it names exist, planted feet
    /// stay put while the body walks over them, and hands stay on what they hold (WorldView.Creatures.cs).
    /// </summary>
    private bool SelfTestRigs(ContentSet content)
    {
        bool all = true;
        foreach (bool hero in new[] { false, true })
            foreach (EnemyDef def in content.EnemyList)
            {
                var root = new Node3D();
                AddChild(root);
                var view = new WorldView(root, content, cinematic: hero);
                if (view.Presentation.Entry(def.Id)?.Creature is not { Limbs.Count: > 0 }) { root.Free(); continue; }
                view.Rig = new WorldView.RigCheck();
                var world = new World(content, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/baseline"], Seed = 3 });
                world.SetGodMode(0, true);
                world.SpawnEnemy(def.Id, 12f, 4f);
                var commands = new PlayerCommand[SimConstants.MaxPlayers];
                for (int t = 0; t < 10 * SimConstants.TickRate; t++)
                {
                    commands[0] = new PlayerCommand(MathF.Sin(t * 0.012f), MathF.Cos(t * 0.012f) * 0.6f, 0f, 0f, 0u); // keeps moving, so they follow
                    world.Step(commands);
                    view.Render(world, 1f, (float)SimConstants.TickSeconds);
                }
                WorldView.RigCheck r = view.Rig;
                float slip = r.Slid / Math.Max(0.01f, r.Walked);
                bool ok = r.Found == r.Named && r.Steps > 30 && slip < 0.15f && r.Grip < 0.02f && r.Jump < 0.2f;
                all &= ok;
                GD.Print(FormattableString.Invariant($"{(ok ? "PASS" : "FAIL")}  rig {def.Id}{(hero ? " (hero)" : "")}: {r.Found}/{r.Named} limbs, planted feet slide {slip:P0} of the ground covered ({r.Steps} samples), hands within {r.Grip:0.000} of their grip, largest move in a frame {r.Jump:0.00} u"));
                root.Free();
            }
        return all;
    }

    /// <summary>The menu backdrop loads its hero models, keeps a fight going and hides cleanly (MenuScene.cs).</summary>
    private ulong _menuLap; // the last lap's end state (hash)

    private bool SelfTestMenuScene(ContentSet content, double frame = 1.0 / 60.0)
    {
        // The loading screen's picture, tips and boot splash belong together, and its bar only goes forward.
        var loadingDef = Ui.LoadingDef.Load(MenuFile("loading.json"));
        string? loadingProblem = Ui.LoadingScreen.Problem(loadingDef) ?? new Ui.LoadingScreen(this, loadingDef).Exercise();
        GD.Print($"{(loadingProblem == null ? "PASS" : "FAIL")}  loading screen: {loadingProblem ?? $"{loadingDef.Tips.Length} tips fit, the boot splash is its picture"}");
        if (loadingProblem != null) return false;
        if (MenuScene.Create(this, content, MenuFile("menu-scene.json")) is not { } scene) { GD.Print("FAIL  menu scene: not built"); return false; }
        scene.Show();
        // One whole lap, up to the moment it starts again: a fight all the way, then the floor clear and him on his mark.
        int least = int.MaxValue, kills = 0, before = 0;
        float far = 0f, x = 0f, y = 0f, calm = 0f;
        bool up = true, clear = false;
        int busy = 0;
        var dodges = new System.Collections.Generic.List<int>();
        Evolve.Core.Simulation.World lap = scene.World;
        for (int f = 0; f < 60 * 200 && scene.World == lap; f++)
        {
            int n = lap.Enemies.Length;
            kills += Math.Max(0, before - n);
            before = n;
            if (n > 0) busy = lap.Tick;
            calm = (lap.Tick - busy) / 60f;
            if (lap.IsDashing(0) && (dodges.Count == 0 || lap.Tick > dodges[^1] + 30)) dodges.Add(lap.Tick);
            if (scene.Fighting) least = Math.Min(least, n);
            (x, y) = lap.Position(0);
            far = Math.Max(far, Math.Max(Math.Abs(x), Math.Abs(y)));
            up &= !lap.IsOut(0);
            clear = n == 0 && lap.Projectiles.Length == 0 && MathF.Abs(x - scene.Mark.X) + MathF.Abs(y - scene.Mark.Y) < 0.02f;
            scene.Update(frame);
        }
        bool looped = scene.World != lap, inFrame = far < 5.5f;
        scene.Hide();
        int tick = scene.World.Tick;
        scene.Update(1.0);
        bool held = scene.World.Tick == tick;
        _menuLap = lap.ComputeHash();
        bool ok = scene.Warnings.Count == 0 && least >= 3 && kills >= 10 && inFrame && up && held && looped && clear;
        GD.Print($"{(ok ? "PASS" : "FAIL")}  menu scene{(A11y.ReducedMotion ? " (reduced motion)" : "")}: one lap of {lap.Tick / 60f:0} sim s, {kills} kills, {dodges.Count} dodges ({string.Join(", ", dodges.Select(t => FormattableString.Invariant($"{t / 60f:0.0}")))} s), never under {least} enemies in the fight, character within {far:0.0} u {(up ? "and up" : "but OUT")}, {(looped && clear ? $"loops cleanly after {calm:0.0} s of calm" : $"loop seam: {before} enemies left, he is at ({x:0.00}, {y:0.00})")}, {(held ? "holds" : "RUNS")} while hidden{string.Concat(scene.Warnings.Select(w => "; " + w))}");
        return ok;
    }

    /// <summary>
    /// N1 Issue 23 A7: a scripted 1P flip (Flare Pistol, one target). On each AimState event frame the Live cues (indicator,
    /// reticle) and the Idle cue (AUTO ring) switch together; a fallback shot draws with the aimState scale and trail; the
    /// held weapon's pitch changes with the state.
    /// </summary>
    private bool SelfTestAimCues(ContentSet content)
    {
        var world = new World(content, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/flare-pistol"], Enemies = [new EnemySpawn("enemy/brute", 0f, 6f)] });
        world.SetGodMode(0, true);
        var view = new WorldView(this, content);
        Evolve.Core.Feedback.AimStateDef cfg = view.Feedback.Def.AimState;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        var issues = new System.Collections.Generic.List<string>();
        int flips = 0;
        for (int t = 0; t < 240; t++)
        {
            bool live = t >= 120 && t < 150;
            commands[0] = live ? new PlayerCommand(0f, 0f, 0f, 1f, 0u) : default;
            if (!world.Enemies.ToArray().Any(e => e.Hp > 0f)) world.SpawnEnemy("enemy/brute", 0f, 6f);
            world.Step(commands);
            view.OnStep(world);
            view.Render(world, 1f, (float)SimConstants.TickSeconds);
            WorldView.AimCueView cue = view.AimCueFor(0);
            bool flip = world.Events.Any(e => e.Type == SimEventType.AimState && e.Owner == 0);
            bool byHand = world.Aim(0) != AimState.Fallback;
            if (flip) flips++;
            if (t < 2) continue; // the first frames settle the state
            if (cue.Indicator != byHand || cue.Reticle != byHand || cue.AutoRing == byHand)
                issues.Add($"t{t} {(byHand ? "live" : "idle")}{(flip ? " (flip)" : "")}: indicator {cue.Indicator}, reticle {cue.Reticle}, AUTO ring {cue.AutoRing}");
            float wantPitch = byHand ? 0f : cfg.FallbackHoldPitchDegrees;
            if (MathF.Abs(cue.HoldPitchDegrees - wantPitch) > 0.01f) issues.Add($"t{t}: held pitch {cue.HoldPitchDegrees} (want {wantPitch})");
        }
        (float scale, float trail, float sat) = view.LastFallbackShot;
        if (float.IsNaN(scale)) issues.Add("no fallback shot was drawn");
        else if (MathF.Abs(scale - cfg.FallbackShotScale) > 1e-4f || MathF.Abs(trail - cfg.FallbackTrailLength) > 1e-4f || MathF.Abs(sat - cfg.FallbackTrailSaturation) > 1e-4f)
            issues.Add($"fallback shot drew scale {scale} trail {trail} saturation {sat}, not the aimState values");
        if (flips != 2) issues.Add($"{flips} AimState flips (want 2)");
        bool ok = issues.Count == 0;
        GD.Print($"{(ok ? "PASS" : "FAIL")}  aim-state cues (Issue 23 A7): Live/Idle channels switch on the event frame ({flips} flips), fallback shot ×{cfg.FallbackShotScale}, held pitch {cfg.FallbackHoldPitchDegrees}°{(ok ? "" : "; " + string.Join("; ", issues.Take(6)))}");
        return ok;
    }

    private static string[] Args(string[] args, string name) =>
        args.Select((a, i) => (a, i)).Where(p => p.a == name && p.i + 1 < args.Length).Select(p => args[p.i + 1]).ToArray();

    private static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
