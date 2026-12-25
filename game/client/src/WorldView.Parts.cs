using System;
using System.Collections.Generic;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Multi-part model enemies whose parts move with sim state (M6 B3). The Warden Unit's mech motion
/// (<see cref="MechDef"/>): legs stride with its walk, the ram arm and baton arm pose for the attack it is telegraphing,
/// a jammed lean while its punish window is open. The Lockdown Core's iris
/// (<c>docs/art/asset-list.md</c> §2). Sealed: petals shut, lock lamps lit, core dark. Opening: petals swing out over
/// <see cref="IrisDef.OpenFrames"/> with a 2-frame white flash on the core. Open: petals splayed, core white-hot to
/// hostile red and pulsing 1 Hz. Last second of the window: petals creep in (the shell is the timer) and the core
/// flickers 4 Hz. Sealing: petals slam shut. Breather: petals pulse lighter grey. Boss phase 2+: one petal hangs
/// askew. Presentation only: it reads <see cref="EnemyState"/> and the wave's sync view, never writes the world.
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
        public float Phase, Walk;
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
    private SyncView? _sync;
    private readonly Dictionary<int, MechState> _mech = [];
    private readonly Dictionary<int, List<(TelegraphShape Shape, float Width, float T, bool Active, float DirX, float DirY, float Span)>> _enemyAttack = [];

    /// <summary>Per frame, before the enemies: the sync view and each enemy's current telegraph (wind-up progress 0-1,
    /// or active once it hits).</summary>
    private void PrepareParts(World w)
    {
        _sync = w.Wave?.Sync;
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
        p.Root.Transform = new Transform3D(new Basis(new Vector3(fz, 0f, -fx), Vector3.Up, new Vector3(fx, 0f, fz)).Scaled(new Vector3(sc, sc, sc)) * entry.Fix,
                                           new Vector3(cx, entry.YOffset, -cy));
        _modelHitOverlay ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 1f, 1f, 0.7f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        _breatherOverlay ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        bool flash = HitFlash(e.Id, e.SinceHit) > 0f && !e.Shelled; // sealed hits do nothing: no flash (asset-list §2)
        if (entry.Iris is IrisDef iris) Animate(p, iris, e);
        if (entry.Mech is MechDef mech) p.Root.Transform *= AnimateMech(p, mech, e, fx, fz);
        bool breather = e.BreatherTicks > 0;
        if (breather) _breatherOverlay.AlbedoColor = new Color(1f, 1f, 1f, 0.12f + 0.12f * MathF.Sin((float)_time * Mathf.Tau));
        foreach (MeshInstance3D m in p.Meshes)
        {
            m.MaterialOverlay = flash ? _modelHitOverlay : breather && m != p.Core ? _breatherOverlay : _modelHostileRim;
            SetStatusLook(m, e, _content.EnemyList[e.Def].Stats.Radius * 2.5f); // element status looks (M6 B5); parts: about the body height
        }
    }

    private PartsNode BuildParts(PackedScene scene, string id)
    {
        var root = (Node3D)scene.Instantiate();
        _root.AddChild(root);
        var p = new PartsNode { Root = root };
        foreach (Node n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is not MeshInstance3D mi || mi.Mesh == null) continue;
            mi.Mesh = Presentation.StyledPart(mi.Mesh, id);
            p.Meshes.Add(mi);
            string name = mi.Name.ToString();
            bool lamp = name.StartsWith("lamp_"), petal = name.StartsWith("petal_");
            if ((lamp || petal) && int.TryParse(name[(name.IndexOf('_') + 1)..], out int idx)) p.Hinged.Add((mi, mi.Basis, lamp, idx));
            if (name == "core") { p.Core = mi; p.CoreScale = mi.Scale; }
            p.Named[name] = (mi, mi.Transform);
        }
        return p;
    }

    private void Animate(PartsNode p, IrisDef iris, in EnemyState e)
    {
        if (!_iris.TryGetValue(e.Id, out IrisState? st)) _iris[e.Id] = st = new IrisState();
        float dt = (float)Math.Clamp(_time - (st.Seen > 0 ? st.Seen : _time), 0.0, 0.1);
        st.Seen = _time;
        bool open = !e.Shelled;
        if (open && st.WasShelled) st.OpenedAt = _time;
        st.WasShelled = e.Shelled;
        float target = 0f, rate;
        if (open)
        {
            float left = _sync is { CoreOpen: true } s ? s.OpenLeft : float.MaxValue;
            target = left <= 1f ? iris.Warn + (iris.Open - iris.Warn) * Math.Max(0f, left) : iris.Open;
            rate = iris.Open / (iris.OpenFrames / 60f);
            if (left <= 1f && st.Angle > target) st.Angle = target; // the creep follows the timer exactly
        }
        else rate = iris.Open / (iris.SealFrames / 60f);
        st.Angle = st.Angle < target ? Math.Min(target, st.Angle + rate * dt) : Math.Max(target, st.Angle - rate * dt);
        // Ease-out on the way open: the hinge angle follows a smoothstep of its linear progress.
        float shown = open ? iris.Open * Smooth(st.Angle / Math.Max(1f, iris.Open)) : st.Angle;
        if (open && _sync is { CoreOpen: true, OpenLeft: <= 1f }) shown = st.Angle;
        foreach ((Node3D node, Basis rest, bool lamp, int idx) in p.Hinged)
        {
            float deg = shown + (e.BossPhase >= 1 && idx == 0 ? iris.Skew : 0f);
            node.Basis = rest * new Basis(Vector3.Back, -Mathf.DegToRad(deg)); // tilt about the hinge (local -Z = out)
            if (lamp) node.Visible = e.Shelled; // lock lamps only while sealed
        }
        if (p.Core is MeshInstance3D core)
        {
            if (open)
            {
                _coreHot ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                bool opening = _time - st.OpenedAt < 2.0 / 60.0;
                bool warn = _sync is { CoreOpen: true, OpenLeft: <= 1f };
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

    /// <summary>The Warden's pose this frame; returns the whole body's lean and bob (applied under its placement).</summary>
    private Transform3D AnimateMech(PartsNode p, MechDef m, in EnemyState e, float fx, float fz)
    {
        if (!_mech.TryGetValue(e.Id, out MechState? st)) _mech[e.Id] = st = new MechState();
        float dt = (float)Math.Clamp(_time - (st.Seen > 0 ? st.Seen : _time), 0.0, 0.1);
        st.Seen = _time;
        float speed = MathF.Sqrt((e.X - e.PrevX) * (e.X - e.PrevX) + (e.Y - e.PrevY) * (e.Y - e.PrevY)) * SimConstants.TickRate;
        st.Walk += (Math.Clamp(speed / 2.5f, 0f, 1f) - st.Walk) * Math.Min(1f, dt * 8f); // ease into and out of the stride
        st.Phase += speed * dt / Math.Max(0.1f, m.StepLength) * Mathf.Pi;
        float swing = Mathf.DegToRad(m.Stride) * MathF.Sin(st.Phase) * st.Walk;
        float bob = m.Bob * MathF.Abs(MathF.Sin(st.Phase)) * st.Walk;
        float lean = 0f, ramZ = 0f, batonDeg = 0f, shudder = 0f, yaw = 0f;
        bool jammed = e.VulnTicks > 0 && e.VulnBonus > 0f;
        string? pose = null;
        (TelegraphShape Shape, float Width, float T, bool Active, float DirX, float DirY, float Span) atk = default;
        if (_enemyAttack.TryGetValue(e.Id, out var attacks) && attacks.Count > 0)
            foreach (MechPose rule in m.Poses)
            {
                foreach (var a in attacks)
                    if (a.Shape.ToString() == rule.Shape && a.Width >= rule.MinWidth && a.Width <= rule.MaxWidth) { pose = rule.Pose; atk = a; break; }
                if (pose != null) break;
            }
        switch (pose)
        {
            case "ram":
                ramZ = atk.Active ? m.RamThrust : -m.RamPull * Smooth(atk.T);
                lean = atk.Active ? 10f : -4f * atk.T;
                break;
            case "baton":
                batonDeg = atk.Active ? 0f : m.BatonRaise * Smooth(atk.T);
                break;
            case "beam":
                // Face the beam: the turn from the model's facing to the telegraph's direction (sim y up = world -z).
                yaw = MathF.Atan2(fz * atk.DirX + fx * atk.DirY, fx * atk.DirX - fz * atk.DirY) + Mathf.DegToRad(m.BeamYaw);
                batonDeg = 0f;
                break;
            case "overhead":
                batonDeg = atk.Active ? -10f : m.OverheadRaise * Smooth(atk.T);
                break;
        }
        if (jammed && pose == null)
        {
            lean = m.JamLean;
            ramZ = m.RamThrust;
            shudder = 1.5f * MathF.Sin((float)_time * 47f);
        }
        Set("leg_0", Basis.FromEuler(new Vector3(swing, 0f, 0f)), Vector3.Zero);
        Set("leg_1", Basis.FromEuler(new Vector3(-swing, 0f, 0f)), Vector3.Zero);
        Set("arm_ram", Basis.FromEuler(new Vector3(-swing * 0.5f, 0f, 0f)), new Vector3(0f, 0f, ramZ));
        Set("arm_baton", Basis.FromEuler(new Vector3(swing * 0.5f - Mathf.DegToRad(batonDeg), 0f, 0f)), Vector3.Zero);
        // Lean about the feet (+ = forward, toward the model's +Z) and the walk's bob.
        return new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromEuler(new Vector3(Mathf.DegToRad(lean + shudder), 0f, 0f)), new Vector3(0f, bob, 0f));

        void Set(string name, Basis turn, Vector3 shift)
        {
            if (!p.Named.TryGetValue(name, out var part)) return;
            part.Node.Transform = new Transform3D(part.RestXf.Basis * turn, part.RestXf.Origin + shift);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);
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
