using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// <c>renderer/engine</c> (long-lift.md, build step 1; a stand-in look): a lift engine from <see cref="World.Guarded"/>. A row of
/// lamps along its front is its health (playtest 2026-12-26: "wasn't sure how much health"), and its movement says the same: the flywheel spins while it runs, slows and rocks while it is being cut, smokes when it is nearly done, and
/// slumps with a still, dark wheel when it stops. Also the lit landing on the side enemies are boarding from.
/// </summary>
public sealed partial class WorldView
{
    private const int SmokePuffs = 6, Lamps = 10;

    private sealed class EngineView
    {
        public required Node3D Root, Body;
        public required Node3D Wheel;
        public required StandardMaterial3D Glow;
        public MeshInstance3D[] Smoke = [], Lamps = [];
        public float Angle, Speed = 1f, Slump;
    }

    private readonly List<EngineView> _engines = [];
    private readonly List<MeshInstance3D> _landingLights = [];
    private StandardMaterial3D? _landingMat;
    private double _landingAt;
    private (float X, float Y) _landingFirst = (float.NaN, 0f);
    private double _engineTime;

    private void RenderEngines(World w)
    {
        float dt = (float)Math.Clamp(_time - _engineTime, 0.0, 0.1);
        _engineTime = _time;
        if (_engines.Count != w.Guarded.Count)
        {
            foreach (EngineView v in _engines) v.Root.QueueFree();
            _engines.Clear();
            foreach (GuardedState g in w.Guarded) _engines.Add(BuildEngine(g));
        }
        for (int i = 0; i < _engines.Count; i++) MoveEngine(_engines[i], w.Guarded[i], w, dt);
        LandingLights(w);
    }

    private static StandardMaterial3D Metal(string hex, bool outline = false) => new()
    {
        AlbedoColor = new Color(hex), DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        NextPass = outline ? new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader") } : null,
    };

