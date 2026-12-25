using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Implant kit pieces on rigged characters (style guide §11; M6 B1b): one piece per strain per body slot, the
/// presentation entry <c>implant/&lt;strain&gt;-&lt;slot&gt;</c> (e.g. <c>implant/myo-head</c>). Body slots come from the
/// registry and each piece's <c>mount</c> says where it sits (rule 9: a new slot or strain is data). A piece rides on its
/// bone, sized from that character's own skeleton and mesh, so one piece fits all characters. Presentation only: it
/// reads <see cref="World.ImplantIn"/>, never writes the world.
/// </summary>
public sealed partial class WorldView
{
    /// <summary>Dev flag <c>--implant-kit &lt;strain&gt;</c>: every player wears that strain's whole kit (art review shots).</summary>
    public string? ImplantKitOverride { get; set; }

    private readonly Dictionary<(int Player, string Slot), (string? Kit, List<Node3D> Nodes)> _kitMounted = [];

    /// <summary>Mounts or removes kit pieces when a player's implants (or the override) change.</summary>
    private void UpdateImplants(World w, int p)
    {
        if (_playerRig[p] is not Node3D rig) return;
        _bodySlots ??= Ui.Ui.BodySlots.ToArray(); // the property builds a new list per call; the registry is fixed for the run
        foreach (string slot in _bodySlots)
        {
            string? kit;
            if (ImplantKitOverride != null) kit = KitFor($"override:{ImplantKitOverride}", slot, ImplantKitOverride);
            else kit = w.ImplantIn(p, slot) is string id ? KitFor(id, slot, null) : null;
            _kitMounted.TryGetValue((p, slot), out var cur);
            if (cur.Kit == kit && AllValid(cur.Nodes, kit)) continue;
            if (cur.Nodes != null)
                foreach (Node3D n in cur.Nodes)
                    if (GodotObject.IsInstanceValid(n)) n.QueueFree();
            Aabb body = _playerModel[p]?.Mesh?.GetAabb() ?? new Aabb(Vector3.Zero, Vector3.One);
            _kitMounted[(p, slot)] = (kit, kit == null ? [] : Mount(p, rig, kit, body));
        }
    }

    // The kit id per (implant, slot): built once, so the per-frame check allocates nothing (M6 perf: it was ~9 KiB a frame at 4P).
    private readonly Dictionary<(string Implant, string Slot), string?> _kitIds = [];
    private string[]? _bodySlots;

    private string? KitFor(string implant, string slot, string? strainOverride)
    {
        if (_kitIds.TryGetValue((implant, slot), out string? cached)) return cached;
        string slotName = slot[(slot.IndexOf(':') + 1)..];
        string strain = strainOverride ?? _content.Mutation(implant).Strain;
        string kit = $"implant/{strain[(strain.IndexOf(':') + 1)..]}-{slotName}";
        if (Presentation.MeshFor(kit) == null || Presentation.Entry(kit)?.Mount == null) return _kitIds[(implant, slot)] = null; // no model yet
        return _kitIds[(implant, slot)] = kit;
    }

    private static bool AllValid(List<Node3D>? nodes, string? kit)
    {
        if (nodes == null) return kit == null;
        for (int i = 0; i < nodes.Count; i++) if (!GodotObject.IsInstanceValid(nodes[i])) return false;
        return true;
    }

