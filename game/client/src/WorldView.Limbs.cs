using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// A boss in parts that reach over the arena's side (retriever.md): each part's arm, its climb in and out, its blow along a lane,
/// what falls when a part breaks, and the light that comes in for the last stage. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private readonly List<MeshInstance3D> _limbs = [];
    private int _limbsUsed;
    private StandardMaterial3D? _limbSteel, _limbJoint;
    private StandardMaterial3D LimbSteel => _limbSteel ??= Metal("#5D7186", outline: true);
    private StandardMaterial3D LimbJoint => _limbJoint ??= Metal("#C9C0AE", outline: true);
    private const float SlamOut = 0.07f, SlamBack = 0.4f, LostSeconds = 1.5f;

    /// <summary>One part that broke: it slides off over the side.</summary>
    private sealed class LostPart
    {
        public required Node3D Node;
        public required Transform3D From;
        public required Vector3 Out;
        public double At;
        public float Reach;
    }

    private readonly List<LostPart> _lostParts = [];
    private readonly Dictionary<int, (int Def, float X, float Y, bool Up)> _partsSeen = [];
    private DressingDef? _stageDressing;
    private bool _lastStage;
    private float _lastLight;

    private RigDriverDef? LimbOf(int def) => Presentation.Entry(_content.EnemyList[def].Id)?.Rig?.Drivers.Find(d => d.Use == "rig-driver/limb");

    /// <summary>Gone over the side in the sim, but still on its way there on screen.</summary>
    private bool LimbGoing(in EnemyState e) => _mech.TryGetValue(e.Id, out MechState? s) && s.Rise > 0.02f && LimbOf(e.Def) != null;

    /// <summary>The way out: over the arena's nearest side.</summary>
    private Vector3 OutOver(float x, float y) =>
        MathF.Abs(x) / _arenaW > MathF.Abs(y) / _arenaD ? new Vector3(MathF.Sign(x), 0f, 0f) : new Vector3(0f, 0f, -MathF.Sign(y));

    /// <summary><c>rig-driver/limb</c>: where the whole part stands this frame (see <see cref="RigDriverDef"/>).</summary>
    private void Limb(PartsNode p, RigDriverDef d, in EnemyState e, float cx, float cy, float scale)
    {
        if (!_mech.TryGetValue(e.Id, out MechState? s)) _mech[e.Id] = s = new MechState();
        float dt = (float)Math.Clamp(_time - (s.Seen > 0 ? s.Seen : _time), 0.0, 0.1);
        s.Seen = _time;
        s.Rise = Math.Clamp(s.Rise + (e.Under ? -dt / 0.35f : dt / 0.22f), 0f, 1f);
        Vector3 outward = OutOver(cx, cy);
        float edge = MathF.Max(0.5f, (outward.X != 0f ? _arenaW : _arenaD) / 2f - MathF.Abs(outward.X != 0f ? cx : cy)); // how far it reaches in
        bool open = Channel(e, d.From) > 0f;
        bool drags = false;
        float aimX = -outward.X, aimY = outward.Z, lift = 0f, down = open ? 1f : 0f; // sim axes: y up = world -z
        if (_enemyAttack.TryGetValue(e.Id, out var attacks))
            foreach (var a in attacks)
            {
                if (a.Shape == TelegraphShape.Circle) { lift = MathF.Max(lift, a.Active ? 0f : 0.35f * a.T); continue; }
                (aimX, aimY) = (a.DirX, a.DirY);
                if (a.Shape == TelegraphShape.Line && a.Width >= d.P("blowWidth", 2f))
                {
                    lift = a.Active ? 0f : d.P("lift", 2f) * a.T * a.T * (3f - 2f * a.T);
                    (s.BlowX, s.BlowY) = (a.DirX, a.DirY);
                    if (a.T >= 0.97f || a.Active) s.BlowAt = _time;
                }
                else if (a.Shape == TelegraphShape.Line && a.Width >= d.P("dragWidth", 1.3f)) // the arm lies out and turns (the drag)
                {
                    lift = a.Active ? 0f : 0.6f * a.T;
                    drags = a.Active;
                    if (a.Active) (s.BlowX, s.BlowY, s.BlowAt) = (a.DirX, a.DirY, _time - SlamBack); // it lies that way after
                }
                break;
            }
        if (open && _time - s.BlowAt < 2.0) (aimX, aimY) = (s.BlowX, s.BlowY); // it lies the way it struck
        float yaw = MathF.Atan2(aimX, -aimY);
        s.Yaw = float.IsNaN(s.Yaw) ? yaw : Mathf.LerpAngle(s.Yaw, yaw, Math.Min(1f, dt * 10f));
        float rise = s.Rise * s.Rise * (3f - 2f * s.Rise), sway = A11y.ReducedMotion || open ? 0f : 0.05f * MathF.Sin((float)_time * 1.7f + e.Id);
        s.Docked += (down - s.Docked) * Math.Min(1f, dt * 12f); // how far down it lies
        Vector3 at = new Vector3(cx, 0f, -cy) + outward * (1f - rise) * (edge + 1.2f);
        at.Y = lift + sway - 5f * (1f - rise) - d.P("sink", 0.35f) * s.Docked;
        float tremble = open && !A11y.ReducedMotion ? 0.6f * MathF.Sin((float)_time * 41f) : 0f;
        Basis turn = new Basis(Vector3.Up, s.Yaw) * Basis.FromEuler(new Vector3(Mathf.DegToRad(d.P("slump", 12f) * s.Docked - 14f * Math.Min(1f, lift) + tremble), 0f, 0f));
        p.Root.Transform = new Transform3D(turn * Basis.FromScale(Vector3.One * scale), at);

        // Fingers spread, shutters part.
        float spread = MathF.Max(s.Docked, Math.Min(1f, lift));
        for (int i = 0; i < d.Nodes.Length; i++)
        {
            if (!p.Named.TryGetValue(d.Nodes[i], out var part)) continue;
            Vector3 rest = part.RestXf.Origin;
            if (d.P("slide", 0f) is > 0f and var slide) SetPart(p, d.Nodes[i], Basis.Identity, new Vector3(0f, (i % 2 == 0 ? 1f : -1f) * slide * s.Docked, 0f));
            else
            {
                Vector3 side = new Vector3(rest.X, 0f, rest.Z);
                if (side.LengthSquared() > 1e-4f) SetPart(p, d.Nodes[i], new Basis(Vector3.Up.Cross(side.Normalized()), -Mathf.DegToRad(d.P("open", 30f)) * spread), Vector3.Zero);
            }
        }

        // The arm: out of the dark beside the lift, over the rail, down to the part.
        float thick = d.P("arm", 0.8f);
        Vector3 wrist = at + turn * new Vector3(0f, 1.3f, -1.1f), elbow = new Vector3(cx, 0f, -cy) + outward * (edge + 0.2f) + new Vector3(0f, 3f + lift * 0.6f - 5f * (1f - rise), 0f);
        Vector3 root = elbow + outward * 1.6f + new Vector3(0f, -9f, 0f);
        LimbBar(root, elbow, thick * 1.15f, LimbSteel);
        LimbBar(elbow, wrist, thick, LimbSteel);
        LimbBar(elbow - outward * 0.45f, elbow + outward * 0.45f, thick * 1.5f, LimbJoint);

        // The blow: the arm shoots out along the lane and back.
        float since = (float)(_time - s.BlowAt);
        if ((drags || since < SlamBack) && !e.Under)
        {
            float k = drags ? 1f : since < SlamOut ? since / SlamOut : 1f - (since - SlamOut) / (SlamBack - SlamOut);
            var dir = new Vector3(s.BlowX, 0f, -s.BlowY);
            Vector3 hand = at with { Y = 0.6f } + dir * d.P("reach", 18f) * k;
            LimbBar(at with { Y = 1.1f }, hand, thick * 0.7f, LimbSteel);
            LimbBar(hand - dir * 1.1f, hand, thick * 1.7f, LimbJoint);
        }
    }

    private void LimbBar(Vector3 a, Vector3 b, float thick, StandardMaterial3D mat)
    {
        Vector3 d = b - a;
        float len = d.Length();
        if (len < 0.05f) return;
        d /= len;
        MeshInstance3D bar = FromPool(_limbs, _limbsUsed++, _cordMesh, mat);
        bar.MaterialOverride = mat;
        bar.Transform = new Transform3D(Basis.LookingAt(d, MathF.Abs(d.Y) > 0.95f ? Vector3.Forward : Vector3.Up) * Basis.FromScale(new Vector3(thick, thick, len)), (a + b) * 0.5f);
    }

    private void EndLimbsFrame()
    {
        HideFrom(_limbs, _limbsUsed);
        _limbsUsed = 0;
    }

    /// <summary>Parts that broke slide off, and the last stage brings the light in.</summary>
    private void RenderStages(World w, BossLinkView? link)
    {
        if (link?.Stage != null)
            foreach (int id in link.Members)
            {
                if (w.FindEnemy(id) is EnemyState { Hp: > 0f } e) { _partsSeen[id] = (e.Def, e.X, e.Y, !e.Under); continue; }
                if (!_partsSeen.Remove(id, out var seen) || !seen.Up || Presentation.PartsFor(_content.EnemyList[seen.Def].Id) is not PackedScene scene) continue;
                PartsNode node = BuildParts(scene, _content.EnemyList[seen.Def].Id);
                Vector3 outward = OutOver(seen.X, seen.Y);
                float scale = _enemyScale[seen.Def] * (Presentation.Entry(_content.EnemyList[seen.Def].Id)?.Scale ?? 1f);
                var from = new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-outward.X, -outward.Z)) * Basis.FromScale(Vector3.One * scale), new Vector3(seen.X, 0f, -seen.Y));
                _lostParts.Add(new LostPart { Node = node.Root, From = from, Out = outward, At = _time, Reach = (outward.X != 0f ? _arenaW : _arenaD) / 2f - MathF.Abs(outward.X != 0f ? seen.X : seen.Y) + 1.8f });
                Feedback.Shake.Add(0.5f, playerCaused: false);
            }
        else if (link == null) _partsSeen.Clear();
        for (int i = _lostParts.Count - 1; i >= 0; i--)
        {
            LostPart l = _lostParts[i];
            float t = (float)(_time - l.At) / LostSeconds;
            if (t >= 1f) { l.Node.QueueFree(); _lostParts.RemoveAt(i); continue; }
            float slip = MathF.Min(1f, t / 0.35f), fall = MathF.Max(0f, t - 0.3f) / 0.7f; // it scrapes over the rail, then drops
            Vector3 axis = Vector3.Up.Cross(l.Out);
            l.Node.Transform = new Transform3D(new Basis(axis, Mathf.DegToRad(25f * slip + 80f * fall)) * l.From.Basis, l.From.Origin + l.Out * (l.Reach * slip * slip + 0.8f * fall) + new Vector3(0f, 0.5f * MathF.Sin(slip * Mathf.Pi) - 18f * fall * fall, 0f));
        }

        // Daylight stays once it is in (the wave's end, the results behind it).
        if (link?.Stage is BossStageView s) _lastStage = s.Stage == s.Count - 1 && s.Count > 1;
        else if (w.Wave is { Status: Evolve.Core.Encounters.ObjectiveStatus.Running }) _lastStage = false;
        if (_stageDressing is not { LastLight: StageLight late, Light: StageLight early } || Cinematic) return;
        float want = _lastStage ? 1f : 0f;
        if (_lastLight == want) return;
        _lastLight = Mathf.MoveToward(_lastLight, want, 1f / (60f * 2.5f));
        float k = _lastLight * _lastLight * (3f - 2f * _lastLight);
        _env!.AmbientLightColor = new Color(early.Ambient).Lerp(new Color(late.Ambient), k);
        _env.AmbientLightEnergy = Mathf.Lerp(early.AmbientEnergy, late.AmbientEnergy, k);
        Sun.LightColor = new Color(early.Sun).Lerp(new Color(late.Sun), k);
        Sun.LightEnergy = Mathf.Lerp(early.SunEnergy, late.SunEnergy, k);
    }
}
