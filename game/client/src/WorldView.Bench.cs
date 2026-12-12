using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The style guide §16 VFX bench load (M6 B5 lock; <c>--bench-vfx base|powercut|boss</c>, with <c>--bench</c>). The crowd
/// scene supplies 4 bot players (VFX-heavy loadouts, set in Main), ~300 enemies and ~2,000 player shots; this adds the
/// rest of the §16 scene on the client so the sim stays as it is: status looks on half the enemies, ~150 enemy bullets,
/// 8 telegraphs (4 of them hitting, with bars), 20 friendly patches, ~30 reactions a second and fog. "powercut" dims
/// the lit layers to 25%; "boss" adds the Warden. Presentation only; it measures render cost.
/// </summary>
public sealed partial class WorldView
{
    /// <summary>null, "base", "powercut" or "boss".</summary>
    public string? BenchVfx { get; set; }

    public const int BenchBullets = 150, BenchTelegraphs = 8, BenchPatches = 20;
    public const float BenchReactionsPerSecond = 30f;

    private bool _benchBuilt;
    private MultiMesh? _benchBulletMM;
    private float[] _benchBulletBuf = [];
    private readonly List<(MeshInstance3D Node, ShaderMaterial Mat, float Phase)> _benchTelegraphs = [];
    private readonly List<MeshInstance3D> _benchBars = [];
    private double _benchReactionAcc;
    private readonly Random _benchRng = new(16);

    private void BenchVfxFrame(World w, float delta)
    {
        if (BenchVfx == null) return;
        float hw = w.Arena.HalfWidth - 2f, hd = w.Arena.HalfDepth - 2f;
        if (!_benchBuilt)
        {
            _benchBuilt = true;
            // Fog on (§16), dense enough to show; telegraphs, bullets and attacks are fog-free by design (§7).
            if (_env != null)
            {
                _env.FogEnabled = true;
                _env.FogLightColor = new Color(0.32f, 0.35f, 0.38f);
                _env.FogDensity = 0.005f;
            }
            if (BenchVfx == "powercut")
            {
                // Power cut: the lit layers (ground, props, enemy bodies) dim; emissive layers stay (§7).
                foreach (Node n in _root.GetChildren()) if (n is DirectionalLight3D sun) sun.LightEnergy *= 0.25f;
                if (_env != null) _env.AmbientLightEnergy *= 0.25f;
            }
            for (int i = 0; i < BenchPatches; i++)
            {
                Color c = new(_content.Elements[i % _content.Elements.Count].Color);
                AddGroundEffect(Rand(-hw, hw), Rand(-hd, hd), Rand(1.5f, 2.5f), hostile: false, c);
            }
            for (int i = 0; i < BenchTelegraphs; i++)
            {
                bool line = i % 2 == 0;
                var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/telegraph.gdshader"), RenderPriority = 20 };
                float len = line ? 8f : 3f, width = 1.2f;
                mat.SetShaderParameter("shape", line ? 0 : 1);
                mat.SetShaderParameter("t_length", len);
                mat.SetShaderParameter("t_width", width);
                var node = FxMesh(new PlaneMesh { Size = line ? new Vector2(width, len) : new Vector2(len * 2f, len * 2f) }, mat);
                node.Position = new Vector3(Rand(-hw + 4f, hw - 4f), 0.05f, -Rand(-hd + 4f, hd - 4f));
                node.RotationDegrees = new Vector3(0f, Rand(0f, 360f), 0f);
                _root.AddChild(node);
                _benchTelegraphs.Add((node, mat, i / (float)BenchTelegraphs));
                if (i < 4 && line) // the hitting ones get their attack bar
                {
                    var barNode = FxMesh(new BoxMesh { Size = Vector3.One }, _barMat ??= AttackMat(false));
                    _root.AddChild(barNode);
                    _benchBars.Add(barNode);
                }
            }
            var bmat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/enemy_bullet.gdshader"), RenderPriority = 5 };
            bmat.SetShaderParameter("hostile", HostileColor);
            bmat.SetShaderParameter("core", _bullet.Core);
            bmat.SetShaderParameter("rim_pixels", _bullet.RimPixels);
            bmat.SetShaderParameter("rim_cap", _bullet.RimCap);
            _benchBulletMM = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One },
                InstanceCount = BenchBullets, CustomAabb = new Aabb(new Vector3(-60f, -2f, -45f), new Vector3(120f, 6f, 90f)),
            };
            _root.AddChild(new MultiMeshInstance3D { Multimesh = _benchBulletMM, MaterialOverride = bmat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _benchBulletBuf = new float[BenchBullets * BulletStride];
            if (BenchVfx == "boss" && _content.Defaults.Bench.Boss.Length > 0) w.SpawnEnemy(_content.Defaults.Bench.Boss, 0f, 9f); // defaults.json bench.boss
        }

        // Telegraphs cycle through a 1 s wind-up; the line ones then hit for 0.5 s (bar on).
        float t = (float)_time;
        int bar = 0;
        foreach (var (node, mat, phase) in _benchTelegraphs)
        {
            float k = (t * 0.67f + phase) % 1f, p = Math.Clamp(k / 0.67f, 0f, 1f);
            bool line = (int)(phase * BenchTelegraphs) % 2 == 0, hitting = line && k > 0.67f;
            mat.SetShaderParameter("progress", p);
            mat.SetShaderParameter("mode", hitting ? 1 : 0);
            mat.SetShaderParameter("final_beat", !hitting && p > 0.9f ? 1f : 0f);
            if (line && bar < _benchBars.Count)
            {
                MeshInstance3D b = _benchBars[bar++];
                b.Visible = hitting;
                Basis basis = node.Basis;
                b.Transform = new Transform3D(new Basis(basis.X * 1.2f, Vector3.Up * BarHeight, basis.Z * 8f), node.Position + Vector3.Up * (BarHeight * 0.5f));
            }
        }

        // ~150 enemy bullets drifting on circles across the arena.
        Basis cam = Camera.GlobalBasis;
        for (int i = 0; i < BenchBullets; i++)
        {
            float a = t * (0.4f + (i % 7) * 0.05f) + i * 2.399f, rr = 4f + (i % 23) * 0.9f;
            float x = MathF.Cos(a) * MathF.Min(rr, hw), z = MathF.Sin(a) * MathF.Min(rr, hd);
            float d = 0.2f * 2f * 1.15f;
            int o = i * BulletStride;
            Vector3 ax = cam.X * d, ay = cam.Y * d;
            _benchBulletBuf[o + 0] = ax.X; _benchBulletBuf[o + 1] = ay.X; _benchBulletBuf[o + 2] = cam.Z.X; _benchBulletBuf[o + 3] = x;
            _benchBulletBuf[o + 4] = ax.Y; _benchBulletBuf[o + 5] = ay.Y; _benchBulletBuf[o + 6] = cam.Z.Y; _benchBulletBuf[o + 7] = 0.7f;
            _benchBulletBuf[o + 8] = ax.Z; _benchBulletBuf[o + 9] = ay.Z; _benchBulletBuf[o + 10] = cam.Z.Z; _benchBulletBuf[o + 11] = z;
            _benchBulletBuf[o + 12] = 1f; _benchBulletBuf[o + 13] = 0f; _benchBulletBuf[o + 14] = 0f; _benchBulletBuf[o + 15] = 0f;
        }
        RenderingServer.MultimeshSetBuffer(_benchBulletMM!.GetRid(), _benchBulletBuf);

        // ~30 reactions a second on random enemies.
        _benchReactionAcc += delta * BenchReactionsPerSecond;
        ReadOnlySpan<EnemyState> enemies = w.Enemies;
        while (_benchReactionAcc >= 1.0 && enemies.Length > 0 && _content.Reactions.Count > 0)
        {
            _benchReactionAcc -= 1.0;
            EnemyState e = enemies[_benchRng.Next(enemies.Length)];
            ReactionFx(_benchRng.Next(_content.Reactions.Count), e.X, e.Y, w, e.Id);
        }
    }

