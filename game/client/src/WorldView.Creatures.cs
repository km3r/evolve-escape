using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Enemy movement (M6 enemy movement): model enemies with a <see cref="CreatureDef"/> walk, turn, lean and pose for
/// their attacks instead of sliding as a rigid statue. Rigged models (<c>tools/assetgen/blender/rig_enemy.py</c>: a
/// small skeleton per body plan) swing their legs by distance travelled, so steps match the ground covered; every
/// creature (rigged or not) bobs, waddles, leans into its move on a spring, turns at its own rate, flinches when hit and
/// takes the attack poses its data lists for its telegraphs (wind-up, strike, recovery). Values per enemy live in
/// <c>presentation/enemies/*.json</c> "creature" (rule 9). Presentation only: reads <see cref="EnemyState"/> and the
/// telegraphs, never writes the world.
/// </summary>
public sealed partial class WorldView
{
    private sealed class CreatureNode
    {
        public required Node3D Root;
        public readonly List<MeshInstance3D> Meshes = [];
        public Skeleton3D? Skel;
        /// <summary>Per posed bone: index, parent's index in <see cref="Bones"/> (-1 = none), rest global basis, rest dir.</summary>
        public readonly List<(int Bone, int Parent, Basis RestG, Vector3 Dir, CreatureBone? Def)> Bones = [];
        public int AimIndex = -1;
        public float Height = 1f;
        public Quaternion[] Acc = [], Last = [];
        public string[] Names = [];
        /// <summary>Per posed bone: where it rests and where it is now (model frame), and which ones a pose has moved.</summary>
        public Vector3[] RestP = [], Pos = [];
        public bool[] Moved = [];
        public readonly List<LimbNode> Limbs = [];
    }

    private struct Foot
    {
        public Vector3 At;   // world: where it stands, or stood before this step
        public bool Set, Down;
    }

    /// <summary>A <see cref="CreatureLimb"/> on a skeleton: bone slots, bone lengths and the rest bend.</summary>
    private sealed class LimbNode
    {
        public int Up, Lo, End, Toe = -1, Hold = -1;
        public float L1, L2, Phase;
        public Vector3 Bend;
        public Basis UpRest, LoRest;
        public string Name = "";
    }

    private sealed class CreatureState
    {
        public bool Started;
        public double Seen;
        public float Fx, Fz = 1f;           // facing (Godot x, z)
        public float VelX, VelZ, AccX, AccZ, Phase, Move;
        public float Sat;                   // 0-1: sunk down on its spot (Ballast)
        public float Gait, Stride;          // stepping limbs: 0-1 how much it steps, ground covered per cycle (u)
        public Foot[] Feet = [];            // per limb: where its foot stands
        public float ActiveAt, Span = 1f;   // when it struck; how long its wind-up lasts (s)
        /// <summary>When a chained attack took over from the last strike, and when that strike hit.</summary>
        public float LetGoAt = -10f, LastActiveAt = -10f;
        public bool Struck;
        public Vector2 Lean, LeanVel;
        public float Flinch;
        public int LastSinceHit = 1000;
        public float AimYaw;
        public float Time;
        // the last attack this enemy showed: shape, width, wind-up progress, strike, its direction and when it ended
        public int Shape = -1;
        public float Width, T, DirX, DirZ;
        public bool Active, Showing;
        public float EndedAt = -100f;
    }

    private readonly Dictionary<int, List<CreatureNode>> _creatureNodes = [];
    private readonly Dictionary<List<CreatureNode>, int> _creatureUsed = [];
    private readonly Dictionary<int, CreatureState> _creatures = [];
    private double _creatureSweep;
    /// <summary>Above this many creatures on screen, bones update on alternate frames (see <see cref="PlaceCreature"/>).</summary>
    private const int CrowdBones = 48;
    private int _creaturesThisFrame, _creaturesLastFrame;
    private readonly Dictionary<string, PackedScene?> _creatureScenes = [];

    /// <summary>Set false (<c>--no-creature</c>) for the old rigid motion: the before half of a review.</summary>
    public bool CreatureMotion { get; set; } = true;

    private PackedScene? CreatureScene(string id, PresentationEntry entry)
    {
        if (!CreatureMotion || entry.Creature == null || entry.Model == null) return null;
        if (_creatureScenes.TryGetValue(id, out PackedScene? s)) return s;
        s = Presentation.MeshFor(id) != null && GD.Load<Resource>(entry.Model) is PackedScene scene ? scene : null;
        _creatureScenes[id] = s;
        return s;
    }

