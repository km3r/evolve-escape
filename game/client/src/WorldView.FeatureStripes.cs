using System;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// <c>renderer/stripes</c> (ADR-0004 §6, N1 Issue 6): an arena feature's ground zone as an electrified floor, the Lockdown
/// AI's live floor look (user 2026-11-17: "the area effect that lingered wasn't clear"). The decal is ground_effect style 1 (stripes, crackling arcs, the go-live strike). On top of it:
/// <list type="bullet">
/// <item>Sparks: short jagged arcs jumping up off the floor all over it while it is live, so it reads as electrified (it
/// hurts) and has height, not as a painted floor.</item>
/// <item>A clear end: the last 0.5 s blink the whole floor (announced, not guessed), and when it dies it powers down: the
/// arcs and sparks stop at once and the stripes drain in 12 frames, so nothing is left lying there.</item>
/// </list>
/// </summary>
public sealed partial class WorldView
{
    private sealed class LiveFloorView
    {
        public double Born, NextSpark;
        public int Sparks;
        public FeatureLookDef Look = DefaultLook;
    }

    private readonly System.Collections.Generic.Dictionary<int, LiveFloorView> _liveFloors = [];

    private void LiveFloorFrame(in ZoneState z, MeshInstance3D node, LiveFloorView lf)
    {
        var m = (ShaderMaterial)node.MaterialOverride;
        bool reduce = A11y.FlashReduction;
        float age = (float)(_time - lf.Born), k = 1f - age / (10f / 60f);
        // The go-live strike (vfx-language.md §1): 2 frames white, 8 fading; about 9% of the screen at the fit camera.
        float peak = A11y.Flash("live-floor-strike", 0.09f, 1f, 0f);
        m.SetShaderParameter("strike", k <= 0f ? 0f : peak * (age < 2f / 60f ? 1f : k));
        bool ending = z.RemainingTicks >= 0 && z.RemainingTicks <= lf.Look.EndFrames;
        m.SetShaderParameter("ending", ending ? 1f : 0f);
        m.SetShaderParameter("reduce_flash", reduce);
        A11y.Flash("live-floor-arcs", 0.01f, 0.6f, reduce ? 0f : 8f);
        if (ending) A11y.Flash("live-floor-ending", 0.09f, 0.35f, reduce ? 0f : (float)A11y.BlinkHz);

        // Sparks: one every 50 ms (100 ms with flash reduction), each a jagged arc 0.9-1.8 u long, 0.6-1.2 u high.
        if (_time < lf.NextSpark || A11y.ReducedMotion) return;
        lf.NextSpark = _time + (reduce ? 0.1 : 0.05);
        int n = ++lf.Sparks + z.Id * 977;
        float hw = z.Radius > 0f ? z.Radius : z.HalfWidth, hd = z.Radius > 0f ? z.Radius : z.HalfDepth;
        float x = z.X + (Hash01(n) * 2f - 1f) * hw * 0.92f, y = z.Y + (Hash01(n + 7) * 2f - 1f) * hd * 0.85f;
        float len = 0.9f + 0.9f * Hash01(n + 13), ang = Hash01(n + 19) * MathF.Tau;
        var a = new Vector3(x, 0.04f, -y);
        var b = a + new Vector3(MathF.Cos(ang), 0f, MathF.Sin(ang)) * len;
        FloorSpark(a, b, 0.6f + 0.6f * Hash01(n + 23), n, reduce ? 0.2 : 0.13);
        A11y.Flash("live-floor-sparks", 0.003f, 0.8f, 0f);
    }

    /// <summary>The floor dies: it powers down (arcs off at once, stripes drain), then goes.</summary>
    private void LiveFloorEnd(MeshInstance3D node, LiveFloorView lf)
    {
        var m = (ShaderMaterial)node.MaterialOverride;
        m.SetShaderParameter("strike", 0f);
        m.SetShaderParameter("ending", 0f);
        node.GetParent()?.RemoveChild(node);
        AddFx(node, lf.Look.PowerDownFrames / 60.0, (_, t) => m.SetShaderParameter("fade", MathF.Max(t, 0.001f)));
    }

    /// <summary>A short jagged spark arcing from <paramref name="a"/> to <paramref name="b"/> on the floor, <paramref name="h"/> high at its middle.</summary>
    private void FloorSpark(Vector3 a, Vector3 b, float h, int seed, double life)
    {
        const int Segs = 5;
        _sparkMesh ??= new BoxMesh { Size = new Vector3(0.08f, 0.08f, 1f) };
        var core = FxMat(Colors.White.Lerp(HostileColor, 0.2f), 14);
        var glow = FxMat(HostileColor with { A = 0.6f }, 13);
        var root = new Node3D();
        Vector3 side = (b - a).Cross(Vector3.Up).Normalized();
        Vector3 prev = a;
        for (int s = 1; s <= Segs; s++)
        {
            float t = s / (float)Segs;
            Vector3 p = a.Lerp(b, t) + Vector3.Up * (h * 4f * t * (1f - t));
            if (s < Segs) p += side * (Hash01(seed * 31 + s) - 0.5f) * 0.35f + Vector3.Up * (Hash01(seed * 17 + s) - 0.5f) * 0.2f;
            var c = FxMesh(_sparkMesh, core);
            var g = FxMesh(_sparkMesh, glow);
            PlaceSeg(g, prev, p, 3f);
            PlaceSeg(c, prev, p, 1f);
            root.AddChild(g);
            root.AddChild(c);
            prev = p;
        }
        AddFx(root, life, (_, t) => // AddFx parents it
        {
            core.AlbedoColor = core.AlbedoColor with { A = 1f - t * t };
            glow.AlbedoColor = glow.AlbedoColor with { A = 0.6f * (1f - t) };
        });
    }

    private BoxMesh? _sparkMesh;

    /// <summary>Places a unit-length segment box from <paramref name="from"/> to <paramref name="to"/>, any direction (vertical too).</summary>
    private static void PlaceSeg(MeshInstance3D m, Vector3 from, Vector3 to, float width)
    {
        Vector3 d = to - from;
        float len = d.Length();
        if (len < 1e-3f) return;
        Vector3 f = d / len;
        Vector3 side = (MathF.Abs(f.Y) > 0.95f ? Vector3.Right : Vector3.Up.Cross(f)).Normalized();
        m.Transform = new Transform3D(new Basis(side * width, f.Cross(side), f * len), (from + to) * 0.5f);
    }
}
