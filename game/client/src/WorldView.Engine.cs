using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// <c>renderer/engine</c> (long-lift.md, build step 1; the warehouse kit's winch): a lift engine from <see cref="World.Guarded"/>. A row of
/// lamps along its front is its health (playtest 2026-12-26: "wasn't sure how much health"), and its movement says the same: the flywheel spins while it runs, slows and rocks while it is being cut, smokes when it is nearly done, and
/// slumps with a still, dark wheel when it stops. Also the lit landing on the side enemies are boarding from.
/// </summary>
public sealed partial class WorldView
{
    private const int SmokePuffs = 6, Lamps = 10;

    private sealed class EngineView
    {
        public required Node3D Root, Body;
        public (float X, float Y) At;
        public required Node3D Wheel;
        public required StandardMaterial3D Glow;
        public Vector3 WheelAt;
        public Node3D[] Pistons = [];
        public float PistonY;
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
        IReadOnlyList<GuardedState> all = w.Guarded.Count > 0 ? w.Guarded : SpareEngines(w);
        bool same = _engines.Count == all.Count;
        for (int i = 0; same && i < all.Count; i++) same = _engines[i].At == (all[i].X, all[i].Y);
        if (!same)
        {
            foreach (EngineView v in _engines) v.Root.QueueFree();
            _engines.Clear();
            foreach (GuardedState g in all) _engines.Add(BuildEngine(g, health: w.Guarded.Count > 0));
        }
        (int docked, float winding) = DockedAt(w, all);
        for (int i = 0; i < _engines.Count; i++) MoveEngine(_engines[i], all[i], w, dt, i == docked ? winding : 0f);
        if (_shaft == null) LandingLights(w); // a stage with a shaft lights the landing itself (WorldView.Stage.cs)
    }

    /// <summary>Engines that are only places in a boss's room (feature/bay-engine): no HP, so no lamps, and always running.</summary>
    private List<GuardedState> SpareEngines(World w)
    {
        _spares.Clear();
        foreach (ArenaFeature f in w.Features)
            if (f.Solid && FeatureRenderer(f.Kind) == FeatureRenderers.Engine)
                _spares.Add(new GuardedState { X = f.CenterX, Y = f.CenterY, HalfW = (f.MaxX - f.MinX) / 2f, HalfD = (f.MaxY - f.MinY) / 2f, Hp = 1f, MaxHp = 1f, Running = true, LastHurt = -1, SafeUntil = 0 });
        return _spares;
    }

    private readonly List<GuardedState> _spares = [];

    /// <summary>The engine a boss sits on and how far it has wound itself up (0-1).</summary>
    private static (int Index, float Winding) DockedAt(World w, IReadOnlyList<GuardedState> all)
    {
        if (all.Count == 0 || w.BossBar is not BossBarView bar || w.FindEnemy(bar.EnemyId) is not EnemyState boss) return (-1, 0f);
        float winding = w.BossChannel(bar.EnemyId, Evolve.Core.Content.EngineChannels.Winding);
        if (winding <= 0f) return (-1, 0f);
        int best = 0;
        for (int i = 1; i < all.Count; i++) if (all[i].Edge(boss.X, boss.Y).Distance < all[best].Edge(boss.X, boss.Y).Distance) best = i;
        return (best, winding);
    }

    private static StandardMaterial3D Metal(string hex, bool outline = false) => new()
    {
        AlbedoColor = new Color(hex), DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        NextPass = outline ? new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader") } : null,
    };

