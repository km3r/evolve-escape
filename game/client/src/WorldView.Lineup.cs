using System;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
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
    private readonly System.Collections.Generic.List<(MeshInstance3D Node, StageDef? Stage, float X, float Y)> _lineupVents = [];

    private int FindEnemy(string id)
    {
        for (int e = 0; e < _content.EnemyList.Count; e++) if (_content.EnemyList[e].Id == id) return e;
        return 0;
    }

    private static void LineupLabel(Node3D root, string text, float x, float y) =>
        root.AddChild(new Label3D { Text = text, FontSize = 40, PixelSize = 0.01f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Position = new Vector3(x, 0.05f, -y), Modulate = new Color(0.85f, 0.87f, 0.9f) });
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
        if (VfxLineupPage == "attacks")
        {
            for (int i = 0; i < _lineupVents.Count; i++)
            {
                (MeshInstance3D m, StageDef? st, float lx, float ly) = _lineupVents[i];
                float charge = i == 0 ? (float)Math.Clamp(((_time % 1.0) - 0.5) / 0.5, 0.0, 1.0) : 0f; // 30 f of charge each second
                VentLook(m, -1 - i, hit.X + lx, -hit.Z + ly, st, charge);
            }
            if (_time >= _lineupFire)
            {
                _lineupFire = _time + 1.0;
                ShockWall(new TelegraphState { Id = 1, X = hit.X + 5.5f, Y = -hit.Z + 3.2f, Length = 2.2f, Shape = TelegraphShape.Circle });
            }
        }
        if (VfxLineupPage == "markers" && _time >= _lineupFire)
        {
            _lineupFire = _time + 1.0;
            for (int i = 0; i < 3; i++) Mote(new Vector3(hit.X - 5f + (i - 1) * 0.35f, 1.0f + 0.15f * i, hit.Z + 2.6f), i == 1 ? new Color("#5FD6C0") : new Color("#F4FFFA"), 0.08f * i);
            AddFlash(hit.X + 5f, -(hit.Z + 2.6f), 1.5f, PlayerColors[0], 0.45);
            AddFlash(hit.X + 5f, -(hit.Z + 2.6f), 0.9f, Colors.White, 0.25);
        }
        if (VfxLineupPage == "layers" && _time >= _lineupFire)
        {
            // N1 Issue 24 review: each element's impact spark at its three sizes (stacks 1-2, 3-4, 5), re-fired twice a second.
            _lineupFire = _time + 0.5;
            EnsureSparkData();
            for (int k = 0; k < _content.Elements.Count; k++)
            {
                int s = _content.StatusIndex(_content.Elements[k].Status ?? "");
                if (s < 0 || _statusSpark![s] is not SparkDef def) continue;
                for (int z = 0; z < 3; z++)
                {
                    var at = new Vector3(hit.X + LayerX(k) - 1f + z, 0.7f, hit.Z + 1.6f);
                    float size = def.Sizes[z];
                    Color c = _statusSparkColor[s];
                    _ = def.Shape switch
                    {
                        "tongues" => SparkTongues(at, size, c, 1f, def.Seconds * 2, k * 7 + z),
                        "shard" => SparkShard(at, size, c, 1f, def.Seconds * 2),
                        "fork" => SparkFork(at, size, c, 1f, def.Seconds * 2, k * 7 + z),
                        _ => SparkSplat(at, size, c, 1f, def.Seconds * 2),
                    };
                }
            }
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

    /// <summary>How implants fit (<c>--vfx-lineup implants</c>, or <c>implants-back</c>): every character across, a strain's whole kit per row (<c>implants:pyro,hive</c> picks the strains, <c>none</c> = no kit).</summary>
    private void ImplantRows(Node3D root, bool back)
    {
        int col = 0;
        foreach (string id in _content.CharacterList.Select(c => c.Id))
        {
            if (Presentation.RigFor(id) is not PackedScene rig || Presentation.MeshFor(id) is not Mesh mesh) continue;
            int row = 0;
            foreach (string strain in VfxLineupPage.Contains(':') ? VfxLineupPage[(VfxLineupPage.IndexOf(':') + 1)..].Split(',') : ["none", "cryo", "myo", "neural", "volt"])
            {
                var node = (Node3D)rig.Instantiate();
                var pivot = new Node3D { Position = new Vector3((col - (_content.CharacterList.Count - 1) / 2f) * 2.1f, 0f, (row - 2f) * 5.2f), RotationDegrees = new Vector3(0f, back ? 180f : 0f, 0f) };
                root.AddChild(pivot);
                pivot.AddChild(node);
                PresentationEntry entry = Presentation.Entry(id)!;
                pivot.Scale = Vector3.One * entry.Scale;
                MeshInstance3D model = node.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().First();
                model.Mesh = mesh;
                if (strain != "none") foreach (string slot in new[] { "head", "arms", "torso", "legs" }) ImplantMount.Mount(Presentation, node, model, entry, $"implant/{strain}-{slot}");
                row++;
            }
            col++;
        }
    }

    private void BuildLineup()
    {
        _lineupBuilt = true;
        var root = new Node3D { Name = "VfxLineup" };
        _root.AddChild(root);
        _lineup = root;
        if (VfxLineupPage.StartsWith("implants", StringComparison.Ordinal)) { ImplantRows(root, back: VfxLineupPage.StartsWith("implants-back", StringComparison.Ordinal)); return; }
        if (VfxLineupPage == "warden")
        {
            // F1 review: a sweep (one beam crossing 180 degrees), the twin sweep (two opposite beams turning), and a
            // charge (the ram look running 9 u, then resting), on grey stand-in bodies at the Warden's size.
            var grey = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.47f, 0.52f), DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon };
            foreach ((float x, float y) in new[] { (-7f, 1.5f), (7f, 1.5f) })
                root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.3f, Height = 1.4f }, MaterialOverride = grey, Position = new Vector3(x, 0.7f, -y) });
            _lineupRamBody = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.3f, Height = 1.4f }, MaterialOverride = grey };
            _root.AddChild(_lineupRamBody);
            LineupLabel(root, "sweep", -7f, -0.5f);
            LineupLabel(root, "twin sweep", 7f, -0.5f);
            LineupLabel(root, "charge", 0f, -7.6f);
            return;
        }
        if (VfxLineupPage == "layers")
        {
            // N1 Issue 24 review (interactions.md §16.3): row 1 one look each at 1 / 3 / 5 stacks; row 2 layered pairs and all
            // four at once (never averaged); row 3 (live, FollowLineup) the impact sparks at their three sizes.
            LayerRows(root);
            return;
        }
        if (VfxLineupPage == "statuses")
        {
            // F12 review: every model enemy (up to six, smallest first) in each status look, at full strength.
            var ids = new System.Collections.Generic.List<(float H, string Id)>();
            for (int e = 0; e < _content.EnemyList.Count; e++)
                if (_enemyModel[e] is Mesh mm && _content.EnemyList[e].Boss == null) ids.Add((mm.GetAabb().Size.Y * _enemyScale[e], _content.EnemyList[e].Id));
            ids.Sort();
            for (int r = 0; r < Math.Min(6, ids.Count); r++) StatusRow(root, ids[r].Id, 6f - 2.6f * r, 2.4f, r == 0);
            return;
        }
        if (VfxLineupPage == "attacks")
        {
            // A beam bar (the line attack while it hurts), a slam spot (re-fired: shock wall + debris), and the vent:
            // intact charging every second, damaged, critical (lineup ids are negative so live vents never clash).
            var bar = FxMesh(new BoxMesh { Size = Vector3.One }, _barMat ??= AttackMat(false));
            bar.Transform = new Transform3D(new Basis(Vector3.Back * 1.2f, Vector3.Up * BarHeight, Vector3.Right * 7f), new Vector3(-2.5f, BarHeight * 0.5f, -3.2f));
            root.AddChild(bar);
            LineupLabel(root, "beam / lunge bar", -2.5f, 1.9f);
            LineupLabel(root, "slam: shock wall + debris", 5.5f, 1.9f);
            string ventId = _content.Defaults.Lineup.StagedEnemy; // defaults.json lineup.stagedEnemy
            PresentationEntry? vent = Presentation.Entry(ventId);
            if (vent?.Stages == null || Presentation.MeshFor(ventId) is not Mesh intact) return;
            string[] names = ["intact, spawn charge", "damaged (flicker)", "critical (stutter, smoke)"];
            for (int i = 0; i < 3; i++)
            {
                Mesh mesh = i == 0 ? intact : Presentation.StagedMesh(ventId, vent.Stages[i - 1].Below - 0.01f) ?? intact;
                var m = new MeshInstance3D { Mesh = mesh, MaterialOverlay = _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") } };
                root.AddChild(m);
                float x = -5f + 5f * i, y = -2.6f;
                float vsc = _content.EnemyList[FindEnemy(ventId)].Stats.Radius / 0.4f;
                m.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(vsc, vsc, vsc)) * vent.Fix(), new Vector3(x, vent.YOffset, -y));
                _lineupVents.Add((m, i == 0 ? null : vent.Stages[i - 1], x, y));
                LineupLabel(root, names[i], x, y - 1.6f);
            }
            return;
        }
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
        mat.SetShaderParameter("rim_cap", _bullet.RimCap);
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
        StatusRow(root, _content.Defaults.Lineup.StatusEnemy, -1.6f, 1.6f, true); // defaults.json lineup.statusEnemy
    }

    private float LayerX(int k) => -3.6f * (_content.Elements.Count - 1) * 0.5f + 3.6f * k;

    private void LayerRows(Node3D root)
    {
        int def = FindEnemy(_content.Defaults.Lineup.StatusEnemy);
        if (_enemyModel[def] is not Mesh body) return;
        PresentationEntry pe = Presentation.Entry(_content.EnemyList[def].Id)!;
        _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        LookColors(_modelHostileRim);
        float sc = _enemyScale[def];
        void One(float x, float y, Color mix, string label)
        {
            var m = new MeshInstance3D { Mesh = body, MaterialOverlay = _modelHostileRim };
            root.AddChild(m);
            m.Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Up, Vector3.Back).Scaled(new Vector3(sc, sc, sc)) * pe.Fix(), new Vector3(x, pe.YOffset, -y));
            m.SetInstanceShaderParameter("status_mix", mix);
            m.SetInstanceShaderParameter("status_height", body.GetAabb().Size.Y * sc * pe.Scale);
            if (label.Length > 0) LineupLabel(root, label, x, y - 0.75f);
        }
        static Color Ch(int look, float v)
        {
            Span<float> ch = [0f, 0f, 0f, 0f];
            if (look > 0) ch[look - 1] = v;
            return new Color(ch[0], ch[1], ch[2], ch[3]);
        }
        for (int k = 0; k < _content.Elements.Count; k++)
        {
            ElementDef el = _content.Elements[k];
            int look = LookCode(Presentation.Entry(el.Id)?.StatusLook);
            float x = LayerX(k);
            for (int st = 0; st < 3; st++) One(x - 1f + st * 1f, 4.4f, Ch(look, 0.3f + 0.6f * (1 + st * 2) / 5f), st == 1 ? el.Display + (string.IsNullOrEmpty(el.Verb) ? "" : " · " + el.Verb) : "");
        }
        // Layered: Thermal + Toxic, Cryo + Shock, Thermal + Cryo, all four.
        One(-5.4f, 1.6f, new Color(0.9f, 0f, 0f, 0.9f), "burn + corrode");
        One(-1.8f, 1.6f, new Color(0f, 0.9f, 0.9f, 0f), "chill + jolt");
        One(1.8f, 1.6f, new Color(0.9f, 0.9f, 0f, 0f), "burn + chill");
        One(5.4f, 1.6f, new Color(0.9f, 0.9f, 0.9f, 0.9f), "all four");
    }

    /// <summary>One enemy model per status look (none first), at full strength, centred on the lineup.</summary>
    private void StatusRow(Node3D root, string id, float y, float step, bool labels)
    {
        int def = -1;
        for (int e = 0; e < _content.EnemyList.Count; e++) if (_content.EnemyList[e].Id == id) def = e;
        if (def < 0 || _enemyModel[def] is not Mesh crawler) return;
        PresentationEntry pe = Presentation.Entry(id)!;
        _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        float sc = _enemyScale[def];
        for (int k = 0; k <= _content.Elements.Count; k++)
        {
            float x = -step * _content.Elements.Count * 0.5f + step * k;
            var m = new MeshInstance3D { Mesh = crawler, MaterialOverlay = _modelHostileRim };
            root.AddChild(m);
            m.Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Up, Vector3.Back).Scaled(new Vector3(sc, sc, sc)) * pe.Fix(), new Vector3(x, pe.YOffset, -y));
            if (k > 0)
            {
                LookColors(_modelHostileRim);
                int look = LookCode(Presentation.Entry(_content.Elements[k - 1].Id)?.StatusLook);
                Span<float> ch = [0f, 0f, 0f, 0f];
                if (look > 0) ch[look - 1] = 1f;
                m.SetInstanceShaderParameter("status_mix", new Color(ch[0], ch[1], ch[2], ch[3]));
                m.SetInstanceShaderParameter("status_height", crawler.GetAabb().Size.Y * sc * pe.Scale);
                if (m.IsInsideTree()) m.SetInstanceShaderParameter("status_body", StatusBody(m));
            }
            if (labels) Label(root, k == 0 ? "no status" : _content.Elements[k - 1].Display, x, y - 0.75f);
        }
    }

    private MeshInstance3D? _lineupRamBody;

    /// <summary>The "warden" page's attacks, fed through the live path (<see cref="LineFx"/>) with lineup-only ids.</summary>
    private void LineupAttackFx()
    {
        if (VfxLineupPage != "warden" || _lineup == null) return;
        Vector3 c = _lineup.Position;
        float t = (float)_time, cx = c.X, cy = -c.Z;
        // Sweep: 180 degrees in 1.2 s, then 0.4 s off (the real one: 72-90 frames across its sector).
        float k = t % 1.6f / 1.2f;
        if (k <= 1f) LineFx(Tele(-101, cx - 7f, cy + 1.5f, Mathf.Pi * (0.1f + k), 6f, 0.6f), "sweep", default, 0f);
        // Twin sweep: two opposite beams turning together (counter-clockwise).
        float a2 = t * 2.1f;
        LineFx(Tele(-102, cx + 7f, cy + 1.5f, a2, 6f, 0.6f), "sweep", default, 0f);
        LineFx(Tele(-103, cx + 7f, cy + 1.5f, a2 + Mathf.Pi, 6f, 0.6f), "sweep", default, 0f);
        // Charge: 9 u in 0.6 s (the real one: 16 u/s), then 0.6 s at rest; hit radius = Warden radius + half the charge width.
        float r = t % 1.2f / 0.6f;
        if (_lineupRamBody != null)
        {
            float bx = cx - 4.5f + 9f * MathF.Min(r, 1f), by = cy - 5.5f;
            _lineupRamBody.Position = new Vector3(bx, 0.7f, -by);
            if (r <= 1f) LineFx(Tele(-104, cx - 4.5f, by, 0f, 9f, 2.4f), "ram", new Vector3(bx, 0f, -by), 1.6f + 1.2f);
        }

        static TelegraphState Tele(int id, float x, float y, float angle, float len, float width) =>
            new() { Id = id, X = x, Y = y, DirX = MathF.Cos(angle), DirY = MathF.Sin(angle), Length = len, Width = width, Shape = TelegraphShape.Line };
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
