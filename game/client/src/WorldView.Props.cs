using System;
using System.Collections.Generic;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;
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
            }
        _remnantWatch.Clear();
        foreach (var kv in _remnantSeen) _remnantWatch[kv.Key] = kv.Value;
        foreach ((MeshInstance3D node, double born, _) in _remnants)
        {
            float t = Math.Clamp((float)((_time - born) / (6.0 / 60.0)), 0f, 1f); // the shutter slams down in 6 frames
            node.Position = new Vector3(node.Position.X, 0.5f * (1f - t), node.Position.Z);
        }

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

    private bool Occupied(World w, float x, float y, string? enemyId)
    {
        if (enemyId == null) return false;
        foreach (EnemyState e in w.Enemies)
            if (_content.EnemyList[e.Def].Id == enemyId && (e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y) < 1f) return true;
        return false;
    }
}
