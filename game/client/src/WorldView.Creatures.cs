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
    }

    private sealed class CreatureState
    {
        public bool Started;
        public double Seen;
        public float Fx, Fz = 1f;           // facing (Godot x, z)
        public float VelX, VelZ, AccX, AccZ, Phase, Move;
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
            for (int i = 0; i < c.Bones.Count; i++) c.Names[i] = skel.GetBoneName(c.Bones[i].Bone);
            AddCreatureAccents(c, entry);
        }
        else AddAccents(root, entry);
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
        var poseLean = 0f; var crouch = 0f; var squash = 0f; var grow = 0f; var stretch = 0f; var shake = 0f;
        Dictionary<string, Vector3>? boneAdd = null;
        if (def.Poses.Count > 0 && st.Shape >= 0)
        foreach ((CreaturePose pose, float wgt) in ActivePoses(st, def))
        {
            poseLean += pose.Lean * wgt;
            crouch += pose.Crouch * wgt;
            squash += pose.Squash * wgt;
            grow += pose.Grow * wgt;
            stretch += pose.Stretch * wgt;
            shake += pose.Shake * wgt;
            if (pose.Bones == null) continue;
            boneAdd ??= [];
            foreach ((string b, float[] r) in pose.Bones)
                if (r.Length == 3) boneAdd[b] = boneAdd.GetValueOrDefault(b) + new Vector3(r[0], r[1], r[2]) * wgt;
        }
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
                    if (r != Vector3.Zero) q = Pyr(r) * q;
                }
                if (boneAdd != null && boneAdd.TryGetValue(node.Names[i], out Vector3 add)) q = Pyr(add) * q;
                if (i == node.AimIndex && st.AimYaw != 0f) q = new Quaternion(Vector3.Up, st.AimYaw) * q;
                Quaternion acc = parent >= 0 ? q * node.Acc[parent] : q;
                node.Acc[i] = acc;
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
        _modelHitOverlay.AlbedoColor = new Color(1f, 1f, 1f, A11y.FlashReduction ? 0.25f : 0.7f);
        Material rim = e.Elite >= 0 && EliteOverlay(e.Elite) is ShaderMaterial eliteMat ? eliteMat : _modelHostileRim;
        Material overlay = HitFlash(e.Id, e.SinceHit) > 0f || PropFlash(e.Id) ? _modelHitOverlay : e.FrozenTicks > 0 ? _modelFrozenOverlay : rim;
        foreach (MeshInstance3D mi in node.Meshes)
        {
            if (rim != _modelHostileRim) mi.SetInstanceShaderParameter("urgency", e.MaxHp > 0f ? 1f - Math.Clamp(e.Hp / e.MaxHp, 0f, 1f) : 0f);
            mi.MaterialOverlay = overlay;
            SetStatusLook(mi, e, node.Height * sc * entry.Scale);
        }
        return true;

        static Quaternion Pyr(Vector3 deg) =>
            new Quaternion(Vector3.Up, Mathf.DegToRad(deg.Y)) * new Quaternion(Vector3.Right, Mathf.DegToRad(deg.X)) * new Quaternion(Vector3.Back, Mathf.DegToRad(deg.Z));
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
        st.Phase = (st.Phase + speed * dt / Math.Max(0.05f, def.StepLength * elite)) % 1f;
        float want = Math.Clamp(speed / maxSpeed, 0f, 1f);
        st.Move += (want - st.Move) * Math.Min(1f, 8f * dt);

        // Telegraph: the latest this enemy shows (wind-up progress, strike), remembered after it ends (recovery).
        bool showing = false;
        if (_enemyAttack.TryGetValue(e.Id, out var list) && list.Count > 0)
        {
            var a = list[^1];
            showing = true;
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
            cur += d * Math.Min(1f, rate * dt);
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
            if (wgt > 0f) yield return (p, wgt);
        }
    }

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
