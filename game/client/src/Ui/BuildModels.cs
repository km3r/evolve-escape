using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The 3D pictures on the 3–4P BUILD screen (Q-195): each player's own character wearing their implants, and their held
/// weapons. Stills, not live views: a picture renders once, again only when what it shows changes, and everything is freed
/// when the break closes. At most one body is built per frame. Presentation only.
/// </summary>
public static class BuildModels
{
    /// <summary>The body picture's width ÷ height.</summary>
    public const float BodyAspect = 0.8f;
    public const float WeaponAspect = 1.25f;

    private static Node? _host;
    private static WorldView? _view;
    private static ulong _builtAt = ulong.MaxValue;
    private static readonly Body?[] _bodies = new Body?[SimConstants.MaxPlayers];
    private static readonly Dictionary<string, SubViewport?> _weapons = [];

    /// <summary>A player's body: the picture, and where each body slot is on it (boxes in 0..1 of the picture; two for a pair apart).</summary>
    public sealed class Body
    {
        internal string Key = "";
        internal SubViewport Vp = null!;
        internal Node3D Turn = null!;
        internal Camera3D Cam = null!;
        internal MeshInstance3D? Model;
        internal Skeleton3D? Skel;
        internal bool Back;
        public Dictionary<string, Rect2[]> Slots { get; internal set; } = [];
        public Texture2D Picture => Vp.GetTexture();
    }

    /// <summary>Called once by Main after the world view exists.</summary>
    public static void Init(Node host, WorldView view)
    {
        _host = host;
        _view = view;
    }

    /// <summary>The player's body as it is now, seen from behind when <paramref name="back"/>. Null: no model, or its turn to be built is a frame away.</summary>
    public static Body? BodyOf(World w, int p, bool back)
    {
        if (_host == null || _view is not WorldView view || w.Character(p)?.Id is not string id || view.Presentation.RigFor(id) == null) return null;
        string key = id;
        foreach (string slot in Ui.BodySlots) key += "|" + Kit(view, w, p, slot);
        if (_bodies[p] is Body had && had.Key == key)
        {
            if (had.Back != back) { had.Back = back; Frame(had); }
            return had;
        }
        if (_builtAt == Engine.GetProcessFrames()) return null; // one a frame: fitting the pieces reads the whole mesh
        _builtAt = Engine.GetProcessFrames();
        Free(p);
        return _bodies[p] = Build(view, w, p, id, key, back);
    }

    /// <summary>The kit piece a player wears on a body slot (the override's with <c>--implant-kit</c>), or null: nothing there, or no model yet.</summary>
    private static string? Kit(WorldView view, World w, int p, string slot)
    {
        string? strain = view.ImplantKitOverride is string kit ? kit : w.ImplantIn(p, slot) is string id ? w.Content.Mutation(id).Strain : null;
        if (strain == null) return null;
        string piece = $"implant/{strain[(strain.IndexOf(':') + 1)..]}-{slot[(slot.IndexOf(':') + 1)..]}";
        return view.Presentation.MeshFor(piece) != null && view.Presentation.Entry(piece)?.Mount != null ? piece : null;
    }

    /// <summary>Whether a slot's kit pieces sit on the back (presentation data): they only show from behind.</summary>
    public static bool OnTheBack(string slot) => MountOf(slot)?.Depth == "back";

    /// <summary>Where a slot's kit pieces go: any strain's piece for it says.</summary>
    private static MountDef? MountOf(string slot)
    {
        string end = "-" + slot[(slot.IndexOf(':') + 1)..];
        return _view?.Presentation.Entries.FirstOrDefault(e => e.Mount != null && e.Id.StartsWith("implant/", StringComparison.Ordinal) && e.Id.EndsWith(end, StringComparison.Ordinal))?.Mount;
    }

    /// <summary>A weapon's picture, or null (no model).</summary>
    public static Texture2D? Weapon(string id)
    {
        if (_host == null || _view == null) return null;
        if (!_weapons.TryGetValue(id, out SubViewport? vp)) _weapons[id] = vp = BuildWeapon(id);
        return vp?.GetTexture();
    }

    /// <summary>Frees every picture (the break closed).</summary>
    public static void Release()
    {
        for (int p = 0; p < _bodies.Length; p++) Free(p);
        foreach (SubViewport? vp in _weapons.Values) if (GodotObject.IsInstanceValid(vp)) vp!.QueueFree();
        _weapons.Clear();
    }

    private static void Free(int p)
    {
        if (_bodies[p] is Body b && GodotObject.IsInstanceValid(b.Vp)) b.Vp.QueueFree();
        _bodies[p] = null;
    }

