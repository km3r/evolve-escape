using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// M6 B5 r4 (presentation only). Attack volumes (vfx-language.md §4 "with models"): an active line attack (beam, lunge,
/// charge) gets a solid hot bar of height over its true area; a slam strike gets a shock wall rising at its rim and grey
/// debris. The vent (asset-list §1): its grille glows toward white over the frames before a spawn (from the spawn markers
/// on it), flickers when damaged and stutters when critical (stage data), with a crack decal and smoke puffs.
/// </summary>
public sealed partial class WorldView
{
    private const float BarHeight = 0.4f; // ≤ 0.5 u (vfx-language.md §1)
    private readonly Dictionary<int, MeshInstance3D> _bars = [];
    private Shader? _attackShader;
    private ShaderMaterial? _barMat;

    private ShaderMaterial AttackMat(bool wall)
    {
        var m = new ShaderMaterial { Shader = _attackShader ??= GD.Load<Shader>("res://shaders/attack_volume.gdshader"), RenderPriority = 22 };
        m.SetShaderParameter("hostile", HostileColor);
        m.SetShaderParameter("wall", wall);
        return m;
    }

    private readonly HashSet<int> _lineLive = [];

    /// <summary>
    /// Every line telegraph past its impact (the hit is happening) in its enemy's attack look (F1): "bar" a hot bar over
    /// the true area, 0.4 u tall; "sweep" the bar plus the afterimage fan; "ram" only the plow on the body (its lane decal
    /// stays an indicator, trimmed to the path ahead of the body, in RenderTelegraphs).
    /// </summary>
    private void RenderAttackVolumes(World w)
    {
        _lineLive.Clear();
        ReadOnlySpan<EnemyState> enemies = w.Enemies;
        foreach (TelegraphState t in w.Telegraphs)
        {
            if (t.Shape != TelegraphShape.Line || w.Tick < t.ImpactTick) continue;
            string look = AttackLook(t, enemies, out int def);
            Vector3 body = new(t.X, 0f, -t.Y);
            float hitR = 0f;
            if (look == "ram")
            {
                foreach (EnemyState e in enemies) if (e.Id == t.EnemyId) { body = new Vector3(e.X, 0f, -e.Y); break; }
                hitR = (def >= 0 ? _content.EnemyList[def].Stats.Radius : 1f) + t.Width * 0.5f; // the passing body's hit radius
            }
            LineFx(t, look, body, hitR);
        }
        LineupAttackFx(); // review page "warden": synthetic attacks through the same path
        EndLineFx();
    }

    /// <summary>The attack look for a line telegraph from its enemy's presentation data (default "bar").</summary>
    /// <remarks>A beam the sim marks as a sweep (<see cref="TelegraphState.SweepTurn"/>) defaults to "sweep" (G3, G4: any
    /// sweeping beam shows its whole sweep and where it is going), unless its presentation data says otherwise.</remarks>
    private string AttackLook(in TelegraphState t, ReadOnlySpan<EnemyState> enemies, out int def)
    {
        def = -1;
        string fallback = t.Shape == TelegraphShape.Line && t.SweepTurn != 0f ? "sweep" : "bar";
        foreach (EnemyState e in enemies) if (e.Id == t.EnemyId) { def = e.Def; break; }
        if (def < 0 || Presentation.Entry(_content.EnemyList[def].Id)?.AttackLooks is not { } looks) return fallback;
        string shape = t.Shape.ToString();
        foreach (AttackLookDef l in looks)
            if (l.Shape == shape && t.Width >= l.MinWidth && t.Width <= l.MaxWidth) return l.Look;
        return fallback;
    }

    private sealed class SweepFx
    {
        public required MeshInstance3D Fan;
        public required ShaderMaterial Mat;
        public float Angle, Rate;
        public double Seen;
    }

    private sealed class RamFx
    {
        public required MeshInstance3D Plow;
        public required ShaderMaterial PlowMat;
        public double NextChip;
    }

    private readonly Dictionary<int, SweepFx> _sweeps = [];
    private readonly Dictionary<int, RamFx> _rams = [];
    private Shader? _trailShader;
    private ArrayMesh? _plowMesh;

