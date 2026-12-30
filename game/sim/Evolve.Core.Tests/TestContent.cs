using Evolve.Core.Content;

namespace Evolve.Core.Tests;

/// <summary>Locates the real content folder and builds throwaway packs for error-case tests.</summary>
internal static class TestContent
{
    private static readonly Lazy<string> Root = new(FindContentRoot);
    private static readonly Lazy<ContentSet> BaseSet = new(() =>
    {
        LoadResult r = ContentLoader.Load(Root.Value);
        if (!r.Ok) throw new InvalidOperationException("base content failed to load:\n" + r.Report);
        return r.Content!;
    });

    /// <summary>N1 Issues 8-9: the Warden as a boss pattern. Since Issue 9 that is base itself (the legacy C# behaviour is gone).</summary>
    public static ContentSet WardenPattern => Base;

    /// <summary>Issue 8's two arms; both are base now (kept so the ported tests read the same).</summary>
    public static ContentSet Warden(bool pattern) => Base;

    /// <summary>N1 Issue 9: the Lockdown AI as a boss pattern with a director: base itself since the port.</summary>
    public static ContentSet LockdownPattern => Base;

    /// <summary>The port's two arms; both are base now (kept so the ported tests read the same).</summary>
    public static ContentSet Lockdown(bool pattern) => Base;

    internal static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }

    /// <summary>The repo's game/content folder.</summary>
    public static string ContentRoot => Root.Value;

    /// <summary>The real base content, loaded once.</summary>
    public static ContentSet Base => BaseSet.Value;

    /// <summary>Base plus one challenge on the set-bonus plug-in (no base challenge uses it since Q-230) that unlocks Hypothermic Serum.</summary>
    public static ContentSet SetChallenge => SetChallengeSet.Value;
    private static readonly Lazy<ContentSet> SetChallengeSet = new(() => BaseWith(to =>
    {
        File.WriteAllText(Path.Combine(to, "challenges", "cold-storage.json"), """
            {"id":"challenge/cold-storage","display":"Cold Storage","description":"Defeat the Warden Unit while a player has the Cryo 2-set bonus.",
             "use":"challenge/boss-kill-with-build","params":{"boss":"wave/warden-unit","set":"strain:cryo#2"},"order":2,"progressText":"Best: Cryo {current}/{target}"}
            """);
        string serum = Path.Combine(to, "mutations", "hypothermic-serum.json");
        string json = File.ReadAllText(serum);
        File.WriteAllText(serum, json.Insert(json.IndexOf('{') + 1, "\"unlock\":{\"type\":\"challenge\",\"challenge\":\"challenge/cold-storage\"},"));
    }));

    /// <summary>Base with the two Biome 1 bosses as they were before the ladder moved their numbers (Q-230): what the frozen boss baselines were recorded on.</summary>
    public static ContentSet PreLadderBosses => PreLadderSet.Value;
    private static readonly Lazy<ContentSet> PreLadderSet = new(() => BaseWith(to => Copy(Path.Combine(GameDir, "fixtures", "m6", "pre-ladder", "base"), to)));

    /// <summary>Base with a character aura on Triage in place of its heal: the regeneration mist it had until Q-236. No shipped character has an aura now; the engine still offers them.</summary>
    public static ContentSet CharacterAura => CharacterAuraSet.Value;
    private static readonly Lazy<ContentSet> CharacterAuraSet = new(() => BaseWith(to =>
    {
        string file = Path.Combine(to, "characters", "triage.json");
        var triage = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        triage.Remove("effects");
        triage["aura"] = System.Text.Json.Nodes.JsonNode.Parse("""
            {"stat":"stat/hp-regen","radius":6,"ally":0.35,"self":0.35,"max":0.9,"scaleStat":"stat/support-power","selfScaleShare":0.5}
            """);
        File.WriteAllText(file, triage.ToJsonString());
    }));

    /// <summary>Base plus an item that answers every heal with another heal.</summary>
    public static ContentSet HealEcho => HealEchoSet.Value;
    private static readonly Lazy<ContentSet> HealEchoSet = new(() => BaseWith(to => File.WriteAllText(Path.Combine(to, "items", "echo.json"), """
        {"id":"item/echo","display":"Echo","description":"x","effects":[{"on":"trigger:on-heal","do":[{"verb":"verb/heal","amount":1}]}]}
        """)));

    /// <summary>What loading base with one changed file says.</summary>
    public static LoadResult LoadBaseWith(string file, Action<System.Text.Json.Nodes.JsonObject> change) => TryBaseWith(to =>
    {
        string path = Path.Combine(to, file);
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change(json);
        File.WriteAllText(path, json.ToJsonString());
    });

    /// <summary>A private copy of the base pack, changed by <paramref name="edit"/> (it gets the pack's folder), loaded.</summary>
    private static ContentSet BaseWith(Action<string> edit) => TryBaseWith(edit) is { Content: ContentSet c } ? c : throw new InvalidOperationException(TryBaseWith(edit).Report.ToString());

    private static LoadResult TryBaseWith(Action<string> edit)
    {
        using var temp = new TempContent();
        string to = Path.Combine(temp.Root, "base");
        Copy(Path.Combine(ContentRoot, "base"), to);
        edit(to);
        File.WriteAllText(Path.Combine(temp.Root, "manifest.json"), """{"format":1,"packs":["base"]}""");
        return temp.Load();
    }

    private static void Copy(string from, string to)
    {
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, true);
        }
    }

    public static string BaseTagsJson => File.ReadAllText(Path.Combine(ContentRoot, "base", "registries", "tags.json"));
    public static string BaseStatsJson => File.ReadAllText(Path.Combine(ContentRoot, "base", "registries", "stats.json"));

    /// <summary>The <c>game/</c> folder (the content root's parent).</summary>
    public static string GameDir => Path.GetDirectoryName(Path.GetFullPath(Root.Value).TrimEnd(Path.DirectorySeparatorChar))!;

    private static string FindContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "content", "manifest.json");
            if (File.Exists(candidate) && File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
                return Path.Combine(dir.FullName, "content");
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("could not find game/content above " + AppContext.BaseDirectory);
    }
}

