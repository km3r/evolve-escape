using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Dressing for an arena (<see cref="DressingDef"/>, docs/art/warehouse-look.md): the floor's style and painted light, edge pieces
/// such as a guard rail, props outside the play area, old floor paint, the room's light, and the lift shaft that slides past
/// the deck. Presentation only: the play area and every obstacle are the sim's.
/// </summary>
public sealed partial class WorldView
{
    private sealed class ShaftView
    {
        public required ShaderMaterial Beams;
        public float Climbed, Speed;
        public readonly Dictionary<string, Landing> Landings = [];
    }

    /// <summary>One warehouse floor the lift passes: level with the deck while enemies board from it, then left behind below.</summary>
    private sealed class Landing
    {
        public required Node3D Root;
        public required ShaderMaterial Spill;
        public float Down = Gone, Light;
        public const float Gone = 14f;
    }

    private static readonly Color PaintColor = new("#A39C86"); // old road paint: pale, never yellow (gold is pickups, Shock)
    private ShaftView? _shaft;
    private double _shaftTime;
    private (Color Ambient, float AmbientEnergy, Color Sun, float SunEnergy, Color Back)? _plainLight;

    /// <summary>The kit's light, or the game's neutral one. The menu scene lights itself.</summary>
    private void StageLighting(StageLight? light)
    {
        if (Cinematic) return;
        _plainLight ??= (_env!.AmbientLightColor, _env.AmbientLightEnergy, Sun.LightColor, Sun.LightEnergy, _env.BackgroundColor);
        (Color ambient, float ambientEnergy, Color sun, float sunEnergy, Color back) = light == null ? _plainLight.Value
            : (new Color(light.Ambient), light.AmbientEnergy, new Color(light.Sun), light.SunEnergy, new Color(light.Background));
        _env!.AmbientLightColor = ambient;
        _env.AmbientLightEnergy = ambientEnergy;
        Sun.LightColor = sun;
        Sun.LightEnergy = sunEnergy;
        _env.BackgroundColor = back;
        _env.FogEnabled = false;
    }

