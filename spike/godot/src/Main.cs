using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Evolve.Sim;
using Evolve.Sim.Testing;
using Godot;

namespace EvolveGodot;

/// <summary>
/// Entry point. Owns the sim <see cref="World"/>, steps it at a fixed 60 Hz from _Process,
/// and hands state to <see cref="WorldView"/> for drawing. Modes: play, demo, bench, selftest (see <see cref="Args"/>).
/// </summary>
public partial class Main : Node3D
{
    private const double TickSeconds = 1.0 / 60.0;
    private const int MaxStepsPerFrame = 4;

    private Args _args = null!;
    private World _world = null!;
    private WorldView _view = null!;
    private InputRouter? _router;
    private BotInputs? _bots;
    private BenchRecorder? _bench;
    private Label _overlay = null!;
    private Rid _viewportRid;
    private string _adapter = "";
    private double _accum, _elapsed;
    private int _frame;
    private bool _screenshotTaken;

    // Rolling stats for the overlay
    private double _fpsTimer, _frameMsSum, _simMsSum, _uploadMsSum;
    private int _fpsFrames, _simTicksSum;
    private string _stats = "";

    public override void _Ready()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            _args = Args.Parse(OS.GetCmdlineUserArgs());
        }
        catch (Exception e)
        {
            GD.PrintErr(e.Message);
            GetTree().Quit(2);
            return;
        }

        if (_args.Mode == "selftest")
        {
            GetTree().Quit(SelfTest.Run(this));
            return;
        }

        _adapter = RenderingServer.GetVideoAdapterName();
        _viewportRid = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewportRid, true);

        switch (_args.Mode)
        {
            case "bench":
                DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                Engine.MaxFps = 0;
                _world = new World(Scenarios.Stress(_args.Enemies, _args.Projectiles));
                _bots = new BotInputs(1);
                _bench = new BenchRecorder(_args.Warmup, _args.Seconds);
                break;
            case "demo":
                _world = new World(Scenarios.Wave());
                _bots = new BotInputs(1);
                break;
            default:
                _world = NewPlayWorld();
                _router = new InputRouter();
                break;
        }

        _view = new WorldView(this, _world, _args.Shadows);
        BuildOverlay();
        GD.Print($"mode={_args.Mode} adapter=\"{_adapter}\" window={DisplayServer.WindowGetSize()} shadows={_args.Shadows}");
    }

    public override void _Process(double delta)
    {
        if (_world == null) return; // selftest or bad args
        long frameStart = Stopwatch.GetTimestamp();
        _frame++;

        _router?.Poll(_world, delta);
        if (_router != null && _router.RestartRequested) RestartPlayWorld();

        int steps = 0;
        double simMs = 0;
        bool paused = _router?.Paused ?? false;
        if (!paused)
        {
            _accum = Math.Min(_accum + delta, 0.25);
            while (_accum >= TickSeconds && steps < MaxStepsPerFrame)
            {
                PlayerInput[] inputs = _bots != null ? _bots.Next(_world) : _router!.Gather(_world, _view.Camera, GetViewport());
                long s = Stopwatch.GetTimestamp();
                _world.Step(inputs);
                simMs += Ms(s);
                _accum -= TickSeconds;
                steps++;
            }
        }

        long uploadStart = Stopwatch.GetTimestamp();
        _view.Render(_world, (float)(_accum / TickSeconds));
        double uploadMs = Ms(uploadStart);
        double processMs = Ms(frameStart);

        // Renderer timings are for the previous frame; fine for averages.
        double renderCpu = RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewportRid);
        double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewportRid);

        if (_bench != null)
        {
            _bench.Record(delta, processMs, uploadMs, simMs, steps, renderCpu, gpu, _world.EnemyCount, _world.ProjectileCount);
            MaybeScreenshot(_bench.Elapsed);
            if (_bench.Done) FinishBench();
            return;
        }

        _elapsed += delta;
        MaybeScreenshot(_elapsed);
        UpdateOverlay(delta, simMs, steps, uploadMs, renderCpu, gpu);
    }

    // ------------------------------------------------------------------ play mode

    private static World NewPlayWorld()
    {
        var w = new World(Scenarios.Wave());
        for (int p = 0; p < World.MaxPlayers; p++) w.LeavePlayer(p); // players join by pressing A / Enter
        return w;
    }

    private void RestartPlayWorld()
    {
        var fresh = NewPlayWorld();
        for (int p = 0; p < World.MaxPlayers; p++)
            if (!_router!.Slots[p].Free) fresh.JoinPlayer(p);
        _world = fresh;
        GD.Print("[input] run restarted");
    }

    // ------------------------------------------------------------------ bench

    private void FinishBench()
    {
        Vector2I size = DisplayServer.WindowGetSize();
        string row = _bench!.SummaryRow(_args.Label, _adapter, $"{size.X}x{size.Y}", _args.Shadows);
        GD.Print(BenchRecorder.Header);
        GD.Print(row);
        if (_args.Out != null)
        {
            bool fresh = !File.Exists(_args.Out);
            File.AppendAllText(_args.Out, (fresh ? BenchRecorder.Header + "\n" : "") + row + "\n");
            _bench.WriteCsv(Path.ChangeExtension(_args.Out, null) + "-" + _args.Label + ".csv");
        }
        _world = null!; // stop processing
        GetTree().Quit(0);
    }

    private void MaybeScreenshot(double t)
    {
        if (_args.Screenshot == null || _screenshotTaken || t < _args.ScreenshotAt) return;
        _screenshotTaken = true;
        Image img = GetViewport().GetTexture().GetImage();
        Error err = img.SavePng(_args.Screenshot);
        GD.Print($"screenshot {(err == Error.Ok ? "saved" : "FAILED " + err)}: {_args.Screenshot}");
    }

    // ------------------------------------------------------------------ overlay

    private void BuildOverlay()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _overlay = new Label { Position = new Vector2(12, 8) };
        _overlay.AddThemeFontSizeOverride("font_size", 17);
        _overlay.AddThemeColorOverride("font_color", Colors.White);
        _overlay.AddThemeColorOverride("font_outline_color", Colors.Black);
        _overlay.AddThemeConstantOverride("outline_size", 5);
        layer.AddChild(_overlay);
        if (_bench != null) _overlay.Text = $"BENCH {_args.Label}: {_args.Enemies} enemies / {_args.Projectiles} projectiles";
    }

    private void UpdateOverlay(double delta, double simMs, int steps, double uploadMs, double renderCpu, double gpu)
    {
        _fpsTimer += delta;
        _fpsFrames++;
        _frameMsSum += delta * 1000.0;
        _simMsSum += simMs;
        _simTicksSum += steps;
        _uploadMsSum += uploadMs;
        if (_fpsTimer >= 0.5)
        {
            _stats = $"FPS {_fpsFrames / _fpsTimer:0}  frame {_frameMsSum / _fpsFrames:0.00} ms  sim {(_simTicksSum > 0 ? _simMsSum / _simTicksSum : 0):0.000} ms/tick  " +
                     $"upload {_uploadMsSum / _fpsFrames:0.000} ms  render CPU {renderCpu:0.00} ms  GPU {gpu:0.00} ms  " +
                     $"draw calls {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0}\n{_adapter}";
            _fpsTimer = 0;
            _fpsFrames = 0;
            _frameMsSum = _simMsSum = _uploadMsSum = 0;
            _simTicksSum = 0;
        }

        if (_frame % 6 != 0) return; // rebuild text ~10x per second
        var sb = new StringBuilder(_stats);
        sb.Append($"\nwave {_world.WaveIndex + 1}  {(_world.Config.WaveDurationTicks - _world.WaveTick) / 60.0:0}s left   enemies {_world.EnemyCount}   projectiles {_world.ProjectileCount}");
        if (_world.RunOver) sb.Append("   RUN OVER: press Start / Enter to restart");

        if (_router != null)
        {
            sb.Append("\n\nPress A (controller) or Enter (keyboard) to join. Back / Backspace to leave.");
            for (int p = 0; p < World.MaxPlayers; p++)
            {
                InputRouter.Slot s = _router.Slots[p];
                string state = s.Free ? "(free)" : s.Connected ? s.Name : s.Name + "  ** DISCONNECTED **";
                string hp = s.Free ? "" : _world.PlayerOut[p] ? "  OUT until wave end" : $"  HP {_world.PlayerHp[p]:0}";
                string aim = s.Free ? "" : _world.PlayerAiming[p] ? "  aiming" : "  aim idle (fallback)";
                sb.Append($"\nP{p + 1}: {state}{hp}{aim}");
            }
            if (_router.Paused)
                sb.Append("\n\nPAUSED: reconnect the controller, press A on another controller to take over, or Start / Esc to drop the player.");
            sb.Append("\n\nInput log:");
            foreach (string line in _router.Log) sb.Append("\n  ").Append(line);
        }
        _overlay.Text = sb.ToString();
    }

    private static double Ms(long since) => (Stopwatch.GetTimestamp() - since) * 1000.0 / Stopwatch.Frequency;
}
