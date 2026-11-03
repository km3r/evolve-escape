using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Greybox renderer for the M0 world: players, enemies and projectiles as simple shapes. Read-only: never changes the sim.
/// Every enemy and projectile uses the greybox fallback look (no presentation data yet, ADR-0003 §8).
/// Replaced by the instanced renderer in M0 Issue 10. Sim (x, y) maps to Godot (x, 0, -y).
/// </summary>
public sealed class WorldView
{
    private static readonly Color[] PlayerColors = [new(0.25f, 0.55f, 1f), new(1f, 0.62f, 0.15f), new(0.3f, 0.9f, 0.4f), new(0.82f, 0.4f, 1f)];

    private readonly Node3D _root;
    private readonly MeshInstance3D[] _players = new MeshInstance3D[SimConstants.MaxPlayers];
    private readonly List<MeshInstance3D> _enemies = [];
    private readonly List<MeshInstance3D> _projectiles = [];
    private readonly Mesh _enemyMesh = new CapsuleMesh { Radius = 0.4f, Height = 1.0f, RadialSegments = 8, Rings = 2 };
    private readonly Mesh _projectileMesh = new SphereMesh { Radius = 0.15f, Height = 0.3f, RadialSegments = 6, Rings = 3 };
    private readonly Material _enemyMat = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.27f, 0.22f) };
    private readonly Material _projectileMat = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.95f, 0.6f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

    public Camera3D Camera { get; }

    public WorldView(Node3D root)
    {
        _root = root;
        root.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.08f, 0.09f, 0.11f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.8f, 0.85f, 0.9f),
                AmbientLightEnergy = 0.5f,
            },
        });
        var sun = new DirectionalLight3D();
        root.AddChild(sun);
        sun.RotationDegrees = new Vector3(-60f, 30f, 0f);

        // Placeholder camera; the style-guide camera (fit-to-players, hard wall) is M0 Issue 9.
        Camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 28.6f, Current = true };
        root.AddChild(Camera);
        Camera.RotationDegrees = new Vector3(-60f, 0f, 0f);
        Camera.Position = new Vector3(0f, 25f, 14.4f);

        root.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(46f, 33f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.25f, 0.21f) },
        });

        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _players[p] = new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.5f, Height = 1.5f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = PlayerColors[p] },
                Visible = false,
            };
            root.AddChild(_players[p]);
        }
    }

    public void Render(World world, float alpha)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _players[p].Visible = world.IsActive(p);
            if (!world.IsActive(p)) continue;
            var (px, py) = world.PreviousPosition(p);
            var (x, y) = world.Position(p);
            _players[p].Position = new Vector3(Lerp(px, x, alpha), 0.75f, -Lerp(py, y, alpha));
        }

        System.ReadOnlySpan<EnemyState> enemies = world.Enemies;
        Ensure(_enemies, enemies.Length, _enemyMesh, _enemyMat);
        for (int i = 0; i < _enemies.Count; i++)
        {
            bool on = i < enemies.Length;
            _enemies[i].Visible = on;
            if (on) _enemies[i].Position = new Vector3(Lerp(enemies[i].PrevX, enemies[i].X, alpha), 0.5f, -Lerp(enemies[i].PrevY, enemies[i].Y, alpha));
        }

        System.ReadOnlySpan<ProjectileState> shots = world.Projectiles;
        Ensure(_projectiles, shots.Length, _projectileMesh, _projectileMat);
        for (int i = 0; i < _projectiles.Count; i++)
        {
            bool on = i < shots.Length;
            _projectiles[i].Visible = on;
            if (on) _projectiles[i].Position = new Vector3(Lerp(shots[i].PrevX, shots[i].X, alpha), 0.6f, -Lerp(shots[i].PrevY, shots[i].Y, alpha));
        }
    }

    private void Ensure(List<MeshInstance3D> pool, int count, Mesh mesh, Material mat)
    {
        while (pool.Count < count)
        {
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat };
            _root.AddChild(node);
            pool.Add(node);
        }
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
