using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Evolve.Core.Telemetry;

/// <summary>One run's numbers (<see cref="RunTelemetry"/>), saved as <c>run-NN.telemetry.json</c> next to its replay.</summary>
public sealed record TelemetryReport
{
    public const int CurrentFormat = 1;
    public int Format { get; init; } = CurrentFormat;
    public string? Note { get; init; }
    public ulong Seed { get; init; }
    public int Players { get; init; }
    public string? Run { get; init; }
    public string? Difficulty { get; init; }
    public string ContentFingerprint { get; init; } = "";
    /// <summary>Live tuning at the end of the run (<c>tune</c> knobs); start-of-run content patches are in the session log.</summary>
    public Dictionary<string, float> Tuning { get; init; } = [];
    public int Ticks { get; init; }
    public float Seconds { get; init; }
    /// <summary>won · lost · running (abandoned or still going) · scene (a single-wave scene).</summary>
    public string Outcome { get; init; } = "";
    public int WavesReached { get; init; }
    public int WaveCount { get; init; }
    public List<WaveStats> Waves { get; init; } = [];
    public List<PlayerStats> PlayerStats { get; init; } = [];
    public List<EnemyStats> Enemies { get; init; } = [];
    public List<TimelineEntry> Timeline { get; init; } = [];
    public List<BreakEntry> Breaks { get; init; } = [];

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = null,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static TelemetryReport? FromJson(string json) => JsonSerializer.Deserialize<TelemetryReport>(json, Json);

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, ToJson());
    }

    /// <summary>The report, or null when the file is missing or unreadable (torn by a crash mid-write).</summary>
    public static TelemetryReport? Load(string path)
    {
        if (!File.Exists(path)) return null;
        try { return FromJson(File.ReadAllText(path)); }
        catch (JsonException) { return null; }
    }
}

/// <summary>One fight: how long, how it ended, and how each player came out of it.</summary>
public sealed record WaveStats(int Index, string Id, string Type, string Result, int StartTick, int Ticks, float Seconds, int Kills, int Spawned,
                               int PeakAlive, float AvgAlive, int HealPickups, List<WavePlayerStats> Players);

public sealed record WavePlayerStats(int Slot, float DamageDealt, float DamageTaken, float HpStart, float HpEnd, float MaxHp, float MinHpShare,
                                     int Downs, int CloseCalls, int Kills, BuildSnapshot Build);

/// <summary>Weapons as <c>id@tier</c>, items and mutations, when a wave ended.</summary>
public sealed record BuildSnapshot(List<string> Weapons, List<string> Items, List<string> Mutations);

public sealed record PlayerStats
{
    public int Slot { get; init; }
    public string? Character { get; init; }
    public int Level { get; init; }
    public int Earned { get; init; }
    public int Spent { get; init; }
    public float DamageDealt { get; init; }
    /// <summary>hand · fallback · auto · status · reaction.</summary>
    public Dictionary<string, float> DamageByMode { get; init; } = [];
    /// <summary>Damage per second while up in waves.</summary>
    public float Dps { get; init; }
    public int Kills { get; init; }
    public float DamageTaken { get; init; }
    public int HitsTaken { get; init; }
    public int Dodged { get; init; }
    public Dictionary<string, float> TakenBy { get; init; } = [];
    public int Downs { get; init; }
    /// <summary>Times back up mid-wave (second wind, marker revive).</summary>
    public int Revived { get; init; }
    public Dictionary<string, int> DownedBy { get; init; } = [];
    public int CloseCalls { get; init; }
    public float SecondsInDanger { get; init; }
    public float Healed { get; init; }
    public int Dashes { get; init; }
    public int LevelUps { get; init; }
    public int CurrencyPicked { get; init; }
    public float DistanceMoved { get; init; }
    /// <summary>Average distance to the nearest up teammate while fighting (−1 solo).</summary>
    public float AvgTeammateDistance { get; init; }
    /// <summary>Share of fighting time in each aim state (fallback · aiming · grace · focus).</summary>
    public Dictionary<string, float> AimShare { get; init; } = [];
    public Dictionary<string, int> Reactions { get; init; } = [];
    public List<WeaponStats> Weapons { get; init; } = [];
    public BuildSnapshot Build { get; init; } = new([], [], []);
}

public sealed record WeaponStats(string Id, string Mode, float Damage, float Share, int Shots, int Hits, int Kills, Dictionary<string, float> ByMode);

public sealed record EnemyStats(string Id, string Display, int Spawned, int Kills, int Elites, float DamageToPlayers, float DamageTaken, float AvgLifeSeconds);

/// <summary>Something that mattered, at a tick: wave-start / wave-end / down / close-call / level / fuse / boss / console / note / mark …</summary>
public sealed record TimelineEntry(int Tick, string Kind, int Slot, string Text, int Wave);

/// <summary>A break action that went through.</summary>
public sealed record BreakEntry(int Tick, int Wave, int Slot, string Action, string What);
