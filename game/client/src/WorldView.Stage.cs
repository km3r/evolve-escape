using System;
using System.Collections.Generic;
using System.Linq;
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
    private static readonly Color PaintColor = new("#A39C86"); // old road paint: pale, never yellow (gold is pickups, Shock)
    private ShaderMaterial? _stageFloor;
    private readonly List<(Node3D Node, float Speed)> _spinners = [];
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
        _lastLight = 0f;
    }

    private ShaderMaterial StageFloor(FloorDef floor, DressingDef? stage)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/stage_floor.gdshader") };
        m.SetShaderParameter("plates", floor.Style == "plates");
        m.SetShaderParameter("stain_color", new Color(floor.Stain));
        m.SetShaderParameter("wear", floor.Wear);
        m.SetShaderParameter("half_size", new Vector2(_arenaW / 2f, _arenaD / 2f));
        _stageFloor = m;
        if (stage == null) return m;
        var grates = new Vector4[DressingDef.MaxGrates];
        int ng = Math.Min(stage.Grates.Count, grates.Length);
        for (int i = 0; i < ng; i++) grates[i] = new Vector4(stage.Grates[i].X, -stage.Grates[i].Y, stage.Grates[i].W, stage.Grates[i].D);
        m.SetShaderParameter("grates", grates);
        m.SetShaderParameter("grate_count", ng);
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

    private const float Rim = 1f, BuildingRim = 10f, DeckThick = 0.9f;

    /// <summary>
    /// The floor, laid in rectangles round every gap, and running on under the edge pieces (far on inside a building). Round a gap or a
    /// shaft it has a thickness, so an open edge looks like one.
    /// </summary>
    private void LayFloor(ArenaLayout layout, DressingDef stage, ShaderMaterial floor)
    {
        bool building = stage.Outside == "building";
        float hw = _arenaW / 2f, hd = _arenaD / 2f, rim = building ? BuildingRim : Rim;
        var holes = new List<(float X0, float Z0, float X1, float Z1)>();
        for (int i = 0; i < layout.Obstacles.Count && i < layout.Looks.Count; i++)
        {
            if (layout.Looks[i] != DressingDef.Gap) continue;
            Rect r = layout.Obstacles[i];
            // The rim's metre of floor stays, except where the gap runs out through the arena's side.
            float Out(float at, float half, float sign) => MathF.Abs(at) > half - 0.01f ? at + sign * (Rim + 1f) : at - sign * Rim;
            holes.Add((Out(r.MinX, hw, -1f), -Out(r.MaxY, hd, 1f), Out(r.MaxX, hw, 1f), -Out(r.MinY, hd, -1f)));
        }
        foreach (StagePool p in stage.Pits) holes.Add((p.X - p.W / 2f, -p.Y - p.D / 2f, p.X + p.W / 2f, -p.Y + p.D / 2f));
        bool thick = stage.Outside == "shaft" || holes.Count > 0;
        if (thick && !Cinematic) DepthFog();

        var xs = new SortedSet<float> { -hw - rim, hw + rim };
        var zs = new SortedSet<float> { -hd - rim, hd + rim };
        foreach (var h in holes)
        {
            foreach (float x in new[] { h.X0, h.X1 }) if (MathF.Abs(x) < hw + rim) xs.Add(x);
            foreach (float z in new[] { h.Z0, h.Z1 }) if (MathF.Abs(z) < hd + rim) zs.Add(z);
        }
        float[] gx = [.. xs], gz = [.. zs];
        StandardMaterial3D steel = Metal("#4A4E50"), rust = Metal("#5E4334");
        for (int j = 0; j + 1 < gz.Length; j++)
            for (int i = 0; i + 1 < gx.Length; i++)
            {
                float cx = (gx[i] + gx[i + 1]) / 2f, cz = (gz[j] + gz[j + 1]) / 2f, w = gx[i + 1] - gx[i], d = gz[j + 1] - gz[j];
                if (holes.Exists(h => cx > h.X0 && cx < h.X1 && cz > h.Z0 && cz < h.Z1)) continue;
                _arena!.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(w, d) }, MaterialOverride = floor, Position = new Vector3(cx, 0f, cz) });
                if (!thick) continue;
                _arena.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, DeckThick, d) }, Position = new Vector3(cx, -DeckThick / 2f - 0.02f, cz), MaterialOverride = steel, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                _arena.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w + 0.12f, 0.14f, d + 0.12f) }, Position = new Vector3(cx, -DeckThick * 0.65f, cz), MaterialOverride = rust, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
    }

    /// <summary>Everything below the floor sinks into the dark; nothing at floor height or above is touched.</summary>
    private void DepthFog()
    {
        _env!.FogEnabled = true;
        _env.FogMode = Godot.Environment.FogModeEnum.Exponential;
        _env.FogDensity = 0f;
        _env.FogSkyAffect = 0f;
        _env.FogLightColor = _env.BackgroundColor;
        _env.FogLightEnergy = 1f;
        _env.FogSunScatter = 0f;
        _env.FogHeight = -0.6f;
        _env.FogHeightDensity = 0.16f;
    }

    /// <summary>One side's edge pieces, with openings where a gap runs out through it; on a lift the middle is a gate that drops at a landing.</summary>
    private bool EdgeSide(ArenaLayout layout, string side, string roles, Func<string, Mesh?> piece, float segment)
    {
        bool alongX = side is "north" or "south";
        float half = (alongX ? _arenaW : _arenaD) / 2f, cross = (alongX ? _arenaD : _arenaW) / 2f, sign = side is "north" or "east" ? 1f : -1f;
        var spans = new List<(float A, float B)> { (-half, half) }; // in sim x (or y)
        for (int i = 0; i < layout.Obstacles.Count && i < layout.Looks.Count; i++)
        {
            Rect r = layout.Obstacles[i];
            float reach = alongX ? sign > 0f ? r.MaxY : -r.MinY : sign > 0f ? r.MaxX : -r.MinX;
            if (layout.Looks[i] != DressingDef.Gap || reach < cross - 0.01f) continue;
            (float a, float b) = alongX ? (r.MinX, r.MaxX) : (r.MinY, r.MaxY);
            spans = [.. spans.SelectMany(s => new[] { (s.A, Math.Min(s.B, a)), (Math.Max(s.A, b), s.B) }).Where(s => s.Item2 - s.Item1 > 0.1f)];
        }
        bool lift = Presentation.Entry(layout.Id!)?.Dressing?.Outside == "shaft";
        float gate = lift ? GateHalf(side) : 0f, yaw = side switch { "north" => 0f, "south" => 180f, "west" => 90f, _ => -90f };
        foreach ((float a, float b) in spans)
        {
            void Run(float from, float to, bool isGate)
            {
                if (to - from < 0.1f) return;
                Vector3 At(float t) => alongX ? new Vector3(t, 0f, -sign * (cross + 0.5f)) : new Vector3(sign * (cross + 0.5f), 0f, -t);
                Node3D run = EdgeRun(At(from), At(to), yaw, roles, piece, segment, side == "south");
                if (isGate) (_gates.TryGetValue(side, out List<Node3D>? list) ? list : _gates[side] = []).Add(run);
            }
            if (gate > 0f && a < -gate && b > gate) { Run(a, -gate, false); Run(-gate, gate, true); Run(gate, b, false); }
            else Run(a, b, false);
        }
        return true;
    }

    private readonly Dictionary<string, List<Node3D>> _gates = [];

    /// <summary>The railing round a gap, just inside it, facing the floor.</summary>
    private void GapRims(ArenaLayout layout, string roles, Func<string, Mesh?> piece, float segment)
    {
        float hw = _arenaW / 2f - 0.01f, hd = _arenaD / 2f - 0.01f;
        for (int i = 0; i < layout.Obstacles.Count && i < layout.Looks.Count; i++)
        {
            if (layout.Looks[i] != DressingDef.Gap) continue;
            Rect r = layout.Obstacles[i];
            if (r.MaxY < hd) EdgeRun(new Vector3(r.MinX, 0f, -r.MaxY + 0.5f), new Vector3(r.MaxX, 0f, -r.MaxY + 0.5f), 180f, roles, piece, segment, true);
            if (r.MinY > -hd) EdgeRun(new Vector3(r.MinX, 0f, -r.MinY - 0.5f), new Vector3(r.MaxX, 0f, -r.MinY - 0.5f), 0f, roles, piece, segment, false);
            if (r.MinX > -hw) EdgeRun(new Vector3(r.MinX + 0.5f, 0f, -r.MinY), new Vector3(r.MinX + 0.5f, 0f, -r.MaxY), -90f, roles, piece, segment, false);
            if (r.MaxX < hw) EdgeRun(new Vector3(r.MaxX - 0.5f, 0f, -r.MinY), new Vector3(r.MaxX - 0.5f, 0f, -r.MaxY), 90f, roles, piece, segment, false);
        }
    }

    /// <summary>Kit pieces in a row, taking turns, their fronts turned to <paramref name="yaw"/>. <paramref name="low"/> = players stand behind it as the camera sees it, so it must not hide them.</summary>
    private Node3D EdgeRun(Vector3 from, Vector3 to, float yaw, string roles, Func<string, Mesh?> piece, float segment, bool low)
    {
        var root = new Node3D();
        _arena!.AddChild(root);
        Mesh?[] set = [.. roles.Split(',', StringSplitOptions.TrimEntries).Select(piece)];
        float length = from.DistanceTo(to);
        int n = Math.Max(1, (int)MathF.Round(length / segment));
        for (int m = 0; m < set.Length; m++)
        {
            if (set[m] is not Mesh mesh) continue;
            int count = (n - m + set.Length - 1) / set.Length;
            if (count <= 0) continue;
            Vector3 size = mesh.GetAabb().Size;
            bool rail = size.Y < 1.1f; // see-through: it may stand taller than a wall
            var turn = new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Basis.FromScale(new Vector3(length / n / segment, !low ? 1f : rail ? 0.65f : 0.3f / size.Y, 1f));
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count };
            for (int k = 0; k < count; k++) mm.SetInstanceTransform(k, new Transform3D(turn, from.Lerp(to, (m + k * set.Length + 0.5f) / n)));
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm });
        }
        return root;
    }

    private void DressStage(ArenaLayout layout, DressingDef? stage, Func<string, Mesh?> piece, float segment)
    {
        if (stage == null) return;
        if (stage.Edges.TryGetValue(DressingDef.Gap, out string? rims)) GapRims(layout, rims, piece, segment);
        foreach (StageProp p in stage.Props)
        {
            if (piece(p.Piece) is not Mesh mesh) continue;
            MeshInstance3D prop = Prop(mesh, new Vector3(p.X, p.Up, -p.Y), p.Yaw, p.Scale);
            _arena!.AddChild(prop);
            if (p.Spin == 0f) continue;
            // Turns about its own middle, which faces the way it does: a fan, a sheave.
            var hub = new Node3D { Transform = prop.Transform };
            hub.Position += new Vector3(0f, mesh.GetAabb().GetCenter().Y * p.Scale, 0f);
            _arena.RemoveChild(prop);
            prop.Transform = new Transform3D(Basis.Identity, new Vector3(0f, -mesh.GetAabb().GetCenter().Y, 0f));
            var turning = new Node3D();
            turning.AddChild(prop);
            hub.AddChild(turning);
            _arena.AddChild(hub);
            _spinners.Add((turning, Mathf.DegToRad(p.Spin)));
        }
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
        if (Cinematic) return;
        if (stage.Outside == "shaft") BuildShaft(piece);
        if (stage.Outside.Length > 0) Dusk(stage.Outside == "shaft" ? ShaftGap + ShaftWall : Rim, stage.Outside == "shaft" ? 5f : 7f, stage.Edges.GetValueOrDefault("north", "").Contains("tall", StringComparison.Ordinal));
    }

    /// <summary>The dark that closes in outside the walls, so nothing out there ends in a hard edge.</summary>
    private void Dusk(float from, float reach, bool tallNorth)
    {
        const float up = 3.2f;
        float lift = up / MathF.Tan(Mathf.DegToRad(_content.Camera.PitchDegrees));
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dusk.gdshader"), RenderPriority = 20 };
        m.SetShaderParameter("color", _env!.BackgroundColor);
        m.SetShaderParameter("half_size", new Vector2(_arenaW / 2f, _arenaD / 2f));
        m.SetShaderParameter("north", tallNorth ? 2.6f : from);
        m.SetShaderParameter("side", from);
        m.SetShaderParameter("south", from);
        m.SetShaderParameter("reach", reach);
        m.SetShaderParameter("lift", lift);
        _arena!.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(_arenaW + 60f, _arenaD + 60f) }, Position = new Vector3(0f, up, lift), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>Fans turn at their own speed; on a lift every wheel turns with the climb.</summary>
    private void SpinProps(float speed, float dt)
    {
        foreach ((Node3D node, float per) in _spinners) node.RotateObjectLocal(Vector3.Back, per * speed * dt);
    }

    private static MeshInstance3D Prop(Mesh mesh, Vector3 at, float yaw, float scale) =>
        new() { Mesh = mesh, Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * Basis.FromScale(Vector3.One * scale), at) };
}