    private CreatureNode BuildCreature(PackedScene scene, string id, PresentationEntry entry, CreatureDef def)
    {
        var root = (Node3D)scene.Instantiate();
        _root.AddChild(root);
        var c = new CreatureNode { Root = root };
        foreach (Node n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is not MeshInstance3D mi || mi.Mesh == null) continue;
            mi.Mesh = Presentation.StyledPart(mi.Mesh, id);
            c.Meshes.Add(mi);
            c.Height = Math.Max(c.Meshes.Count == 1 ? 0.1f : c.Height, mi.Mesh.GetAabb().End.Y);
        }
        if (root.FindChildren("*", "Skeleton3D", true, false) is { Count: > 0 } sk && sk[0] is Skeleton3D skel)
        {
            c.Skel = skel;
            int count = skel.GetBoneCount();
            var order = new List<int>();
            for (int b = 0; b < count; b++) order.Add(b);
            order.Sort((a, b) => Depth(skel, a).CompareTo(Depth(skel, b)));
            var slot = new Dictionary<int, int>();
            foreach (int b in order)
            {
                string name = skel.GetBoneName(b);
                CreatureBone? bd = def.Bones.Find(x => x.Bone == name);
                int parent = skel.GetBoneParent(b);
                Basis restG = skel.GetBoneGlobalRest(b).Basis;
                slot[b] = c.Bones.Count;
                c.Bones.Add((b, parent >= 0 && slot.TryGetValue(parent, out int ps) ? ps : -1, restG.Orthonormalized(), restG.Y.Normalized(), bd));
                if (name == def.AimBone) c.AimIndex = slot[b];
            }
            c.Acc = new Quaternion[c.Bones.Count];
            c.Last = new Quaternion[c.Bones.Count]; // all zero: never equal to a pose, so the first frame sets every bone
            c.Names = new string[c.Bones.Count];
            c.RestP = new Vector3[c.Bones.Count];
            c.Pos = new Vector3[c.Bones.Count];
            c.Moved = new bool[c.Bones.Count];
            for (int i = 0; i < c.Bones.Count; i++)
            {
                c.Names[i] = skel.GetBoneName(c.Bones[i].Bone);
                c.RestP[i] = skel.GetBoneGlobalRest(c.Bones[i].Bone).Origin;
            }
            foreach (CreatureLimb l in def.Limbs)
                if (BuildLimb(c, l) is LimbNode limb) c.Limbs.Add(limb);
            AddCreatureAccents(c, entry);
        }
        else AddAccents(root, entry);
        c.Meshes.AddRange(AddParts(root, c.Skel, entry));
        return c;

