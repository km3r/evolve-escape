using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Ui;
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
    public static void ShowErrors(Node root, LoadResult load) => ShowErrors(root, $"CONTENT ERRORS ({ContentPaths.ContentRoot()}):\n{load.Report}");

    /// <summary>
    /// The presentation lint (N1 Issue 11, <see cref="PresentationLint"/>: unknown fields, model coverage, references, model
    /// files) on the loaded content. Dev builds refuse to start on its errors, as on content errors (headless: exit 2);
    /// release builds log them and draw greybox. Returns false when start-up must stop.
    /// </summary>
    public static bool CheckPresentation(Node root, ContentSet content)
    {
        // res:// files are only loose on disk in the project (editor runs); an export packs them.
        string? clientDir = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : null;
        List<ValidationIssue> issues = PresentationLint.Check(PresentationBook.Load(ContentPaths.ContentRoot()), content, clientDir);
        List<ValidationIssue> errors = issues.Where(i => i.Severity == Severity.Error).ToList();
        if (errors.Count == 0) return true;
        if (!OS.IsDebugBuild())
        {
            foreach (ValidationIssue e in errors) GD.PrintErr(e.ToString());
            return true;
        }
        ShowErrors(root, $"PRESENTATION ERRORS ({ContentPaths.ContentRoot()}):\n{string.Join("\n", errors)}\n{errors.Count} error(s)");
        return false;
    }

    private static void ShowErrors(Node root, string text)
    {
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
