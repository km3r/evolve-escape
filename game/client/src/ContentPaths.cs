using System.IO;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Where the client finds content and writes replays/crashes (ADR-0003 §1):
/// an exported game reads <c>content/</c> next to the executable; editor runs read the repo's <c>game/content/</c>.
/// </summary>
public static class ContentPaths
{
    public static string ContentRoot()
    {
        // --content <dir> overrides (agents use it to test broken content without touching the real folder).
        string[] args = OS.GetCmdlineUserArgs();
        int i = System.Array.IndexOf(args, "--content");
        if (i >= 0 && i + 1 < args.Length) return Path.GetFullPath(args[i + 1]);

        string exeDir = Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".";
        string beside = Path.Combine(exeDir, "content");
        if (File.Exists(Path.Combine(beside, "manifest.json"))) return beside;
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "content"));
    }

    public static string UserDir(string sub)
    {
        string dir = Path.Combine(OS.GetUserDataDir(), sub);
        Directory.CreateDirectory(dir);
        return dir;
    }
}