    /// <summary>Bench: half the enemies without a status of their own wear one (§16 "statuses on half of them").</summary>
    private bool BenchStatus(in EnemyState e, out Color c, out int look)
    {
        c = default;
        look = 0;
        if (BenchVfx == null || (e.Id & 1) != 0 || _content.Elements.Count == 0) return false;
        ElementDef el = _content.Elements[(e.Id >> 1) % _content.Elements.Count];
        c = new Color(el.Color);
        look = LookCode(Presentation.Entry(el.Id)?.StatusLook);
        return look != 0;
    }

    private float Rand(float a, float b) => a + (float)_benchRng.NextDouble() * (b - a);

    /// <summary>
    /// Bench census (M6 step 7): the visible mesh instances under the world root, grouped by node-name prefix, mesh class and
    /// material, biggest first. Where the draw calls come from (the main pass is budgeted at 300 calls, pipeline.md §5).
    /// </summary>
    public string NodeCensus(int top = 12)
    {
        var counts = new Dictionary<string, int>();
        void Walk(Node n)
        {
            if (n is MeshInstance3D mi && mi.IsVisibleInTree() && mi.Mesh != null)
            {
                string mat = (mi.MaterialOverride ?? mi.Mesh.SurfaceGetMaterial(0)) switch
                {
                    ShaderMaterial sm => System.IO.Path.GetFileNameWithoutExtension(sm.Shader?.ResourcePath ?? "shader"),
                    BaseMaterial3D => "standard",
                    null => "none",
                    var m => m.GetClass(),
                };
                string name = mi.Name.ToString();
                int cut = 0;
                while (cut < name.Length && !char.IsDigit(name[cut]) && name[cut] != '@') cut++;
                string key = $"{mi.GetParent()?.Name.ToString().TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')}/{name[..cut]} {mi.Mesh.GetClass()} {mat}{(mi.MaterialOverlay != null || mi.Mesh.GetSurfaceCount() > 1 ? " +extra" : "")}";
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
            foreach (Node c in n.GetChildren()) Walk(c);
        }
        Walk(_root);
        return string.Join('\n', counts.OrderByDescending(k => k.Value).Take(top).Select(k => $"BENCH NODES {k.Value,5}  {k.Key}"));
    }
}
