using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Client entry point (M0). Loads content, drives a <see cref="RunSession"/> at a fixed 60 Hz, draws it with
/// <see cref="WorldView"/>, saves a replay on exit, and can play replays back.
///   godot --path game/client                                   play the crawler-ring scene (replay saved on exit)
///   godot --path game/client -- --replay &lt;file&gt;                 watch a replay (verified first)
///   godot --headless --path game/client -- --selftest          exit code 0 = pass
///   ... -- --screenshot &lt;png&gt; [--screenshot-at &lt;s&gt;]             save one frame
/// Exit codes: 0 ok, 1 selftest failed, 2 bad content, 3 sim crash (bundle written).
/// </summary>
public partial class Main : Node3D
{
    private readonly PlayerCommand[] _commands = new PlayerCommand[SimConstants.MaxPlayers];
    private ContentSet _content = null!;
    private RunSession? _session;      // play mode
    private World? _replayWorld;       // replay mode
    private CommandStream? _replayStream;
    private int _replayEnd;
    private WorldView _view = null!;
    private double _accumulator, _elapsed;
    private string? _screenshotPath;
    private double _screenshotAt = 1.5;
    private bool _stopped;

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        string contentRoot = ContentPaths.ContentRoot();
        LoadResult load = ContentLoader.Load(contentRoot);
        foreach (ValidationIssue w in load.Report.Warnings) GD.Print(w.ToString());
        if (!load.Ok)
        {
            // Dev builds refuse to start on invalid content (release fallback: M0 Issue 6).
            GD.PrintErr($"Content in {contentRoot} is invalid:\n{load.Report}");
            GetTree().Quit(2);
            return;
        }
        _content = load.Content!;

        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            GetTree().Quit(SelfTest(_content));
            return;
        }

        string? replayPath = Arg(args, "--replay");
        _screenshotPath = Arg(args, "--screenshot");
        if (Arg(args, "--screenshot-at") is string at) _screenshotAt = double.Parse(at, CultureInfo.InvariantCulture);

        _view = new WorldView(this);
        if (replayPath != null) StartReplay(replayPath);
        else _session = new RunSession(_content, DemoScenes.CrawlerRing(), new RunSessionOptions { CrashDirectory = ContentPaths.UserDir("crashes") });

        GD.Print($"Evolve | runtime {RuntimeInformation.FrameworkDescription} | {RenderingServer.GetVideoAdapterName()} | content {_content.Fingerprint} | mode {(replayPath != null ? "replay" : "play")}");
    }

    public override void _Process(double delta)
    {
        World? world = _session?.World ?? _replayWorld;
        if (world == null || _stopped) return;

        _accumulator = Math.Min(_accumulator + delta, 0.25);
        while (_accumulator >= SimConstants.TickSeconds)
        {
            if (!StepOnce()) break;
            _accumulator -= SimConstants.TickSeconds;
        }

        _view.Render(world, (float)(_accumulator / SimConstants.TickSeconds));
        _elapsed += delta;
        if (_screenshotPath != null && _elapsed >= _screenshotAt)
        {
            Error err = GetViewport().GetTexture().GetImage().SavePng(_screenshotPath);
            GD.Print($"screenshot {(err == Error.Ok ? "saved" : "FAILED " + err)}: {_screenshotPath}");
            _screenshotPath = null;
        }
    }

    /// <summary>One sim tick in the current mode. Returns false when there is nothing more to step.</summary>
    private bool StepOnce()
    {
        if (_session != null)
        {
            SkeletonInput.Fill(_session.World.Tick, _commands); // real input: M0 Issue 5
            try
            {
                _session.Step(_commands);
            }
            catch (SimCrashException crash)
            {
                GD.PrintErr($"SIM CRASH at tick {crash.Tick}: {crash.InnerException?.Message}\ncrash bundle: {crash.BundlePath}");
                _stopped = true;
                GetTree().Quit(3);
                return false;
            }
            return true;
        }

        if (_replayWorld == null || _replayStream == null || _replayWorld.Tick >= _replayEnd) return false;
        _replayStream.Fill(_replayWorld.Tick, _commands);
        _replayWorld.Step(_commands);
        if (_replayWorld.Tick == _replayEnd) GD.Print($"replay finished at tick {_replayEnd}");
        return true;
    }

    private void StartReplay(string path)
    {
        ReplayData replay = ReplayFile.Load(path);
        GD.Print(ReplayVerifier.Verify(_content, replay).ToString());
        _replayWorld = new World(_content, replay.Setup);
        _replayStream = new CommandStream(replay);
        _replayEnd = replay.EndTick;
    }

    public override void _ExitTree()
    {
        if (_session == null) return;
        string path = Path.Combine(ContentPaths.UserDir("replays"), "last.replay.json");
        ReplayFile.Save(path, _session.BuildReplay("client play session"));
        GD.Print($"replay saved ({_session.World.Tick} ticks): {path}");
    }

    /// <summary>Headless engine smoke test: content loads in Godot's runtime, the scene plays out, and its replay verifies.</summary>
    private static int SelfTest(ContentSet content)
    {
        GD.Print($"SELFTEST runtime: {RuntimeInformation.FrameworkDescription} | content {content.Fingerprint}");
        WorldSetup setup = DemoScenes.CrawlerRing();
        var session = new RunSession(content, setup);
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
        bool ok = killsOk && verify.Ok;
        GD.Print(ok ? "SELFTEST PASS" : "SELFTEST FAIL");
        return ok ? 0 : 1;
    }

    private static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
