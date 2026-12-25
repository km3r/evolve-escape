using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Evolve.Ui.Kit;

/// <summary>
/// The launch-size stress fixture (N1 Issue 21; <c>game/fixtures/ui-stress/stress.json</c>): about 30 weapons in four
/// families, 15+ stats and 8 strains with long, launch-like names, so N2's break layout is built against the size the game
/// will have rather than today's slice. Dummy data, not content.
/// </summary>
public sealed class StressFixture
{
    public sealed record Weapon(string Name, string Short, string Family, string Mode, int Tier, string? Element);
    public sealed record Stat(string Name, string Format, double Before, double After, bool LowerIsBetter)
    {
        public string Show(double v) => Format switch
        {
            "%" => (v * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%",
            "/s" => v.ToString("0.##", CultureInfo.InvariantCulture) + "/s",
            "s" => v.ToString("0.##", CultureInfo.InvariantCulture) + " s",
            _ => v.ToString("0.##", CultureInfo.InvariantCulture),
        };

        public int Sign => StatDeltaText.Sign(Before, After, LowerIsBetter);
    }
    public sealed record Strain(string Name, string Color, string Glyph, int Count, bool Set);

    public required string[] Players { get; init; }
    public required List<Weapon> Weapons { get; init; }
    public required List<Stat> Stats { get; init; }
    public required List<Strain> Strains { get; init; }

    /// <summary><c>fixtures/ui-stress/stress.json</c> under the game folder (the parent of the content root).</summary>
    public static string DefaultPath(string contentRoot) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar, '/'))!, "fixtures", "ui-stress", "stress.json");

    public static StressFixture Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement r = doc.RootElement;
        var weapons = new List<Weapon>();
        foreach (JsonElement w in r.GetProperty("weapons").EnumerateArray())
            weapons.Add(new Weapon(w.GetProperty("name").GetString()!, w.GetProperty("short").GetString()!, w.GetProperty("family").GetString()!,
                w.GetProperty("mode").GetString()!, w.GetProperty("tier").GetInt32(), w.TryGetProperty("element", out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null));
        var stats = new List<Stat>();
        foreach (JsonElement s in r.GetProperty("stats").EnumerateArray())
            stats.Add(new Stat(s.GetProperty("name").GetString()!, s.GetProperty("format").GetString()!, s.GetProperty("before").GetDouble(),
                s.GetProperty("after").GetDouble(), s.GetProperty("lowerIsBetter").GetBoolean()));
        var strains = new List<Strain>();
        foreach (JsonElement s in r.GetProperty("strains").EnumerateArray())
            strains.Add(new Strain(s.GetProperty("name").GetString()!, s.GetProperty("color").GetString()!, s.GetProperty("glyph").GetString()!,
                s.GetProperty("count").GetInt32(), s.GetProperty("set").GetBoolean()));
        var players = new List<string>();
        foreach (JsonElement p in r.GetProperty("players").EnumerateArray()) players.Add(p.GetString()!);
        return new StressFixture { Players = [.. players], Weapons = weapons, Stats = stats, Strains = strains };
    }
}
