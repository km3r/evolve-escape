using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Evolve.Client;

/// <summary>
/// <c>--menu-cost</c>: what each part of the menu scene costs the GPU. Holds one moment of the fight still, switches one thing
/// at a time and times the same picture. Run it on the weakest GPU at hand (<c>--gpu-index 1</c>), at the window size to check.
/// <c>--menu-cost-shots &lt;folder&gt;</c> also saves the picture of each.
/// </summary>
public sealed partial class MenuScene
{
    private bool _held;

    public IEnumerable<string> MeasureCosts(string? shots)
    {
        const int settle = 6, sample = 16;
        _held = true;
        GD.Print(FormattableString.Invariant($"menu-cost: this GPU would run it at x{_viewport.Scaling3DScale:0.00}; measured at full detail"));
        _detail = 1f;
        FitResolution();
        Node3D root = (Node3D)_viewport.GetChild(0);
        List<MeshInstance3D> meshes = [.. root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()];
        List<MeshInstance3D> actors = [.. meshes.Where(m => m.MaterialOverlay != null || m.Mesh is ArrayMesh a && a.GetSurfaceCount() > 0 && a.SurfaceGetMaterial(0)?.NextPass != null)];
        var variants = new List<(string Name, Action On, Action Off)> { ("as it is", () => { }, () => { }) };
        void Add(string name, Action on, Action off) => variants.Add((name, on, off));
        void Hide(string name, List<GeometryInstance3D> what)
        {
            List<GeometryInstance3D> shown = [.. what.Where(w => w.Visible)];
            Add($"{name} ({shown.Count})", () => shown.ForEach(n => n.Visible = false), () => shown.ForEach(n => n.Visible = true));
        }
        Viewport.Msaa msaa = _viewport.Msaa3D;
        Add("no MSAA", () => _viewport.Msaa3D = Viewport.Msaa.Disabled, () => _viewport.Msaa3D = msaa);
        Add("MSAA 2x", () => _viewport.Msaa3D = Viewport.Msaa.Msaa2X, () => _viewport.Msaa3D = msaa);
        float scale = _viewport.Scaling3DScale;
        foreach (float s in new[] { 0.77f, 0.59f }) Add($"3D scale {s:0.00}", () => _viewport.Scaling3DScale = scale * s, () => _viewport.Scaling3DScale = scale);
        Add("no shadows", () => _view.Sun.ShadowEnabled = false, () => _view.Sun.ShadowEnabled = true);
        DirectionalLight3D.ShadowMode mode = _view.Sun.DirectionalShadowMode;
        Add("four shadow splits", () => _view.Sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, () => _view.Sun.DirectionalShadowMode = mode);
        Add("no glow", () => _view.Environment.GlowEnabled = false, () => _view.Environment.GlowEnabled = true);
        Add("no fog", () => _view.Environment.FogEnabled = false, () => _view.Environment.FogEnabled = true);
        float lod = _viewport.MeshLodThreshold;
        Add("finer LODs (1 px)", () => _viewport.MeshLodThreshold = 1f, () => _viewport.MeshLodThreshold = lod);
        Add("no rim light", () => _rim.Visible = false, () => _rim.Visible = true);
        List<OmniLight3D> lamps = [.. root.FindChildren("*", "OmniLight3D", true, false).OfType<OmniLight3D>().Where(l => l.Visible)];
        Add($"no point lights ({lamps.Count})", () => lamps.ForEach(l => l.Visible = false), () => lamps.ForEach(l => l.Visible = true));
        var overlays = actors.Select(m => (m, m.MaterialOverlay)).ToList();
        Add("no overlays", () => overlays.ForEach(o => o.m.MaterialOverlay = null), () => overlays.ForEach(o => o.m.MaterialOverlay = o.MaterialOverlay));
        var passes = actors.SelectMany(m => Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Select(i => m.Mesh.SurfaceGetMaterial(i))).Where(m => m?.NextPass != null).Distinct().Select(m => (m, m.NextPass)).ToList();
        Add("no outlines", () => passes.ForEach(p => p.m.NextPass = null), () => passes.ForEach(p => p.m.NextPass = p.NextPass));
        Hide("no characters or props", [.. actors]);
        Hide("no see-through meshes", [.. meshes.Except(actors).Where(m => m.MaterialOverride is BaseMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled } || m.MaterialOverride is ShaderMaterial)]);
        Hide("no other solid meshes", [.. meshes.Except(actors).Where(m => m.MaterialOverride is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled })]);

        // What the engine's own effects would add on top.
        Godot.Environment env = _view.Environment;
        var skins = passes.Select(p => p.m).OfType<BaseMaterial3D>().ToList();
        Add("+ subsurface scattering", () => skins.ForEach(m => (m.SubsurfScatterEnabled, m.SubsurfScatterStrength, m.SubsurfScatterSkinMode) = (true, 0.6f, true)), () => skins.ForEach(m => m.SubsurfScatterEnabled = false));
        var living = skins.Where(m => m.BacklightEnabled).ToList();
        Add("no light through skin", () => living.ForEach(m => m.BacklightEnabled = false), () => living.ForEach(m => m.BacklightEnabled = true));
        Add("+ ambient occlusion (SSAO)", () => env.SsaoEnabled = true, () => env.SsaoEnabled = false);
        Add("+ bounce light (SSIL)", () => env.SsilEnabled = true, () => env.SsilEnabled = false);
        Add("+ floor reflections (SSR)", () => env.SsrEnabled = true, () => env.SsrEnabled = false);
        Add("+ volumetric fog", () => (env.VolumetricFogEnabled, env.VolumetricFogDensity, env.VolumetricFogLength) = (true, 0.03f, 24f), () => env.VolumetricFogEnabled = false);

        double first = 0;
        foreach ((string name, Action on, Action off) in variants)
        {
            on();
            for (int i = 0; i < settle; i++) yield return name;
            double sum = 0;
            for (int i = 0; i < sample; i++) { sum += GpuMs; yield return name; }
            double ms = sum / sample;
            if (first == 0) first = ms;
            GD.Print(FormattableString.Invariant($"menu-cost: {name,-34} {ms,6:0.00} ms  {ms - first,6:+0.00;-0.00}  {_viewport.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame) / 1000,5}k tris + {_viewport.GetRenderInfo(Viewport.RenderInfoType.Shadow, Viewport.RenderInfo.PrimitivesInFrame) / 1000}k shadow"));
            if (shots != null) _viewport.GetTexture().GetImage().SavePng(System.IO.Path.Combine(shots, string.Concat(name.Select(c => char.IsLetterOrDigit(c) ? c : '-')).Trim('-') + ".png"));
            off();
        }
        _held = false;
    }
}
