using System;
using System.Globalization;

namespace EvolveGodot;

/// <summary>
/// User arguments, passed after "--" on the Godot command line. Examples:
///   godot --path spike/godot                                     play (press A / Enter to join)
///   godot --path spike/godot -- --demo                           bots play a wave scenario
///   godot --path spike/godot -- --bench --enemies 300 --projectiles 2000 --seconds 30 --out results.md
///   godot --headless --path spike/godot -- --selftest            exit code 0 = pass
/// Engine options like --resolution 1280x800 and --gpu-index 1 go before "--".
/// </summary>
public sealed class Args
{
    public string Mode = "play";
    public int Enemies = 300;
    public int Projectiles = 2000;
    public double Seconds = 30;
    public double Warmup = 5;
    public string? Out;
    public string Label = "run";
    public bool Shadows = true;
    public string? Screenshot;
    public double ScreenshotAt = 4;

    public static Args Parse(string[] argv)
    {
        var a = new Args();
        for (int i = 0; i < argv.Length; i++)
        {
            string k = argv[i];
            string Next() => i + 1 < argv.Length ? argv[++i] : throw new ArgumentException("missing value for " + k);
            switch (k)
            {
                case "--bench": a.Mode = "bench"; break;
                case "--demo": a.Mode = "demo"; break;
                case "--selftest": a.Mode = "selftest"; break;
                case "--enemies": a.Enemies = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                case "--projectiles": a.Projectiles = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                case "--seconds": a.Seconds = double.Parse(Next(), CultureInfo.InvariantCulture); break;
                case "--warmup": a.Warmup = double.Parse(Next(), CultureInfo.InvariantCulture); break;
                case "--out": a.Out = Next(); break;
                case "--label": a.Label = Next(); break;
                case "--shadows": a.Shadows = Next() != "off"; break;
                case "--screenshot": a.Screenshot = Next(); break;
                case "--screenshot-at": a.ScreenshotAt = double.Parse(Next(), CultureInfo.InvariantCulture); break;
                default: throw new ArgumentException("unknown argument " + k);
            }
        }
        return a;
    }
}
