namespace Evolve.Core;

/// <summary>
/// How the game names a build in messages and logs (0.2 Issue 2). The version itself comes from outside: whoever runs the
/// sim passes it in (<see cref="Replay.RunSessionOptions.Build"/>, <see cref="Profile.ProfileStore.Save"/>). It is a label
/// only: never part of the world, its setup or a state hash.
/// </summary>
public static class BuildLabel
{
    /// <summary>Shown for files written before builds were recorded (0.1.1 and older), or by a tool that passed none.</summary>
    public const string Unknown = "unknown build";

    public static string Of(string? build) => string.IsNullOrWhiteSpace(build) ? Unknown : build;
}
