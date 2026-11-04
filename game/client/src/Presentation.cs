using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Evolve.Client;

/// <summary>One <c>presentation/&lt;kind&gt;/&lt;name&gt;.json</c> file (ADR-0003 §8): a content ID's model. Client only.</summary>
public sealed record PresentationEntry
{
    public required string Id { get; init; }
    /// <summary>A model under the client (<c>res://art/…</c>: a .glb scene or a mesh resource).</summary>
    public string? Model { get; init; }
    /// <summary>Uniform scale applied to the model.</summary>
    public float Scale { get; init; } = 1f;
    /// <summary>Vertical offset so the model's feet sit on the floor.</summary>
    public float YOffset { get; init; }
    /// <summary>Turn about the up axis so the model's front lines up: characters and enemies face +Z, held weapons point −Z.</summary>
    public float YawDegrees { get; init; }

    /// <summary>The model's own correction: yaw, then uniform scale.</summary>
    public Basis Fix => new Basis(Vector3.Up, Mathf.DegToRad(YawDegrees)).Scaled(new Vector3(Scale, Scale, Scale));
    public string? Notes { get; init; }
}

/// <summary>
/// Presentation data by content ID (ADR-0003 §8). A missing entry, a missing file or a file that doesn't hold a mesh
/// falls back to the greybox visual with one logged warning, never an error, so new content always shows up.
/// </summary>
public sealed class Presentation
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly Dictionary<string, PresentationEntry> _entries = [];
    private readonly Dictionary<string, Mesh?> _meshes = [];

    /// <summary>Warnings logged so far (the self-test reads them).</summary>
    public List<string> Warnings { get; } = [];

    /// <summary>Read every <c>presentation/*/*.json</c> under each pack in the content folder.</summary>
    public static Presentation Load(string contentRoot)
    {
        var p = new Presentation();
        if (!Directory.Exists(contentRoot)) return p;
        foreach (string pack in Directory.GetDirectories(contentRoot))
        {
            string dir = Path.Combine(pack, "presentation");
            if (!Directory.Exists(dir)) continue;
            foreach (string kind in Directory.GetDirectories(dir))
                foreach (string file in Directory.GetFiles(kind, "*.json"))
                {
                    try
                    {
                        if (JsonSerializer.Deserialize<PresentationEntry>(File.ReadAllText(file), Json) is PresentationEntry e) p.Add(e); // later packs win
                    }
                    catch (JsonException ex) { p.Warn($"presentation file {file} is not valid JSON ({ex.Message}); using greybox"); }
                }
        }
        return p;
    }

    public void Add(PresentationEntry entry) => _entries[entry.Id] = entry;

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
            }
        }
        _meshes[id] = mesh;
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