    private EngineView BuildEngine(in GuardedState g)
    {
        float wd = g.HalfW * 2f, dp = g.HalfD * 2f, tall = MathF.Max(1f, dp / 3f * 0.8f); // a bigger engine is taller too
        var root = new Node3D { Position = new Vector3(g.X, 0f, -g.Y) };
        var body = new Node3D();
        root.AddChild(body);
        void Box(Vector3 size, Vector3 at, Material m) => body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = at, MaterialOverride = m });
        StandardMaterial3D shell = Metal("#C9C0AE", outline: true), dark = Metal("#4A5563"), steel = Metal("#7E8794", outline: true);
        Box(new Vector3(wd, 0.35f, dp), new Vector3(0f, 0.18f, 0f), dark);
        Box(new Vector3(wd * 0.86f, 0.9f * tall, dp * 0.42f), new Vector3(0f, 0.3f + 0.45f * tall, -dp * 0.24f), shell);
        foreach (float side in new[] { -1f, 1f })
            body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.28f * tall, BottomRadius = 0.28f * tall, Height = 1.5f * tall, RadialSegments = 10 }, Position = new Vector3(side * wd * 0.36f, 0.25f + 0.75f * tall, -dp * 0.24f), MaterialOverride = steel });
        // The wheel lies flat, facing the camera: the one part that moves, and the biggest.
        float r = MathF.Min(wd, dp) * 0.44f;
        var wheel = new Node3D { Position = new Vector3(0f, 0.42f + 0.9f * tall, -dp * 0.04f) };
        wheel.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = r * 0.78f, OuterRadius = r, Rings = 24, RingSegments = 6 }, MaterialOverride = steel });
        for (int k = 0; k < 3; k++)
            wheel.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(r * 1.7f, 0.12f, 0.2f) }, Rotation = new Vector3(0f, k * MathF.PI / 3f, 0f), MaterialOverride = steel });
        var glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.White };
        wheel.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r * 0.24f, BottomRadius = r * 0.24f, Height = 0.22f, RadialSegments = 12 }, MaterialOverride = glow });
        wheel.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.34f, 0.2f, 0.34f) }, Position = new Vector3(r * 0.88f, 0.05f, 0f), MaterialOverride = glow }); // one bright mark, so the turn shows
        body.AddChild(wheel);
        // Its health: lamps along the front edge, going out from the right.
        var lamps = new MeshInstance3D[Lamps];
        float cell = wd * 0.92f / Lamps;
        Box(new Vector3(wd * 0.95f, 0.2f, 0.72f), new Vector3(0f, 0.4f, dp / 2f - 0.42f), dark);
        for (int i = 0; i < Lamps; i++)
        {
            lamps[i] = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(cell * 0.74f, 0.14f, 0.46f) }, Position = new Vector3((i - (Lamps - 1) / 2f) * cell, 0.54f, dp / 2f - 0.42f),
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.White }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            body.AddChild(lamps[i]);
        }
        var smoke = new MeshInstance3D[SmokePuffs];
        for (int i = 0; i < smoke.Length; i++)
        {
            smoke[i] = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 }, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.12f, 0.14f, 0.6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            };
            root.AddChild(smoke[i]);
        }
        _root.AddChild(root);
        return new EngineView { Root = root, Body = body, Wheel = wheel, Glow = glow, Smoke = smoke, Lamps = lamps };
    }

    private void MoveEngine(EngineView v, in GuardedState g, World w, float dt)
    {
        float health = g.MaxHp > 0f ? Math.Clamp(g.Hp / g.MaxHp, 0f, 1f) : 0f;
        bool cut = g.Running && g.LastHurt >= 0 && w.Tick - g.LastHurt < 40, bad = g.Running && health < 0.4f;
        float want = g.Running ? 0.25f + 0.75f * health : 0f;
        v.Speed += (want - v.Speed) * Math.Min(1f, dt * (g.Running ? 3f : 1.5f));
        v.Slump += ((g.Running ? 0f : 1f) - v.Slump) * Math.Min(1f, dt * 4f);
        v.Angle = (v.Angle + dt * v.Speed * 7f) % MathF.Tau;
        v.Wheel.Rotation = new Vector3(0f, -v.Angle, 0f);
        float t = (float)_time, shake = A11y.ReducedMotion ? 0f : cut ? bad ? 0.09f : 0.045f : 0f;
        v.Body.Rotation = new Vector3(0.10f * v.Slump + shake * MathF.Sin(t * 31f), 0f, 0.14f * v.Slump + (bad ? 0.05f : 0f) + shake * MathF.Cos(t * 23f));
        v.Body.Position = new Vector3(0f, -0.12f * v.Slump, 0f);
        float bright = g.Running ? w.Tick < g.SafeUntil ? 1f : 0.35f + 0.55f * health : 0.12f;
        v.Glow.AlbedoColor = new Color(bright, bright, bright * 0.95f);
        int lit = g.Running ? Math.Max(1, (int)MathF.Ceiling(health * Lamps - 0.01f)) : (int)(g.Restart * Lamps); // stopped: they fill as you start it
        for (int i = 0; i < v.Lamps.Length; i++)
        {
            float on = i >= lit ? 0.07f : !cut || i < lit - 1 || A11y.ReducedMotion || _time % 0.24 < 0.12 ? 0.95f : 0.35f; // the lamp being lost flickers
            ((StandardMaterial3D)v.Lamps[i].MaterialOverride).AlbedoColor = new Color(on, on, on * 0.92f);
        }
        bool smoking = bad || !g.Running && v.Slump < 0.98f;
        for (int i = 0; i < v.Smoke.Length; i++)
        {
            MeshInstance3D puff = v.Smoke[i];
            puff.Visible = smoking;
            if (!smoking) continue;
            float k = (t * 0.6f + i / (float)v.Smoke.Length) % 1f;
            puff.Position = new Vector3(MathF.Sin(i * 2.4f) * 0.5f, 1.4f + k * 2.2f, -g.HalfD * 0.4f + MathF.Cos(i * 1.7f) * 0.3f - k * 0.8f);
            puff.Scale = Vector3.One * (0.5f + k * 1.1f);
            puff.Transparency = k;
        }
    }

    /// <summary>The landing the lift is passing: a pale strip of light along that edge, bright as it opens.</summary>
    private void LandingLights(World w)
    {
        IReadOnlyList<(float X, float Y)> at = w.Guarded.Count > 0 && !w.InBreak ? w.CalledSpawns : [];
        while (_landingLights.Count < at.Count)
        {
            _landingMat ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(1f, 0.97f, 0.88f, 0.6f) };
            var bar = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One }, MaterialOverride = _landingMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _root.AddChild(bar);
            _landingLights.Add(bar);
        }
        for (int i = 0; i < _landingLights.Count; i++) _landingLights[i].Visible = i < at.Count;
        if (at.Count == 0) return;
        if (at[0] != _landingFirst) (_landingFirst, _landingAt) = (at[0], _time);
        float since = (float)(_time - _landingAt);
        _landingMat!.AlbedoColor = _landingMat.AlbedoColor with { A = 0.3f + 0.5f * Math.Clamp(1.4f - since, 0f, 1f) };
        for (int i = 0; i < at.Count; i++)
        {
            (float x, float y) = at[i];
            bool side = MathF.Abs(x) / w.Arena.HalfWidth > MathF.Abs(y) / w.Arena.HalfDepth;
            _landingLights[i].Position = side ? new Vector3(MathF.Sign(x) * (w.Arena.HalfWidth - 0.3f), 0.05f, -y) : new Vector3(x, 0.05f, -MathF.Sign(y) * (w.Arena.HalfDepth - 0.3f));
            _landingLights[i].Scale = side ? new Vector3(0.5f, 0.06f, 4.4f) : new Vector3(5.2f, 0.06f, 0.5f);
        }
    }
}
