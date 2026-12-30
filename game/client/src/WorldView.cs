using System;
using System.Linq;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Greybox renderer (M0 Issues 9–10), following docs/art/style-guide.md. Read-only: it never changes the sim.
/// <list type="bullet">
/// <item>Camera: orthographic, fixed pitch, easing toward the sim's <see cref="World.CameraTarget"/> (which also drives the hard wall).</item>
/// <item>Enemies: one MultiMesh, per-instance data uploaded as one float buffer per frame, walk cycle in the vertex shader,
///       status tint from the statuses' element colors, hit flash.</item>
/// <item>Projectiles: an element-colored core (white without an element) plus a thin owner-colored trail; two MultiMeshes.</item>
/// </list>
/// Colors come from the element registry by ID, never from a hardcoded element list. Sim (x, y) maps to Godot (x, 0, -y).
/// </summary>
public sealed partial class WorldView
{
    /// <summary>Player colors (style guide review notes: P1 blue, P2 amber, P3 mint, P4 violet).</summary>
    /// <summary>The player colours P1–P4 from <c>presentation/palette.json</c> (Q-116 lightness ladder, M4 Issue 9; linted).</summary>
    public static readonly Color[] PlayerColors = LoadPalette();

    private static Color[] LoadPalette()
    {
        Evolve.Core.Feedback.PaletteDef p;
        try { p = Evolve.Core.Feedback.PaletteDef.Load(System.IO.Path.Combine(ContentPaths.ContentRoot(), "base", "presentation", "palette.json")); }
        catch (Exception e) when (e is System.Text.Json.JsonException or System.IO.IOException) { GD.PrintErr($"palette.json: {e.Message}"); p = new(); }
        var colors = new Color[SimConstants.MaxPlayers];
        for (int i = 0; i < colors.Length; i++) colors[i] = new Color(i < p.Players.Length ? p.Players[i] : "#FFFFFF");
        return colors;
    }

    /// <summary>The reserved hostile colour (palette.json <c>hostile</c>; style guide §5): enemy accents.</summary>
    public static readonly Color HostileColor = LoadHostile();

