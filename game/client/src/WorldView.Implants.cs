using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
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
        foreach (string slot in Ui.Ui.BodySlots)
        {
            string slotName = slot[(slot.IndexOf(':') + 1)..];
            string? kit = null;
            if (ImplantKitOverride != null) kit = $"implant/{ImplantKitOverride}-{slotName}";
            else if (w.ImplantIn(p, slot) is string id)
            {
                string strain = _content.Mutation(id).Strain;
                kit = $"implant/{strain[(strain.IndexOf(':') + 1)..]}-{slotName}";
            }
            if (kit != null && (Presentation.MeshFor(kit) == null || Presentation.Entry(kit)?.Mount == null)) kit = null; // no model yet
            _kitMounted.TryGetValue((p, slot), out var cur);
            if (cur.Kit == kit && (cur.Nodes?.All(GodotObject.IsInstanceValid) ?? kit == null)) continue;
            if (cur.Nodes != null)
                foreach (Node3D n in cur.Nodes)
                    if (GodotObject.IsInstanceValid(n)) n.QueueFree();
            Aabb body = _playerModel[p]?.Mesh?.GetAabb() ?? new Aabb(Vector3.Zero, Vector3.One);
            _kitMounted[(p, slot)] = (kit, kit == null ? [] : Mount(p, rig, kit, body));
        }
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
            if (mt.Fit == "crown")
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
            var basis = new Basis(Vector3.Up, Mathf.DegToRad(entry.YawDegrees)).Scaled(new Vector3(s * side, s, s)); // mirrored pair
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

    private static int Bone(Skeleton3D skel, string name)
    {
        int b = skel.FindBone(name);
        return b >= 0 ? b : skel.FindBone(name.Replace('.', '_'));
    }
}
