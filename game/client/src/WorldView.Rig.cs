using System;
using System.Collections.Generic;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The part rig (ADR-0004 §6, N1 Issue 9; was the per-boss iris and mech code, M6 B3): multi-part model enemies whose
/// nodes the presentation record's <see cref="RigDef"/> drives, one driver kind per <c>rig-driver/…</c> ID (see
/// <see cref="RigDriverDef"/>). Drivers read the boss's channels (<see cref="World.BossChannel"/>), its telegraphs and its
/// walk. The Lockdown Core's iris is <c>rig-driver/hinge</c> (asset-list §2: sealed, opening with a 2-frame white flash,
/// open and pulsing 1 Hz, the last-second creep and 4 Hz flicker, the slam, one petal askew from phase 2); the Warden's
/// legs and arms are <c>rig-driver/gait</c> + <c>rig-driver/poses</c> (the jammed lean from <c>channel/jammed</c>). Breather:
/// parts pulse lighter grey. Presentation only: it never writes the world.
/// </summary>
public sealed partial class WorldView
{
    private sealed class PartsNode
    {
        public required Node3D Root;
        public readonly List<MeshInstance3D> Meshes = [];
        public readonly List<(Node3D Node, Basis RestBasis, bool Lamp, int Index)> Hinged = [];
        public MeshInstance3D? Core;
        public Vector3 CoreScale = Vector3.One;
        public readonly Dictionary<string, (Node3D Node, Transform3D RestXf)> Named = [];
    }

    private sealed class MechState
    {
        public float Phase, Walk, Swing, Docked, DockX, DockY = 1f;
        // rig-driver/limb: how far up it is (0 = over the side), the way it faces, and its last big blow.
        public float Rise, Yaw = float.NaN, BlowX, BlowY;
        public double BlowAt = -99;
        public double Seen;
    }

    private sealed class IrisState
    {
        public float Angle;
        public bool WasShelled = true;
        public double OpenedAt = -1;
        public double Seen;
    }

    private readonly Dictionary<int, List<PartsNode>> _partsEnemies = [];
    private readonly Dictionary<List<PartsNode>, int> _partsUsed = [];
    private readonly Dictionary<int, IrisState> _iris = [];
    private readonly Dictionary<int, MechState> _mech = [];
    private readonly Dictionary<int, List<(TelegraphShape Shape, float Width, float T, bool Active, float DirX, float DirY, float Span)>> _enemyAttack = [];

    /// <summary>Per frame, before the enemies: the sync view and each enemy's current telegraph (wind-up progress 0-1,
    /// or active once it hits).</summary>
    private void PrepareParts(World w)
    {
        foreach (var list in _enemyAttack.Values) list.Clear();
        foreach (TelegraphState t in w.Telegraphs)
        {
            if (t.EnemyId < 0) continue;
            if (!_enemyAttack.TryGetValue(t.EnemyId, out var list)) _enemyAttack[t.EnemyId] = list = [];
            float span = Math.Max(1, t.ImpactTick - t.StartTick);
            list.Add((t.Shape, t.Width, Math.Clamp((w.Tick - t.StartTick) / span, 0f, 1f), w.Tick >= t.ImpactTick, t.DirX, t.DirY, span / SimConstants.TickRate));
        }
    }
    private StandardMaterial3D? _coreHot, _breatherOverlay;
    private double _irisLast;

