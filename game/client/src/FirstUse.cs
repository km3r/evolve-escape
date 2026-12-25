using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace Evolve.Client;

/// <summary>
/// First-use tracing (BUG-0012, <c>--trace-first-use</c>): a freeze comes from the first draw of a new combination of
/// shader and mesh kind. This walks the live scene each frame, names every combination it has not seen before, and
/// prints it with the engine's pipeline-compilation counters and the frame's length. Tracing only: never on in play.
/// </summary>
public sealed class FirstUse
{
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private readonly Dictionary<ulong, string> _names = [];
    private double _pipelines;

    /// <summary>Combinations first seen since the last <see cref="Mark"/>.</summary>
    public List<string> Since { get; } = [];

    public void Mark() => Since.Clear();

    public static double Pipelines() =>
        Performance.GetMonitor(Performance.Monitor.PipelineCompilationsCanvas) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh)
        + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw)
        + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization);

    private static string Counters() =>
        $"canvas {Performance.GetMonitor(Performance.Monitor.PipelineCompilationsCanvas)} mesh {Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh)} "
        + $"surface {Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface)} draw {Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw)} "
        + $"special {Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization)}";

    /// <summary>Call at the end of a frame. <paramref name="lastFrameMs"/> is the length of the frame before it.</summary>
    public void Frame(Node root, double at, double lastFrameMs)
    {
        var fresh = new List<string>();
        Walk(root, fresh);
        double now = Pipelines();
        if (fresh.Count > 0 || now > _pipelines || lastFrameMs > 25)
            GD.Print($"FIRST-USE t={at:0.00} last frame {lastFrameMs:0.0} ms, +{now - _pipelines:0} pipelines ({Counters()}){string.Concat(fresh.Select(f => "\n    new: " + f))}");
        _pipelines = now;
        Since.AddRange(fresh);
    }

    private void Walk(Node n, List<string> fresh)
    {
        if (n is GeometryInstance3D g && g.IsVisibleInTree())
        {
            string kind = Kind(g);
            foreach (Material m in Materials(g))
                for (Material? p = m; p != null; p = p.NextPass)
                {
                    string s = kind + " + " + Name(p);
                    if (_seen.Add(s)) fresh.Add(s);
                }
            if (g is Label3D l && _seen.Add($"label {l.FontSize}/{l.OutlineSize}")) fresh.Add($"label size {l.FontSize} outline {l.OutlineSize}");
        }
        foreach (Node c in n.GetChildren()) Walk(c, fresh);
    }

    private static string Kind(GeometryInstance3D g) => g switch
    {
        MultiMeshInstance3D mm => "multimesh " + MeshKind(mm.Multimesh?.Mesh) + (mm.Multimesh is { } q ? (q.UseColors ? "+colour" : "") + (q.UseCustomData ? "+custom" : "") : ""),
        MeshInstance3D { Skin: not null } mi => "skinned " + MeshKind(mi.Mesh),
        MeshInstance3D mi => "mesh " + MeshKind(mi.Mesh),
        _ => g.GetClass(),
    } + (g.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off ? "" : " (shadow)") + (g.Transparency > 0f ? " (faded)" : "");

    private static string MeshKind(Mesh? m) => m switch
    {
        null => "none",
        PrimitiveMesh => "primitive",
        ArrayMesh a when a.GetSurfaceCount() > 0 => $"array:{(long)a.SurfaceGetFormat(0):x}",
        _ => m.GetClass(),
    };

    private static IEnumerable<Material> Materials(GeometryInstance3D g)
    {
        if (g.MaterialOverlay != null) yield return g.MaterialOverlay;
        if (g.MaterialOverride != null) { yield return g.MaterialOverride; yield break; }
        Mesh? mesh = g switch { MeshInstance3D mi => mi.Mesh, MultiMeshInstance3D mm => mm.Multimesh?.Mesh, _ => null };
        if (mesh == null) yield break;
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            Material? m = (g as MeshInstance3D)?.GetSurfaceOverrideMaterial(i) ?? mesh.SurfaceGetMaterial(i);
            if (m != null) yield return m;
        }
    }

    /// <summary>What picks a material's shader: its file, or a built-in material's switches (every bool and enum that isn't the default).</summary>
    private string Name(Material m)
    {
        ulong id = m.GetInstanceId();
        if (_names.TryGetValue(id, out string? s)) return s;
        if (m is ShaderMaterial sm) return _names[id] = sm.Shader?.ResourcePath is { Length: > 0 } p ? p.GetFile() : "shader";
        var sb = new StringBuilder("std");
        foreach (Godot.Collections.Dictionary prop in m.GetPropertyList())
        {
            var type = (Variant.Type)prop["type"].AsInt32();
            string name = prop["name"].AsString();
            if (name is "render_priority" or "resource_local_to_scene") continue;
            if (type is not (Variant.Type.Bool or Variant.Type.Int or Variant.Type.Object) || !((PropertyUsageFlags)prop["usage"].AsInt64()).HasFlag(PropertyUsageFlags.Storage)) continue;
            Variant v = m.Get(name), d = ClassDB.ClassGetPropertyDefaultValue(m.GetClass(), name);
            if (type == Variant.Type.Object) { if (name != "next_pass" && name != "script" && v.AsGodotObject() != null) sb.Append(' ').Append(name); continue; }
            if (v.ToString() != d.ToString()) sb.Append(' ').Append(name).Append('=').Append(v.ToString());
        }
        return _names[id] = sb.ToString();
    }
}
