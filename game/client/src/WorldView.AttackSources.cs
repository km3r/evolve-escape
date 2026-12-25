using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// <c>rig-driver/attack-sources</c> (N1 Issue 9; was the Lockdown AI's own draw path, playtest 2026-11-17 G1: "main boss
/// attack does not look like it coming from anything"): where a boss's attacks come from, for any enemy whose rig lists the
/// driver (numbers in its params). Presentation only: everything reads the boss's telegraphs, so it can never disagree with
/// the hit. The telegraph decals themselves are untouched (shared code, M6 art session); these are the sources around them.
/// <list type="bullet">
/// <item>Sweep laser: an emitter turret on the core's crown. It tracks the nearest player while idle, swings to the beam's
/// start edge during the wind-up while its lens charges to white, then turns with the beam; a hot bar drops from its
/// muzzle to the floor beam, with a flare at the muzzle.</item>
/// <item>Purge ring: a vent ring round the core's base. Dim while idle; during the wind-up it heats to white and pulls
/// in, then the ring leaves from it.</item>
/// <item>Turret deploy: the Sentry pod rises out of a hatch on the core, then is lobbed in an arc onto its impact ring,
/// landing on the impact tick.</item>
/// <item>Live floor: a floor conduit from the core to each band; the power front runs out along it during the wind-up
/// and reaches the band as it goes live. It stays lit while the band is live.</item>
/// </list>
/// </summary>
public sealed partial class WorldView
{
    private float CoreCrown = 1.8f;    // the emitter's mount height (param crown; the Lockdown iris dome's top)
    private float CoreVentR = 1.95f;   // the vent ring just outside the body (param ventRadius)

    private sealed class CoreRig
    {
        public Node3D Root = null!, Turret = null!;
        public MeshInstance3D Lens = null!, Glow = null!, Drop = null!, Vent = null!;
        public StandardMaterial3D LensMat = null!, GlowMat = null!, VentMat = null!;
        public float Yaw;
    }

    private CoreRig? _coreRig;
    private readonly Dictionary<int, MeshInstance3D> _pods = [];
    private readonly Dictionary<int, (MeshInstance3D Node, ShaderMaterial Mat, float EndX, float EndY)> _feeds = [];
    private Mesh? _podMesh;
    private StandardMaterial3D? _podMat;
    private Shader? _conduitShader;