    /// <summary>One active line attack this frame. <paramref name="body"/> = the attacker (ram), <paramref name="hitR"/> its hit radius.</summary>
    private void LineFx(in TelegraphState t, string look, Vector3 body, float hitR)
    {
        _lineLive.Add(t.Id);
        var fwd = new Vector3(t.DirX, 0f, -t.DirY);
        if (fwd.LengthSquared() < 1e-6f) fwd = Vector3.Forward;
        fwd = fwd.Normalized();
        Vector3 side = Vector3.Up.Cross(fwd).Normalized();
        if (look == "ram")
        {
            RamLook(t.Id, body, fwd, side, hitR);
            return;
        }
        _barMat ??= AttackMat(false);
        _barMat.SetShaderParameter("reduce_flash", A11y.FlashReduction);
        if (!_bars.TryGetValue(t.Id, out MeshInstance3D? bar))
        {
            bar = FxMesh(new BoxMesh { Size = Vector3.One }, _barMat);
            _root.AddChild(bar);
            _bars[t.Id] = bar;
        }
        Vector3 mid = new Vector3(t.X, BarHeight * 0.5f, -t.Y) + fwd * (t.Length * 0.5f);
        bar.Transform = new Transform3D(new Basis(side * t.Width, Vector3.Up * BarHeight, fwd * t.Length), mid);
        if (look == "sweep") SweepLook(t);
    }

    /// <summary>The fan behind a turning beam: the arc it crossed in the last ~0.18 s (its turn rate, smoothed).</summary>
    private void SweepLook(in TelegraphState t)
    {
        float angle = MathF.Atan2(t.DirY, t.DirX);
        if (!_sweeps.TryGetValue(t.Id, out SweepFx? s))
        {
            var mat = new ShaderMaterial { Shader = _trailShader ??= GD.Load<Shader>("res://shaders/attack_trail.gdshader"), RenderPriority = 21 };
            mat.SetShaderParameter("hostile", HostileColor);
            var fan = FxMesh(new PlaneMesh { Size = Vector2.One }, mat);
            _root.AddChild(fan);
            _sweeps[t.Id] = s = new SweepFx { Fan = fan, Mat = mat, Angle = angle, Seen = _time };
        }
        float dt = (float)(_time - s.Seen);
        if (dt > 1e-4f)
        {
            float da = Mathf.Wrap(angle - s.Angle, -MathF.PI, MathF.PI);
            s.Rate += (da / dt - s.Rate) * MathF.Min(1f, dt * 12f);
        }
        s.Angle = angle;
        s.Seen = _time;
        float trail = Math.Clamp(s.Rate * 0.18f, -1.2f, 1.2f);
        s.Fan.Position = new Vector3(t.X, 0.03f, -t.Y);
        s.Fan.Scale = new Vector3(t.Length * 2f, 1f, t.Length * 2f);
        s.Mat.SetShaderParameter("beam_angle", angle);
        s.Mat.SetShaderParameter("trail", trail);
        s.Mat.SetShaderParameter("radius", t.Length);
        // A sweep that says where it started and how far it turns (G3): the whole sweep, not just the recent wedge.
        s.Mat.SetShaderParameter("sweep_turn", t.SweepTurn);
        s.Mat.SetShaderParameter("sweep_from", t.SweepFrom);
        s.Fan.Visible = t.SweepTurn != 0f || MathF.Abs(trail) > 0.02f;
    }

    /// <summary>A charge: the plow arc ahead of the body at its hit radius, and chips scraping off its front.</summary>
    private void RamLook(int id, Vector3 body, Vector3 fwd, Vector3 side, float hitR)
    {
        if (!_rams.TryGetValue(id, out RamFx? r))
        {
            var plowMat = AttackMat(false);
            plowMat.SetShaderParameter("ram", true);
            var plow = FxMesh(_plowMesh ??= PlowMesh(), plowMat);
            _root.AddChild(plow);
            _rams[id] = r = new RamFx { Plow = plow, PlowMat = plowMat, NextChip = _time };
        }
        r.PlowMat.SetShaderParameter("reduce_flash", A11y.FlashReduction);
        const float plowH = 0.5f; // at most 0.5 u (vfx-language.md section 1)
        r.Plow.Transform = new Transform3D(new Basis(side * hitR, Vector3.Up * plowH, fwd * hitR), body);
        if (_time >= r.NextChip && !A11y.ReducedMotion)
        {
            r.NextChip = _time + 0.08;
            Vector3 p = body + fwd * hitR * 0.9f + side * hitR * (Hash01((int)(_time * 60.0) + id) - 0.5f) * 1.4f;
            AddChips(p.X, -p.Z, 2, (int)(_time * 997.0) + id);
        }
    }

    /// <summary>Drops the effects of line attacks that ended: bars and plows go, fans fade out over 0.2 s.</summary>
    private void EndLineFx()
    {
        foreach (int id in new List<int>(_bars.Keys))
        {
            if (_lineLive.Contains(id)) continue;
            _bars[id].QueueFree();
            _bars.Remove(id);
        }
        foreach (int id in new List<int>(_sweeps.Keys))
        {
            if (_lineLive.Contains(id)) continue;
            SweepFx s = _sweeps[id];
            _sweeps.Remove(id);
            s.Fan.GetParent()?.RemoveChild(s.Fan);
            AddFx(s.Fan, 0.2, (_, k) => s.Mat.SetShaderParameter("fade", k));
        }
        foreach (int id in new List<int>(_rams.Keys))
        {
            if (_lineLive.Contains(id)) continue;
            _rams[id].Plow.QueueFree();
            _rams.Remove(id);
        }
    }

