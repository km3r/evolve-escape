using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The 3D pictures on the BUILD screen (Q-195): each player's own character wearing their implants, and their held
/// weapons. Stills, not live views: a picture renders once at the size it's shown, again only when that or what it shows changes, and everything is freed
/// when the break closes. At most one body is built per frame. Presentation only.
/// </summary>
public static partial class BuildModels
{
    /// <summary>The body picture's width ÷ height.</summary>
    public const float BodyAspect = 0.58f;
    public const float WeaponAspect = 1.25f;

    private static Node? _host;
    private static WorldView? _view;
    private static ulong _builtAt = ulong.MaxValue;
    private static readonly Body?[] _bodies = new Body?[SimConstants.MaxPlayers];
    private static readonly Dictionary<(string Id, bool Alone, int Height), SubViewport?> _weapons = [];

    /// <summary>A player's body: the picture, and where each body slot is on it (boxes in 0..1 of the picture; two for a pair apart).</summary>
    public sealed class Body
    {
        internal string Key = "";
        internal SubViewport Vp = null!;
        internal Node3D Turn = null!;
        internal Camera3D Cam = null!;
        internal MeshInstance3D? Model;
        internal Skeleton3D? Skel;
        internal List<(string Slot, List<MeshInstance3D> Pieces)> Kit = [];
        internal bool Back;
        public Dictionary<string, Rect2[]> Slots { get; internal set; } = [];
        /// <summary>The picture, <paramref name="size"/> large in the design pixels of <paramref name="on"/>.</summary>
        public Texture2D Picture(CanvasItem on, Vector2 size)
        {
            Portraits.FitTo(Vp, on, size);
            return Vp.GetTexture();
        }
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

    /// <summary>The presentation ID of a strain's piece for a body slot ("implant/cryo-torso").</summary>
    public static string KitPiece(string strain, string slot) => $"implant/{strain[(strain.IndexOf(':') + 1)..]}-{slot[(slot.IndexOf(':') + 1)..]}";

    /// <summary>The kit piece a player wears on a body slot (the override's with <c>--implant-kit</c>), or null: nothing there, or no model yet.</summary>
    private static string? Kit(WorldView view, World w, int p, string slot)
    {
        string? strain = view.ImplantKitOverride is string kit ? kit : w.ImplantIn(p, slot) is string id ? w.Content.Mutation(id).Strain : null;
        if (strain == null) return null;
        string piece = KitPiece(strain, slot);
        return view.Presentation.MeshFor(piece) != null && view.Presentation.Entry(piece)?.Mount != null ? piece : null;
    }

    /// <summary>Whether a slot's kit pieces sit on the back (presentation data): they only show from behind.</summary>
    public static bool OnTheBack(string slot) => AnyKit(slot) is string kit && _view!.Presentation.Entry(kit)?.Mount?.Depth == "back";

    /// <summary>Any strain's piece for a slot: they all sit in the same place.</summary>
    private static string? AnyKit(string slot)
    {
        string end = "-" + slot[(slot.IndexOf(':') + 1)..];
        return _view?.Presentation.Entries.FirstOrDefault(e => e.Mount != null && e.Id.StartsWith("implant/", StringComparison.Ordinal) && e.Id.EndsWith(end, StringComparison.Ordinal) && _view.Presentation.MeshFor(e.Id) != null)?.Id;
    }

    /// <summary>
    /// A weapon's picture, or null (no model). <paramref name="alone"/> (the codex): it stands by itself, so the frame leaves
    /// room for the outline, and an implant's kit piece, too small for one, goes without. <paramref name="height"/>: how
    /// large it is drawn, in the design pixels of <paramref name="on"/>.
    /// </summary>
    public static Texture2D? Weapon(string id, CanvasItem on, float height, bool alone = false)
    {
        if (_host == null || _view == null) return null;
        var key = (id, alone, (int)MathF.Round(height));
        if (!_weapons.TryGetValue(key, out SubViewport? vp)) _weapons[key] = vp = BuildWeapon(id, alone);
        if (vp == null) return null;
        Portraits.FitTo(vp, on, new Vector2(height * WeaponAspect, height));
        return vp.GetTexture();
    }

    private static ulong _soonAt = ulong.MaxValue;

