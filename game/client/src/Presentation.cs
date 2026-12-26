using System.Collections.Generic;
using System.Linq;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>The client's half of a presentation record: the Godot transform it implies.</summary>
public static class PresentationEntryGodot
{
    /// <summary>The model's own correction: yaw, then uniform scale.</summary>
    public static Basis Fix(this PresentationEntry e) => new Basis(Vector3.Up, Mathf.DegToRad(e.YawDegrees)).Scaled(new Vector3(e.Scale, e.Scale, e.Scale));
}

/// <summary>
/// Presentation data by content ID (ADR-0003 §8), parsed by <see cref="PresentationBook"/> (Evolve.Ui, so
/// <c>evolve-runner validate</c> lints the same records: N1 Issue 11). Here: meshes, rigs and the toon look. At run time a
/// missing entry, a missing file or a file that doesn't hold a mesh still falls back to the greybox visual with one logged
/// warning, never a crash; dev builds refuse to start on presentation lint errors (Main, like content errors).
/// </summary>
public sealed class Presentation
{
    private readonly Dictionary<string, PresentationEntry> _entries = [];
    private readonly Dictionary<string, Mesh?> _meshes = [];

    /// <summary>Warnings logged so far (the self-test reads them).</summary>
    public List<string> Warnings { get; } = [];

    /// <summary>Read every <c>presentation/*/*.json</c> under each pack in the content folder (manifest order; later packs win).</summary>
    /// <param name="hero">Close cameras: entries with a <see cref="PresentationEntry.Hero"/> model use it, with a thinner
    /// outline, a soft rim light and received shadows.</param>
    public static Presentation Load(string contentRoot, bool hero = false)
    {
        var p = new Presentation { _hero = hero };
        PresentationBook book = PresentationBook.Load(contentRoot);
        foreach (PresentationEntry e in book.Entries) p.Add(e);
        foreach (Evolve.Core.Content.ValidationIssue issue in book.Issues) p.Warn($"{issue.File} › {issue.Field} › {issue.Message}; using greybox");
        return p;
    }

    private bool _hero;

    public void Add(PresentationEntry entry) => _entries[entry.Id] = !_hero ? entry
        : entry.Hero is { } h && ResourceLoader.Exists(h.Model) ? entry with { Model = h.Model, SmoothNormals = true, Outline = h.Outline, Accents = h.Accents ?? entry.Accents }
        : entry with { Hero = null, Outline = entry.Outline * 0.4f };

    public PresentationEntry? Entry(string id) => _entries.GetValueOrDefault(id);

    /// <summary>Every entry, by ID order.</summary>
    public IEnumerable<PresentationEntry> Entries => _entries.Values.OrderBy(e => e.Id, System.StringComparer.Ordinal);

    /// <summary>The model mesh for a content ID, or null (greybox). Loaded once.</summary>
    public Mesh? MeshFor(string id)
    {
        if (_meshes.TryGetValue(id, out Mesh? cached)) return cached;
        Mesh? mesh = null;
        if (_entries.TryGetValue(id, out PresentationEntry? e) && e.Model != null)
        {
            if (!ResourceLoader.Exists(e.Model)) Warn($"{id}: model '{e.Model}' is missing; using greybox");
            else
            {
                Resource? res = GD.Load<Resource>(e.Model);
                mesh = res switch
                {
                    Mesh m => m,
                    PackedScene scene => FirstMesh(scene),
                    _ => null,
                };
                if (mesh == null) Warn($"{id}: '{e.Model}' holds no mesh; using greybox");
                else mesh = StyledPart(mesh, id);
            }
        }
        _meshes[id] = mesh;
        return mesh;
    }

    private static Shader? _outlineShader, _lensOutline;

