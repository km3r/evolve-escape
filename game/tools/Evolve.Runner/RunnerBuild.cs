using System;
using System.Linq;
using System.Reflection;

/// <summary>Which build the runner is, for its replays, crash bundles and replay checks (0.2 Issue 2): <c>0.1.1</c> from CI, else
/// <c>0.1.1+dev.ab12cd3</c>, the game's number and the commit it was built from.</summary>
internal static class RunnerBuild
{
    public static string Version { get; } = Read();

    private static string Read()
    {
        Assembly own = typeof(RunnerBuild).Assembly;
        string version = own.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "EvolveVersion").Value!;
        // The .NET SDK writes the commit after the '+'.
        string? commit = own.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+').ElementAtOrDefault(1);
        return version.EndsWith("+dev", StringComparison.Ordinal) && commit is { Length: >= 7 } ? $"{version}.{commit[..7]}" : version;
    }
}
