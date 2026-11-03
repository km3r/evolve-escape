using System;
using Evolve.Sim;
using Godot;

namespace EvolveGodot;

/// <summary>
/// Draws a <see cref="World"/>. Read-only: it never changes sim state.
/// Enemies and projectiles are one MultiMesh each (GPU instancing). Their per-instance data is written
/// into a float buffer and uploaded in one call per frame, which avoids a C#-to-engine call per entity.
/// Sim (x, y) maps to Godot (x, 0, -y): sim +y is "up" on screen, away from the camera.
/// </summary>
public sealed class WorldView
{
    public static readonly Color[] PlayerColors =
    {
        new(0.25f, 0.55f, 1.0f), new(1.0f, 0.62f, 0.15f), new(0.3f, 0.9f, 0.4f), new(0.82f, 0.4f, 1.0f),
    };

    private const int Stride = 16; // 12 floats transform (3x4, row-major) + 4 floats (custom data or color)
    private const float EnemyHeight = 0.5f;
    private const float ProjectileHeight = 0.6f;

    public readonly Camera3D Camera;
    public readonly DirectionalLight3D Sun;
    public int EnemyCapacity => _enemyCap;
    public int VisibleEnemies => _enemyMM.VisibleInstanceCount;

    private readonly MultiMesh _enemyMM;
    private readonly MultiMesh _projMM;
    private float[] _enemyBuf = Array.Empty<float>();
    private float[] _projBuf = Array.Empty<float>();
    private int _enemyCap, _projCap;
    private readonly MeshInstance3D[] _players = new MeshInstance3D[World.MaxPlayers];
    private readonly MeshInstance3D[] _arrows = new MeshInstance3D[World.MaxPlayers];
    private readonly StandardMaterial3D[] _arrowMats = new StandardMaterial3D[World.MaxPlayers];
    private readonly float _enemyMaxHp;