/// <summary>A temporary content folder with one or more packs. Disposed = deleted.</summary>
internal sealed class TempContent : IDisposable
{
    private readonly List<string> _packs = [];

    public TempContent()
    {
        Root = Path.Combine(Path.GetTempPath(), "evolve-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    /// <summary>Add a pack. <paramref name="files"/> maps a pack-relative path (e.g. "weapons/x.json") to JSON text.</summary>
    public TempContent Pack(string name, Dictionary<string, string> files, bool withBaseTags = true, string[]? dependsOn = null)
    {
        string dir = Path.Combine(Root, name);
        Directory.CreateDirectory(dir);
        string deps = string.Join(",", (dependsOn ?? []).Select(d => $"\"{d}\""));
        File.WriteAllText(Path.Combine(dir, "pack.json"), $"{{\"id\":\"{name}\",\"version\":\"0.0.1\",\"contentFormat\":1,\"dependsOn\":[{deps}]}}");
        if (withBaseTags)
        {
            // "Base registries": the real tag and stat registries, unless the test supplies its own.
            Directory.CreateDirectory(Path.Combine(dir, "registries"));
            File.WriteAllText(Path.Combine(dir, "registries", "tags.json"), TestContent.BaseTagsJson);
            if (!files.ContainsKey("registries/stats.json"))
                File.WriteAllText(Path.Combine(dir, "registries", "stats.json"), TestContent.BaseStatsJson);
        }
        foreach ((string rel, string json) in files)
        {
            string path = Path.Combine(dir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }
        _packs.Add(name);
        File.WriteAllText(Path.Combine(Root, "manifest.json"),
            $"{{\"format\":1,\"packs\":[{string.Join(",", _packs.Select(p => $"\"{p}\""))}]}}");
        return this;
    }

    public LoadResult Load() => ContentLoader.Load(Root);

    public void Dispose()
    {
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---- JSON builders for tests ----

    public static string Weapon(string name, float damage = 4, string tags = "\"mode:auto\",\"family:firearm\",\"delivery:projectile\",\"tier:1\"",
                                float range = 11, float aps = 6, string extra = "") =>
        $"{{\"id\":\"weapon/{name}\",\"display\":\"{name}\",\"tags\":[{tags}],\"stats\":{{\"damage\":{damage},\"attacksPerSecond\":{aps},\"range\":{range}}}{extra}}}";

    public static string Enemy(string name, float hp = 20, string extra = "") =>
        $"{{\"id\":\"enemy/{name}\",\"display\":\"{name}\",\"stats\":{{\"hp\":{hp},\"radius\":0.4}}{extra}}}";
}
