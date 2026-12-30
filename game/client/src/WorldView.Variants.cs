using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// What tells the ladder's variants apart (Q-239): parts built onto the model of the enemy whose place they take, the floor ring of
/// a rallying elite, and the second trait of an elite with two. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    /// <summary>Build an entry's <see cref="PresentationEntry.Parts"/> onto a model. Returns the ones that wear the body's looks (hit flash, frost).</summary>
    private List<MeshInstance3D> AddParts(Node3D root, Skeleton3D? skel, PresentationEntry entry)
    {
        var made = new List<MeshInstance3D>();
        foreach (ModelPartDef p in entry.Parts ?? [])
        {
            var node = new MeshInstance3D { Mesh = PartMesh(p, entry) };
            var size = new Vector3(p.Size[0], p.Size[1], p.Size[2]);
            var at = new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(p.Turn[0]), Mathf.DegToRad(p.Turn[1]), Mathf.DegToRad(p.Turn[2]))) * Basis.FromScale(size),
                                     new Vector3(p.At[0], p.At[1], p.At[2]));
            if (skel == null) { node.Transform = at; root.AddChild(node); }
            else
            {
                int bone = p.Bone != null ? skel.FindBone(p.Bone) : -1;
                if (bone < 0) bone = NearestBone(skel, at.Origin);
                var held = new BoneAttachment3D { BoneName = skel.GetBoneName(bone) };
                skel.AddChild(held);
                node.Transform = skel.GetBoneGlobalRest(bone).AffineInverse() * at;
                held.AddChild(node);
            }
            if (!p.Glow) made.Add(node);
        }
        return made;
    }

    private static int NearestBone(Skeleton3D skel, Vector3 at)
    {
        int best = 0;
        float near = float.MaxValue;
        for (int b = 0; b < skel.GetBoneCount(); b++)
        {
            if (skel.GetBoneParent(b) < 0 && skel.GetBoneCount() > 1) continue;
            float d = skel.GetBoneGlobalRest(b).Origin.DistanceTo(at);
            if (d < near) (near, best) = (d, b);
        }
        return best;
    }

    private readonly Dictionary<(string, string, bool), Mesh> _partMeshes = [];

    private Mesh PartMesh(ModelPartDef p, PresentationEntry entry)
    {
        if (p.Model != null && Presentation.MeshAt(p.Model, entry.Id) is Mesh model) return model;
        if (_partMeshes.TryGetValue((p.Shape, p.Color, p.Glow), out Mesh? had)) return had;
        PrimitiveMesh m = p.Shape switch
        {
            "cone" => new CylinderMesh { TopRadius = 0f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 0 },
            "tube" => new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 0 },
            "ball" => new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 },
            _ => new BoxMesh { Size = Vector3.One },
        };
        m.Material = new StandardMaterial3D { AlbedoColor = new Color(p.Color), Roughness = 0.9f, ShadingMode = p.Glow ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel, DisableFog = p.Glow };
        return _partMeshes[(p.Shape, p.Color, p.Glow)] = m;
    }

    // ---------------------------------------------------------------- elites

    /// <summary>The trait whose look the body wears: its own, or the first of a pair.</summary>
    private EliteTraitDef FirstTrait(int trait) =>
        _content.EliteTraits[trait] is { Parts: [string first, ..] } ? _content.EliteTraits[_content.EliteTraitIndex(first)] : _content.EliteTraits[trait];

    private readonly Dictionary<int, StandardMaterial3D> _traitRingMats = [];

    /// <summary>The ring under an elite: hostile red, or the second trait's colour when it has two.</summary>
    private StandardMaterial3D EliteRingMaterial(int trait)
    {
        if (_traitRingMats.TryGetValue(trait, out StandardMaterial3D? m)) return m;
        Color c = _content.EliteTraits[trait] is { Parts: [_, string second] } ? new Color(_content.EliteTraits[_content.EliteTraitIndex(second)].Color) : HostileColor;
        return _traitRingMats[trait] = new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    }

    private readonly List<MeshInstance3D> _rallyRings = [];
    private readonly List<MeshInstance3D> _rallyMarks = [];
    private ArrayMesh? _rallyRing, _rallyMark;
    private StandardMaterial3D? _rallyMat;

    /// <summary>The reach of a rallying elite as a thin dashed ring that turns slowly, and a small mark on everyone it drives on.</summary>
    private void RenderRallies(World w, float a)
    {
        int rings = 0, marks = 0;
        foreach (EnemyState e in w.Enemies)
        {
            if (e.Elite < 0 || _content.EliteTraits[e.Elite].Rally is not { } rally) continue;
            _rallyMat ??= new StandardMaterial3D { AlbedoColor = new Color("#ff8a3d") with { A = 0.55f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            _rallyRing ??= NotchedRing(0.975f, 1f, 24, 0.45f);
            _rallyMark ??= NotchedRing(0.7f, 1f, 3, 0.5f);
            float x = Lerp(e.PrevX, e.X, a), y = Lerp(e.PrevY, e.Y, a);
            MeshInstance3D ring = FromPool(_rallyRings, rings++, _rallyRing, _rallyMat);
            ring.Position = new Vector3(x, 0.045f, -y);
            ring.Scale = new Vector3(rally.Radius, 1f, rally.Radius);
            ring.Rotation = new Vector3(0f, A11y.ReducedMotion ? 0f : (float)_time * 0.35f, 0f);
            foreach (EnemyState o in w.Enemies)
            {
                if (o.Id == e.Id || o.Under || _content.EnemyList[o.Def].Stats.MoveSpeed <= 0f || (o.X - e.X) * (o.X - e.X) + (o.Y - e.Y) * (o.Y - e.Y) > rally.Radius * rally.Radius) continue;
                float r = _content.EnemyList[o.Def].Stats.Radius * 1.25f;
                MeshInstance3D mark = FromPool(_rallyMarks, marks++, _rallyMark, _rallyMat);
                mark.Position = new Vector3(Lerp(o.PrevX, o.X, a), 0.042f, -Lerp(o.PrevY, o.Y, a));
                mark.Scale = new Vector3(r, 1f, r);
            }
        }
        HideFrom(_rallyRings, rings);
        HideFrom(_rallyMarks, marks);
    }
}