    private void PlacePartsEnemy(in EnemyState e, PackedScene scene, float cx, float cy, float fx, float fz, float sc)
    {
        string id = _content.EnemyList[e.Def].Id;
        PresentationEntry entry = Presentation.Entry(id)!;
        if (!_partsEnemies.TryGetValue(e.Def, out List<PartsNode>? pool)) _partsEnemies[e.Def] = pool = [];
        int used = _partsUsed.GetValueOrDefault(pool);
        if (used == pool.Count) pool.Add(BuildParts(scene, id));
        PartsNode p = pool[used];
        _partsUsed[pool] = used + 1;
        p.Root.Visible = true;
        p.Root.Transform = new Transform3D(new Basis(new Vector3(fz, 0f, -fx), Vector3.Up, new Vector3(fx, 0f, fz)).Scaled(new Vector3(sc, sc, sc)) * entry.Fix(),
                                           new Vector3(cx, entry.YOffset, -cy));
        _modelHitOverlay ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 1f, 1f, 0.7f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        _breatherOverlay ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        bool flash = HitFlash(e.Id, e.SinceHit) > 0f && !World.ShellShut(e); // sealed hits do nothing: no flash (asset-list §2)
        MechState? walk = null;
        float hitFlash = 0.7f; // a body that fills the screen's middle flashes softer (Specimen Zero), or four players' hits strobe
        foreach (RigDriverDef d in entry.Rig?.Drivers ?? [])
        {
            hitFlash = d.P("hitFlash", hitFlash);
            switch (d.Use)
            {
                case "rig-driver/hinge": Hinge(p, d, e); break;
                case "rig-driver/gait": p.Root.Transform *= RigGait(p, d, e, out walk); break;
                case "rig-driver/poses": p.Root.Transform *= Poses(p, d, e, fx, fz, walk); break;
                case "rig-driver/limb": Limb(p, d, e, cx, cy, sc * entry.Scale); break;
                case "rig-driver/dock": p.Root.Transform *= Dock(p, d, e, fx, fz); break;
            }
        }
        Material hit = _modelHitOverlay;
        if (hitFlash < 0.7f)
        {
            _softHitOverlay ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            _softHitOverlay.AlbedoColor = new Color(1f, 1f, 1f, A11y.FlashReduction ? MathF.Min(0.12f, hitFlash) : hitFlash);
            hit = _softHitOverlay;
        }
        bool breather = e.BreatherTicks > 0;
        if (breather) _breatherOverlay.AlbedoColor = new Color(1f, 1f, 1f, 0.12f + 0.12f * MathF.Sin((float)_time * Mathf.Tau));
        Material rim = LinkOverlay(e) ?? _modelHostileRim;
        foreach (MeshInstance3D m in p.Meshes)
        {
            m.MaterialOverlay = flash ? hit : breather && m != p.Core ? _breatherOverlay : rim;
            SetStatusLook(m, e, _content.EnemyList[e.Def].Stats.Radius * 2.5f); // element status looks (M6 B5); parts: about the body height
        }
    }

    private StandardMaterial3D? _softHitOverlay;

    private static bool Glob(string[] patterns, string name)
    {
        foreach (string g in patterns)
            if (g.EndsWith('*') ? name.StartsWith(g[..^1], StringComparison.Ordinal) : name == g) return true;
        return false;
    }

    private float Channel(in EnemyState e, string? id) => id != null && _renderWorld != null ? _renderWorld.BossChannel(e.Id, id) : 0f;