    private static StandardMaterial3D Glowing(Color c) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c,
        Transparency = c.A < 1f ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
    };

    private void RenderAttackSources(World w)
    {
        int core = -1;
        float cx = 0f, cy = 0f, beamWidth = 1.5f, podRadius = 2f;
        foreach (EnemyState e in w.Enemies)
            if (Presentation.Entry(_content.EnemyList[e.Def].Id)?.Rig?.Drivers.Find(d => d.Use == "rig-driver/attack-sources") is RigDriverDef src)
            {
                (core, cx, cy) = (e.Id, e.X, e.Y);
                CoreCrown = src.P("crown", 1.8f);
                CoreVentR = src.P("ventRadius", 1.95f);
                beamWidth = src.P("beamWidth", 1.5f);
                podRadius = src.P("podRadius", 2f);
                break;
            }
        if (core < 0)
        {
            if (_coreRig != null) { _coreRig.Root.QueueFree(); _coreRig = null; }
            foreach (MeshInstance3D n in _pods.Values) n.QueueFree();
            _pods.Clear();
            foreach (var f in _feeds.Values) f.Node.QueueFree();
            _feeds.Clear();
            return;
        }
        CoreRig rig = _coreRig ??= BuildCoreRig();
        rig.Root.Position = new Vector3(cx, 0f, -cy);
        bool reduce = A11y.FlashReduction;

        // What the core is doing now, from its telegraphs.
        float? beamDir = null, aimDir = null;
        float charge = 0f, ringCharge = -1f;
        var podsLive = new HashSet<int>();
        var feedsLive = new HashSet<int>();
        foreach (TelegraphState t in w.Telegraphs)
        {
            bool hit = w.Tick >= t.ImpactTick;
            float p = t.Progress(w.Tick);
            if (t.EnemyId == core && t.Shape == TelegraphShape.Line && t.Width < beamWidth)
            {
                float a = MathF.Atan2(t.DirY, t.DirX);
                if (hit) beamDir = a;
                else { aimDir = a; charge = MathF.Max(charge, p); }
            }
            else if (t.EnemyId == core && t.Shape == TelegraphShape.Circle && t.Ring > 0f && !hit) ringCharge = MathF.Max(ringCharge, p);
            else if (t.EnemyId == core && t.Shape == TelegraphShape.Line && !hit) { feedsLive.Add(t.Id); Feed(t, cx, cy, p, reduce); }
            else if (t.EnemyId == -1 && t.Shape == TelegraphShape.Circle && t.Length <= podRadius && !hit) { podsLive.Add(t.Id); Pod(t, cx, cy, p); }
        }

        // Sweep emitter: idle tracks the nearest player, the wind-up swings to the start edge, the beam drives it.
        float target = rig.Yaw;
        if (beamDir is float b) target = b;
        else if (aimDir is float a2) target = a2;
        else
        {
            float best = float.MaxValue;
            for (int pl = 0; pl < SimConstants.MaxPlayers; pl++)
            {
                if (!w.IsActive(pl) || w.IsOut(pl)) continue;
                Vector3 pp = PlayerPosition(pl);
                float dx = pp.X - cx, dy = -pp.Z - cy, d = dx * dx + dy * dy;
                if (d < best) { best = d; target = MathF.Atan2(dy, dx); }
            }
        }
        float diff = MathF.IEEERemainder(target - rig.Yaw, MathF.Tau);
        float rate = beamDir != null ? 1f : aimDir != null ? 0.35f : 0.06f; // locked to the beam; fast in the wind-up; lazy idle
        rig.Yaw += diff * rate;
        var fwd = new Vector3(MathF.Cos(rig.Yaw), 0f, -MathF.Sin(rig.Yaw));
        rig.Turret.Basis = new Basis(Vector3.Up.Cross(fwd).Normalized(), Vector3.Up, fwd);

        float k = beamDir != null ? 1f : charge;
        Color lens = k <= 0f ? new Color(0.55f, 0.08f, 0.16f) : HostileColor.Lerp(reduce ? new Color(1f, 0.56f, 0.65f) : Colors.White, Math.Clamp(k * 1.2f, 0f, 1f));
        rig.LensMat.AlbedoColor = lens;
        rig.Lens.Scale = Vector3.One * (1f + 0.8f * k);
        rig.Glow.Visible = k > 0f;
        if (k > 0f)
        {
            float flicker = beamDir != null && !reduce ? 1f + 0.12f * MathF.Sin((float)_time * 75f) : 1f;
            rig.Glow.Scale = Vector3.One * ((0.4f + 0.9f * k) * flicker);
            rig.GlowMat.AlbedoColor = new Color(lens.R, lens.G, lens.B, 0.25f + 0.35f * k);
            A11y.Flash("core-lens", 0.004f, k, 0f);
        }
        // The beam's drop: from the muzzle down to the floor beam just outside the core.
        rig.Drop.Visible = beamDir != null;
        if (beamDir != null)
        {
            Vector3 muzzle = new Vector3(0f, CoreCrown + 0.3f, 0f) + fwd * 1.4f, floor = fwd * 2.3f + new Vector3(0f, 0.2f, 0f);
            Vector3 along = floor - muzzle;
            Vector3 side = Vector3.Up.Cross(fwd).Normalized();
            Vector3 up = along.Cross(side).Normalized();
            rig.Drop.Transform = new Transform3D(new Basis(side * 0.32f, up * 0.32f, along), muzzle + along * 0.5f);
        }

        // Purge vent: dim idle, heats to white and pulls in during the wind-up.
        if (ringCharge >= 0f)
        {
            float pulse = reduce ? 1f : 0.85f + 0.15f * (A11y.Blink(_time) ? 1f : 0f);
            rig.VentMat.AlbedoColor = HostileColor.Lerp(Colors.White, ringCharge * pulse);
            rig.Vent.Scale = new Vector3(1.15f - 0.15f * ringCharge, 1f + 2f * ringCharge, 1.15f - 0.15f * ringCharge);
            A11y.Flash("core-vent", 0.03f, ringCharge, reduce ? 0f : (float)A11y.BlinkHz);
        }
        else
        {
            rig.VentMat.AlbedoColor = new Color(0.45f, 0.07f, 0.14f);
            rig.Vent.Scale = Vector3.One;
        }

        foreach (int id in new List<int>(_pods.Keys))
            if (!podsLive.Contains(id)) { _pods[id].QueueFree(); _pods.Remove(id); }
        // A feed stays lit while its band is live (a hostile zone that hurts enemies under its end), then goes.
        foreach (int id in new List<int>(_feeds.Keys))
        {
            if (feedsLive.Contains(id)) continue;
            var f = _feeds[id];
            bool powered = false;
            foreach (ZoneState z in w.Zones)
                if (z.Hostile && z.HurtsEnemies && z.Contains(f.EndX, f.EndY, 0.6f)) { powered = true; break; }
            if (powered) { f.Mat.SetShaderParameter("progress", 1f); continue; }
            f.Node.QueueFree();
            _feeds.Remove(id);
        }
    }

    private CoreRig BuildCoreRig()
    {
        var rig = new CoreRig { Root = new Node3D(), Turret = new Node3D() };
        // Light trim with a hostile stripe so the emitter reads against the dark dome from the top-down camera.
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.2f, 0.24f), Roughness = 0.6f };
        var trim = new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.72f, 0.68f) };
        var stripe = Glowing(HostileColor);
        rig.Turret.Position = new Vector3(0f, CoreCrown, 0f);
        rig.Root.AddChild(rig.Turret);
        rig.Turret.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.7f, Height = 0.3f, RadialSegments = 16 }, MaterialOverride = steel });
        rig.Turret.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.7f, 0.34f, 0.8f) }, MaterialOverride = trim, Position = new Vector3(0f, 0.3f, 0.1f) });
        rig.Turret.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 0.36f, 0.82f) }, MaterialOverride = stripe, Position = new Vector3(0f, 0.31f, 0.1f) });
        rig.Turret.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.26f, 1.0f) }, MaterialOverride = steel, Position = new Vector3(0f, 0.3f, 0.85f) });
        rig.LensMat = Glowing(new Color(0.55f, 0.08f, 0.16f));
        rig.Lens = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 12, Rings = 6 }, MaterialOverride = rig.LensMat, Position = new Vector3(0f, 0.3f, 1.38f) };
        rig.Turret.AddChild(rig.Lens);
        rig.GlowMat = Glowing(new Color(1f, 0.3f, 0.4f, 0.4f));
        rig.Glow = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 16, Rings = 8 }, MaterialOverride = rig.GlowMat, Position = new Vector3(0f, 0.3f, 1.38f), Visible = false };
        rig.Turret.AddChild(rig.Glow);
        rig.Drop = FxMesh(new BoxMesh { Size = Vector3.One }, AttackMat(false));
        rig.Drop.Visible = false;
        rig.Root.AddChild(rig.Drop);
        rig.VentMat = Glowing(new Color(0.45f, 0.07f, 0.14f));
        rig.Vent = FxMesh(new TorusMesh { InnerRadius = CoreVentR - 0.12f, OuterRadius = CoreVentR + 0.12f, Rings = 48, RingSegments = 8 }, rig.VentMat);
        rig.Vent.Position = new Vector3(0f, 0.08f, 0f);
        rig.Root.AddChild(rig.Vent);
        _root.AddChild(rig.Root);
        return rig;
    }

    /// <summary>A Sentry pod: out of the core's hatch for the first 30% of the wind-up, then lobbed onto its ring.</summary>
    private void Pod(in TelegraphState t, float cx, float cy, float p)
    {
        if (!_pods.TryGetValue(t.Id, out MeshInstance3D? pod))
        {
            // Light shell with a glowing hostile band: it has to read against the dark floor from straight above.
            _podMat ??= new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.78f, 0.74f) };
            _podMesh ??= new CapsuleMesh { Radius = 0.42f, Height = 1.2f, RadialSegments = 12, Rings = 3 };
            pod = FxMesh(_podMesh, _podMat);
            pod.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.45f, Height = 0.16f, RadialSegments = 12 }, MaterialOverride = Glowing(HostileColor) });
            _root.AddChild(pod);
            _pods[t.Id] = pod;
        }
        float dx = t.X - cx, dy = t.Y - cy, dist = MathF.Sqrt(dx * dx + dy * dy);
        var dir = dist > 1e-3f ? new Vector2(dx / dist, dy / dist) : Vector2.Right;
        var hatch = new Vector3(cx + dir.X * 0.5f, CoreCrown, -(cy + dir.Y * 0.5f));
        const float launch = 0.3f;
        if (p < launch)
        {
            float r = p / launch;
            pod.Position = hatch + new Vector3(0f, -0.5f + 1.1f * r, 0f);
            pod.Rotation = Vector3.Zero;
            return;
        }
        float s = (p - launch) / (1f - launch), apex = 4f + 0.25f * dist;
        var start = hatch + new Vector3(0f, 0.6f, 0f);
        var end = new Vector3(t.X, 0.45f, -t.Y);
        pod.Position = start.Lerp(end, s) + new Vector3(0f, apex * 4f * s * (1f - s), 0f);
        pod.Rotation = new Vector3(0f, MathF.Atan2(dy, dx), (s - 0.5f) * 1.2f); // tumbles nose-over along its arc
    }

    /// <summary>A live-floor feed: a conduit from the core's rim to the band's nearest edge, the power front at <paramref name="p"/>.</summary>
    private void Feed(in TelegraphState t, float cx, float cy, float p, bool reduce)
    {
        // Nearest point of the band's centre line to the core, then back to its near edge.
        float ex = t.X + t.DirX * t.Length, ey = t.Y + t.DirY * t.Length;
        float vx = ex - t.X, vy = ey - t.Y, len2 = vx * vx + vy * vy;
        float u = len2 > 0f ? Math.Clamp(((cx - t.X) * vx + (cy - t.Y) * vy) / len2, 0f, 1f) : 0f;
        float nx = t.X + vx * u - cx, ny = t.Y + vy * u - cy, nd = MathF.Sqrt(nx * nx + ny * ny);
        if (nd < 1e-3f) return;
        nx /= nd; ny /= nd;
        float from = CoreVentR + 0.15f, to = MathF.Max(from + 0.5f, nd - t.Width * 0.5f);
        if (!_feeds.TryGetValue(t.Id, out var f))
        {
            var mat = new ShaderMaterial { Shader = _conduitShader ??= GD.Load<Shader>("res://shaders/conduit.gdshader"), RenderPriority = 9 };
            mat.SetShaderParameter("hostile", HostileColor);
            var node = FxMesh(new BoxMesh { Size = Vector3.One }, mat);
            var fwd = new Vector3(nx, 0f, -ny);
            float l = to - from;
            node.Transform = new Transform3D(new Basis(Vector3.Up.Cross(fwd).Normalized() * 0.32f, Vector3.Up * 0.04f, fwd * l),
                                             new Vector3(cx, 0.03f, -cy) + fwd * (from + l * 0.5f));
            mat.SetShaderParameter("length_m", l);
            _root.AddChild(node);
            f = (node, mat, cx + nx * (to + 0.4f), cy + ny * (to + 0.4f));
            _feeds[t.Id] = f;
        }
        f.Mat.SetShaderParameter("progress", p);
        f.Mat.SetShaderParameter("reduce_flash", reduce);
    }
}
