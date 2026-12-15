using System;
using System.Collections.Generic;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Objective props from presentation data (M6 B4; rule 9). <b>Remnants</b>: an enemy whose entry names a
/// <see cref="PresentationEntry.Remnant"/> leaves that model where it died until the wave ends (the spawn vent's shutter,
/// asset-list §1: it drops into place over 6 frames). <b>Sites</b>: a wave's entry (<c>presentation/waves/*.json</c>)
/// can put a model on its objective zones of a given radius, hidden while a named enemy stands there (the Lockdown
/// terminals: dark until lit, when the lit terminal enemy takes the spot). Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private readonly Dictionary<int, (int Def, float X, float Y)> _remnantWatch = [];
    private readonly Dictionary<int, (int Def, float X, float Y)> _remnantSeen = [];
    private readonly List<(MeshInstance3D Node, double Born, float Scale)> _remnants = [];
    private readonly List<MeshInstance3D> _sites = [];
    private string? _propsWave;
    private readonly Dictionary<int, int> _stageSeen = [];
    private readonly Dictionary<int, double> _propFlashUntil = [];
    private readonly List<(MeshInstance3D Node, Vector3 Velocity, double Born, double Life)> _chips = [];
    private readonly List<(MeshInstance3D Node, StandardMaterial3D Material, double Born)> _steam = [];
    private StandardMaterial3D? _chipMat;

    /// <summary>A prop's own white flash (a vent's stage break), separate from the hit flash.</summary>
    private bool PropFlash(int enemyId) => _propFlashUntil.TryGetValue(enemyId, out double until) && _time < until;

    private void RenderProps(World w)
    {
        WaveView? wave = w.Wave;
        // Remnants last for the wave (or, with no wave running, e.g. the demo and debug spawns, until one starts).
        bool running = wave is null || wave.Value.Status == ObjectiveStatus.Running;
        string? waveId = wave is null ? "" : running ? wave.Value.Id : null;
        if (waveId != _propsWave)
        {
            foreach ((MeshInstance3D node, _, _) in _remnants) node.QueueFree();
            _remnants.Clear();
            _remnantWatch.Clear();
            _stageSeen.Clear();
            _propFlashUntil.Clear();
            _propsWave = waveId;
        }
        // Remnants: an enemy with a remnant model that vanished while its wave is still running died there.
        _remnantSeen.Clear();
        foreach (EnemyState e in w.Enemies)
            if (Presentation.Entry(_content.EnemyList[e.Def].Id)?.Remnant != null) _remnantSeen[e.Id] = (e.Def, e.X, e.Y);
        if (running)
            foreach ((int id, (int def, float x, float y)) in _remnantWatch)
            {
                if (_remnantSeen.ContainsKey(id)) continue;
                PresentationEntry pe = Presentation.Entry(_content.EnemyList[def].Id)!;
                if (Presentation.MeshAt(pe.Remnant!, pe.Id) is not Mesh mesh) continue;
                float sc = _enemyScale[def] * pe.Scale;
                var node = new MeshInstance3D { Mesh = mesh, Position = new Vector3(x, 0.5f, -y), Scale = new Vector3(sc, sc, sc) };
                _root.AddChild(node);
                _remnants.Add((node, _time, sc));
                if (pe.RemnantRing > 0f) AddFlash(x, y, pe.RemnantRing, new Color(1f, 1f, 1f, 0.8f), 0.25); // the shutter's dust ring
                if (pe.RemnantSteam) AddSteam(x, y);
            }
        _remnantWatch.Clear();
        foreach (var kv in _remnantSeen) _remnantWatch[kv.Key] = kv.Value;
        foreach ((MeshInstance3D node, double born, _) in _remnants)
        {
            float t = Math.Clamp((float)((_time - born) / (6.0 / 60.0)), 0f, 1f); // the shutter slams down in 6 frames
            node.Position = new Vector3(node.Position.X, 0.5f * (1f - t), node.Position.Z);
        }

        // Stage breaks: a 2-frame white flash on the prop and a few grey chips thrown about 1 m (asset-list §1).
        foreach (EnemyState e in w.Enemies)
        {
            PresentationEntry? pe = Presentation.Entry(_content.EnemyList[e.Def].Id);
            if (pe?.Stages == null) continue;
            float frac = e.MaxHp > 0f ? e.Hp / e.MaxHp : 1f;
            int stage = 0;
            foreach (StageDef st in pe.Stages) if (frac < st.Below) stage++;
            if (_stageSeen.TryGetValue(e.Id, out int before) && stage > before)
            {
                _propFlashUntil[e.Id] = _time + 2.0 / 60.0;
                AddChips(e.X, e.Y, pe.StageChips, e.Id * 31 + stage);
            }
            _stageSeen[e.Id] = stage;
        }
        UpdateChipsAndSteam();

        // Sites: the wave's site models on its objective zones of the given radius, unless that enemy stands there.
        int used = 0;
        if (wave is WaveView wv && Presentation.Entry(wv.Id)?.Sites is { } sites)
            foreach (SiteDef site in sites)
            {
                if (Presentation.MeshAt(site.Model, wv.Id) is not Mesh mesh) continue;
                foreach (ObjectiveZone z in w.ObjectiveZones)
                {
                    if (MathF.Abs(z.Radius - site.Radius) > 0.05f || Occupied(w, z.X, z.Y, site.Unless)) continue;
                    if (used == _sites.Count)
                    {
                        var node = new MeshInstance3D();
                        _root.AddChild(node);
                        _sites.Add(node);
                    }
                    MeshInstance3D m = _sites[used++];
                    m.Mesh = mesh;
                    m.Visible = true;
                    m.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(site.Scale, site.Scale, site.Scale)), new Vector3(z.X, 0f, -z.Y));
                }
            }
        for (int k = used; k < _sites.Count; k++) _sites[k].Visible = false;
    }

    private void AddChips(float x, float y, int count, int seed)
    {
        _chipMat ??= new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.44f, 0.48f), DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon };
        var rng = new Random(seed);
        for (int i = 0; i < count; i++)
        {
            float a = (float)(rng.NextDouble() * Mathf.Tau), sp = 1.6f + (float)rng.NextDouble() * 1.2f;
            var node = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 0.08f, 0.1f) }, MaterialOverride = _chipMat, Position = new Vector3(x, 0.35f, -y) };
            _root.AddChild(node);
            _chips.Add((node, new Vector3(MathF.Cos(a) * sp, 3.2f + (float)rng.NextDouble(), MathF.Sin(a) * sp), _time, 0.6));
        }
    }

    private void AddSteam(float x, float y)
    {
        var mat = new StandardMaterial3D { AlbedoColor = new Color(1f, 1f, 1f, 0.5f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        var node = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 12, Rings = 6 }, MaterialOverride = mat, Position = new Vector3(x, 0.3f, -y),
                                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _root.AddChild(node);
        _steam.Add((node, mat, _time));
    }

    /// <summary>Chips fly and fall (gone after 0.6 s); steam puffs rise, grow and fade over 0.5 s.</summary>
    private void UpdateChipsAndSteam()
    {
        for (int i = _chips.Count - 1; i >= 0; i--)
        {
            (MeshInstance3D node, Vector3 v0, double born, double life) = _chips[i];
            float t = (float)(_time - born);
            if (t > life) { node.QueueFree(); _chips.RemoveAt(i); continue; }
            Vector3 start = node.HasMeta("start") ? (Vector3)node.GetMeta("start") : node.Position;
            if (!node.HasMeta("start")) node.SetMeta("start", start);
            node.Position = new Vector3(start.X + v0.X * t, MathF.Max(0.04f, start.Y + v0.Y * t - 6f * t * t), start.Z + v0.Z * t);
            node.Rotation = new Vector3(t * 9f, t * 7f, 0f);
        }
        for (int i = _steam.Count - 1; i >= 0; i--)
        {
            (MeshInstance3D node, StandardMaterial3D mat, double born) = _steam[i];
            float t = (float)((_time - born) / 0.5);
            if (t > 1f) { node.QueueFree(); _steam.RemoveAt(i); continue; }
            float s = 0.5f + 1.5f * t;
            node.Scale = new Vector3(s, s * 0.7f, s);
            node.Position = new Vector3(node.Position.X, 0.3f + 0.9f * t, node.Position.Z);
            mat.AlbedoColor = new Color(1f, 1f, 1f, 0.5f * (1f - t));
        }
    }

    private bool Occupied(World w, float x, float y, string? enemyId)
    {
        if (enemyId == null) return false;
        foreach (EnemyState e in w.Enemies)
            if (_content.EnemyList[e.Def].Id == enemyId && (e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y) < 1f) return true;
        return false;
    }
}
