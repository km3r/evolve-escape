using System;
using System.Runtime.InteropServices;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Walking skeleton (M0 Issue 2): steps the sim at a fixed 60 Hz and draws player 1 as a dot.
///   godot --path game/client                          window: the dot walks right and left
///   godot --headless --path game/client -- --selftest exit code 0 = pass
/// </summary>
public partial class Main : Node3D
{
    private readonly PlayerCommand[] _commands = new PlayerCommand[SimConstants.MaxPlayers];
    private World _world = null!;
    private MeshInstance3D _dot = null!;
    private double _accumulator, _elapsed;
    private string? _screenshotPath;
    private double _screenshotAt = 1.5;

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            GetTree().Quit(SelfTest());
            return;
        }

        // --screenshot <path> [--screenshot-at <seconds>]: save one frame for agents to look at.
        int s = Array.IndexOf(args, "--screenshot");
        if (s >= 0 && s + 1 < args.Length) _screenshotPath = args[s + 1];
        int sa = Array.IndexOf(args, "--screenshot-at");
        if (sa >= 0 && sa + 1 < args.Length) _screenshotAt = double.Parse(args[sa + 1], System.Globalization.CultureInfo.InvariantCulture);

        _world = new World(playerCount: 1);
        BuildScene();
        GD.Print($"Evolve skeleton | runtime {RuntimeInformation.FrameworkDescription} | {RenderingServer.GetVideoAdapterName()}");
    }

    public override void _Process(double delta)
    {
        if (_world == null) return;

        _accumulator = Math.Min(_accumulator + delta, 0.25);
        while (_accumulator >= SimConstants.TickSeconds)
        {
            SkeletonInput.Fill(_world.Tick, _commands);
            _world.Step(_commands);
            _accumulator -= SimConstants.TickSeconds;
        }

        // Interpolate between the last two ticks. Sim (x, y) maps to Godot (x, 0, -y).
        float a = (float)(_accumulator / SimConstants.TickSeconds);
        var (px, py) = _world.PreviousPosition(0);
        var (x, y) = _world.Position(0);
        _dot.Position = new Vector3(px + (x - px) * a, 0.5f, -(py + (y - py) * a));

        _elapsed += delta;
        if (_screenshotPath != null && _elapsed >= _screenshotAt)
        {
            Error err = GetViewport().GetTexture().GetImage().SavePng(_screenshotPath);
            GD.Print($"screenshot {(err == Error.Ok ? "saved" : "FAILED " + err)}: {_screenshotPath}");
            _screenshotPath = null;
        }
    }

    private void BuildScene()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.08f, 0.09f, 0.11f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.8f, 0.85f, 0.9f),
                AmbientLightEnergy = 0.5f,
            },
        });

        var sun = new DirectionalLight3D();
        AddChild(sun);
        sun.RotationDegrees = new Vector3(-60f, 30f, 0f);

        // Placeholder camera; the style-guide camera (orthographic, 60°, hard wall) is M0 Issue 9.
        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 28.6f, Current = true };
        AddChild(camera);
        camera.RotationDegrees = new Vector3(-60f, 0f, 0f);
        camera.Position = new Vector3(0f, 25f, 14.4f);

        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(46f, 33f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.25f, 0.21f) },
        });

        _dot = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.5f, Height = 1f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.55f, 1f) },
        };
        AddChild(_dot);
    }

    /// <summary>Headless engine smoke test: the sim runs inside Godot's runtime and the dot moves.</summary>
    private static int SelfTest()
    {
        GD.Print($"SELFTEST runtime: {RuntimeInformation.FrameworkDescription}");
        var world = new World(playerCount: 1);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 10 * SimConstants.TickRate; t++)
        {
            SkeletonInput.Fill(world.Tick, commands);
            world.Step(commands);
        }
        var (x, _) = world.Position(0);
        bool ok = world.Tick == 600 && MathF.Abs(x - 12f) < 0.01f;
        GD.Print($"{(ok ? "PASS" : "FAIL")}  skeleton world: P1 x = {x:0.00} after {world.Tick} ticks (expected 12.00)");
        GD.Print(ok ? "SELFTEST PASS" : "SELFTEST FAIL");
        return ok ? 0 : 1;
    }
}
