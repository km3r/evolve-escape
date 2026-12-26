using System;
using Evolve.Core.Content;
using Evolve.Core.Feedback;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// M6 B5 VFX (presentation only; data in <c>presentation/elements/*.json</c> and <c>presentation/vfx/*.json</c>, rule 9):
/// player projectile cores in their element's shape and motion with a halo for a dual-element weapon (style guide §5–6),
/// enemy bullets as camera-facing hot orbs and pills with a dark rim (§6), and element status looks on model enemies (§5, §10).
/// </summary>
public sealed partial class WorldView
{
    /// <summary>One projectile core shape: its own MultiMesh (kind 0 = neutral orb, then one per element in content order).</summary>
    private sealed class CoreSet
    {
        public required MultiMesh MM;
        public float[] Buf = [];
        public int Cap, Count;
    }

    private CoreSet[] _cores = [];
    private CoreSet? _halo;
    private int[] _weaponKind = [];
    private Color[] _weaponHalo = [];
    private readonly int[] _fillKind = new int[SimConstants.MaxPlayers];
    private int[] _statusLook = [];
    /// <summary>Status channel colours (rise, frost, strobe, spots) for the crowd shader and the model overlays (§16.3 R1).</summary>
    private readonly Color[] _lookColors = [new(1f, 0.48f, 0.1f), new(0.62f, 0.91f, 1f), new(1f, 0.94f, 0.35f), new(0.61f, 0.88f, 0.23f)];
    private readonly System.Collections.Generic.HashSet<ShaderMaterial> _lookColored = [];

    /// <summary>Give a status-look material its channel colours once.</summary>
    private void LookColors(ShaderMaterial? m)
    {
        if (m == null || !_lookColored.Add(m)) return;
        m.SetShaderParameter("look_colors", new Vector3[] { ToV(_lookColors[0]), ToV(_lookColors[1]), ToV(_lookColors[2]), ToV(_lookColors[3]) });
        m.SetShaderParameter("close_camera", Cinematic);
        static Vector3 ToV(Color c) => new(c.R, c.G, c.B);
    }

    /// <summary>0–1: how hard an enemy burns (its rise look), for the menu scene's firelight.</summary>
    public float Burning(in EnemyState e) => StatusMix(e).R;

    /// <summary>
    /// The four status channels of an enemy (§16.3 R1): stacks / max per look (rise, frost, strobe, spots), each capped at
    /// 0.9 so frost 1.0 can mean frozen. Every held status shows; nothing is averaged.
    /// </summary>
    private Color StatusMix(in EnemyState e)
    {
        Span<float> ch = stackalloc float[4];
        for (int s = 0; s < _statusLook.Length; s++)
        {
            if (_statusLook[s] == 0) continue;
            int stacks = e.StatusStacks(s);
            if (stacks == 0) continue;
            float f = 0.3f + 0.6f * stacks / _content.Statuses[s].MaxStacks;
            ch[_statusLook[s] - 1] = MathF.Max(ch[_statusLook[s] - 1], f);
        }
        if (e.FrozenTicks > 0) ch[1] = 1f;
        return new Color(ch[0], ch[1], ch[2], ch[3]);
    }
    private ShaderMaterial[] _coreMats2 = [];
    private BulletDef _bullet = new();

    private static int MotionCode(string? m) => m switch { "flicker" => 1, "sparkle" => 2, "jitter" => 3, "drip" => 4, _ => 0 };
    private static int LookCode(string? l) => l switch { "rise" => 1, "frost" => 2, "strobe" => 3, "spots" => 4, _ => 0 };

