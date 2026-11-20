using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// A stage dirt set (<c>presentation/dirt/*.json</c>; playtest 2026-11-17 G10; docs/art/stage-dirt.md). Which set an arena
/// uses is the arena presentation entry's <c>dirtSet</c>. Counts are densities, so every arena size gets the same look.
/// Presentation only: nothing here touches the sim or its RNG streams.
/// </summary>
public sealed record DirtDef
{
    /// <summary>Per wave a "dirtiness" is drawn from this range (min, max); it scales every kind's count. 0 = spotless.</summary>
    public float[]? Dirtiness { get; init; }
    /// <summary>Optional moods: per wave one is picked (by <c>Weight</c>), so waves differ in character, not just in amount.</summary>
    public List<DirtMood>? Moods { get; init; }
    public List<DirtKind>? Kinds { get; init; }
}

/// <summary>A mood: kind name → count multiplier (a kind it doesn't list keeps 1).</summary>
public sealed record DirtMood
{
    public string Name { get; init; } = "";
    public float Weight { get; init; } = 1f;
    public Dictionary<string, float>? Kinds { get; init; }
}

/// <summary>
/// One kind of dirt. <c>Shape</c>: "stain", "scorch", "puddle", "scuff", "chips", "streak" (wall drips) or "edge" (grime along
/// the base of walls and cover); <c>Place</c>: "floor" (default; anywhere open), "edge" (along obstacle and boundary bases) or
/// "wall" (on the camera-facing face of the far wall and tall obstacles). <c>Count</c> is per 100 m² of floor, or per 10 m of
/// edge / wall. <c>Size</c> is the decal's long side in metres (edge: its length; wall: its drip height) and <c>Elongation</c>
/// its short side as a fraction of the long one (edge: its depth across the floor, in metres, as a range).
/// </summary>
public sealed record DirtKind
{
    public string Name { get; init; } = "";
    public string Shape { get; init; } = "stain";
    public string Place { get; init; } = "floor";
    public float[]? Count { get; init; }
    public float[]? Size { get; init; }
    public float[]? Elongation { get; init; }
    public string Color { get; init; } = "#101213";
    public float[]? Alpha { get; init; }
    /// <summary>Decals dropped together (debris, spatter): each is placed within <c>Spread</c> metres of the cluster centre.</summary>
    public int[]? Cluster { get; init; }
    public float Spread { get; init; } = 0.8f;
}

/// <summary>The presentation-only RNG (splitmix64); never the sim's streams, so replays and the golden hash can't move.</summary>
internal struct DirtRng
{
    private ulong _s;
    public DirtRng(ulong seed) { _s = seed; Next(); }