        static int Depth(Skeleton3D s, int b) { int d = 0; while ((b = s.GetBoneParent(b)) >= 0) d++; return d; }
    }

    /// <summary>Glow accents (eyes, visor) ride the bone nearest to them, so they turn with the head or body.</summary>
    private void AddCreatureAccents(CreatureNode c, PresentationEntry entry)
    {
        if (entry.Accents is not { Length: > 0 } accents || c.Skel is not Skeleton3D skel) return;
        string hex = entry.AccentColor ?? HostileColor.ToHtml(false);
        if (!_accentMats.TryGetValue(hex, out StandardMaterial3D? mat))
            _accentMats[hex] = mat = new StandardMaterial3D { AlbedoColor = new Color(hex), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true, RenderPriority = 1 };
        foreach (float[] a in accents)
        {
            if (a.Length != 4) continue;
            var p = new Vector3(a[0], a[1], a[2]);
            int best = 0;
            float bestD = float.MaxValue;
            for (int b = 0; b < skel.GetBoneCount(); b++)
            {
                if (skel.GetBoneParent(b) < 0 && skel.GetBoneCount() > 1) continue;
                float d = skel.GetBoneGlobalRest(b).Origin.DistanceTo(p);
                if (d < bestD) { bestD = d; best = b; }
            }
            var att = new BoneAttachment3D { BoneName = skel.GetBoneName(best) };
            skel.AddChild(att);
            att.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = skel.GetBoneGlobalRest(best).AffineInverse() * p,
                Scale = new Vector3(a[3], a[3], a[3]),
            });
        }
    }

    /// <summary>Menu scene: 0–1, how solid something at (x, z) is drawn. It fades out just before it would fill the lens.</summary>
    private float LensClear(float x, float z, float radius)
    {
        Vector3 cam = Camera.Position;
        return Mathf.SmoothStep(1.4f + radius * 2.2f, 2.4f + radius * 2.2f, new Vector2(cam.X - x, cam.Z - z).Length());
    }

    /// <summary>One creature enemy this frame: place, move and pose it. Returns false when it isn't a creature.</summary>
    private bool PlaceCreature(World w, in EnemyState e, float cx, float cy, float sc)
    {
        string id = _content.EnemyList[e.Def].Id;
        PresentationEntry entry = Presentation.Entry(id)!;
        if (CreatureScene(id, entry) is not PackedScene scene) return false;
        CreatureDef def = entry.Creature!;
        if (!_creatureNodes.TryGetValue(e.Def, out List<CreatureNode>? pool)) _creatureNodes[e.Def] = pool = [];
        int used = _creatureUsed.GetValueOrDefault(pool);
        if (used == pool.Count) pool.Add(BuildCreature(scene, id, entry, def));
        CreatureNode node = pool[used];
        _creatureUsed[pool] = used + 1;
        _creaturesThisFrame++;

        if (!_creatures.TryGetValue(e.Id, out CreatureState? st)) _creatures[e.Id] = st = new CreatureState();
        float dt = (float)Math.Clamp(_time - (st.Started ? st.Seen : _time), 0.0, 0.1);
        st.Seen = _time;
        // Held still: hit-stop, frozen, stunned. The pose holds (the state just doesn't advance).
        if (Feedback.HitStop.IsStopped(e.Id, w.Tick) || e.FrozenTicks > 0 || e.StunTicks > 0) dt = 0f;
        float elite = e.Elite >= 0 ? _content.Combat.EliteScale : 1f;
        float maxSpeed = Math.Max(0.5f, _content.EnemyList[e.Def].Stats.MoveSpeed);
        AdvanceCreature(w, e, st, def, dt, elite, maxSpeed);

        // --- body: facing, lean, bob, waddle, attack pose ------------------------------------------------------------
        float cyc = Mathf.Tau * st.Phase;
        float m = st.Move;
        var poseLean = 0f; var crouch = def.Settle * st.Gait; var squash = 0f; var grow = 0f; var stretch = 0f; var shake = 0f; var air = 0f;
        Dictionary<string, Vector3>? boneAdd = null, shift = null, feet = null;
        if ((def.Poses.Count > 0 || def.Tracks.Count > 0) && st.Shape >= 0)
        foreach ((CreaturePose pose, float wgt) in ActivePoses(st, def))
        {
            poseLean += pose.Lean * wgt;
            crouch += pose.Crouch * wgt;
            squash += pose.Squash * wgt;
            grow += pose.Grow * wgt;
            stretch += pose.Stretch * wgt;
            shake += pose.Shake * wgt;
            air += pose.Air * wgt;
            AddPose(ref boneAdd, pose.Bones, wgt);
            AddPose(ref shift, pose.Shift, wgt);
            AddPose(ref feet, pose.Feet, wgt);
        }
        air = Math.Clamp(air, 0f, 1f);
        m *= 1f - air; // no steps in the air
        crouch -= def.Settle * st.Gait * air;
        float t = st.Time;
        float bob = def.Bob * m * MathF.Abs(MathF.Sin(cyc)) + def.Hover * MathF.Sin(Mathf.Tau * def.HoverRate * t + e.Id);
        float breathe = 1f + def.Breathe * MathF.Sin(Mathf.Tau * def.BreatheRate * t + e.Id * 1.7f);
        float roll = def.Roll * m * MathF.Sin(cyc) + shake * MathF.Sin(Mathf.Tau * 13f * t);
        float pitch = poseLean - def.Flinch * st.Flinch + shake * 0.6f * MathF.Sin(Mathf.Tau * 17f * t + 1f);
        Basis local = new Basis(Vector3.Back, Mathf.DegToRad(roll)) * new Basis(Vector3.Right, Mathf.DegToRad(pitch))
                    * Basis.FromScale(new Vector3((1f + grow) * (1f + squash * 0.5f), (1f + grow) * (1f - squash) * breathe, (1f + grow) * (1f + stretch)));
        Basis facing = new Basis(new Vector3(st.Fz, 0f, -st.Fx), Vector3.Up, new Vector3(st.Fx, 0f, st.Fz));
        Basis lean = Basis.Identity;
        float leanAngle = st.Lean.Length();
        if (leanAngle > 1e-4f) lean = new Basis(new Vector3(st.Lean.Y, 0f, -st.Lean.X).Normalized(), Mathf.DegToRad(leanAngle));
        node.Root.Visible = true;
        if (def.Sit > 0f)
        {
            float was = st.Sat;
            st.Sat = Math.Clamp(st.Sat + (e.Sits ? dt * 6f : -dt * 2f), 0f, 1f); // down with a thud, up slowly
            crouch += def.Sit * st.Sat;
            if (e.Sits && was < 1f && st.Sat >= 1f && !Cinematic) AddFlash(cx, cy, _content.EnemyList[e.Def].Stats.Radius * 1.9f, new Color("#A39C86"), 0.35);
        }
        crouch -= LeapHeight(w, e.Id); // a leap (Slammer): the body leaves the ground, its landing circle stays
        // The model's own fix (yaw, scale), then the pose in its frame, then the enemy's size, facing and lean.
        node.Root.Transform = new Transform3D(lean * facing * Basis.FromScale(new Vector3(sc, sc, sc)) * local * entry.Fix(),
                                              new Vector3(cx, entry.YOffset + bob - crouch, -cy));

        // --- bones ---------------------------------------------------------------------------------------------------
        // Crowds (iGPU bench: ~270 skinned Crawlers cost ~2.7 ms of main thread posed every frame): above CrowdBones
        // creatures, each one's bones update on alternate frames (30 Hz), staggered by id. The body still moves every frame.
        bool boneFrame = _creaturesLastFrame <= CrowdBones || (((ulong)e.Id + Engine.GetProcessFrames()) & 1UL) == 0UL;
        if (node.Skel is Skeleton3D skel && boneFrame)
        {
            // The move direction in the model's frame (+z forward, +x its left): legs swing along it.
            Vector3 moveLocal = Vector3.Back;
            float sp = MathF.Sqrt(st.VelX * st.VelX + st.VelZ * st.VelZ);
            if (sp > 0.05f)
            {
                Vector3 mv = (facing.Inverse() * new Vector3(st.VelX, 0f, st.VelZ)) / sp;
                moveLocal = Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(-entry.YawDegrees), 0f)) * mv;
            }
            for (int i = 0; i < node.Bones.Count; i++)
            {
                (int bone, int parent, Basis restG, Vector3 dir, CreatureBone? bd) = node.Bones[i];
                Quaternion q = Quaternion.Identity;
                if (bd != null)
                {
                    float c2 = bd.Double ? 2f * (cyc + Mathf.Tau * bd.Phase) : cyc + Mathf.Tau * bd.Phase;
                    float swing = bd.Swing * m * MathF.Sin(c2);
                    float lift = bd.Lift * m * MathF.Max(0f, MathF.Cos(c2));
                    float idle = bd.Idle * (1f - m) * MathF.Sin(Mathf.Tau * bd.IdleRate * t + Mathf.Tau * bd.Phase + e.Id);
                    Vector3 swingAxis = dir.Cross(moveLocal);
                    if (swingAxis.LengthSquared() > 1e-4f && swing != 0f) q = new Quaternion(swingAxis.Normalized(), Mathf.DegToRad(swing)) * q;
                    Vector3 liftAxis = dir.Cross(Vector3.Up);
                    if (liftAxis.LengthSquared() > 1e-4f && lift != 0f) q = new Quaternion(liftAxis.Normalized(), Mathf.DegToRad(lift)) * q;
                    Vector3 r = new Vector3(bd.Rest?.Length == 3 ? bd.Rest[0] : 0f, (bd.Rest?.Length == 3 ? bd.Rest[1] : 0f) + bd.Twist * m * MathF.Sin(c2), (bd.Rest?.Length == 3 ? bd.Rest[2] : 0f) + idle);
                    if (bd.Nod != 0f || bd.Tilt != 0f) r += new Vector3(bd.Nod, 0f, bd.Tilt) * (m * MathF.Sin(c2));
                    if (r != Vector3.Zero) q = Pyr(r) * q;
                }
                if (boneAdd != null && boneAdd.TryGetValue(node.Names[i], out Vector3 add)) q = Pyr(add) * q;
                if (i == node.AimIndex && st.AimYaw != 0f) q = new Quaternion(Vector3.Up, st.AimYaw) * q;
                Quaternion acc = parent >= 0 ? q * node.Acc[parent] : q;
                node.Acc[i] = acc;
                node.Pos[i] = parent >= 0 ? node.Pos[parent] + node.Acc[parent] * (node.RestP[i] - node.RestP[parent]) : node.RestP[i];
                bool moved = shift != null && shift.TryGetValue(node.Names[i], out Vector3 by) && by != Vector3.Zero;
                if (moved) node.Pos[i] += parent >= 0 ? node.Acc[parent] * shift![node.Names[i]] : shift![node.Names[i]];
                if (moved || node.Moved[i])
                {
                    node.Moved[i] = moved;
                    skel.SetBonePosePosition(bone, parent >= 0
                        ? node.Bones[parent].RestG.Inverse() * (node.RestP[i] - node.RestP[parent] + (moved ? shift![node.Names[i]] : Vector3.Zero))
                        : node.Pos[i]);
                }
            }
            if (node.Limbs.Count > 0)
            {
                // Feet stay on the floor whatever the body does: the ground under it, seen from the model's own frame.
                var stand = new Transform3D(facing * Basis.FromScale(new Vector3(sc, sc, sc)) * entry.Fix(), new Vector3(cx, entry.YOffset, -cy));
                PoseLimbs(node, st, def, stand, moveLocal, sc * entry.Scale, air, feet, dt);
                if (Rig != null) MeasureLimbs(node, st, def, e.Id, air, dt);
            }
            for (int i = 0; i < node.Bones.Count; i++)
            {
                (int bone, int parent, Basis restG, _, _) = node.Bones[i];
                Quaternion acc = node.Acc[i];
                // Local pose = (posed parent)^-1 * (accumulated turn * rest); the parent's posed basis = its turn * its rest.
                Quaternion lq = parent >= 0
                    ? ((new Basis(node.Acc[parent]) * node.Bones[parent].RestG).Inverse() * (new Basis(acc) * restG)).Orthonormalized().GetRotationQuaternion()
                    : (new Basis(acc) * restG).Orthonormalized().GetRotationQuaternion();
                // Only talk to the engine when the bone actually turned (idle bones, the root: set once).
                if (node.Last[i].IsEqualApprox(lq)) continue;
                node.Last[i] = lq;
                skel.SetBonePoseRotation(bone, lq);
            }
        }

        // --- overlays (as PlaceModelEnemy) ---------------------------------------------------------------------------
        _modelHitOverlay ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 1f, 1f, 0.7f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _modelFrozenOverlay ??= new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.95f, 1f, 0.6f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        _modelHitOverlay.AlbedoColor = new Color(1f, 1f, 1f, A11y.FlashReduction || Cinematic ? 0.25f : 0.7f);
        if (Cinematic) _modelHostileRim.SetShaderParameter("strength", 0.2f); // a hint of the hostile edge; the gameplay weight floods a close-up
        Material rim = e.Elite >= 0 && EliteOverlay(e.Elite) is ShaderMaterial eliteMat ? eliteMat : _modelHostileRim;
        Material overlay = HitFlash(e.Id, e.SinceHit) > 0f || PropFlash(e.Id) ? _modelHitOverlay : e.FrozenTicks > 0 ? _modelFrozenOverlay : rim;
        float clear = Cinematic ? LensClear(cx, -cy, _content.EnemyList[e.Def].Stats.Radius) : 1f;
        foreach (MeshInstance3D mi in node.Meshes)
        {
            if (rim != _modelHostileRim) mi.SetInstanceShaderParameter("urgency", e.MaxHp > 0f ? 1f - Math.Clamp(e.Hp / e.MaxHp, 0f, 1f) : 0f);
            mi.MaterialOverlay = overlay;
            SetStatusLook(mi, e, node.Height * sc * entry.Scale, entry.SmoothNormals);
            if (!Cinematic) continue;
            mi.SetInstanceShaderParameter("lens", Mathf.SmoothStep(0.72f, 1f, clear)); // the outline goes first, then the body
            mi.Transparency = 1f - Mathf.SmoothStep(0.2f, 0.72f, clear);
        }
        if (clear < 0.3f) node.Root.Visible = false; // the last of the fade is cut: glow points don't fade
        return true;

        static Quaternion Pyr(Vector3 deg) =>
            new Quaternion(Vector3.Up, Mathf.DegToRad(deg.Y)) * new Quaternion(Vector3.Right, Mathf.DegToRad(deg.X)) * new Quaternion(Vector3.Back, Mathf.DegToRad(deg.Z));
    }

    private static void AddPose(ref Dictionary<string, Vector3>? sum, Dictionary<string, float[]>? add, float weight)
    {
        if (add == null) return;
        sum ??= [];
        foreach ((string b, float[] r) in add)
            if (r.Length == 3) sum[b] = sum.GetValueOrDefault(b) + new Vector3(r[0], r[1], r[2]) * weight;
    }

    private static LimbNode? BuildLimb(CreatureNode c, CreatureLimb l)
    {
        int Slot(string? name) => name == null ? -1 : Array.IndexOf(c.Names, name);
        var n = new LimbNode { Up = Slot(l.Upper), Lo = Slot(l.Lower), End = Slot(l.End), Toe = Slot(l.Toe), Hold = Slot(l.Hold), Phase = l.Phase, Name = l.End };
        if (n.Up < 0 || n.Lo < 0 || n.End < 0) return null; // an older model without these bones: it keeps its plain swing
        Vector3 a = c.RestP[n.Up], k = c.RestP[n.Lo], e = c.RestP[n.End], dir = (e - a).Normalized();
        n.L1 = (k - a).Length();
        n.L2 = (e - k).Length();
        n.Bend = k - a - dir * dir.Dot(k - a);
        n.Bend = n.Bend.LengthSquared() > 1e-8f ? n.Bend.Normalized() : Vector3.Back;
        Vector3 hinge = dir.Cross(n.Bend).Normalized();
        n.UpRest = Along(k - a, hinge);
        n.LoRest = Along(e - k, hinge);
        return n;
    }

    /// <summary>What the self-test measures (<see cref="Rig"/>): limbs named in the data and found in the model, how far
    /// planted feet slid against how far their bodies walked, and the worst gap between a hand and its grip (model units).</summary>
    public sealed class RigCheck
    {
        public int Named, Found, Steps;
        public float Slid, Walked, Grip;
        /// <summary>The furthest any body part (not a limb) moved against the enemy itself in one frame (u): a pose that snaps.</summary>
        public float Jump;
        internal readonly Dictionary<int, Vector3[]> Body = [];
        internal readonly Dictionary<(int Enemy, string Limb), (Vector3 Toe, float U)> Last = [];
    }

    /// <summary>Set to measure the limbs (self-test only); null = off.</summary>
    public RigCheck? Rig { get; set; }

    private void MeasureLimbs(CreatureNode c, CreatureState st, CreatureDef def, int enemy, float air, float dt)
    {
        Rig!.Named = Math.Max(Rig.Named, def.Limbs.Count);
        Rig.Found = Math.Max(Rig.Found, c.Limbs.Count);
        var now = new Vector3[c.Pos.Length];
        Vector3 centre = c.Root.Position with { Y = 0f };
        for (int i = 0; i < now.Length; i++)
            if (!c.Limbs.Exists(l => l.Up == i || l.Lo == i || l.End == i || l.Toe == i)) now[i] = c.Root.Transform * c.Pos[i] - centre;
        if (Rig.Body.TryGetValue(enemy, out Vector3[]? then))
            for (int i = 0; i < now.Length; i++) Rig.Jump = MathF.Max(Rig.Jump, now[i].DistanceTo(then[i]));
        Rig.Body[enemy] = now;
        float walked = MathF.Sqrt(st.VelX * st.VelX + st.VelZ * st.VelZ) * dt;
        foreach (LimbNode l in c.Limbs)
        {
            if (l.Hold >= 0)
            {
                Vector3 grip = c.Pos[l.Hold] + c.Acc[l.Hold] * (c.RestP[l.End] - c.RestP[l.Hold]);
                Rig.Grip = MathF.Max(Rig.Grip, grip.DistanceTo(c.Pos[l.End]));
                continue;
            }
            float u = Mathf.PosMod(st.Phase + l.Phase, 1f);
            Vector3 toe = c.Root.Transform * (c.Pos[l.End] - c.Acc[l.End] * (c.RestP[l.End] - c.RestP[l.Toe >= 0 ? l.Toe : l.End]));
            if (Rig.Last.TryGetValue((enemy, l.Name), out var was) && was.U < u && u < def.Duty && st.Gait > 0.9f && air <= 0f)
            {
                Rig.Slid += toe.DistanceTo(was.Toe);
                Rig.Walked += walked;
                Rig.Steps++;
            }
            Rig.Last[(enemy, l.Name)] = (toe, u);
        }
    }

    /// <summary>A frame with y along a bone and x along its hinge.</summary>
    private static Basis Along(Vector3 bone, Vector3 hinge)
    {
        Vector3 y = bone.Normalized();
        return new Basis(hinge, y, hinge.Cross(y));
    }

    /// <summary>
    /// Solves each limb to its foot or grip after the rest of the skeleton is posed. A foot stands on one spot of the floor
    /// for <see cref="CreatureDef.Duty"/> of its cycle, whatever the body does, then steps to where the next stride needs it.
    /// Standing still, a foot left out of place shuffles back under the body.
    /// </summary>
    /// <param name="stand">The creature on the floor, unposed and facing its way: model frame to world.</param>
    /// <param name="unit">World units per model unit.</param>
    private static void PoseLimbs(CreatureNode c, CreatureState st, CreatureDef def, Transform3D stand, Vector3 moveLocal, float unit, float air, Dictionary<string, Vector3>? feet, float dt)
    {
        Transform3D toModel = c.Root.Transform.AffineInverse();
        Quaternion flat = (toModel.Basis * stand.Basis).Orthonormalized().GetRotationQuaternion();
        if (st.Feet.Length != c.Limbs.Count) st.Feet = new Foot[c.Limbs.Count];
        float stride = st.Stride * def.Duty / unit, step = st.Gait * (1f - air);
        for (int i = 0; i < c.Limbs.Count; i++)
        {
            LimbNode l = c.Limbs[i];
            Vector3 target;
            Quaternion turn;
            if (l.Hold >= 0)
            {
                turn = c.Acc[l.Hold];
                target = c.Pos[l.Hold] + turn * (c.RestP[l.End] - c.RestP[l.Hold]);
            }
            else
            {
                Vector3 toe = l.Toe >= 0 ? c.RestP[l.Toe] : c.RestP[l.End], ankle = c.RestP[l.End] - toe;
                if (feet != null && feet.TryGetValue(l.Name, out Vector3 by)) toe += by;
                Vector3 inAir = toe, ahead = stand * (toe + moveLocal * (0.5f * stride));
                ref Foot foot = ref st.Feet[i];
                float u = Mathf.PosMod(st.Phase + l.Phase, 1f), heel, up = 0f;
                Vector3 world;
                if (!foot.Set || air > 0.5f || foot.At.DistanceTo(stand.Origin) > (toe.Length() + stride + 0.3f) * unit)
                    foot = new Foot { Set = true, Down = u < def.Duty, At = stand * toe }; // new, landing or moved far at once
                if (u < def.Duty)
                {
                    if (!foot.Down) (foot.Down, foot.At) = (true, ahead);
                    if (st.Gait < 0.2f)
                    {
                        Vector3 home = stand * toe;
                        up = Math.Min(0.35f, foot.At.DistanceTo(home) / unit * 3f);
                        foot.At = foot.At.Lerp(home, Math.Min(1f, 9f * dt));
                    }
                    world = foot.At;
                    heel = Mathf.SmoothStep(0.55f, 1f, u / def.Duty);
                }
                else
                {
                    foot.Down = false;
                    float s = (u - def.Duty) / (1f - def.Duty);
                    world = foot.At.Lerp(st.Gait < 0.2f ? stand * toe : ahead, s * s * (3f - 2f * s));
                    up = MathF.Sin(MathF.PI * s) * st.Gait;
                    heel = 1f - Mathf.SmoothStep(0f, 0.7f, s) * 1.35f + 0.35f * Mathf.SmoothStep(0.8f, 1f, s);
                }
                world.Y += up * def.StepLift * (1f - air);
                Quaternion roll = new(Vector3.Right, Mathf.DegToRad(def.ToeOff * heel * step * Math.Max(0f, moveLocal.Z)));
                turn = (flat * roll).Slerp(Quaternion.Identity, air);
                target = (toModel * world).Lerp(inAir, air) + turn * ankle;
            }
            int root = c.Bones[l.Up].Parent;
            Vector3 a = c.Pos[l.Up], d = target - a;
            float len = Math.Clamp(d.Length(), Math.Abs(l.L1 - l.L2) + 1e-3f, (l.L1 + l.L2) * 0.998f);
            Vector3 dir = d.LengthSquared() > 1e-8f ? d.Normalized() : Vector3.Down;
            Vector3 bend = root >= 0 ? c.Acc[root] * l.Bend : l.Bend;
            bend -= dir * dir.Dot(bend);
            if (bend.LengthSquared() < 1e-6f) bend = dir.Cross(Vector3.Right);
            bend = bend.Normalized();
            float cos = Math.Clamp((l.L1 * l.L1 + len * len - l.L2 * l.L2) / (2f * l.L1 * len), -1f, 1f);
            Vector3 knee = a + (dir * cos + bend * MathF.Sqrt(1f - cos * cos)) * l.L1, end = a + dir * len, hinge = dir.Cross(bend).Normalized();
            c.Acc[l.Up] = (Along(knee - a, hinge) * l.UpRest.Transposed()).Orthonormalized().GetRotationQuaternion();
            c.Acc[l.Lo] = (Along(end - knee, hinge) * l.LoRest.Transposed()).Orthonormalized().GetRotationQuaternion();
            c.Acc[l.End] = turn;
            c.Pos[l.Lo] = knee;
            c.Pos[l.End] = end;
        }
    }

    /// <summary>Velocity, gait phase, facing, lean spring, flinch and the attack it is showing.</summary>
    private void AdvanceCreature(World w, in EnemyState e, CreatureState st, CreatureDef def, float dt, float elite, float maxSpeed)
    {
        float rawX = (e.X - e.PrevX) * SimConstants.TickRate, rawZ = -(e.Y - e.PrevY) * SimConstants.TickRate;
        if (!st.Started)
        {
            st.Started = true;
            st.VelX = rawX; st.VelZ = rawZ;
            float s0 = MathF.Sqrt(rawX * rawX + rawZ * rawZ);
            if (s0 > 0.05f) { st.Fx = rawX / s0; st.Fz = rawZ / s0; }
            st.Phase = (e.Id * 0.618034f) % 1f;
        }
        st.Time += dt;
        if (dt <= 0f) return;
        float k = Math.Min(1f, 18f * dt);
        float pvx = st.VelX, pvz = st.VelZ;
        st.VelX += (rawX - st.VelX) * k;
        st.VelZ += (rawZ - st.VelZ) * k;
        float ka = Math.Min(1f, 10f * dt);
        st.AccX += ((st.VelX - pvx) / dt - st.AccX) * ka;
        st.AccZ += ((st.VelZ - pvz) / dt - st.AccZ) * ka;
        float speed = MathF.Sqrt(st.VelX * st.VelX + st.VelZ * st.VelZ);
        float want = Math.Clamp(speed / maxSpeed, 0f, 1f);
        float stride = def.StepLength * elite;
        if (def.Limbs.Count > 0)
        {
            // Planted feet: slower means shorter steps as well as fewer, and sideways steps are short (feet never cross).
            // The phase uses the same step length the feet do, so they don't slide at any speed.
            float side = speed > 0.05f ? Math.Abs(st.VelX * st.Fz - st.VelZ * st.Fx) / speed : 0f;
            st.Gait += (MathF.Sqrt(want) - st.Gait) * Math.Min(1f, 14f * dt);
            st.Stride = stride * st.Gait * (1f - 0.5f * side);
            stride = Math.Max(st.Stride, 0.2f * stride);
        }
        st.Phase = (st.Phase + speed * dt / Math.Max(0.05f, stride)) % 1f;
        st.Move += (want - st.Move) * Math.Min(1f, 8f * dt);

        // Telegraph: the latest this enemy shows (wind-up progress, strike), remembered after it ends (recovery).
        bool showing = false;
        if (_enemyAttack.TryGetValue(e.Id, out var list) && list.Count > 0)
        {
            var a = list[^1];
            showing = true;
            if (a.Active && !(st.Showing && st.Active)) (st.ActiveAt, st.Struck) = (st.Time, true);
            else if (!a.Active)
            {
                if (st.Struck && st.Time - st.ActiveAt < 2f) (st.LetGoAt, st.LastActiveAt) = (st.Time, st.ActiveAt); // straight into the next one
                (st.Struck, st.Span) = (false, a.Span);
            }
            st.Shape = (int)a.Shape; st.Width = a.Width; st.T = a.T; st.Active = a.Active;
            float dl = MathF.Sqrt(a.DirX * a.DirX + a.DirY * a.DirY);
            if (dl > 1e-4f) { st.DirX = a.DirX / dl; st.DirZ = -a.DirY / dl; }
        }
        if (st.Showing && !showing) st.EndedAt = st.Time;
        st.Showing = showing;

        // Facing: the attack's direction while showing one (not a circle), else its target or its move.
        float fx = st.Fx, fz = st.Fz;
        bool turn = false;
        if (showing && st.Shape != (int)TelegraphShape.Circle && def.FaceAttack) { fx = st.DirX; fz = st.DirZ; turn = true; }
        else if (e.ShieldX != 0f || e.ShieldY != 0f) { fx = e.ShieldX; fz = -e.ShieldY; turn = true; } // the shield is where the sim has it
        else if (e.Hooked) { fx = e.HookX - e.X; fz = -(e.HookY - e.Y); turn = true; } // it pulls on its cable
        else if (def.Face == "target" && e.Target >= 0 && e.Target < SimConstants.MaxPlayers)
        {
            var (px, py) = w.Position(e.Target);
            float tx = px - e.X, tz = -(py - e.Y), tl = MathF.Sqrt(tx * tx + tz * tz);
            if (tl > 0.1f) { fx = tx / tl; fz = tz / tl; turn = true; }
        }
        else if (def.Face != "none" && speed > 0.25f) { fx = st.VelX / speed; fz = st.VelZ / speed; turn = true; }
        if (def.Face == "none") turn = false;
        if (turn)
        {
            float cur = MathF.Atan2(st.Fx, st.Fz), tgt = MathF.Atan2(fx, fz);
            float d = Mathf.Wrap(tgt - cur, -MathF.PI, MathF.PI);
            float rate = showing && st.Active ? def.Turn * 2f : def.Turn;
            cur += Math.Clamp(d, -2f, 2f) * Math.Min(1f, rate * dt); // turning right round (a second rush) starts no faster than 2 rad off
            st.Fx = MathF.Sin(cur); st.Fz = MathF.Cos(cur);
        }
        // Aim bone (a turret): yaw from the body's facing toward the attack, or its target.
        if (def.AimBone != null)
        {
            float ax = 0f, az = 0f;
            if (showing && st.Shape != (int)TelegraphShape.Circle) { ax = st.DirX; az = st.DirZ; }
            else if (e.Target >= 0 && e.Target < SimConstants.MaxPlayers)
            {
                var (px, py) = w.Position(e.Target);
                ax = px - e.X; az = -(py - e.Y);
            }
            if (ax * ax + az * az > 1e-4f)
            {
                float rel = Mathf.Wrap(MathF.Atan2(ax, az) - MathF.Atan2(st.Fx, st.Fz), -MathF.PI, MathF.PI);
                float d = Mathf.Wrap(rel - st.AimYaw, -MathF.PI, MathF.PI);
                st.AimYaw = Mathf.Wrap(st.AimYaw + d * Math.Min(1f, def.Turn * dt), -MathF.PI, MathF.PI);
            }
        }

        // Lean spring (world space, degrees toward the lean direction): speed plus acceleration, like the players' gait.
        var target = Vector2.Zero;
        if (speed > 0.05f) target += new Vector2(st.VelX, st.VelZ) / speed * def.Lean * Math.Clamp(speed / maxSpeed, 0f, 1f);
        target += new Vector2(st.AccX, st.AccZ) / Math.Max(1f, maxSpeed * 6f) * def.AccelLean;
        if (target.Length() > def.Lean + def.AccelLean) target = target.Normalized() * (def.Lean + def.AccelLean);
        float zeta = A11y.ReducedMotion ? 1f : def.Damping, om = def.Stiffness;
        for (float rest = dt; rest > 0f; rest -= 1f / 120f)
        {
            float h = Math.Min(rest, 1f / 120f);
            Vector2 acc = (target - st.Lean) * om * om - st.LeanVel * 2f * zeta * om;
            st.LeanVel += acc * h;
            st.Lean += st.LeanVel * h;
        }

        // Flinch: a new hit tips it back, decaying fast.
        if (e.SinceHit < st.LastSinceHit && e.SinceHit <= 1) st.Flinch = 1f;
        st.LastSinceHit = e.SinceHit;
        st.Flinch *= MathF.Exp(-14f * dt);
    }

    /// <summary>The attack poses in effect and their weights: wind-up eases in with the telegraph, the strike holds while
    /// active (and a beat after), the recovery fades over its time once the telegraph ends.</summary>
    private static IEnumerable<(CreaturePose Pose, float Weight)> ActivePoses(CreatureState st, CreatureDef def)
    {
        if (st.Shape < 0) yield break;
        string shape = ((TelegraphShape)st.Shape).ToString();
        float since = st.Time - st.EndedAt;
        foreach (CreatureTrack tr in def.Tracks)
        {
            if (tr.Shape != null && tr.Shape != shape || tr.Keys.Count < 2) continue;
            if (st.Width < tr.MinWidth || st.Width > tr.MaxWidth) continue;
            float at = st.Struck ? st.Time - st.ActiveAt : (st.T - 1f) * st.Span;
            float fade = st.Struck || st.Showing ? 1f : 1f - since / 0.15f; // interrupted: let go
            float into = st.Struck ? 1f : Mathf.SmoothStep(0f, 1f, Math.Clamp((st.Time - st.LetGoAt) / ChainBlend, 0f, 1f));
            foreach (var part in TrackPoses(tr.Keys, at, fade * into)) yield return part;
            // A chained attack winds up while the last strike is still landing: that one fades out under it.
            if (into < 1f) foreach (var part in TrackPoses(tr.Keys, st.Time - st.LastActiveAt, fade * (1f - into))) yield return part;
        }
        foreach (CreaturePose p in def.Poses)
        {
            if (p.Shape != null && p.Shape != shape) continue;
            if (st.Width < p.MinWidth || st.Width > p.MaxWidth) continue;
            float wgt = p.Stage switch
            {
                "windup" => st.Showing && !st.Active ? st.T * st.T * (3f - 2f * st.T) : 0f,
                "active" => st.Showing && st.Active ? 1f : !st.Showing && since < p.Hold ? 1f : !st.Showing ? Math.Max(0f, 1f - (since - p.Hold) / 0.1f) : 0f,
                "recover" => !st.Showing && since < p.Hold + p.Recover ? (since < p.Hold ? 0f : 1f - (since - p.Hold) / Math.Max(0.01f, p.Recover)) : 0f,
                _ => 0f,
            };
            if (p.Pulse > 0f)
            {
                float left = 1f - (st.Time - st.ActiveAt) / p.Pulse % 1f;
                wgt *= left * left;
            }
            if (wgt > 0f) yield return (p, wgt);
        }
    }

    /// <summary>Seconds a strike takes to fade into the wind-up of an attack chained onto it.</summary>
    private const float ChainBlend = 0.2f;

    /// <summary>One attack track at a time on its clock (0 = the strike), as a weight per pose.</summary>
    private static IEnumerable<(CreaturePose Pose, float Weight)> TrackPoses(List<CreaturePose> k, float at, float fade)
    {
        if (fade <= 0f || at <= k[0].At || at >= k[^1].At) yield break;
        int i = 0;
        while (at >= k[i + 1].At) i++;
        // A cubic through the keys (Catmull-Rom, uneven times), written as a weight per pose.
        float h = k[i + 1].At - k[i].At, u = (at - k[i].At) / h, u2 = u * u, u3 = u2 * u;
        float a0 = 2f * u3 - 3f * u2 + 1f, a1 = 1f - a0, before = 0f, after = 0f;
        if (i > 0)
        {
            before = (u3 - 2f * u2 + u) * h / (k[i + 1].At - k[i - 1].At);
            a1 += before;
        }
        if (i + 2 < k.Count)
        {
            after = (u3 - u2) * h / (k[i + 2].At - k[i].At);
            a0 -= after;
        }
        yield return (k[i], a0 * fade);
        yield return (k[i + 1], a1 * fade);
        if (before != 0f) yield return (k[i - 1], -before * fade);
        if (after != 0f) yield return (k[i + 2], after * fade);
    }

    /// <summary>Forgets every enemy's motion: a new world on the same view reuses their ids.</summary>
    public void ForgetCreatures() => _creatures.Clear();

    /// <summary>Hides unused creature nodes and forgets creatures not seen for a while.</summary>
    private void EndCreatureFrame()
    {
        foreach (List<CreatureNode> pool in _creatureNodes.Values)
            for (int k = _creatureUsed.GetValueOrDefault(pool); k < pool.Count; k++) pool[k].Root.Visible = false;
        _creatureUsed.Clear();
        _creaturesLastFrame = _creaturesThisFrame;
        _creaturesThisFrame = 0;
        if (_time - _creatureSweep > 5.0)
        {
            _creatureSweep = _time;
            var stale = new List<int>();
            foreach ((int id, CreatureState st) in _creatures) if (_time - st.Seen > 5.0) stale.Add(id);
            foreach (int id in stale) _creatures.Remove(id);
        }
    }
}