    /// <summary>Core sets, per-weapon kinds and halos, status looks. Called once from the constructor.</summary>
    private void BuildVfx(Node3D root, Aabb bounds)
    {
        var sphere = new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 6, Rings = 3 };
        int n = _content.Elements.Count + 1;
        _cores = new CoreSet[n];
        _coreMats2 = new ShaderMaterial[n];
        for (int k = 0; k < n; k++)
        {
            string id = k == 0 ? "vfx/neutral-core" : _content.Elements[k - 1].Id;
            PresentationEntry? pe = Presentation.Entry(id);
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/projectile_core.gdshader"), RenderPriority = 1 };
            mat.SetShaderParameter("motion", MotionCode(pe?.CoreMotion));
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Centred(id) ?? sphere, CustomAabb = bounds };
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _cores[k] = new CoreSet { MM = mm };
            _coreMats2[k] = mat;
        }
        // Dual-element weapons (style guide §5): a halo ring in the second element's colour around the core.
        var ring = new TorusMesh { InnerRadius = 0.17f, OuterRadius = 0.22f, Rings = 12, RingSegments = 4 };
        var haloMM = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = ring, CustomAabb = bounds };
        root.AddChild(new MultiMeshInstance3D { Multimesh = haloMM, MaterialOverride = ProjectileMaterial(renderPriority: 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _halo = new CoreSet { MM = haloMM };

        _weaponKind = new int[_content.WeaponList.Count];
        _weaponHalo = new Color[_content.WeaponList.Count];
        for (int w = 0; w < _weaponKind.Length; w++)
        {
            int found = 0;
            foreach (string tag in _content.WeaponList[w].Tags)
            {
                int e = ElementIndex(tag);
                if (e < 0) continue;
                if (found == 0) _weaponKind[w] = e + 1;
                else if (found == 1) _weaponHalo[w] = new Color(_content.Elements[e].Color);
                found++;
            }
        }
        _statusLook = new int[_content.Statuses.Count];
        for (int s = 0; s < _statusLook.Length; s++)
        {
            int e = _content.Statuses[s].Element is string tag ? ElementIndex(tag) : -1;
            _statusLook[s] = e >= 0 ? LookCode(Presentation.Entry(_content.Elements[e].Id)?.StatusLook) : 0;
        }
        // §16.3 R1: each look is one shader channel in its element's colour (a later element on the same look shares it).
        for (int e = _content.Elements.Count - 1; e >= 0; e--)
            if (LookCode(Presentation.Entry(_content.Elements[e].Id)?.StatusLook) is int code and > 0)
                _lookColors[code - 1] = new Color(_content.Elements[e].Color);
        _bullet = Presentation.Entry("vfx/enemy-bullet")?.Bullet ?? new BulletDef();
    }

    private int ElementIndex(string tag)
    {
        for (int e = 0; e < _content.Elements.Count; e++)
            if (_content.Elements[e].Tag == tag) return e;
        return -1;
    }

    /// <summary>The presentation model of <paramref name="id"/> as one surface centred on its bounds (so it spins and flies about its middle).</summary>
    private Mesh? Centred(string id)
    {
        if (Presentation.MeshFor(id) is not Mesh src) return null;
        Vector3 c = src.GetAabb().GetCenter();
        var st = new SurfaceTool();
        for (int s = 0; s < src.GetSurfaceCount(); s++) st.AppendFrom(src, s, new Transform3D(Basis.Identity, -c));
        return st.Commit();
    }

    /// <summary>A shot's core kind as its owner fires it: the weapon's first element, else the owner's character fill, else neutral.</summary>
    private int Kind(int owner, int weapon) =>
        _weaponKind[weapon] != 0 || owner < 0 || owner >= SimConstants.MaxPlayers ? _weaponKind[weapon] : _fillKind[owner];

    private void ReadFillKinds(World w)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            _fillKind[p] = w.IsActive(p) && w.Character(p)?.ElementFill is string tag && ElementIndex(tag) is int e && e >= 0 ? e + 1 : 0;
    }

    private static void Ensure(CoreSet set, int n)
    {
        if (n <= set.Cap) return;
        set.Cap = NextPow2(Math.Max(n, 16));
        set.MM.InstanceCount = set.Cap;
        set.Buf = new float[set.Cap * ProjectileStride];
    }

    private void RenderProjectiles(World w, float a)
    {
        ReadOnlySpan<ProjectileState> shots = w.Projectiles;
        int n = shots.Length;
        EnsureProjectiles(n);
        float[] trail = _trailBuf;
        // Size each core set to its own share (a full-size buffer per set would upload 6× the data every frame).
        if (_shotKind.Length < n) _shotKind = new int[NextPow2(n)];
        if (_shotSet.Length < n) _shotSet = new CoreSet[NextPow2(n)];
        int halos = 0;
        foreach (CoreSet set in _allSets) set.Count = 0;
        for (int i = 0; i < n; i++)
        {
            int kind = _shotKind[i] = Kind(shots[i].Owner, shots[i].Weapon);
            CoreSet shotSet = _shotSet[i] = ShotSet(kind, shots[i].Weapon); // the weapon's own shape (G6), else the element core
            shotSet.Count++;
            if (_weaponHalo[shots[i].Weapon].A > 0f) halos++;
        }
        foreach (CoreSet set in _allSets) { Ensure(set, set.Count); set.Count = 0; }
        Ensure(_halo!, halos);
        _halo!.Count = 0;
        if (_flashSetting != A11y.FlashReduction)
        {
            _flashSetting = A11y.FlashReduction;
            foreach (ShaderMaterial m in _coreMats2) m.SetShaderParameter("reduce_flash", _flashSetting);
        }

        for (int i = 0; i < n; i++)
        {
            ref readonly ProjectileState p = ref shots[i];
            float cx = Lerp(p.PrevX, p.X, a), cy = Lerp(p.PrevY, p.Y, a);
            // A new shot starts at its weapon's muzzle and runs straight onto the sim path (WorldView.Muzzle.cs).
            Vector3 off = ShotOffset(w, i, n, a, MathF.Sqrt(p.VX * p.VX + p.VY * p.VY), out float trailShare);
            cx += off.X;
            cy -= off.Z;
            WeaponLookDef look = _look[p.Weapon];
            float h = ProjectileHeight + off.Y, tl = TrailLength * trailShare * look.TrailLength, tw = look.TrailWidth;
            Color c = Core(p.Owner, p.Weapon);
            // C10 / Issue 23: an aimed weapon's fallback shot draws smaller, fainter, with a short greyish trail (aimState data).
            bool fallbackShot = IsModeAimed(p.Weapon) && !p.Aimed;
            AimStateDef cues = AimCues;
            float k = fallbackShot ? cues.FallbackShotScale : 1f, op = fallbackShot ? ProjectileOpacity * cues.FallbackShotAlpha : ProjectileOpacity;
            if (fallbackShot)
            {
                tl *= cues.FallbackTrailLength;
                LastFallbackShot = (k, cues.FallbackTrailLength, cues.FallbackTrailSaturation);
            }
            float speed = MathF.Sqrt(p.VX * p.VX + p.VY * p.VY);
            float dx = speed > 1e-5f ? p.VX / speed : 1f, dz = speed > 1e-5f ? -p.VY / speed : 0f;

            // Core: the element's shape pointing along the flight (basis X = (dz, 0, -dx), Y = up, Z = (dx, 0, dz)).
            CoreSet set = _shotSet[i];
            WriteShot(set.Buf, set.Count++ * ProjectileStride, k * look.ShotWidth, k * look.ShotLength, dx, dz, cx, cy, h, c, op);
            if (_weaponHalo[p.Weapon].A > 0f)
                WriteShot(_halo.Buf, _halo.Count++ * ProjectileStride, k, k, dx, dz, cx, cy, h, _weaponHalo[p.Weapon], op);

            // Trail: along the velocity, behind the core, in the owner's color (<= 25% of the projectile's area). It grows
            // out of the muzzle while a new shot blends onto its path.
            int o = i * ProjectileStride;
            Color oc = fallbackShot ? Desaturate(PlayerColors[p.Owner], cues.FallbackTrailSaturation) : PlayerColors[p.Owner];
            trail[o + 0] = dz * tw; trail[o + 1] = 0f; trail[o + 2] = dx * tl; trail[o + 3] = cx - dx * tl * 0.5f;
            trail[o + 4] = 0f; trail[o + 5] = 1f; trail[o + 6] = 0f; trail[o + 7] = h;
            trail[o + 8] = -dx * tw; trail[o + 9] = 0f; trail[o + 10] = dz * tl; trail[o + 11] = -cy - dz * tl * 0.5f;
            trail[o + 12] = oc.R; trail[o + 13] = oc.G; trail[o + 14] = oc.B; trail[o + 15] = ProjectileOpacity * 0.85f;
        }
        foreach (CoreSet set in _allSets) Flush(set);
        Flush(_halo);
        RenderingServer.MultimeshSetBuffer(_trailMM.GetRid(), trail);
        _trailMM.VisibleInstanceCount = n;
        _visibleShots = n;
    }

    private int _visibleShots;
    private int[] _shotKind = [];
    private bool _flashSetting;

    /// <summary>One core instance: <paramref name="kw"/> across the flight (X, Y), <paramref name="kl"/> along it (Z).</summary>
    private static void WriteShot(float[] b, int o, float kw, float kl, float dx, float dz, float cx, float cy, float h, Color c, float alpha)
    {
        b[o + 0] = dz * kw; b[o + 1] = 0f; b[o + 2] = dx * kl; b[o + 3] = cx;
        b[o + 4] = 0f; b[o + 5] = kw; b[o + 6] = 0f; b[o + 7] = h;
        b[o + 8] = -dx * kw; b[o + 9] = 0f; b[o + 10] = dz * kl; b[o + 11] = -cy;
        b[o + 12] = c.R; b[o + 13] = c.G; b[o + 14] = c.B; b[o + 15] = alpha;
    }

    private static void Flush(CoreSet set)
    {
        if (set.Count > 0) RenderingServer.MultimeshSetBuffer(set.MM.GetRid(), set.Buf);
        set.MM.VisibleInstanceCount = set.Count;
    }

    private const int BulletStride = 16; // 12 transform + 4 custom

    /// <summary>
    /// Enemy bullets (style guide §6): camera-facing quads, a white-hot centre, hostile body and a dark rim; a pill along its
    /// flight when fast, the heavy large orb when big. Drawn above player shots, never fogged.
    /// </summary>
    private void RenderEnemyBullets(World w, float a)
    {
        if (_bulletMM == null)
        {
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/enemy_bullet.gdshader"), RenderPriority = 5 };
            mat.SetShaderParameter("hostile", HostileColor);
            mat.SetShaderParameter("core", _bullet.Core);
            mat.SetShaderParameter("rim_pixels", _bullet.RimPixels);
            mat.SetShaderParameter("rim_cap", _bullet.RimCap);
            _bulletMM = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One },
                CustomAabb = new Aabb(new Vector3(-60f, -2f, -45f), new Vector3(120f, 6f, 90f)),
            };
            _root.AddChild(new MultiMeshInstance3D { Multimesh = _bulletMM, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        ReadOnlySpan<EnemyBulletState> bullets = w.EnemyBullets;
        int n = bullets.Length;
        if (n > _bulletCap)
        {
            _bulletCap = NextPow2(n);
            _bulletMM.InstanceCount = _bulletCap;
            _bulletBuf = new float[_bulletCap * BulletStride];
        }
        Basis cam = Camera.GlobalBasis;
        Vector3 right = cam.X, up = cam.Y, back = cam.Z;
        for (int i = 0; i < n; i++)
        {
            ref readonly EnemyBulletState b = ref bullets[i];
            float speed = MathF.Sqrt(b.VX * b.VX + b.VY * b.VY);
            // The flight direction on screen: the velocity projected on the camera plane.
            var v = new Vector3(b.VX, 0f, -b.VY);
            float vr = v.Dot(right), vu = v.Dot(up), len = MathF.Sqrt(vr * vr + vu * vu);
            float sx = len > 1e-5f ? vr / len : 1f, sy = len > 1e-5f ? vu / len : 0f;
            float aspect = speed > _bullet.PillSpeed ? _bullet.PillStretch : 1f;
            float d = b.Radius * 2f * (Cinematic ? 0.45f : 1.15f); // a little over the true radius, never under it (menu scene: small, nobody dodges there)
            Vector3 ax = (right * sx + up * sy) * d * aspect, ay = (right * -sy + up * sx) * d;
            float x = Lerp(b.PrevX, b.X, a), z = -Lerp(b.PrevY, b.Y, a);
            int o = i * BulletStride;
            _bulletBuf[o + 0] = ax.X; _bulletBuf[o + 1] = ay.X; _bulletBuf[o + 2] = back.X; _bulletBuf[o + 3] = x;
            _bulletBuf[o + 4] = ax.Y; _bulletBuf[o + 5] = ay.Y; _bulletBuf[o + 6] = back.Y; _bulletBuf[o + 7] = 0.7f;
            _bulletBuf[o + 8] = ax.Z; _bulletBuf[o + 9] = ay.Z; _bulletBuf[o + 10] = back.Z; _bulletBuf[o + 11] = z;
            _bulletBuf[o + 12] = aspect; _bulletBuf[o + 13] = b.Radius >= _bullet.LargeRadius ? 1f : 0f; _bulletBuf[o + 14] = 0f; _bulletBuf[o + 15] = 0f;
        }
        if (_bulletCap > 0) RenderingServer.MultimeshSetBuffer(_bulletMM.GetRid(), _bulletBuf);
        _bulletMM.VisibleInstanceCount = n;
    }

    /// <summary>
    /// The element status looks on a model enemy (style guide §5, §10; §16.3 R1): every held status at once, one channel
    /// each, as instance uniforms read by the overlay (hostile rim or elite overlay; status_look.gdshaderinc).
    /// </summary>
    private readonly System.Collections.Generic.Dictionary<GeometryInstance3D, (Color Mix, float H)> _statusSet = [];

    private void SetStatusLook(GeometryInstance3D g, in EnemyState e, float height, bool smooth = false)
    {
        Color mix = StatusMix(e);
        if (e.FrozenTicks > 0) mix.G = 0.9f; // a model shows the freeze with its ice shell; the frost layer stays at full
        if (mix.R + mix.G + mix.B + mix.A <= 0f && BenchStatus(e, out int bl)) // §16 bench load
        {
            Span<float> ch = [0f, 0f, 0f, 0f];
            ch[bl - 1] = 0.8f;
            mix = new Color(ch[0], ch[1], ch[2], ch[3]);
        }
        if (g.MaterialOverlay is ShaderMaterial om) LookColors(om);
        // Only push changes: instance uniforms on every model enemy every frame cost main-thread time (iGPU bench).
        var now = (mix, height);
        if (_statusSet.TryGetValue(g, out var was) && was == now) return;
        _statusSet[g] = now;
        g.SetInstanceShaderParameter("status_mix", mix);
        g.SetInstanceShaderParameter("status_height", height);
        g.SetInstanceShaderParameter("status_body", smooth ? new Vector3(0f, -1f, 0f) : StatusBody(g));
    }

    /// <summary>
    /// The body ellipsoid for the overlays' smooth normal (F12): centre height, horizontal and vertical radius in metres
    /// around the node, from the model's own bounds and the node's scale.
    /// </summary>
    private static Vector3 StatusBody(GeometryInstance3D g)
    {
        Aabb box = g.GetAabb();
        Vector3 sc = g.GlobalTransform.Basis.Scale;
        float s = MathF.Max(sc.X, sc.Z);
        return new Vector3((box.Position.Y + box.Size.Y * 0.5f) * sc.Y, MathF.Max(box.Size.X, box.Size.Z) * 0.5f * s, MathF.Max(0.05f, box.Size.Y * 0.5f * sc.Y));
    }
}
