using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Hive's small drones and turrets, their shots, and the "+" over a healed player (Q-220). Both bodies are stand-ins built from
/// primitives (style guide: an oval body, two round wings, a short sting); the band in the player's colour says whose it is.
/// </summary>
public sealed partial class WorldView
{
    private static readonly Color Honey = new("#B98B57"), Shell = new("#6B5138"), Wing = new("#9C9284");
    private readonly Mesh _smallBody = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 12, Rings = 6 };
    private readonly Mesh _smallWing = new TorusMesh { InnerRadius = 0.62f, OuterRadius = 1f, Rings = 14, RingSegments = 5 };
    private readonly Mesh _smallRod = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 10, Rings = 1 };
    private readonly Dictionary<Color, StandardMaterial3D> _droneToon = [];

    /// <summary>Where each small drone or turret last shot (kind × 64 + owner × 8 + slot).</summary>
    private readonly Dictionary<int, Vector3> _droneAim = [];
    private readonly double[] _nextHealMote = new double[SimConstants.MaxPlayers];

    private StandardMaterial3D Toon(Color c)
    {
        if (!_droneToon.TryGetValue(c, out StandardMaterial3D? m))
            _droneToon[c] = m = new StandardMaterial3D { AlbedoColor = c, DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled };
        return m;
    }

    /// <summary>A part of a drone body, made once per node (nodes are pooled per kind, so each keeps its parts).</summary>
    private static void Part(Node3D parent, Mesh mesh, Material material, Vector3 at, Vector3 size, Vector3 turn = default) =>
        parent.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at, Scale = size, RotationDegrees = turn });

    private Vector3 DroneAim(in DeployableState d, Vector3 fallback)
    {
        Vector3 aim = _droneAim.TryGetValue(d.Kind * 64 + d.CopyKey, out Vector3 last) ? last : fallback;
        return aim.LengthSquared() > 1e-6f ? aim.Normalized() : Vector3.Forward;
    }

    private void PlaceSmallDrone(World w, MeshInstance3D node, in DeployableState d, float a)
    {
        node.Mesh = null;
        if (node.GetChildCount() == 0)
        {
            Part(node, _smallBody, Toon(Honey), Vector3.Zero, new Vector3(0.3f, 0.26f, 0.46f));
            Part(node, _smallWing, Toon(Wing), new Vector3(-0.27f, 0.08f, 0.02f), new Vector3(0.19f, 0.19f, 0.19f));
            Part(node, _smallWing, Toon(Wing), new Vector3(0.27f, 0.08f, 0.02f), new Vector3(0.19f, 0.19f, 0.19f));
            Part(node, _smallRod, Toon(Shell), new Vector3(0f, -0.02f, -0.3f), new Vector3(0.07f, 0.2f, 0.07f), new Vector3(90f, 0f, 0f));
            Part(node, _smallRod, Toon(PlayerColors[d.Owner]), new Vector3(0f, 0f, 0.05f), new Vector3(0.33f, 0.1f, 0.29f), new Vector3(90f, 0f, 0f));
        }
        ((MeshInstance3D)node.GetChild(4)).MaterialOverride = Toon(PlayerColors[d.Owner]); // a pooled node can change hands
        node.Visible = w.IsActive(d.Owner) && w.DronesAwake(d.Owner);
        (float ox, float oy) = w.Position(d.Owner);
        float bob = 0.07f * MathF.Sin((float)_time * 4.3f + d.CopyKey * 1.7f);
        node.Transform = new Transform3D(Basis.LookingAt(DroneAim(d, new Vector3(d.X - ox, 0f, -(d.Y - oy))), Vector3.Up), new Vector3(d.X, DroneHeight + bob, -d.Y));
    }

    private const float DroneHeight = 1.35f;

    private void PlacePodTurret(World w, MeshInstance3D node, in DeployableState d, float a)
    {
        node.Mesh = null;
        if (node.GetChildCount() == 0)
        {
            Part(node, _smallRod, Toon(Shell), new Vector3(0f, 0.1f, 0f), new Vector3(0.62f, 0.2f, 0.62f));
            Part(node, _smallRod, Toon(PlayerColors[d.Owner]), new Vector3(0f, 0.24f, 0f), new Vector3(0.5f, 0.09f, 0.5f));
            Part(node, _smallBody, Toon(Honey), new Vector3(0f, 0.42f, 0f), new Vector3(0.42f, 0.38f, 0.46f));
            Part(node, _smallRod, Toon(Shell), new Vector3(0f, 0.44f, -0.34f), new Vector3(0.12f, 0.36f, 0.12f), new Vector3(90f, 0f, 0f));
        }
        ((MeshInstance3D)node.GetChild(1)).MaterialOverride = Toon(PlayerColors[d.Owner]);
        node.Visible = w.IsActive(d.Owner) && w.DronesAwake(d.Owner);
        float left = d.Life > 0 ? Math.Clamp(d.Life / 20f, 0f, 1f) : 1f; // sinks away in its last third of a second
        node.Transform = new Transform3D(Basis.LookingAt(DroneAim(d, Vector3.Forward), Vector3.Up), new Vector3(d.X, -0.6f * (1f - left), -d.Y));
    }

    /// <summary>A thin bolt from the drone to what it hit, in the element it carries, else its owner's colour; the drone turns to face it.</summary>
    private void DroneShot(World w, in SimEvent e)
    {
        float height = DroneHeight;
        for (int k = 0; k < w.Deployables.KindCount; k++)
        {
            if (w.Content.DeployableKinds[k].Def.Drone is not DroneDef gun) continue;
            foreach (DeployableState d in w.Deployables.Of(k))
                if (d.Owner == e.Owner && MathF.Abs(d.X - e.X) < 1e-3f && MathF.Abs(d.Y - e.Y) < 1e-3f)
                {
                    _droneAim[k * 64 + d.CopyKey] = new Vector3(e.DX - e.X, 0f, -(e.DY - e.Y));
                    if (gun.Orbit <= 0f) height = 0.45f;
                }
        }
        Color tint = e.Flags >= 0 ? new Color(w.Content.Elements[e.Flags].Color) : PlayerColors[e.Owner].Lerp(Colors.White, 0.35f);
        AddStreak(e.X, e.Y, e.DX, e.DY, tint, 0.07f, 0.09, new Vector3(e.X, height, -e.Y));
    }

    /// <summary>One rising "+" over a player an effect healed, at most two a second, so steady healing doesn't rain them.</summary>
    private void HealedMote(in SimEvent e)
    {
        if (e.Owner < 0 || _time < _nextHealMote[e.Owner]) return;
        _nextHealMote[e.Owner] = _time + 0.5;
        Mote(new Vector3(e.X + 0.3f, 1.2f, -e.Y), new Color("#5FD6C0"), 0f, e.Amount >= 2f ? $"+{e.Amount:0}" : "+"); // a big heal says how big
    }
}