    /// <summary>As <see cref="Weapon"/>, but one new picture a frame: a page of twenty fills in over a third of a second instead of opening with a hitch. Null: none, or not yet.</summary>
    public static Texture2D? WeaponSoon(string id, CanvasItem on, float height)
    {
        if (!_weapons.ContainsKey((id, false, (int)MathF.Round(height))))
        {
            if (_soonAt == Engine.GetProcessFrames()) return null;
            _soonAt = Engine.GetProcessFrames();
        }
        return Weapon(id, on, height);
    }

    /// <summary>Whether a weapon or kit piece has a picture.</summary>
    public static bool HasWeapon(string id) => _host != null && _view is WorldView view && view.Presentation.MeshFor(id) != null && view.Presentation.Entry(id) != null;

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

    private static SubViewport Studio(out Camera3D cam)
    {
        SubViewport vp = Portraits.Picture();
        _host!.AddChild(vp);
        cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, CullMask = Portraits.PictureLayers, KeepAspect = Camera3D.KeepAspectEnum.Height, Near = 0.05f, Far = 60f };
        vp.AddChild(cam);
        // A bright key from the front left and a softer one from the right: kit pieces and dark weapons have to read at 100 px.
        var key = new DirectionalLight3D { LightEnergy = 0.65f, Rotation = new Vector3(Mathf.DegToRad(-38f), Mathf.DegToRad(-32f), 0f) };
        var fill = new DirectionalLight3D { LightEnergy = 0.25f, Rotation = new Vector3(Mathf.DegToRad(-15f), Mathf.DegToRad(60f), 0f) };
        vp.AddChild(key);
        vp.AddChild(fill);
        vp.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Theme.C(UiTokens.PortraitAmbient), AmbientLightEnergy = 0.55f,
            },
        });
        return vp;
    }

    // ------------------------------------------------------------------ bodies

    private static Body Build(WorldView view, World w, int p, string id, string key, bool back)
    {
        PresentationEntry pe = view.Presentation.Entry(id)!;
        var b = new Body { Key = key, Back = back, Vp = Studio(out Camera3D cam), Cam = cam, Turn = new Node3D() };
        b.Vp.AddChild(b.Turn);
        var model = new Node3D { Transform = new Transform3D(pe.Fix(), new Vector3(0f, pe.YOffset, 0f)) };
        b.Turn.AddChild(model);
        var rig = (Node3D)view.Presentation.RigFor(id)!.Instantiate();
        model.AddChild(rig);
        b.Model = rig.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().FirstOrDefault();
        if (b.Model != null) b.Model.Mesh = view.Presentation.MeshFor(id);
        b.Skel = rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault();
        // The rest pose, arms out: a slot each side of the torso stays clear of it.
        MeshInstance3D? measure = b.Model?.Mesh is Mesh skin ? new MeshInstance3D { Mesh = ReadOf(skin).Stand, Skin = b.Model.Skin } : null;
        foreach (string slot in Ui.BodySlots)
        {
            // As the arena puts them on. An empty slot gets a hidden piece: it marks where one would sit on this body.
            string? worn = Kit(view, w, p, slot), kit = worn ?? AnyKit(slot);
            if (kit == null) continue;
            List<MeshInstance3D> pieces = [.. ImplantMount.Mount(view.Presentation, rig, measure, pe, kit).SelectMany(n => n.GetChildren()).OfType<MeshInstance3D>()];
            foreach (MeshInstance3D piece in pieces) piece.Visible = worn != null;
            b.Kit.Add((slot, pieces));
        }
        measure?.Free();
        Frame(b);
        return b;
    }

    /// <summary>Turns the body, points the camera so the whole figure fills the picture, finds the slots on it, and renders once.</summary>
    private static void Frame(Body b)
    {
        b.Turn.Rotation = new Vector3(0f, Mathf.DegToRad(b.Back ? 205f : 40f), 0f); // three-quarter: a back piece shows past the shoulder
        Basis view = Basis.FromEuler(new Vector3(Mathf.DegToRad(-14f), 0f, 0f));
        Vector2 min = new(float.MaxValue, float.MaxValue), max = -min;
        Vector2 On(Vector3 at)
        {
            Vector3 v = view.Transposed() * at;
            return new Vector2(v.X, v.Y);
        }
        void Fit(Vector2 at) => (min, max) = (min.Min(at), max.Max(at));
        if (b.Model is MeshInstance3D mi && mi.Mesh is Mesh mesh && b.Skel is Skeleton3D skel)
        {
            Transform3D space = skel.GlobalTransform;
            Transform3D[] binds = mi.Skin is Skin skin
                ? [.. Enumerable.Range(0, skin.GetBindCount()).Select(i => (skin.GetBindBone(i) is int sb and >= 0 ? sb : skel.FindBone(skin.GetBindName(i))) is int bone and >= 0 ? space * skel.GetBoneGlobalPose(bone) * skin.GetBindPose(i) : space)]
                : [];
            Read r = ReadOf(mesh);
            for (int v = 0; v < r.Verts.Length; v++) Fit(On((r.Bind[v] is int k and >= 0 && k < binds.Length ? binds[k] : space) * r.Verts[v]));
        }
        var found = new List<(string Slot, List<Rect2> Boxes)>();
        foreach ((string slot, List<MeshInstance3D> pieces) in b.Kit)
        {
            var boxes = new List<Rect2>();
            foreach (MeshInstance3D piece in pieces)
            {
                Transform3D to = piece.GlobalTransform;
                Vector2[] at = [.. ReadOf(piece.Mesh).Verts.Select(v => On(to * v))];
                if (at.Length == 0) continue;
                Vector2 lo = at.Aggregate((x, y) => x.Min(y)), hi = at.Aggregate((x, y) => x.Max(y));
                boxes.Add(new Rect2(lo, hi - lo));
                if (piece.Visible) { Fit(lo); Fit(hi); } // a worn piece stays in the picture
            }
            if (boxes.Count == 2 && boxes[0].Intersects(boxes[1])) boxes = [boxes[0].Merge(boxes[1])];
            found.Add((slot, boxes));
        }
        if (min.X > max.X) (min, max) = (new Vector2(-0.6f, 0f), new Vector2(0.6f, 1.5f));
        Vector2 mid = (min + max) / 2, span = max - min;
        float height = MathF.Max(span.Y, span.X / BodyAspect) * 1.06f, width = height * BodyAspect;
        b.Cam.Size = height;
        b.Cam.Transform = new Transform3D(view, view * new Vector3(mid.X, mid.Y, 20f));
        // An empty slot's piece isn't in the picture's fit (a crown would sit over the head): its box ends at the edge.
        var whole = new Rect2(0f, 0f, 1f, 1f);
        b.Slots = found.ToDictionary(f => f.Slot, f => f.Boxes.Select(r => whole.Intersection(new Rect2((r.Position.X - mid.X) / width + 0.5f, 0.5f - (r.End.Y - mid.Y) / height, r.Size.X / width, r.Size.Y / height))).ToArray());
        b.Vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    // ------------------------------------------------------------------ mesh data

    /// <summary>A mesh's rest vertices and each one's main bone (an index into the skin's binds, −1 without a skin).</summary>
    private sealed class Read
    {
        public Vector3[] Verts = [];
        public int[] Bind = [];
        public StandInMesh Stand = null!;
    }

    /// <summary>
    /// A mesh's data answered from memory. Reading a mesh back waits for the graphics card (up to half a second while it is
    /// busy), and <see cref="ImplantMount"/> reads the body several times for each piece: it measures this one instead.
    /// </summary>
    private sealed partial class StandInMesh : Mesh
    {
        public Godot.Collections.Array[] Surfaces = [];
        public Aabb Bounds;
        public override int _GetSurfaceCount() => Surfaces.Length;
        public override Godot.Collections.Array _SurfaceGetArrays(int index) => Surfaces[index];
        public override Aabb _GetAabb() => Bounds;
        public override int _GetBlendShapeCount() => 0;
        public override Material _SurfaceGetMaterial(int index) => null!;
    }

    private static readonly Dictionary<Mesh, Read> _reads = [];

    private static Read ReadOf(Mesh mesh)
    {
        if (_reads.TryGetValue(mesh, out Read? had)) return had;
        Godot.Collections.Array[] surfaces = [.. Enumerable.Range(0, mesh.GetSurfaceCount()).Select(s => mesh.SurfaceGetArrays(s)).Where(a => a.Count > 0)];
        var verts = new List<Vector3>();
        var bind = new List<int>();
        foreach (Godot.Collections.Array a in surfaces)
        {
            var at = (Vector3[])a[(int)Mesh.ArrayType.Vertex];
            int[] ids = a[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.PackedInt32Array ? (int[])a[(int)Mesh.ArrayType.Bones] : [];
            float[] weights = a[(int)Mesh.ArrayType.Weights].VariantType == Variant.Type.PackedFloat32Array ? (float[])a[(int)Mesh.ArrayType.Weights] : [];
            int per = at.Length > 0 && weights.Length == ids.Length ? ids.Length / at.Length : 0;
            for (int v = 0; v < at.Length; v++)
            {
                int best = 0;
                for (int k = 1; k < per; k++) if (weights[v * per + k] > weights[v * per + best]) best = k;
                verts.Add(at[v]);
                bind.Add(per > 0 ? ids[v * per + best] : -1);
            }
        }
        return _reads[mesh] = new Read { Verts = [.. verts], Bind = [.. bind], Stand = new StandInMesh { Surfaces = surfaces, Bounds = mesh.GetAabb() } };
    }

    private static readonly Queue<Mesh> _toRead = [];

    /// <summary>A break opens: lists what BUILD will need, each player's character first, then the kit pieces and held weapons. <see cref="WarmStep"/> reads it.</summary>
    public static void Warm(World w)
    {
        if (_view is not WorldView view) return;
        IEnumerable<string> kits = view.Presentation.Entries.Where(e => e.Mount != null && e.Id.StartsWith("implant/", StringComparison.Ordinal)).Select(e => e.Id);
        for (int p = 0; p < w.Setup.PlayerCount; p++)
        {
            int who = p;
            string[] mine = [.. Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.WeaponId(who, i))];
            foreach (string id in mine.Prepend(w.Character(p)?.Id ?? "").Concat(p == 0 ? kits : []))
                if (view.Presentation.MeshFor(id) is Mesh mesh && !_reads.ContainsKey(mesh)) _toRead.Enqueue(mesh);
        }
    }

    /// <summary>One mesh a frame (1–2 ms each), so neither the break nor BUILD opens with a hitch. BUILD reads what's still missing itself.</summary>
    public static void WarmStep()
    {
        if (_toRead.TryDequeue(out Mesh? mesh)) ReadOf(mesh);
    }

    // ------------------------------------------------------------------ weapons

    private static SubViewport? BuildWeapon(string id, bool alone)
    {
        if (_view!.Presentation.MeshFor(id) is not Mesh mesh || _view.Presentation.Entry(id) is not PresentationEntry pe) return null;
        SubViewport vp = Studio(out Camera3D cam);
        // Business end to the upper right, seen a little from above: long barrels use the tile's diagonal, discs show their face.
        Basis turn = Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(205f), 0f)) * pe.Fix();
        var model = new MeshInstance3D { Mesh = mesh, Transform = new Transform3D(turn, Vector3.Zero) };
        vp.AddChild(model);
        bool bare = alone && pe.Mount != null;
        if (bare)
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                if (mesh.SurfaceGetMaterial(s)?.Duplicate() is Material plain) { plain.NextPass = null; model.SetSurfaceOverrideMaterial(s, plain); }
        Basis view = Basis.FromEuler(new Vector3(Mathf.DegToRad(-28f), 0f, 0f)) * Basis.FromEuler(new Vector3(0f, 0f, Mathf.DegToRad(-20f)));
        Vector2 min = new(float.MaxValue, float.MaxValue), max = -min;
        foreach (Vector3 v in ReadOf(mesh).Verts)
        {
            Vector3 at = view.Transposed() * (turn * v);
            min = min.Min(new Vector2(at.X, at.Y));
            max = max.Max(new Vector2(at.X, at.Y));
        }
        if (min.X > max.X) (min, max) = (new Vector2(-0.5f, -0.5f), new Vector2(0.5f, 0.5f));
        cam.Size = MathF.Max(MathF.Max(max.Y - min.Y, (max.X - min.X) / WeaponAspect), 0.05f) * 1.08f + (alone && !bare ? 2f * pe.Outline : 0f);
        cam.Transform = new Transform3D(view, view * new Vector3((min.X + max.X) / 2, (min.Y + max.Y) / 2, 20f));
        return vp;
    }
}
