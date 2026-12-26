using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Biome 2's timed floor hazards (ADR-0004 §6). <c>renderer/spores</c>: a floor grille that is always there, a swelling
/// fill while it warns, then low hostile puffs drifting over the plain hostile zone decal (hard edge, live stripes: the
/// true area). <c>renderer/pit</c>: cracks that spread while it warns, then a dark hole with a pale broken rim.
/// </summary>
public sealed partial class WorldView
{
    private sealed class HazardView
    {
        public required MeshInstance3D Decal;
        public required ShaderMaterial Material;
        public MultiMeshInstance3D? Puffs;
        public double Up = -1;
        public bool Seen;
    }

    private const int PuffsPerCloud = 22;
    private readonly Dictionary<(int Kind, float X, float Y), HazardView> _hazardViews = [];
    private readonly List<Node3D> _grilles = [];
    private string? _grilleArena;
    private Shader? _hazardShader;
    private StandardMaterial3D? _puffMaterial;

    private void RenderFloorHazards(World w)
    {
        PlaceGrilles(w);
        foreach (HazardView v in _hazardViews.Values) v.Seen = false;
        foreach (ArenaFeature f in w.Features)
        {
            string r = FeatureRenderer(f.Kind);
            bool spores = r == FeatureRenderers.Spores;
            if ((!spores && r != FeatureRenderers.Pit) || f.State == FeatureState.Off || spores && w.InBreak) continue; // the wave is over: no cloud left hanging over the banner
            var key = (f.Kind, f.MinX, f.MinY);
            if (!_hazardViews.TryGetValue(key, out HazardView? v)) v = _hazardViews[key] = MakeHazard(f, spores);
            v.Seen = true;
            bool rising = f.State == FeatureState.Rising;
            float progress = rising ? Math.Clamp(1f - (f.WarnUntil - w.Tick) / (float)Math.Max(1, w.FeatureKind(f).WarningFrames), 0f, 1f) : 1f;
            v.Material.SetShaderParameter("mode", spores ? 0 : rising ? 1 : 2);
            v.Material.SetShaderParameter("progress", progress);
            if (!rising && v.Up < 0) v.Up = _time;
            if (!spores) continue;
            v.Decal.Visible = rising; // up: the zone decal shows the area
            DrawPuffs(v, f, rising ? progress * 0.45f : 0.45f + 0.55f * MathF.Min(1f, (float)(_time - v.Up) * 5f), rising);
        }
        foreach (var key in new List<(int, float, float)>(_hazardViews.Keys))
        {
            HazardView v = _hazardViews[key];
            if (v.Seen) continue;
            v.Decal.QueueFree();
            v.Puffs?.QueueFree();
            _hazardViews.Remove(key);
        }
    }

    private HazardView MakeHazard(in ArenaFeature f, bool spores)
    {
        _hazardShader ??= GD.Load<Shader>("res://shaders/floor_hazard.gdshader");
        float hw = (f.MaxX - f.MinX) * 0.5f, hd = (f.MaxY - f.MinY) * 0.5f;
        // A pit lies under every other decal (a lob's landing circle shows on it); a warning draws with the hostile ones.
        var material = new ShaderMaterial { Shader = _hazardShader, RenderPriority = spores ? 10 : -2 };
        material.SetShaderParameter("rectangle", f.Radius <= 0f);
        material.SetShaderParameter("half_size", new Vector2(hw, hd));
        material.SetShaderParameter("seed", MathF.Abs(f.MinX * 1.7f + f.MinY * 0.9f));
        var decal = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(hw * 2f, hd * 2f) }, MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(f.CenterX, spores ? 0.035f : 0.015f, -f.CenterY),
        };
        _root.AddChild(decal);
        var view = new HazardView { Decal = decal, Material = material };
        if (!spores) return view;
        _puffMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.86f, 0.30f, 0.42f, 0.34f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel, Roughness = 1f, RenderPriority = 11,
        };
        view.Puffs = new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 8, Rings = 4 }, InstanceCount = PuffsPerCloud },
            MaterialOverride = _puffMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(f.CenterX, 0f, -f.CenterY),
        };
        _root.AddChild(view.Puffs);
        return view;
    }

    /// <summary>Puffs on a sunflower layout, drifting slowly, low enough that a body stands out of them.</summary>
    private void DrawPuffs(HazardView v, in ArenaFeature f, float spread, bool rising)
    {
        float radius = f.Radius > 0f ? f.Radius : MathF.Min(f.MaxX - f.MinX, f.MaxY - f.MinY) * 0.5f;
        float t = A11y.ReducedMotion ? 0f : (float)_time;
        for (int i = 0; i < PuffsPerCloud; i++)
        {
            float size = (0.42f + 0.22f * ((i * 7) % 5) / 4f) * (rising ? 0.35f + spread : 1f);
            float r = (radius - 0.55f) * MathF.Sqrt((i + 0.5f) / PuffsPerCloud) * spread, a = i * 2.39996f + t * (i % 2 == 0 ? 0.22f : -0.16f);
            float bob = 0.05f * MathF.Sin(t * 1.4f + i);
            var basis = Basis.Identity.Scaled(new Vector3(size, size * 0.5f, size));
            v.Puffs!.Multimesh.SetInstanceTransform(i, new Transform3D(basis, new Vector3(MathF.Cos(a) * r, 0.12f + bob, MathF.Sin(a) * r)));
        }
    }

    /// <summary>The grille of every spore vent in this arena, up or not, so a player can learn where they are.</summary>
    private void PlaceGrilles(World w)
    {
        string? arena = w.Arena.Id;
        if (arena == _grilleArena) return;
        _grilleArena = arena;
        foreach (Node3D g in _grilles) g.QueueFree();
        _grilles.Clear();
        if (arena == null || !_content.HasArena(arena)) return;
        ArenaDef def = _content.Arena(arena);
        foreach (ArenaFeatureDef s in def.Features)
        {
            if (FeatureRenderer(_content.FeatureKindIndex(s.Kind)) != FeatureRenderers.Spores) continue;
            if (s.Layout != null && def.Layouts.TryGetValue(s.Layout, out ArenaLayoutDef? l))
                foreach (ArenaAreaDef a in l.Zones) Grille(a.Circle);
            else Grille(s.Circle);
        }
    }

    private void Grille(float[]? circle)
    {
        if (circle is not { Length: 3 }) return;
        var node = new Node3D { Position = new Vector3(circle[0], 0f, -circle[1]) };
        MeshInstance3D Part(Mesh mesh, Color c, float x, float y) => new()
        {
            Mesh = mesh, Position = new Vector3(x, y, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.9f },
        };
        node.AddChild(Part(new CylinderMesh { TopRadius = 0.8f, BottomRadius = 0.85f, Height = 0.04f, RadialSegments = 12 }, new Color("#4A4F57"), 0f, 0.012f));
        node.AddChild(Part(new CylinderMesh { TopRadius = 0.66f, BottomRadius = 0.66f, Height = 0.045f, RadialSegments = 12 }, new Color("#14161A"), 0f, 0.013f));
        for (int i = -2; i <= 2; i++)
            node.AddChild(Part(new BoxMesh { Size = new Vector3(0.09f, 0.05f, 2f * MathF.Sqrt(0.66f * 0.66f - i * i * 0.0576f)) }, new Color("#6B717A"), i * 0.24f, 0.015f));
        _root.AddChild(node);
        _grilles.Add(node);
    }
}
