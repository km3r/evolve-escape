using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Content;

namespace Evolve.Core.Profile;

/// <summary>
/// The player profile (PRD: profile persistence; the full contents arrive in M4). It stores content <b>IDs only</b>, so
/// content can be added or removed without breaking saves (ADR-0003 §7).
/// </summary>
public sealed record ProfileData
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;
    /// <summary>Unlocked content (characters, weapons, mutations, items) by ID.</summary>
    public string[] Unlocks { get; init; } = [];
    /// <summary>Fusion recipes the player has discovered, by ID.</summary>
    public string[] DiscoveredRecipes { get; init; } = [];
    /// <summary>Wave types this profile has played (the wave intro's first-time "how to" line, ui-ux §11.1).</summary>
    public string[] SeenWaveTypes { get; init; } = [];
    public int ResearchData { get; init; }
    public Dictionary<string, string> Settings { get; init; } = new();
}

/// <summary>What loading found. <see cref="Notices"/> are for the player (removed content, a restored backup).</summary>
public sealed record ProfileLoadResult(ProfileData Profile, IReadOnlyList<string> SkippedIds, IReadOnlyList<string> Notices);

/// <summary>
/// Saves and loads the profile safely: writes go to a temp file that is then swapped in (the previous file becomes
/// <c>.bak</c>); a corrupt file is kept aside, the last good copy is restored, and the player is told; IDs that the
/// loaded content doesn't have (a removed add-on) are skipped and listed, never a crash (PRD story 67).
/// </summary>
public static class ProfileStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static void Save(string path, ProfileData profile)
    {
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string temp = full + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(profile, Json));
        if (File.Exists(full)) File.Replace(temp, full, full + ".bak");
        else File.Move(temp, full);
    }

    public static ProfileLoadResult Load(string path, ContentSet content)
    {
        var notices = new List<string>();
        string full = Path.GetFullPath(path);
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

        var skipped = new List<string>();
        string[] Keep(string[] ids)
        {
            var kept = new List<string>();
            foreach (string id in ids)
                if (content.Contains(id)) kept.Add(id);
                else skipped.Add(id);
            return kept.ToArray();
        }
        profile = profile with { Unlocks = Keep(profile.Unlocks), DiscoveredRecipes = Keep(profile.DiscoveredRecipes) };
        if (skipped.Count > 0)
            notices.Add($"{skipped.Count} saved item(s) refer to content that isn't installed and were skipped: {string.Join(", ", skipped.Distinct())}");
        return new ProfileLoadResult(profile, skipped, notices);
    }

    private static ProfileData? TryRead(string path, out string? error)
    {
        error = null;
        if (!File.Exists(path)) return null;
        try
        {
            ProfileData? p = JsonSerializer.Deserialize<ProfileData>(File.ReadAllText(path), Json);
            if (p == null) error = "empty file";
            else if (p.Version > ProfileData.CurrentVersion) error = $"made by a newer version ({p.Version})";
            else return p;
        }
        catch (JsonException ex)
        {
            error = "unreadable JSON: " + ex.Message.Split('.')[0];
        }
        return null;
    }
}
