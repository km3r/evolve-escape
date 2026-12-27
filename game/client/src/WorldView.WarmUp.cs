using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The launch warm-up (BUG-0012). The first draw of a new shader and mesh-kind combination stalls the frame while the
/// driver builds it (30–150 ms), and Godot drops a built-in material's shader once no material uses it. So at launch,
/// under an opaque cover, every model is loaded and drawn with every overlay, and every effect material is drawn once on
/// the mesh kinds it is used with; the materials are then kept for good. Models come from the presentation data, so new
/// content is covered without edits. A new kind of effect material needs a line in <see cref="EffectMaterials"/> or
/// <see cref="EffectShaders"/>: <c>bench.ps1 -Cold</c> lists what is missing.
/// </summary>
public sealed partial class WorldView
{
    private static readonly List<GodotObject> _warmKeep = [];

    /// <summary>Built-in effect materials by the switches that pick their shader (colours and priorities don't matter).</summary>
    private static IEnumerable<StandardMaterial3D> EffectMaterials()
    {
        const BaseMaterial3D.ShadingModeEnum flat = BaseMaterial3D.ShadingModeEnum.Unshaded;
        const BaseMaterial3D.TransparencyEnum alpha = BaseMaterial3D.TransparencyEnum.Alpha;
        const BaseMaterial3D.CullModeEnum both = BaseMaterial3D.CullModeEnum.Disabled;
        const BaseMaterial3D.DiffuseModeEnum toon = BaseMaterial3D.DiffuseModeEnum.Toon;
        yield return new() { };
        yield return new() { ShadingMode = flat };
        yield return new() { ShadingMode = flat, CullMode = both };
        yield return new() { ShadingMode = flat, DisableFog = true };
        yield return new() { ShadingMode = flat, Transparency = alpha };
        yield return new() { ShadingMode = flat, Transparency = alpha, NoDepthTest = true };
        yield return new() { ShadingMode = flat, Transparency = alpha, CullMode = both, DisableFog = true };
        yield return new() { ShadingMode = flat, Transparency = alpha, VertexColorUseAsAlbedo = true };
        yield return new() { ShadingMode = flat, Transparency = alpha, VertexColorUseAsAlbedo = true, CullMode = both };
        yield return new() { ShadingMode = flat, Transparency = alpha, VertexColorUseAsAlbedo = true, CullMode = both, BlendMode = BaseMaterial3D.BlendModeEnum.Add };
        yield return new() { ShadingMode = flat, Transparency = alpha, RimEnabled = true };
        yield return new() { DiffuseMode = toon };
        yield return new() { DiffuseMode = toon, EmissionEnabled = true };
        yield return new() { DiffuseMode = toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled };
        yield return new() { DiffuseMode = toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Toon, CullMode = both };
    }

    /// <summary>Effect shaders drawn on engine shapes and decal quads.</summary>
    private static readonly string[] EffectShaders =
    [
        "attack_trail", "attack_volume", "conduit", "dirt_decal", "enemy_bullet", "force_field", "ground_effect", "outline", "panel_floor", "stage_floor", "floor_paint", "shaft", "shaft_wall", "dusk", "light_wash",
        "projectile_core", "puff", "pulse", "reaction_crack", "soft_disc", "swing", "telegraph",
    ];

