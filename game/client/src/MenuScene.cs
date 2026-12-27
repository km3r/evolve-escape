using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>The menu backdrop's data (<c>presentation/menu-scene.json</c>): who fights what, where, and how it's filmed.</summary>
public sealed record MenuSceneDef
{
    public string Arena { get; init; } = "";
    public string Character { get; init; } = "";
    public string[] Weapons { get; init; } = [];
    public string[] Items { get; init; } = [];
    /// <summary>Slow motion: sim and animation speed (1 = game speed).</summary>
    public float TimeScale { get; init; } = 1f;
    /// <summary>How far into the lap the menu opens (sim seconds), so it opens mid-fight.</summary>
    public float PrewarmSeconds { get; init; } = 4f;
    public CameraDef Camera { get; init; } = new();
    public WaveDef Wave { get; init; } = new();
    public SetDef Set { get; init; } = new();
    public LightDef Light { get; init; } = new();

    /// <summary>Distances in u, angles in degrees. ShiftRight: how far right of centre the character stands, as a share of
    /// half a 16:9 frame (the menu's items are on the left).</summary>
    public sealed record CameraDef
    {
        public float Distance { get; init; } = 6f;
        public float Height { get; init; } = 1.8f;
        public float LookHeight { get; init; } = 1f;
        public float Fov { get; init; } = 36f;
        /// <summary>One lap of the camera, and of the fight: at its end everything is back where it began, so it loops.</summary>
        public float OrbitSeconds { get; init; } = 80f;
        public float StartDegrees { get; init; }
        public float ShiftRight { get; init; } = 0.3f;
        /// <summary>The scene is drawn at most this many pixels high and sharpened up to the window (4K screens).</summary>
        public int MaxPixelsHigh { get; init; } = 1440;
        /// <summary>How low the scene's resolution may go (share of the above) on a GPU that can't keep up with the screen.</summary>
        public float MinScale { get; init; } = 0.6f;
    }

    /// <summary>No enemy enters in the lap's last LastCallSeconds (sim time): he clears the floor and walks back to his mark.
    /// The crowd swells between Min and Max over CycleSeconds. Enemies never enter within ClearDegrees of the
    /// camera's side, so none walks through the lens.</summary>
    public sealed record WaveDef
    {
        public int Min { get; init; } = 5;
        public int Max { get; init; } = 12;
        public float CycleSeconds { get; init; } = 24f;
        public float LastCallSeconds { get; init; } = 10f;
        public float SpawnEverySeconds { get; init; } = 0.5f;
        public float SpawnRadius { get; init; } = 9f;
        public float ClearDegrees { get; init; } = 50f;
        public SpawnDef[] Enemies { get; init; } = [];
    }

    public sealed record SpawnDef
    {
        public string Id { get; init; } = "";
        public float Weight { get; init; } = 1f;
        public int Max { get; init; } = 99;
    }

    /// <summary>
    /// The scene's light. Only the key light casts shadows; the rest is a handful of plain lights and additive quads.
    /// Fire: one light that sits among the burning enemies. Shot: one light at the muzzle, a soft pulse at most every
    /// third of a second (flash rules, ui-ux §20.7.2; off with flash reduction). 0 turns any of them off.
    /// </summary>
    public sealed record LightDef
    {
        public float Key { get; init; } = 0.72f;
        public string KeyColor { get; init; } = "#FFF1DC";
        public float Ambient { get; init; } = 0.34f;
        public float Rim { get; init; } = 0.35f;
        public string RimColor { get; init; } = "#4FB7C4";
        /// <summary>Degrees off the line straight behind the character, as the camera sees it.</summary>
        public float RimSide { get; init; } = 25f;
        public float WallWash { get; init; } = 0f;
        public float FloorGloss { get; init; } = 0f;
        public float Fire { get; init; } = 0f;
        public string FireColor { get; init; } = "#FF8A3C";
        public float Shot { get; init; } = 0f;
        public string ShotColor { get; init; } = "#FFD9A0";
    }

    /// <summary>The room around the arena, seen only from this low camera: tall walls, light strips and specimen tanks.</summary>
    public sealed record SetDef
    {
        public float WallHeight { get; init; } = 5f;
        public string WallColor { get; init; } = "#2A3236";
        public string LightColor { get; init; } = "#BFEFF0";
        public string TankColor { get; init; } = "#3FC7B8";
        public TankDef[] Tanks { get; init; } = [];
    }

