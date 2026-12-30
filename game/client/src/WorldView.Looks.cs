using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Core.Weapons;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Per-weapon looks (playtest 2026-11-17 G6 and G9; presentation only, data in the <c>look</c> block of
/// <c>presentation/weapons/*.json</c> and the shapes in <c>presentation/vfx/shot-shapes.json</c>, rule 9). A weapon picks its
/// shot shape and stretch, trail, muzzle flash, streak style (beam, bolt, wedge) and hand-aim indicator (chevron, laser sight,
/// spray cone, lob arc). Drones draw as their weapon's model instead of a box. Styles are registry keys handled here; an
/// unknown key draws the default and the self-test lists it.
/// </summary>
public sealed partial class WorldView
{
    // The style keys live with the records (Evolve.Ui) so evolve-runner validate checks data against the same lists.
    public static readonly string[] MuzzleStyles = PresentationStyles.Muzzle;
    public static readonly string[] StreakStyles = PresentationStyles.Streak;
    public static readonly string[] AimStyles = PresentationStyles.Aim;

    private WeaponLookDef[] _look = [];
    private Dictionary<string, ShotShapeDef> _shapes = [];
    private readonly Dictionary<string, Mesh?> _shapeMeshes = [];
    private readonly Dictionary<(int Kind, string Shape), CoreSet> _shapeSets = [];
    private readonly List<CoreSet> _allSets = [];
    private CoreSet[] _shotSet = [];
    private Node3D _lookRoot = null!;
    private Aabb _lookBounds;
    private readonly Random _lookRng = new(17); // client-only jitter for arcs; never the sim's RNG

    private void BuildLooks(Node3D root, Aabb bounds)
    {
        _lookRoot = root;
        _lookBounds = bounds;
        _shapes = Presentation.Entry("vfx/shot-shapes")?.Shapes ?? [];
        _look = new WeaponLookDef[_content.WeaponList.Count];
        for (int w = 0; w < _look.Length; w++) _look[w] = Presentation.Entry(_content.WeaponList[w].Id)?.Look ?? new WeaponLookDef();
        _allSets.Clear();
        _allSets.AddRange(_cores);
        BuildAimMeshes();
    }

    /// <summary>Problems in the shipped looks (unknown shape or style keys), for the self-test.</summary>
    public static List<string> LookProblems(ContentSet content, Presentation pres)
    {
        var problems = new List<string>();
        Dictionary<string, ShotShapeDef> shapes = pres.Entry("vfx/shot-shapes")?.Shapes ?? [];
        foreach (WeaponDef def in content.WeaponList)
        {
            if (pres.Entry(def.Id)?.Look is not WeaponLookDef look) continue;
            if (look.Shot != null && !shapes.ContainsKey(look.Shot)) problems.Add($"{def.Id}: shot shape '{look.Shot}'");
            if (Array.IndexOf(MuzzleStyles, look.Muzzle) < 0) problems.Add($"{def.Id}: muzzle '{look.Muzzle}'");
            if (Array.IndexOf(StreakStyles, look.Streak) < 0) problems.Add($"{def.Id}: streak '{look.Streak}'");
            if (Array.IndexOf(PresentationStyles.Cone, look.Cone) < 0) problems.Add($"{def.Id}: cone '{look.Cone}'");
            if (Array.IndexOf(AimStyles, look.Aim) < 0) problems.Add($"{def.Id}: aim '{look.Aim}'");
        }
        return problems;
    }

    // ---- Shot shapes ----------------------------------------------------------------------------------------------

    /// <summary>A shape from the registry as a mesh along +Z (the flight axis of a shot's basis), or null.</summary>
    private Mesh? ShapeMesh(string? key)
    {
        if (key == null) return null;
        if (_shapeMeshes.TryGetValue(key, out Mesh? cached)) return cached;
        Mesh? mesh = null;
        if (_shapes.TryGetValue(key, out ShotShapeDef? s))
        {
            float r = MathF.Max(0.01f, s.Radius), len = MathF.Max(0.01f, s.Length);
            PrimitiveMesh src = s.Mesh switch
            {
                "capsule" => new CapsuleMesh { Radius = r, Height = MathF.Max(len, 2f * r), RadialSegments = 6, Rings = 2 },
                "cylinder" => new CylinderMesh { TopRadius = r, BottomRadius = r, Height = len, RadialSegments = 6, Rings = 1 },
                "prism" => new CylinderMesh { TopRadius = 0f, BottomRadius = r, Height = len, RadialSegments = 4, Rings = 1 },
                "box" => new BoxMesh { Size = new Vector3(2f * r, 2f * r, len) },
                _ => new SphereMesh { Radius = r, Height = len, RadialSegments = 6, Rings = 3 },
            };
            // Primitives stand along +Y (a box is already along Z): lay them along +Z, point first.
            var lay = s.Mesh == "box" ? Basis.Identity : new Basis(Vector3.Right, Mathf.Pi * 0.5f);
            var st = new SurfaceTool();
            st.AppendFrom(src, 0, new Transform3D(lay, Vector3.Zero));
            mesh = st.Commit();
        }
        _shapeMeshes[key] = mesh;
        return mesh;
    }

    /// <summary>The core set a shot draws in: its weapon's own shape in its kind's material, else the kind's core.</summary>
    private CoreSet ShotSet(int kind, int weapon)
    {
        string? shape = _look[weapon].Shot;
        if (shape == null) return _cores[kind];
        if (_shapeSets.TryGetValue((kind, shape), out CoreSet? set)) return set;
        if (ShapeMesh(shape) is not Mesh mesh) return _cores[kind];
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, CustomAabb = _lookBounds };
        _lookRoot.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = _coreMats2[kind], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        set = new CoreSet { MM = mm };
        _shapeSets[(kind, shape)] = set;
        _allSets.Add(set);
        return set;
    }

    // ---- Muzzle flash shapes --------------------------------------------------------------------------------------

    private readonly Dictionary<string, (MultiMesh MM, float[] Buf)> _flashSets = [];

    /// <summary>The flash MultiMesh for a style; meshes are in the aim frame (−Z forward), 1 m across.</summary>
    private (MultiMesh MM, float[] Buf) FlashSet(string style)
    {
        if (_flashSets.TryGetValue(style, out var set)) return set;
        Mesh mesh;
        switch (style)
        {
            case "cone":
            {
                // A spray fan opening ahead of the barrel.
                var st = new SurfaceTool();
                st.AppendFrom(new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 1, CapTop = false, CapBottom = false }, 0,
                    new Transform3D(new Basis(Vector3.Right, -Mathf.Pi * 0.5f), new Vector3(0f, 0f, -0.5f)));
                mesh = st.Commit();
                break;
            }
            case "ring":
            {
                var st = new SurfaceTool();
                st.AppendFrom(new TorusMesh { InnerRadius = 0.36f, OuterRadius = 0.5f, Rings = 16, RingSegments = 4 }, 0,
                    new Transform3D(new Basis(Vector3.Right, Mathf.Pi * 0.5f), Vector3.Zero));
                mesh = st.Commit();
                break;
            }
            case "star":
            {
                // A cross flare: two thin blades across the barrel and a spike along it.
                var st = new SurfaceTool();
                st.AppendFrom(new BoxMesh { Size = new Vector3(1f, 0.08f, 0.08f) }, 0, Transform3D.Identity);
                st.AppendFrom(new BoxMesh { Size = new Vector3(0.08f, 1f, 0.08f) }, 0, Transform3D.Identity);
                st.AppendFrom(new BoxMesh { Size = new Vector3(0.1f, 0.1f, 0.9f) }, 0, new Transform3D(Basis.Identity, new Vector3(0f, 0f, -0.35f)));
                mesh = st.Commit();
                break;
            }
            default:
                mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 };
                break;
        }
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            VertexColorUseAsAlbedo = true,
            RenderPriority = 2,
        };
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh,
            InstanceCount = SimConstants.MaxPlayers * MuzzleSlots, CustomAabb = _lookBounds,
        };
        _lookRoot.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        set = (mm, new float[SimConstants.MaxPlayers * MuzzleSlots * 16]);
        _flashSets[style] = set;
        return set;
    }

    // ---- Streaks --------------------------------------------------------------------------------------------------

    /// <summary>One attack event as a streak in its weapon's style (a cone: its look's stream or swing, else a wedge of its real half-angle).</summary>
    private void AddAttackStreak(World w, in SimEvent e, Color core)
    {
        Vector3? muzzle = StreakMuzzle(w, e, out int fired);
        WeaponLookDef look = e.Weapon >= 0 && e.Weapon < _look.Length ? _look[e.Weapon] : new WeaponLookDef();
        // Issue 23: an aimed weapon's idle pulse is a thin grey-edged streak; a hand one keeps its owner-colour edge.
        bool idle = IsModeAimed(e.Weapon) && (e.Flags & SimEventFlags.ByHand) == 0;
        bool hand = IsModeAimed(e.Weapon) && !idle;
        Color edge = idle ? Desaturate(core, AimCues.FallbackTrailSaturation) : hand && e.Owner >= 0 ? core.Lerp(PlayerColors[e.Owner], 0.5f) : core;
        if (e.Amount > 0f && muzzle != null && e.Owner >= 0)
            switch (look.Cone)
            {
                case "flame": case "spray": FeedStream(e.Owner, fired, e, !idle); return;
                case "swing": StartSwing(e.Owner, fired, e, core, !idle); return;
                case "whip": StartWhip(e.Owner, fired, e, core, !idle); return;
            }
        if (e.Amount > 0f) { AddWedge(e.X, e.Y, e.DX, e.DY, e.Amount, edge, 0.12, muzzle); return; }
        float width = 0.12f * look.StreakWidth * (idle ? AimCues.FallbackStreakWidth : 1f);
        switch (look.Streak)
        {
            case "beam":
                // A white-hot core inside a wider sheath of the weapon colour.
                AddRibbon(e.X, e.Y, e.DX, e.DY, edge, width * 2.4f, 0.16, muzzle, 0f, 0.35f);
                AddRibbon(e.X, e.Y, e.DX, e.DY, core.Lerp(Colors.White, 0.7f), width * 0.7f, 0.12, muzzle, 0f, 1f);
                break;
            case "burn":
                BurnBeam(e, core, width, muzzle, idle);
                break;
            case "harpoon":
                ThrowHarpoon(e, core, look.StreakWidth * (idle ? 0.7f : 1f), muzzle);
                break;
            case "bolt":
                AddRibbon(e.X, e.Y, e.DX, e.DY, edge.Lerp(Colors.White, 0.25f), width, 0.12, muzzle, 0.22f, 1f);
                break;
            default:
                AddStreak(e.X, e.Y, e.DX, e.DY, edge, width, 0.12, muzzle);
                break;
        }
    }

    /// <summary>
    /// A beam of fire (Sunlance): it keeps its element's own colour (the aim line already says whose it is), and flames lick
    /// up along the line for a moment after it.
    /// </summary>
    private void BurnBeam(in SimEvent e, Color core, float width, Vector3? muzzle, bool idle)
    {
        int first = _streaks.Count;
        AddRibbon(e.X, e.Y, e.DX, e.DY, core, width * 2.6f, 0.26, muzzle, 0f, idle ? 0.3f : 0.75f);
        AddRibbon(e.X, e.Y, e.DX, e.DY, core.Lerp(new Color(1f, 0.93f, 0.7f), 0.8f), width * 0.9f, 0.2, muzzle, 0f, 1f);
        for (int i = first; i < _streaks.Count; i++) _streaks[i].Material.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
        Vector3 from = muzzle ?? new Vector3(e.X, 0.6f, -e.Y), to = new(e.DX, 0.6f, -e.DY), along = to - from;
        float len = along.Length();
        if (idle || len < 0.05f) return;
        int n = Math.Clamp((int)(len * 3.2f), 4, 48);
        for (int k = 0; k < n; k++)
        {
            Vector3 at = from + along * ((k + PuffRand(0f, 1f)) / n);
            AddPuff(new Puff { Kind = PuffKind.Flame, Start = at, Dir = new Basis(Vector3.Up, PuffRand(-3f, 3f)) * Vector3.Forward, Dist = PuffRand(0.05f, 0.35f), Rise = PuffRand(0.2f, 0.7f), Born = _time + PuffRand(0f, 0.07f), Life = PuffRand(0.3f, 0.55f), From = PuffRand(0.35f, 0.55f), To = PuffRand(0.5f, 0.95f), Tint = core, Alpha = 0.85f });
        }
    }

    private static StandardMaterial3D StreakMaterial(Color color) => new()
    {
        AlbedoColor = color with { A = 0.85f },
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        VertexColorUseAsAlbedo = true,
        RenderPriority = 2,
    };

    /// <summary>
    /// A flat ribbon from the start to the end point, <paramref name="width"/> wide, tapering at the far end. With a
    /// <paramref name="jag"/> it zigzags (an arc: kinks every ~0.35 m, sideways up to jag m). <paramref name="alpha"/> is its
    /// share of the streak opacity (the fade itself is the shared streak loop's).
    /// </summary>
    private void AddRibbon(float x0, float y0, float x1, float y1, Color color, float width, double seconds, Vector3? start, float jag, float alpha)
    {
        Vector3 from = start ?? new Vector3(x0, 0.6f, -y0), to = new(x1, 0.6f, -y1);
        Vector3 along = to - from;
        float len = along.Length();
        if (len < 0.05f) return;
        Vector3 fwd = along / len, side = Vector3.Up.Cross(fwd).Normalized();
        int segs = jag > 0f ? Math.Clamp((int)(len / 0.35f), 2, 24) : 1;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 prevL = Vector3.Zero, prevR = Vector3.Zero;
        float prevA = 0f;
        for (int s = 0; s <= segs; s++)
        {
            float u = s / (float)segs;
            float off = jag > 0f && s > 0 && s < segs ? ((float)_lookRng.NextDouble() * 2f - 1f) * jag : 0f;
            Vector3 c = from + along * u + side * off;
            float half = width * 0.5f * (1f - 0.6f * u);
            Vector3 l = c - side * half, r = c + side * half;
            float a = alpha * (1f - 0.5f * u);
            if (s > 0)
            {
                Color ca = Colors.White with { A = prevA }, cb = Colors.White with { A = a };
                st.SetColor(ca); st.AddVertex(prevL); st.SetColor(ca); st.AddVertex(prevR); st.SetColor(cb); st.AddVertex(r);
                st.SetColor(ca); st.AddVertex(prevL); st.SetColor(cb); st.AddVertex(r); st.SetColor(cb); st.AddVertex(l);
            }
            prevL = l; prevR = r; prevA = a;
        }
        AddStreakNode(st.Commit(), color, seconds);
    }

    /// <summary>A cone pulse: a wedge of the cone's half-angle from the muzzle out to the reach, bright at the far edge.</summary>
    private void AddWedge(float x0, float y0, float x1, float y1, float halfAngle, Color color, double seconds, Vector3? start)
    {
        Vector3 from = start ?? new Vector3(x0, 0.6f, -y0), to = new(x1, 0.6f, -y1);
        Vector3 along = to - from;
        float len = along.Length();
        if (len < 0.05f) return;
        Vector3 fwd = along / len;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int Segs = 10;
        float a = Math.Clamp(halfAngle, 0.02f, 1.4f);
        for (int s = 0; s < Segs; s++)
        {
            float t0 = -a + 2f * a * s / Segs, t1 = -a + 2f * a * (s + 1) / Segs;
            Vector3 d0 = new Basis(Vector3.Up, t0) * fwd, d1 = new Basis(Vector3.Up, t1) * fwd;
            // Inner fill fades out from the muzzle; the outer band is the reach.
            Vector3 i0 = from + d0 * len * 0.82f, i1 = from + d1 * len * 0.82f, o0 = from + d0 * len, o1 = from + d1 * len;
            Color c0 = Colors.White with { A = 0.35f }, c1 = Colors.White with { A = 0.15f }, cr = Colors.White with { A = 0.8f };
            st.SetColor(c0); st.AddVertex(from); st.SetColor(c1); st.AddVertex(i0); st.SetColor(c1); st.AddVertex(i1);
            st.SetColor(cr); st.AddVertex(i0); st.SetColor(cr); st.AddVertex(o0); st.SetColor(cr); st.AddVertex(o1);
            st.SetColor(cr); st.AddVertex(i0); st.SetColor(cr); st.AddVertex(o1); st.SetColor(cr); st.AddVertex(i1);
        }
        AddStreakNode(st.Commit(), color, seconds);
    }

    private void AddStreakNode(Mesh mesh, Color color, double seconds)
    {
        StandardMaterial3D material = StreakMaterial(color);
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _root.AddChild(node);
        _streaks.Add((node, material, _time, seconds));
    }

    // ---- Aim indicators -------------------------------------------------------------------------------------------

    private Mesh _aimChevron = null!, _aimLaser = null!, _aimArc = null!, _aimRing = null!, _aimRingWide = null!;
    private readonly Dictionary<int, Mesh> _aimCones = [];
    private readonly MeshInstance3D?[] _aimRings = new MeshInstance3D?[SimConstants.MaxPlayers];

    private void BuildAimMeshes()
    {
        // Chevron: an arrowhead of two blades, ~0.7 m across, tip at −Z.
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 tip = new(0f, 0f, -0.45f), lOut = new(-0.38f, 0f, 0.05f), rOut = new(0.38f, 0f, 0.05f), notch = new(0f, 0f, -0.12f);
        foreach (Vector3 v in new[] { tip, lOut, notch, tip, notch, rOut }) { st.SetColor(Colors.White); st.AddVertex(v); }
        // A short stem behind it so the direction reads even when small.
        foreach (Vector3 v in new[] { new Vector3(-0.05f, 0f, 0.05f), new Vector3(0.05f, 0f, 0.05f), new Vector3(0.05f, 0f, 0.55f),
                                      new Vector3(-0.05f, 0f, 0.05f), new Vector3(0.05f, 0f, 0.55f), new Vector3(-0.05f, 0f, 0.55f) })
        { st.SetColor(Colors.White with { A = 0.6f }); st.AddVertex(v); }
        _aimChevron = st.Commit();

        // Laser sight: a unit strip along −Z in dashes, fading out to the far end.
        st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int Dashes = 14;
        for (int d = 0; d < Dashes; d++)
        {
            float z0 = -d / (float)Dashes, z1 = z0 - 0.62f / Dashes;
            float a = 1f - 0.75f * d / Dashes;
            Color c = Colors.White with { A = a };
            foreach (Vector3 v in new[] { new Vector3(-0.5f, 0f, z0), new Vector3(0.5f, 0f, z0), new Vector3(0.5f, 0f, z1),
                                          new Vector3(-0.5f, 0f, z0), new Vector3(0.5f, 0f, z1), new Vector3(-0.5f, 0f, z1) })
            { st.SetColor(c); st.AddVertex(v); }
        }
        _aimLaser = st.Commit();

        // Lob arc: dots on a unit parabola along −Z (height peaks at 0.5 before the y-scale).
        st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int Dots = 9;
        for (int d = 1; d < Dots; d++)
        {
            float u = d / (float)Dots, h = 4f * u * (1f - u) * 0.5f;
            var c = new Vector3(0f, h, -u);
            float s = 0.5f;
            foreach (Vector3 v in new[] { c + new Vector3(-s, 0, -0.02f), c + new Vector3(s, 0, -0.02f), c + new Vector3(s, 0, 0.02f),
                                          c + new Vector3(-s, 0, -0.02f), c + new Vector3(s, 0, 0.02f), c + new Vector3(-s, 0, 0.02f) })
            { st.SetColor(Colors.White with { A = 0.9f }); st.AddVertex(v); }
        }
        _aimArc = st.Commit();
        _aimRing = new TorusMesh { InnerRadius = 0.9f, OuterRadius = 1f, Rings = 32, RingSegments = 3 };
        _aimRingWide = new TorusMesh { InnerRadius = 0.985f, OuterRadius = 1f, Rings = 48, RingSegments = 3 }; // a gathering lob's reach: a thin line
    }

    /// <summary>A unit-length cone fan (−Z forward) for a half-angle in whole degrees.</summary>
    private Mesh AimCone(int degrees)
    {
        if (_aimCones.TryGetValue(degrees, out Mesh? m)) return m;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float a = Mathf.DegToRad(degrees);
        const int Segs = 24;
        // Rings out from the hand: a faint fill that gathers into a soft glow at the reach and fades out just past it; no line.
        (float R, float A)[] rings = [(0.1f, 0f), (0.3f, 0.12f), (0.7f, 0.07f), (0.86f, 0.18f), (0.95f, 0.5f), (1f, 0.42f), (1.05f, 0f)];
        void V(int s, int k)
        {
            float t = -a + 2f * a * s / Segs, side = MathF.Min(s, Segs - s) / (Segs * 0.12f);
            st.SetColor(Colors.White with { A = rings[k].A * Math.Clamp(side, 0f, 1f) }); // the sides fade too
            st.AddVertex(new Vector3(MathF.Sin(t), 0f, -MathF.Cos(t)) * rings[k].R);
        }
        for (int s = 0; s < Segs; s++)
            for (int k = 0; k + 1 < rings.Length; k++) { V(s, k); V(s, k + 1); V(s + 1, k + 1); V(s, k); V(s + 1, k + 1); V(s + 1, k); }
        m = st.Commit();
        _aimCones[degrees] = m;
        return m;
    }

    /// <summary>The first hand-aimed weapon's slot (its look draws the indicator), or −1.</summary>
    private int AimSlot(World w, int p)
    {
        for (int i = 0; i < w.WeaponCount(p); i++)
            if (_weaponAimed[w.WeaponAt(p, i).Weapon]) return i;
        return -1;
    }

    /// <summary>The slot's reach with the owner's range stat, as the sim works it out (read only).</summary>
    private float SlotRange(World w, int p, int slot, int weapon)
    {
        float range = _content.WeaponList[weapon].Stats.Range;
        if (_content.Stats.ByRole(StatRole.Range) is StatDef stat) range *= 1f + w.PlayerStat(p, stat, slot).Value;
        return range;
    }

    /// <summary>
    /// Shapes the player's aim indicator for the hand-aimed weapon's look: a chevron at the feet, a dashed laser sight out to
    /// range, the spray's cone out to its reach, or a dotted arc to the landing ring (where the lob would land now).
    /// </summary>
    private void PlaceAim(World w, int p, MeshInstance3D arrow, Vector3 feet, Vector3 dir)
    {
        int slot = AimSlot(w, p);
        int weapon = slot >= 0 ? w.WeaponAt(p, slot).Weapon : -1;
        string style = weapon >= 0 ? _look[weapon].Aim : "chevron";
        Vector3 d = dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Forward;
        Basis face = Basis.LookingAt(d, Vector3.Up);
        MeshInstance3D? ring = _aimRings[p];
        if (ring != null) ring.Visible = false;
        float range = weapon >= 0 ? SlotRange(w, p, slot, weapon) : 0f;
        switch (style)
        {
            case "laser":
                arrow.Mesh = _aimLaser;
                arrow.Position = feet + d * 0.7f;
                arrow.Basis = face * Basis.FromScale(new Vector3(0.07f, 1f, MathF.Max(0.5f, range - 0.7f)));
                break;
            case "cone" when _content.WeaponDelivery(weapon).Params is ConeParams cone:
                arrow.Mesh = AimCone(Math.Clamp((int)MathF.Round(cone.HalfAngleDegrees), 1, 80));
                arrow.Position = feet + d * 0.4f;
                arrow.Basis = face * Basis.FromScale(Vector3.One * MathF.Max(0.5f, range - 0.4f));
                break;
            case "lob" when _content.WeaponDelivery(weapon).Params is LobParams lob:
            {
                float dist = LobDistance(w, p, d, range, lob.MinRange);
                arrow.Mesh = _aimArc;
                arrow.Position = feet;
                arrow.Basis = face * Basis.FromScale(new Vector3(0.12f, MathF.Min(2.5f, dist * 0.35f), dist));
                if (ring == null)
                {
                    ring = _aimRings[p] = new MeshInstance3D { Mesh = _aimRing, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    _root.AddChild(ring);
                }
                float radius = MathF.Max(0.5f, MathF.Max(lob.GatherRadius, MathF.Max(lob.BurstRadius, lob.CloudRadius)));
                ring.Visible = true;
                ring.Mesh = lob.GatherRadius > 0f ? _aimRingWide : _aimRing;
                ring.MaterialOverride = _aimBright[p];
                ring.Position = feet + d * dist;
                ring.Scale = new Vector3(radius, 1f, radius);
                break;
            }
            default:
                arrow.Mesh = _aimChevron;
                arrow.Position = feet + d * 1.35f;
                arrow.Basis = face;
                break;
        }
    }

    private void HideAimRing(int p)
    {
        if (_aimRings[p] != null) _aimRings[p]!.Visible = false;
    }

    /// <summary>Where a hand-aimed lob lands now (the lob delivery's rule, read only): the nearest enemy within 30° of the aim, else full range.</summary>
    private static float LobDistance(World w, int p, Vector3 d, float range, float minRange)
    {
        (float px, float py) = w.Position(p);
        float ax = d.X, ay = -d.Z, best = range;
        foreach (EnemyState e in w.Enemies)
        {
            float vx = e.X - px, vy = e.Y - py, len = MathF.Sqrt(vx * vx + vy * vy);
            if (len < 1e-4f || len > range || len >= best || (vx * ax + vy * ay) / len < 0.866f) continue;
            best = len;
        }
        return Math.Clamp(best, MathF.Min(minRange, range), range);
    }

    // ---- Deployables (N1 Issue 7) ----------------------------------------------------------------------------------
    // One renderer per presentation key (registries/deployables.json); a kind with an unknown key draws as a marker.

    private delegate void DeployRenderer(World w, MeshInstance3D node, in DeployableState d, float a);

    private Dictionary<string, DeployRenderer>? _deployRenderers;

    private DeployRenderer DeployRendererFor(string key)
    {
        _deployRenderers ??= new Dictionary<string, DeployRenderer>(StringComparer.Ordinal)
        {
            ["lob"] = PlaceLob,
            ["mine"] = PlaceMineDeployable,
            ["turret"] = PlaceTurret,
            ["leech"] = PlaceLeech,
            ["fuse"] = PlaceFuse,
            ["drone"] = (World w, MeshInstance3D node, in DeployableState d, float a) =>
            {
                node.Visible = w.IsActive(d.Owner) && !w.IsOut(d.Owner);
                PlaceDrone(w, node, d.CopyKey, d.X, d.Y); // its weapon's model (G9: it was a plain box)
            },
            ["small-drone"] = PlaceSmallDrone,
            ["pod-turret"] = PlacePodTurret,
        };
        return _deployRenderers.TryGetValue(key, out DeployRenderer? r) ? r : PlaceDeployableMarker;
    }

    /// <summary>A lob on its parabola: the weapon's own lob shape (G6: canister, pod, shard), tumbling end over end along its flight; else the orb.</summary>
    private void PlaceLob(World w, MeshInstance3D node, in DeployableState l, float a)
    {
        float t = Math.Clamp((l.Elapsed + a) / MathF.Max(1, l.Duration), 0f, 1f);
        float x = Lerp(l.FromX, l.X, t), y = Lerp(l.FromY, l.Y, t);
        Mesh? shape = ShapeMesh(_look[l.Weapon].Shot);
        node.Mesh = shape ?? _lobSphere;
        var flight = new Vector3(l.X - l.FromX, 0f, -(l.Y - l.FromY));
        Basis turn = shape != null && flight.LengthSquared() > 1e-6f
            ? Basis.LookingAt(flight.Normalized(), Vector3.Up) * new Basis(Vector3.Right, -t * Mathf.Tau * 1.5f)
            : Basis.Identity;
        node.Transform = new Transform3D(turn, new Vector3(x, 0.6f + 4f * t * (1f - t) * 2.5f, -y));
        node.MaterialOverride = CoreMaterial(l.Owner, l.Weapon);
    }

    /// <summary>A mine: arming blink at 2.5 Hz (under 3 Hz) on the light only; flash reduction: steady (§20.7.2).</summary>
    private void PlaceMineDeployable(World w, MeshInstance3D node, in DeployableState mine, float a)
    {
        bool lightOn = mine.ArmTicks == 0 || A11y.FlashReduction || A11y.Blink(_time);
        if (mine.ArmTicks > 0) A11y.Flash("mine-arming", 0.001f, 1f, A11y.FlashReduction ? 0f : (float)A11y.BlinkHz);
        PlaceMine(node, mine, lightOn); // steel puck, prongs, light, trigger ring
    }

    /// <summary>A kind whose presentation key has no renderer yet: a small box in its weapon's core colour where it is.</summary>
    private void PlaceDeployableMarker(World w, MeshInstance3D node, in DeployableState d, float a)
    {
        node.Mesh = _droneBox;
        node.MaterialOverride = CoreMaterial(d.Owner, d.Weapon);
        node.Transform = new Transform3D(Basis.Identity, new Vector3(d.X, 0.3f, -d.Y));
    }

    // ---- Drones ---------------------------------------------------------------------------------------------------

    /// <summary>True when this loadout slot has a drone or a turret out: that is the weapon, so the orbiting copy is not drawn.</summary>
    private bool IsDroneSlot(World w, int p, int i)
    {
        IReadOnlyList<DeployableKind> kinds = _content.DeployableKinds;
        for (int k = 0; k < kinds.Count; k++)
            if (kinds[k].Def.Presentation is "drone" or "turret" && w.Deployables.HasCopy(k, p, i)) return true;
        return false;
    }

    /// <summary>A drone as its weapon's model (G9: it was a plain box), turned to its last shot, bobbing a little.</summary>
    private void PlaceDrone(World w, MeshInstance3D node, int key, float x, float y)
    {
        int p = key / 8, slot = key % 8;
        int weapon = p < SimConstants.MaxPlayers && slot < w.WeaponCount(p) ? w.WeaponAt(p, slot).Weapon : -1;
        Mesh? model = weapon >= 0 ? _weaponModel[weapon] : null;
        node.Mesh = model ?? _droneBox;
        node.MaterialOverride = model == null ? DroneMaterial(p) : null;
        Basis fix = model != null ? Presentation.Entry(_content.WeaponList[weapon].Id)!.Fix() : Basis.Identity;
        Vector3 aim = weapon >= 0 ? new Vector3(w.WeaponAt(p, slot).AimX, 0f, -w.WeaponAt(p, slot).AimY) : Vector3.Zero;
        if (aim.LengthSquared() < 1e-6f) aim = Vector3.Forward;
        float bob = 0.08f * MathF.Sin((float)_time * 3.1f + key);
        node.Transform = new Transform3D(Basis.LookingAt(aim.Normalized(), Vector3.Up) * fix * Basis.FromScale(Vector3.One * 1.25f), new Vector3(x, 1.5f + bob, -y));
    }

    private readonly Mesh _droneBox = new BoxMesh { Size = new Vector3(0.4f, 0.2f, 0.4f) };

    // ---- Saws and mines -------------------------------------------------------------------------------------------
    // Two surfaces each: 0 = steel body, 1 = the light in the weapon's core colour (set per node with surface overrides).

    private readonly Dictionary<int, Mesh> _bladeMeshes = [], _mineMeshes = [];
    private StandardMaterial3D? _steelMat, _lightOffMat, _triggerMat;

    private StandardMaterial3D SteelMaterial() => _steelMat ??= new StandardMaterial3D
    {
        AlbedoColor = new Color(0.56f, 0.6f, 0.66f), Metallic = 0.4f, Roughness = 0.45f,
        DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Toon,
        // Double-sided, no outline hull: on a 6 cm blade the hull sat over the face like a black lid.
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    /// <summary>A mine's light while it blinks off: dark glass, so the body stays put and only the light pulses.</summary>
    private StandardMaterial3D LightOffMaterial() => _lightOffMat ??= new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.18f, 0.22f) };

    /// <summary>
    /// An orbiting saw as a toothed steel blade (it was a flat hexagon in the core colour): radius from the delivery's
    /// <c>sawRadius</c> (what it hits), <see cref="WeaponLookDef.DeployPoints"/> teeth, a glowing hub and an inner rim light.
    /// </summary>
    private Mesh BladeMesh(int weapon)
    {
        if (_bladeMeshes.TryGetValue(weapon, out Mesh? m)) return m;
        WeaponLookDef look = _look[weapon];
        float r = _content.WeaponDelivery(weapon).Params is OrbitParams op ? op.SawRadius : 0.4f;
        int teeth = Math.Clamp(look.DeployPoints, 3, 32);
        const float Half = 0.03f;
        // Outline: each tooth rises from the root to its tip and drops back (a sawtooth).
        var ring = new List<Vector2>();
        for (int t = 0; t < teeth; t++)
        {
            float a0 = Mathf.Tau * t / teeth, a1 = Mathf.Tau * (t + 0.7f) / teeth;
            float root = r * (look.DeployRough && t % 2 == 1 ? 0.66f : 0.78f);
            ring.Add(new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * root);
            ring.Add(new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * r);
        }
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < ring.Count; k++)
        {
            Vector2 a = ring[k], b = ring[(k + 1) % ring.Count];
            Vector3 ta = new(a.X, Half, a.Y), tb = new(b.X, Half, b.Y), ba = new(a.X, -Half, a.Y), bb = new(b.X, -Half, b.Y);
            st.SetNormal(Vector3.Up); st.AddVertex(new Vector3(0f, Half, 0f)); st.AddVertex(tb); st.AddVertex(ta);
            st.SetNormal(Vector3.Down); st.AddVertex(new Vector3(0f, -Half, 0f)); st.AddVertex(ba); st.AddVertex(bb);
            Vector3 n = new Vector3(b.Y - a.Y, 0f, -(b.X - a.X)).Normalized();
            st.SetNormal(n); st.AddVertex(ta); st.AddVertex(tb); st.AddVertex(bb);
            st.SetNormal(n); st.AddVertex(ta); st.AddVertex(bb); st.AddVertex(ba);
        }
        ArrayMesh mesh = st.Commit();
        // Light: a hub cap and a thin ring inside the teeth (the core colour reads as the blade's element).
        var lit = new SurfaceTool();
        lit.AppendFrom(new CylinderMesh { TopRadius = r * 0.28f, BottomRadius = r * 0.28f, Height = 0.1f, RadialSegments = 10, Rings = 1 }, 0, Transform3D.Identity);
        lit.AppendFrom(new TorusMesh { InnerRadius = r * 0.5f, OuterRadius = r * 0.58f, Rings = 24, RingSegments = 3 }, 0,
            new Transform3D(Basis.Identity.Scaled(new Vector3(1f, 0.5f, 1f)), new Vector3(0f, Half + 0.005f, 0f)));
        lit.Commit(mesh);
        _bladeMeshes[weapon] = mesh;
        return mesh;
    }

    /// <summary>A mine as a steel puck with <see cref="WeaponLookDef.DeployPoints"/> prongs (spikes when rough) and a light dome on top.</summary>
    private Mesh MineMesh(int weapon)
    {
        if (_mineMeshes.TryGetValue(weapon, out Mesh? m)) return m;
        WeaponLookDef look = _look[weapon];
        int prongs = Math.Clamp(look.DeployPoints, 0, 12);
        var st = new SurfaceTool();
        st.AppendFrom(new CylinderMesh { TopRadius = 0.26f, BottomRadius = 0.32f, Height = 0.12f, RadialSegments = 12, Rings = 1 }, 0, Transform3D.Identity);
        for (int k = 0; k < prongs; k++)
        {
            var yaw = new Basis(Vector3.Up, Mathf.Tau * k / prongs + 0.4f);
            if (look.DeployRough)
            {
                // A spike leaning out and up (point first along +Y before the lean).
                var lean = new Basis(Vector3.Right, 0.9f);
                st.AppendFrom(new CylinderMesh { TopRadius = 0f, BottomRadius = 0.05f, Height = 0.24f, RadialSegments = 4, Rings = 1 }, 0,
                    new Transform3D(yaw * lean, yaw * new Vector3(0f, 0.09f, 0.3f)));
            }
            else
                st.AppendFrom(new BoxMesh { Size = new Vector3(0.06f, 0.05f, 0.16f) }, 0, new Transform3D(yaw, yaw * new Vector3(0f, 0f, 0.36f)));
        }
        ArrayMesh mesh = st.Commit();
        var lit = new SurfaceTool();
        lit.AppendFrom(new SphereMesh { Radius = 0.13f, Height = 0.13f, RadialSegments = 10, Rings = 4, IsHemisphere = true }, 0,
            new Transform3D(Basis.Identity, new Vector3(0f, 0.06f, 0f)));
        lit.Commit(mesh);
        _mineMeshes[weapon] = mesh;
        return mesh;
    }

    /// <summary>A placed mine: its body, its light (dark while the arming blink is off) and, once armed, a faint ring at its trigger radius.</summary>
    private void PlaceMine(MeshInstance3D node, in DeployableState mine, bool lightOn)
    {
        node.Mesh = MineMesh(mine.Weapon);
        node.MaterialOverride = null;
        node.SetSurfaceOverrideMaterial(0, SteelMaterial());
        node.SetSurfaceOverrideMaterial(1, lightOn ? CoreMaterial(mine.Owner, mine.Weapon) : LightOffMaterial());
        node.Position = new Vector3(mine.X, 0.06f, -mine.Y);
        if (node.GetChildCount() == 0)
            node.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.94f, OuterRadius = 1f, Rings = 32, RingSegments = 3 },
                MaterialOverride = _triggerMat ??= new StandardMaterial3D
                {
                    AlbedoColor = new Color(1f, 1f, 1f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, -0.04f, 0f),
            });
        var trigger = (MeshInstance3D)node.GetChild(0);
        trigger.Visible = mine.ArmTicks == 0;
        trigger.Scale = new Vector3(mine.TriggerRadius, 1f, mine.TriggerRadius);
    }

    /// <summary>An orbiting saw: the toothed blade spinning about its hub.</summary>
    private void PlaceSaw(MeshInstance3D node, int owner, int weapon, float x, float y)
    {
        node.Mesh = BladeMesh(weapon);
        node.MaterialOverride = null;
        node.SetSurfaceOverrideMaterial(0, SteelMaterial());
        node.SetSurfaceOverrideMaterial(1, CoreMaterial(owner, weapon));
        node.Position = new Vector3(x, 0.55f, -y);
        node.RotationDegrees = new Vector3(0f, -(float)(_time * 720.0 % 360.0), 0f);
    }

    /// <summary>True when the weapon has saws out for this player: the saws are the weapon, so its orbiting copy is not drawn.</summary>
    private static bool HasSaws(World w, int p, int weapon)
    {
        foreach ((int owner, int wi, _, _) in w.WeaponMarkers)
            if (owner == p && wi == weapon) return true;
        return false;
    }
}
