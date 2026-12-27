using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Reaction bursts (M6 B5 r2; style guide §9: ≤ 0.5 s, in the pair's element colours). The look comes from
/// <c>presentation/reactions/*.json</c> ("burst"); a reaction without one keeps the plain ring. Presentation only: Conduct's
/// jump targets are re-picked here the way the sim picks them (nearest in range, holders of the preferred status first).
/// </summary>
public sealed partial class WorldView
{
    private sealed class Fx
    {
        public required Node3D Node;
        public double Born, Life;
        public required Action<Fx, float> Tick;
        public Vector3[] Points = [];
        public double NextJitter;
    }

    private readonly List<Fx> _fx = [];
    private Shader? _softDisc, _crack;

    /// <summary>Flash reduction (§20.7.2): reaction bursts peak at 60%.</summary>
    private static float FxGain => A11y.FlashReduction ? 0.6f : 1f;

    private void ReactionFx(int index, float x, float y, World? w, int targetId, List<Vector3>? chainTargets = null)
    {
        ReactionDef r = _content.Reactions[index];
        Color a = _content.ElementForTag(r.Elements[0]) is ElementDef ea ? new Color(ea.Color) : Colors.White;
        Color b = _content.ElementForTag(r.Elements[1]) is ElementDef eb ? new Color(eb.Color) : Colors.White;
        PresentationEntry? pe = Presentation.Entry(r.Id);
        float radius = r.Radius > 0f ? r.Radius : r.Patch?.Radius > 0f ? r.Patch.Radius : pe?.BurstSize ?? 1.2f;
        double life = pe?.BurstSeconds ?? 0.4;
        var at = new Vector3(x, 0f, -y);
        switch (pe?.Burst)
        {
            case "shards": Shards(at, radius, a, b, life, index * 7919 + targetId); break;
            case "blast": Blast(at, radius, a, b, life); break;
            case "hexring": HexRing(at, radius, a, b, life); break;
            case "crack": Crack(at, radius, a, b, life, targetId); break;
            case "bloom": Bloom(at, radius, a, b, life); break;
            case "chain": Chain(at, chainTargets ?? ChainTargets(r, x, y, w, targetId), a, b, life); break;
            default:
                if (pe?.Burst != null) Presentation.Warnings.Add($"{r.Id}: unknown burst '{pe.Burst}'; using the ring");
                AddFlash(x, y, MathF.Max(1.2f, r.Radius), a.Lerp(b, 0.5f), 0.4);
                break;
        }
    }

    private void AddFx(Node3D node, double life, Action<Fx, float> tick, Vector3[]? points = null)
    {
        _root.AddChild(node);
        var fx = new Fx { Node = node, Born = _time, Life = life, Tick = tick, Points = points ?? [] };
        _fx.Add(fx);
        tick(fx, 0f);
    }

    private void UpdateFx()
    {
        for (int i = _fx.Count - 1; i >= 0; i--)
        {
            Fx fx = _fx[i];
            float t = (float)((_time - fx.Born) / fx.Life);
            if (t >= 1f) { fx.Node.QueueFree(); _fx.RemoveAt(i); continue; }
            fx.Tick(fx, t);
        }
    }

    private static StandardMaterial3D FxMat(Color c, int priority = 4) => new()
    {
        AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        RenderPriority = priority, DisableFog = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private static MeshInstance3D FxMesh(Mesh mesh, Material mat) =>
        new() { Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

    /// <summary>Shatter: angular shards thrown outward, spinning, falling and shrinking.</summary>
    private void Shards(Vector3 at, float radius, Color a, Color b, double life, int seed)
    {
        var root = new Node3D { Position = at };
        var rng = new Random(seed);
        var shard = new PrismMesh { Size = new Vector3(0.22f, 0.5f, 0.08f) };
        var parts = new List<(MeshInstance3D Node, StandardMaterial3D Mat, Vector3 V, Vector3 Spin)>();
        Color[] cols = [a, b, Colors.White];
        for (int i = 0; i < 12; i++)
        {
            float ang = (i + (float)rng.NextDouble() * 0.6f) * Mathf.Tau / 12f, sp = radius * (2.2f + (float)rng.NextDouble() * 1.2f);
            var mat = FxMat(cols[i % 3], 6);
            var m = FxMesh(shard, mat);
            m.Position = new Vector3(0f, 0.5f, 0f);
            root.AddChild(m);
            parts.Add((m, mat, new Vector3(MathF.Cos(ang) * sp, 2.5f + (float)rng.NextDouble() * 1.5f, MathF.Sin(ang) * sp),
                       new Vector3((float)rng.NextDouble() * 14f, (float)rng.NextDouble() * 10f, 0f)));
        }
        float gain = FxGain;
        AddFlash(at.X, -at.Z, radius, Colors.White with { A = 0.8f }, life);
        AddFx(root, life, (_, t) =>
        {
            float s = (float)(t * life);
            foreach (var (node, mat, v, spin) in parts)
            {
                node.Position = new Vector3(v.X * s * 0.5f, MathF.Max(0.05f, 0.5f + v.Y * s - 9f * s * s), v.Z * s * 0.5f);
                node.Rotation = spin * s;
                node.Scale = Vector3.One * (1f - 0.6f * t);
                mat.AlbedoColor = mat.AlbedoColor with { A = gain * (1f - MathF.Max(0f, (t - 0.55f) / 0.45f)) };
            }
        });
    }

    /// <summary>Combust: a burst of fire thrown out from the middle (the flamethrower's own puffs) over a wave out to the radius.</summary>
    private void Blast(Vector3 at, float radius, Color a, Color b, double life)
    {
        AddFlash(at.X, -at.Z, radius, b, life);
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = new Basis(Vector3.Up, i * Mathf.Tau / 16f + PuffRand(-0.2f, 0.2f)) * Vector3.Forward;
            AddPuff(new Puff { Kind = PuffKind.Flame, Start = at + Vector3.Up * 0.3f, Dir = dir, Dist = radius * PuffRand(0.15f, 0.6f), Rise = PuffRand(0.2f, 0.8f), Born = _time, Life = (float)life * PuffRand(0.7f, 1.1f), From = radius * 0.25f, To = radius * PuffRand(0.5f, 0.85f), Tint = a, Alpha = 0.95f * FxGain });
        }
    }

    /// <summary>Overload: soft six-sided EMP waves expanding to the radius, the second one a beat behind.</summary>
    private void HexRing(Vector3 at, float radius, Color a, Color b, double life)
    {
        var root = new Node3D { Position = at };
        AddFlash(at.X, -at.Z, radius, b, life, sides: 6);
        AddFlash(at.X, -at.Z, radius, a, life * 0.85, sides: 6, delay: life * 0.18);
        var core = FxMesh(new QuadMesh { Size = Vector2.One }, new ShaderMaterial { Shader = _softDisc ??= GD.Load<Shader>("res://shaders/soft_disc.gdshader") });
        core.RotationDegrees = new Vector3(-90f, 0f, 0f);
        core.Position = new Vector3(0f, 0.06f, 0f);
        root.AddChild(core);
        float gain = FxGain;
        AddFx(root, life, (_, t) =>
        {
            float cs = radius * 0.9f * (0.4f + 0.6f * t);
            core.Scale = new Vector3(cs * 2f, cs * 2f, 1f);
            ((ShaderMaterial)core.MaterialOverride).SetShaderParameter("tint", b.Lightened(0.4f) with { A = gain * 0.22f * (1f - t) });
        });
    }

    /// <summary>Thermal shock: a crack decal snapping across the floor and armour plates falling off.</summary>
    private void Crack(Vector3 at, float radius, Color a, Color b, double life, int seed)
    {
        var root = new Node3D { Position = at };
        var mat = new ShaderMaterial { Shader = _crack ??= GD.Load<Shader>("res://shaders/reaction_crack.gdshader"), RenderPriority = 3 };
        mat.SetShaderParameter("hot", a);
        mat.SetShaderParameter("cold", b);
        mat.SetShaderParameter("seed", (float)(seed % 997));
        mat.SetShaderParameter("gain", FxGain);
        var decal = FxMesh(new QuadMesh { Size = new Vector2(radius * 2f, radius * 2f) }, mat);
        decal.RotationDegrees = new Vector3(-90f, 0f, 0f);
        decal.Position = new Vector3(0f, 0.04f, 0f);
        root.AddChild(decal);
        var rng = new Random(seed);
        var plateMat = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.44f, 0.48f), DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon };
        var plates = new List<(MeshInstance3D Node, Vector3 V, float Spin)>();
        for (int i = 0; i < 4; i++)
        {
            float ang = i * Mathf.Tau / 4f + (float)rng.NextDouble();
            var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.22f, 0.04f, 0.16f) }, MaterialOverride = plateMat, Position = new Vector3(0f, 0.8f, 0f) };
            root.AddChild(m);
            plates.Add((m, new Vector3(MathF.Cos(ang) * 1.4f, 1f, MathF.Sin(ang) * 1.4f), 6f + (float)rng.NextDouble() * 6f));
        }
        AddFx(root, life, (_, t) =>
        {
            mat.SetShaderParameter("t", t);
            float s = (float)(t * life);
            foreach (var (node, v, spin) in plates)
            {
                node.Position = new Vector3(v.X * s, MathF.Max(0.03f, 0.8f + v.Y * s - 7f * s * s), v.Z * s);
                node.Rotation = new Vector3(spin * s, 0f, spin * 0.6f * s);
            }
        });
    }

    /// <summary>Frostbite: a soft friendly bloom as the patch opens (no hard edge; the patch itself is the zone).</summary>
    private void Bloom(Vector3 at, float radius, Color a, Color b, double life)
    {
        var mat = new ShaderMaterial { Shader = _softDisc ??= GD.Load<Shader>("res://shaders/soft_disc.gdshader"), RenderPriority = 2 };
        mat.SetShaderParameter("feather", 0.7f);
        var disc = FxMesh(new QuadMesh { Size = Vector2.One }, mat);
        disc.RotationDegrees = new Vector3(-90f, 0f, 0f);
        disc.Position = at + new Vector3(0f, 0.05f, 0f);
        float gain = FxGain;
        AddFx(disc, life, (_, t) =>
        {
            float s = radius * 2f * (0.35f + 0.75f * MathF.Sqrt(t));
            disc.Scale = new Vector3(s, s, 1f);
            mat.SetShaderParameter("tint", a.Lerp(b, t) with { A = gain * 0.45f * (1f - t) });
        });
    }

    /// <summary>Conduct: flickering jagged lines from the target to each enemy the status jumps to.</summary>
    private void Chain(Vector3 at, List<Vector3> targets, Color a, Color b, double life)
    {
        if (targets.Count == 0) { AddFlash(at.X, -at.Z, 1.2f, a.Lerp(b, 0.5f), life); return; }
        var root = new Node3D();
        const int Segs = 6;
        var segMesh = new BoxMesh { Size = new Vector3(0.07f, 0.03f, 1f) };
        var core = FxMat(Colors.White.Lerp(a, 0.35f), 6);
        var glow = FxMat(b, 5);
        var nodes = new List<(MeshInstance3D Core, MeshInstance3D Glow)>();
        for (int i = 0; i < targets.Count * Segs; i++)
        {
            var c = FxMesh(segMesh, core);
            var g = FxMesh(segMesh, glow);
            root.AddChild(g);
            root.AddChild(c);
            nodes.Add((c, g));
        }
        var rng = new Random(targets.Count * 131 + (int)(at.X * 10f));
        float gain = FxGain;
        AddFx(root, life, (fx, t) =>
        {
            if (_time >= fx.NextJitter) // re-zag 20 times a second
            {
                fx.NextJitter = _time + 0.05;
                for (int k = 0; k < targets.Count; k++)
                {
                    Vector3 from = at + Vector3.Up * 0.5f, to = targets[k] + Vector3.Up * 0.5f;
                    Vector3 side = (to - from).Cross(Vector3.Up).Normalized();
                    Vector3 prev = from;
                    for (int s = 1; s <= Segs; s++)
                    {
                        Vector3 p = from.Lerp(to, s / (float)Segs);
                        if (s < Segs) p += side * ((float)rng.NextDouble() - 0.5f) * 0.6f;
                        Place(nodes[k * Segs + s - 1].Core, prev, p, 1f);
                        Place(nodes[k * Segs + s - 1].Glow, prev, p, 2.6f);
                        prev = p;
                    }
                }
            }
            float on = A11y.FlashReduction ? 1f : 0.7f + 0.3f * MathF.Sign(MathF.Sin((float)_time * 60f));
            core.AlbedoColor = core.AlbedoColor with { A = gain * on * (1f - t * t) };
            glow.AlbedoColor = b with { A = gain * 0.45f * (1f - t) };
        });
    }

    private static void Place(MeshInstance3D m, Vector3 from, Vector3 to, float width)
    {
        Vector3 d = to - from;
        float len = d.Length();
        if (len < 1e-3f) return;
        Vector3 f = d / len, side = Vector3.Up.Cross(f).Normalized();
        m.Transform = new Transform3D(new Basis(side * width, f.Cross(side), f * len), (from + to) * 0.5f);
    }

    /// <summary>Conduct's jump targets as the sim picks them: within the jump radius, holders of the preferred status first, then nearest.</summary>
    private List<Vector3> ChainTargets(ReactionDef r, float x, float y, World? w, int targetId)
    {
        var list = new List<Vector3>();
        if (w == null || r.Jumps <= 0) return list;
        int prefer = r.JumpPreferStatus != null ? _content.StatusIndex(r.JumpPreferStatus) : -1;
        var picks = new List<(bool Preferred, float D2, int Id, float X, float Y)>();
        foreach (EnemyState o in w.Enemies)
        {
            if (o.Id == targetId) continue;
            float dx = o.X - x, dy = o.Y - y, d2 = dx * dx + dy * dy;
            if (d2 <= r.JumpRadius * r.JumpRadius) picks.Add((prefer >= 0 && o.StatusStacks(prefer) > 0, d2, o.Id, o.X, o.Y));
        }
        picks.Sort((p, q) => p.Preferred != q.Preferred ? (p.Preferred ? -1 : 1) : p.D2 != q.D2 ? p.D2.CompareTo(q.D2) : p.Id.CompareTo(q.Id));
        for (int k = 0; k < Math.Min(r.Jumps, picks.Count); k++) list.Add(new Vector3(picks[k].X, 0f, -picks[k].Y));
        return list;
    }
}