    /// <summary>A containment tank at a sim position, with an enemy's model floating in it.</summary>
    public sealed record TankDef
    {
        public float X { get; init; }
        public float Y { get; init; }
        public string? Specimen { get; init; }
    }

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static MenuSceneDef? Load(string path) => File.Exists(path) ? JsonSerializer.Deserialize<MenuSceneDef>(File.ReadAllText(path), Json) : null;

    /// <summary>IDs this file names that the content doesn't have (an add-on or a rename): the backdrop is skipped then.</summary>
    public IEnumerable<string> Missing(ContentSet c) =>
        new[] { (Arena, c.HasArena(Arena)), (Character, c.HasCharacter(Character)) }
            .Concat(Weapons.Select(w => (w, c.HasWeapon(w))))
            .Concat(Wave.Enemies.Select(e => (e.Id, c.EnemyList.Any(d => d.Id == e.Id))))
            .Where(p => !p.Item2).Select(p => p.Item1);
}

/// <summary>
/// The main menu's live 3D backdrop: one character fights off an endless wave in Biome 1 while the camera slowly
/// circles. It's the real sim and the real renderer (<see cref="WorldView"/> in its cinematic mode, with the hero
/// models), in its own viewport and world, so nothing carries over into a run. No sound, no saves, no replay. Reduced
/// motion holds the camera still; flash reduction applies as in the game. Paused and hidden outside the menu.
/// It loops: one orbit is one lap of the fight, everything follows from the tick, and a lap ends with the floor clear and
/// the character back on his mark, where a fresh world (nothing builds up on an idle menu) takes over unseen.
/// </summary>
public sealed partial class MenuScene
{
    private readonly ContentSet _content;
    private readonly MenuSceneDef _def;
    private readonly CanvasLayer _layer;
    private readonly SubViewportContainer _container;
    private readonly SubViewport _viewport;
    private readonly WorldView _view;
    private readonly PlayerCommand[] _commands = new PlayerCommand[SimConstants.MaxPlayers];
    private Random _rng = new(7);
    private readonly List<(Node3D Node, float Phase)> _floaters = [];
    private World _world;
    private double _accumulator, _time;
    private readonly int _lapTicks;
    private (float X, float Y) _mark; // where a lap starts and ends
    private const int BraceTicks = 10;
    private int _dashAt = -1000;
    private float _dashX, _dashY;
    private double _pace = 1.0, _follow = 4.0; // slow motion through a dodge, and how tightly the camera follows
    private bool _still; // reduced motion: the camera stays at its start
    private int _target = -1, _nextSpawn, _dashReady;
    private Vector3 _focus;

    /// <summary>Builds the backdrop, or returns null (no data file, unknown IDs): the menu then paints its flat background.</summary>
    public static MenuScene? Create(Node parent, ContentSet content, string file)
    {
        try
        {
            if (MenuSceneDef.Load(file) is not { } def) return null;
            string[] missing = def.Missing(content).ToArray();
            if (missing.Length == 0) return new MenuScene(parent, content, def);
            GD.PrintErr($"menu-scene.json: not in this content: {string.Join(", ", missing)}; using the flat background");
        }
        catch (JsonException e) { GD.PrintErr($"menu-scene.json: {e.Message}"); }
        return null;
    }

    private readonly Node _parent;
    private Viewport.Msaa _gameMsaa;
    private double _shown;