    /// <summary>Places a piece by its <see cref="MountDef"/>, in the skeleton's rest frame, on a bone attachment.</summary>
    private List<Node3D> Mount(int player, Node3D rig, string kit, Aabb body)
    {
        var nodes = new List<Node3D>();
        if (rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault() is not Skeleton3D skel) return nodes;
        PresentationEntry entry = Presentation.Entry(kit)!;
        MountDef mt = entry.Mount!;
        Mesh mesh = Presentation.MeshFor(kit)!;
        Aabb box = mesh.GetAabb();
        float pieceH = Mathf.Max(box.Size.Y, 1e-3f), pieceW = Mathf.Max(Mathf.Max(box.Size.X, box.Size.Z), 1e-3f);
        float bodyH = Mathf.Max(body.Size.Y, 1e-3f);
        float top = body.End.Y; // Godot bones carry no tail: the crown comes from the skinned mesh (skeleton space)

        foreach (int side in mt.Mirror ? new[] { 1, -1 } : new[] { 1 })
        {
            string Sided(string b) => mt.Mirror ? $"{b}.{(side > 0 ? "L" : "R")}" : b;
            int bone = Bone(skel, Sided(mt.Bone));
            if (bone < 0) continue;
            Vector3 origin = skel.GetBoneGlobalRest(bone).Origin;
            if (mt.Next != null && Bone(skel, Sided(mt.Next)) is int nb and >= 0)
                origin = origin.Lerp(skel.GetBoneGlobalRest(nb).Origin, mt.Along);
            float size = mt.Size * bodyH;
            Vector3 at;
            Basis along = Basis.Identity; // "limb": turns the piece's height onto the limb segment
            float stretch = 1f;           // "limb": the piece's height scale relative to its width scale
            if (mt.Fit == "limb")
            {
                // Fit the limb segment itself (F13): a piece sized from the whole body overran short limbs (Bulwark's
                // 0.1 u thigh wore a 0.15 u cuff across the knee), so it couldn't bend with the leg.
                Vector3 a = skel.GetBoneGlobalRest(bone).Origin;
                int endBone = mt.Next != null ? Bone(skel, Sided(mt.Next)) : -1;
                if (endBone < 0 && skel.GetBoneChildren(bone) is { Length: > 0 } kids) endBone = kids[0];
                Vector3 b = endBone >= 0 ? skel.GetBoneGlobalRest(endBone).Origin : a + Vector3.Down * 0.25f * bodyH;
                float len = Mathf.Max((b - a).Length(), 1e-3f);
                Vector3 dir = (b - a) / len;
                float radius = LimbRadius(player, skel, bone, a, b);
                if (mt.Mirror && Bone(skel, $"{mt.Bone}.{(side > 0 ? "R" : "L")}") is int twin and >= 0)
                {
                    // The same thickness on both sides (skin weights are rarely exactly mirrored).
                    Vector3 ta = skel.GetBoneGlobalRest(twin).Origin;
                    radius = Mathf.Max(radius, LimbRadius(player, skel, twin, ta, ta + (b - a)));
                }
                // Generated meshes weight coat skirts and tanks to the limbs too: keep the cuff to a limb's size.
                radius = Mathf.Clamp(radius, 0.04f * bodyH, 0.085f * bodyH);
                // The width always wraps the limb; the height takes at most `size` of the segment, flattening the
                // piece into a band on a short limb rather than letting it cross the joint.
                float sw = mt.Girth * 2f * radius / pieceW;
                float sh = Mathf.Min(sw, mt.Size * len / pieceH);
                stretch = sh / sw;
                float halfShare = Mathf.Min(0.5f, sh * pieceH * 0.5f / len);
                float t = Mathf.Clamp(mt.Along, halfShare, 1f - halfShare);
                at = a + (b - a) * t;
                Vector3 outward = new Vector3(side, 0f, 0f);
                outward = (outward - dir * outward.Dot(dir)).Normalized();
                at += outward * mt.Offset[0] * radius + Vector3.Up * mt.Offset[1] * radius;
                // The shortest turn taking "down" onto the limb: an upright piece lies along the limb, top toward the joint.
                if (dir.Dot(Vector3.Down) > -0.999f) along = new Basis(new Quaternion(Vector3.Down, dir));
                size = sw * (mt.SizeBy == "width" ? pieceW : pieceH);
            }
            else if (mt.Fit == "crown")
            {
                // Fit to the head mesh itself (bone origins sit at the neck, off the head's centre).
                (Vector3 c, float w) = Crown(player, origin.Y, top);
                size = w * mt.Size;
                at = new Vector3(c.X, top - size * mt.Offset[1], c.Z);
            }
            else
            {
                at = origin + new Vector3(side * mt.Offset[0], mt.Offset[1], mt.Offset[2]) * bodyH;
                if (mt.Depth == "back") at.Z = body.Position.Z + mt.Offset[2] * bodyH;
            }
            var att = new BoneAttachment3D { BoneName = skel.GetBoneName(bone) };
            skel.AddChild(att);
            float s = size / (mt.SizeBy == "width" ? pieceW : pieceH) * entry.Scale * (_playerModelEntry[player]?.ImplantScale ?? 1f);
            var basis = along * new Basis(Vector3.Up, Mathf.DegToRad(entry.YawDegrees)).Scaled(new Vector3(s * side, s * stretch, s)); // mirrored pair
            // Bone-fitted pieces are centred on the anchor; crown pieces put their rim (the mesh bottom) on it, so parts
            // standing up from a cap (Volt's prongs) don't push the cap down into the head.
            Vector3 centre = basis * (mt.Fit == "crown"
                ? box.Position + new Vector3(box.Size.X * 0.5f, 0f, box.Size.Z * 0.5f)
                : box.Position + box.Size * 0.5f);
            var piece = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
            att.AddChild(piece);
            piece.Transform = skel.GetBoneGlobalRest(bone).AffineInverse() * new Transform3D(basis, at - centre);
            nodes.Add(att);
        }
        return nodes;
    }

