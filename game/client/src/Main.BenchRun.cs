using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Bots;
using Evolve.Core.Scenes;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Bench scenes from the real game (M6 step 7; <c>--bench --bench-run &lt;scene&gt;</c>): a real Biome 1 run with four bots,
/// god mode (so the scene holds), a late-game build on every slot (4 weapons, 4 implants, serums, items) and the console
/// lines that jump to the scene. Unlike the crowd bench this renders the HUD, the break screen, arenas, doors, gas,
/// bosses and the stage dirt. The sim is the real one; only the bench top-up (<c>fill</c>) adds crawlers so the wave
/// sits at the 4P enemy cap.
/// </summary>
public partial class Main
{
    private int _benchFill;
    private string _benchRunScene = "";
    private (int Wave, string Phase)? _benchPhase;

    /// <summary>
    /// scene → (console lines after the build, crawlers topped up to, light). Slots are the Biome 1 run slots, 1-based.
    /// Light scenes skip the late-game build (the boss fights: a full build kills a boss inside the recording window).
    /// </summary>
    private static readonly Dictionary<string, (string[] Lines, int Fill, bool Light)> BenchScenes = new()
    {
        ["w3-survive"] = (["run goto 3"], 240, false), // late-game build at the 4P enemy cap (Survive, the default branch)
        ["w5-hold"] = (["run goto 5"], 240, false), // late Biome 1: the Hold wave at the cap
        ["warden"] = (["run goto 4"], 0, true),
        ["escape"] = (["run goto 6"], 0, false), // Freight Dock: gas steps and bulkhead doors
        ["lockdown-ai"] = (["run goto 7"], 0, true),
        ["break"] = (["run goto 6", "wave win"], 0, false), // the break's PICKS tab (11 picks waiting each)
        ["break-shop"] = (["run goto 6", "wave win"], 0, false), // every panel on its SHOP tab
        ["break-loadout"] = (["run goto 6", "wave win"], 0, false), // every panel on its LOADOUT tab
    };

    public static IEnumerable<string> BenchSceneNames => BenchScenes.Keys;

    private static readonly string[][] BenchBuilds =
    [
        ["weapon/tesla-coil", "weapon/rot-grinder", "weapon/coilgun", "weapon/incinerator"],
        ["weapon/tesla-coil", "weapon/bone-saw", "weapon/railgun", "weapon/acid-sprayer"],
        ["weapon/auto-shotgun", "weapon/attack-drone", "weapon/cryo-grenade", "weapon/napalm-lance"],
        ["weapon/spore-pod", "weapon/gunship-drone", "weapon/coilgun-arc", "weapon/shatter-baton"],
    ];

    private static readonly string[][] BenchImplants =
    [
        ["spotter-lens", "discharge-coil", "hydra-gland", "frost-treads"],
        ["targeting-eye", "reactive-plating", "cryo-lattice-implant", "spring-tendons"],
        ["synapse-relay", "shard-spine", "stim-injectors", "frost-treads"],
        ["taunt-gland", "discharge-coil", "hydra-gland", "spring-tendons"],
    ];

    private static readonly string[] BenchSerums = ["overclock-serum", "galvanic-serum", "ionized-serum", "adrenal-serum", "hypertrophy-serum", "coolant-serum", "focus-serum", "reflex-serum"];
    private static readonly string[] BenchItems = ["power-cell", "riot-vest", "surgical-steel", "ricochet-rounds", "targeting-chip"];

    /// <summary>Starts the named scene: a 4P Biome 1 run with the late-game builds, then the scene's own lines.</summary>
    private void StartBenchRun(string scene)
    {
        if (!BenchScenes.TryGetValue(scene, out var def))
        {
            GD.PrintErr($"unknown --bench-run scene '{scene}' (one of: {string.Join(", ", BenchScenes.Keys)})");
            GetTree().Quit(2);
            return;
        }
        _benchRunScene = scene;
        _benchFill = def.Fill;
        bool light = def.Light;
        _runId = "run/biome-1";
        _characters = ["character/bulwark", "character/baseline", "character/overclocked", "character/cryo-failure"];
        var lines = new List<string> { "god all on" };
        for (int p = 1; p <= 4 && !light; p++)
        {
            foreach (string w in BenchBuilds[p - 1]) lines.Add($"give weapon {w} {p}");
            foreach (string m in BenchImplants[p - 1]) lines.Add($"give mutation mutation/{m} {p}");
            foreach (string m in BenchSerums) lines.Add($"give mutation mutation/{m} {p}");
            foreach (string i in BenchItems) lines.Add($"give item item/{i} {p}");
            lines.Add($"give currency 900 {p}");
            lines.Add($"give xp 900 {p}");
        }
        lines.AddRange(def.Lines);
        _consoleLines = lines.ToArray();
        string tab = scene switch { "break-shop" => "RB", "break-loadout" => "RB RB", _ => "" }; // scripted tab presses, once the break opens
        if (tab != "") _uiKeys = Enumerable.Range(1, 4).Select(p => $"{p}:{tab}").ToArray();
        StartRun(4, Mode.Demo);
    }