    public WorldView(Node3D parent, World world, bool shadows)
    {
        SimConfig c = world.Config;
        _enemyMaxHp = c.EnemyMaxHp;

        // Environment and light
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.08f, 0.09f, 0.11f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.75f, 0.8f, 0.9f),
            AmbientLightEnergy = 0.45f,
        };
        parent.AddChild(new WorldEnvironment { Environment = env });

        Sun = new DirectionalLight3D { ShadowEnabled = shadows, LightEnergy = 1.1f, DirectionalShadowMaxDistance = 90f };
        parent.AddChild(Sun);
        Sun.RotationDegrees = new Vector3(-58f, 28f, 0f);

        // Camera: fixed, frames the whole arena (the spike arena is one screen).
        Camera = new Camera3D { Fov = 45f, Current = true };
        parent.AddChild(Camera);
        Camera.LookAtFromPosition(new Vector3(0f, 47f, 28f), new Vector3(0f, 0f, 2.5f), Vector3.Up);

        // Ground
        var ground = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(c.ArenaWidth, c.ArenaHeight) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.26f, 0.2f), Roughness = 1f },
        };
        parent.AddChild(ground);

        // Obstacles
        var wallMat = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.42f, 0.38f), Roughness = 0.9f };
        foreach (RectObstacle o in c.Obstacles)
        {
            float w = o.MaxX - o.MinX, h = o.MaxY - o.MinY;
            var box = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, 1.6f, h) }, MaterialOverride = wallMat };
            parent.AddChild(box);
            box.Position = new Vector3((o.MinX + o.MaxX) * 0.5f, 0.8f, -(o.MinY + o.MaxY) * 0.5f);
        }

        // Enemies: low-poly capsule with a vertex-shader walk cycle
        var enemyMesh = new CapsuleMesh { Radius = c.EnemyRadius, Height = 1.0f, RadialSegments = 8, Rings = 2 };
        enemyMesh.Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/enemy.gdshader") };
        _enemyMM = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = enemyMesh,
        };
        // Fixed bounds so Godot doesn't recompute them from every instance each frame.
        _enemyMM.CustomAabb = new Aabb(new Vector3(-c.ArenaWidth, -1f, -c.ArenaHeight), new Vector3(c.ArenaWidth * 2f, 4f, c.ArenaHeight * 2f));
        parent.AddChild(new MultiMeshInstance3D { Multimesh = _enemyMM });

        // Projectiles: small unshaded spheres tinted by owner
        var projMesh = new SphereMesh { Radius = 0.16f, Height = 0.32f, RadialSegments = 6, Rings = 3 };
        projMesh.Material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
        };
        _projMM = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = projMesh,
        };
        _projMM.CustomAabb = _enemyMM.CustomAabb;
        parent.AddChild(new MultiMeshInstance3D { Multimesh = _projMM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        EnsureEnemyCapacity(Math.Max(256, c.Mode == SpawnMode.Stress ? c.StressEnemyTarget : 512));
        EnsureProjectileCapacity(Math.Max(512, c.Mode == SpawnMode.Stress ? c.StressProjectileTarget + 256 : 1024));

        // Players: colored capsule + aim arrow
        for (int p = 0; p < World.MaxPlayers; p++)
        {
            var mat = new StandardMaterial3D { AlbedoColor = PlayerColors[p] };
            var body = new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = c.PlayerRadius, Height = 1.5f, RadialSegments = 10, Rings = 2 },
                MaterialOverride = mat,
                Visible = false,
            };
            parent.AddChild(body);
            _players[p] = body;

            _arrowMats[p] = new StandardMaterial3D { AlbedoColor = PlayerColors[p].Lightened(0.4f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
            var arrow = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.14f, 1.1f) }, MaterialOverride = _arrowMats[p] };
            body.AddChild(arrow);
            _arrows[p] = arrow;
        }
    }

    public void SetShadows(bool on) => Sun.ShadowEnabled = on;

    /// <summary>Draw the world, interpolating between the previous and current tick by <paramref name="alpha"/> (0..1).</summary>
    public void Render(World w, float alpha)
    {
        RenderEnemies(w, alpha);
        RenderProjectiles(w, alpha);
        RenderPlayers(w, alpha);
    }

    private void RenderEnemies(World w, float a)
    {
        int n = w.EnemyCount;
        EnsureEnemyCapacity(n);
        float[] b = _enemyBuf;
        float[] x = w.EnemyX, y = w.EnemyY, px = w.EnemyPrevX, py = w.EnemyPrevY, hp = w.EnemyHp;
        int[] id = w.EnemyId;
        float invMax = 1f / _enemyMaxHp;

        for (int i = 0; i < n; i++)
        {
            float cx = px[i] + (x[i] - px[i]) * a;
            float cy = py[i] + (y[i] - py[i]) * a;
            float dx = x[i] - px[i], dy = y[i] - py[i];
            float d2 = dx * dx + dy * dy;
            float fx = 0f, fz = 1f;
            if (d2 > 1e-8f)
            {
                float inv = 1f / MathF.Sqrt(d2);
                fx = dx * inv;
                fz = -dy * inv;
            }

            // Basis columns: X = (fz, 0, -fx), Y = up, Z = forward (fx, 0, fz). Written row by row.
            int o = i * Stride;
            b[o + 0] = fz; b[o + 1] = 0f; b[o + 2] = fx; b[o + 3] = cx;
            b[o + 4] = 0f; b[o + 5] = 1f; b[o + 6] = 0f; b[o + 7] = EnemyHeight;
            b[o + 8] = -fx; b[o + 9] = 0f; b[o + 10] = fz; b[o + 11] = -cy;
            // Custom data: walk phase from the stable id (golden-ratio spread), damage tint.
            b[o + 12] = (id[i] * 0.618034f) % 1f;
            b[o + 13] = (1f - hp[i] * invMax) * 0.7f;
            b[o + 14] = 0f;
            b[o + 15] = 0f;
        }

        RenderingServer.MultimeshSetBuffer(_enemyMM.GetRid(), b);
        _enemyMM.VisibleInstanceCount = n;
    }

    private void RenderProjectiles(World w, float a)
    {
        int n = w.ProjectileCount;
        EnsureProjectileCapacity(n);
        float[] b = _projBuf;
        float[] x = w.ProjX, y = w.ProjY, px = w.ProjPrevX, py = w.ProjPrevY;
        byte[] owner = w.ProjOwner;

        for (int i = 0; i < n; i++)
        {
            float cx = px[i] + (x[i] - px[i]) * a;
            float cy = py[i] + (y[i] - py[i]) * a;
            Color col = PlayerColors[owner[i]];
            int o = i * Stride;
            b[o + 0] = 1f; b[o + 1] = 0f; b[o + 2] = 0f; b[o + 3] = cx;
            b[o + 4] = 0f; b[o + 5] = 1f; b[o + 6] = 0f; b[o + 7] = ProjectileHeight;
            b[o + 8] = 0f; b[o + 9] = 0f; b[o + 10] = 1f; b[o + 11] = -cy;
            b[o + 12] = col.R; b[o + 13] = col.G; b[o + 14] = col.B; b[o + 15] = 1f;
        }

        RenderingServer.MultimeshSetBuffer(_projMM.GetRid(), b);
        _projMM.VisibleInstanceCount = n;
    }

    private void RenderPlayers(World w, float a)
    {
        for (int p = 0; p < World.MaxPlayers; p++)
        {
            MeshInstance3D body = _players[p];
            bool active = w.PlayerActive[p];
            body.Visible = active;
            if (!active) continue;

            float cx = w.PlayerPrevX[p] + (w.PlayerX[p] - w.PlayerPrevX[p]) * a;
            float cy = w.PlayerPrevY[p] + (w.PlayerY[p] - w.PlayerPrevY[p]) * a;
            bool isOut = w.PlayerOut[p];
            body.Position = new Vector3(cx, isOut ? 0.15f : 0.75f, -cy);
            body.Scale = isOut ? new Vector3(1f, 0.2f, 1f) : Vector3.One; // flattened while out until wave end

            // Aim arrow: bright while the stick is held, dim while idle (aimed weapon is on fallback).
            float ax = w.PlayerAimX[p], az = -w.PlayerAimY[p];
            MeshInstance3D arrow = _arrows[p];
            arrow.Visible = !isOut;
            arrow.Basis = new Basis(new Vector3(az, 0f, -ax), Vector3.Up, new Vector3(ax, 0f, az));
            arrow.Position = new Vector3(ax * 1.1f, 0.1f, az * 1.1f);
            _arrowMats[p].AlbedoColor = w.PlayerAiming[p] ? PlayerColors[p].Lightened(0.55f) : PlayerColors[p].Darkened(0.4f);
        }
    }

    private void EnsureEnemyCapacity(int n)
    {
        if (n <= _enemyCap) return;
        _enemyCap = NextPow2(n);
        _enemyMM.InstanceCount = _enemyCap;
        _enemyBuf = new float[_enemyCap * Stride];
    }

    private void EnsureProjectileCapacity(int n)
    {
        if (n <= _projCap) return;
        _projCap = NextPow2(n);
        _projMM.InstanceCount = _projCap;
        _projBuf = new float[_projCap * Stride];
    }

    private static int NextPow2(int n)
    {
        int p = 1;
        while (p < n) p <<= 1;
        return p;
    }
}