    private PartsNode BuildParts(PackedScene scene, string id)
    {
        RigDriverDef? hinge = Presentation.Entry(id)?.Rig?.Drivers.Find(d => d.Use == "rig-driver/hinge");
        var root = (Node3D)scene.Instantiate();
        _root.AddChild(root);
        var p = new PartsNode { Root = root };
        foreach (Node n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is not MeshInstance3D mi || mi.Mesh == null) continue;
            mi.Mesh = Presentation.StyledPart(mi.Mesh, id);
            p.Meshes.Add(mi);
            string name = mi.Name.ToString();
            bool lamp = hinge != null && Glob(hinge.Lamps, name), petal = hinge != null && Glob(hinge.Nodes, name);
            if ((lamp || petal) && int.TryParse(name[(name.LastIndexOf('_') + 1)..], out int idx)) p.Hinged.Add((mi, mi.Basis, lamp, idx));
            if (hinge?.Core == name) { p.Core = mi; p.CoreScale = mi.Scale; }
            p.Named[name] = (mi, mi.Transform);
        }
        return p;
    }

    /// <summary><c>rig-driver/hinge</c>: shut while the <c>from</c> channel is set, open otherwise; the creep follows <c>timer</c>.</summary>
    private void Hinge(PartsNode p, RigDriverDef d, in EnemyState e)
    {
        if (!_iris.TryGetValue(e.Id, out IrisState? st)) _iris[e.Id] = st = new IrisState();
        float dt = (float)Math.Clamp(_time - (st.Seen > 0 ? st.Seen : _time), 0.0, 0.1);
        st.Seen = _time;
        float openDeg = d.P("open", 50f), warnDeg = d.P("warn", 35f);
        bool shut = Channel(e, d.From) > 0f;
        bool open = !shut;
        if (open && st.WasShelled) st.OpenedAt = _time;
        st.WasShelled = shut;
        float left = open && d.Timer != null ? Channel(e, d.Timer) : float.MaxValue; // seconds left in the window
        float target = 0f, rate;
        if (open)
        {
            target = left <= 1f ? warnDeg + (openDeg - warnDeg) * Math.Max(0f, left) : openDeg;
            rate = openDeg / (d.P("openFrames", 12f) / 60f);
            if (left <= 1f && st.Angle > target) st.Angle = target; // the creep follows the timer exactly
        }
        else rate = openDeg / (d.P("sealFrames", 6f) / 60f);
        st.Angle = st.Angle < target ? Math.Min(target, st.Angle + rate * dt) : Math.Max(target, st.Angle - rate * dt);
        // Ease-out on the way open: the hinge angle follows a smoothstep of its linear progress.
        float shown = open ? openDeg * Smooth(st.Angle / Math.Max(1f, openDeg)) : st.Angle;
        if (open && left <= 1f) shown = st.Angle;
        bool damaged = Channel(e, "channel/phase") >= 1f;
        foreach ((Node3D node, Basis rest, bool lamp, int idx) in p.Hinged)
        {
            float deg = shown + (damaged && idx == 0 ? d.P("skew", 8f) : 0f);
            node.Basis = rest * new Basis(Vector3.Back, -Mathf.DegToRad(deg)); // tilt about the hinge (local -Z = out)
            if (lamp) node.Visible = shut; // lock lamps only while sealed
        }
        if (p.Core is MeshInstance3D core)
        {
            if (open)
            {
                _coreHot ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                bool opening = _time - st.OpenedAt < 2.0 / 60.0;
                bool warn = left <= 1f;
                float pulse = 0.5f + 0.5f * MathF.Sin((float)_time * Mathf.Tau);
                Color hot = HostileColor.Lerp(new Color(1f, 0.95f, 0.9f), 0.35f + 0.2f * pulse);
                if (warn) hot = MathF.Sin((float)_time * Mathf.Tau * 4f) > 0f ? new Color(1f, 0.97f, 0.95f) : HostileColor;
                _coreHot.AlbedoColor = opening ? Colors.White : hot;
                core.MaterialOverride = _coreHot;
                core.Scale = p.CoreScale * (1f + 0.05f * pulse);
            }
            else
            {
                core.MaterialOverride = null; // the model's dark core
                core.Scale = p.CoreScale;
            }
        }

        static float Smooth(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return 1f - (1f - t) * (1f - t);
        }
    }

    /// <summary><c>rig-driver/gait</c>: the legs stride with the walk and the arms counter-swing; returns the body's bob.</summary>
    private Transform3D RigGait(PartsNode p, RigDriverDef d, in EnemyState e, out MechState st)
    {
        if (!_mech.TryGetValue(e.Id, out MechState? s)) _mech[e.Id] = s = new MechState();
        st = s;
        float dt = (float)Math.Clamp(_time - (st.Seen > 0 ? st.Seen : _time), 0.0, 0.1);
        st.Seen = _time;
        float speed = MathF.Sqrt((e.X - e.PrevX) * (e.X - e.PrevX) + (e.Y - e.PrevY) * (e.Y - e.PrevY)) * SimConstants.TickRate;
        st.Walk += (Math.Clamp(speed / 2.5f, 0f, 1f) - st.Walk) * Math.Min(1f, dt * 8f); // ease into and out of the stride
        st.Phase += speed * dt / Math.Max(0.1f, d.P("stepLength", 1.6f)) * Mathf.Pi;
        float swing = Mathf.DegToRad(d.P("stride", 22f)) * MathF.Sin(st.Phase) * st.Walk;
        float bob = d.P("bob", 0.06f) * MathF.Abs(MathF.Sin(st.Phase)) * st.Walk;
        if (d.Nodes.Length > 0) SetPart(p, d.Nodes[0], Basis.FromEuler(new Vector3(swing, 0f, 0f)), Vector3.Zero);
        if (d.Nodes.Length > 1) SetPart(p, d.Nodes[1], Basis.FromEuler(new Vector3(-swing, 0f, 0f)), Vector3.Zero);
        st.Swing = swing;
        return new Transform3D(Basis.Identity, new Vector3(0f, bob, 0f));
    }

    /// <summary>
    /// <c>rig-driver/poses</c>: the arms [ram, baton] pose for the first rule whose telegraph this enemy shows; the body leans
    /// while the <c>from</c> channel is set (the jammed lean). Returns the body's lean and turn.
    /// </summary>
    private Transform3D Poses(PartsNode p, RigDriverDef d, in EnemyState e, float fx, float fz, MechState? walk)
    {
        float swing = walk?.Swing ?? 0f;
        float lean = 0f, ramZ = 0f, batonDeg = 0f, shudder = 0f, yaw = 0f, rise = 0f;
        bool jammed = Channel(e, d.From) > 0f;
        string? pose = null;
        (TelegraphShape Shape, float Width, float T, bool Active, float DirX, float DirY, float Span) atk = default;
        if (_enemyAttack.TryGetValue(e.Id, out var attacks) && attacks.Count > 0)
            foreach (RigPose rule in d.Poses)
            {
                foreach (var a in attacks)
                    if (a.Shape.ToString() == rule.Shape && a.Width >= rule.MinWidth && a.Width <= rule.MaxWidth) { pose = rule.Pose; atk = a; break; }
                if (pose != null) break;
            }
        switch (pose)
        {
            case "ram":
                ramZ = atk.Active ? d.P("ramThrust", 0.6f) : -d.P("ramPull", 0.45f) * Smooth(atk.T);
                lean = atk.Active ? 10f : -4f * atk.T;
                break;
            case "baton":
                batonDeg = atk.Active ? 0f : d.P("batonRaise", 30f) * Smooth(atk.T);
                break;
            case "beam":
                // Face the beam: the turn from the model's facing to the telegraph's direction (sim y up = world -z).
                yaw = MathF.Atan2(fz * atk.DirX + fx * atk.DirY, fx * atk.DirX - fz * atk.DirY) + Mathf.DegToRad(d.P("beamYaw", 0f));
                batonDeg = 0f;
                break;
            case "rear": // both arms up, leaning back off the ground, then down hard (Specimen Zero's stomp)
                batonDeg = atk.Active ? -12f : d.P("overheadRaise", 95f) * Smooth(atk.T);
                ramZ = atk.Active ? d.P("ramThrust", 0.6f) : 0f;
                lean = atk.Active ? 9f : -d.P("rearLean", 12f) * Smooth(atk.T);
                rise = atk.Active ? 0f : d.P("rearLift", 0.4f) * Smooth(atk.T);
                break;
            case "overhead":
                batonDeg = atk.Active ? -10f : d.P("overheadRaise", 95f) * Smooth(atk.T);
                break;
        }
        if (jammed && pose == null)
        {
            lean = d.P("jamLean", 14f);
            ramZ = d.P("ramThrust", 0.6f);
            shudder = 1.5f * MathF.Sin((float)_time * 47f);
        }
        if (d.Arms.Length > 0) SetPart(p, d.Arms[0], Basis.FromEuler(new Vector3(-swing * 0.5f, 0f, 0f)), new Vector3(0f, 0f, ramZ));
        if (d.Arms.Length > 1) SetPart(p, d.Arms[1], Basis.FromEuler(new Vector3(swing * 0.5f - Mathf.DegToRad(batonDeg), 0f, 0f)), Vector3.Zero);
        // Lean about the feet (+ = forward, toward the model's +Z).
        return new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromEuler(new Vector3(Mathf.DegToRad(lean + shudder), 0f, 0f)), new Vector3(0f, rise, 0f));

        static float Smooth(float t) => t * t * (3f - 2f * t);
    }

    /// <summary>
    /// <c>rig-driver/dock</c>: while the <c>from</c> channel (0-1, how far it has wound up) is set, the body turns to the engine beside
    /// it, sinks onto it, throws its first arm round it and trembles harder and harder; the <c>timer</c> channel (0-1, how close it is
    /// to falling off) tips it back. <c>nodes</c> are parts it only has from boss phase <c>wearFrom</c> on (an engine on its back).
    /// List it after <c>rig-driver/poses</c>: it has the last word on the arms while it sits.
    /// </summary>
    private Transform3D Dock(PartsNode p, RigDriverDef d, in EnemyState e, float fx, float fz)
    {
        bool worn = Channel(e, "channel/phase") >= d.P("wearFrom", 2f);
        foreach (string n in d.Nodes) if (p.Named.TryGetValue(n, out var part)) part.Node.Visible = worn;
        float winding = Channel(e, d.From), loose = Channel(e, d.Timer);
        if (!_mech.TryGetValue(e.Id, out MechState? st)) return Transform3D.Identity;
        st.Docked = Math.Clamp(st.Docked + (winding > 0f ? 0.09f : -0.14f), 0f, 1f);
        if (st.Docked <= 0f) return Transform3D.Identity;
        float s = st.Docked * st.Docked * (3f - 2f * st.Docked), t = (float)_time;
        if (winding > 0f)
        {
            float best = float.MaxValue;
            foreach (EngineView v in _engines)
            {
                float dx = v.At.X - e.X, dy = v.At.Y - e.Y, dd = dx * dx + dy * dy;
                if (dd < best) (best, st.DockX, st.DockY) = (dd, dx / MathF.Sqrt(dd + 1e-6f), dy / MathF.Sqrt(dd + 1e-6f));
            }
        }
        float yaw = MathF.Atan2(fz * st.DockX + fx * st.DockY, fx * st.DockX - fz * st.DockY);
        float tremble = A11y.ReducedMotion ? 0f : (0.5f + 3f * winding * winding) * MathF.Sin(t * 53f);
        if (d.Arms.Length > 0) SetPart(p, d.Arms[0], Basis.FromEuler(new Vector3(Mathf.DegToRad(d.P("reach", 32f)) * s, 0f, 0f)), Vector3.Zero);
        float lean = (d.P("lean", 10f) - d.P("tip", 26f) * loose) * s + tremble * s;
        return new Transform3D(new Basis(Vector3.Up, yaw * s) * Basis.FromEuler(new Vector3(Mathf.DegToRad(lean), 0f, Mathf.DegToRad(tremble * 0.5f) * s)), new Vector3(0f, d.P("rise", 0.25f) * s, 0f));
    }

    private static void SetPart(PartsNode p, string name, Basis turn, Vector3 shift)
    {
        if (!p.Named.TryGetValue(name, out var part)) return;
        part.Node.Transform = new Transform3D(part.RestXf.Basis * turn, part.RestXf.Origin + shift);
    }

    /// <summary>Hides unused part models and forgets iris state for enemies no longer seen.</summary>
    private void EndPartsFrame()
    {
        foreach (List<PartsNode> pool in _partsEnemies.Values)
            for (int k = _partsUsed.GetValueOrDefault(pool); k < pool.Count; k++) pool[k].Root.Visible = false;
        _partsUsed.Clear();
        if (_time - _irisLast > 5.0)
        {
            _irisLast = _time;
            var stale = new List<int>();
            foreach ((int id, IrisState st) in _iris) if (_time - st.Seen > 5.0) stale.Add(id);
            foreach (int id in stale) _iris.Remove(id);
            stale.Clear();
            foreach ((int id, MechState st) in _mech) if (_time - st.Seen > 5.0) stale.Add(id);
            foreach (int id in stale) _mech.Remove(id);
        }
    }
}