    /// <summary>The crown of a character's head in its rest mesh: centroid and width of the vertices in the top 35%
    /// between the neck and the top of the head.</summary>
    private (Vector3 Centre, float Width) Crown(int player, float neckY, float topY)
    {
        Mesh? m = _playerModel[player]?.Mesh;
        float cut = topY - (topY - neckY) * 0.35f;
        Vector3 sum = Vector3.Zero; int n = 0; float minX = float.MaxValue, maxX = float.MinValue;
        for (int sIdx = 0; m != null && sIdx < m.GetSurfaceCount(); sIdx++)
        {
            var verts = (Vector3[])m.SurfaceGetArrays(sIdx)[(int)Mesh.ArrayType.Vertex];
            foreach (Vector3 v in verts)
            {
                if (v.Y < cut) continue;
                sum += v; n++;
                minX = Mathf.Min(minX, v.X); maxX = Mathf.Max(maxX, v.X);
            }
        }
        return n == 0 ? (new Vector3(0f, topY, 0f), (topY - neckY) * 0.9f) : (sum / n, maxX - minX);
    }

    /// <summary>
    /// How thick a limb is around the segment a → b: the median distance from the segment's axis of the rest
    /// mesh vertices mostly weighted to <paramref name="bone"/> (or, without skin data, of the vertices beside the
    /// segment on its side of the body). Falls back to a quarter of the segment's length.
    /// </summary>
    private float LimbRadius(int player, Skeleton3D skel, int bone, Vector3 a, Vector3 b)
    {
        float len = Mathf.Max((b - a).Length(), 1e-3f);
        Vector3 dir = (b - a) / len;
        if (_playerModel[player] is not MeshInstance3D mi || mi.Mesh is not Mesh m) return 0.25f * len;
        var binds = new HashSet<int>();
        if (mi.Skin is Skin skin)
            for (int i = 0; i < skin.GetBindCount(); i++)
            {
                int sb = skin.GetBindBone(i);
                if (sb < 0) sb = skel.FindBone(skin.GetBindName(i));
                if (sb == bone) binds.Add(i);
            }
        var dists = new List<float>();
        for (int sIdx = 0; sIdx < m.GetSurfaceCount(); sIdx++)
        {
            var arrays = m.SurfaceGetArrays(sIdx);
            var verts = (Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
            int[]? bones = arrays[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.PackedInt32Array ? (int[])arrays[(int)Mesh.ArrayType.Bones] : null;
            float[]? weights = arrays[(int)Mesh.ArrayType.Weights].VariantType == Variant.Type.PackedFloat32Array ? (float[])arrays[(int)Mesh.ArrayType.Weights] : null;
            int per = bones != null && verts.Length > 0 ? bones.Length / verts.Length : 0;
            for (int v = 0; v < verts.Length; v++)
            {
                if (binds.Count > 0 && per > 0 && weights != null)
                {
                    int best = 0;
                    for (int k = 1; k < per; k++) if (weights[v * per + k] > weights[v * per + best]) best = k;
                    if (!binds.Contains(bones![v * per + best])) continue;
                }
                else if (Mathf.Sign(verts[v].X) != Mathf.Sign(a.X) && Mathf.Abs(a.X) > 1e-3f) continue;
                Vector3 d = verts[v] - a;
                float t = d.Dot(dir) / len;
                if (t < 0.15f || t > 0.85f) continue;
                dists.Add((d - dir * (t * len)).Length());
            }
        }
        if (dists.Count < 8) return 0.25f * len;
        dists.Sort();
        return dists[dists.Count / 2];
    }

    // Bone lookups per skeleton and name, cached: the per-frame arm pose asked for the same four bones every frame.
    private static readonly Dictionary<(ulong, string), int> _boneIndex = [];

    private static int Bone(Skeleton3D skel, string name)
    {
        var key = (skel.GetInstanceId(), name);
        if (_boneIndex.TryGetValue(key, out int hit)) return hit;
        int b = skel.FindBone(name);
        return _boneIndex[key] = b >= 0 ? b : skel.FindBone(name.Replace('.', '_'));
    }
}
