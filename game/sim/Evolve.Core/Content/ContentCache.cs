using System;
using System.IO;

namespace Evolve.Core.Content;

/// <summary>Result of <see cref="ContentCache.LoadWithFallback"/>.</summary>
public sealed record FallbackLoadResult(LoadResult Result, bool UsedFallback, ValidationReport PrimaryReport);

/// <summary>
/// "Last valid content" support (PRD failure defaults, M0 Issue 6). After every successful load, the content is copied
/// to a cache folder. Release builds that find invalid content load that copy instead and log why; dev builds never
/// fall back, so problems are seen immediately.
/// </summary>
public static class ContentCache
{
    private const string FingerprintFile = ".fingerprint";

    public static FallbackLoadResult LoadWithFallback(string contentRoot, string cacheDir, bool allowFallback)
    {
        LoadResult primary = ContentLoader.Load(contentRoot);
        if (primary.Ok)
        {
            TrySave(contentRoot, cacheDir, primary.Content!.Fingerprint);
            return new FallbackLoadResult(primary, false, primary.Report);
        }

        if (allowFallback && File.Exists(Path.Combine(cacheDir, "manifest.json")))
        {
            LoadResult cached = ContentLoader.Load(cacheDir);
            if (cached.Ok) return new FallbackLoadResult(cached, true, primary.Report);
        }
        return new FallbackLoadResult(primary, false, primary.Report);
    }

    /// <summary>Copy a valid content folder into the cache (replacing it). Skips the copy if the cached fingerprint matches.</summary>
    public static void TrySave(string contentRoot, string cacheDir, string fingerprint)
    {
        try
        {
            string marker = Path.Combine(cacheDir, FingerprintFile);
            if (File.Exists(marker) && File.ReadAllText(marker).Trim() == fingerprint) return;

            string temp = cacheDir + ".tmp";
            if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
            CopyDirectory(contentRoot, temp);
            File.WriteAllText(Path.Combine(temp, FingerprintFile), fingerprint);
            if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, recursive: true);
            Directory.Move(temp, cacheDir);
        }
        catch (IOException)
        {
            // The cache is a convenience; failing to write it must never stop the game.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (string dir in Directory.GetDirectories(from)) CopyDirectory(dir, Path.Combine(to, Path.GetFileName(dir)));
    }
}