    /// <summary>One tick of a bench run: bots in every slot, and the wave topped up to the 4P cap.</summary>
    private void BenchRunStep(World w)
    {
        if (!w.InBreak) BotInput.Fill(w, _commands);
        else Array.Clear(_commands);
        if (_benchFill > 0 && !w.InBreak && w.Run?.Phase == Evolve.Core.Simulation.RunPhase.Wave) CrowdScene.TopUp(w, enemies: _benchFill, projectiles: 0);
        var phase = w.Run is { } r ? (r.WaveIndex, r.Phase.ToString()) : (-1, "none");
        if (_benchPhase != phase)
        {
            _benchPhase = phase;
            GD.Print($"BENCH-PHASE {_benchRunScene}: wave index {phase.Item1} phase {phase.Item2} at tick {w.Tick}");
        }
    }

    // ---- Overdraw (style guide §16 bar: no region over 8 layers in more than 10% of frames) ----

    private bool _benchOverdraw;
    private int _overdrawState; // 0 idle, 1 overdraw view requested (captured next frame)
    private double _overdrawNext = double.MaxValue;
    private readonly List<int[]> _overdrawHist = [];

    /// <summary>Samples the overdraw debug view every 2 s while recording: 3D only (2D is switched off for the capture frame).</summary>
    private void BenchOverdrawFrame()
    {
        if (!_benchOverdraw || _bench == null) return;
        Viewport vp = GetViewport();
        if (_overdrawState == 1)
        {
            Image img = vp.GetTexture().GetImage();
            vp.DebugDraw = Viewport.DebugDrawEnum.Disabled;
            RenderingServer.ViewportSetDisable2D(_viewportRid, false);
            _overdrawState = 0;
            var hist = new int[256];
            byte[] data = img.GetData();
            int bpp = img.GetFormat() == Image.Format.Rgba8 ? 4 : 3;
            for (int i = 0; i + 2 < data.Length; i += bpp) hist[data[i]]++;
            _overdrawHist.Add(hist);
            if (_overdrawHist.Count == 1) img.SavePng(System.IO.Path.ChangeExtension(_benchOut, null) + "-" + _benchLabel + "-overdraw.png");
            return;
        }
        if (!_bench.Recording) return;
        if (_overdrawNext == double.MaxValue) _overdrawNext = _bench.Elapsed;
        if (_bench.Elapsed < _overdrawNext) return;
        _overdrawNext = _bench.Elapsed + 2.0;
        vp.DebugDraw = Viewport.DebugDrawEnum.Overdraw;
        RenderingServer.ViewportSetDisable2D(_viewportRid, true);
        _overdrawState = 1;
    }

    /// <summary>
    /// Godot's overdraw view adds ~0.0395 (linear) per layer, shown through sRGB, so a layer count n reads as
    /// srgb(0.0395 n) in the red channel (checked on a Hold frame: 56, 80, 97, 111, 123, ... for 1, 2, 3, 4, 5 layers; 255 = 25+).
    /// Pixels over <see cref="OverdrawLayersBar"/> layers are counted per sample. Pixels between two levels (edges) round to the nearest.
    /// </summary>
    private const int OverdrawLayersBar = 8;

    private static int LayersOf(int v)
    {
        double c = v / 255.0, linear = c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return (int)Math.Round(linear / 0.0395);
    }

    private string OverdrawSummary()
    {
        if (_overdrawHist.Count == 0) return "OVERDRAW no samples";
        var deep = new List<double>();
        var mean = new List<double>();
        int maxLayers = 0;
        foreach (int[] h in _overdrawHist)
        {
            long total = h.Sum(), over = 0, drawn = 0, layerSum = 0;
            for (int v = 1; v < 256; v++)
            {
                int n = LayersOf(v);
                drawn += h[v];
                layerSum += (long)n * h[v];
                if (n > OverdrawLayersBar) over += h[v];
                if (h[v] > 0) maxLayers = Math.Max(maxLayers, n);
            }
            deep.Add(100.0 * over / total);
            mean.Add(drawn > 0 ? (double)layerSum / drawn : 0);
        }
        deep.Sort();
        string F(double d) => d.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        return $"OVERDRAW {_benchLabel}: {_overdrawHist.Count} samples; pixels over {OverdrawLayersBar} layers: mean {F(deep.Average())}% max {F(deep[^1])}%; " +
               $"mean layers on drawn pixels {F(mean.Average())}; deepest pixel {(maxLayers >= 25 ? "25+" : maxLayers.ToString())} layers";
    }
}