    /// <summary>The overlays a model can wear in play: hostile rim, hit flash / frozen / hurt, each elite style, readiness glow.</summary>
    private IEnumerable<Material> ModelOverlays()
    {
        yield return _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        yield return new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        for (int t = 0; t < _content.EliteTraits.Count; t++)
            if (EliteOverlay(t) is ShaderMaterial m) { yield return m; break; } // the styles share one shader
        yield return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        };
    }

    /// <summary>
    /// The warm-up as frames: each step puts something new in front of the camera, and the caller lets one frame draw
    /// after it. Runs before any world is rendered, so nothing here touches play state.
    /// </summary>
    public IEnumerable<string> WarmUp()
    {
        var holder = new Node3D();
        _root.AddChild(holder);
        holder.GlobalPosition = Camera.GlobalPosition - Camera.GlobalBasis.Z * (Cinematic ? 60f : 25f); // the menu's lens is narrow
        holder.GlobalBasis = Camera.GlobalBasis;

        // 1. Every model the data names: loaded now (a first load mid-wave is a stall too) and drawn as the game styles it.
        var meshes = new List<MeshInstance3D>();
        int at = 0;
        void Add(Node3D n)
        {
            n.Position = new Vector3(-22f + 4f * (at % 12), -12f + 4f * (at / 12 % 7), 0f);
            at++;
            holder.AddChild(n);
        }
        foreach (PresentationEntry e in Presentation.Entries.Where(e => Wanted(e.Id)))
        {
            if (e.Model != null && Presentation.MeshFor(e.Id) is Mesh whole)
            {
                if (GD.Load<Resource>(e.Model) is PackedScene scene)
                {
                    _warmKeep.Add(scene);
                    var root = (Node3D)scene.Instantiate();
                    foreach (Node n in root.FindChildren("*", "MeshInstance3D", true, false))
                        if (n is MeshInstance3D { Mesh: not null } mi) { mi.Mesh = Presentation.StyledPart(mi.Mesh, e.Id); meshes.Add(mi); }
                    Add(root);
                }
                var merged = new MeshInstance3D { Mesh = whole }; // the one-mesh form (props, held weapons)
                meshes.Add(merged);
                Add(merged);
            }
            foreach (string path in new[] { e.Remnant }.Concat((e.Stages ?? []).Select(s => (string?)s.Model)).Concat(e.Pieces?.Values ?? Enumerable.Empty<string?>()).OfType<string>().Distinct())
                if (Presentation.MeshAt(path, e.Id) is Mesh extra)
                {
                    var node = new MeshInstance3D { Mesh = extra };
                    meshes.Add(node);
                    Add(node);
                }
        }
        yield return $"{meshes.Count} model meshes";

        foreach (Material overlay in ModelOverlays())
        {
            _warmKeep.Add(overlay);
            foreach (MeshInstance3D m in meshes) m.MaterialOverlay = overlay;
            yield return "overlay";
        }
        foreach (MeshInstance3D m in meshes) { m.MaterialOverlay = null; m.Transparency = 0.35f; } // see-through while dashing
        yield return "faded";
        foreach (MeshInstance3D m in meshes) m.Visible = false;

        // 2. Every effect material on engine shapes and on the vertex layouts the effect meshes are built with.
        List<StandardMaterial3D> built = [.. EffectMaterials()];
        List<ShaderMaterial> shaders = [.. EffectShaders.Select(s => new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{s}.gdshader") })];
        ShaderMaterial Shot(string name) => shaders[Array.IndexOf(EffectShaders, name)];
        var solid = built.Where(m => !m.VertexColorUseAsAlbedo && m.Transparency == BaseMaterial3D.TransparencyEnum.Disabled);
        var tinted = built.Where(m => m.VertexColorUseAsAlbedo);
        // Engine shapes wear anything. Built meshes: plain parts are solid, coloured ones fade by vertex colour, shots and trails carry UVs.
        (Mesh Shape, IEnumerable<Material> Wears)[] sets =
        [
            (new BoxMesh { Size = Vector3.One }, [.. built, .. shaders]),
            (WarmMesh(colour: false, uv: false), solid),
            (WarmMesh(colour: true, uv: false), tinted),
            (WarmMesh(colour: false, uv: true), [.. built, Shot("projectile_core"), Shot("attack_trail")]),
            (WarmMesh(colour: true, uv: true), [.. tinted, Shot("projectile_core"), Shot("attack_trail")]),
        ];
        _warmKeep.AddRange(built);
        _warmKeep.AddRange(shaders);
        at = 0;
        foreach ((Mesh shape, IEnumerable<Material> wears) in sets)
        {
            _warmKeep.Add(shape);
            foreach (Material m in wears)
            {
                Add(new MeshInstance3D { Mesh = shape, MaterialOverride = m });
                Add(new MultiMeshInstance3D { Multimesh = OneInstance(shape), MaterialOverride = m });
            }
        }
        yield return "effects";

        // 3. World text: the digits and letters of damage numbers, reactions and heal marks at their sizes.
        at = 0;
        foreach (int size in new[] { 26, 30, 34, 36 })
        {
            Label3D l = Feedback.MakeLabel(size, Colors.White);
            l.Text = "0123456789.×ABCDEFGHIJKLMNOPQRSTUVWXYZ●";
            l.GetParent().RemoveChild(l);
            Add(l);
        }
        yield return "text";
        holder.QueueFree();
    }

    private static MultiMesh OneInstance(Mesh mesh)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = 1 };
        mm.SetInstanceTransform(0, Transform3D.Identity);
        mm.SetInstanceColor(0, Colors.White);
        return mm;
    }

    /// <summary>A small triangle with the vertex layout the effect builders commit (normals and tangents, optional colour and UV, indexed).</summary>
    private static ArrayMesh WarmMesh(bool colour, bool uv)
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(0f, 0.5f, 0f) };
        a[(int)Mesh.ArrayType.Normal] = new Vector3[] { Vector3.Back, Vector3.Back, Vector3.Back };
        a[(int)Mesh.ArrayType.Tangent] = new float[] { 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1 };
        if (colour) a[(int)Mesh.ArrayType.Color] = new Color[] { Colors.White, Colors.White, Colors.White };
        if (uv) a[(int)Mesh.ArrayType.TexUV] = new Vector2[] { Vector2.Zero, Vector2.Right, Vector2.Down };
        if (uv) a[(int)Mesh.ArrayType.Index] = new int[] { 0, 1, 2 };
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return m;
    }
}
