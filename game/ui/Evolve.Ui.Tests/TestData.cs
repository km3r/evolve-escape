using System.Runtime.CompilerServices;
using Evolve.Core.Content;

namespace Evolve.Ui.Tests;

/// <summary>Finds game/content and game/client; loads the base content and the settings rows once.</summary>
internal static class TestData
{
    private static readonly Lazy<string> Game = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "manifest.json")) && File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("could not find game/ above " + AppContext.BaseDirectory);
    });

    private static readonly Lazy<ContentSet> BaseSet = new(() =>
    {
        LoadResult r = ContentLoader.Load(ContentRoot);
        if (!r.Ok) throw new InvalidOperationException("base content failed to load:\n" + r.Report);
        return r.Content!;
    });

    public static string GameDir => Game.Value;
    public static string ContentRoot => Path.Combine(GameDir, "content");
    public static string ClientUiDir => Path.Combine(GameDir, "client", "src", "Ui");
    public static ContentSet Base => BaseSet.Value;

    [ModuleInitializer]
    internal static void Init() => GameSettings.Use(SettingsBook.Load(ContentRoot));

    /// <summary>A throwaway copy of the content folder (deleted on dispose) for data-edit tests.</summary>
    public sealed class Copy : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "evolve-ui-tests", Guid.NewGuid().ToString("N"));

        public Copy()
        {
            foreach (string f in Directory.EnumerateFiles(ContentRoot, "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(Root, Path.GetRelativePath(ContentRoot, f));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(f, to);
            }
        }

        public string Path_(string rel) => Path.Combine(Root, rel);

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