    /// <summary>The plow: an open arc band of radius 1 (1.3 at the top) spanning +-75 degrees ahead (+Z), 0 to 1 tall, UV.x along the arc, UV.y up.</summary>
    private static ArrayMesh PlowMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int n = 24;
        float span = Mathf.DegToRad(75f);
        for (int i = 0; i < n; i++)
        {
            float a0 = -span + 2f * span * i / n, a1 = -span + 2f * span * (i + 1) / n;
            var p0 = new Vector3(MathF.Sin(a0), 0f, MathF.Cos(a0));
            var p1 = new Vector3(MathF.Sin(a1), 0f, MathF.Cos(a1));
            float u0 = i / (float)n, u1 = (i + 1) / (float)n;
            V(p0, u0, 0f); V(p1, u1, 0f); V(p1, u1, 1f);
            V(p0, u0, 0f); V(p1, u1, 1f); V(p0, u0, 1f);
        }
        return st.Commit();

        void V(Vector3 p, float u, float v)
        {
            st.SetUV(new Vector2(u, v));
            st.SetNormal(p);
            st.AddVertex(p * (1f + 0.3f * v) + Vector3.Up * v); // flares outward toward the top: a bow wave, seen from above
        }
    }

    /// <summary>A slam's strike: a shock wall rising 0 → 0.5 u at the rim and fading over 10 frames, and 6 grey chips.</summary>
    private void ShockWall(in TelegraphState t)
    {
        var mat = AttackMat(true);
        mat.SetShaderParameter("reduce_flash", A11y.FlashReduction);
        var wall = FxMesh(new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = 32, Rings = 1, CapTop = false, CapBottom = false }, mat);
        float r = t.Length;
        wall.Position = new Vector3(t.X, 0f, -t.Y);
        AddFx(wall, 10.0 / 60.0, (_, k) =>
        {
            float h = 0.5f * MathF.Min(1f, k * 2.5f);
            wall.Scale = new Vector3(r * (1f + 0.06f * k), MathF.Max(0.01f, h), r * (1f + 0.06f * k));
            wall.Position = new Vector3(wall.Position.X, h * 0.5f, wall.Position.Z);
            mat.SetShaderParameter("fade", k * k);
        });
        AddChips(t.X, t.Y, 6, t.Id * 17);
    }

    // ---- The vent (asset-list §1) ----

    private readonly Dictionary<MeshInstance3D, (Mesh Mesh, int Surface, StandardMaterial3D Mat, Color Emission, Color Albedo)> _glowMats = [];
    private readonly Dictionary<int, (MeshInstance3D Decal, ShaderMaterial Mat, float Radius)> _ventCracks = [];
    private readonly Dictionary<int, double> _nextSmoke = [];
    private readonly HashSet<int> _ventSeen = [];

    /// <summary>The vent's per-frame look: grille glow (spawn charge, stage flicker or stutter), crack decal, smoke.</summary>
    private void VentFx(MeshInstance3D m, in EnemyState e, PresentationEntry entry, World w)
    {
        _ventSeen.Add(e.Id);
        float frac = e.MaxHp > 0f ? e.Hp / e.MaxHp : 1f;
        StageDef? stage = null;
        foreach (StageDef st in entry.Stages!) if (frac < st.Below) stage = st;

        // Spawn charge: a spawn marker on the vent counting down its last ChargeFrames.
        float charge = 0f;
        if (entry.SpawnCharge > 0)
            foreach (SpawnMarker s in w.SpawnMarkers)
            {
                float dx = s.X - e.X, dy = s.Y - e.Y;
                if (dx * dx + dy * dy > 2.25f) continue;
                charge = MathF.Max(charge, 1f - Math.Clamp((s.SpawnTick - w.Tick) / (float)entry.SpawnCharge, 0f, 1f));
            }

        VentLook(m, e.Id, e.X, e.Y, stage, charge);
    }

    /// <summary>The vent's look for a stage and charge (also used by the review lineup): glow, crack decal, smoke.</summary>
    private void VentLook(MeshInstance3D m, int id, float x, float y, StageDef? stage, float charge)
    {
        // Stage glow: "flicker" ~6 Hz uneven, "stutter" drops out for 3 frames every ~0.5 s. Flash reduction: no drop below 75%.
        float g = 1f, t = (float)_time;
        if (stage?.Glow == "flicker") g = Hash01((int)(t * 6f) + id * 13) < 0.35f ? 0.3f : 1f;
        else if (stage?.Glow == "stutter") g = (t + id * 0.17f) % 0.5f < 3f / 60f ? 0.05f : 1f;
        if (A11y.FlashReduction) g = MathF.Max(g, 0.75f);
        SetGlow(m, g, charge);

        // Crack decal (ground layer, dark lines, no red) at the stage's radius.
        float crack = stage?.Crack ?? 0f;
        if (crack > 0f)
        {
            if (!_ventCracks.TryGetValue(id, out var c) || MathF.Abs(c.Radius - crack) > 0.01f)
            {
                if (c.Decal != null) c.Decal.QueueFree();
                var mat = new ShaderMaterial { Shader = _crack ??= GD.Load<Shader>("res://shaders/reaction_crack.gdshader"), RenderPriority = -2 };
                mat.SetShaderParameter("hot", new Color(0.13f, 0.14f, 0.16f));
                mat.SetShaderParameter("cold", new Color(0.2f, 0.21f, 0.23f));
                mat.SetShaderParameter("seed", (float)(Math.Abs(id) % 97));
                mat.SetShaderParameter("t", 0.55f); // fully cracked, cooled, not yet fading
                var decal = FxMesh(new QuadMesh { Size = new Vector2(crack * 2f, crack * 2f) }, mat);
                decal.RotationDegrees = new Vector3(-90f, 0f, 0f);
                decal.Position = new Vector3(x, 0.015f, -y);
                _root.AddChild(decal);
                _ventCracks[id] = (decal, mat, crack);
            }
            _ventCracks[id].Decal.Position = new Vector3(x, 0.015f, -y);
        }

        // Smoke puffs while the stage asks for them.
        if (stage?.SmokeEvery > 0f)
        {
            if (!_nextSmoke.TryGetValue(id, out double next)) _nextSmoke[id] = next = _time + stage.SmokeEvery * 0.5;
            if (_time >= next)
            {
                AddSmoke(x, y);
                _nextSmoke[id] = _time + stage.SmokeEvery;
            }
        }
    }

    /// <summary>Drop the vent effects of vents that are gone (the shut remnant takes over).</summary>
    private void EndVentFrame()
    {
        foreach (int id in new List<int>(_ventCracks.Keys))
            if (id >= 0 && !_ventSeen.Contains(id)) { _ventCracks[id].Decal.QueueFree(); _ventCracks.Remove(id); _nextSmoke.Remove(id); }
        _ventSeen.Clear();
    }

    /// <summary>
    /// The model's emissive surface (its hostile glow, kept apart by the flat-colour merge) on its own material per node,
    /// so one vent can flicker or charge without touching the others.
    /// </summary>
    private void SetGlow(MeshInstance3D m, float level, float charge)
    {
        if (m.Mesh is not Mesh mesh) return;
        if (!_glowMats.TryGetValue(m, out var g) || g.Mesh != mesh)
        {
            if (g.Mat != null) m.SetSurfaceOverrideMaterial(g.Surface, null);
            int surf = -1;
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (mesh.SurfaceGetMaterial(i) is BaseMaterial3D b && b.EmissionEnabled) { surf = i; break; }
            if (surf < 0) { _glowMats.Remove(m); return; }
            var src = (StandardMaterial3D)mesh.SurfaceGetMaterial(surf);
            var mat = (StandardMaterial3D)src.Duplicate();
            m.SetSurfaceOverrideMaterial(surf, mat);
            _glowMats[m] = g = (mesh, surf, mat, src.Emission, src.AlbedoColor);
        }
        g.Mat.Emission = g.Emission.Lerp(Colors.White, charge) * level;
        g.Mat.EmissionEnergyMultiplier = 1f + 1.5f * charge;
        g.Mat.AlbedoColor = (g.Albedo.Lerp(Colors.White, charge) * (0.35f + 0.65f * level)) with { A = 1f };
    }

    private void AddSmoke(float x, float y)
    {
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.33f, 0.36f, 0.55f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        var puff = FxMesh(new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 10, Rings = 5 }, mat);
        var start = new Vector3(x, 0.35f, -y);
        puff.Position = start;
        AddFx(puff, 0.9, (_, t) =>
        {
            float s = 0.6f + 1.4f * t;
            puff.Scale = new Vector3(s, s * 0.8f, s);
            puff.Position = start + new Vector3(0.2f * t, 1.1f * t, 0f);
            mat.AlbedoColor = mat.AlbedoColor with { A = 0.55f * (1f - t) };
        });
    }

    private static float Hash01(int n)
    {
        unchecked
        {
            uint h = (uint)n * 2654435761u;
            h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }
    }
}