    private static Color LoadHostile()
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(ContentPaths.ContentRoot(), "base", "presentation", "palette.json")));
            if (doc.RootElement.TryGetProperty("hostile", out var h) && h.GetString() is string hex) return new Color(hex);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or System.IO.IOException) { GD.PrintErr($"palette.json: {e.Message}"); }
        return new Color("#FF2D55");
    }

    private static readonly Color NeutralCore = new("#F2F2F2");
    private const int EnemyStride = 20;      // 12 transform + 4 color + 4 custom
    private const int ProjectileStride = 16; // 12 transform + 4 color
    private const float EnemyHeight = 0.5f;
    private const float ProjectileHeight = 0.6f;
    private const float TrailLength = 0.7f;
    private const float ProjectileOpacity = 0.8f; // "Player VFX opacity" default (style guide §6)

    private readonly Node3D _root;
    private readonly ContentSet _content;
    private readonly CameraRules _rules;
    private readonly MultiMesh _enemyMM, _trailMM;
    private float[] _enemyBuf = [], _trailBuf = [];
    private int _enemyCap, _projCap;
    private readonly MeshInstance3D[] _players = new MeshInstance3D[SimConstants.MaxPlayers];
    private readonly MeshInstance3D[,] _weapons = new MeshInstance3D[SimConstants.MaxPlayers, 8];
    // Weapon readiness on the model (ui-ux §4, user 2026-11-06: no HUD for it): an additive glow on each held weapon.
    private readonly StandardMaterial3D[,] _readyGlow = new StandardMaterial3D[SimConstants.MaxPlayers, 8];
    private readonly float[,] _cycle = new float[SimConstants.MaxPlayers, 8];
    private readonly float[,] _prevCooldown = new float[SimConstants.MaxPlayers, 8];
    private readonly double[,] _glintUntil = new double[SimConstants.MaxPlayers, 8];

    /// <summary>The old heat arc at the feet; the HUD's character gauge under the HP bar replaces it (ui-ux §4 budget).</summary>
    public bool ShowHeatArc { get; set; }

    /// <summary>A player's body centre in the world this frame (interpolated), for in-world HUD anchors.</summary>
    public Vector3 PlayerPosition(int p) => _players[p].Position;
    private readonly StandardMaterial3D[] _weaponMats;
    private readonly bool[] _weaponHeld;
    private readonly bool[] _weaponAimed;
    private readonly MeshInstance3D[] _aimArrows = new MeshInstance3D[SimConstants.MaxPlayers];
    private readonly StandardMaterial3D[] _aimBright = new StandardMaterial3D[SimConstants.MaxPlayers];
    private readonly StandardMaterial3D[] _aimDim = new StandardMaterial3D[SimConstants.MaxPlayers];
    private readonly Color[] _statusColor;
    private readonly Color[] _weaponCore;
    private readonly float[] _enemyScale;
    private Node3D? _arena;
    private ArenaLayout? _arenaShown;
    private float _arenaW, _arenaD;
    private float _camX, _camY, _camSize;
    private bool _camReady;
    private double _time;

    public Camera3D Camera { get; }
    public DirectionalLight3D Sun { get; }
    public Godot.Environment Environment => _env!;
    /// <summary>Dev flag <c>--camera-size</c>: pin the orthographic size (art review shots at max zoom 28.6 or closest 18). Display only.</summary>
    public float? CameraSizeOverride { get; set; }
    /// <summary>Art review only (--camera-pitch): a different camera pitch in degrees, e.g. 10 for a side view of a gait.</summary>
    public float? CameraPitchOverride { get; set; }
    /// <summary>Art review (<c>--camera-enemy</c>): the camera centres on the first enemy instead of the players.</summary>
    public bool CameraFollowEnemy { get; set; }
    /// <summary>Art review only (--no-gait): rigged characters move the pre-gait way (run clip, snapped facing), for before/after.</summary>
    public bool GaitEnabled { get; set; } = true;
    /// <summary>Art review only (--motion-demo): draws a player as out (down pose, then revive) while the sim has them standing.</summary>
    public Func<int, bool>? ReviewOut { get; set; }

    private Godot.Environment? _env;
    private float _saturation = 1f;

    /// <summary>World colour saturation (1 = normal): the solo second wind drains it to 40% while down (ui-ux §14).</summary>
    public float Saturation
    {
        get => _saturation;
        set
        {
            if (_env == null || MathF.Abs(value - _saturation) < 1e-3f) return;
            _saturation = value;
            _env.AdjustmentEnabled = value < 0.999f;
            _env.AdjustmentSaturation = value;
        }
    }

    public int VisibleEnemies => _enemyMM.VisibleInstanceCount;
    public int VisibleProjectiles => _visibleShots;
    public int VisibleTrails => _trailMM.VisibleInstanceCount;

    /// <summary>Hit feedback and sounds (presentation only, M1 Issue 23).</summary>
    public Feedback Feedback { get; }

    /// <summary>Models by content ID (presentation data, Issue 24); null entries draw greybox.</summary>
    public Presentation Presentation { get; }

    private readonly Mesh?[] _enemyModel;
    private readonly int _pushedOver;
    private readonly Mesh?[] _weaponModel;
    private Mesh _weaponGreybox = null!;
    private readonly Mesh?[] _playerGreybox = new Mesh?[SimConstants.MaxPlayers];
    private readonly Material?[] _playerGreyboxMat = new Material?[SimConstants.MaxPlayers];
    /// <summary>A character model, as a child of the body pivot (so the ring and the out/dash poses stay as they are).</summary>
    private readonly MeshInstance3D?[] _playerModel = new MeshInstance3D?[SimConstants.MaxPlayers];
    // Rigged characters (Q-120 (b)): the instanced scene root (posed like a static model) and its clip player.
    private readonly Node3D?[] _playerRig = new Node3D?[SimConstants.MaxPlayers];
    private readonly string?[] _playerRigId = new string?[SimConstants.MaxPlayers];
    private readonly AnimationPlayer?[] _playerAnim = new AnimationPlayer?[SimConstants.MaxPlayers];
    private readonly bool[] _wasOut = new bool[SimConstants.MaxPlayers];
    private readonly PresentationEntry?[] _playerModelEntry = new PresentationEntry?[SimConstants.MaxPlayers];
    private const float BodyCentre = 0.85f;
    private readonly (float X, float Z)[] _facing = [(0f, 1f), (0f, 1f), (0f, 1f), (0f, 1f)];
    // Procedural character motion (Q-120 (a), M6 B0): smoothed move amount 0-1, stride phase, the move direction.
    private readonly float[] _moveAmt = new float[SimConstants.MaxPlayers];
    private readonly float[] _stride = new float[SimConstants.MaxPlayers];
    private readonly (float X, float Z)[] _moveDir = [(0f, 1f), (0f, 1f), (0f, 1f), (0f, 1f)];
    private readonly MeshInstance3D?[] _patch = new MeshInstance3D?[SimConstants.MaxPlayers];
    private double _animTime = -1;
    private double _animDt; // this frame's step for the manually driven clip players
    private readonly Dictionary<int, List<MeshInstance3D>> _modelEnemies = [];

    private readonly Dictionary<int, (float X, float Y, float Phase)> _stopPose = [];
    private StandardMaterial3D? _hurtOverlay;

    /// <summary>
    /// A close-up view for the main menu scene (MenuScene.cs): hero models, no HUD marks in the world (rings, patches, aim
    /// and lock marks, damage numbers) and a perspective camera its owner moves.
    /// </summary>
    public bool Cinematic { get; }

    /// <summary>Menu scene: 0–1, how much the floor shines (set before the first <see cref="Render"/>). 0 in play.</summary>
    public float FloorGloss { get; set; }
    /// <summary>The menu scene's floor sits on its own render layer, so its rim light can leave it out.</summary>
    public const uint FloorLayer = 2u;

    /// <summary>The content IDs whose models this view loads and warms up (the menu scene's few); null = everything.</summary>
    private readonly IReadOnlySet<string>? _only;
    private bool Wanted(string id) => _only == null || _only.Contains(id);

    public WorldView(Node3D root, ContentSet content, bool cinematic = false, IReadOnlySet<string>? only = null, Presentation? presentation = null)
    {
        _root = root;
        Cinematic = cinematic;
        _only = only;
        Feedback = new Feedback(root, content);
        _pulseCue = content.CueIndex(EngineCues.PlayerPulse);
        _jackpotCue = content.CueIndex(EngineCues.Jackpot);
        _waveRollCue = content.CueIndex(EngineCues.WaveRoll);
        _linkSavedCue = content.CueIndex(EngineCues.LinkSaved);
        _healPulseCue = content.CueIndex(EngineCues.HealPulse);
        _mendedCue = content.CueIndex(EngineCues.Mended);
        Presentation = presentation ?? Presentation.Load(ContentPaths.ContentRoot(), hero: cinematic); // the launch hands over one whose models are ready
        Feedback.Numbers = !cinematic;
        _enemyModel = new Mesh?[content.EnemyList.Count];
        _pushedOver = content.CueIndex(Evolve.Core.Content.EngineCues.PushedOver);
        for (int d = 0; d < _enemyModel.Length; d++) _enemyModel[d] = Wanted(content.EnemyList[d].Id) ? Presentation.MeshFor(content.EnemyList[d].Id) : null;
        _weaponModel = new Mesh?[content.WeaponList.Count];
        for (int w = 0; w < _weaponModel.Length; w++) _weaponModel[w] = Wanted(content.WeaponList[w].Id) ? Presentation.MeshFor(content.WeaponList[w].Id) : null;
        _content = content;
        _rules = new CameraRules(content.Camera);

        root.AddChild(new WorldEnvironment
        {
            Environment = _env = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.06f, 0.07f, 0.08f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.8f, 0.85f, 0.9f),
                AmbientLightEnergy = 0.5f,
            },
        });
        var sun = new DirectionalLight3D { ShadowEnabled = true, DirectionalShadowMaxDistance = 80f };
        root.AddChild(sun);
        sun.RotationDegrees = new Vector3(-58f, 28f, 0f);

        Camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            KeepAspect = Camera3D.KeepAspectEnum.Height, // size = visible vertical extent (style guide §1)
            Size = content.Camera.MaxSize,
            Current = true,
        };
        root.AddChild(Camera);
        Camera.RotationDegrees = new Vector3(-content.Camera.PitchDegrees, 0f, 0f);
        Sun = sun;

        // Statuses tint by their element's color; element-less statuses use a neutral light.
        _statusColor = new Color[content.Statuses.Count];
        for (int s = 0; s < content.Statuses.Count; s++)
        {
            string? tag = content.Statuses[s].Element;
            ElementDef? el = tag != null ? content.ElementForTag(tag) : null;
            _statusColor[s] = el != null ? new Color(el.Color) : new Color(0.9f, 0.9f, 0.9f);
        }
        _enemyScale = new float[content.EnemyList.Count];
        for (int e = 0; e < _enemyScale.Length; e++) _enemyScale[e] = content.EnemyList[e].Stats.Radius / 0.4f;
        _weaponCore = new Color[content.WeaponList.Count];
        for (int w = 0; w < _weaponCore.Length; w++)
            _weaponCore[w] = content.WeaponElement(w) is ElementDef el ? new Color(el.Color) : NeutralCore;

        // Weapon models (greybox, Q-067): auto weapons orbit the character, aimed and hybrid weapons are held and point.
        _weaponMats = new StandardMaterial3D[content.WeaponList.Count];
        _weaponHeld = new bool[content.WeaponList.Count];
        _weaponAimed = new bool[content.WeaponList.Count];
        for (int w = 0; w < _weaponMats.Length; w++)
        {
            _weaponMats[w] = new StandardMaterial3D { AlbedoColor = _weaponCore[w].Lerp(new Color(0.55f, 0.57f, 0.6f), 0.35f) };
            _weaponHeld[w] = !System.Linq.Enumerable.Contains(content.WeaponList[w].Tags, EngineTags.ModeAuto);
            _weaponAimed[w] = _weaponHeld[w];
        }
        var weaponMesh = new BoxMesh { Size = new Vector3(0.18f, 0.18f, 0.6f) };
        _weaponGreybox = weaponMesh;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            for (int i = 0; i < _weapons.GetLength(1); i++)
            {
                _weapons[p, i] = new MeshInstance3D { Mesh = weaponMesh, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(_weapons[p, i]);
            }

        // Aim indicator (ui-ux priority 3: aimed-weapon state at the character): bright while hand-aiming, dim on fallback.
        var arrowMesh = new BoxMesh { Size = new Vector3(0.16f, 0.02f, 1.3f) };
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            // Aim arrow: ~70% opacity while aiming, fainter on fallback (M1 playtest C9).
            _aimBright[p] = new StandardMaterial3D
            {
                AlbedoColor = PlayerColors[p].Lightened(0.45f) with { A = 0.7f }, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, // indicator meshes carry their own fades (G6)
            };
            _aimDim[p] = new StandardMaterial3D
            {
                AlbedoColor = PlayerColors[p].Darkened(0.35f) with { A = 0.3f },
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _aimArrows[p] = new MeshInstance3D { Mesh = arrowMesh, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            root.AddChild(_aimArrows[p]);
        }

        var bounds = new Aabb(new Vector3(-60f, -2f, -45f), new Vector3(120f, 6f, 90f)); // fixed: no per-frame AABB rebuild

        var enemyMesh = new CapsuleMesh { Radius = 0.4f, Height = 1.0f, RadialSegments = 8, Rings = 2 };
        var enemyMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/enemy.gdshader") };
        _enemyMaterial = enemyMaterial;
        // Elite trait overlay colors (bitfield value = trait index + 1; the shader holds up to 7 traits).
        var eliteColors = new Vector3[8];
        for (int t = 0; t < content.EliteTraits.Count && t < 7; t++)
        {
            var c = new Color(content.EliteTraits[t].Color);
            eliteColors[t + 1] = new Vector3(c.R, c.G, c.B);
        }
        enemyMaterial.SetShaderParameter("elite_colors", eliteColors);
        // Cartoon outline on the crowd too (style guide §2): a hull pass that shares the walk cycle.
        enemyMaterial.NextPass = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/enemy_outline.gdshader") };
        enemyMesh.Material = enemyMaterial;
        _enemyMM = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = enemyMesh,
            CustomAabb = bounds,
        };
        root.AddChild(new MultiMeshInstance3D { Multimesh = _enemyMM });

        BuildVfx(root, bounds); // element cores, halos, status looks (M6 B5)
        BuildMuzzle(); // shots leave their weapon (WorldView.Muzzle.cs)
        BuildLooks(root, bounds); // per-weapon shot, muzzle, streak and aim looks (WorldView.Looks.cs, G6)

        // Trail: a thin box along -Z of its own basis, scaled to TrailLength, sitting behind the core.
        var trailMesh = new BoxMesh { Size = new Vector3(0.07f, 0.03f, 1f) };
        trailMesh.Material = ProjectileMaterial(renderPriority: 0);
        _trailMM = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = trailMesh, CustomAabb = bounds };
        root.AddChild(new MultiMeshInstance3D { Multimesh = _trailMM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        EnsureEnemies(256);
        EnsureProjectiles(512);

        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _players[p] = new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.5f, Height = 1.7f, RadialSegments = 10, Rings = 2 },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = PlayerColors[p].Lerp(new Color(0.75f, 0.75f, 0.75f), 0.45f),
                    DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
                    NextPass = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader") }, // cartoon outline (style guide §2)
                },
                Visible = false,
            };
            root.AddChild(_players[p]);
            // Ground ring in the player color (identity lives on the ring, style guide §3).
            var ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.55f, OuterRadius = 0.7f, Rings = 24, RingSegments = 4 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = PlayerColors[p], ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                Position = new Vector3(0f, -0.82f, 0f),
                Scale = new Vector3(1f, 0.15f, 1f),
                Visible = !cinematic,
            };
            _players[p].AddChild(ring);
        }
    }

    /// <summary>Draw the world, interpolating between the previous and current tick by <paramref name="alpha"/> (0..1).</summary>
    private ShaderMaterial? _enemyMaterial;
    private readonly Dictionary<int, double> _hitFlashAt = [];

    public void Render(World world, float alpha, float delta)
    {
        Feedback.Frame(delta);
        _time += delta;
        // Flash reduction (§20.7.2): status glows hold steady (the Shock strobe), vertex motion stays.
        _enemyMaterial?.SetShaderParameter("steady_status", A11y.FlashReduction);
        _modelHostileRim?.SetShaderParameter("steady_status", A11y.FlashReduction);
        foreach (ShaderMaterial? m in _eliteOverlays.Values) m?.SetShaderParameter("steady_status", A11y.FlashReduction);
        LookColors(_enemyMaterial); // §16.3 R1 channel colours (once per material)
        LookColors(_modelHostileRim);
        foreach (ShaderMaterial? m in _eliteOverlays.Values) LookColors(m);
        A11y.Flash("status-glow", 0.002f, 0.6f, A11y.FlashReduction ? 0f : 2.7f);
        EnsureArena(world.Arena);
        EnsureDirt(world);
        RenderShaft(world); // the lift shaft sliding past the deck (WorldView.Stage.cs)
        UpdateCover(world.Arena);
        ReadFills(world);
        RenderPlayers(world, alpha);
        RenderMuzzleFlashes(world);
        RenderStreams(world, delta); // flames, sprays and swing dust (WorldView.Streams.cs)
        RenderEnemies(world, alpha);
        RenderProjectiles(world, alpha);
        RenderZones(world); // the plain zones and renderer/stripes features
        RenderWallSegments(world); // renderer/wall-segment features (the force-field doors)
        RenderFloorHazards(world); // renderer/spores and renderer/pit features (Biome 2)
        RenderGirders(world); // renderer/girder: the beam the lift passes
        RenderFallers(); // enemies pushed over an open edge
        RenderEngines(world); // renderer/engine: the lift engines of an Ascend wave
        RenderAttackSources(world); // rig-driver/attack-sources: where a boss's attacks come from (G1)
        if (!Cinematic) RenderTelegraphs(world);
        RenderOvergrown(world, alpha); // tunnel trails, heal cords, healing motes
        RenderBroods(world); // a Hive Node about to birth
        RenderBossLink(world); // the cord between bosses that share a fight
        RenderFlights(world, alpha); // lobbed acid on its way to its landing circle
        if (!Cinematic) RenderAttackVolumes(world); // M6 B5 r4
        RenderEnemyBullets(world, alpha);
        if (!Cinematic) RenderPickups(world, alpha);
        RenderHealPickups(world);
        GroundRings(world);
        RenderAbilities(world); // WorldView.Abilities.cs
        RenderShields(world, alpha);
        UpdateFlashes();
        UpdateFx();
        TrimSparks();
        RenderWeaponEntities(world, alpha);
        UpdateCamera(world, delta);
        if (VfxLineup && !_lineupBuilt) BuildLineup(); // --vfx-lineup (art review)
        FollowLineup();
        BenchVfxFrame(world, delta); // --bench-vfx (M6 B5 lock)
    }

    /// <summary>
    /// Ground effect quad using the style guide's edge rule. Hostile shapes draw on top of everything; friendly ones under
    /// characters. M0 has no sim ground effects yet, so the crowd scene places one of each for review.
    /// </summary>
    public MeshInstance3D AddGroundEffect(float x, float y, float radius, bool hostile, Color tint) =>
        AddGroundEffect(x, y, radius, radius, hostile, tint, rectangle: false);

    private MeshInstance3D AddGroundEffect(float x, float y, float halfW, float halfD, bool hostile, Color tint, bool rectangle)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ground_effect.gdshader"), RenderPriority = hostile ? 10 : -1 };
        material.SetShaderParameter("hostile", hostile);
        material.SetShaderParameter("rectangle", rectangle);
        material.SetShaderParameter("tint", tint);
        material.SetShaderParameter("half_size", new Vector2(halfW, halfD));
        var node = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(halfW * 2f, halfD * 2f) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(x, hostile ? 0.03f : 0.02f, -y),
        };
        _root.AddChild(node);
        return node;
    }

    /// <summary>
    /// Sim zones as ground decals (hostile = hard edge, friendly = soft, tinted by the zone's element or status). A zone that
    /// belongs to an arena feature drawn by <c>renderer/stripes</c> (the live floor) is electrified: arcs, a strike as it goes
    /// live, and its hot edge burning down with the time it has left (user 2026-11-17: "the area effect that lingered wasn't clear").
    /// </summary>
    private void RenderZones(World w)
    {
        CollectFeatureZones(w);
        var live = new HashSet<int>();
        foreach (ZoneState z in w.Zones)
        {
            live.Add(z.Id);
            if (!_zoneNodes.TryGetValue(z.Id, out MeshInstance3D? node))
            {
                Color tint = new(0.8f, 0.9f, 0.8f);
                if (z.Weapon >= 0) tint = Core(z.Owner, z.Weapon);
                else if (z.Status >= 0 && z.Status < _statusColor.Length) tint = _statusColor[z.Status];
                node = _zoneNodes[z.Id] = z.Radius > 0f
                    ? AddGroundEffect(z.X, z.Y, z.Radius, z.Radius, z.Hostile, tint, rectangle: false)
                    : AddGroundEffect(z.X, z.Y, z.HalfWidth, z.HalfDepth, z.Hostile, tint, rectangle: true);
                // A trail is many clouds on top of each other: each one fainter, so enemies and warnings stay readable.
                // Someone standing still piles them on one spot: each new one there fainter still.
                if (z.Weapon >= 0 && _content.WeaponDelivery(z.Weapon).Params is Evolve.Core.Weapons.TrailParams)
                {
                    int under = 1;
                    foreach (ZoneState o in w.Zones)
                        if (o.Id < z.Id && o.Owner == z.Owner && o.Weapon == z.Weapon && MathF.Abs(o.X - z.X) + MathF.Abs(o.Y - z.Y) < 0.6f) under++;
                    ((ShaderMaterial)node.MaterialOverride).SetShaderParameter("strength", 0.5f / under);
                }
                if (_stripeZones.TryGetValue(z.Id, out int kind))
                {
                    ((ShaderMaterial)node.MaterialOverride).SetShaderParameter("style", 1);
                    _liveFloors[z.Id] = new LiveFloorView { Born = _time, NextSpark = _time, Look = FeatureLook(kind) };
                }
            }
            if (_liveFloors.TryGetValue(z.Id, out LiveFloorView? lf)) LiveFloorFrame(z, node, lf);
        }
        foreach (int id in new List<int>(_zoneNodes.Keys))
        {
            if (live.Contains(id)) continue;
            if (_liveFloors.Remove(id, out LiveFloorView? ended)) LiveFloorEnd(_zoneNodes[id], ended);
            else _zoneNodes[id].QueueFree();
            _zoneNodes.Remove(id);
        }
    }

    private readonly Dictionary<int, MeshInstance3D> _zoneNodes = [];
    private readonly Dictionary<int, (MeshInstance3D Node, ShaderMaterial Material)> _telegraphNodes = [];
    private MultiMesh? _bulletMM;
    private float[] _bulletBuf = [];
    private int _bulletCap;

    /// <summary>Telegraph decals: shape and orientation from the sim, fill = time to impact, white on the last 6 frames.</summary>
    private void RenderTelegraphs(World w)
    {
        var live = new HashSet<int>();
        foreach (TelegraphState t in w.Telegraphs)
        {
            live.Add(t.Id);
            if (!_telegraphNodes.TryGetValue(t.Id, out var entry))
            {
                var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/telegraph.gdshader"), RenderPriority = 20 };
                bool line = t.Shape == TelegraphShape.Line;
                material.SetShaderParameter("shape", (int)t.Shape);
                material.SetShaderParameter("t_length", t.Length);
                material.SetShaderParameter("t_width", t.Width);
                material.SetShaderParameter("count", t.Count);
                var node = new MeshInstance3D
                {
                    Mesh = new PlaneMesh { Size = line ? new Vector2(t.Width, t.Length) : new Vector2(t.Length * 2f, t.Length * 2f) },
                    MaterialOverride = material,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                _root.AddChild(node);
                entry = (node, material);
                _telegraphNodes[t.Id] = entry;
            }
            var fwd = new Vector3(t.DirX, 0f, -t.DirY);
            if (fwd.LengthSquared() < 1e-6f) fwd = Vector3.Forward;
            fwd = fwd.Normalized();
            Vector3 origin = new(t.X, 0.05f, -t.Y);
            int left = t.ImpactTick - w.Tick;
            int lookDef = -1;
            string look = t.Shape == TelegraphShape.Line ? AttackLook(t, w.Enemies, out lookDef) : "";
            // A charge (F1 r2): the lane marks the charge's true hit area, the path swept by the body's hit circle (radius
            // = body radius + half the charge width), so it is that wide and runs that far past the end of the path. Once
            // the charge is under way it is only an indicator: it keeps just the path still ahead of the body and shrinks as
            // the body eats it; the body's plow is the attack. No full-length bar during the charge.
            float back = 0f, end = t.Length, wide = t.Width;
            if (look == "ram")
            {
                float hitR = (lookDef >= 0 ? _content.EnemyList[lookDef].Stats.Radius : 1f) + t.Width * 0.5f;
                wide = hitR * 2f;
                end = t.Length + hitR;
                if (left <= 0)
                    foreach (EnemyState e in w.Enemies)
                    {
                        if (e.Id != t.EnemyId) continue;
                        back = Math.Clamp(new Vector3(e.X - t.X, 0f, t.Y - e.Y).Dot(fwd), 0f, end - 0.05f);
                        break;
                    }
            }
            float shown = end - back;
            var basis = new Basis(Vector3.Up.Cross(fwd).Normalized() * (t.Width > 1e-3f ? wide / t.Width : 1f), Vector3.Up, fwd * (shown / MathF.Max(t.Length, 1e-3f)));
            entry.Node.GlobalTransform = new Transform3D(basis, t.Shape == TelegraphShape.Line ? origin + fwd * (back + shown * 0.5f) : origin);
            if (t.Shape == TelegraphShape.Line) entry.Material.SetShaderParameter("t_length", shown);
            entry.Material.SetShaderParameter("progress", t.Progress(w.Tick));
            // C11 (vfx-language.md): warning = outline (the last 6 frames brighten the edge only); at impact the hit itself
            // draws hot (mode 1) for as long as the telegraph lives (beams, lunges, charges).
            // A sweep sector stays a warning (the beam is the hit); so does a charge's lane (F1: the passing body is the hit).
            // An expanding ring (Lockdown purge): the band is the hit, not the disc.
            bool ring = t.Shape == TelegraphShape.Circle && t.Ring > 0f;
            entry.Material.SetShaderParameter("mode", left <= 0 && (t.Shape == TelegraphShape.Line && look != "ram" || ring) ? 1 : 0);
            entry.Material.SetShaderParameter("ring_r", ring ? t.Ring : -1f);
            // A sweep's sector (G4): where the beam starts, relative to the sector's forward, and which way it turns.
            bool sweep = t.Shape == TelegraphShape.Arc && t.SweepTurn != 0f;
            entry.Material.SetShaderParameter("sweep_turn", sweep ? t.SweepTurn : 0f);
            if (sweep)
            {
                entry.Material.SetShaderParameter("sweep_from", Mathf.Wrap(t.SweepFrom - MathF.Atan2(t.DirY, t.DirX), -MathF.PI, MathF.PI));
                entry.Material.SetShaderParameter("sweep_beams", Math.Max(1, t.SweepBeams));
            }
            entry.Material.SetShaderParameter("final_beat", left > 0 && left <= 6 || t.Phase == TelegraphPhase.Locked ? 1f : 0f);
            entry.Material.SetShaderParameter("reduce_flash", A11y.FlashReduction);
            _telegraphSeen[t.Id] = (t, w.Tick);
            // A fan that is firing (Sentry volleys) drops its decal to thin rays (M1 playtest C6); the wind-up is unchanged.
            bool firing = t.Shape == TelegraphShape.Fan && left <= 0;
            // Sniper laser (C7): thin and faint while tracking, growing with the wind-up; full width and hot once locked.
            float p01 = t.Progress(w.Tick);
            entry.Material.SetShaderParameter("t_width", t.Phase == TelegraphPhase.Tracking ? wide * (0.3f + 0.7f * p01) : wide);
            entry.Material.SetShaderParameter("edge_alpha", t.Phase == TelegraphPhase.Tracking ? 0.4f + 0.6f * p01 : 1f);
            entry.Material.SetShaderParameter("ray_half", firing ? 0.035f : 0.12f);
            entry.Material.SetShaderParameter("faded", firing ? 1f : 0f);
        }
        foreach (int id in new List<int>(_telegraphNodes.Keys))
        {
            if (live.Contains(id)) continue;
            var gone = _telegraphNodes[id];
            _telegraphNodes.Remove(id);
            // C11: a telegraph removed on its impact tick was an instant hit (slam, burst, shot): a white strike that cools
            // and fades (10 f). Removed well before impact: cancelled, a grey edge fading (8 f). Already active: just goes.
            if (_telegraphSeen.Remove(id, out var seen))
            {
                int leftAtEnd = seen.T.ImpactTick - seen.Tick;
                if (leftAtEnd > 1)
                {
                    gone.Material.SetShaderParameter("mode", 3);
                    _telegraphDying.Add((gone.Node, gone.Material, _time, 8.0 / 60.0, 0.9f));
                    continue;
                }
                if (leftAtEnd >= 0 && seen.T.Shape == TelegraphShape.Arc && seen.T.SweepTurn != 0f)
                {
                    // A sweep's sector (r2): the beams are the hit, so no strike; the warning fades out as they start.
                    gone.Material.SetShaderParameter("fading", true);
                    _telegraphDying.Add((gone.Node, gone.Material, _time, 0.25, 1f));
                    continue;
                }
                if (leftAtEnd >= 0 && seen.T.Shape != TelegraphShape.Fan)
                {
                    if (seen.T.Shape == TelegraphShape.Circle) ShockWall(seen.T); // M6 B5 r4: the slam's shock wall + debris
                    gone.Material.SetShaderParameter("mode", 2);
                    gone.Material.RenderPriority = 22;
                    _telegraphDying.Add((gone.Node, gone.Material, _time, 10.0 / 60.0, 1.06f));
                    continue;
                }
            }
            gone.Node.QueueFree();
        }
        for (int i = _telegraphDying.Count - 1; i >= 0; i--)
        {
            var d = _telegraphDying[i];
            float k = (float)((_time - d.Start) / d.Life);
            if (k >= 1f) { d.Node.QueueFree(); _telegraphDying.RemoveAt(i); continue; }
            d.Material.SetShaderParameter("t01", k);
            d.Material.SetShaderParameter("reduce_flash", A11y.FlashReduction);
            Aabb box = d.Node.GetAabb();
            float area = MathF.Min(1f, box.Size.X * box.Size.Z * d.Node.Scale.X * d.Node.Scale.Z / 900f);
            d.Material.SetShaderParameter("strike_gain", A11y.Flash("telegraph-strike", area, 0.95f, 0f) / 0.95f);
            float sc = 1f + (d.EndScale - 1f) * k;
            d.Node.Scale = new Vector3(sc, 1f, sc);
        }
    }

    private readonly Dictionary<int, (TelegraphState T, int Tick)> _telegraphSeen = [];
    private readonly List<(MeshInstance3D Node, ShaderMaterial Material, double Start, double Life, float EndScale)> _telegraphDying = [];

    private MultiMesh? _shieldMM;
    private float[] _shieldBuf = [];
    private int _shieldCap;

    /// <summary>Enemy bubble shields: a pale white-blue see-through sphere (style guide §9 "Shield"), fading as it drains.</summary>
    private void RenderShields(World w, float a)
    {
        if (_shieldMM == null)
        {
            var mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 12, Rings = 6 };
            mesh.Material = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.8f, 0.9f, 1f, 0.28f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                RimEnabled = true,
                VertexColorUseAsAlbedo = false,
            };
            _shieldMM = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, CustomAabb = new Aabb(new Vector3(-60f, -2f, -45f), new Vector3(120f, 6f, 90f)) };
            _root.AddChild(new MultiMeshInstance3D { Multimesh = _shieldMM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        ReadOnlySpan<EnemyState> enemies = w.Enemies;
        int n = 0;
        foreach (EnemyState e in enemies) if (e.ShieldHp > 0f) n++;
        if (n > _shieldCap)
        {
            _shieldCap = NextPow2(n);
            _shieldMM.InstanceCount = _shieldCap;
            _shieldBuf = new float[_shieldCap * 12];
        }
        int k = 0;
        foreach (EnemyState e in enemies)
        {
            if (e.ShieldHp <= 0f) continue;
            float r = _enemyScale[e.Def] * 0.4f * 1.45f;
            int o = k++ * 12;
            _shieldBuf[o + 0] = r; _shieldBuf[o + 1] = 0f; _shieldBuf[o + 2] = 0f; _shieldBuf[o + 3] = Lerp(e.PrevX, e.X, a);
            _shieldBuf[o + 4] = 0f; _shieldBuf[o + 5] = r; _shieldBuf[o + 6] = 0f; _shieldBuf[o + 7] = EnemyHeight * _enemyScale[e.Def];
            _shieldBuf[o + 8] = 0f; _shieldBuf[o + 9] = 0f; _shieldBuf[o + 10] = r; _shieldBuf[o + 11] = -Lerp(e.PrevY, e.Y, a);
        }
        if (_shieldCap > 0) RenderingServer.MultimeshSetBuffer(_shieldMM.GetRid(), _shieldBuf);
        _shieldMM.VisibleInstanceCount = n;
    }

    private readonly List<(MeshInstance3D Node, ShaderMaterial Material, double Born, double Life, float Radius)> _flashes = [];

    /// <summary>Call after every sim step: turns this step's events into short-lived effects (so none are missed).</summary>
    public void OnStep(World w)
    {
        Feedback.OnStep(w);
        TrackShots(w); // new shots start at their weapon's muzzle (WorldView.Muzzle.cs)
        foreach (SimEvent e in w.Events)
        {
            if (e.Type == SimEventType.StatusAdded)
            {
                ImpactSpark(w, e); // N1 Issue 24: the element's impact spark (WorldView.Sparks.cs)
                continue;
            }
            if (e.Type == SimEventType.Attack)
            {
                Color core = e.Weapon >= 0 ? Core(e.Owner, e.Weapon) : Colors.White;
                if ((e.Flags & SimEventFlags.Gather) != 0) DrawWell(e, core);
                else if (e.Amount < 0f) AddFlash(e.X, e.Y, -e.Amount, core, 0.25); // a burst ring
                else AddAttackStreak(w, e, core); // beam, bolt or bar in the weapon's look; a cone as its wedge (G6)
                continue;
            }
            if (e.Type == SimEventType.DroneShot)
            {
                DroneShot(w, e); // WorldView.Drones.cs
                continue;
            }
            if (e.Type == SimEventType.Healed)
            {
                HealedMote(e);
                continue;
            }
            if (e.Type == SimEventType.Cue && _pushedOver >= 0 && e.Flags == _pushedOver) { AddFaller(w, e); continue; }
            if (e.Type == SimEventType.AimState && e.Owner >= 0)
            {
                if (Cinematic) continue; // nobody is aiming by hand
                // C10: the switch itself is visible: white entering hand aim, the player colour dropping to auto.
                (float ax, float ay) = w.Position(e.Owner);
                AddFlash(ax, ay, AimCues.EntryFlashRadius, e.Amount > 0f ? Colors.White : PlayerColors[e.Owner], AimCues.EntryFlashSeconds);
                continue;
            }
            if (e.Type == SimEventType.HealPickup)
            {
                // The shared heal: a mint ring out to the heal radius (who it reached), white on the collector (asset-list.md §3).
                AddFlash(e.X, e.Y, w.HealRules?.Radius ?? 5f, new Color("#BFF5E8"), 0.4);
                if (e.Owner >= 0) { (float px, float py) = w.Position(e.Owner); AddFlash(px, py, 0.8f, Colors.White, 0.3); }
                HealMotes(w, e.X, e.Y); // M6 B5 r3: rising "+" on every healed player
                continue;
            }
            if (e.Type == SimEventType.Cue && e.Flags == _jackpotCue && _jackpotCue >= 0)
            {
                JackpotMote(e);
                continue;
            }
            if (e.Type == SimEventType.Cue && e.Flags >= 0 && CharacterCue(w, e)) continue; // WorldView.Link.cs
            if (e.Type == SimEventType.Cue && e.Flags == _pulseCue && _pulseCue >= 0)
            {
                // An implant's or item's pulse out to its real edge, in its element's colour (playtest 2026-12-24: implants felt limited; they showed nothing).
                Color tint = e.EntityId >= 0 && w.Content.Statuses[e.EntityId].Element is string el && w.Content.ElementForTag(el) is { } ed ? new Color(ed.Color) : Colors.White;
                AddFlash(e.X, e.Y, e.Amount, tint, 0.35);
                continue;
            }
            if (e.Type == SimEventType.LevelUp && e.Owner >= 0)
            {
                if (!Cinematic) LevelUpBurst(w, e.Owner); // M6 B5 r3 (style guide §9: a ring burst at the feet in the owner colour, <= 0.5 s)
                continue;
            }
            if (e.Type != SimEventType.Reaction) continue;
            ReactionFx((int)e.Amount, e.X, e.Y, w, e.EntityId); // the pair's burst (M6 B5 r2)
        }
    }

    /// <summary>A soft wave that runs out to its true radius at ground level and breaks up as it fades (style guide §9).</summary>
    private readonly int _pulseCue, _jackpotCue, _waveRollCue, _linkSavedCue, _healPulseCue, _mendedCue;
    private PlaneMesh? _flashRing;

    private void AddFlash(float x, float y, float radius, Color color, double seconds, int sides = 0, double delay = 0)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pulse.gdshader"), RenderPriority = 3 };
        material.SetShaderParameter("tint", color);
        material.SetShaderParameter("seed", (float)_lookRng.NextDouble() * 40f);
        material.SetShaderParameter("sides", (float)sides);
        var node = new MeshInstance3D
        {
            Mesh = _flashRing ??= new PlaneMesh { Size = new Vector2(2f, 2f) }, // one mesh for them all: pulses are frequent
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(x, 0.06f, -y),
        };
        _root.AddChild(node);
        node.Visible = delay <= 0;
        _flashes.Add((node, material, _time + delay, seconds, radius));
    }

    private readonly List<(MeshInstance3D Node, StandardMaterial3D Material, double Born, double Life)> _streaks = [];

    /// <summary>A brief line from one point to another (beam, arc, strike, cone pulse), in the weapon's core color.</summary>
    private void AddStreak(float x0, float y0, float x1, float y1, Color color, float width, double seconds, Vector3? start = null)
    {
        var from = start ?? new Vector3(x0, 0.6f, -y0); // start: the firing weapon's muzzle, when it came from one
        var to = new Vector3(x1, 0.6f, -y1);
        float len = from.DistanceTo(to);
        if (len < 0.05f) return;
        var material = new StandardMaterial3D
        {
            AlbedoColor = color with { A = 0.85f },
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            RenderPriority = 2,
        };
        var node = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(width, 0.05f, len) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _root.AddChild(node);
        Vector3 fwd = (to - from).Normalized();
        node.GlobalTransform = new Transform3D(new Basis(Vector3.Up.Cross(fwd).Normalized(), Vector3.Up, fwd), (from + to) * 0.5f);
        _streaks.Add((node, material, _time, seconds));
    }

    private readonly List<MeshInstance3D> _sawNodes = [];
    private readonly Mesh _lobSphere = new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 8, Rings = 4 };

    /// <summary>One node pool per deployable kind (N1 Issue 7), drawn by its presentation key's renderer.</summary>
    private readonly List<List<MeshInstance3D>> _deployNodes = [];

    /// <summary>Deployables (lobs on a parabola, mines blinking while arming, drones, add-on kinds) and orbiting saws, from the sim each frame.</summary>
    private void RenderWeaponEntities(World w, float a)
    {
        SyncLinks(w); // WorldView.Link.cs
        IReadOnlyList<DeployableKind> kinds = _content.DeployableKinds;
        while (_deployNodes.Count < kinds.Count) _deployNodes.Add([]);
        for (int k = 0; k < kinds.Count; k++)
        {
            ReadOnlySpan<DeployableState> ds = w.Deployables.Of(k);
            List<MeshInstance3D> nodes = _deployNodes[k];
            Pool(nodes, ds.Length, () => _droneBox);
            DeployRenderer render = DeployRendererFor(kinds[k].Def.Presentation);
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].Visible = i < ds.Length;
                if (i < ds.Length) render(w, nodes[i], ds[i], a);
            }
        }
        IReadOnlyList<(int Owner, int Weapon, float X, float Y)> saws = w.WeaponMarkers;
        Pool(_sawNodes, saws.Count, () => _droneBox);
        for (int i = 0; i < _sawNodes.Count; i++)
        {
            _sawNodes[i].Visible = i < saws.Count;
            if (i >= saws.Count) continue;
            PlaceSaw(_sawNodes[i], saws[i].Owner, saws[i].Weapon, saws[i].X, saws[i].Y); // toothed blade (WorldView.Looks.cs)
        }
    }

    private readonly Dictionary<List<MeshInstance3D>, int> _modelUsed = [];

    private readonly Dictionary<string, StandardMaterial3D> _accentMats = [];

    /// <summary>Glow points from presentation data (<c>accents</c>, <c>accentColor</c>), as children so they follow the model.</summary>
    private void AddAccents(Node3D model, PresentationEntry entry)
    {
        if (entry.Accents is not { Length: > 0 } accents || model.HasMeta("accents")) return;
        model.SetMeta("accents", true);
        string hex = entry.AccentColor ?? HostileColor.ToHtml(false);
        if (!_accentMats.TryGetValue(hex, out StandardMaterial3D? mat))
            _accentMats[hex] = mat = new StandardMaterial3D
            {
                AlbedoColor = new Color(hex), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                DisableFog = true, RenderPriority = 1,
            };
        foreach (float[] a in accents)
        {
            if (a.Length != 4) continue;
            model.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(a[0], a[1], a[2]),
                Scale = new Vector3(a[3], a[3], a[3]),
            });
        }
    }

    private void PlaceModelEnemy(in EnemyState e, float cx, float cy, float fx, float fz, float sc)
    {
        if (Presentation.PartsFor(_content.EnemyList[e.Def].Id) is PackedScene parts)
        {
            PlacePartsEnemy(e, parts, cx, cy, fx, fz, sc);
            return;
        }
        if (!_modelEnemies.TryGetValue(e.Def, out List<MeshInstance3D>? pool)) _modelEnemies[e.Def] = pool = [];
        int used = _modelUsed.GetValueOrDefault(pool);
        if (used == pool.Count)
        {
            var node = new MeshInstance3D { Mesh = _enemyModel[e.Def] };
            _root.AddChild(node);
            pool.Add(node);
            AddAccents(node, Presentation.Entry(_content.EnemyList[e.Def].Id)!);
            AddParts(node, null, Presentation.Entry(_content.EnemyList[e.Def].Id)!);
        }
        MeshInstance3D m = pool[used];
        _modelUsed[pool] = used + 1;
        PresentationEntry entry = Presentation.Entry(_content.EnemyList[e.Def].Id)!;
        if (entry.Stages != null && Presentation.StagedMesh(entry.Id, e.MaxHp > 0f ? e.Hp / e.MaxHp : 1f) is Mesh staged && m.Mesh != staged) m.Mesh = staged;
        if (entry.Stages != null && _renderWorld != null) VentFx(m, e, entry, _renderWorld); // M6 B5 r4: glow, crack, smoke
        m.Visible = true;
        m.Transform = new Transform3D(new Basis(new Vector3(fz, 0f, -fx), Vector3.Up, new Vector3(fx, 0f, fz)).Scaled(new Vector3(sc, sc, sc)) * entry.Fix(),
                                      new Vector3(cx, entry.YOffset, -cy));
        // The crowd shader's reads, as overlays: hit flash (~2 frames), then the freeze shell (style guide §5).
        _modelHitOverlay ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 1f, 1f, 0.7f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _modelFrozenOverlay ??= new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.95f, 1f, 0.6f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _modelHostileRim ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hostile_rim.gdshader") };
        _modelHitOverlay.AlbedoColor = new Color(1f, 1f, 1f, A11y.FlashReduction ? 0.25f : 0.7f);
        Material rim = e.Elite >= 0 && EliteOverlay(e.Elite) is ShaderMaterial elite ? elite : _modelHostileRim;
        if (rim != _modelHostileRim) m.SetInstanceShaderParameter("urgency", e.MaxHp > 0f ? 1f - Math.Clamp(e.Hp / e.MaxHp, 0f, 1f) : 0f);
        m.MaterialOverlay = HitFlash(e.Id, e.SinceHit) > 0f || PropFlash(e.Id) ? _modelHitOverlay : e.FrozenTicks > 0 ? _modelFrozenOverlay : rim;
        SetStatusLook(m, e, (m.Mesh?.GetAabb().Size.Y ?? 1f) * sc * entry.Scale);
    }

    private readonly Dictionary<int, ShaderMaterial?> _eliteOverlays = [];

    /// <summary>
    /// The overlay for an elite trait (style guide §8: elites differ by a shader overlay only): the style from the
    /// trait's presentation entry (<see cref="PresentationEntry.Overlay"/>), the colour from the trait's data; null
    /// (plain hostile rim) when the trait has no style.
    /// </summary>
    private ShaderMaterial? EliteOverlay(int trait)
    {
        if (_eliteOverlays.TryGetValue(trait, out ShaderMaterial? cached)) return cached;
        ShaderMaterial? mat = null;
        if (trait < _content.EliteTraits.Count && Presentation.Entry(FirstTrait(trait).Id)?.Overlay is string style)
        {
            int code = style switch { "plates" => 1, "streaks" => 2, "pulse" => 3, _ => 0 };
            if (code == 0) Presentation.Warnings.Add($"{FirstTrait(trait).Id}: unknown elite overlay '{style}'; using the plain rim");
            else
            {
                mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/elite_overlay.gdshader") };
                mat.SetShaderParameter("style", code);
                mat.SetShaderParameter("trait_color", new Color(FirstTrait(trait).Color));
                mat.SetShaderParameter("accent_color", HostileColor);
            }
        }
        _eliteOverlays[trait] = mat;
        return mat;
    }

    private StandardMaterial3D? _modelHitOverlay, _modelFrozenOverlay;

    /// <summary>
    /// An enemy's hit flash, 0–1 (§20.7.2): full white for ~2 frames; with flash reduction a 35% tint, at most once per
    /// 0.33 s per enemy (so a fast weapon can't strobe it).
    /// </summary>
    private float HitFlash(int id, int sinceHit)
    {
        if (sinceHit >= 3) return 0f;
        float full = MathF.Max(0f, 1f - sinceHit / 3f);
        if (!A11y.FlashReduction) { A11y.Flash("enemy-hit", 0.003f, full, 10f); return full; }
        if (_hitFlashAt.Count > 4096) _hitFlashAt.Clear();
        if (!_hitFlashAt.TryGetValue(id, out double at) || (_time - at >= 0.33 && sinceHit == 0)) _hitFlashAt[id] = at = _time;
        float v = _time - at < 2.0 / 60.0 ? 0.35f : 0f;
        A11y.Flash("enemy-hit", 0.003f, v, 3f);
        return v;
    }
    private ShaderMaterial? _modelHostileRim;

    private readonly List<MeshInstance3D> _spawnMarks = [];
    private StandardMaterial3D? _spawnMarkMat;

    /// <summary>Floor markers where enemies are about to appear (G23: nothing pops in next to you); they shrink to the spawn.</summary>
    private MultiMeshInstance3D? _pickupNode;
    private const double SweepSeconds = 0.7;
    private readonly List<PickupState> _lastPickups = [];
    private double _sweepAt = -1;

    /// <summary>The last drops of the wave, <paramref name="s"/> of the way to a player each (taking turns, as the split is even).</summary>
    private PickupState[] Sweep(World w, float s)
    {
        var to = new List<Vector2>();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p)) { (float px, float py) = w.Position(p); to.Add(new Vector2(px, py)); }
        if (to.Count == 0) return [];
        var moved = new PickupState[_lastPickups.Count];
        for (int i = 0; i < moved.Length; i++)
        {
            PickupState k = _lastPickups[i];
            Vector2 at = new Vector2(k.X, k.Y).Lerp(to[i % to.Count], s);
            (k.X, k.Y, k.PrevX, k.PrevY) = (at.X, at.Y, at.X, at.Y);
            moved[i] = k;
        }
        return moved;
    }

    /// <summary>Currency drops (M2 Issue 3): reserved pickup gold, bobbing 0.15 u at 1 Hz with a slow spin (style guide layer 5).</summary>
    private void RenderPickups(World w, float a)
    {
        ReadOnlySpan<PickupState> pickups = w.Pickups;
        if (pickups.Length > 0) // kept in one list: this runs every frame
        {
            _lastPickups.Clear();
            foreach (PickupState k in pickups) _lastPickups.Add(k);
            _sweepAt = -1;
        }
        else if (_lastPickups.Count > 0 && w.InBreak)
        {
            // Wave end: the floor's money is shared out at once; show it flying to the players (playtest 2026-12-24).
            if (_sweepAt < 0) _sweepAt = _time;
            float s = (float)((_time - _sweepAt) / SweepSeconds);
            if (s >= 1f || w.IsPrepBreak) { _lastPickups.Clear(); _sweepAt = -1; }
            else pickups = Sweep(w, s * s);
        }
        else _lastPickups.Clear();
        if (_pickupNode == null)
        {
            var mesh = new PrismMesh { Size = new Vector3(0.32f, 0.42f, 0.32f) };
            mesh.Material = new StandardMaterial3D
            {
                AlbedoColor = new Color("#FFC83D"), EmissionEnabled = true, Emission = new Color("#FFB000"), EmissionEnergyMultiplier = 0.6f,
                DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, NextPass = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader") },
            };
            _pickupNode = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh } };
            _root.AddChild(_pickupNode);
        }
        MultiMesh mm = _pickupNode.Multimesh;
        if (mm.InstanceCount < pickups.Length) mm.InstanceCount = Math.Max(pickups.Length, mm.InstanceCount * 2 + 16);
        mm.VisibleInstanceCount = pickups.Length;
        float t = (float)_time;
        for (int i = 0; i < pickups.Length; i++)
        {
            PickupState k = pickups[i];
            bool still = A11y.ReducedMotion; // reduced motion: no bob, no spin (§20.7.3)
            float bob = still ? 0.35f : 0.35f + 0.15f * MathF.Sin(t * Mathf.Tau + k.Id * 1.7f);
            float scale = 1f + MathF.Min(0.8f, (k.Amount - 1) * 0.08f); // bigger piles read bigger
            var basis = new Basis(Vector3.Up, (still ? 0f : t * 1.5f) + k.Id).Scaled(new Vector3(scale, scale, scale));
            mm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(Lerp(k.PrevX, k.X, a), bob, -Lerp(k.PrevY, k.Y, a))));
        }
    }

    private MultiMeshInstance3D? _healNode;

    /// <summary>
    /// Heal pickups (Q-108; docs/art/asset-list.md §3): a white cross with a mint glow, facing the camera (no spin), bobbing
    /// 0.15 u at 1 Hz with a matching pulse. Never gold (currency) or red (danger).
    /// </summary>
    private void RenderHealPickups(World w)
    {
        ReadOnlySpan<HealPickupState> heals = w.HealPickups;
        if (_healNode == null)
        {
            var st = new SurfaceTool();
            st.AppendFrom(new BoxMesh { Size = new Vector3(0.62f, 0.2f, 0.14f) }, 0, Transform3D.Identity);
            st.AppendFrom(new BoxMesh { Size = new Vector3(0.2f, 0.62f, 0.14f) }, 0, Transform3D.Identity);
            ArrayMesh mesh = st.Commit();
            mesh.SurfaceSetMaterial(0, new StandardMaterial3D
            {
                AlbedoColor = new Color("#F4FFFA"), EmissionEnabled = true, Emission = new Color("#5FD6C0"), EmissionEnergyMultiplier = 0.5f,
                DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, NextPass = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader") },
            });
            _healNode = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh } };
            _root.AddChild(_healNode);
        }
        MultiMesh mm = _healNode.Multimesh;
        if (mm.InstanceCount < heals.Length) mm.InstanceCount = Math.Max(heals.Length, 8);
        mm.VisibleInstanceCount = heals.Length;
        float t = (float)_time;
        Basis face = Camera.GlobalBasis;
        for (int i = 0; i < heals.Length; i++)
        {
            HealPickupState k = heals[i];
            float phase = A11y.ReducedMotion ? 0f : t * Mathf.Tau + k.Id * 1.7f, scale = (1.04f + 0.04f * MathF.Sin(phase)) * HealPop(k); // reduced motion: still
            mm.SetInstanceTransform(i, new Transform3D(face.Scaled(new Vector3(scale, scale, scale)), new Vector3(k.X, 0.45f + 0.15f * MathF.Sin(phase), -k.Y)));
        }
        HealRings(w, heals); // M6 B5 r3: the shared-radius ring at 2P+ (asset-list §3)
    }

    private void RenderSpawnMarkers(World w)
    {
        ReadOnlySpan<SpawnMarker> marks = w.SpawnMarkers;
        _spawnMarkMat ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.18f, 0.33f, 0.6f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        Pool(_spawnMarks, marks.Length, () => new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.02f, RadialSegments = 12 });
        const float ease = 30f; // about the marker length; only shapes the shrink
        for (int i = 0; i < _spawnMarks.Count; i++)
        {
            _spawnMarks[i].Visible = i < marks.Length;
            if (i >= marks.Length) continue;
            float left = Math.Clamp((marks[i].SpawnTick - w.Tick) / ease, 0f, 1f);
            float r = 0.5f + left * 0.8f;
            _spawnMarks[i].MaterialOverride = _spawnMarkMat;
            _spawnMarks[i].Position = new Vector3(marks[i].X, 0.03f, -marks[i].Y);
            _spawnMarks[i].Scale = new Vector3(r, 1f, r);
        }
    }

    private readonly List<MeshInstance3D> _eliteRings = [];

    private ArrayMesh? _notchedRing;

    /// <summary>A flat ring (radius 1 = outer) broken by <paramref name="notches"/> evenly spaced gaps, each
    /// <paramref name="gap"/> of its sector: the elite's "notched hostile ground ring" (style guide §8).</summary>
    private static ArrayMesh NotchedRing(float inner, float outer, int notches, float gap)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 8;
        float sector = Mathf.Tau / notches;
        for (int k = 0; k < notches; k++)
        {
            float a0 = k * sector + sector * gap * 0.5f, a1 = (k + 1) * sector - sector * gap * 0.5f;
            for (int j = 0; j < steps; j++)
            {
                float t0 = Mathf.Lerp(a0, a1, j / (float)steps), t1 = Mathf.Lerp(a0, a1, (j + 1) / (float)steps);
                Vector3 i0 = new(inner * Mathf.Cos(t0), 0f, inner * Mathf.Sin(t0)), o0 = new(outer * Mathf.Cos(t0), 0f, outer * Mathf.Sin(t0));
                Vector3 i1 = new(inner * Mathf.Cos(t1), 0f, inner * Mathf.Sin(t1)), o1 = new(outer * Mathf.Cos(t1), 0f, outer * Mathf.Sin(t1));
                st.SetNormal(Vector3.Up);
                st.AddVertex(i0); st.AddVertex(o0); st.AddVertex(o1);
                st.AddVertex(i0); st.AddVertex(o1); st.AddVertex(i1);
            }
        }
        return st.Commit();
    }

    /// <summary>A notched hostile ground ring under every elite (style guide §8).</summary>
    private void RenderEliteRings(World w, float a)
    {
        ReadOnlySpan<EnemyState> enemies = w.Enemies;
        int n = 0;
        foreach (EnemyState e in enemies) if (e.Elite >= 0) n++;
        _notchedRing ??= NotchedRing(0.8f, 1f, 6, 0.18f);
        Pool(_eliteRings, n, () => _notchedRing);
        int i = 0;
        foreach (EnemyState e in enemies)
        {
            if (e.Elite < 0) continue;
            float r = _enemyScale[e.Def] * 0.4f * _content.Combat.EliteScale * 1.35f;
            MeshInstance3D ring = _eliteRings[i++];
            ring.Visible = true;
            ring.MaterialOverride = EliteRingMaterial(e.Elite);
            ring.Position = new Vector3(Lerp(e.PrevX, e.X, a), 0.04f, -Lerp(e.PrevY, e.Y, a));
            ring.Scale = new Vector3(r, 0.3f, r);
        }
        for (; i < _eliteRings.Count; i++) _eliteRings[i].Visible = false;
    }

    private void Pool(List<MeshInstance3D> pool, int count, Func<Mesh> mesh)
    {
        while (pool.Count < count)
        {
            var node = new MeshInstance3D { Mesh = mesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _root.AddChild(node);
            pool.Add(node);
        }
    }

    private readonly Dictionary<int, StandardMaterial3D> _coreMats = [];
    private readonly Dictionary<int, StandardMaterial3D> _droneMats = [];

    private StandardMaterial3D CoreMaterial(int owner, int weapon)
    {
        int key = owner * 4096 + weapon;
        if (!_coreMats.TryGetValue(key, out StandardMaterial3D? m))
            _coreMats[key] = m = new StandardMaterial3D { AlbedoColor = Core(owner, weapon), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        return m;
    }

    private readonly Color?[] _fillCore = new Color?[SimConstants.MaxPlayers];

    /// <summary>
    /// A weapon's core color as its owner holds it: the native element, else the owner's character fill (Cryo Failure),
    /// else neutral. Fills are fixed for a run, so they're read once per world.
    /// </summary>
    private Color Core(int owner, int weapon)
    {
        if (owner < 0 || owner >= SimConstants.MaxPlayers || _fillCore[owner] is not Color fill || _content.WeaponElement(weapon) != null) return _weaponCore[weapon];
        return fill;
    }

    private World? _fillWorld;

    private void ReadFills(World w)
    {
        if (ReferenceEquals(w, _fillWorld)) return;
        _fillWorld = w;
        _coreMats.Clear();
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            _fillCore[p] = w.IsActive(p) && w.Character(p)?.ElementFill is string tag && _content.ElementForTag(tag) is ElementDef el ? new Color(el.Color) : null;
        ReadFillKinds(w);
        // Character models (presentation data); the greybox capsule otherwise.
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _playerGreybox[p] ??= _players[p].Mesh;
            _playerGreyboxMat[p] ??= _players[p].MaterialOverride;
            string? id = w.IsActive(p) ? w.Character(p)?.Id : null;
            Mesh? model = id != null ? Presentation.MeshFor(id) : null;
            _players[p].Mesh = model == null ? _playerGreybox[p] : null; // the pivot keeps the ring; the model is a child
            _players[p].MaterialOverride = _playerGreyboxMat[p];
            _playerModelEntry[p] = model != null ? Presentation.Entry(id!) : null;
            PackedScene? rig = id != null && model != null ? Presentation.RigFor(id) : null;
            if (_playerRig[p] != null && (rig == null || _playerRigId[p] != id))
            {
                _patch[p]?.GetParent()?.RemoveChild(_patch[p]!);
                _playerRig[p]!.QueueFree();
                _playerRig[p] = null;
                _playerAnim[p] = null;
                _playerModel[p] = null;
                _gaits[p] = null;
            }
            if (rig != null && _playerRig[p] == null)
            {
                // Rigged: instance the scene; its skinned mesh gets the styled (toon + outline) copy of itself.
                if (_playerModel[p] != null) { _playerModel[p]!.QueueFree(); _playerModel[p] = null; }
                var node = (Node3D)rig.Instantiate();
                _players[p].AddChild(node);
                _playerRig[p] = node;
                _playerRigId[p] = id;
                _playerModel[p] = node.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().First();
                _playerModel[p]!.Mesh = model;
                _playerAnim[p] = node.FindChildren("*", "AnimationPlayer", true, false).OfType<AnimationPlayer>().First();
                foreach (string clip in new[] { "idle", "run" })
                    if (ClipName(_playerAnim[p]!, clip) is string name) _playerAnim[p]!.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
                _gaits[p] = GaitEnabled ? MakeGait(node, _playerModel[p]!) : null; // procedural locomotion over the clips (WorldView.Gait.cs)
            }
            else if (rig == null && model != null)
            {
                if (_playerModel[p] == null) _players[p].AddChild(_playerModel[p] = new MeshInstance3D());
                _playerModel[p]!.Mesh = model;
            }
            if (_playerRig[p] != null) _playerRig[p]!.Visible = model != null;
            else if (_playerModel[p] != null) _playerModel[p]!.Visible = model != null;
            if (model != null)
            {
                if (!Cinematic) SetPatch(p, model, _playerModelEntry[p]!);
                AddAccents((Node3D?)_playerRig[p] ?? _playerModel[p]!, _playerModelEntry[p]!);
            }
        }
    }

    /// <summary>
    /// The player-colour identity patch on a character model (Q-121 (b): ring + rim + one small patch, at most 10% of the
    /// body): a flat outlined badge at the entry's <c>patch</c> point, in the model's frame so it turns and moves with it.
    /// </summary>
    private void SetPatch(int p, Mesh model, PresentationEntry e)
    {
        _patch[p] ??= new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = PlayerColors[p], ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                NextPass = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader") },
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        MeshInstance3D patch = _patch[p]!;
        patch.GetParent()?.RemoveChild(patch);
        ((Node3D?)_playerRig[p] ?? _playerModel[p]!).AddChild(patch);
        float[] spec = e.Patch is { Length: 4 } given ? given : DefaultPatch(model, e.Scale);
        // The child sits inside the model's Fix (yaw + scale): undo it so the spec is in metres in the model's frame.
        Basis inv = e.Fix().Inverse();
        var local = new Transform3D(inv * Basis.Identity.Scaled(new Vector3(spec[3], spec[3] * 0.4f, spec[3])),
                                    inv * new Vector3(spec[0], spec[1], spec[2]));
        patch.Transform = local;
        // Rigged: ride on the left upper-arm bone, so the patch moves with the arm instead of floating at the rig root.
        if (_playerRig[p] is Node3D rig && rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault() is Skeleton3D skel)
        {
            int bone = skel.FindBone("upperarm.L");
            if (bone < 0) bone = skel.FindBone("upperarm_L");
            if (bone >= 0)
            {
                if (skel.GetNodeOrNull<BoneAttachment3D>("PatchMount") is not BoneAttachment3D att)
                {
                    att = new BoneAttachment3D { Name = "PatchMount", BoneName = skel.GetBoneName(bone) };
                    skel.AddChild(att);
                }
                patch.GetParent()?.RemoveChild(patch);
                att.AddChild(patch);
                // rig-root space -> skeleton space -> the bone's rest frame (the attachment follows the posed bone).
                Transform3D skelFromRig = skel.GlobalTransform.AffineInverse() * rig.GlobalTransform;
                patch.Transform = skel.GetBoneGlobalRest(bone).AffineInverse() * (skelFromRig * local);
            }
        }
    }

    /// <summary>Default patch: on top of the model's left shoulder (x +28% of the width, 80% of the height).</summary>
    private static float[] DefaultPatch(Mesh model, float scale)
    {
        Aabb box = model.GetAabb();
        return [box.Size.X * 0.28f * scale, (box.Position.Y + box.Size.Y * 0.8f) * scale, 0f, 0.26f];
    }

    private StandardMaterial3D DroneMaterial(int owner)
    {
        if (!_droneMats.TryGetValue(owner, out StandardMaterial3D? m))
            _droneMats[owner] = m = new StandardMaterial3D { AlbedoColor = PlayerColors[owner].Lerp(new Color(0.7f, 0.7f, 0.75f), 0.4f) };
        return m;
    }

    private void UpdateFlashes()
    {
        for (int i = _streaks.Count - 1; i >= 0; i--)
        {
            (MeshInstance3D node, StandardMaterial3D material, double born, double life) = _streaks[i];
            float t = (float)((_time - born) / life);
            if (t >= 1f)
            {
                node.QueueFree();
                _streaks.RemoveAt(i);
                continue;
            }
            material.AlbedoColor = material.AlbedoColor with { A = (A11y.FlashReduction ? 0.5f : 0.85f) * (1f - t) }; // muzzle / beam: bloom 60% with flash reduction
        }
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            (MeshInstance3D node, ShaderMaterial material, double born, double life, float radius) = _flashes[i];
            float t = (float)((_time - born) / life);
            if (t >= 1f)
            {
                node.QueueFree();
                _flashes.RemoveAt(i);
                continue;
            }
            node.Visible = t >= 0f;
            if (t < 0f) continue;
            node.Scale = new Vector3(radius, 1f, radius);
            material.SetShaderParameter("t", t);
            // Flash reduction: peak 50% (§20.7.2); bigger rings are capped by the area rule (A11y.Flash).
            float peak = A11y.Flash("burst-ring", MathF.Min(1f, radius * radius * MathF.PI / 900f), A11y.FlashReduction ? 0.5f : 1f, 0f);
            material.SetShaderParameter("gain", peak);
        }
    }

    /// <summary>Visible enemy bullets (engine self-test).</summary>
    public int VisibleEnemyBullets => _bulletMM?.VisibleInstanceCount ?? 0;

    /// <summary>Telegraph decals on screen (engine self-test).</summary>
    public int VisibleTelegraphs => _telegraphNodes.Count;

    private static StandardMaterial3D ProjectileMaterial(int renderPriority) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        VertexColorUseAsAlbedo = true,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, // alpha blend, not additive (style guide §3)
        RenderPriority = renderPriority,
    };

    private void UpdateCamera(World world, float delta)
    {
        if (Cinematic) return; // the menu scene moves it
        CameraFrame target = world.CameraTarget;
        if (CameraFollowEnemy && world.Enemies.Length > 0) target = target with { CenterX = world.Enemies[0].X, CenterY = world.Enemies[0].Y }; // art review (--camera-enemy)
        float ease = _content.Camera.EaseSeconds;
        float k = !_camReady || ease <= 0f ? 1f : 1f - MathF.Exp(-delta * 3f / ease); // ~95% of the way in EaseSeconds
        float mx = (target.CenterX - _camX) * k, my = (target.CenterY - _camY) * k, ms = (target.Size - _camSize) * k;
        if (_camReady)
        {
            // Speed caps (camera.json): a target that jumps (the next Escape panel, a Hunt target appearing) pans instead of snapping.
            float pan = _content.Camera.MaxPanSpeed * delta, step = MathF.Sqrt(mx * mx + my * my);
            if (pan > 0f && step > pan) { mx *= pan / step; my *= pan / step; }
            float zoom = _content.Camera.MaxZoomSpeed * delta;
            if (zoom > 0f) ms = Math.Clamp(ms, -zoom, zoom);
        }
        _camX += mx;
        _camY += my;
        _camSize += ms;
        if (CameraSizeOverride is float pinned) _camSize = pinned; // --camera-size (art screenshots); the sim's camera wall is unchanged
        _camReady = true;

        Camera.Size = _camSize;
        var forward = new Vector3(0f, -_rules.SinPitch, -_rules.CosPitch);
        if (CameraPitchOverride is float pitch)
        {
            Camera.RotationDegrees = new Vector3(-pitch, 0f, 0f);
            forward = new Vector3(0f, -MathF.Sin(Mathf.DegToRad(pitch)), -MathF.Cos(Mathf.DegToRad(pitch)));
        }
        Camera.Position = new Vector3(_camX, 0f, -_camY) - forward * 60f + Feedback.ShakeOffset();
    }

    private void EnsureArena(ArenaLayout layout)
    {
        if (_arena != null && ReferenceEquals(_arenaShown, layout)) return;
        _arena?.QueueFree();
        _arenaShown = layout;
        _arenaW = layout.Width;
        _arenaD = layout.Depth;
        _arena = new Node3D();
        _root.AddChild(_arena);
        _dirtKey = null; // the old dirt went with the old arena node
        _shaft = null;
        _stageFloor = null;
        _spinners.Clear();
        _gates.Clear();
        PresentationEntry? kitEntry = layout.Id != null && Presentation.Entry(layout.Id)?.Kit is string kid && Presentation.Entry(kid) is { Pieces: not null } ke ? ke : null;
        if (kitEntry != null)
        {
            _stageDressing = Presentation.Entry(layout.Id!)?.Dressing;
            StageLighting(Presentation.Entry(layout.Id!)?.Dressing?.Light ?? kitEntry.Light);
            BuildKit(layout, kitEntry);
            return;
        }
        _stageDressing = null;
        StageLighting(null);

        // Ground: L* 15-35, low saturation (style guide §3, layer 6), with a faint 1 u grid for scale.
        _arena.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(_arenaW, _arenaD) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.23f, 0.24f), Roughness = 1f },
        });
        var lineMat = new StandardMaterial3D { AlbedoColor = new Color(0.24f, 0.27f, 0.28f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        for (int gx = (int)(-_arenaW / 2) + 1; gx < _arenaW / 2; gx += 2)
            _arena.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.04f, 0.002f, _arenaD) }, MaterialOverride = lineMat, Position = new Vector3(gx, 0.005f, 0f) });
        for (int gz = (int)(-_arenaD / 2) + 1; gz < _arenaD / 2; gz += 2)
            _arena.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(_arenaW, 0.002f, 0.04f) }, MaterialOverride = lineMat, Position = new Vector3(0f, 0.005f, gz) });

        // Low walls (<= 1.2 u tall in playable space; the camera-side wall is lowest, style guide §2).
        var wallMat = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.38f, 0.4f) };
        void Wall(float x, float z, float w, float d, float h) =>
            _arena!.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, h, d) }, MaterialOverride = wallMat, Position = new Vector3(x, h / 2f, z) });
        float hw = _arenaW / 2f, hd = _arenaD / 2f;
        Wall(0f, -hd - 0.25f, _arenaW + 1f, 0.5f, 1.2f); // far (screen top)
        Wall(0f, hd + 0.25f, _arenaW + 1f, 0.5f, 0.3f);  // near (screen bottom): low so it never hides anything
        Wall(-hw - 0.25f, 0f, 0.5f, _arenaD, 0.8f);
        Wall(hw + 0.25f, 0f, 0.5f, _arenaD, 0.8f);

        // Obstacles: walls that stop shots are 1.2 u (the playable-space maximum); low cover is 0.5 u and lighter.
        var coverMat = new StandardMaterial3D { AlbedoColor = new Color(0.46f, 0.48f, 0.5f) };
        foreach (Rect r in layout.Obstacles)
        {
            float h = r.BlocksShots ? 1.2f : 0.5f;
            _arena.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(r.MaxX - r.MinX, h, r.MaxY - r.MinY) },
                MaterialOverride = r.BlocksShots ? wallMat : coverMat,
                Position = new Vector3((r.MinX + r.MaxX) / 2f, h / 2f, -(r.MinY + r.MaxY) / 2f),
            });
        }
        // Breakable cover (pillars, crates): warmer and a little shorter than walls, so it reads as "this can go".
        _cover.Clear();
        var breakMat = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.5f, 0.42f) };
        for (int i = 0; i < layout.BreakableCount; i++)
        {
            Rect r = layout.Breakable(i);
            var mesh = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(r.MaxX - r.MinX, 1.1f, r.MaxY - r.MinY) },
                MaterialOverride = breakMat,
                Position = new Vector3((r.MinX + r.MaxX) / 2f, 0.55f, -(r.MinY + r.MaxY) / 2f),
            };
            _arena.AddChild(mesh);
            _cover.Add(mesh);
        }
    }

    private readonly List<MeshInstance3D> _cover = [];

    /// <summary>
    /// Arena obstacles from the arena's kit (M6 B4; presentation data, rule 9): low cover and walls are tiled from 2 m
    /// segments along their long side (each stretched a little to fit), square walls are pillars, square breakable
    /// cover is the "breakable" piece and smaller breakable cover the "crate". Pieces are 1 m deep and scaled to the
    /// obstacle's depth. Presentation only: the sim's rectangles are unchanged.
    /// </summary>
    private void BuildKit(ArenaLayout layout, PresentationEntry kit)
    {
        Mesh? Piece(string role) => kit.Pieces!.TryGetValue(role, out string? path) ? Presentation.MeshAt(path, kit.Id) : null;
        // Floor: large panels with seams (kit data), or the greybox ground colour.
        FloorDef floor = kit.Floor ?? new FloorDef();
        DressingDef? stage = layout.Id != null ? Presentation.Entry(layout.Id)?.Dressing : null;
        bool plain = floor.Style == "panels" || FloorGloss > 0f;
        ShaderMaterial floorMat = !plain ? StageFloor(floor, stage) : new ShaderMaterial { Shader = GD.Load<Shader>(FloorGloss > 0f ? "res://shaders/panel_floor_gloss.gdshader" : "res://shaders/panel_floor.gdshader") };
        if (FloorGloss > 0f) floorMat.SetShaderParameter("gloss", FloorGloss);
        floorMat.SetShaderParameter("base_color", new Color(floor.Color));
        floorMat.SetShaderParameter("seam_color", new Color(floor.Seam));
        floorMat.SetShaderParameter("panel", floor.Panel);
        floorMat.SetShaderParameter("checker", floor.Checker);
        if (stage != null) LayFloor(layout, stage, floorMat); // with its gaps, and on under the edge pieces (WorldView.Stage.cs)
        else _arena!.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(_arenaW, _arenaD) }, MaterialOverride = floorMat, Layers = FloorGloss > 0f ? FloorLayer : 1u });
        MeshInstance3D Place(Mesh mesh, Rect r, float lengthScale, float along, bool alongX)
        {
            float w = r.MaxX - r.MinX, d = r.MaxY - r.MinY, cx = (r.MinX + r.MaxX) / 2f, cy = (r.MinY + r.MaxY) / 2f;
            float depth = alongX ? d : w;
            var basis = alongX ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2f);
            var pos = alongX ? new Vector3(cx + along, 0f, -cy) : new Vector3(cx, 0f, -(cy + along));
            // Scale in the piece's own frame (length along its x, depth along its z), then turn it.
            var node = new MeshInstance3D { Mesh = mesh, Transform = new Transform3D(basis * Basis.FromScale(new Vector3(lengthScale, 1f, depth)), pos) };
            _arena!.AddChild(node);
            return node;
        }
        void Tiled(Mesh mesh, Rect r)
        {
            float w = r.MaxX - r.MinX, d = r.MaxY - r.MinY;
            bool alongX = w >= d;
            float length = alongX ? w : d;
            int n = Math.Max(1, (int)MathF.Round(length / kit.Segment));
            float seg = length / n;
            for (int k = 0; k < n; k++) Place(mesh, r, seg / kit.Segment, -length / 2f + seg * (k + 0.5f), alongX);
        }
        // Boundary walls from the kit at the greybox heights (far 1.2, sides 0.8, the camera-side wall 0.3; style guide
        // §2), 1 m thick just outside the play area (so their tops read as walls, like the inside ones), in segments of
        // twice the kit's (fewer joins along the long edges); the sides run the full depth so the corners close.
        float hw = _arenaW / 2f, hd = _arenaD / 2f;
        void Boundary(Rect r, float height)
        {
            if (Piece(height >= 1f ? "wall" : "cover") is not Mesh mesh) return;
            float pieceHeight = height >= 1f ? 1.2f : 0.5f;
            float w = r.MaxX - r.MinX, d = r.MaxY - r.MinY;
            bool alongX = w >= d;
            float length = alongX ? w : d, segment = kit.Segment * 2f;
            int n = Math.Max(1, (int)MathF.Round(length / segment));
            float seg = length / n;
            for (int k = 0; k < n; k++)
            {
                MeshInstance3D node = Place(mesh, r, seg / kit.Segment, -length / 2f + seg * (k + 0.5f), alongX);
                node.Scale = new Vector3(node.Scale.X, height / pieceHeight, node.Scale.Z);
            }
        }
        bool Dressed(string side) => stage?.Edges.TryGetValue(side, out string? roles) == true && EdgeSide(layout, side, roles, Piece, kit.Segment);
        if (!Dressed("north")) Boundary(new Rect(-hw, hd, hw, hd + 1f, true), 1.2f);            // far (screen top; sim +y)
        if (!Dressed("south")) Boundary(new Rect(-hw, -hd - 1f, hw, -hd, true), 0.3f);          // near (screen bottom): low so it never hides anything
        if (!Dressed("west")) Boundary(new Rect(-hw - 1f, -hd - 1f, -hw, hd + 1f, true), 0.8f); // sides, full depth: they close the corners
        if (!Dressed("east")) Boundary(new Rect(hw, -hd - 1f, hw + 1f, hd + 1f, true), 0.8f);
        DressStage(layout, stage, Piece, kit.Segment);
        for (int o = 0; o < layout.Obstacles.Count; o++)
        {
            Rect r = layout.Obstacles[o];
            string look = o < layout.Looks.Count ? layout.Looks[o] : "";
            float w = r.MaxX - r.MinX, d = r.MaxY - r.MinY;
            if (look == DressingDef.Gap) continue; // no floor there: LayFloor and its rim draw it
            if (look.Length > 0 && Piece(look) is Mesh own)
            {
                Vector3 size = own.GetAabb().Size; // a piece made for this obstacle, whatever size it was built at
                Place(own, r, 1f, 0f, true).Scale = new Vector3(w / size.X, 1f, d / size.Z);
            }
            else if (!r.BlocksShots && Piece("cover") is Mesh cover) Tiled(cover, r);
            else if (MathF.Abs(w - d) < 0.3f && Piece("pillar") is Mesh pillar) Place(pillar, r, w / 2f, 0f, true).Scale = new Vector3(w / 2f, 1f, d / 2f);
            else if (Piece("wall") is Mesh wall) Tiled(wall, r);
        }
        _cover.Clear();
        for (int i = 0; i < layout.BreakableCount; i++)
        {
            Rect r = layout.Breakable(i);
            float w = r.MaxX - r.MinX, d = r.MaxY - r.MinY;
            bool big = MathF.Min(w, d) >= 1.5f, wide = big && w >= d * 1.4f && kit.Pieces!.ContainsKey("stack");
            // A kit may bring a second square one ("breakable-b"), so a row of cover isn't four times the same crate.
            Mesh? mesh = Piece(wide ? "stack" : !big ? "crate" : i % 2 == 1 && kit.Pieces!.ContainsKey("breakable-b") ? "breakable-b" : "breakable");
            float unit = big ? 2f : 1.1f, unitW = wide ? 3f : unit;
            mesh ??= new BoxMesh { Size = new Vector3(unit, 1.1f, unit), Material = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.5f, 0.42f) } }; // keep _cover in step with the sim's breakables
            MeshInstance3D node = Place(mesh, r, 1f, 0f, true);
            node.Scale = new Vector3(w / unitW, 1f, d / unit);
            _cover.Add(node);
        }
    }

    /// <summary>Broken cover disappears (rubble is flat floor, warden-unit.md); it's back when the next wave restores it.</summary>
    private void UpdateCover(ArenaLayout layout)
    {
        for (int i = 0; i < _cover.Count && i < layout.BreakableCount; i++) _cover[i].Visible = layout.BreakableUp(i);
    }

    /// <summary>The last shot direction of the player's first held (aimed or hybrid) weapon, or null.</summary>
    private (float X, float Y)? HeldAim(World w, int p)
    {
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            WeaponSlot slot = w.WeaponAt(p, i);
            if (_weaponHeld[slot.Weapon] && slot.AimX * slot.AimX + slot.AimY * slot.AimY > 1e-6f) return (slot.AimX, slot.AimY);
        }
        return null;
    }

    private readonly MeshInstance3D?[] _autoRings = new MeshInstance3D?[SimConstants.MaxPlayers];
    private StandardMaterial3D?[] _autoRingMats = new StandardMaterial3D?[SimConstants.MaxPlayers];

    /// <summary>
    /// The "auto" state cue at the character (M1 playtest C1): while aimed weapons are on fallback, a thin white ring
    /// pulses at the feet, so "the game is aiming for me" reads on the character, not just as a dimmer arrow.
    /// </summary>
    /// <summary>
    /// The AUTO ring (C10): 8 dashes in the player's colour at r 0.9, turning 90°/s while aimed weapons are on fallback, so
    /// "auto" reads at the feet as motion, not just a dimmer arrow.
    /// </summary>
    private void AutoCue(int p, Vector3 feet, bool on)
    {
        if (_autoRings[p] == null)
        {
            Color pc = PlayerColors[p];
            _autoRingMats[p] = new StandardMaterial3D
            {
                AlbedoColor = new Color(pc.R, pc.G, pc.B, AimCues.AutoRingAlpha), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            };
            var ring = new MeshInstance3D { Visible = false };
            float rr = AimCues.AutoRingRadius;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.Tau / 8f;
                var dash = new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.36f, 0.02f, 0.09f) }, MaterialOverride = _autoRingMats[p],
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Transform = new Transform3D(new Basis(Vector3.Up, -a - Mathf.Pi / 2f), new Vector3(MathF.Cos(a) * rr, 0f, MathF.Sin(a) * rr)),
                };
                ring.AddChild(dash);
            }
            _autoRings[p] = ring;
            _root.AddChild(ring);
        }
        MeshInstance3D r = _autoRings[p]!;
        r.Visible = on;
        if (!on) return;
        r.Position = feet + new Vector3(0f, 0.03f, 0f);
        r.Basis = new Basis(Vector3.Up, (float)_time * Mathf.DegToRad(AimCues.AutoRingTurnDegreesPerSecond)); // 90°/s
    }

    private readonly MeshInstance3D[,] _brackets = new MeshInstance3D[SimConstants.MaxPlayers, 2];

    /// <summary>C10: L-shaped corner brackets in the player's colour on the enemies their aimed weapons lock on fallback (≤ 2).</summary>
    private void LockBrackets(World w, int p, bool on)
    {
        // No list, no lambda: this runs every frame per player (a closure per enemy allocated ~100 KiB a frame with 240 enemies).
        Span<(float X, float Y, float R)> targets = stackalloc (float, float, float)[2];
        int found = 0;
        if (!Cinematic && !w.IsOut(p) && w.DronesSentTo(p) is { Enemy: >= 0 } sent && w.FindEnemy(sent.Enemy) is EnemyState pointed) targets[found++] = (pointed.X, pointed.Y, _content.EnemyList[pointed.Def].Stats.Radius);
        if (on)
            for (int i = 0; i < w.WeaponCount(p) && found < 2; i++)
            {
                WeaponSlot ws = w.WeaponAt(p, i);
                if (!_weaponAimed[ws.Weapon] || ws.LockTarget < 0) continue;
                ReadOnlySpan<EnemyState> enemies = w.Enemies;
                for (int n = 0; n < enemies.Length; n++)
                {
                    ref readonly EnemyState e = ref enemies[n];
                    if (e.Id != ws.LockTarget) continue;
                    bool dup = false;
                    for (int t = 0; t < found; t++) dup |= MathF.Abs(targets[t].X - e.X) < 1e-3f && MathF.Abs(targets[t].Y - e.Y) < 1e-3f;
                    if (!dup && found < 2) targets[found++] = (e.X, e.Y, _content.EnemyList[e.Def].Stats.Radius);
                }
            }
        for (int k = 0; k < 2; k++)
        {
            if (_brackets[p, k] == null)
            {
                Color pc = PlayerColors[p];
                var mat = new StandardMaterial3D { AlbedoColor = new Color(pc.R, pc.G, pc.B, AimCues.BracketAlpha), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
                var root = new MeshInstance3D { Visible = false };
                for (int c = 0; c < 4; c++)
                {
                    float sx = c % 2 == 0 ? -1 : 1, sz = c < 2 ? -1 : 1;
                    root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.02f, 0.07f) }, MaterialOverride = mat, Position = new Vector3(sx * 0.85f, 0f, sz), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                    root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.02f, 0.3f) }, MaterialOverride = mat, Position = new Vector3(sx, 0f, sz * 0.85f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                }
                _brackets[p, k] = root;
                _root.AddChild(root);
            }
            MeshInstance3D b = _brackets[p, k];
            b.Visible = k < found;
            if (!b.Visible) continue;
            float size = targets[k].R + AimCues.BracketPad;
            b.Position = new Vector3(targets[k].X, 0.06f, -targets[k].Y);
            b.Scale = new Vector3(size, 1f, size);
        }
    }

    private const int HeatSegments = 24;
    private readonly MeshInstance3D[]?[] _heatArc = new MeshInstance3D[]?[SimConstants.MaxPlayers];
    private StandardMaterial3D? _heatMat, _heatWarnMat, _heatVentMat;

    /// <summary>
    /// A character mechanic's gauge on the character (M1 playtest C5): an arc of segments at the feet that fills with
    /// heat, blinks red during the warning, and flashes white while venting. The corner panel keeps the exact cells.
    /// </summary>
    private void RenderHeatArc(World w, int p, Vector3 feet)
    {
        Evolve.Core.Characters.MechanicView? view = w.IsActive(p) && !w.IsOut(p) ? w.MechanicView(p) : null;
        if (view is not Evolve.Core.Characters.MechanicView m)
        {
            if (_heatArc[p] is MeshInstance3D[] off) foreach (MeshInstance3D s in off) s.Visible = false;
            return;
        }
        if (_heatArc[p] == null)
        {
            StandardMaterial3D Mat(Color c) => new() { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
            _heatMat ??= Mat(new Color("#FF9A3D"));
            _heatWarnMat ??= Mat(new Color("#FF2D55"));
            _heatVentMat ??= Mat(Colors.White);
            var mesh = new BoxMesh { Size = new Vector3(0.16f, 0.03f, 0.08f) };
            _heatArc[p] = new MeshInstance3D[HeatSegments];
            for (int i = 0; i < HeatSegments; i++)
            {
                _heatArc[p]![i] = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                _root.AddChild(_heatArc[p]![i]);
            }
        }
        // 2.5 Hz (under 3 Hz, §20.7.2); flash reduction: steady warning red / steady white while venting.
        bool blink = A11y.FlashReduction || A11y.Blink(_time);
        if (m.Active || m.Warning) A11y.Flash("heat-arc", 0.004f, 1f, A11y.FlashReduction ? 0f : (float)A11y.BlinkHz);
        int lit = m.Active ? HeatSegments : (int)MathF.Round(Math.Clamp(m.Gauge, 0f, 1f) * HeatSegments);
        StandardMaterial3D mat = m.Active ? (blink ? _heatVentMat! : _heatMat!) : m.Warning ? (blink ? _heatWarnMat! : _heatMat!) : _heatMat!;
        for (int i = 0; i < HeatSegments; i++)
        {
            MeshInstance3D seg = _heatArc[p]![i];
            seg.Visible = i < lit;
            if (!seg.Visible) continue;
            // A 270° arc behind the ring, starting at the left and filling clockwise round the back.
            float ang = Mathf.Pi * 0.75f + i / (float)(HeatSegments - 1) * Mathf.Pi * 1.5f;
            var pos = new Vector3(MathF.Cos(ang), 0f, MathF.Sin(ang)) * 1.08f;
            seg.Position = feet + pos + new Vector3(0f, 0.03f, 0f);
            seg.Basis = new Basis(Vector3.Up, -ang);
            seg.MaterialOverride = mat;
        }
    }

    /// <summary>
    /// Procedural motion for a static character mesh (Q-120 (a), docs/art/m6-art-plan.md section 3b): a hop per step and
    /// a lean into the move, a small waddle, a breathe when still, a stretch along the dash, a flinch when hurt and a
    /// tip-over when out. Presentation only: it reads the world, never writes it. Returns a world-space pose and lift.
    /// </summary>
    private (Basis Pose, Vector3 Lift) Pose(World w, int p, float dx, float dy, bool isOut, float amount, bool rigged = false)
    {
        float dt = _animTime < 0 ? 0f : (float)Math.Clamp(_time - _animTime, 0.0, 0.1);
        float step = MathF.Sqrt(dx * dx + dy * dy);
        float speed = step * SimConstants.TickRate; // u/s
        _moveAmt[p] += (Math.Clamp(speed / 4.5f, 0f, 1f) - _moveAmt[p]) * Math.Min(1f, dt * 12f);
        if (speed > 0.2f) _moveDir[p] = (dx / step, -dy / step);
        float m = _moveAmt[p] * amount;
        _stride[p] = (_stride[p] + dt * (3.5f + 4.5f * _moveAmt[p]) * MathF.PI) % (MathF.Tau * 2f);
        (float mx, float mz) = _moveDir[p];
        var moveDir = new Vector3(mx, 0f, mz);
        var side = new Vector3(mz, 0f, -mx); // tipping about this axis leans toward moveDir
        if (rigged) return (new Basis(side, Mathf.DegToRad(6f) * (isOut ? 0f : m)), Vector3.Zero); // clips do the rest; a small lean
        if (isOut) return (new Basis(side, Mathf.DegToRad(80f)), new Vector3(0f, 0.15f, 0f));
        Basis pose = Basis.Identity;
        var lift = Vector3.Zero;
        // Run: a hop per step (two per stride), a lean into the move, a small roll side to side.
        lift.Y += m * 0.07f * MathF.Abs(MathF.Sin(_stride[p]));
        pose = new Basis(side, Mathf.DegToRad(9f) * m) * pose;
        pose = new Basis(moveDir, Mathf.DegToRad(5f) * m * MathF.Sin(_stride[p])) * pose;
        // Still: a slow breathe.
        float breathe = 1f + 0.02f * amount * (1f - _moveAmt[p]) * MathF.Sin((float)_time * 2.4f + p);
        pose = Basis.Identity.Scaled(new Vector3(1f, breathe, 1f)) * pose;
        // Dash: stretched along the move, squashed down.
        if (w.IsDashing(p))
        {
            var frame = new Basis(side, Vector3.Up, moveDir);
            pose = frame * Basis.Identity.Scaled(new Vector3(0.85f, 0.85f, 1.3f)) * frame.Inverse() * pose;
        }
        // Hurt: a quick flinch back (reduced motion: none).
        if (_time < Feedback.HurtUntil[p] && !A11y.ReducedMotion) pose = new Basis(side, Mathf.DegToRad(-10f)) * pose;
        return (pose, lift);
    }

    /// <summary>
    /// Picks the clip of a rigged character from the world (Q-120 (b); clip set from rig.py): down when out, revive
    /// when back in, dash, hit (a short flinch), run (sped up with the move speed) or idle. Presentation only.
    /// </summary>
    private void Animate(World w, int p, bool isOut, GaitDef gait)
    {
        AnimationPlayer anim = _playerAnim[p]!;
        string current = anim.CurrentAnimation.ToString();
        string want;
        if (isOut) want = "down";
        else if (_wasOut[p] || (current == ClipName(anim, "revive") && anim.IsPlaying())) want = "revive";
        else if (w.IsDashing(p)) want = "dash";
        else if (_time < Feedback.HurtUntil[p] && !A11y.ReducedMotion) want = "hit";
        else want = _gaits[p] != null ? "idle" : _moveAmt[p] > 0.15f ? "run" : "idle"; // with a gait, the legs are procedural over idle
        _wasOut[p] = isOut;
        anim.SpeedScale = want == "run" ? Math.Clamp(0.5f + _moveAmt[p], 0.6f, 1.5f) : 1f;
        // The clip clock is ours (manual), so the aim pose below always lands after the clip's pose for this frame.
        anim.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
        if (ClipName(anim, want) is string name && current != name && !(!isOut && current == ClipName(anim, "down") && want != "revive"))
            anim.Play(name, customBlend: want is "hit" or "dash" ? 0.05 : 0.15);
        anim.Advance(_animDt);
        int held = 0;
        if (!isOut && want is not ("dash" or "down" or "revive"))
            for (int i = 0; i < w.WeaponCount(p); i++) if (_weaponHeld[w.WeaponAt(p, i).Weapon]) held++;
        if (_gaits[p] != null) GaitBones(p, !isOut && want is not ("dash" or "down" or "revive"), held, gait, (float)_animDt);
        AimArms(w, p, held, gait);
    }

    /// <summary>
    /// Aim pose (M6 B2): an arm holding a weapon points along that weapon's own aim, slightly down; the forearm continues
    /// straight. Right arm for the first held weapon, left for the second. The body faces the stick while aiming, and an
    /// auto weapon keeps shooting its own target, so the arm turns toward that target as far as it can reach
    /// (<see cref="HeldYaw"/>): the gun never points out of the back. Overrides the clip's pose for those bones only.
    /// </summary>
    private void AimArms(World w, int p, int held, GaitDef gait)
    {
        Skeleton3D? skel = _gaits[p]?.Skel;
        if (skel == null && (_playerRig[p] is not Node3D rig || (skel = rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault()) == null)) return;
        for (int k = 0; k < 2; k++)
        {
            // Hands ease on and off the weapons (a dash lets go), instead of jumping between the aim and the clip.
            float grip = _armGrip[p, k] = Mathf.MoveToward(_armGrip[p, k], k < held ? 1f : 0f, (float)_animDt / (k < held ? 0.14f : 0.07f));
            if (grip <= 0f) continue;
            int upper = Bone(skel, k == 0 ? "upperarm.R" : "upperarm.L"), fore = Bone(skel, k == 0 ? "forearm.R" : "forearm.L");
            if (upper < 0 || fore < 0) continue;
            // Smoothed toward the weapon's reachable direction, so switching targets swings the arm instead of snapping it.
            float target = HeldYaw(w, p, k, gait);
            float turn = Math.Min(1f, (Cinematic ? 9f : 18f) * (float)_animDt), lift = -0.35f;
            if (HeldSlot(w, p, k) is int hs && hs >= 0 && IsSwung(w.WeaponAt(p, hs).Weapon))
            {
                SwingPose sw = SwingFor(w, p, hs);
                target += sw.Yaw - _swingTwist[p];
                lift = -0.35f + 0.8f * sw.Pitch;
                if (sw.Moving) turn = 1f; // the arm is the swing: no easing behind it
            }
            _armYaw[p, k] += Mathf.Wrap(target - _armYaw[p, k], -MathF.PI, MathF.PI) * turn;
            var want = new Basis(Vector3.Up, _armYaw[p, k]) * new Vector3(k == 0 ? -0.15f : 0.15f, lift, 1f).Normalized(); // skeleton space: +Z is the model's front
            float ease = grip * grip * (3f - 2f * grip);
            PointBlend(skel, upper, want, ease);
            PointBlend(skel, fore, want, ease);
        }
    }

    private readonly float[] _swingTwist = new float[SimConstants.MaxPlayers];
    private readonly float[,] _armYaw = new float[SimConstants.MaxPlayers, 2], _armGrip = new float[SimConstants.MaxPlayers, 2];
    /// <summary>Orbiting weapons' shown heading (radians, Godot atan2(x, z)) per player and slot, eased toward their aim.</summary>
    private const int OrbitSlots = 8;
    private readonly float[,] _orbitAim = new float[SimConstants.MaxPlayers, OrbitSlots];
    private readonly bool[,] _orbitAimSet = new bool[SimConstants.MaxPlayers, OrbitSlots];

    /// <summary>
    /// The <paramref name="k"/>-th held weapon's last shot direction relative to the body's facing (radians about up,
    /// + = toward the model's left), clamped to what its arm reaches: the right hand (k 0) out to its right by
    /// <see cref="GaitDef.ArmReach"/> and across the body by <see cref="GaitDef.ArmCross"/>; the left hand mirrored.
    /// 0 when the weapon hasn't fired yet.
    /// </summary>
    private float HeldYaw(World w, int p, int k, GaitDef gait)
    {
        int n = 0;
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            WeaponSlot slot = w.WeaponAt(p, i);
            if (!_weaponHeld[slot.Weapon] || n++ != k) continue;
            if (slot.AimX * slot.AimX + slot.AimY * slot.AimY < 1e-6f) return 0f;
            (float fx, float fz) = _facing[p];
            float rel = Mathf.Wrap(MathF.Atan2(slot.AimX, -slot.AimY) - MathF.Atan2(fx, fz), -MathF.PI, MathF.PI);
            float reach = Mathf.DegToRad(gait.ArmReach), cross = Mathf.DegToRad(gait.ArmCross);
            return k == 0 ? Math.Clamp(rel, -reach, cross) : Math.Clamp(rel, -cross, reach);
        }
        return 0f;
    }

    /// <summary>The clip whose name is <paramref name="clip"/> or ends with it (importers may prefix names).</summary>
    private static string? ClipName(AnimationPlayer anim, string clip)
    {
        // Cached per player node and clip: the scan built a Godot array and a string per clip, several times a frame per player.
        var key = (anim.GetInstanceId(), clip);
        if (_clipNames.TryGetValue(key, out string? hit)) return hit;
        string? found = null;
        foreach (StringName n in anim.GetAnimationList())
        {
            string s = n.ToString();
            if (s == clip || s.EndsWith("|" + clip, StringComparison.Ordinal) || s.EndsWith("/" + clip, StringComparison.Ordinal)) { found = s; break; }
        }
        return _clipNames[key] = found;
    }

    private static readonly Dictionary<(ulong, string), string?> _clipNames = [];

    /// <summary>Art review frame series: where player <paramref name="p"/>'s body is on screen (null when inactive).</summary>
    public Vector2? PlayerScreen(int p) => _players[p].Visible ? Camera.UnprojectPosition(_players[p].GlobalPosition) : null;
    /// <summary>Art review: a sim position on screen.</summary>
    public Vector2 WorldScreen(float x, float y) => Camera.UnprojectPosition(new Vector3(x, 0.3f, -y));

    private static readonly GaitDef DefaultGait = new();

    private void RenderPlayers(World w, float a)
    {
        _animDt = _animTime < 0 ? 0 : Math.Clamp(_time - _animTime, 0.0, 0.1);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            MeshInstance3D body = _players[p];
            body.Visible = w.IsActive(p);
            if (!body.Visible) continue;
            var (px, py) = w.PreviousPosition(p);
            var (x, y) = w.Position(p);
            bool isOut = w.IsOut(p) || ReviewOut?.Invoke(p) == true;
            body.Position = new Vector3(Lerp(px, x, a), isOut ? 0.2f : BodyCentre, -Lerp(py, y, a));
            if (ShowHeatArc) RenderHeatArc(w, p, new Vector3(body.Position.X, 0.02f, body.Position.Z));
            else HideHeatArc(p);
            // Flattened while out; stretched and see-through-ish while dashing (greybox dash read).
            body.Scale = isOut ? new Vector3(1f, 0.2f, 1f) : w.IsDashing(p) ? new Vector3(0.8f, 0.85f, 1.4f) : Vector3.One;
            body.Transparency = w.IFrames(p) > 0 && !Cinematic ? 0.35f : 0f;
            _hurtOverlay ??= new StandardMaterial3D { AlbedoColor = new Color(1f, 0.25f, 0.25f, 0.65f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            bool hurt = _time < Feedback.HurtUntil[p];
            if (hurt) A11y.Flash("player-hurt", 0.01f, A11y.FlashReduction ? 0f : 0.65f, 0f);
            body.MaterialOverlay = hurt && !A11y.FlashReduction ? _hurtOverlay : null; // hurt flash; flash reduction: the HP bar's lag chunk carries it
            if (_playerModelEntry[p] is PresentationEntry entry && _playerModel[p] is MeshInstance3D model)
            {
                body.Scale = Vector3.One; // models pose themselves below (the greybox squash would skew them)
                // Feet on the floor, facing the aim (glTF forward is +Z). The ring and poses still come from the pivot.
                // Facing: the stick aim while aiming; else the way a held weapon last fired (so the body is behind the
                // gun, never the gun out of its back); else the way it moves. It keeps its last facing when still.
                (float ax, float ay) = w.Aim(p) == AimState.Aiming ? w.AimDirection(p) : HeldAim(w, p) ?? (x - px, y - py);
                float len = MathF.Sqrt(ax * ax + ay * ay);
                bool rigged = _playerAnim[p] != null;
                GaitDef gait = entry.Gait ?? DefaultGait;
                bool dashing = w.IsDashing(p);
                if (rigged && _gaits[p] != null)
                {
                    // Turn at the character's rate (no snapping); a dash faces where it goes, so its lunge reads.
                    float mx = x - px, my = y - py, ml = MathF.Sqrt(mx * mx + my * my);
                    if (dashing && ml > 1e-3f) TurnToward(p, (mx / ml, -my / ml), 24f, (float)_animDt);
                    else if (len > 1e-3f) TurnToward(p, (ax / len, -ay / len), gait.Turn, (float)_animDt);
                }
                else if (len > 1e-3f) _facing[p] = (ax / len, -ay / len);
                // Downed rigged characters fall side-on to the camera: a body lying feet-toward-the-camera is
                // foreshortened from 60 degrees above and reads as a short standing figure (M6 live-motion check).
                if (isOut && rigged) _facing[p] = (1f, 0f);
                (float fx, float fz) = _facing[p];
                var facing = new Basis(Vector3.Up, _swingTwist[p] = isOut || dashing ? 0f : SwingTwist(w, p)) * new Basis(new Vector3(fz, 0f, -fx), Vector3.Up, new Vector3(fx, 0f, fz));
                Basis pose;
                Vector3 lift;
                if (rigged && _gaits[p] != null)
                {
                    AnimationPlayer anim = _playerAnim[p]!;
                    bool reviving = _wasOut[p] || (ClipName(anim, "revive") is string rv && anim.CurrentAnimation == rv && anim.IsPlaying());
                    (pose, float drop) = GaitBody(p, body.Position with { Y = 0f }, _facing[p], !isOut && !dashing && !reviving, dashing, gait, (float)_animDt);
                    lift = new Vector3(0f, -drop, 0f);
                }
                else (pose, lift) = Pose(w, p, x - px, y - py, isOut, entry.Motion, rigged);
                // Feet on the floor from wherever the pivot is (it drops to 0.2 u while out, for the greybox's flattened capsule).
                var place = new Transform3D(pose * facing * entry.Fix(), new Vector3(0f, -body.Position.Y + entry.YOffset, 0f) + lift);
                if (_playerRig[p] is Node3D rigRoot) rigRoot.Transform = place;
                else model.Transform = place;
                if (rigged) Animate(w, p, isOut, gait);
                if (rigged) UpdateImplants(w, p);
                model.Transparency = body.Transparency;
                model.MaterialOverlay = body.MaterialOverlay;
            }
        }

        _animTime = _time;

        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            bool hasAimed = false;
            if (!Cinematic && w.IsActive(p) && !w.IsOut(p))
                for (int i = 0; i < w.WeaponCount(p); i++) hasAimed |= _weaponAimed[w.WeaponAt(p, i).Weapon];
            hasAimed |= !Cinematic && w.IsActive(p) && !w.IsOut(p) && w.Character(p)?.DronePoint != null; // Swarm Host aims its drones
            MeshInstance3D arrow = _aimArrows[p];
            arrow.Visible = hasAimed;
            if (!hasAimed)
            {
                if (_autoRings[p] != null) _autoRings[p]!.Visible = false;
                HideAimRing(p);
                IdleCues(p);
                LockBrackets(w, p, false); // out, or gone from the picture: nothing stays marked
                _holdPitch[p] = 0f;
                continue;
            }
            (float ax, float ay) = w.AimDirection(p);
            var dir = new Vector3(ax, 0f, -ay);
            Vector3 feet = _players[p].Position with { Y = 0.04f };
            bool fallback = w.Aim(p) == AimState.Fallback;
            // C10: on fallback the arrow goes (it pointed the last hand direction while shots went to the lock target);
            // the dashed AUTO ring and brackets on the locked enemies say who the weapon is shooting.
            arrow.Visible = !fallback;
            if (fallback) { HideAimRing(p); IdleCues(p); }
            else
            {
                PlaceAim(w, p, arrow, feet, dir); // the hand-aimed weapon's indicator: chevron, laser, cone or lob arc (G6)
                LiveCues(w, p, arrow, feet, dir); // Issue 23: draw-out, grace fade, charge read, tip reticle
            }
            arrow.MaterialOverride = _aimBright[p];
            AutoCue(p, feet, fallback);
            LockBrackets(w, p, fallback);
        }

        float t = (float)_time;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            int count = w.IsActive(p) && !w.IsOut(p) ? Math.Min(w.WeaponCount(p), _weapons.GetLength(1)) : 0;
            Vector3 centre = _players[p].Position;
            // Greybox orbiters are hidden (the playtest read them as a mystery "spinning bar"); orbiting models still show.
            int orbiting = 0, held = 0;
            for (int i = 0; i < count; i++)
            {
                int wi = w.WeaponAt(p, i).Weapon;
                if (_weaponHeld[wi]) held++;
                else if (_weaponModel[wi] != null && !IsDroneSlot(w, p, i) && !HasSaws(w, p, wi)) orbiting++;
            }
            int orbitIndex = 0, heldIndex = 0;
            for (int i = 0; i < _weapons.GetLength(1); i++)
            {
                MeshInstance3D m = _weapons[p, i];
                m.Visible = i < count;
                if (!m.Visible) { HideWeapon(p, i); continue; }
                WeaponSlot slot = w.WeaponAt(p, i);
                // A drone weapon is drawn as the drone itself (RenderWeaponEntities), not a second orbiting copy (G9).
                // Same for saws: the blades are the weapon.
                if (!_weaponHeld[slot.Weapon] && (_weaponModel[slot.Weapon] == null || IsDroneSlot(w, p, i) || HasSaws(w, p, slot.Weapon)))
                {
                    m.Visible = false;
                    HideWeapon(p, i);
                    continue;
                }
                Mesh? model = _weaponModel[slot.Weapon];
                Basis fix = model != null ? Presentation.Entry(_content.WeaponList[slot.Weapon].Id)!.Fix() : Basis.Identity;
                m.Mesh = model ?? _weaponGreybox;
                m.MaterialOverride = model == null ? _weaponMats[slot.Weapon] : null; // a model keeps its own materials
                Vector3 dir;
                Vector3 pos;
                float stretch = 1f;
                if (_weaponHeld[slot.Weapon])
                {
                    dir = new Vector3(slot.AimX, 0f, -slot.AimY);
                    // Each held weapon gets its own spot (C4 / BUG-0001): spread sideways across the aim, outer ones a bit back.
                    Vector3 side = dir.LengthSquared() > 1e-6f ? Vector3.Up.Cross(dir).Normalized() : Vector3.Right;
                    float lane = heldIndex - (held - 1) * 0.5f;
                    // Rigged characters hold the first two in their hands (right, then left), read from the posed
                    // skeleton each frame (M6 B2: held weapons floated 0.75 m in front of the body). Extras keep a spot.
                    if (heldIndex < 2 && Hand(p, heldIndex == 0 ? "R" : "L") is Vector3 hand)
                    {
                        // In the hand it points where the arm points: its aim, clamped to the arm's reach (never out of the back).
                        (float hfx, float hfz) = _facing[p];
                        dir = new Basis(Vector3.Up, _armYaw[p, heldIndex]) * new Vector3(hfx, 0f, hfz);
                        pos = hand + dir.Normalized() * 0.22f; // grip at the hand, barrel clear of big heads when aiming up-screen
                    }
                    else
                        pos = centre + dir * (0.55f - 0.1f * MathF.Abs(lane)) + side * (0.4f * lane) + new Vector3(0f, -0.25f, 0f);
                    if (IsSwung(slot.Weapon) && dir.LengthSquared() > 1e-6f)
                    {
                        // In a hand the arm has turned already: the wrist adds the rest. On its own spot it turns about the body.
                        SwingPose sw = SwingFor(w, p, i);
                        bool inHand = heldIndex < 2 && Hand(p, heldIndex == 0 ? "R" : "L") != null;
                        Vector3 flat = new Basis(Vector3.Up, inHand ? sw.Wrist + _swingTwist[p] : sw.Yaw + sw.Wrist) * dir.Normalized();
                        dir = flat * MathF.Cos(sw.Pitch) + Vector3.Up * MathF.Sin(sw.Pitch);
                        stretch = sw.Stretch;
                        pos = (inHand ? Hand(p, heldIndex == 0 ? "R" : "L")!.Value : centre + flat * 0.4f + new Vector3(0f, -0.1f, 0f)) + dir * 0.24f * stretch;
                        heldIndex++;
                    }
                    else
                    {
                        heldIndex++;
                        HoldLow(w, p, slot.Weapon, ref pos, ref dir); // Issue 23: Idle holds the weapon low
                    }
                }
                else
                {
                    float angle = t * 1.4f + orbitIndex++ * Mathf.Tau / Math.Max(1, orbiting);
                    // Pointing where it shoots (its last shot), else along the body's facing; turned smoothly. It used to point
                    // along its circle, so behind the character it stuck out of the back (user: "the smg pointing out the back").
                    (float ofx, float ofz) = _facing[p];
                    float want = slot.AimX * slot.AimX + slot.AimY * slot.AimY > 1e-6f ? MathF.Atan2(slot.AimX, -slot.AimY) : MathF.Atan2(ofx, ofz);
                    int os = Math.Min(i, OrbitSlots - 1);
                    if (!_orbitAimSet[p, os]) { _orbitAim[p, os] = want; _orbitAimSet[p, os] = true; }
                    _orbitAim[p, os] += Mathf.Wrap(want - _orbitAim[p, os], -MathF.PI, MathF.PI) * Math.Min(1f, 14f * (float)_animDt);
                    dir = new Vector3(MathF.Sin(_orbitAim[p, os]), 0f, MathF.Cos(_orbitAim[p, os]));
                    pos = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.05f + new Vector3(0f, 0.1f, 0f);
                }
                PlaceWeapon(p, i, slot.Weapon, !_weaponHeld[slot.Weapon], centre, ref pos, ref dir); // face the shot, kick, note the muzzle
                m.Position = pos;
                if (dir.LengthSquared() > 1e-6f) m.Basis = (Basis.LookingAt(dir.Normalized(), Vector3.Up) * fix).Scaled(new Vector3(stretch, stretch, stretch));
                m.MaterialOverlay = _weaponHeld[slot.Weapon] && !Cinematic && ReadinessGlow(w, p, i, slot) is var glow && !(IsSwung(slot.Weapon) && SwingFor(w, p, i).Moving) ? glow : null; // a swing isn't a glint
            }
        }
    }

    /// <summary>
    /// World position of a rigged character's hand: the forearm bone's posed origin (the elbow) plus the bone's own axis
    /// times the upper arm's length (Godot bones carry no tail; the shared biped's forearm is about as long as its upper arm).
    /// </summary>
    private Vector3? Hand(int p, string side)
    {
        Skeleton3D? skel = _gaits[p]?.Skel;
        if (skel == null && (_playerRig[p] is not Node3D rig || (skel = rig.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault()) == null)) return null;
        int fore = Bone(skel, side == "R" ? "forearm.R" : "forearm.L"), upper = Bone(skel, side == "R" ? "upperarm.R" : "upperarm.L");
        if (fore < 0 || upper < 0) return null;
        Transform3D f = skel.GetBoneGlobalPose(fore);
        float len = (f.Origin - skel.GetBoneGlobalPose(upper).Origin).Length();
        return skel.GlobalTransform * (f.Origin + f.Basis.Y.Normalized() * len);
    }

    /// <summary>
    /// Readiness on a held weapon (ui-ux §4 table): dim while cooling and brightening as it readies, steady when ready with
    /// a short glint at the moment it becomes ready (6 frames), low in auto fallback. Brightness and motion, not hue: the
    /// glow takes the weapon's element core colour (white when it has none).
    /// </summary>
    private StandardMaterial3D ReadinessGlow(World w, int p, int i, WeaponSlot slot)
    {
        StandardMaterial3D mat = _readyGlow[p, i] ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        float cd = slot.Cooldown;
        if (cd > _prevCooldown[p, i] + 0.5f) _cycle[p, i] = cd; // just fired: this is the cycle length
        bool ready = cd <= 0.01f;
        if (ready && _prevCooldown[p, i] > 0.01f) _glintUntil[p, i] = _time + 6.0 / 60.0;
        _prevCooldown[p, i] = cd;
        float share = _cycle[p, i] > 0f ? 1f - Math.Clamp(cd / _cycle[p, i], 0f, 1f) : 1f;
        float glow = w.Aim(p) == AimState.Fallback ? 0.08f : ready ? 0.35f : 0.05f + 0.2f * share;
        if (_time < _glintUntil[p, i]) glow = 0.9f;
        Color core = _weaponCore[slot.Weapon];
        mat.AlbedoColor = new Color(core.R * glow, core.G * glow, core.B * glow, 1f);
        return mat;
    }

    private void HideHeatArc(int p)
    {
        if (_heatArc[p] is MeshInstance3D[] segs) foreach (MeshInstance3D s in segs) s.Visible = false;
    }

    private World? _renderWorld;
    private const double LeaveSeconds = 0.5;
    private EnemyState[] _lastEnemies = [];
    private int _lastEnemyCount;
    private double _leaveAt = -1;

    /// <summary>
    /// The enemies to draw. The sim clears the floor the moment a wave ends; here the ones still standing shrink away over
    /// half a second (playtest 2026-12-24: "wave end jarring"). <paramref name="size"/> is 1 except while they leave.
    /// </summary>
    private ReadOnlySpan<EnemyState> EnemiesToDraw(World w, out float size)
    {
        size = 1f;
        ReadOnlySpan<EnemyState> now = w.Enemies;
        if (!ReferenceEquals(_renderWorld, w)) _lastEnemyCount = 0;
        if (now.Length > 0)
        {
            if (_lastEnemies.Length < now.Length) _lastEnemies = new EnemyState[NextPow2(now.Length)]; // kept: this runs every frame
            now.CopyTo(_lastEnemies);
            _lastEnemyCount = now.Length;
            _leaveAt = -1;
            return now;
        }
        bool over = w.InBreak || w.RunOutcome is RunOutcome.Cleared or RunOutcome.Survived;
        if (_lastEnemyCount == 0 || !over || w.InBreak && w.IsPrepBreak) { _lastEnemyCount = 0; return now; }
        if (_leaveAt < 0)
        {
            _leaveAt = _time;
            for (int i = 0; i < _lastEnemyCount; i++) (_lastEnemies[i].PrevX, _lastEnemies[i].PrevY) = (_lastEnemies[i].X, _lastEnemies[i].Y); // they stand still
        }
        float s = (float)((_time - _leaveAt) / LeaveSeconds);
        if (s >= 1f) { _lastEnemyCount = 0; return now; }
        size = 1f - s * s;
        return _lastEnemies.AsSpan(0, _lastEnemyCount);
    }

    private void RenderEnemies(World w, float a)
    {
        ReadOnlySpan<EnemyState> enemies = EnemiesToDraw(w, out float size);
        _renderWorld = w;
        PrepareParts(w);
        int n = enemies.Length;
        EnsureEnemies(n);
        float[] b = _enemyBuf;
        float t = (float)_time;
        int statusCount = _statusColor.Length;

        for (int i = 0; i < n; i++)
        {
            ref readonly EnemyState e = ref enemies[i];
            float cx = Lerp(e.PrevX, e.X, a), cy = Lerp(e.PrevY, e.Y, a);
            Slide(w, e, ref cx, ref cy); // a shove or a yank reads as movement, not a jump
            float stopPhase = -1f;
            // Hit-stop: only this enemy's visuals hold their pose for a few frames; the sim keeps going.
            if (Feedback.HitStop.IsStopped(e.Id, w.Tick))
            {
                if (_stopPose.TryGetValue(e.Id, out var pose)) (cx, cy, stopPhase) = pose;
                else _stopPose[e.Id] = (cx, cy, (e.Id * 0.618034f + e.AnimTicks * (1.6f / SimConstants.TickRate)) % 1f);
            }
            else _stopPose.Remove(e.Id);
            float dx = e.X - e.PrevX, dy = e.Y - e.PrevY, d2 = dx * dx + dy * dy;
            float fx = 0f, fz = 1f; // face the camera when standing still
            if (d2 > 1e-8f)
            {
                float inv = 1f / MathF.Sqrt(d2);
                fx = dx * inv;
                fz = -dy * inv;
            }

            Color mix = StatusMix(e); // §16.3 R1: four channels, never averaged; frost 1.0 = frozen

            int o = i * EnemyStride;
            float sc = size * _enemyScale[e.Def] * (e.Elite >= 0 ? _content.Combat.EliteScale : 1f); // mesh radius 0.4 → the enemy's own
            // Basis columns: X = (fz, 0, -fx), Y = up, Z = forward (fx, 0, fz), all scaled; written row by row.
            if (_enemyModel[e.Def] != null)
            {
                // A model enemy draws as its own node (few on screen: the Brute in M1); the crowd instance is hidden.
                // Creatures (M6 enemy movement) walk, turn and pose themselves.
                if ((!e.Under || LimbGoing(e)) && !PlaceCreature(w, e, cx, cy, sc)) PlaceModelEnemy(e, cx, cy, fx, fz, sc);
                sc = 0f;
            }
            if (e.Under) sc = 0f; // underground: only its dirt trail shows (WorldView.Overgrown.cs)
            b[o + 0] = fz * sc; b[o + 1] = 0f; b[o + 2] = fx * sc; b[o + 3] = cx;
            b[o + 4] = 0f; b[o + 5] = sc; b[o + 6] = 0f; b[o + 7] = EnemyHeight * sc;
            b[o + 8] = -fx * sc; b[o + 9] = 0f; b[o + 10] = fz * sc; b[o + 11] = -cy;
            b[o + 12] = mix.R; b[o + 13] = mix.G; b[o + 14] = mix.B; b[o + 15] = mix.A;
            float phase = e.Id * 0.618034f + e.AnimTicks * (1.6f / SimConstants.TickRate); // CPU-driven: freeze stops it
            b[o + 16] = stopPhase >= 0f ? stopPhase : phase - MathF.Floor(phase);
            b[o + 17] = e.Elite >= 0 ? Math.Min(7, _content.EliteTraitIndex(FirstTrait(e.Elite).Id) + 1) : 0; // bitfield bits 0-2: elite trait + 1 (style guide §15)
            b[o + 18] = HitFlash(e.Id, e.SinceHit);                // hit flash, ~2 frames (35%, at most 3 a second with flash reduction)
            b[o + 19] = 0f;
        }
        RenderingServer.MultimeshSetBuffer(_enemyMM.GetRid(), b);
        foreach (List<MeshInstance3D> pool in _modelEnemies.Values)
        {
            for (int k = _modelUsed.GetValueOrDefault(pool); k < pool.Count; k++) pool[k].Visible = false;
        }
        _modelUsed.Clear();
        EndCreatureFrame();
        EndPartsFrame();
        EndLimbsFrame();
        EndVentFrame();
        RenderProps(w);
        RenderEliteRings(w, a);
        RenderRallies(w, a);
        RenderSpawnMarkers(w);
        _enemyMM.VisibleInstanceCount = n;
    }

    private void EnsureEnemies(int n)
    {
        if (n <= _enemyCap) return;
        _enemyCap = NextPow2(n);
        _enemyMM.InstanceCount = _enemyCap;
        _enemyBuf = new float[_enemyCap * EnemyStride];
    }

    private void EnsureProjectiles(int n)
    {
        if (n <= _projCap) return;
        _projCap = NextPow2(n);
        _trailMM.InstanceCount = _projCap;
        _trailBuf = new float[_projCap * ProjectileStride];
    }

    private static int NextPow2(int n)
    {
        int p = 1;
        while (p < n) p <<= 1;
        return p;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
