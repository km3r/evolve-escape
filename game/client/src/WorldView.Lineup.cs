using System;
using Evolve.Core.Content;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Dev flag <c>--vfx-lineup</c> (M6 B5 art review, display only): a still lineup of every projectile core (with a
/// dual-element halo), the enemy bullet shapes and a crawler wearing each element's status look, drawn with the game's
/// own meshes and materials beside whatever runs. Live play kills enemies too fast to judge statuses.
/// </summary>
public sealed partial class WorldView
{
    public bool VfxLineup { get; set; }
    /// <summary>"elements" (cores, bullets, status looks) or "reactions" (each reaction's burst, re-fired every second).</summary>
    public string VfxLineupPage { get; set; } = "elements";
    private double _lineupFire;
    private bool _lineupBuilt;
    private Node3D? _lineup;

    /// <summary>Keeps the lineup centred on the ground point under the middle of the screen (the camera follows the players).</summary>
    private void FollowLineup()
    {
        if (_lineup == null) return;
        Vector3 from = Camera.GlobalPosition, dir = -Camera.GlobalBasis.Z;
        if (MathF.Abs(dir.Y) < 1e-4f) return;
        Vector3 hit = from + dir * (-from.Y / dir.Y);
        _lineup.Position = new Vector3(hit.X, 0f, hit.Z);
        if (VfxLineupPage == "markers" && _time >= _lineupFire)
        {
            _lineupFire = _time + 1.0;
            for (int i = 0; i < 3; i++) Mote(new Vector3(hit.X - 5f + (i - 1) * 0.35f, 1.0f + 0.15f * i, hit.Z + 2.6f), i == 1 ? new Color("#5FD6C0") : new Color("#F4FFFA"), 0.08f * i);
            AddFlash(hit.X + 5f, -(hit.Z + 2.6f), 1.5f, PlayerColors[0], 0.45);
            AddFlash(hit.X + 5f, -(hit.Z + 2.6f), 0.9f, Colors.White, 0.25);
        }
        if (VfxLineupPage == "reactions" && _time >= _lineupFire)
        {
            _lineupFire = _time + 1.0;
            for (int i = 0; i < _content.Reactions.Count; i++)
            {
                (float lx, float ly) = ReactionSpot(i);
                float wx = hit.X + lx, wy = -hit.Z + ly;
                // Conduct's lineup targets: three points around it (live play re-picks them from the enemies).
                var chain = new System.Collections.Generic.List<Vector3> { new(wx + 1.6f, 0f, -(wy + 0.9f)), new(wx - 1.5f, 0f, -(wy + 1.0f)), new(wx + 0.3f, 0f, -(wy - 1.7f)) };
                ReactionFx(i, wx, wy, null, -1, chain);
            }
        }
    }

    private void BuildLineup()
    {
        _lineupBuilt = true;
        var root = new Node3D { Name = "VfxLineup" };
        _root.AddChild(root);
        _lineup = root;
        if (VfxLineupPage == "markers")
        {
            // Friendly areas, one per element (r 1.6, no glyphs: user B5 r3), along the top; the heal ring + motes and a level-up burst below.
            for (int i = 0; i < _content.Elements.Count; i++)
            {
                float x = -6f + 4f * i, y = 3f;
                MeshInstance3D z = AddGroundEffect(0f, 0f, 1.6f, 1.6f, false, new Color(_content.Elements[i].Color), rectangle: false);
                z.GetParent().RemoveChild(z);
                root.AddChild(z);
                z.Position = new Vector3(x, 0.02f, -y);
                root.AddChild(new Label3D { Text = _content.Elements[i].Display + " area", FontSize = 40, PixelSize = 0.01f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Position = new Vector3(x, 0.05f, -(y - 2.1f)), Modulate = new Color(0.85f, 0.87f, 0.9f) });
            }
            root.AddChild(new Label3D { Text = "heal (2P+ ring, + motes)", FontSize = 40, PixelSize = 0.01f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Position = new Vector3(-5f, 0.05f, 4.6f), Modulate = new Color(0.85f, 0.87f, 0.9f) });
            root.AddChild(new Label3D { Text = "level up", FontSize = 40, PixelSize = 0.01f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Position = new Vector3(5f, 0.05f, 4.6f), Modulate = new Color(0.85f, 0.87f, 0.9f) });
            var ring = FxMesh(new QuadMesh { Size = Vector2.One }, new ShaderMaterial { Shader = _softDisc ??= GD.Load<Shader>("res://shaders/soft_disc.gdshader"), RenderPriority = -1 });
            ((ShaderMaterial)ring.MaterialOverride).SetShaderParameter("tint", new Color(0.96f, 1f, 0.98f, 0.22f));
            ((ShaderMaterial)ring.MaterialOverride).SetShaderParameter("feather", 0.08f);
            ((ShaderMaterial)ring.MaterialOverride).SetShaderParameter("inner", 0.94f);
            ring.RotationDegrees = new Vector3(-90f, 0f, 0f);
            ring.Position = new Vector3(-5f, 0.025f, 2.6f);
            ring.Scale = new Vector3(3.2f, 3.2f, 1f);
            root.AddChild(ring);
            return;
        }
        if (VfxLineupPage == "reactions")
        {
            for (int i = 0; i < _content.Reactions.Count; i++)
            {
                (float lx, float ly) = ReactionSpot(i);
                root.AddChild(new Label3D { Text = _content.Reactions[i].Display, FontSize = 40, PixelSize = 0.012f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Position = new Vector3(lx, 0.05f, -(ly - 2.6f)), Modulate = new Color(0.85f, 0.87f, 0.9f) });
            }
            return;
        }

        // Row 1: cores flying right (+x), neutral first, then each element, then a dual-element shot (cryo core, thermal halo).
        // The dual sample is the first dual-element weapon in the content (its core kind and halo colour).
        int dualWeapon = Array.FindIndex(_weaponHalo, h => h.A > 0f);
        for (int k = 0; k <= _cores.Length; k++)
        {
            bool dual = k == _cores.Length;
            if (dual && dualWeapon < 0) break;
            int kind = dual ? _weaponKind[dualWeapon] : k;
            float x = -4.2f + 1.4f * k, y = 2.2f;
            Color c = kind == 0 ? NeutralCore : new Color(_content.Elements[kind - 1].Color);
            root.AddChild(OneShot(_cores[kind].MM.Mesh, _coreMats2[kind], x, y, c, ProjectileOpacity));
            if (dual) root.AddChild(OneShot(_halo!.MM.Mesh, ProjectileMaterial(0), x, y, _weaponHalo[dualWeapon], ProjectileOpacity));
            Label(root, dual ? _content.WeaponList[dualWeapon].Display : kind == 0 ? "neutral" : _content.Elements[kind - 1].Display, x, y - 0.45f);
        }

        // Row 2: enemy bullets flying right: orb, pill (fast), large orb (heavy).
        var bullets = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = 3 };
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/enemy_bullet.gdshader"), RenderPriority = 5 };
        mat.SetShaderParameter("hostile", HostileColor);
        mat.SetShaderParameter("core", _bullet.Core);
        mat.SetShaderParameter("rim_pixels", _bullet.RimPixels);
        root.AddChild(new MultiMeshInstance3D { Multimesh = bullets, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        (string Name, float Radius, float Aspect)[] kinds = [("orb", 0.2f, 1f), ("pill", 0.2f, _bullet.PillStretch), ("large", MathF.Max(0.4f, _bullet.LargeRadius), 1f)];
        Basis cam = Camera.GlobalBasis;
        for (int i = 0; i < kinds.Length; i++)
        {
            float d = kinds[i].Radius * 2f * 1.15f, x = 2.4f + 1.5f * i;
            bullets.SetInstanceTransform(i, new Transform3D(new Basis(cam.X * d * kinds[i].Aspect, cam.Y * d, cam.Z), new Vector3(x, 0.7f, -0.3f)));
            bullets.SetInstanceCustomData(i, new Color(kinds[i].Aspect, kinds[i].Radius >= _bullet.LargeRadius ? 1f : 0f, 0f, 0f));
            Label(root, kinds[i].Name, x, -0.25f);
        }

        // Row 3: a crawler per status look (none first), at full strength.
        int def = -1;
        for (int e = 0; e < _content.EnemyList.Count; e++) if (_content.EnemyList[e].Id == "enemy/crawler") def = e;
        if (def < 0 || _enemyModel[def] is not Mesh crawler) return;
        PresentationEntry pe = Presentation.Entry("enemy/crawler")!;
        _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        float sc = _enemyScale[def];
        for (int k = 0; k <= _content.Elements.Count; k++)
        {
            float x = -3.2f + 1.6f * k, y = -1.6f;
            var m = new MeshInstance3D { Mesh = crawler, MaterialOverlay = _modelHostileRim };
            root.AddChild(m);
            m.Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Up, Vector3.Back).Scaled(new Vector3(sc, sc, sc)) * pe.Fix, new Vector3(x, pe.YOffset, -y));
            if (k > 0)
            {
                Color c = new(_content.Elements[k - 1].Color);
                m.SetInstanceShaderParameter("status_color", new Color(c.R, c.G, c.B, 1f));
                m.SetInstanceShaderParameter("status_look", (float)LookCode(Presentation.Entry(_content.Elements[k - 1].Id)?.StatusLook));
                m.SetInstanceShaderParameter("status_height", crawler.GetAabb().Size.Y * sc * pe.Scale);
            }
            Label(root, k == 0 ? "no status" : _content.Elements[k - 1].Display, x, y - 0.75f);
        }
    }

    /// <summary>Reaction lineup spots: three across, two rows, clear of the screen centre's player.</summary>
    private static (float X, float Y) ReactionSpot(int i) => (-6f + 6f * (i % 3), i < 3 ? 3.4f : -2.6f);

    private static MultiMeshInstance3D OneShot(Mesh mesh, Material mat, float x, float y, Color c, float alpha, float scale = 1f)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = 1 };
        // Flying +x: basis X = (dz, 0, -dx) = (0, 0, -1), Z = (1, 0, 0).
        mm.SetInstanceTransform(0, new Transform3D(new Basis(new Vector3(0f, 0f, -scale), new Vector3(0f, scale, 0f), new Vector3(scale, 0f, 0f)), new Vector3(x, ProjectileHeight, -y)));
        mm.SetInstanceColor(0, c with { A = alpha });
        return new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    private void Label(Node3D root, string text, float x, float y) =>
        root.AddChild(new Label3D { Text = text, FontSize = 24, PixelSize = 0.005f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Position = new Vector3(x, 0.05f, -y), Modulate = new Color(0.85f, 0.87f, 0.9f) });
}
