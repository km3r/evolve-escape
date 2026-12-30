using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Biome 2 enemy looks: the dirt trail over a tunnelling Burrower, the Mender's cord (dotted while it charges, solid with
/// beads running toward the healed enemy), and motes on anything that is healing. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    /// <summary>Healing on the enemies' side: cream, so it is never hostile red and never the players' white heal cross.</summary>
    private static readonly Color CordColor = new(1f, 0.9f, 0.62f);
    private const float ClodEvery = 0.32f, ClodLife = 1.4f;

    private readonly Dictionary<int, (float X, float Y)> _trailAt = [];
    private readonly List<(float X, float Y, double Born, float Spin)> _clods = [];
    private readonly List<MeshInstance3D> _clodNodes = [], _trailHeads = [], _cords = [], _beads = [], _motes = [];
    private readonly Mesh _clodMesh = new BoxMesh { Size = new Vector3(0.42f, 0.3f, 0.34f) };
    private readonly Mesh _cordMesh = new BoxMesh { Size = Vector3.One };
    private readonly Mesh _beadMesh = new SphereMesh { Radius = 0.17f, Height = 0.34f, RadialSegments = 8, Rings = 4 };
    private readonly Mesh _moteMesh = new BoxMesh { Size = new Vector3(0.3f, 0.09f, 0.09f) };
    private StandardMaterial3D? _clodMat, _trailMat, _cordMat, _cordDim, _ropeMat, _rootMat, _cableMat, _cableDim;
    private readonly List<MeshInstance3D> _rootTips = [], _ropes = [], _leashDots = [], _cables = [], _cableHooks = [];
    private readonly Dictionary<int, Evolve.Core.Enemies.SnareParams?> _snares = [];
    private readonly StandardMaterial3D?[] _playerDots = new StandardMaterial3D?[SimConstants.MaxPlayers];

    /// <summary>The snare attack of an enemy type, or null.</summary>
    private Evolve.Core.Enemies.SnareParams? Snare(int def)
    {
        if (_snares.TryGetValue(def, out var s)) return s;
        foreach (var b in _content.EnemyBehaviours(def)) if (b.Params is Evolve.Core.Enemies.SnareParams p) return _snares[def] = p;
        return _snares[def] = null;
    }

    private StandardMaterial3D PlayerDot(int p) =>
        _playerDots[p] ??= new StandardMaterial3D { AlbedoColor = PlayerColors[p], ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true };

    private MeshInstance3D FromPool(List<MeshInstance3D> pool, int i, Mesh mesh, Material material, bool repaint = false)
    {
        while (pool.Count <= i)
        {
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _root.AddChild(node);
            pool.Add(node);
        }
        pool[i].Visible = true;
        if (repaint) pool[i].MaterialOverride = material;
        return pool[i];
    }

    private static void HideFrom(List<MeshInstance3D> pool, int from)
    {
        for (int i = from; i < pool.Count; i++) pool[i].Visible = false;
    }

    private void RenderOvergrown(World w, float a)
    {
        static StandardMaterial3D Flat(Color c) => new() { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true };
        _clodMat ??= new StandardMaterial3D { AlbedoColor = new Color("6A4A35"), Roughness = 1f };
        _trailMat ??= Flat(HostileColor);
        _cordMat ??= Flat(CordColor);
        _cordDim ??= Flat(CordColor.Darkened(0.45f));

        _cableMat ??= Flat(new Color("D9D6CB"));
        _cableDim ??= Flat(new Color("8E8C86"));
        _rootMat ??= Flat(new Color("9C8FA8")); // dull, not hostile red: where it can reach, not where it hurts
        _ropeMat ??= new StandardMaterial3D { AlbedoColor = new Color("4A3F58"), Roughness = 1f };
        int heads = 0, cords = 0, beads = 0, motes = 0, tips = 0, ropes = 0, dots = 0, cables = 0, hooks = 0;
        foreach (EnemyState e in w.Enemies)
        {
            float x = Lerp(e.PrevX, e.X, a), y = Lerp(e.PrevY, e.Y, a);
            if (e.Under && !w.InBossGroup(e.Id))
            {
                if (!_trailAt.TryGetValue(e.Id, out var at) || (at.X - x) * (at.X - x) + (at.Y - y) * (at.Y - y) > ClodEvery * ClodEvery)
                {
                    float side = ((e.Id + _clods.Count) & 1) == 0 ? 0.16f : -0.16f;
                    _clods.Add((x + side, y - side * 0.5f, _time, (e.Id * 37 + _clods.Count * 53) % 360));
                    _trailAt[e.Id] = (x, y);
                }
                MeshInstance3D head = FromPool(_trailHeads, heads++, _beadMesh, _trailMat);
                head.Position = new Vector3(x, 0.3f + 0.08f * MathF.Sin((float)_time * 14f), -y);
            }
            if (e.Cord >= 0 && w.FindEnemy(e.Cord) is EnemyState t)
            {
                var from = new Vector3(x, 0.95f, -y);
                var to = new Vector3(Lerp(t.PrevX, t.X, a), 0.7f, -Lerp(t.PrevY, t.Y, a));
                Vector3 d = to - from;
                float len = d.Length();
                if (len > 0.1f)
                {
                    var look = Basis.LookingAt(d / len, Vector3.Up);
                    int parts = e.CordOn ? 1 : Math.Max(2, (int)(len / 0.7f)); // dotted while it charges
                    for (int i = 0; i < parts; i++)
                    {
                        float seg = e.CordOn ? len : len / parts * 0.5f, mid = e.CordOn ? 0.5f : (i + 0.5f) / parts;
                        MeshInstance3D c = FromPool(_cords, cords++, _cordMesh, _cordMat);
                        c.MaterialOverride = e.CordOn ? _cordMat : _cordDim;
                        c.Transform = new Transform3D(look * Basis.FromScale(new Vector3(0.11f, 0.11f, seg)), from + d * mid);
                    }
                    for (int i = 0; i < 3 && e.CordOn; i++)
                        FromPool(_beads, beads++, _beadMesh, _cordMat).Position = from + d * (((float)_time * 0.9f + i / 3f) % 1f);
                }
            }
            if (e.Hooked)
            {
                // A Hook Drone's cable: thin and broken while it flies, thick and taut once it holds the lift back. Not a danger line.
                bool on = e.Drag > 0f;
                float tug = on && !A11y.ReducedMotion ? 0.05f * MathF.Sin((float)_time * 23f + e.Id) : 0f;
                var top = new Vector3(x, 0.95f + tug, -y);
                var hook = new Vector3(e.HookX, 0.12f, -e.HookY);
                Vector3 d = hook - top;
                float len = d.Length();
                if (len > 0.1f)
                {
                    var look = Basis.LookingAt(d / len, Vector3.Up);
                    int parts = on ? 1 : 5;
                    for (int i = 0; i < parts; i++)
                        FromPool(_cables, cables++, _cordMesh, on ? _cableMat! : _cableDim!, true).Transform =
                            new Transform3D(look * Basis.FromScale(new Vector3(on ? 0.17f : 0.09f, on ? 0.17f : 0.09f, len / parts * (on ? 1f : 0.55f))), top + d * ((i + 0.5f) / parts));
                    FromPool(_cableHooks, hooks++, _cordMesh, on ? _trailMat! : _cableDim!, true).Transform = new Transform3D(look * Basis.FromScale(new Vector3(0.5f, 0.2f, 0.26f)), hook);
                }
            }
            if (Snare(e.Def) is Evolve.Core.Enemies.SnareParams sp)
            {
                // Its reach, always shown (no ambush by an invisible plant): a dull ring of root tips on the floor.
                for (int i = 0; i < 18; i++)
                {
                    float ang = i / 18f * Mathf.Tau;
                    FromPool(_rootTips, tips++, _clodMesh, _rootMat).Transform = new Transform3D(new Basis(Vector3.Up, ang) * Basis.FromScale(new Vector3(1.7f, 0.3f, 0.5f)), new Vector3(x + MathF.Cos(ang) * sp.Reach, 0.03f, -(y + MathF.Sin(ang) * sp.Reach)));
                }
            }
            if (w.Tick - e.HealTick < 6)
                for (int i = 0; i < 2; i++)
                {
                    float k = ((float)_time * 0.8f + i * 0.5f + e.Id * 0.37f) % 1f;
                    var p = new Vector3(x + (i == 0 ? -0.35f : 0.35f), 1.1f + k * 0.9f, -y);
                    FromPool(_motes, motes++, _moteMesh, _cordMat).Transform = new Transform3D(Basis.Identity, p);
                    FromPool(_motes, motes++, _moteMesh, _cordMat).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2f), p); // a plus from above
                }
        }
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (w.Leash(p) is not PlayerLeash l || w.IsOut(p) || w.FindEnemy(l.EnemyId) is not EnemyState v) continue;
            (float lx, float ly) = w.Position(p);
            var a0 = new Vector3(v.X, 0.5f, -v.Y);
            var b0 = new Vector3(lx, 0.6f, -ly);
            float len = (b0 - a0).Length();
            if (len > 0.1f)
            {
                MeshInstance3D rope = FromPool(_ropes, ropes++, _cordMesh, _ropeMat);
                rope.MaterialOverride = w.InBossGroup(v.Id) ? LimbSteel : _ropeMat;
                rope.Transform = new Transform3D(Basis.LookingAt((b0 - a0) / len, Vector3.Up) * Basis.FromScale(new Vector3(0.18f, 0.18f, len)), (a0 + b0) * 0.5f);
            }
            // How far they may go, in their own colour; brighter while a dash would break it.
            bool canBreak = w.DashCooldown(p) == 0;
            for (int i = 0; i < 24; i++)
            {
                float ang = i / 24f * Mathf.Tau, reach = MathF.Max(l.Radius, MathF.Sqrt((lx - v.X) * (lx - v.X) + (ly - v.Y) * (ly - v.Y))); // a hook draws in slowly: the circle is where it is now
                MeshInstance3D dot = FromPool(_leashDots, dots++, _moteMesh, PlayerDot(p));
                dot.Transform = new Transform3D(new Basis(Vector3.Up, -ang + Mathf.Pi / 2f) * Basis.FromScale(Vector3.One * (canBreak ? 1.5f : 0.8f)), new Vector3(v.X + MathF.Cos(ang) * reach, 0.08f, -(v.Y + MathF.Sin(ang) * reach)));
                dot.MaterialOverride = PlayerDot(p);
            }
        }
        HideFrom(_rootTips, tips);
        HideFrom(_cables, cables);
        HideFrom(_cableHooks, hooks);
        HideFrom(_ropes, ropes);
        HideFrom(_leashDots, dots);
        _clods.RemoveAll(c => _time - c.Born > ClodLife);
        for (int i = 0; i < _clods.Count; i++)
        {
            float age = (float)(_time - _clods[i].Born) / ClodLife, h = age < 0.12f ? age / 0.12f : 1f - (age - 0.12f) / 0.88f; // up fast, sinks back
            FromPool(_clodNodes, i, _clodMesh, _clodMat).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(_clods[i].Spin)), new Vector3(_clods[i].X, 0.2f * h - 0.12f, -_clods[i].Y));
        }
        HideFrom(_clodNodes, _clods.Count);
        HideFrom(_trailHeads, heads);
        HideFrom(_cords, cords);
        HideFrom(_beads, beads);
        HideFrom(_motes, motes);
        if (_trailAt.Count > 64) _trailAt.Clear();
    }
}
