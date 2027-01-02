using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Evolve.Core.Content;

namespace Evolve.Core.Profile;

/// <summary>
/// The player profile (PRD module 8; v2 in M4 Issue 3, fields in meta-unlocks.md §4). It stores content <b>IDs only</b>,
/// so content can be added or removed without breaking saves (ADR-0003 §7). IDs the installed content doesn't have are
/// kept <b>dormant</b> and written back (Q-102): reinstalling an add-on restores its unlocks.
/// </summary>
public sealed record ProfileData
{
    public const int CurrentVersion = 2;

    public int Version { get; init; } = CurrentVersion;
    /// <summary>The build that last saved this file (<see cref="ProfileStore.Save"/> writes it); null in saves from 0.1.1 and older.</summary>
    public string? Build { get; init; }
    /// <summary>Content unlocked by research or a challenge, by ID (content that starts unlocked is never stored).</summary>
    public string[] Unlocks { get; init; } = [];
    /// <summary>Fusion recipes the player has discovered, by ID.</summary>
    public string[] DiscoveredRecipes { get; init; } = [];
    /// <summary>Wave types this profile has played (the wave intro's first-time "how to" line, ui-ux §11.1).</summary>
    public string[] SeenWaveTypes { get; init; } = [];
    /// <summary>Contextual hints this profile has shown (Q-168 (b): once per profile; N1 Issue 24 H1), by hint ID.</summary>
    public string[] SeenHints { get; init; } = [];
    /// <summary>Biomes, enemies and bosses this profile has met, by ID (the codex, ui-ux §25). Old saves have none: <see cref="Codex.View"/> fills in what they prove.</summary>
    public string[] Met { get; init; } = [];
    /// <summary>Research data to spend (never negative).</summary>
    public int ResearchData { get; init; }
    /// <summary>Research earned over the profile's life (v1 → v2 sets it to the v1 balance).</summary>
    public int ResearchEarnedTotal { get; init; }
    /// <summary>Challenge state by challenge ID; <c>progress</c> belongs to the challenge's plug-in.</summary>
    public Dictionary<string, ChallengeRecord> Challenges { get; init; } = new(StringComparer.Ordinal);
    /// <summary>Unlocked but not yet seen (the "new" badge in select and the Lab).</summary>
    public string[] NewUnlocks { get; init; } = [];
    /// <summary>The last runs, oldest first, capped (meta.json <c>runHistoryMax</c>).</summary>
    public RunSummary[] RunHistory { get; init; } = [];
    public int RunsEnded { get; init; }
    public int RunsCleared { get; init; }
    /// <summary>Steps of the ladder this profile has beaten, by difficulty ID (Q-230; <see cref="LadderRules"/>).</summary>
    public string[] StepsBeaten { get; init; } = [];
    /// <summary>The highest step each character has won, character ID to difficulty ID (user 2026-12-30). Read it with <see cref="LadderRules.BestOf"/>.</summary>
    public Dictionary<string, string> CharacterBest { get; init; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Settings { get; init; } = new();
}

public sealed record ChallengeRecord
{
    public bool Completed { get; init; }
    /// <summary>The date it was completed (yyyy-MM-dd), or null.</summary>
    public string? CompletedOn { get; init; }
    /// <summary>The plug-in's own progress state (opaque to the profile).</summary>
    public JsonObject? Progress { get; init; }
}

/// <summary>One ended run, for the history (balance: runs to unlock).</summary>
public sealed record RunSummary
{
    public string Date { get; init; } = "";
    public int SimVersion { get; init; }
    /// <summary>The build that played it; null for runs from 0.1.1 and older (show it with <see cref="BuildLabel.Of"/>).</summary>
    public string? Build { get; init; }
    public string Difficulty { get; init; } = "";
    public int PlayerCount { get; init; }
    public string?[] Characters { get; init; } = [];
    /// <summary><c>cleared</c>, <c>survived</c>, <c>lost</c> or <c>abandoned</c>.</summary>
    public string Outcome { get; init; } = "";
    public int SlotsCleared { get; init; }
    public int SlotsFailed { get; init; }
    public int BossesKilled { get; init; }
    public int Ticks { get; init; }
    public int Research { get; init; }
}

/// <summary>
/// What loading found. <see cref="Notices"/> are for the player (content not installed, a restored backup, a newer
/// save). <see cref="ReadOnly"/>: the file on disk was made by a newer build; it is never overwritten.
/// </summary>
public sealed record ProfileLoadResult(ProfileData Profile, IReadOnlyList<string> DormantIds, IReadOnlyList<string> Notices, bool ReadOnly = false);

/// <summary>
/// Saves and loads the profile safely: writes go to a temp file that is then swapped in (the previous file becomes
/// <c>.bak</c>); a corrupt file is kept aside, the last good copy is restored, and the player is told; an older file is
/// migrated step by step (<see cref="ProfileMigrations"/>); a file from a newer build is left alone and the game runs
/// on defaults read-only; IDs the loaded content doesn't have stay dormant (PRD story 67, Q-102).
/// </summary>
public static class ProfileStore
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // 0.1.1+57 stays readable (not \u002B); these files never go in a web page
    };

    /// <summary>Write the profile. Returns false (and writes nothing) if the file on disk is from a newer build.</summary>
    /// <param name="build">The build that saves it. Without one the file says it's unknown, rather than naming the build that saved it before.</param>
    public static bool Save(string path, ProfileData profile, string? build = null)
    {
        string full = Path.GetFullPath(path);
        if (FileVersion(full) > ProfileData.CurrentVersion) return false; // never overwrite a newer build's save
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string temp = full + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(profile with { Version = ProfileData.CurrentVersion, Build = build }, Json));
        if (File.Exists(full)) File.Replace(temp, full, full + ".bak");
        else File.Move(temp, full);
        return true;
    }

    public static ProfileLoadResult Load(string path, ContentSet content)
    {
        var notices = new List<string>();
        string full = Path.GetFullPath(path);
        int onDisk = FileVersion(full);
        if (onDisk > ProfileData.CurrentVersion)
        {
            // Show what this build can read of it (fields it knows; unknown ones are ignored), read-only.
            ProfileData shown = ReadNewer(full) ?? new ProfileData();
            notices.Add($"Your profile was saved by a newer version of the game ({BuildLabel.Of(shown.Build)}, profile version {onDisk}). It has been left untouched: "
                        + "this session shows it read-only and saves nothing.");
            return new ProfileLoadResult(shown, [], notices, ReadOnly: true);
        }

        ProfileData? profile = TryRead(full, out string? error);
        if (profile == null && error != null)
        {
            string aside = full + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            File.Copy(full, aside, overwrite: true);
            profile = TryRead(full + ".bak", out _);
            notices.Add(profile != null
                ? $"Your profile was damaged ({error}); the last good copy was restored. The damaged file was kept as {Path.GetFileName(aside)}."
                : $"Your profile was damaged ({error}) and no good copy was found, so a new profile was started. The damaged file was kept as {Path.GetFileName(aside)}.");
        }
        profile ??= new ProfileData();

        // Q-102: IDs for content that isn't installed stay in the profile (and are saved back); callers use
        // Installed() wherever the game reads them.
        var dormant = new List<string>();
        foreach (string id in profile.Unlocks.Concat(profile.DiscoveredRecipes).Concat(profile.NewUnlocks))
            if (!content.Contains(id) && !dormant.Contains(id)) dormant.Add(id);
        if (dormant.Count > 0)
            notices.Add($"{dormant.Count} saved item(s) refer to content that isn't installed; they're kept and come back when it is: {string.Join(", ", dormant)}");
        return new ProfileLoadResult(profile, dormant, notices);
    }

    /// <summary>One line for the log: which build saved the profile, and which builds its run history comes from, oldest first.</summary>
    public static string Describe(ProfileData profile)
    {
        string runs = string.Join(", ", profile.RunHistory.GroupBy(r => BuildLabel.Of(r.Build)).Select(g => $"{g.Count()} from {g.Key}"));
        return $"last saved by {BuildLabel.Of(profile.Build)}; run history: {(runs.Length > 0 ? runs : "empty")}";
    }

    /// <summary>The IDs the installed content has (dormant ones left out), for the game to read.</summary>
    public static string[] Installed(IEnumerable<string> ids, ContentSet content) => [.. ids.Where(content.Contains)];

    /// <summary>The <c>version</c> field of the file (1 when absent: v1 files have one, older test files may not), or 0 if unreadable or missing.</summary>
    private static int FileVersion(string path)
    {
        if (!File.Exists(path)) return 0;
        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) is JsonObject o ? (int?)o["version"] ?? 1 : 0;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return 0;
        }
    }

    private static ProfileData? ReadNewer(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<ProfileData>(File.ReadAllText(path), Json);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException or NotSupportedException)
        {
            return null; // a shape this build can't read: defaults
        }
    }

    private static ProfileData? TryRead(string path, out string? error)
    {
        error = null;
        if (!File.Exists(path)) return null;
        try
        {
            if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject o) error = "empty file";
            else if (!ProfileMigrations.Upgrade(o, out string? why)) error = why;
            else if (o.Deserialize<ProfileData>(Json) is { } p) return p;
            else error = "empty file";
        }
        catch (JsonException ex)
        {
            error = "unreadable JSON: " + ex.Message.Split('.')[0];
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            error = "unreadable field: " + ex.Message.Split('.')[0];
        }
        return null;
    }
}

/// <summary>
/// The profile's migration chain: one step per version, applied in order to the raw JSON before it is read, so every
/// old save reaches <see cref="ProfileData.CurrentVersion"/> and nothing in it is lost. Add a step with each version bump.
/// </summary>
public static class ProfileMigrations
{
    private static readonly Dictionary<int, Action<JsonObject>> Steps = new()
    {
        [1] = V1ToV2,
    };

    /// <summary>Upgrade <paramref name="o"/> in place to the current version. False if a step is missing.</summary>
    public static bool Upgrade(JsonObject o, out string? error)
    {
        error = null;
        int version = (int?)o["version"] ?? 1;
        while (version < ProfileData.CurrentVersion)
        {
            if (!Steps.TryGetValue(version, out Action<JsonObject>? step))
            {
                error = $"no migration from profile version {version}";
                return false;
            }
            step(o);
            o["version"] = ++version;
        }
        return true;
    }

    /// <summary>v1 → v2 (M4): lifetime research starts at the current balance; the new fields take their defaults.</summary>
    private static void V1ToV2(JsonObject o) => o["researchEarnedTotal"] = (int?)o["researchData"] ?? 0;
}