    public ulong Next()
    {
        ulong z = _s += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public float F() => (Next() >> 40) / (float)(1UL << 24);
    public float Range(float a, float b) => a + (b - a) * F();
    public int Int(int a, int b) => Math.Min(b, a + (int)(F() * (b - a + 1)));

    public static ulong Mix(ulong a, ulong b)
    {
        ulong z = a ^ (b + 0x9E3779B97F4A7C15UL + (a << 6) + (a >> 2));
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>FNV-1a, so a name gives the same number every run (string.GetHashCode doesn't).</summary>
    public static ulong Fnv(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
        return h;
    }
}

/// <summary>
/// Builds a wave's stage dirt (G10): seeded from the run seed, the wave index and the arena, so every wave of a run looks a
/// little different and the same run always shows the same dirt. Decals sit on the floor below everything else (ground
/// layer, style guide §3), in one MultiMesh per kind.
/// Readability guards (applied here, so bad data can't break them): saturation ≤ 0.25, strength ≤ 0.5, floor decals ≤ 4 m,
/// ≤ 600 decals in all.
/// </summary>
public static class StageDirt
{
    private const float FloorY = 0.012f;       // under the friendly ground effects (0.02), hostile ones (0.03), markers and pickups
    private const float MaxSaturation = 0.25f;
    private const float MaxAlpha = 0.5f;
    private const float MaxFloorSize = 4f;
    private const int MaxDecals = 600;

    private static Shader? _shader;
    private static Mesh? _floorMesh, _wallMesh;

    private readonly record struct Edge(float X, float Z, float Tx, float Tz, float Nx, float Nz, float Length);
    private readonly record struct WallFace(float X0, float X1, float Z, float Height);

    /// <summary>The dirt node for this wave (null when the set has no kinds). <paramref name="summary"/> says what was built.</summary>
    public static Node3D? Build(DirtDef def, ArenaLayout layout, ulong runSeed, int wave, string arenaId, out string summary)
    {
        summary = "";
        if (def.Kinds is not { Count: > 0 } kinds) return null;
        ulong seed = DirtRng.Mix(DirtRng.Mix(runSeed, (ulong)wave + 1), DirtRng.Fnv(arenaId));
        var rng = new DirtRng(seed);

        float[] range = def.Dirtiness is { Length: >= 2 } ? def.Dirtiness : [0.4f, 1f];
        float dirtiness = Math.Clamp(rng.Range(Math.Min(range[0], range[1]), Math.Max(range[0], range[1])), 0f, 2f);
        DirtMood? mood = PickMood(def.Moods, ref rng);

        float hw = layout.HalfWidth, hd = layout.HalfDepth;
        var blockers = new List<Rect>(layout.Obstacles);
        for (int i = 0; i < layout.BreakableCount; i++) blockers.Add(layout.Breakable(i));
        List<Edge> edges = Edges(layout);
        List<WallFace> walls = WallFaces(layout);
        float edgeLength = edges.Sum(e => e.Length), wallLength = walls.Sum(w => w.X1 - w.X0);
        float area = layout.Width * layout.Depth;

        var root = new Node3D { Name = "StageDirt" };
        int total = 0;
        foreach (DirtKind kind in kinds)
        {
            string name = string.IsNullOrEmpty(kind.Name) ? kind.Shape : kind.Name;
            var krng = new DirtRng(DirtRng.Mix(seed, DirtRng.Fnv(name))); // its own stream: adding a kind never reshuffles the others
            int shape = ShapeIndex(kind.Shape);
            if (shape < 0) continue;
            bool onWall = kind.Place == "wall", onEdge = kind.Place == "edge";
            if ((onWall && walls.Count == 0) || (onEdge && edges.Count == 0)) continue;

            float[] count = kind.Count is { Length: >= 2 } ? kind.Count : [0f, 0f];
            float mult = mood?.Kinds != null && mood.Kinds.TryGetValue(name, out float w) ? w : 1f;
            float basis = onWall ? wallLength / 10f : onEdge ? edgeLength / 10f : area / 100f;
            float wanted = krng.Range(Math.Min(count[0], count[1]), Math.Max(count[0], count[1])) * basis * dirtiness * mult;
            int n = (int)MathF.Floor(wanted + krng.F()); // fractional counts round at random, so a thin kind still turns up now and then
            n = Math.Min(n, MaxDecals - total);
            if (n <= 0) continue;

            Color tint = Guard(kind.Color);
            float[] alpha = kind.Alpha is { Length: >= 2 } ? kind.Alpha : [0.2f, 0.4f];
            float[] size = kind.Size is { Length: >= 2 } ? kind.Size : [1f, 2f];
            float[] elong = kind.Elongation is { Length: >= 2 } ? kind.Elongation : [0.7f, 1f];
            int[] cluster = kind.Cluster is { Length: >= 2 } ? kind.Cluster : [1, 1];

            var items = new List<(Transform3D T, Color C, float Seed)>(n);
            int guard = 0;
            while (items.Count < n && guard++ < n * 12)
            {
                int group = Math.Max(1, krng.Int(Math.Min(cluster[0], cluster[1]), Math.Max(cluster[0], cluster[1])));
                float cx = 0f, cz = 0f; Edge edge = default; WallFace face = default; float along = 0f;
                if (onEdge)
                {
                    edge = PickEdge(edges, edgeLength, ref krng);
                    along = krng.F();
                }
                else if (onWall)
                {
                    face = PickWall(walls, wallLength, ref krng);
                    cx = krng.Range(face.X0, face.X1);
                }
                else
                {
                    cx = krng.Range(-hw, hw);
                    cz = krng.Range(-hd, hd);
                }
                for (int g = 0; g < group && items.Count < n; g++)
                {
                    float a = Math.Clamp(krng.Range(Math.Min(alpha[0], alpha[1]), Math.Max(alpha[0], alpha[1])), 0f, MaxAlpha);
                    float sd = krng.F();
                    var color = new Color(tint.R, tint.G, tint.B, a);
                    float s = krng.Range(Math.Min(size[0], size[1]), Math.Max(size[0], size[1]));
                    float e = krng.Range(Math.Min(elong[0], elong[1]), Math.Max(elong[0], elong[1]));
                    if (onEdge)
                    {
                        // Along the wall base: s long, e deep (metres), clear of the corners.
                        float len = Math.Min(s, edge.Length);
                        float d = 0.15f + e;
                        float t = (len / 2f + along * Math.Max(0f, edge.Length - len)) - edge.Length / 2f;
                        float px = edge.X + edge.Tx * t + edge.Nx * (d / 2f), pz = edge.Z + edge.Tz * t + edge.Nz * (d / 2f);
                        if (!Open(px, pz, hw, hd, blockers, 0f)) continue;
                        var bx = new Vector3(edge.Tx, 0f, edge.Tz) * len;
                        var bz = new Vector3(edge.Nx, 0f, edge.Nz) * d;
                        items.Add((new Transform3D(new Basis(bx, Vector3.Up, bz), new Vector3(px, FloorY, pz)), color, sd));
                    }
                    else if (onWall)
                    {
                        float h = Math.Min(s, face.Height);
                        float wdt = Math.Max(0.25f, h * e);
                        float x = Math.Clamp(cx + krng.Range(-0.5f, 0.5f), face.X0 + wdt / 2f, Math.Max(face.X0 + wdt / 2f, face.X1 - wdt / 2f));
                        var basisW = Basis.FromScale(new Vector3(wdt, h, 1f));
                        items.Add((new Transform3D(basisW, new Vector3(x, face.Height - h / 2f, face.Z + 0.02f)), color, sd));
                    }
                    else
                    {
                        float px = cx + (group > 1 ? krng.Range(-kind.Spread, kind.Spread) : 0f);
                        float pz = cz + (group > 1 ? krng.Range(-kind.Spread, kind.Spread) : 0f);
                        s = Math.Min(s, MaxFloorSize);
                        if (!Open(px, pz, hw, hd, blockers, 0.15f)) continue;
                        float yaw = krng.Range(0f, Mathf.Tau);
                        var basisF = new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(s, 1f, s * e));
                        items.Add((new Transform3D(basisF, new Vector3(px, FloorY, pz)), color, sd));
                    }
                }
            }
            if (items.Count == 0) continue;
            root.AddChild(MakeKind(name, shape, onWall, items, hw, hd));
            total += items.Count;
        }
        summary = $"stage dirt: {arenaId} wave {wave}: mood '{mood?.Name ?? "-"}', dirtiness {dirtiness:0.00}, {total} decals";
        return root;
    }

    private static MultiMeshInstance3D MakeKind(string name, int shape, bool wall, List<(Transform3D T, Color C, float Seed)> items, float hw, float hd)
    {
        _shader ??= GD.Load<Shader>("res://shaders/dirt_decal.gdshader");
        var mat = new ShaderMaterial { Shader = _shader, RenderPriority = -8 };
        mat.SetShaderParameter("shape", shape);
        mat.SetShaderParameter("wall", wall);
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = wall ? _wallMesh ??= new PlaneMesh { Size = new Vector2(1f, 1f), Orientation = PlaneMesh.OrientationEnum.Z } : _floorMesh ??= new PlaneMesh { Size = new Vector2(1f, 1f) },
            InstanceCount = items.Count,
        };
        for (int i = 0; i < items.Count; i++)
        {
            mm.SetInstanceTransform(i, items[i].T);
            mm.SetInstanceColor(i, items[i].C.SrgbToLinear() with { A = items[i].C.A });
            mm.SetInstanceCustomData(i, new Color(items[i].Seed, 0f, 0f, 0f));
        }
        mm.CustomAabb = new Aabb(new Vector3(-hw - 2f, -0.5f, -hd - 2f), new Vector3(hw * 2f + 4f, 3f, hd * 2f + 4f));
        return new MultiMeshInstance3D { Name = name, Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    private static int ShapeIndex(string shape) => shape switch
    {
        "stain" => 0, "scorch" => 1, "puddle" => 2, "scuff" => 3, "chips" => 4, "streak" => 5, "edge" => 6, _ => -1,
    };

    /// <summary>The data colour with its saturation capped (decoration is ≤ 25% saturated, style guide §3), so no dirt reads as an element or a hazard.</summary>
    private static Color Guard(string hex)
    {
        Color c = Color.FromString(hex, new Color(0.07f, 0.07f, 0.08f));
        if (c.S > MaxSaturation) c.S = MaxSaturation;
        return c;
    }

    private static DirtMood? PickMood(List<DirtMood>? moods, ref DirtRng rng)
    {
        if (moods is not { Count: > 0 }) return null;
        float total = moods.Sum(m => Math.Max(0f, m.Weight));
        if (total <= 0f) return null;
        float roll = rng.F() * total;
        foreach (DirtMood m in moods)
        {
            roll -= Math.Max(0f, m.Weight);
            if (roll <= 0f) return m;
        }
        return moods[^1];
    }

    private static bool Open(float x, float z, float hw, float hd, List<Rect> blockers, float pad)
    {
        if (MathF.Abs(x) > hw || MathF.Abs(z) > hd) return false;
        foreach (Rect r in blockers) if (r.Contains(x, -z, pad)) return false; // sim y = -world z
        return true;
    }

    /// <summary>Wall bases: the four boundary sides and every obstacle side, each with the normal pointing out over the open floor (world coordinates).</summary>
    private static List<Edge> Edges(ArenaLayout layout)
    {
        float hw = layout.HalfWidth, hd = layout.HalfDepth;
        var list = new List<Edge>
        {
            new(0f, -hd, 1f, 0f, 0f, 1f, layout.Width),   // far wall
            new(0f, hd, 1f, 0f, 0f, -1f, layout.Width),   // near wall
            new(-hw, 0f, 0f, 1f, 1f, 0f, layout.Depth),   // left
            new(hw, 0f, 0f, 1f, -1f, 0f, layout.Depth),   // right
        };
        foreach (Rect r in layout.Obstacles)
        {
            float w = r.MaxX - r.MinX, d = r.MaxY - r.MinY, cx = (r.MinX + r.MaxX) / 2f, cz = -(r.MinY + r.MaxY) / 2f;
            if (w < 0.6f || d < 0.6f) continue;
            list.Add(new(cx, -r.MinY, 1f, 0f, 0f, 1f, w));   // camera-side face
            list.Add(new(cx, -r.MaxY, 1f, 0f, 0f, -1f, w));  // far side
            list.Add(new(r.MinX, cz, 0f, 1f, -1f, 0f, d));
            list.Add(new(r.MaxX, cz, 0f, 1f, 1f, 0f, d));
        }
        return list;
    }

    /// <summary>Faces the camera sees: the far wall's inner face and the camera-side face of every shot-blocking obstacle.</summary>
    private static List<WallFace> WallFaces(ArenaLayout layout)
    {
        var list = new List<WallFace> { new(-layout.HalfWidth, layout.HalfWidth, -layout.HalfDepth, 1.2f) };
        foreach (Rect r in layout.Obstacles)
            if (r.BlocksShots && r.MaxX - r.MinX >= 0.8f) list.Add(new(r.MinX, r.MaxX, -r.MinY, 1.2f));
        return list;
    }

    private static Edge PickEdge(List<Edge> edges, float total, ref DirtRng rng)
    {
        float roll = rng.F() * total;
        foreach (Edge e in edges) { roll -= e.Length; if (roll <= 0f) return e; }
        return edges[^1];
    }

    private static WallFace PickWall(List<WallFace> walls, float total, ref DirtRng rng)
    {
        float roll = rng.F() * total;
        foreach (WallFace w in walls) { roll -= w.X1 - w.X0; if (roll <= 0f) return w; }
        return walls[^1];
    }
}