    private MenuScene(Node parent, ContentSet content, MenuSceneDef def)
    {
        _parent = parent;
        _content = content;
        _def = def;
        _layer = new CanvasLayer { Layer = 1, Visible = false }; // under every menu and HUD layer
        parent.AddChild(_layer);
        _container = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        _container.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(_container);
        _viewport = new SubViewport
        {
            MeshLodThreshold = 3f, // the hero models are dense: a coarser step looks the same and draws a quarter of the triangles
            OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        _container.AddChild(_viewport);
        var root = new Node3D();
        _viewport.AddChild(root);
        RenderingServer.ViewportSetMeasureRenderTime(_viewport.GetViewportRid(), true);
        _view = new WorldView(root, content, cinematic: true, only: new HashSet<string>([def.Character, .. def.Weapons, .. def.Wave.Enemies.Select(e => e.Id)], StringComparer.Ordinal));
        _view.Feedback.Muted = true;
        _view.Feedback.ShakeSetting = 0f;
        _view.FloorGloss = def.Light.FloorGloss;
        Light(root);
        BuildSet(root);
        _lapTicks = Math.Max(SimConstants.TickRate * 20, (int)(def.Camera.OrbitSeconds * def.TimeScale * SimConstants.TickRate));
        _still = A11y.ReducedMotion;
        _world = NewWorld();
        Skip(def.PrewarmSeconds / Math.Max(0.1f, def.TimeScale));
    }

    public bool Visible => _layer.Visible;

    /// <summary>Between the crowd's arrival and the last call.</summary>
    public bool Fighting => _world.Tick > 5 * SimConstants.TickRate && !LastCall;
    private bool LastCall => _world.Tick >= _lapTicks - _def.Wave.LastCallSeconds * SimConstants.TickRate;

    /// <summary>The camera's angle, one turn per lap. The fight reads it at the whole tick only: the same lap at any frame rate.</summary>
    private double OrbitAt(double tick) => Mathf.DegToRad(_def.Camera.StartDegrees) + (_still ? 0.0 : tick * Math.Tau / _lapTicks);

    /// <summary>Agents' screenshots (<c>--menu-scene-at &lt;s&gt;</c>): jump the fight and the orbit this far ahead.</summary>
    public void Skip(double seconds)
    {
        for (int t = 0; t < seconds * _def.TimeScale * SimConstants.TickRate; t++) Step(quiet: true);
        (float x, float y) = _world.Position(0);
        _focus = new Vector3(x, 0f, -y);
    }

    /// <summary>Presentation warnings (missing hero models), for the self-test.</summary>
    public IReadOnlyList<string> Warnings => _view.Presentation.Warnings;

    public World World => _world;
    /// <summary>Where the character starts and ends a lap.</summary>
    public (float X, float Y) Mark => _mark;

    private double _frameMs, _updateMs; // running averages

    /// <summary>What the scene's last frame took to draw (ms).</summary>
    public double GpuMs => RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport.GetViewportRid());

    /// <summary>What the scene costs right now (agents' screenshot runs print it).</summary>
    public string Cost()
    {
        Rid rid = _viewport.GetViewportRid();
        return FormattableString.Invariant($"menu scene: {_viewport.Size.X}x{_viewport.Size.Y} x{_viewport.Scaling3DScale:0.00} gpu {RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid):0.00} ms, cpu {RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid):0.00} ms, frame {_frameMs:0.0} ms (update {_updateMs:0.00} ms), {_viewport.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame)} tris, {_viewport.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.DrawCallsInFrame)} draws, tick {_world.Tick}, {_world.Enemies.Length} enemies, {_world.Pickups.Length} pickups, {GC.GetTotalMemory(false) / 1048576} MB managed");
    }

    /// <summary>
    /// Builds everything the scene draws before anyone sees it, a step a frame: its own view draws with other settings than
    /// the game's (closer lens, fog, glow), so the game's warm-up doesn't cover it. Then <see cref="Show"/>.
    /// </summary>
    public IEnumerable<string> Prepare()
    {
        FitResolution();
        RenderingServer.EnvironmentGlowSetUseBicubicUpscale(false); // softer steps nobody sees, for a quarter of the glow's cost
        PlaceCamera(1.0);
        foreach (string step in _view.WarmUp()) yield return step;
        // A few moments of the real fight, drawn but not shown, so burning, frozen and dodging looks are ready too.
        for (int i = 0; i < 6; i++)
        {
            for (int t = 0; t < SimConstants.TickRate / 4; t++) Step();
            Draw(0.0, 0.25);
            yield return "fight";
        }
        // A slow GPU starts at a lower resolution instead of showing its first seconds late.
        for (int i = 0; i < 4; i++) yield return "settle";
        while (GpuMs > FrameBudget && Coarser())
            for (int i = 0; i < 4; i++) yield return "settle";
    }

    public void Show()
    {
        if (Visible) return;
        _layer.Visible = true;
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _shown = 0.0;
        // The game's own view is behind this one: don't draw it, and give back its full-size buffers until play.
        Viewport game = _parent.GetViewport();
        _gameMsaa = game.Msaa3D;
        (game.Disable3D, game.Msaa3D, game.Scaling3DScale) = (true, Viewport.Msaa.Disabled, 0.25f);
    }

    /// <summary>The scene as last drawn, without the menu: what the loading screen and the boot splash show.</summary>
    public Image Picture() => _viewport.GetTexture().GetImage();

    /// <summary>Draws without showing (while <see cref="Prepare"/> runs).</summary>
    public void DrawHidden() => _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;

    public void Hide()
    {
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        if (!Visible) return;
        _layer.Visible = false;
        Viewport game = _parent.GetViewport();
        (game.Disable3D, game.Msaa3D, game.Scaling3DScale) = (false, _gameMsaa, 1f);
    }

