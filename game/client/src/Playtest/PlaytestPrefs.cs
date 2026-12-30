using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Evolve.Client.Playtest;

/// <summary>
/// Playtest preferences (SCENARIOS › TUNING; docs/tech/playtest-tools.md), kept apart from the player's profile so test
/// builds never write test settings into it: start-of-run knob values, when the pulse survey runs, and whose turn each
/// blind A/B scenario is on. <c>user://playtest/prefs.json</c>.
/// </summary>
public sealed class PlaytestPrefs
{
    /// <summary>Knob ID → value (only knobs away from their default).</summary>
    public Dictionary<string, double> Knobs { get; set; } = new(StringComparer.Ordinal);
    /// <summary><c>always</c> (every run), <c>scenarios</c> (playtest scenarios only) or <c>off</c>.</summary>
    public string Pulse { get; set; } = PulseAlways;
    /// <summary>Blind A/B: the next variant index per scenario ID (each launch takes the next, so a tester sees both).</summary>
    public Dictionary<string, int> NextVariant { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    public static string PathFor(string? overrideDir = null) => System.IO.Path.Combine(overrideDir ?? ContentPaths.UserDir("playtest"), "prefs.json");

    public static PlaytestPrefs Load(string path)
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<PlaytestPrefs>(File.ReadAllText(path), Json) ?? new() : new(); }
        catch (Exception e) when (e is JsonException or IOException)
        {
            GD.PrintErr($"playtest prefs: {e.Message} (using defaults)");
            return new();
        }
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
        }
        catch (IOException e) { GD.PrintErr($"playtest prefs not saved: {e.Message}"); }
    }

    public const string PulseAlways = "always", PulseScenarios = "scenarios", PulseOff = "off";
    public static readonly string[] PulseModes = [PulseAlways, PulseScenarios, PulseOff];
}
