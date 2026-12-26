using System;
using System.Linq;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Procedural locomotion for rigged characters (M6 character movement; values in <see cref="GaitDef"/>, per character
/// in <c>presentation/characters/*.json</c>). Presentation only: it reads positions the sim already produced.
/// <list type="bullet">
/// <item>Feet are planted in the world and stepped by distance travelled (a cycle = two strides), reaching with two-bone
/// IK, so they never slide, whichever way the body faces (strafe, backpedal: the aim and the move are independent).</item>
/// <item>The hips turn part-way toward the move and the spine turns back, so the chest (and held weapons) keep the aim.</item>
/// <item>The body leans into the move on a damped spring driven by speed and acceleration: it tips forward on a start
/// and rocks back past upright on a stop. When still, a foot left out of place steps back under the body.</item>
/// <item>Free arms swing against the legs; the hips dip at each landing and roll toward the planted leg.</item>
/// </list>
/// Clips still play underneath (idle, hit) and alone where the body leaves the ground's rules (dash, down, revive).
/// </summary>
public sealed partial class WorldView
{
    private const float RunSpeed = 6f; // u/s: the base player speed, the reference for "full speed" here (presentation only)

    private sealed class Gait
    {
        public required Skeleton3D Skel;
        public int Hips, Spine, Chest, Head;
        public readonly int[] Thigh = new int[2], Shin = new int[2], Upper = new int[2]; // 0 = left, 1 = right
        public float ThighLen, ShinLen; // skeleton units
        public readonly Vector3[] RestAnkle = new Vector3[2]; // skeleton space
        public float RestHipY;

        public bool Started;
        public Vector3 Prev, Vel, Accel;
        public float Move, Phase, Duty = 0.42f, Cadence, HipYaw, Weight, Drop;
        public readonly Vector3[] Foot = new Vector3[2], From = new Vector3[2], Target = new Vector3[2]; // world, on the floor
        public readonly float[] Lift = new float[2];
        public readonly bool[] Swinging = new bool[2];
        public Vector2 Lean, LeanVel; // world (x, z) tilt in radians: direction = which way, length = how far
        public bool Dashing;
        public float Land;   // 1 as a dash ends, fading: the knees take the stop
        public bool Planted; // feet hold world positions (false after dash, down, revive until re-read from the clip pose)
    }

    /// <summary>Close cameras: 0-1, how far a player coils before a dash that is about to come (the menu scene knows).</summary>
    public float Brace { get; set; }

    private readonly Gait?[] _gaits = new Gait?[SimConstants.MaxPlayers];

    /// <summary>Reads the shared biped's legs and arms (rig.py names) once per rig; null if any is missing.</summary>
    private static Gait? MakeGait(Node3D rig, MeshInstance3D model)
    {
        if (rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault() is not Skeleton3D skel) return null;
        var g = new Gait { Skel = skel, Hips = Bone(skel, "hips"), Spine = Bone(skel, "spine"), Chest = Bone(skel, "chest"), Head = Bone(skel, "head") };
        string[] sides = ["L", "R"];
        for (int i = 0; i < 2; i++)
        {
            g.Thigh[i] = Bone(skel, $"thigh.{sides[i]}");
            g.Shin[i] = Bone(skel, $"shin.{sides[i]}");
            g.Upper[i] = Bone(skel, $"upperarm.{sides[i]}");
        }
        if (g.Hips < 0 || g.Spine < 0 || g.Chest < 0 || g.Head < 0 || g.Thigh.Concat(g.Shin).Concat(g.Upper).Any(b => b < 0)) return null;
        // rig.py: feet at the origin, ankle at 4% of the height, shin from the knee straight down to it.
        float height = model.Mesh?.GetAabb().End.Y ?? 1f;
        float ankleY = 0.04f * height;
        Vector3 hip = skel.GetBoneGlobalRest(g.Thigh[0]).Origin, knee = skel.GetBoneGlobalRest(g.Shin[0]).Origin;
        g.ThighLen = (knee - hip).Length();
        g.ShinLen = Math.Max(0.05f * height, knee.Y - ankleY);
        g.RestHipY = hip.Y;
        for (int i = 0; i < 2; i++)
        {
            Vector3 k = skel.GetBoneGlobalRest(g.Shin[i]).Origin;
            g.RestAnkle[i] = new Vector3(k.X, ankleY, k.Z);
        }
        return g;
    }

    /// <summary>
    /// The body's part of the gait, before the rig is placed: speed, the lean spring, the step clock, where each foot is,
    /// and how far the hips drop. Returns the lean (world) and the drop (u). <paramref name="standing"/> = on its feet
    /// and not dashing (the feet are ours); <paramref name="facing"/> = the body's heading (x, z).
    /// </summary>
    private (Basis Lean, float Drop) GaitBody(int p, Vector3 ground, (float X, float Z) facing, bool standing, bool dashing, GaitDef d, float dt)
    {
        Gait g = _gaits[p]!;
        if (!g.Started || dt <= 0f)
        {
            g.Prev = ground;
            g.Started = true;
            return (Basis.Identity, 0f);
        }
        Vector3 v = (ground - g.Prev) / dt;
        g.Prev = ground;
        if (v.Length() > 60f) v = g.Vel; // a teleport (respawn, revive): no speed spike
        Vector3 oldVel = g.Vel;
        g.Vel += (v - g.Vel) * Math.Min(1f, dt * 20f);
        g.Accel += ((g.Vel - oldVel) / dt - g.Accel) * Math.Min(1f, dt * 10f);
        float speed = g.Vel.Length();
        g.Move += (Math.Clamp(speed / RunSpeed, 0f, 1f) - g.Move) * Math.Min(1f, dt * 10f);
        bool reduced = A11y.ReducedMotion;

        // Lean: into the move with speed, plus forward on a start and back on a stop; a spring makes it overshoot.
        Vector2 target = Vector2.Zero;
        if (standing || dashing)
        {
            if (speed > 0.1f) target = new Vector2(g.Vel.X, g.Vel.Z) / speed * Mathf.DegToRad(d.Lean) * Math.Min(1f, speed / RunSpeed);
            if (!dashing)
            {
                Vector2 a = new Vector2(g.Accel.X, g.Accel.Z) / 40f * Mathf.DegToRad(d.AccelLean);
                target += a.LimitLength(Mathf.DegToRad(d.AccelLean));
            }
            else if (speed > 0.1f) target += new Vector2(g.Vel.X, g.Vel.Z) / speed * Mathf.DegToRad(12f); // thrown into the dash
            target -= new Vector2(facing.X, facing.Z) * Mathf.DegToRad(6f) * Brace; // weight back, then thrown forward
            target = target.LimitLength(Mathf.DegToRad(24f));
        }
        g.Land = g.Dashing && !dashing && standing ? 1f : g.Land * MathF.Exp(-9f * dt);
        g.Dashing = dashing;
        float zeta = reduced ? 1f : d.Damping, w0 = d.Stiffness;
        for (float rest = dt; rest > 1e-5f; rest -= 1f / 120f)
        {
            float h = Math.Min(rest, 1f / 120f);
            g.LeanVel += (w0 * w0 * (target - g.Lean) - 2f * zeta * w0 * g.LeanVel) * h;
            g.Lean += g.LeanVel * h;
        }
        float angle = g.Lean.Length();
        Basis lean = angle > 1e-4f ? new Basis(new Vector3(g.Lean.Y, 0f, -g.Lean.X) / angle, angle) : Basis.Identity;

        // Hips turn toward the move (strafe), or toward its opposite (backpedal), as a share of the difference.
        float heading = MathF.Atan2(facing.X, facing.Z);
        float yaw = 0f;
        if (standing && speed > 0.5f)
        {
            float delta = Mathf.Wrap(MathF.Atan2(g.Vel.X, g.Vel.Z) - heading, -MathF.PI, MathF.PI);
            if (MathF.Abs(delta) > Mathf.DegToRad(110f)) delta -= MathF.Sign(delta) * MathF.PI;
            yaw = Math.Clamp(delta * d.Twist, -Mathf.DegToRad(d.MaxTwist), Mathf.DegToRad(d.MaxTwist)) * g.Move;
        }
        g.HipYaw += (yaw - g.HipYaw) * Math.Min(1f, dt * 10f);

        if (!standing || !g.Planted)
        {
            g.Drop += ((dashing ? 0.1f : 0f) - g.Drop) * Math.Min(1f, dt * (dashing ? 25f : 10f)); // a dash stays low
            return (lean, g.Drop);
        }

        // Step clock: distance-driven (a cycle = two strides), so the planted foot stays put at any speed.
        float scale = g.Skel.GlobalTransform.Basis.Scale.Y;
        float legLen = (g.ThighLen + g.ShinLen) * scale, hipH = g.RestHipY * scale, ankleH = g.RestAnkle[0].Y * scale;
        float run = Math.Min(1f, speed / RunSpeed);
        float duty = Mathf.Lerp(0.42f, d.Duty, Math.Clamp(speed / 4f, 0f, 1f));
        float stride = d.Stride * (0.45f + 0.55f * run);
        // What the legs can reach: a planted foot travels 2 x stride x (1 - duty) under the hips.
        float drop = d.Crouch * run + d.Bounce;
        float vertical = hipH - drop - ankleH;
        float reach = 2f * MathF.Sqrt(Math.Max(0.0025f, 0.97f * legLen * 0.97f * legLen - vertical * vertical));
        stride = Math.Min(stride, 0.9f * reach / (2f * (1f - duty)));
        float cadence = speed > 0.05f ? speed / (2f * stride) : 0f;
        (float fx, float fz) = (MathF.Sin(heading + g.HipYaw), MathF.Cos(heading + g.HipYaw));
        var left = new Vector3(fz, 0f, -fx); // the character's left (rig +X) on the floor
        var fwd = new Vector3(fx, 0f, fz);
        Vector3 Home(int i) => ground + left * (g.RestAnkle[i].X * scale * d.Stance) + fwd * (g.RestAnkle[i].Z * scale);
        bool settle = g.Swinging[0] || g.Swinging[1];
        if (speed < 0.5f)
            for (int i = 0; i < 2; i++) settle |= (g.Foot[i] - Home(i)).Length() > d.Settle;
        if (settle) cadence = Math.Max(cadence, 1.8f); // a catch-up step: weight coming to rest
        g.Cadence = cadence;
        g.Duty = duty;
        g.Phase = (g.Phase + cadence * dt) % 1f;
        for (int i = 0; i < 2; i++)
        {
            float local = (g.Phase - i * 0.5f + 1f) % 1f;
            Vector3 home = Home(i);
            if ((g.Foot[i] - home).Length() > 2.5f) g.Foot[i] = home; // teleported: no 3 m stride
            if (local < duty)
            {
                if (!g.Swinging[i]) { g.Swinging[i] = true; g.From[i] = g.Foot[i]; }
                float u = local / duty;
                float c = Math.Max(cadence, 0.01f);
                // Land ahead by half of the coming stance, so the foot passes under the hips mid-stance.
                Vector3 lead = g.Vel * ((duty - local) / c + 0.5f * (1f - duty) / c);
                g.Target[i] = home + lead.LimitLength(1.5f);
                float e = u * u * (3f - 2f * u);
                g.Foot[i] = g.From[i].Lerp(g.Target[i], e);
                float step = (g.Target[i] - g.From[i]).Length();
                g.Lift[i] = d.Lift * Math.Clamp(step / 0.4f, 0.25f, 1f) * (i == 1 ? 1f - d.Limp : 1f) * MathF.Sin(MathF.PI * u);
            }
            else
            {
                if (g.Swinging[i]) { g.Swinging[i] = false; g.Foot[i] = g.Target[i]; }
                g.Lift[i] = 0f;
            }
        }
        // Hips: a running crouch, plus a dip at each landing (the limping foot lands harder).
        float land0 = 0.5f + 0.5f * MathF.Cos(MathF.Tau * 2f * (g.Phase - duty));
        float harder = ((g.Phase - duty + 1f) % 1f) is > 0.25f and < 0.75f ? 1f + d.Limp : 1f;
        float bounce = d.Bounce * (reduced ? 0.5f : 1f) * g.Move * land0 * harder;
        g.Drop += (d.Crouch * run + bounce + 0.17f * g.Land + 0.2f * Brace - g.Drop) * Math.Min(1f, dt * 25f);
        return (lean, g.Drop);
    }

    /// <summary>
    /// The bones' part, after the clip has posed the skeleton this frame: hips turn, legs reach their feet, free arms
    /// swing, a shiver if the character has one. <paramref name="held"/> = arms holding weapons (right first).
    /// </summary>
    private void GaitBones(int p, bool standing, int held, GaitDef d, float dt)
    {
        Gait g = _gaits[p]!;
        Skeleton3D skel = g.Skel;
        if (!standing)
        {
            g.Weight = Math.Max(0f, g.Weight - dt / 0.05f);
            g.Planted = false;
            if (g.Weight <= 0f) return;
        }
        else
        {
            if (!g.Planted)
            {
                // Back on its feet: the feet start where the clip left them.
                Transform3D toWorld = skel.GlobalTransform;
                for (int i = 0; i < 2; i++)
                {
                    Transform3D shin = skel.GetBoneGlobalPose(g.Shin[i]);
                    Vector3 ankle = toWorld * (shin.Origin + shin.Basis.Y.Normalized() * g.ShinLen);
                    g.Foot[i] = ankle with { Y = 0f };
                    g.Swinging[i] = false;
                    g.Lift[i] = 0f;
                }
                g.Planted = true;
            }
            g.Weight = Math.Min(1f, g.Weight + dt / 0.1f);
        }
        float w = g.Weight, m = g.Move;
        bool reduced = A11y.ReducedMotion;

        // Hips toward the move, spine back toward the aim; a roll toward the planted leg.
        RotateGlobal(skel, g.Hips, Vector3.Up, g.HipYaw * w);
        RotateGlobal(skel, g.Spine, Vector3.Up, -g.HipYaw * w);
        float sway = Mathf.DegToRad(d.Sway) * m * MathF.Sin(MathF.Tau * g.Phase) * w;
        var hipFwd = new Vector3(MathF.Sin(g.HipYaw), 0f, MathF.Cos(g.HipYaw));
        RotateGlobal(skel, g.Hips, hipFwd, sway);
        RotateGlobal(skel, g.Spine, hipFwd, -sway * 0.6f); // the shoulders stay nearer level than the hips

        // Legs: each ankle reaches its foot; knees bend toward where the hips face.
        Transform3D inv = skel.GlobalTransform.AffineInverse();
        float scale = skel.GlobalTransform.Basis.Scale.Y;
        for (int i = 0; i < 2; i++)
        {
            Vector3 foot = g.Foot[i] + Vector3.Up * (g.RestAnkle[i].Y * scale + g.Lift[i]);
            TwoBoneIk(skel, g.Thigh[i], g.Shin[i], g.ThighLen, g.ShinLen, inv * foot, hipFwd, w);
        }

        // Free arms swing against the legs (the left leg swings forward in the first half: the right arm goes with it).
        for (int i = 0; i < 2; i++)
        {
            bool holding = i == 1 ? held >= 1 : held >= 2;
            if (holding) continue;
            float swing = Mathf.DegToRad(d.ArmSwing) * m * MathF.Sin(MathF.Tau * g.Phase) * (i == 0 ? 1f : -1f) * w;
            RotateGlobal(skel, g.Upper[i], Vector3.Right, swing);
        }

        if (d.Shiver > 0f && !reduced)
        {
            float s = Mathf.DegToRad(d.Shiver) * (1f - 0.6f * m);
            float t = (float)_time;
            RotateGlobal(skel, g.Chest, Vector3.Back, s * MathF.Sin(t * 41f) * MathF.Sin(t * 3.1f));
            RotateGlobal(skel, g.Head, Vector3.Up, s * 0.8f * MathF.Sin(t * 29f + 1f));
        }
    }

    /// <summary>Smoothly turns the body's facing toward <paramref name="want"/> (x, z) at <paramref name="rate"/> (1/s).</summary>
    private void TurnToward(int p, (float X, float Z) want, float rate, float dt)
    {
        (float fx, float fz) = _facing[p];
        float from = MathF.Atan2(fx, fz), to = MathF.Atan2(want.X, want.Z);
        float delta = Mathf.Wrap(to - from, -MathF.PI, MathF.PI);
        float a = from + delta * Math.Min(1f, dt * rate);
        _facing[p] = (MathF.Sin(a), MathF.Cos(a));
    }

    /// <summary>Two-bone IK in skeleton space: <paramref name="upper"/> and <paramref name="lower"/> reach
    /// <paramref name="target"/> with the middle joint bending toward <paramref name="pole"/>, blended by <paramref name="w"/>.</summary>
    private static void TwoBoneIk(Skeleton3D skel, int upper, int lower, float la, float lb, Vector3 target, Vector3 pole, float w)
    {
        Vector3 hip = skel.GetBoneGlobalPose(upper).Origin;
        Vector3 to = target - hip;
        float dist = Math.Clamp(to.Length(), Math.Abs(la - lb) + 1e-3f, (la + lb) * 0.999f);
        Vector3 dir = to.LengthSquared() > 1e-8f ? to.Normalized() : Vector3.Down;
        float cos = Math.Clamp((la * la + dist * dist - lb * lb) / (2f * la * dist), -1f, 1f);
        Vector3 bend = pole - dir * pole.Dot(dir);
        bend = bend.LengthSquared() > 1e-6f ? bend.Normalized() : dir.Cross(Vector3.Right).Normalized();
        Vector3 knee = hip + dir * (la * cos) + bend * (la * MathF.Sqrt(1f - cos * cos));
        PointBlend(skel, upper, (knee - hip).Normalized(), w);
        Vector3 kneeNow = skel.GetBoneGlobalPose(lower).Origin; // where the upper bone actually put it (after blending)
        PointBlend(skel, lower, (hip + dir * dist - kneeNow).Normalized(), w);
    }

    /// <summary>Turns a bone so its axis (Godot bones point along +Y) points along <paramref name="dir"/> in skeleton
    /// space, blended with the clip's pose by <paramref name="w"/>.</summary>
    private static void PointBlend(Skeleton3D skel, int bone, Vector3 dir, float w)
    {
        Transform3D global = skel.GetBoneGlobalPose(bone);
        Vector3 from = global.Basis.Y.Normalized();
        if (from.Dot(dir) > 0.99999f) return;
        Vector3 axis = from.Cross(dir);
        Basis desired = axis.LengthSquared() < 1e-10f ? global.Basis : new Basis(axis.Normalized(), from.AngleTo(dir)) * global.Basis;
        SetGlobalBasis(skel, bone, desired, w);
    }

    /// <summary>Turns a bone by <paramref name="angle"/> about a skeleton-space axis through its own origin.</summary>
    private static void RotateGlobal(Skeleton3D skel, int bone, Vector3 axis, float angle)
    {
        if (MathF.Abs(angle) < 1e-5f) return;
        SetGlobalBasis(skel, bone, new Basis(axis.Normalized(), angle) * skel.GetBoneGlobalPose(bone).Basis, 1f);
    }

    private static void SetGlobalBasis(Skeleton3D skel, int bone, Basis desired, float w)
    {
        int parent = skel.GetBoneParent(bone);
        Basis parentGlobal = parent >= 0 ? skel.GetBoneGlobalPose(parent).Basis : Basis.Identity;
        Quaternion want = (parentGlobal.Inverse() * desired).Orthonormalized().GetRotationQuaternion();
        skel.SetBonePoseRotation(bone, w >= 1f ? want : skel.GetBonePoseRotation(bone).Slerp(want, w));
    }
}