    /// <summary>0–1: how far the scene has faded in since it was shown (reduced motion keeps the fade: nothing moves).</summary>
    public float Shown => (float)Math.Clamp(_shown / 0.8, 0.0, 1.0);

    private void FitResolution()
    {
        float scale = Math.Clamp(_def.Camera.MaxPixelsHigh / (float)Math.Max(1, _viewport.Size.Y), 0.25f, 1f) * _detail;
        if (Math.Abs(_viewport.Scaling3DScale - scale) < 1e-3f) return;
        _viewport.Scaling3DScale = scale;
        _viewport.Scaling3DMode = scale < 1f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
    }

    private float _detail = 1f;
    private double _late, _gpu;

    /// <summary>The GPU time (ms) the scene may take, leaving room for the menu itself: most of one screen refresh.</summary>
    private static double FrameBudget => 750.0 / (DisplayServer.ScreenGetRefreshRate() is > 30f and var hz ? hz : 60f);

    /// <summary>One step down in resolution; false at the floor.</summary>
    private bool Coarser()
    {
        if (_detail <= _def.Camera.MinScale + 1e-3f) return false;
        _detail = Math.Max(_def.Camera.MinScale, _detail * 0.85f);
        FitResolution();
        return true;
    }

    /// <summary>
    /// Steps the resolution down when frames keep coming late because of the GPU (a handheld on battery). Only down, and at
    /// most once a second: each step rebuilds the buffers. Late frames with a fast GPU (a sleeping display) change nothing.
    /// </summary>
    private void KeepUp(double delta)
    {
        _gpu += (GpuMs - _gpu) * 0.1;
        double due = FrameBudget / 750.0; // seconds
        _late = delta > due * 1.25 && _gpu > FrameBudget ? _late + delta : Math.Max(0.0, _late - delta);
        if (_late < 1.0) return;
        _late = 0.0;
        Coarser();
    }

    public void Update(double delta)
    {
        if (!Visible || _held) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        // A dodge is over in 8 ticks: time slows through it, so it reads, and the camera keeps up.
        int since = _world.Tick - _dashAt;
        bool dodge = since is >= -3 and <= 11;
        _pace += ((dodge ? 0.36 : 1.0) - _pace) * (1.0 - Math.Exp(-delta * (dodge ? 16.0 : 5.0)));
        _follow += ((dodge || since is > 0 and < 40 ? 8.0 : 4.0) - _follow) * (1.0 - Math.Exp(-delta * 6.0));
        _view.Brace = since < 0 ? Mathf.SmoothStep(0f, 1f, 1f + (since + (float)(_accumulator / SimConstants.TickSeconds)) / BraceTicks) : 0f;
        double dt = Math.Min(delta, 0.1) * _def.TimeScale * _pace; // a hitch slows the scene, never skips it
        _time += dt;
        _accumulator += dt;
        while (_accumulator >= SimConstants.TickSeconds)
        {
            Step();
            _accumulator -= SimConstants.TickSeconds;
        }
        _shown += Math.Min(delta, 0.1);
        FitResolution();
        KeepUp(Math.Min(delta, 0.1));
        Draw(delta, dt);
        foreach ((Node3D n, float phase) in _floaters)
        {
            n.Position = n.Position with { Y = 1.05f + 0.08f * MathF.Sin((float)_time * 0.7f + phase) };
            n.Rotation = new Vector3(0.25f, (float)_time * 0.15f + phase, 0.1f);
        }
        _frameMs += (delta * 1000.0 - _frameMs) * 0.05;
        _updateMs += (System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds - _updateMs) * 0.05;
    }

    private void Draw(double delta, double dt)
    {
        PlaceCamera(delta);
        _view.Render(_world, (float)(_accumulator / SimConstants.TickSeconds), (float)dt);
        MoveLights((float)dt);
    }

    // ------------------------------------------------------------------ the fight

    private World NewWorld()
    {
        var w = new World(_content, new WorldSetup
        {
            PlayerCount = 1, PlayerCharacters = [_def.Character], PlayerLoadouts = [_def.Weapons], PlayerItems = [_def.Items],
            Arena = _def.Arena, Seed = 7,
        });
        w.SetGodMode(0, true);
        _mark = w.Position(0);
        _rng = new Random(7); // the same lap every time
        _dashAt = -1000;
        (_nextSpawn, _dashReady) = (SimConstants.TickRate / 2, 0); // a breath before the wave, so nothing fires on the seam
        _target = -1;
        _view.ForgetCreatures();
        return w;
    }