    /// <summary>
    /// The toon look on a copy of the model: its materials get toon diffuse and specular, no metal, and an inverted-hull
    /// outline as the next pass. The generated colours stay; only the shading changes.
    /// </summary>
    private Mesh Styled(Mesh source, PresentationEntry e)
    {
        if (!e.Toon && e.Outline <= 0f) return source;
        if (source.Duplicate() is not ArrayMesh mesh) return source;
        mesh = MergeFlat(mesh);
        ShaderMaterial? outline = null;
        if (e.Outline > 0f)
        {
            _outlineShader ??= GD.Load<Shader>("res://shaders/outline.gdshader");
            outline = new ShaderMaterial { Shader = _hero ? _lensOutline ??= GD.Load<Shader>("res://shaders/outline_lens.gdshader") : _outlineShader };
            outline.SetShaderParameter("width", e.Outline);
        }
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            Material? m = mesh.SurfaceGetMaterial(i)?.Duplicate() as Material;
            if (m is BaseMaterial3D b && e.Toon)
            {
                // sculpt.py and hero.py store colour per vertex (no texture); the importer doesn't switch it on.
                if (b.AlbedoTexture == null && (mesh.SurfaceGetFormat(i) & Mesh.ArrayFormat.FormatColor) != 0) b.VertexColorUseAsAlbedo = true;
                b.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon;
                b.SpecularMode = BaseMaterial3D.SpecularModeEnum.Toon;
                b.Metallic = 0f;
                b.Roughness = 1f;
                // Cast a ground shadow but don't receive shadows: on a lumpy generated surface the sun's shadow map
                // self-shadows into black zebra blotches (M6 B0 r5, user: "still glitchy"). Toon bands carry the form.
                b.DisableReceiveShadows = e.Hero == null || !_hero; // hero surfaces are smooth, so shadows land cleanly
                if (_hero)
                {
                    b.RimEnabled = true;
                    b.Rim = 0.12f;
                    b.RimTint = 0.7f;
                    if (e.Hero?.Skin is string skin && (mesh.SurfaceGetFormat(i) & Mesh.ArrayFormat.FormatTexUV) != 0) ShineThrough(b, new Color(skin));
                }
            }
            m ??= new StandardMaterial3D();
            if (outline != null) m.NextPass = outline;
            mesh.SurfaceSetMaterial(i, m);
        }
        return mesh;
    }

    /// <summary>
    /// Living skin: light from behind glows through the thin parts (TEXCOORD_0.x = thinness).
    /// Costs next to nothing. The engine's real subsurface scattering costs more than the whole creature on a handheld,
    /// hardly shows with toon shading and smears painted details (measured with <c>--menu-cost</c>).
    /// </summary>
    private static void ShineThrough(BaseMaterial3D b, Color skin)
    {
        const float glow = 3.5f; // the light behind them is teal: little red in it to pass on
        b.BacklightEnabled = true;
        b.Backlight = Colors.Black;
        b.BacklightTexture = new GradientTexture1D { Width = 64, UseHdr = true, Gradient = new Gradient { Offsets = [0f, 1f], Colors = [Colors.Black, new Color(skin.R * glow, skin.G * glow, skin.B * glow)] } };
        b.TextureRepeat = false;
    }

    /// <summary>
    /// Flat-colour models (kit.py primitives: one untextured material per palette swatch) as one vertex-coloured surface,
    /// plus one per emissive colour (hostile eyes): fewer draw calls per enemy (M6 B5 iGPU bench: the primitive Crawler's
    /// 4 surfaces doubled main-thread time with ~270 on screen). Textured or single-surface models are left as they are.
    /// </summary>
    private static ArrayMesh MergeFlat(ArrayMesh mesh)
    {
        int n = mesh.GetSurfaceCount();
        if (n < 2 || mesh.GetBlendShapeCount() > 0) return mesh;
        if ((mesh.SurfaceGetFormat(0) & Mesh.ArrayFormat.FormatColor) != 0) return mesh; // already coloured per vertex (hero.py, sculpt.py)
        for (int i = 0; i < n; i++)
            if (mesh.SurfaceGetMaterial(i) is not BaseMaterial3D m || m.AlbedoTexture != null || mesh.SurfaceGetPrimitiveType(i) != Mesh.PrimitiveType.Triangles) return mesh;
        var groups = new List<(string Key, SurfaceTool St, BaseMaterial3D Mat)>();
        for (int i = 0; i < n; i++)
        {
            var mat = (BaseMaterial3D)mesh.SurfaceGetMaterial(i);
            Godot.Collections.Array arrays = mesh.SurfaceGetArrays(i);
            var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var cols = new Color[verts.Length];
            System.Array.Fill(cols, mat.AlbedoColor);
            arrays[(int)Mesh.ArrayType.Color] = cols;
            var tmp = new ArrayMesh();
            tmp.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            string key = mat.EmissionEnabled ? "e" + mat.Emission.ToHtml() + mat.EmissionEnergyMultiplier : "flat";
            int g = groups.FindIndex(x => x.Key == key);
            if (g < 0) { groups.Add((key, new SurfaceTool(), mat)); g = groups.Count - 1; }
            groups[g].St.AppendFrom(tmp, 0, Transform3D.Identity);
        }
        var merged = new ArrayMesh();
        foreach ((_, SurfaceTool st, BaseMaterial3D first) in groups)
        {
            st.Commit(merged);
            var mat = (BaseMaterial3D)first.Duplicate();
            mat.AlbedoColor = Colors.White;
            mat.VertexColorUseAsAlbedo = true;
            mat.VertexColorIsSrgb = true;
            merged.SurfaceSetMaterial(merged.GetSurfaceCount() - 1, mat);
        }
        return merged;
    }

    private readonly Dictionary<string, PackedScene?> _rigs = [];

    /// <summary>
    /// The model scene when it is rigged (a Skeleton3D with an AnimationPlayer: Q-120 (b), the shared biped and clip set
    /// from <c>tools/assetgen/blender/rig.py</c>), else null. Loaded once.
    /// </summary>
    public PackedScene? RigFor(string id)
    {
        if (_rigs.TryGetValue(id, out PackedScene? cached)) return cached;
        PackedScene? rig = null;
        if (MeshFor(id) != null && _entries[id].Model is string path && GD.Load<Resource>(path) is PackedScene scene)
        {
            Node probe = scene.Instantiate();
            if (probe.FindChildren("*", "Skeleton3D", true, false).Count > 0 && probe.FindChildren("*", "AnimationPlayer", true, false).Count > 0)
                rig = scene;
            probe.Free();
        }
        _rigs[id] = rig;
        return rig;
    }

    private readonly Dictionary<string, PackedScene?> _parts = [];

    /// <summary>The model scene for an entry whose parts move (a part rig, <see cref="PresentationEntry.Rig"/>), else null.</summary>
    public PackedScene? PartsFor(string id)
    {
        if (_parts.TryGetValue(id, out PackedScene? cached)) return cached;
        PackedScene? parts = null;
        if (MeshFor(id) != null && _entries[id] is { Model: string path } pe && pe.Rig != null && GD.Load<Resource>(path) is PackedScene scene)
            parts = scene;
        _parts[id] = parts;
        return parts;
    }

    private readonly Dictionary<(Mesh Part, string Id), Mesh> _styledParts = [];

    /// <summary>
    /// The toon look and outline (as <see cref="MeshFor"/> gives them) on one part of a multi-part model. Made once and
    /// shared by every copy on screen: styling uploads a whole new mesh, a hitch and its memory again for each enemy.
    /// </summary>
    public Mesh StyledPart(Mesh part, string id)
    {
        if (!_entries.TryGetValue(id, out PresentationEntry? e)) return part;
        if (!_styledParts.TryGetValue((part, id), out Mesh? styled)) _styledParts[(part, id)] = styled = Styled(part, e);
        return styled;
    }

    private readonly Dictionary<(string Path, string Style), Mesh?> _pathMeshes = [];

    /// <summary>A model by path (kit pieces, damage stages), styled like the entry <paramref name="styleId"/>. Loaded once.</summary>
    public Mesh? MeshAt(string path, string styleId)
    {
        if (_pathMeshes.TryGetValue((path, styleId), out Mesh? cached)) return cached;
        Mesh? mesh = null;
        if (!ResourceLoader.Exists(path)) Warn($"{styleId}: model '{path}' is missing");
        else
        {
            mesh = GD.Load<Resource>(path) switch { Mesh m => m, PackedScene scene => FirstMesh(scene), _ => null };
            if (mesh != null && _entries.TryGetValue(styleId, out PresentationEntry? e)) mesh = Styled(mesh, e);
        }
        _pathMeshes[(path, styleId)] = mesh;
        return mesh;
    }

    /// <summary>The model for an enemy at this HP fraction: its last damage stage passed, else its own model.</summary>
    public Mesh? StagedMesh(string id, float hpFraction)
    {
        Mesh? mesh = MeshFor(id);
        if (_entries.TryGetValue(id, out PresentationEntry? e) && e.Stages != null)
            foreach (StageDef st in e.Stages)
                if (hpFraction < st.Below && MeshAt(st.Model, id) is Mesh staged) mesh = staged;
        return mesh;
    }

    private static Mesh? FirstMesh(PackedScene scene)
    {
        Node root = scene.Instantiate();
        try { return Find(root); }
        finally { root.Free(); }

        static Mesh? Find(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null) return mi.Mesh;
            foreach (Node c in n.GetChildren())
                if (Find(c) is Mesh m) return m;
            return null;
        }
    }

    private void Warn(string message)
    {
        Warnings.Add(message);
        GD.Print("WARNING: " + message);
    }
}
