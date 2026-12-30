using System.Collections.Generic;
using System.Linq;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Puts an implant kit piece on a rigged character (style guide §11), for the game (WorldView.Implants.cs) and for any screen that
/// shows the character. The piece's <c>mount</c> says how it sits; the wearer's <c>implantFit</c> corrects it for one body.
/// </summary>
public static class ImplantMount
{
    /// <summary>Places a piece by its <see cref="MountDef"/>, in the skeleton's rest frame, on a bone attachment.</summary>
    public static List<Node3D> Mount(Presentation presentation, Node3D rig, MeshInstance3D? model, PresentationEntry? wearer, string kit)
    {
        Aabb body = model?.Mesh?.GetAabb() ?? new Aabb(Vector3.Zero, Vector3.One);
        var nodes = new List<Node3D>();
        if (rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault() is not Skeleton3D skel) return nodes;
        PresentationEntry entry = presentation.Entry(kit)!;
        MountDef mt = entry.Mount!;
        ImplantFitDef? fit = wearer?.ImplantFit?.GetValueOrDefault(kit[(kit.LastIndexOf('-') + 1)..]); // this body's own correction for the slot
        Mesh mesh = presentation.MeshFor(kit)!;
        Aabb box = mesh.GetAabb();
        float pieceH = Mathf.Max(box.Size.Y, 1e-3f), pieceW = Mathf.Max(Mathf.Max(box.Size.X, box.Size.Z), 1e-3f);
        float bodyH = Mathf.Max(body.Size.Y, 1e-3f);
        float top = body.End.Y; // Godot bones carry no tail: the crown comes from the skinned mesh (skeleton space)

        foreach (int side in mt.Mirror ? new[] { 1, -1 } : new[] { 1 })
        {
            string Sided(string b) => mt.Mirror ? $"{b}.{(side > 0 ? "L" : "R")}" : b;
            int bone = WorldView.Bone(skel, Sided(mt.Bone));
            if (bone < 0) continue;
            Vector3 origin = skel.GetBoneGlobalRest(bone).Origin;
            if (mt.Next != null && WorldView.Bone(skel, Sided(mt.Next)) is int nb and >= 0)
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
                int endBone = mt.Next != null ? WorldView.Bone(skel, Sided(mt.Next)) : -1;
                if (endBone < 0 && skel.GetBoneChildren(bone) is { Length: > 0 } kids) endBone = kids[0];
                Vector3 b = endBone >= 0 ? skel.GetBoneGlobalRest(endBone).Origin : a + Vector3.Down * 0.25f * bodyH;
                float len = Mathf.Max((b - a).Length(), 1e-3f);
                Vector3 dir = (b - a) / len;
                float radius = LimbRadius(model, skel, bone, a, b);
                if (mt.Mirror && WorldView.Bone(skel, $"{mt.Bone}.{(side > 0 ? "R" : "L")}") is int twin and >= 0)
                {
                    // The same thickness on both sides (skin weights are rarely exactly mirrored).
                    Vector3 ta = skel.GetBoneGlobalRest(twin).Origin;
                    radius = Mathf.Max(radius, LimbRadius(model, skel, twin, ta, ta + (b - a)));
                }
                // Generated meshes weight coat skirts and tanks to the limbs too: keep the cuff to a limb's size.
                radius = Mathf.Clamp(radius, 0.04f * bodyH, 0.085f * bodyH);
                // The width always wraps the limb; the height takes at most `size` of the segment, flattening the
                // piece into a band on a short limb rather than letting it cross the joint.
                float sw = mt.Girth * 2f * radius / pieceW;
                float sh = Mathf.Min(sw, mt.Size * len / pieceH);
                stretch = sh / sw;
                float halfShare = Mathf.Min(0.5f, sh * pieceH * 0.5f / len);
                float t = Mathf.Clamp(fit?.Along ?? mt.Along, halfShare, 1f - halfShare);
                at = a + (b - a) * t;
                Vector3 outward = new Vector3(side, 0f, 0f);
                outward = (outward - dir * outward.Dot(dir)).Normalized();
                at += outward * mt.Offset[0] * radius + Vector3.Up * mt.Offset[1] * radius;
                // The shortest turn taking "down" onto the limb: an upright piece lies along the limb, top toward the joint.
                // `follow` below 1 stands it up again, for bodies whose bones slope more than the limb you see.
                if (dir.Dot(Vector3.Down) > -0.999f) along = new Basis(Quaternion.Identity.Slerp(new Quaternion(Vector3.Down, dir), Mathf.Clamp(fit?.Follow ?? 1f, 0f, 1f)));
                size = sw * (mt.SizeBy == "width" ? pieceW : pieceH);
            }
            else if (mt.Fit == "crown")
            {
                // Fit to the head mesh itself (bone origins sit at the neck, off the head's centre).
                (Vector3 c, float w, top) = Crown(model, skel, bone, origin.Y, top);
                size = w * mt.Size;
                at = new Vector3(c.X, top - size * mt.Offset[1], c.Z);
            }
            else
            {
                at = origin + new Vector3(side * mt.Offset[0], mt.Offset[1], mt.Offset[2]) * bodyH;
                if (mt.Depth == "back") at.Z = body.Position.Z + mt.Offset[2] * bodyH;
            }
            if (fit != null) at += new Vector3(side * fit.Offset[0], fit.Offset[1], fit.Offset[2]) * bodyH;
            var att = new BoneAttachment3D { BoneName = skel.GetBoneName(bone) };
            skel.AddChild(att);
            float s = size / (mt.SizeBy == "width" ? pieceW : pieceH) * entry.Scale * (wearer?.ImplantScale ?? 1f) * (fit?.Scale ?? 1f);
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
    /// between the neck and the top of the head, and that top. Only what moves with the head counts: a crest or a tank on
    /// the back can stand taller than it (Overclocked's fins).</summary>
    private static (Vector3 Centre, float Width, float Top) Crown(MeshInstance3D? model, Skeleton3D skel, int bone, float neckY, float topY)
    {
        List<Vector3> head = HeadVerts(model, skel, bone);
        if (head.Count > 0) topY = head.Max(v => v.Y);
        float cut = topY - (topY - neckY) * 0.35f;
        List<Vector3> crown = [.. head.Where(v => v.Y >= cut)];
        if (crown.Count == 0) return (new Vector3(0f, topY, 0f), (topY - neckY) * 0.9f, topY);
        return (crown.Aggregate(Vector3.Zero, (a, v) => a + v) / crown.Count, crown.Max(v => v.X) - crown.Min(v => v.X), topY);
    }

    /// <summary>The rest mesh's vertices that follow <paramref name="bone"/>; all of them when the mesh has no skin.</summary>
    private static List<Vector3> HeadVerts(MeshInstance3D? model, Skeleton3D skel, int bone)
    {
        var all = new List<Vector3>();
        var own = new List<Vector3>();
        if (model?.Mesh is not Mesh m) return all;
        HashSet<int> binds = Binds(model, skel, bone);
        for (int sIdx = 0; sIdx < m.GetSurfaceCount(); sIdx++)
        {
            var arrays = m.SurfaceGetArrays(sIdx);
            var verts = (Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
            all.AddRange(verts);
            if (binds.Count == 0 || arrays[(int)Mesh.ArrayType.Bones].VariantType != Variant.Type.PackedInt32Array || arrays[(int)Mesh.ArrayType.Weights].VariantType != Variant.Type.PackedFloat32Array) continue;
            var bones = (int[])arrays[(int)Mesh.ArrayType.Bones];
            var weights = (float[])arrays[(int)Mesh.ArrayType.Weights];
            int per = verts.Length > 0 ? bones.Length / verts.Length : 0;
            for (int v = 0; v < verts.Length; v++)
            {
                float w = 0f;
                for (int k = 0; k < per; k++) if (binds.Contains(bones[v * per + k])) w += weights[v * per + k];
                if (w > 0.5f) own.Add(verts[v]);
            }
        }
        return own.Count > 0 ? own : all;
    }

    /// <summary>The skin's entries for a bone.</summary>
    private static HashSet<int> Binds(MeshInstance3D mi, Skeleton3D skel, int bone)
    {
        var binds = new HashSet<int>();
        if (mi.Skin is Skin skin)
            for (int i = 0; i < skin.GetBindCount(); i++)
            {
                int sb = skin.GetBindBone(i);
                if (sb < 0) sb = skel.FindBone(skin.GetBindName(i));
                if (sb == bone) binds.Add(i);
            }
        return binds;
    }

    /// <summary>
    /// How thick a limb is around the segment a → b: the median distance from the segment's axis of the rest
    /// mesh vertices mostly weighted to <paramref name="bone"/> (or, without skin data, of the vertices beside the
    /// segment on its side of the body). Falls back to a quarter of the segment's length.
    /// </summary>
    private static float LimbRadius(MeshInstance3D? model, Skeleton3D skel, int bone, Vector3 a, Vector3 b)
    {
        float len = Mathf.Max((b - a).Length(), 1e-3f);
        Vector3 dir = (b - a) / len;
        if (model is not MeshInstance3D mi || mi.Mesh is not Mesh m) return 0.25f * len;
        HashSet<int> binds = Binds(mi, skel, bone);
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
}
