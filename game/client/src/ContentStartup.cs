using Evolve.Core.Content;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Loads content at startup with the PRD failure defaults (M0 Issue 6):
/// dev builds refuse to start on invalid content and show every error; release builds fall back to the last valid
/// content (cached after each good load) and log the problem.
/// </summary>
public static class ContentStartup
{
    public static LoadResult Load()
    {
        string root = ContentPaths.ContentRoot();
        string cache = ContentPaths.UserDir("content-last-valid");
        bool release = !OS.IsDebugBuild();
        FallbackLoadResult r = ContentCache.LoadWithFallback(root, cache, allowFallback: release);
        if (r.UsedFallback)
        {
            GD.PrintErr($"Content in {root} is invalid; loaded the last valid content instead.\n{r.PrimaryReport}");
        }
        return r.Result;
    }

    /// <summary>Dev builds: show the error list instead of starting. Headless runs print it and exit with code 2.</summary>
    public static void ShowErrors(Node root, LoadResult load)
    {
        string text = $"CONTENT ERRORS ({ContentPaths.ContentRoot()}):\n{load.Report}";
        GD.PrintErr(text);
        if (DisplayServer.GetName() == "headless")
        {
            root.GetTree().Quit(2);
            return;
        }
        // Godot treats '\r' as a line break too, so normalize Windows line endings.
        Hud.Create(root, fontSize: 16).Text = (text + "\n\nFix the files above and restart. (evolve-runner validate shows the same list.)").Replace("\r\n", "\n");
    }
}
