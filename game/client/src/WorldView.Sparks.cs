using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Per-element impact sparks (N1 Issue 24, interactions.md §16.3 F2): on every hit that adds stacks (the sim's StatusAdded
/// event, so <c>statusEvery</c> throttles them too and aimed fallback shots spark), a short burst in the element's own
/// shape (the same as its projectile core and status look, so it holds in greyscale): Thermal tongues, a Cryo shard pop, a
/// Shock fork, a Toxic splat. Size steps with the target's stacks after the hit (1-2 / 3-4 / 5). Budget from
/// <c>presentation/vfx/impact-spark.json</c>: one per enemy per element every few frames, a screen cap with the oldest
/// dropped, dimmer with flash reduction; every spark goes through <see cref="A11y.Flash"/> for the flash lint.
/// Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private readonly Dictionary<long, int> _sparkLast = [];
    private readonly LinkedList<Fx> _sparks = new();
    private SparkRulesDef? _sparkRules;
    private SparkDef?[]? _statusSpark;
    private Color[] _statusSparkColor = [];

    /// <summary>Sparks alive now (bench and self-test readouts).</summary>
    public int SparksAlive => _sparks.Count;

    private void EnsureSparkData()
    {
        if (_statusSpark != null) return;
        _sparkRules = Presentation.Entry("vfx/impact-spark")?.SparkRules ?? new SparkRulesDef();
        _statusSpark = new SparkDef?[_content.Statuses.Count];
        _statusSparkColor = new Color[_content.Statuses.Count];
        for (int s = 0; s < _content.Statuses.Count; s++)
        {
            if (_content.Statuses[s].Element is not string tag || _content.ElementForTag(tag) is not ElementDef el) continue;
            _statusSpark[s] = Presentation.Entry(el.Id)?.Spark;
            _statusSparkColor[s] = new Color(el.Color);
        }
    }

    /// <summary>A StatusAdded event: Amount = stacks after, Flags = status index, EntityId = enemy.</summary>
    private void ImpactSpark(World w, in SimEvent e)
    {
        EnsureSparkData();
        int s = e.Flags;
        if (s < 0 || s >= _statusSpark!.Length || _statusSpark[s] is not SparkDef def) return;
        SparkRulesDef rules = _sparkRules!;
        long key = ((long)e.EntityId << 8) | (uint)s;
        if (_sparkLast.TryGetValue(key, out int last) && w.Tick - last < rules.MinFrames) return; // per enemy per element
        _sparkLast[key] = w.Tick;
        if (_sparkLast.Count > 4096) _sparkLast.Clear(); // old enemies: a cheap reset, a stray extra spark at worst
        while (_sparks.Count >= rules.ScreenCap && _sparks.First is LinkedListNode<Fx> oldest) // oldest dropped
        {
            oldest.Value.Life = 1e-6; // UpdateFx frees it next frame
            oldest.Value.Node.Visible = false;
            _sparks.RemoveFirst();
        }
        int stacks = (int)e.Amount;
        float size = def.Sizes[stacks >= 5 ? 2 : stacks >= 3 ? 1 : 0];
        // The flash rules: a spark is a tiny area that pops once (no alternation); flash reduction dims it.
        float gain = A11y.Flash("impact-spark", 0.004f, 0.8f, 0f) * (A11y.FlashReduction ? rules.FlashReductionGain : 1f);
        float h = 0.7f;
        if (w.FindEnemy(e.EntityId) is EnemyState en) h = EnemyHeight * _enemyScale[en.Def] + 0.2f;
        var at = new Vector3(e.X, h, -e.Y);
        Fx? fx = def.Shape switch
        {
            "tongues" => SparkTongues(at, size, _statusSparkColor[s], gain, def.Seconds, e.EntityId),
            "shard" => SparkShard(at, size, _statusSparkColor[s], gain, def.Seconds),
            "fork" => SparkFork(at, size, _statusSparkColor[s], gain, def.Seconds, e.EntityId + w.Tick),
            "splat" => SparkSplat(at, size, _statusSparkColor[s], gain, def.Seconds),
            _ => null,
        };
        if (fx != null) _sparks.AddLast(fx);
    }

    /// <summary>Drop finished sparks from the cap list (called with the other FX each frame).</summary>
    private void TrimSparks()
    {
        while (_sparks.First is LinkedListNode<Fx> n && _time - n.Value.Born >= n.Value.Life) _sparks.RemoveFirst();
    }

    private Fx Spark(Node3D node, double life, Action<Fx, float> tick)
    {
        AddFx(node, life, tick);
        return _fx[^1];
    }

    /// <summary>Thermal: 2-3 flame tongues licking upward, stretching and thinning.</summary>
    private Fx SparkTongues(Vector3 at, float size, Color c, float gain, double life, int seed)
    {
        var root = new Node3D { Position = at };
        var rng = new Random(seed);
        int n = 2 + rng.Next(2);
        var mat = FxMat(c, 6);
        var tip = FxMat(new Color(1f, 0.92f, 0.6f), 7);
        var mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.09f, Height = 0.5f, RadialSegments = 5, Rings = 1 };
        var parts = new List<(MeshInstance3D Node, float X)>();
        for (int i = 0; i < n; i++)
        {
            float x = (i - (n - 1) * 0.5f) * 0.16f * size / 0.5f;
            var m = FxMesh(mesh, i == n / 2 ? tip : mat);
            root.AddChild(m);
            parts.Add((m, x));
        }
        return Spark(root, life, (_, t) =>
        {
            float a = gain * (1f - t * t);
            mat.AlbedoColor = c with { A = a };
            tip.AlbedoColor = new Color(1f, 0.92f, 0.6f, a);
            for (int i = 0; i < parts.Count; i++)
            {
                float lift = size * (0.2f + 1.2f * t) * (i == parts.Count / 2 ? 1.25f : 1f);
                parts[i].Node.Position = new Vector3(parts[i].X, lift * 0.5f, 0f);
                parts[i].Node.Scale = new Vector3(size * (1f - 0.5f * t) * 2f, lift * 2f, size * (1f - 0.5f * t) * 2f);
            }
        });
    }

    /// <summary>Cryo: a 6-point shard star popping outward flat to the ground, with a white glint at its heart.</summary>
    private Fx SparkShard(Vector3 at, float size, Color c, float gain, double life)
    {
        var root = new Node3D { Position = at };
        var mat = FxMat(c, 6);
        var glint = FxMat(Colors.White, 7);
        var shard = new PrismMesh { Size = new Vector3(0.12f, 0.4f, 0.04f) };
        var parts = new List<MeshInstance3D>();
        for (int i = 0; i < 6; i++)
        {
            var m = FxMesh(shard, mat);
            root.AddChild(m);
            m.Rotation = new Vector3(-Mathf.Pi / 2f, i * Mathf.Tau / 6f, 0f); // lying flat, points out
            parts.Add(m);
        }
        var core = FxMesh(new SphereMesh { Radius = 0.08f, Height = 0.16f, RadialSegments = 6, Rings = 3 }, glint);
        root.AddChild(core);
        return Spark(root, life, (_, t) =>
        {
            float a = gain * (1f - t);
            mat.AlbedoColor = c with { A = a };
            glint.AlbedoColor = Colors.White with { A = a * (1f - t) };
            float r = size * (0.35f + 0.9f * MathF.Sqrt(t));
            for (int i = 0; i < parts.Count; i++)
            {
                float ang = i * Mathf.Tau / 6f;
                parts[i].Position = new Vector3(MathF.Sin(ang) * r, 0f, MathF.Cos(ang) * r);
                parts[i].Scale = Vector3.One * (size / 0.5f) * (1f - 0.4f * t);
            }
            core.Scale = Vector3.One * (size / 0.5f) * (1.2f - t);
        });
    }

    /// <summary>Shock: a forked zigzag bolt in the camera's plane, one jagged shape that snaps on and fades (no strobe).</summary>
    private Fx SparkFork(Vector3 at, float size, Color c, float gain, double life, int seed)
    {
        var root = new Node3D { Position = at };
        var mat = FxMat(c, 6);
        var white = FxMat(Colors.White, 7);
        var rng = new Random(seed);
        Basis cam = Camera.GlobalBasis;
        Vector3 right = cam.X, up = cam.Y;
        float k = size / 0.5f;
        // Main bolt: 4 points zigzagging down-right; a fork branching off the second joint.
        var pts = new List<Vector3> { up * 0.35f * k };
        for (int i = 1; i <= 3; i++) pts.Add(up * (0.35f - i * 0.25f) * k + right * ((i % 2 == 1 ? 0.14f : -0.06f) + (float)rng.NextDouble() * 0.05f) * k);
        Vector3 fork = pts[2] + (right * 0.22f - up * 0.12f) * k;
        void Seg(Vector3 a, Vector3 b, Material m, float w)
        {
            float len = a.DistanceTo(b);
            var box = FxMesh(new BoxMesh { Size = new Vector3(w, w, len) }, m);
            root.AddChild(box);
            Vector3 f = (b - a).Normalized();
            Vector3 side = f.Cross(cam.Z).Normalized();
            box.Transform = new Transform3D(new Basis(side, cam.Z, f), (a + b) * 0.5f);
        }
        for (int i = 0; i < pts.Count - 1; i++) Seg(pts[i], pts[i + 1], i == 1 ? white : mat, 0.06f * k);
        Seg(pts[2], fork, mat, 0.045f * k);
        return Spark(root, life, (_, t) =>
        {
            float a = gain * (t < 0.15f ? 1f : 1f - (t - 0.15f) / 0.85f);
            mat.AlbedoColor = c with { A = a };
            white.AlbedoColor = Colors.White with { A = a };
        });
    }

    /// <summary>Toxic: three drops falling from the hit and flattening into a splat on the ground.</summary>
    private Fx SparkSplat(Vector3 at, float size, Color c, float gain, double life)
    {
        var root = new Node3D { Position = at };
        var mat = FxMat(c, 6);
        var drop = new SphereMesh { Radius = 0.08f, Height = 0.2f, RadialSegments = 6, Rings = 3 };
        var parts = new List<(MeshInstance3D Node, Vector3 Off)>();
        for (int i = 0; i < 3; i++)
        {
            float ang = i * Mathf.Tau / 3f + 0.4f;
            var m = FxMesh(drop, mat);
            root.AddChild(m);
            parts.Add((m, new Vector3(MathF.Cos(ang), 0f, MathF.Sin(ang)) * 0.18f));
        }
        float k = size / 0.5f, fall = at.Y;
        return Spark(root, life, (_, t) =>
        {
            mat.AlbedoColor = c with { A = gain * (1f - MathF.Max(0f, (t - 0.6f) / 0.4f)) };
            float y = -fall * MathF.Min(1f, t * t * 2.2f);
            bool landed = t * t * 2.2f >= 1f;
            foreach (var (node, off) in parts)
            {
                node.Position = off * k * (1f + t) + new Vector3(0f, y + 0.05f, 0f);
                node.Scale = landed ? new Vector3(1.8f * k, 0.25f * k, 1.8f * k) : new Vector3(k, k * 1.3f, k);
            }
        });
    }
}