    private static SubViewport Studio(int width, int height, out Camera3D cam)
    {
        var vp = new SubViewport
        {
            Size = new Vector2I(width, height), TransparentBg = true, OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once, Msaa3D = Viewport.Msaa.Msaa4X,
        };
        _host!.AddChild(vp);
        cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, KeepAspect = Camera3D.KeepAspectEnum.Height, Near = 0.05f, Far = 60f };
        vp.AddChild(cam);
        // A bright key from the front left and a softer one from the right: kit pieces and dark weapons have to read at 100 px.
        var key = new DirectionalLight3D { LightEnergy = 1.35f, Rotation = new Vector3(Mathf.DegToRad(-38f), Mathf.DegToRad(-32f), 0f) };
        var fill = new DirectionalLight3D { LightEnergy = 0.55f, Rotation = new Vector3(Mathf.DegToRad(-15f), Mathf.DegToRad(60f), 0f) };
        vp.AddChild(key);
        vp.AddChild(fill);
        vp.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Theme.C(UiTokens.PortraitAmbient), AmbientLightEnergy = 0.9f,
            },
        });
        return vp;
    }

    // ------------------------------------------------------------------ bodies

    private static Body Build(WorldView view, World w, int p, string id, string key, bool back)
    {
        PresentationEntry pe = view.Presentation.Entry(id)!;
        var b = new Body { Key = key, Back = back, Vp = Studio(320, (int)(320 / BodyAspect), out Camera3D cam), Cam = cam, Turn = new Node3D() };
        b.Vp.AddChild(b.Turn);
        var model = new Node3D { Transform = new Transform3D(pe.Fix(), new Vector3(0f, pe.YOffset, 0f)) };
        b.Turn.AddChild(model);
        var rig = (Node3D)view.Presentation.RigFor(id)!.Instantiate();
        model.AddChild(rig);
        b.Model = rig.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().FirstOrDefault();
        if (b.Model != null) b.Model.Mesh = view.Presentation.MeshFor(id);
        b.Skel = rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault();
        // The rest pose, arms out: a slot each side of the torso stays clear of it.
        foreach (string slot in Ui.BodySlots)
            if (Kit(view, w, p, slot) is string kit) ImplantMount.Mount(view.Presentation, rig, b.Model, pe, kit); // as the arena does
        Frame(b);
        return b;
    }

    /// <summary>Turns the body, points the camera so the whole figure fills the picture, finds the slots on it, and renders once.</summary>
    private static void Frame(Body b)
    {
        b.Turn.Rotation = new Vector3(0f, Mathf.DegToRad(b.Back ? 155f : 25f), 0f);
        var bones = SlotBones(b.Skel);
        var points = new Dictionary<string, List<Vector2>[]>();
        Basis view = Basis.FromEuler(new Vector3(Mathf.DegToRad(-14f), 0f, 0f));
        Vector2 min = new(float.MaxValue, float.MaxValue), max = -min;
        Vector2 See(Vector3 at)
        {
            Vector3 v = view.Transposed() * at;
            var s = new Vector2(v.X, v.Y);
            min = min.Min(s);
            max = max.Max(s);
            return s;
        }
        if (b.Model is MeshInstance3D mi && mi.Mesh is Mesh mesh && b.Skel is Skeleton3D skel)
        {
            Transform3D space = skel.GlobalTransform;
            (Transform3D Pose, int Bone)[] binds = mi.Skin is Skin skin
                ? [.. Enumerable.Range(0, skin.GetBindCount()).Select(i => (skin.GetBindBone(i) is int sb and >= 0 ? sb : skel.FindBone(skin.GetBindName(i))) is int bone and >= 0 ? (space * skel.GetBoneGlobalPose(bone) * skin.GetBindPose(i), bone) : (space, -1))]
                : [];
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                Godot.Collections.Array a = mesh.SurfaceGetArrays(s);
                if (a.Count == 0 || a[(int)Mesh.ArrayType.Bones].VariantType != Variant.Type.PackedInt32Array || a[(int)Mesh.ArrayType.Weights].VariantType != Variant.Type.PackedFloat32Array) continue;
                var verts = (Vector3[])a[(int)Mesh.ArrayType.Vertex];
                var ids = (int[])a[(int)Mesh.ArrayType.Bones];
                var weights = (float[])a[(int)Mesh.ArrayType.Weights];
                int per = verts.Length > 0 ? ids.Length / verts.Length : 0;
                for (int v = 0; v < verts.Length && per > 0; v++)
                {
                    int best = 0;
                    for (int k = 1; k < per; k++) if (weights[v * per + k] > weights[v * per + best]) best = k;
                    int bind = ids[v * per + best];
                    if (bind >= binds.Length || binds[bind].Bone < 0) continue;
                    Vector2 at = See(binds[bind].Pose * verts[v]);
                    if (!bones.TryGetValue(binds[bind].Bone, out (string Slot, int Side) of)) continue;
                    if (!points.TryGetValue(of.Slot, out List<Vector2>[]? sides)) points[of.Slot] = sides = [[], []];
                    sides[of.Side].Add(at);
                }
            }
            foreach (MeshInstance3D piece in skel.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(x => x != mi && x.Mesh != null))
            {
                Aabb box = piece.GetAabb();
                for (int k = 0; k < 8; k++) See(piece.GlobalTransform * box.GetEndpoint(k)); // the pieces stay in the picture too
            }
        }
        if (min.X > max.X) (min, max) = (new Vector2(-0.6f, 0f), new Vector2(0.6f, 1.5f));
        Vector2 mid = (min + max) / 2, span = max - min;
        float height = MathF.Max(span.Y, span.X / BodyAspect) * 1.05f, width = height * BodyAspect;
        b.Cam.Size = height;
        b.Cam.Transform = new Transform3D(view, view * new Vector3(mid.X, mid.Y, 20f));
        Vector2 In(Vector2 s) => new((s.X - mid.X) / width + 0.5f, 0.5f - (s.Y - mid.Y) / height);
        b.Slots = [];
        foreach ((string slot, List<Vector2>[] sides) in points)
        {
            Rect2[] boxes = [.. sides.Where(x => x.Count > 0).Select(x => Middle(x, In))];
            b.Slots[slot] = boxes.Length == 2 && boxes[0].Grow(0.03f).Intersects(boxes[1]) ? [boxes[0].Merge(boxes[1])] : boxes;
        }
        b.Vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    /// <summary>The box around a slot's vertices, without the few strays a generated mesh weights to the wrong bone.</summary>
    private static Rect2 Middle(List<Vector2> at, Func<Vector2, Vector2> to)
    {
        float[] x = [.. at.Select(v => v.X).Order()], y = [.. at.Select(v => v.Y).Order()];
        int cut = at.Count / 40;
        Vector2 a = to(new(x[cut], y[cut])), b = to(new(x[^(cut + 1)], y[^(cut + 1)]));
        return new Rect2(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Abs(b.X - a.X), MathF.Abs(b.Y - a.Y));
    }

    /// <summary>Which body slot each bone belongs to: the slot whose kit pieces mount on it or on the nearest bone above it (side 1 = the right one of a pair).</summary>
    private static Dictionary<int, (string Slot, int Side)> SlotBones(Skeleton3D? skel)
    {
        var bones = new Dictionary<int, (string, int)>();
        if (skel == null) return bones;
        var roots = new Dictionary<int, (string, int)>();
        foreach (string slot in Ui.BodySlots)
        {
            if (MountOf(slot) is not MountDef m) continue;
            foreach ((string name, int side) in m.Mirror ? new[] { (m.Bone + ".L", 0), (m.Bone + ".R", 1) } : [(m.Bone, 0)])
            {
                int at = skel.FindBone(name);
                if (at < 0) at = skel.FindBone(name.Replace('.', '_'));
                if (at >= 0) roots[at] = (slot, side);
            }
        }
        for (int i = 0; i < skel.GetBoneCount(); i++)
            for (int up = i; up >= 0; up = skel.GetBoneParent(up))
                if (roots.TryGetValue(up, out (string, int) of)) { bones[i] = of; break; }
        return bones;
    }

    // ------------------------------------------------------------------ weapons

    private static SubViewport? BuildWeapon(string id)
    {
        if (_view!.Presentation.MeshFor(id) is not Mesh mesh || _view.Presentation.Entry(id) is not PresentationEntry pe) return null;
        SubViewport vp = Studio(240, (int)(240 / WeaponAspect), out Camera3D cam);
        // Business end to the upper right, seen a little from above: long barrels use the tile's diagonal, discs show their face.
        Basis turn = Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(205f), 0f)) * pe.Fix();
        vp.AddChild(new MeshInstance3D { Mesh = mesh, Transform = new Transform3D(turn, Vector3.Zero) });
        Basis view = Basis.FromEuler(new Vector3(Mathf.DegToRad(-28f), 0f, 0f)) * Basis.FromEuler(new Vector3(0f, 0f, Mathf.DegToRad(-20f)));
        Vector2 min = new(float.MaxValue, float.MaxValue), max = -min;
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            Godot.Collections.Array a = mesh.SurfaceGetArrays(s);
            if (a.Count == 0) continue;
            foreach (Vector3 v in (Vector3[])a[(int)Mesh.ArrayType.Vertex])
            {
                Vector3 at = view.Transposed() * (turn * v);
                min = min.Min(new Vector2(at.X, at.Y));
                max = max.Max(new Vector2(at.X, at.Y));
            }
        }
        if (min.X > max.X) (min, max) = (new Vector2(-0.5f, -0.5f), new Vector2(0.5f, 0.5f));
        cam.Size = MathF.Max(MathF.Max(max.Y - min.Y, (max.X - min.X) / WeaponAspect), 0.05f) * 1.08f;
        cam.Transform = new Transform3D(view, view * new Vector3((min.X + max.X) / 2, (min.Y + max.Y) / 2, 20f));
        return vp;
    }
}
