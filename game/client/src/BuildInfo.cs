using System.Reflection;
using Godot;

namespace Evolve.Client;

/// <summary>Which build this is. Exports are stamped by <c>game/tools/version.ps1</c> (git tags, Q-254).</summary>
public static class BuildInfo
{
    /// <summary>e.g. <c>0.1.1</c>, or <c>0.1.1+57.ab12cd3</c> (57 commits after it). Not exported: the project's own number
    /// and <c>+dev</c>, so its replays and ratings never pass for the release's.</summary>
    public static string Version { get; } = Read();

    private static string Read()
    {
        foreach (AssemblyMetadataAttribute a in typeof(BuildInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (a.Key == "EvolveVersion" && !string.IsNullOrEmpty(a.Value)) return a.Value;
        }
        return ProjectSettings.GetSetting("application/config/version", "0.0.0").AsString() + "+dev";
    }
}