    private EngineView BuildEngine(in GuardedState g, bool health)
    {
        float wd = g.HalfW * 2f, dp = g.HalfD * 2f;
        var root = new Node3D { Position = new Vector3(g.X, 0f, -g.Y) };
        var body = new Node3D();
        root.AddChild(body);
        void Box(Vector3 size, Vector3 at, Material m) => body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = at, MaterialOverride = m });
        StandardMaterial3D dark = Metal("#474B55");
        // The model is an old winch, 7 x 5 (art-src/stage-kit/warehouse-kit.json): its wheel lies flat, facing the camera, and two pistons pump.
        Node3D wheel = new();
        PresentationEntry? look = Presentation.Entries.FirstOrDefault(e => e.Renderer == FeatureRenderers.Engine);
        var pistons = new List<Node3D>();
        if (look?.Model is string path && GD.Load<Resource>(path) is PackedScene scene)
        {
            var model = (Node3D)scene.Instantiate();
            model.Scale = new Vector3(wd / 7f, dp / 5f, dp / 5f);
            foreach (Node n in model.FindChildren("*", "MeshInstance3D", true, false))
            {
                if (n is not MeshInstance3D { Mesh: not null } mi) continue;
                mi.Mesh = Presentation.StyledPart(mi.Mesh, look.Id);
                string part = mi.Name;
                if (part == "wheel") wheel = mi;
                else if (part.StartsWith("piston", StringComparison.Ordinal)) pistons.Add(mi);
            }
            body.AddChild(model);
        }
        if (wheel.GetParent() == null) body.AddChild(wheel);
        const float r = 1.88f; // the wheel's own size: these two ride on it
        var glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.White };
        wheel.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.26f, BottomRadius = 0.26f, Height = 0.1f, RadialSegments = 12 }, Position = new Vector3(0f, 0.24f, 0f), MaterialOverride = glow });
        wheel.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.34f, 0.1f, 0.34f) }, Position = new Vector3(r, 0.17f, 0f), MaterialOverride = glow }); // one bright mark, so the turn shows
        // Its health: lamps along the front edge, going out from the right.
        var lamps = new MeshInstance3D[health ? Lamps : 0];
        float cell = wd * 0.92f / Lamps;
        if (health) Box(new Vector3(wd * 0.95f, 0.2f, 0.72f), new Vector3(0f, 0.62f, dp / 2f - 0.42f), dark);
        for (int i = 0; i < lamps.Length; i++)
        {
            lamps[i] = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(cell * 0.74f, 0.14f, 0.46f) }, Position = new Vector3((i - (Lamps - 1) / 2f) * cell, 0.76f, dp / 2f - 0.42f),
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
        return new EngineView { At = (g.X, g.Y), Root = root, Body = body, Wheel = wheel, WheelAt = wheel.Rotation, Pistons = [.. pistons], PistonY = pistons.Count > 0 ? pistons[0].Position.Y : 0f, Glow = glow, Smoke = smoke, Lamps = lamps };
    }

    private void MoveEngine(EngineView v, in GuardedState g, World w, float dt, float winding = 0f)
    {
        float health = g.MaxHp > 0f ? Math.Clamp(g.Hp / g.MaxHp, 0f, 1f) : 0f;
        bool cut = g.Running && g.LastHurt >= 0 && w.Tick - g.LastHurt < 40, bad = g.Running && health < 0.4f;
        float want = g.Running ? 0.25f + 0.75f * health + 2.2f * winding : 0f; // a boss on it drives it faster and faster
        v.Speed += (want - v.Speed) * Math.Min(1f, dt * (g.Running ? 3f : 1.5f));
        v.Slump += ((g.Running ? 0f : 1f) - v.Slump) * Math.Min(1f, dt * 4f);
        v.Angle = (v.Angle + dt * v.Speed * 7f) % MathF.Tau;
        v.Wheel.Rotation = v.WheelAt + new Vector3(0f, -v.Angle, 0f);
        for (int i = 0; i < v.Pistons.Length; i++) // one up, one down, twice a turn
            v.Pistons[i].Position = v.Pistons[i].Position with { Y = v.PistonY + 0.24f * MathF.Sin(v.Angle * 2f + i * MathF.PI) };
        float t = (float)_time, shake = A11y.ReducedMotion ? 0f : winding > 0f ? 0.012f + 0.06f * winding * winding : cut ? bad ? 0.09f : 0.045f : 0f;
        v.Body.Rotation = new Vector3(0.10f * v.Slump + shake * MathF.Sin(t * 31f), 0f, 0.14f * v.Slump + (bad ? 0.05f : 0f) + shake * MathF.Cos(t * 23f));
        v.Body.Position = new Vector3(0f, -0.12f * v.Slump, 0f);
        float bright = g.Running ? w.Tick < g.SafeUntil ? 1f : 0.35f + 0.55f * health : 0.12f;
        v.Glow.AlbedoColor = new Color(bright, bright, bright * 0.95f).Lerp(HostileColor, winding * 0.8f);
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
