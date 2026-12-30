using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Leeches, wells and burning trails (Q-210, batch 3): the deployable renderers <c>leech</c> (a fat worm that arcs onto its
/// host and rides it) and <c>fuse</c> (an ember that swells until it goes up), and the inward pull of a gathering lob.
/// Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private const float WellSeconds = 0.3f;
    private Mesh? _leechMesh, _emberMesh, _leechRing;
    private readonly Dictionary<int, StandardMaterial3D> _leechSkin = [];

    /// <summary>
    /// A leech: an arc through the air while it jumps, then on its host's back, pulsing with each bite. Its body is flesh
    /// coloured (or its weapon's element), the band around it its owner's colour.
    /// </summary>
    private void PlaceLeech(World w, MeshInstance3D node, in DeployableState d, float a)
    {
        node.Mesh = _leechMesh ??= new CapsuleMesh { Radius = 0.15f, Height = 0.56f, RadialSegments = 8, Rings = 3 };
        bool plain = !Array.Exists(_content.WeaponList[d.Weapon].Tags, t => t.StartsWith("element:", StringComparison.Ordinal));
        int key = plain ? -1 : d.Weapon;
        if (!_leechSkin.TryGetValue(key, out StandardMaterial3D? skin))
            _leechSkin[key] = skin = new StandardMaterial3D { AlbedoColor = plain ? new Color(0.42f, 0.86f, 0.74f) : Core(d.Owner, d.Weapon).Lerp(new Color(0.2f, 0.3f, 0.15f), 0.35f), Roughness = 0.35f };
        node.MaterialOverride = skin;
        if (node.GetChildCount() == 0)
            node.AddChild(new MeshInstance3D
            {
                Mesh = _leechRing ??= new TorusMesh { InnerRadius = 0.125f, OuterRadius = 0.19f, Rings = 10, RingSegments = 4 },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, 0.09f, 0f),
            });
        ((MeshInstance3D)node.GetChild(0)).MaterialOverride = DroneMaterial(d.Owner);
        bool flying = d.Target >= 0 && d.Elapsed < d.Duration;
        // Two on one host sit apart. Life goes down as the tick goes up, so their sum is a steady number per leech.
        float side = d.CopyKey * 1.7f + (d.Life + w.Tick) % 7 * 2.4f, wriggle = 0.18f * MathF.Sin((float)_time * 9f + side);
        float bite = d.Target >= 0 && !flying ? Math.Clamp(1f - (BiteTicksOf(d) - d.ArmTicks + a) / 8f, 0f, 1f) : 0f;
        Vector3 at;
        Basis turn;
        if (flying)
        {
            float t = Math.Clamp((d.Elapsed + a) / d.Duration, 0f, 1f);
            var way = new Vector3(d.X - d.FromX, 0f, -(d.Y - d.FromY));
            at = new Vector3(d.X, 0.35f + 1.1f * 4f * t * (1f - t), -d.Y);
            turn = way.LengthSquared() > 1e-5f ? Basis.LookingAt(way.Normalized(), Vector3.Up) * new Basis(Vector3.Right, -Mathf.Pi * 0.5f + (t - 0.5f) * 1.6f) : Basis.Identity;
        }
        else
        {
            bool riding = d.Target >= 0;
            // On top of its host, whatever its size: the camera looks down, so a leech on the flank would be hidden.
            float size = riding && w.FindEnemy(d.Target) is EnemyState host ? _content.EnemyList[host.Def].Stats.Radius : 0.4f, off = 0.12f + 0.4f * size;
            at = new Vector3(d.X + (riding ? off * MathF.Cos(side) : 0f), riding ? 0.45f + 1.9f * size : 0.15f, -d.Y + (riding ? off * MathF.Sin(side) : 0f));
            turn = new Basis(Vector3.Up, -side + wriggle) * new Basis(Vector3.Forward, Mathf.Pi * 0.5f - 0.35f);
        }
        node.Transform = new Transform3D(turn * Basis.FromScale(new Vector3(1f + 0.5f * bite, 1f - 0.2f * bite, 1f + 0.5f * bite)), at);
    }

    private static int BiteTicksOf(in DeployableState d) => d.Data is Evolve.Core.Weapons.LeechParams p ? p.BiteTicks : 30;

    /// <summary>A charge on the trail: an ember on the floor that swells and brightens until it bursts.</summary>
    private void PlaceFuse(World w, MeshInstance3D node, in DeployableState d, float a)
    {
        node.Mesh = _emberMesh ??= new SphereMesh { Radius = 0.12f, Height = 0.16f, RadialSegments = 8, Rings = 4 };
        node.MaterialOverride = CoreMaterial(d.Owner, d.Weapon);
        float t = Math.Clamp((d.Elapsed + a) / MathF.Max(1f, d.Duration), 0f, 1f);
        node.Transform = new Transform3D(Basis.FromScale(Vector3.One * (0.5f + 1.1f * t * t)), new Vector3(d.X, 0.08f, -d.Y));
    }

    /// <summary>A gathering lob lands (Gravity Gun, Storm Well, Vacuum): rings close in on the middle while the pack slides there.</summary>
    private void DrawWell(in SimEvent e, Color core)
    {
        float radius = -e.Amount, x = e.X, y = e.Y;
        var mesh = new ImmediateMesh();
        StandardMaterial3D mat = StreakMaterial(Colors.White);
        Color edge = core.Lerp(Colors.White, 0.25f);
        AddFx(FxMesh(mesh, mat), WellSeconds, (_, t) =>
        {
            mesh.ClearSurfaces();
            mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            const int arms = 14;
            for (int k = 0; k < arms; k++)
            {
                // Curved strokes running inward, each a little behind the last.
                float at = Math.Clamp(t * 1.35f - (k % 3) * 0.1f, 0f, 1f), r = radius * (1f - at * at), tail = MathF.Min(radius, r + radius * 0.3f * (1f - at * 0.5f));
                float turn = Mathf.Tau * k / arms + at * 0.9f;
                var inner = new Vector3(x + r * MathF.Cos(turn), 0.09f, -y + r * MathF.Sin(turn));
                var outer = new Vector3(x + tail * MathF.Cos(turn - 0.22f), 0.09f, -y + tail * MathF.Sin(turn - 0.22f));
                Vector3 way = inner - outer;
                if (way.LengthSquared() < 1e-5f) continue;
                Vector3 half = Vector3.Up.Cross(way.Normalized()) * 0.055f;
                Color tip = edge with { A = 0.9f * (1f - t * t) }, end = edge with { A = 0f };
                foreach ((Vector3 v, Color c) in (ReadOnlySpan<(Vector3, Color)>)[(outer, end), (inner + half, tip), (inner - half, tip)])
                {
                    mesh.SurfaceSetColor(c);
                    mesh.SurfaceAddVertex(v);
                }
            }
            mesh.SurfaceEnd();
        });
    }
}