    private ShaderMaterial StageFloor(FloorDef floor, DressingDef? stage)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/stage_floor.gdshader") };
        m.SetShaderParameter("plates", floor.Style == "plates");
        m.SetShaderParameter("stain_color", new Color(floor.Stain));
        m.SetShaderParameter("wear", floor.Wear);
        m.SetShaderParameter("half_size", new Vector2(_arenaW / 2f, _arenaD / 2f));
        if (stage == null) return m;
        int n = Math.Min(stage.Pools.Count, DressingDef.MaxPools);
        var pools = new Vector4[DressingDef.MaxPools];
        for (int i = 0; i < n; i++) pools[i] = new Vector4(stage.Pools[i].X, -stage.Pools[i].Y, stage.Pools[i].Radius, stage.Pools[i].Strength);
        m.SetShaderParameter("pools", pools);
        m.SetShaderParameter("pool_count", n);
        if (stage.Skylight is StagePool sky)
        {
            m.SetShaderParameter("skylight", new Vector4(sky.X, -sky.Y, sky.W, sky.D));
            m.SetShaderParameter("skylight_strength", sky.Strength);
        }
        return m;
    }

    /// <summary>A side's edge from one kit piece, its front to the play area. The camera's side is lower, so it hides nobody.</summary>
    private bool EdgePieces(Mesh mesh, string side, float segment)
    {
        bool alongX = side is "north" or "south";
        float length = alongX ? _arenaW : _arenaD, sign = side is "north" or "east" ? 1f : -1f, low = side != "south" ? 1f : mesh.GetAabb().Size.Z < 0.99f || mesh.GetAabb().Size.Y < 1.1f ? 0.65f : 0.25f; // a rail is thin: it may stand taller than a wall
        float yaw = side switch { "north" => 0f, "south" => 180f, "west" => 90f, _ => -90f };
        int n = Math.Max(1, (int)MathF.Round(length / segment));
        float seg = length / n;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = n };
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Basis.FromScale(new Vector3(seg / segment, low, 1f));
        for (int k = 0; k < n; k++)
        {
            float along = -length / 2f + seg * (k + 0.5f);
            mm.SetInstanceTransform(k, new Transform3D(turn, alongX
                ? new Vector3(along, 0f, -sign * (_arenaD / 2f + 0.5f)) : new Vector3(sign * (_arenaW / 2f + 0.5f), 0f, along)));
        }
        _arena!.AddChild(new MultiMeshInstance3D { Multimesh = mm });
        return true;
    }

    private void DressStage(DressingDef? stage, Func<string, Mesh?> piece)
    {
        if (stage == null) return;
        foreach (StageProp p in stage.Props)
            if (piece(p.Piece) is Mesh mesh) _arena!.AddChild(Prop(mesh, new Vector3(p.X, 0f, -p.Y), p.Yaw, p.Scale));
        if (stage.Marks.Count > 0)
        {
            var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/floor_paint.gdshader"), RenderPriority = -9 };
            paint.SetShaderParameter("tint", PaintColor);
            foreach (StageMark m in stage.Marks)
            {
                var turn = new Basis(Vector3.Up, Mathf.DegToRad(m.Yaw));
                var at = new Vector3(m.X, 0.008f, -m.Y);
                if (m.Text == null)
                    _arena!.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(m.W, m.D) }, MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = new Transform3D(turn, at) });
                else // a Label3D: TextMesh can't cut this font's overlapping outlines
                    _arena!.AddChild(new Label3D { Text = m.Text, Font = Ui.Theme.Bold, FontSize = 96, OutlineSize = 0, PixelSize = m.D / 68f, Modulate = new Color(PaintColor, 0.2f), RenderPriority = -9, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = new Transform3D(turn * new Basis(Vector3.Right, -Mathf.Pi / 2f), at) });
            }
        }
        if (stage.Outside == "shaft" && !Cinematic) BuildShaft(piece);
    }

    private static MeshInstance3D Prop(Mesh mesh, Vector3 at, float yaw, float scale) =>
        new() { Mesh = mesh, Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Basis.FromScale(Vector3.One * scale), at) };

    private void BuildShaft(Func<string, Mesh?> piece)
    {
        float hw = _arenaW / 2f, hd = _arenaD / 2f;
        // Everything below the deck sinks into the dark; nothing at deck height or above is touched.
        _env!.FogEnabled = true;
        _env.FogMode = Godot.Environment.FogModeEnum.Exponential;
        _env.FogDensity = 0f;
        _env.FogSkyAffect = 0f;
        _env.FogLightColor = _env.BackgroundColor;
        _env.FogLightEnergy = 1f;
        _env.FogSunScatter = 0f;
        _env.FogHeight = -0.6f;
        _env.FogHeightDensity = 0.13f;
        // The deck is a thing with a thickness, not a sheet: its front beam is what the camera sees of that.
        _arena!.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(_arenaW + 2f, 0.9f, _arenaD + 2f) }, Position = new Vector3(0f, -0.47f, 0f), MaterialOverride = Metal("#4A4E50") });
        _arena.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(_arenaW + 2.2f, 0.16f, _arenaD + 2.2f) }, Position = new Vector3(0f, -0.62f, 0f), MaterialOverride = Metal("#6B4632") });
        if (piece("post") is Mesh post)
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f }) _arena.AddChild(Prop(post, new Vector3(sx * (hw + 1.9f), -0.4f, sz * (hd + 1.6f)), sx > 0 ? 90f : -90f, 1f));

        // Ring beams, brackets and pipes: one MultiMesh, slid down in its shader. Rows are far apart, so nothing flickers.
        var boxes = new List<(Vector3 Size, Vector3 At, float Phase, float Top)>();
        const int rows = 2;
        for (int i = 0; i < rows; i++)
        {
            float ph = i / (float)rows;
            boxes.Add((new Vector3(_arenaW + 26f, 0.8f, 0.9f), new Vector3(0f, 0f, -hd - 5f), ph, 3f));
            boxes.Add((new Vector3(_arenaW + 26f, 0.8f, 0.9f), new Vector3(0f, 0f, hd + 4.2f), ph, -1.2f));
            foreach (float s in new[] { -1f, 1f })
                for (int k = -1; k <= 1; k += 2)
                    boxes.Add((new Vector3(4.4f, 0.8f, 1.3f), new Vector3(s * (hw + 5.6f), 0f, k * 7f), ph + 0.08f * k, 2f));
        }
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new BoxMesh { Size = Vector3.One }, InstanceCount = boxes.Count };
        for (int i = 0; i < boxes.Count; i++)
        {
            mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(boxes[i].Size), boxes[i].At));
            mm.SetInstanceCustomData(i, new Color(boxes[i].Phase, boxes[i].Top, 0f));
        }
        mm.CustomAabb = new Aabb(new Vector3(-hw - 20f, -20f, -hd - 20f), new Vector3(_arenaW + 40f, 30f, _arenaD + 40f));
        var beams = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shaft.gdshader") };
        _arena.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = beams, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _shaft = new ShaftView { Beams = beams };
        foreach (string side in DressingDef.Sides) _shaft.Landings[side] = BuildLanding(side, piece);
    }

    private Landing BuildLanding(string side, Func<string, Mesh?> piece)
    {
        float hw = _arenaW / 2f, hd = _arenaD / 2f;
        bool alongX = side is "north" or "south";
        float width = alongX ? 18f : 14f, off = (alongX ? hd : hw) + 1.3f;
        // Built facing +z (toward the deck), then turned to its side.
        var root = new Node3D { Visible = false, Rotation = new Vector3(0f, Mathf.DegToRad(side switch { "north" => 0f, "south" => 180f, "west" => 90f, _ => -90f }), 0f) };
        void Add(string role, float x, float back, float yaw)
        {
            if (piece(role) is Mesh m) root.AddChild(Prop(m, new Vector3(x, 0f, -off - back), yaw, 1f));
        }
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(width, 0.5f, 7f) }, Position = new Vector3(0f, -0.26f, -off - 3.5f), MaterialOverride = Metal("#57544E") });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(width, 0.3f, 0.3f) }, Position = new Vector3(0f, -0.12f, -off - 0.1f), MaterialOverride = Metal("#8A5236") });
        Add("rack", -width / 2f + 2.2f, 3.4f, 0f);
        Add("rack", width / 2f - 2.2f, 3.4f, 0f);
        Add("drums", -width / 2f + 5.2f, 3.2f, 20f);
        Add("breakable", width / 2f - 5.4f, 2.2f, -12f);
        Add("crate", width / 2f - 4.9f, 4.2f, 30f);
        if (side != "south") Add("door", 0f, 5f, 0f); // tall: on the camera's side it would stand over the deck
        // The light it throws onto the deck: the cue for where they come from.
        var spill = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/light_wash.gdshader"), RenderPriority = -7 };
        spill.SetShaderParameter("tint", new Color("#E8D3A8"));
        spill.SetShaderParameter("strength", 0f);
        var quad = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(width, 8f) }, Position = new Vector3(0f, 0.016f, 4f - off + 1.3f), MaterialOverride = spill, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var holder = new Node3D { Rotation = root.Rotation };
        holder.AddChild(quad);
        _arena!.AddChild(holder); // stays on the deck while the landing sinks
        _arena.AddChild(root);
        return new Landing { Root = root, Spill = spill };
    }

    /// <summary>The shaft slides past at the lift's speed: a stopped engine stops it, which is the biggest sign there is.</summary>
    private void RenderShaft(World w)
    {
        float dt = (float)Math.Clamp(_time - _shaftTime, 0.0, 0.1);
        _shaftTime = _time;
        if (_shaft is not ShaftView s) return;
        int running = 0;
        foreach (GuardedState g in w.Guarded) running += g.Running ? 1 : 0;
        float want = w.InBreak ? 0f : w.Guarded.Count == 0 ? 0.6f : running / (float)w.Guarded.Count;
        s.Speed += (want - s.Speed) * Math.Min(1f, dt * 2.5f);
        s.Climbed += s.Speed * ClimbSpeed * dt;
        s.Beams.SetShaderParameter("scroll", s.Climbed);

        IReadOnlyList<(float X, float Y)> at = w.Guarded.Count > 0 && !w.InBreak ? w.CalledSpawns : [];
        foreach ((string side, Landing l) in s.Landings)
        {
            bool called = false;
            foreach ((float x, float y) in at) called |= SideOf(x, y) == side;
            if (called && l.Down > 3f) l.Down = 0f; // the next floor comes level
            l.Down = Math.Min(Landing.Gone, l.Down + (called ? 0.12f : ClimbSpeed) * s.Speed * dt);
            l.Light += ((called ? 1f : 0f) - l.Light) * Math.Min(1f, dt * 3f);
            l.Root.Visible = l.Down < Landing.Gone;
            l.Root.Position = new Vector3(0f, -0.1f - l.Down, 0f);
            l.Spill.SetShaderParameter("strength", 0.17f * l.Light);
        }
    }

    /// <summary>Metres a second the shaft goes by at full speed: slow, so it is never taken for a warning.</summary>
    private const float ClimbSpeed = 1.6f;

    private string SideOf(float x, float y) =>
        MathF.Abs(x) / _arenaW > MathF.Abs(y) / _arenaD ? x > 0f ? "east" : "west" : y > 0f ? "north" : "south";
}