    private void Step(bool quiet = false)
    {
        if (_world.Tick >= _lapTicks) _world = NewWorld();
        Spawn();
        Direct();
        _world.Step(_commands);
        if (!quiet) _view.OnStep(_world);
    }

    /// <summary>Keeps the crowd at its current size: a weighted pick, entering from any side but the camera's.</summary>
    private void Spawn()
    {
        MenuSceneDef.WaveDef wave = _def.Wave;
        if (_world.Tick < _nextSpawn || LastCall || wave.Enemies.Length == 0) return;
        float swell = 0.5f - 0.5f * MathF.Cos(_world.Tick / (float)SimConstants.TickRate * MathF.Tau / MathF.Max(1f, wave.CycleSeconds));
        if (_world.Enemies.Length >= wave.Min + (wave.Max - wave.Min) * swell) return;
        _nextSpawn = _world.Tick + (int)(wave.SpawnEverySeconds * SimConstants.TickRate);

        var open = wave.Enemies.Where(e => Count(e.Id) < e.Max).ToArray();
        float roll = _rng.NextSingle() * open.Sum(e => e.Weight);
        foreach (MenuSceneDef.SpawnDef e in open)
        {
            if ((roll -= e.Weight) > 0f) continue;
            float clear = Mathf.DegToRad(wave.ClearDegrees);
            float a = (float)OrbitAt(_world.Tick) + clear + _rng.NextSingle() * (MathF.Tau - 2f * clear);
            // The camera stands at (sin, cos) of the orbit in Godot's (x, z); the sim's y is −z.
            float x = MathF.Sin(a) * wave.SpawnRadius, y = -MathF.Cos(a) * wave.SpawnRadius;
            _world.SpawnEnemy(e.Id, x, y);
            return;
        }
    }

    private int Count(string id)
    {
        int n = 0;
        foreach (EnemyState e in _world.Enemies) if (_content.EnemyList[e.Def].Id == id) n++;
        return n;
    }

    /// <summary>
    /// The character's "player": wanders near the middle, gives ground to whatever is closest, aims by hand at one enemy
    /// at a time (switching only for a clearly better one, so the arms don't twitch) and dashes out when swamped. Enemies
    /// on the camera's side count as closer than they are, so we mostly see his face, not the back of his head.
    /// </summary>
    private void Direct()
    {
        (float px, float py) = _world.Position(0);
        float s = _world.Tick / (float)SimConstants.TickRate;
        float bestScore = float.MaxValue, best = float.MaxValue, bx = 0f, by = 0f, held = float.MaxValue, hx = 0f, hy = 0f;
        float mx = (1.2f * MathF.Sin(s * 0.23f) - px) * 0.5f, my = (0.9f * MathF.Sin(s * 0.31f + 1f) - py) * 0.5f;
        int near = 0, bestId = -1;
        double orbit = OrbitAt(_world.Tick);
        float cx = (float)Math.Sin(orbit), cy = -(float)Math.Cos(orbit); // toward the camera, in sim axes
        float heldScore = float.MaxValue;
        foreach (EnemyState e in _world.Enemies)
        {
            float dx = e.X - px, dy = e.Y - py, d = MathF.Max(0.05f, MathF.Sqrt(dx * dx + dy * dy));
            float score = d - 3f * (dx * cx + dy * cy) / d;
            if (score < bestScore) (bestScore, best, bx, by, bestId) = (score, d, dx / d, dy / d, e.Id);
            if (e.Id == _target) (heldScore, held, hx, hy) = (score, d, dx / d, dy / d);
            if (d >= 3f) continue;
            float push = (3f - d) / 3f;
            mx -= dx / d * push * 1.4f;
            my -= dy / d * push * 1.4f;
            if (d < 1.6f) near++;
        }
        if (heldScore > bestScore + 1.5f) (_target, held, hx, hy) = (bestId, best, bx, by);
        if (LastCall && _world.Enemies.Length == 0)
        {
            // The floor is clear: back to his mark at a walk, landing on it exactly.
            float tx = _mark.X - px, ty = _mark.Y - py, home = MathF.Sqrt(tx * tx + ty * ty), pace = MathF.Min(0.6f, home * 0.8f + 0.03f), tick = 6f / SimConstants.TickRate;
            pace = MathF.Min(pace, home / tick);
            _commands[0] = home < 1e-3f ? PlayerCommand.None : new PlayerCommand(tx / home * pace, ty / home * pace, 0f, 0f, 0u);
            return;
        }
        if (LastCall && best > 4.5f && px * px + py * py < 9f) (mx, my) = (bx * 0.6f, by * 0.6f); // go after the ones that keep their distance
        // Never far from the middle (the camera circles him inside the walls): past 3 u the way back wins.
        float out2 = MathF.Sqrt(px * px + py * py), pull = MathF.Max(0f, out2 - 3f) * 3f;
        if (pull > 0f) (mx, my) = (mx - px / out2 * pull, my - py / out2 * pull);
        float len = MathF.Sqrt(mx * mx + my * my);
        if (len > 0.8f) (mx, my) = (mx / len * 0.8f, my / len * 0.8f);
        else if (len < 0.12f) mx = my = 0f;
        if (_world.Tick <= _dashAt + SimConstants.TickRate / 8)
        {
            // A dodge: coil for a moment, then go (the sim's dash follows the stick, so it points there all the way).
            bool go = _world.Tick >= _dashAt;
            _commands[0] = new PlayerCommand(_dashX * (go ? 1f : 0.12f), _dashY * (go ? 1f : 0.12f), 0f, 0f, go ? (uint)CommandButtons.Dash : 0u);
            return;
        }
        if (near >= 3 && !LastCall && _world.Tick >= _dashReady && len > 0.3f && MathF.Sqrt(MathF.Pow(px + mx / len * 4f, 2f) + MathF.Pow(py + my / len * 4f, 2f)) < 4.2f)
        {
            float l = MathF.Sqrt(mx * mx + my * my);
            (_dashAt, _dashX, _dashY) = (_world.Tick + BraceTicks, mx / l, my / l);
            _dashReady = _world.Tick + 5 * SimConstants.TickRate;
        }
        float start = Math.Min(1f, _world.Tick / (1.5f * SimConstants.TickRate)); // sets off gently, from standing on his mark
        (mx, my) = (mx * start, my * start);
        bool aim = held < 9f;
        _commands[0] = new PlayerCommand(mx, my, aim ? hx : 0f, aim ? hy : 0f, 0u);
    }

