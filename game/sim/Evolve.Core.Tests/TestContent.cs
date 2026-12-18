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

    private static readonly Lazy<ContentSet> WardenPatternSet = new(() =>
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "warden-pattern-" + Guid.NewGuid().ToString("N"));
        CopyDir(Path.Combine(Root.Value, "base"), Path.Combine(root, "base"));
        CopyDir(Path.Combine(Root.Value, "..", "sim", "Evolve.Core.Tests", "Fixtures", "warden-pattern"), Path.Combine(root, "warden-pattern"));
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"warden-pattern\"]}");
        LoadResult r = ContentLoader.Load(root);
        if (!r.Ok) throw new InvalidOperationException("base + warden-pattern failed to load:\n" + r.Report);
        return r.Content!;
    });

    /// <summary>N1 Issue 8: base + the warden-pattern test pack (the Warden as a boss pattern overriding the legacy behaviour).</summary>
    public static ContentSet WardenPattern => WardenPatternSet.Value;

    /// <summary>The legacy base content, or base + the Warden pattern pack.</summary>
    public static ContentSet Warden(bool pattern) => pattern ? WardenPattern : Base;

    private static readonly Lazy<ContentSet> LockdownPatternSet = new(() =>
    {
        string root = Path.Combine(Path.GetTempPath(), "evolve-tests", "lockdown-pattern-" + Guid.NewGuid().ToString("N"));
        CopyDir(Path.Combine(Root.Value, "base"), Path.Combine(root, "base"));
        CopyDir(Path.Combine(Root.Value, "..", "sim", "Evolve.Core.Tests", "Fixtures", "lockdown-pattern"), Path.Combine(root, "lockdown-pattern"));
        File.WriteAllText(Path.Combine(root, "manifest.json"), "{\"format\":1,\"packs\":[\"base\",\"lockdown-pattern\"]}");
        LoadResult r = ContentLoader.Load(root);
        if (!r.Ok) throw new InvalidOperationException("base + lockdown-pattern failed to load:\n" + r.Report);
        return r.Content!;
    });

    /// <summary>N1 Issue 9: base + the lockdown-pattern test pack (the Lockdown AI as a boss pattern with a director).</summary>
    public static ContentSet LockdownPattern => LockdownPatternSet.Value;

    /// <summary>The legacy base content, or base + the Lockdown pattern pack.</summary>
    public static ContentSet Lockdown(bool pattern) => pattern ? LockdownPattern : Base;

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

    public static string BaseTagsJson => File.ReadAllText(Path.Combine(ContentRoot, "base", "registries", "tags.json"));
    public static string BaseStatsJson => File.ReadAllText(Path.Combine(ContentRoot, "base", "registries", "stats.json"));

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