    // ------------------------------------------------------------------ the camera

    private void PlaceCamera(double delta)
    {
        MenuSceneDef.CameraDef c = _def.Camera;
        _still = A11y.ReducedMotion;
        double orbit = OrbitAt(_world.Tick + _accumulator / SimConstants.TickSeconds);
        (float x, float y) = _world.Position(0);
        _focus = _focus.Lerp(new Vector3(x, 0f, -y), 1f - MathF.Exp(-(float)(delta * _follow))); // a soft follow
        var from = new Vector3((float)Math.Sin(orbit), 0f, (float)Math.Cos(orbit));
        float half = c.Distance * MathF.Tan(Mathf.DegToRad(c.Fov) / 2f) * 16f / 9f; // of a 16:9 frame whatever the window: the still picture crops the same way
        Camera3D cam = _view.Camera;
        cam.Projection = Camera3D.ProjectionType.Perspective;
        cam.Fov = c.Fov;
        cam.HOffset = -c.ShiftRight * half;
        cam.LookAtFromPosition(_focus + from * c.Distance + new Vector3(0f, c.Height, 0f), _focus + new Vector3(0f, c.LookHeight, 0f), Vector3.Up);
    }

    // ------------------------------------------------------------------ light and set

    private void Light(Node3D root)
    {
        Godot.Environment env = _view.Environment;
        env.BackgroundColor = new Color("#0B1114");
        env.AmbientLightColor = new Color("#9FC4CC");
        env.AmbientLightEnergy = _def.Light.Ambient;
        env.TonemapMode = Godot.Environment.ToneMapper.Filmic;
        // No SSAO: 3 ms on the integrated GPU for a difference nobody sees in this flat style.
        env.FogEnabled = true;
        env.FogLightColor = new Color("#12252A");
        env.FogDensity = 0.035f;
        env.FogSkyAffect = 0f;
        env.GlowEnabled = true;
        env.GlowIntensity = 0.4f;
        env.GlowBloom = 0.02f;
        env.GlowHdrThreshold = 1.15f;
        _view.Sun.LightColor = new Color(_def.Light.KeyColor); // warm key against the cool room
        _view.Sun.LightEnergy = _def.Light.Key;
        _view.Sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal; // one small room: one shadow map, not four
        _view.Sun.DirectionalShadowMaxDistance = 18f;
        _view.Sun.ShadowBlur = 1.5f;
        MenuSceneDef.LightDef l = _def.Light;
        root.AddChild(_rim = new DirectionalLight3D { LightColor = new Color(l.RimColor), LightEnergy = l.Rim, LightSpecular = 0.6f, LightCullMask = ~WorldView.FloorLayer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
        root.AddChild(_fire = new OmniLight3D { LightColor = new Color(l.FireColor), LightEnergy = 0f, OmniRange = 5.5f, OmniAttenuation = 1.1f, Visible = false });
        root.AddChild(_shot = new OmniLight3D { LightColor = new Color(l.ShotColor), LightEnergy = 0f, OmniRange = 3.5f, OmniAttenuation = 1.6f, Visible = false });
    }

    private DirectionalLight3D _rim = null!;
    private OmniLight3D _fire = null!, _shot = null!;
    private float _fireLevel;
    private double _shotAt = -10.0;

    /// <summary>The rim stays behind whatever the camera looks at; the fire and shot lights follow the fight.</summary>
    private void MoveLights(float dt)
    {
        MenuSceneDef.LightDef l = _def.Light;
        double orbit = OrbitAt(_world.Tick + _accumulator / SimConstants.TickSeconds);
        _rim.Rotation = new Vector3(Mathf.DegToRad(-28f), (float)orbit + MathF.PI + Mathf.DegToRad(l.RimSide), 0f); // shines from behind him toward the lens

        // Among the burning enemies, weighted by how hard each burns; eased, so it drifts between them and never pops.
        float sum = 0f;
        Vector3 at = Vector3.Zero;
        foreach (EnemyState e in _world.Enemies)
        {
            float burn = _view.Burning(e);
            if (burn <= 0f) continue;
            float near = burn / (1f + new Vector2(e.X - _focus.X, -e.Y - _focus.Z).LengthSquared() * 0.15f);
            sum += near;
            at += new Vector3(e.X, 0f, -e.Y) * near;
        }
        float ease = 1f - MathF.Exp(-dt * 3f);
        if (sum > 0f)
        {
            Vector3 to = at / sum + new Vector3(0f, 0.7f, 0f);
            _fire.Position = _fireLevel < 0.02f ? to : _fire.Position.Lerp(to, ease);
        }
        _fireLevel += (Math.Clamp(sum, 0f, 1.5f) - _fireLevel) * ease;
        float waver = A11y.ReducedMotion || A11y.FlashReduction ? 1f : 1f + 0.05f * MathF.Sin((float)_time * 5.3f) + 0.04f * MathF.Sin((float)_time * 8.9f + 1f);
        _fire.LightEnergy = l.Fire * _fireLevel * waver;
        _fire.Visible = _fire.LightEnergy > 0.01f;

        const float life = 0.3f, gap = 0.36f; // a pulse has faded before the next may start: under 3 a second
        if (l.Shot > 0f && !A11y.FlashReduction && _view.LastShot is { } shot && _time - _shotAt >= gap && shot.Age < 0.05)
        {
            _shotAt = _time;
            _shot.Position = shot.At + new Vector3(0f, 0.15f, 0f);
            A11y.Flash("menu-shot-light", 0.2f, 0.25f, 1f / gap);
        }
        float left = 1f - (float)((_time - _shotAt) / life);
        _shot.LightEnergy = left > 0f ? l.Shot * left * left : 0f;
        _shot.Visible = left > 0f;
    }

    private void BuildSet(Node3D root)
    {
        MenuSceneDef.SetDef set = _def.Set;
        ArenaDef arena = _content.Arena(_def.Arena);
        float hw = arena.Width / 2f + 1f, hd = arena.Depth / 2f + 1f, h = set.WallHeight;
        StandardMaterial3D Flat(string hex) => new()
        {
            AlbedoColor = new Color(hex), Roughness = 1f, DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        };
        StandardMaterial3D Glow(string hex, float energy) => new()
        {
            AlbedoColor = new Color(hex), EmissionEnabled = true, Emission = new Color(hex), EmissionEnergyMultiplier = energy,
        };
        StandardMaterial3D wall = Flat(set.WallColor), rib = Flat("#39444A"), dark = Flat("#1B2226"), light = Glow(set.LightColor, 1.6f);
        void Box(Vector3 size, Vector3 at, Material m) =>
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        ShaderMaterial Wash(float strength)
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/light_wash.gdshader") };
            m.SetShaderParameter("tint", new Color(set.LightColor));
            m.SetShaderParameter("strength", strength);
            return m;
        }
        ShaderMaterial washWall = Wash(_def.Light.WallWash);
        var washQuad = new QuadMesh { Size = Vector2.One };

        // Floor beyond the play area, then four walls with ribs every 4 m and a light strip between them.
        Box(new Vector3(hw * 2f + 8f, 0.1f, hd * 2f + 8f), new Vector3(0f, -0.08f, 0f), dark);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            float sign = side % 2 == 0 ? 1f : -1f, half = alongX ? hw : hd, off = (alongX ? hd : hw) + 0.3f;
            Vector3 At(float along, float y, float inset) => alongX ? new Vector3(along, y, sign * (off - inset)) : new Vector3(sign * (off - inset), y, along);
            Vector3 Size(float along, float y, float depth) => alongX ? new Vector3(along, y, depth) : new Vector3(depth, y, along);
            Box(Size(half * 2f + 1f, h, 0.4f), At(0f, h / 2f, 0f), wall);
            Box(Size(half * 2f + 1f, 0.5f, 0.7f), At(0f, h - 0.25f, 0.1f), dark);
            int n = Math.Max(1, (int)MathF.Round(half * 2f / 4f));
            for (int i = 0; i <= n; i++)
            {
                float along = -half + i * half * 2f / n;
                Box(Size(0.5f, h, 0.35f), At(along, h / 2f, 0.3f), rib);
                if (i >= n) continue;
                float width = half * 2f / n;
                Box(Size(width - 1.4f, 0.12f, 0.08f), At(along + half / n, h - 1.3f, 0.24f), light);
                if (_def.Light.WallWash <= 0f) continue;
                // Its light down the wall.
                root.AddChild(new MeshInstance3D
                {
                    Mesh = washQuad, MaterialOverride = washWall, Position = At(along + half / n, (h - 1.3f) / 2f, 0.23f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Basis = new Basis(Vector3.Up, alongX ? (sign > 0f ? MathF.PI : 0f) : -sign * MathF.PI / 2f) * Basis.FromScale(new Vector3(width - 0.5f, h - 1.3f, 1f)),
                });
            }
        }
        foreach (MenuSceneDef.TankDef t in set.Tanks) Tank(root, t, set, dark, rib, Glow(set.TankColor, 1.4f));
    }

    private void Tank(Node3D root, MenuSceneDef.TankDef t, MenuSceneDef.SetDef set, Material dark, Material rib, Material glow)
    {
        var at = new Node3D { Position = new Vector3(t.X, 0f, -t.Y) };
        root.AddChild(at);
        void Cylinder(float r, float height, float y, Material m) => at.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = height, RadialSegments = 40, Rings = 1 },
            MaterialOverride = m, Position = new Vector3(0f, y, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        Cylinder(0.95f, 0.3f, 0.15f, dark);
        Cylinder(0.82f, 0.08f, 0.34f, glow);
        Cylinder(0.95f, 0.35f, 2.65f, dark);
        Cylinder(0.82f, 0.08f, 2.44f, glow);
        Cylinder(0.35f, 2.9f, 4.25f, rib); // the feed pipe up into the dark
        if (t.Specimen != null && _view.Presentation.MeshFor(t.Specimen) is Mesh mesh && _view.Presentation.Entry(t.Specimen) is { } entry)
        {
            // A dim silhouette in the fluid, drifting. Sized to the glass, whatever the enemy.
            Aabb box = mesh.GetAabb();
            float scale = 1.15f / MathF.Max(box.Size.Y, MathF.Max(box.Size.X, box.Size.Z));
            var turn = new Node3D { Position = new Vector3(0f, 1.05f, 0f) };
            at.AddChild(turn);
            turn.AddChild(new MeshInstance3D
            {
                Mesh = mesh, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(set.TankColor).Darkened(0.93f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                Scale = new Vector3(scale, scale, scale), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            _floaters.Add((turn, t.X * 1.7f + t.Y));
        }
        var glass = new StandardMaterial3D
        {
            AlbedoColor = new Color(set.TankColor) with { A = 0.26f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true, Emission = new Color(set.TankColor), EmissionEnergyMultiplier = 0.45f, Roughness = 0.1f,
            RimEnabled = true, Rim = 1f, RimTint = 0.3f,
        };
        Cylinder(0.78f, 2.06f, 1.4f, glass);
        // Its glow on the floor: a painted one. Twelve real lights cost a slow GPU an eighth of the frame.
        var pool = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/soft_disc.gdshader") };
        pool.SetShaderParameter("tint", new Color(set.TankColor) with { A = 0.16f });
        pool.SetShaderParameter("feather", 1f);
        at.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(6f, 6f) }, MaterialOverride = pool, Position = new Vector3(0f, 0.012f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
