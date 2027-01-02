using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Replay;

public sealed record ReplayVerifyResult(
    bool Ok,
    bool ContentMatches,
    int CheckpointsChecked,
    int? MismatchTick,
    string? ExpectedHash,
    string? ActualHash,
    string FinalHash,
    int EndTick,
    int RecordedSimVersion = SimConstants.SimVersion,
    string? RecordedBuild = null,
    string? PlayedBuild = null)
{
    /// <summary>The replay was recorded by this sim version (else a mismatch is expected: the rules changed since).</summary>
    public bool SimMatches => RecordedSimVersion == SimConstants.SimVersion;

    private string SimNote => SimMatches ? ""
        : $" (warning: recorded with sim version {(RecordedSimVersion == 0 ? "0 (before versioning)" : RecordedSimVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))}, this build is {SimConstants.SimVersion}: the sim changed since)";

    /// <summary>Which build recorded it, and which one plays it back when that's another one (or unknown).</summary>
    private string BuildNote => RecordedBuild == PlayedBuild ? $" · recorded by {BuildLabel.Of(RecordedBuild)}"
        : $" · recorded by {BuildLabel.Of(RecordedBuild)}, played back by {BuildLabel.Of(PlayedBuild)}";

    public override string ToString() => Ok
        ? $"replay OK: {CheckpointsChecked} checkpoints match over {EndTick} ticks (final {FinalHash}){(ContentMatches ? "" : " (warning: content differs from recording)")}{SimNote}{BuildNote}"
        : $"replay MISMATCH at tick {MismatchTick}: expected {ExpectedHash}, got {ActualHash}{(ContentMatches ? "" : " (content differs from recording)")}{SimNote}{BuildNote}";
}

/// <summary>Plays a replay headlessly and checks every checkpoint hash.</summary>
public static class ReplayVerifier
{
    /// <param name="build">The build playing it back, for the message; null = unknown.</param>
    public static ReplayVerifyResult Verify(ContentSet content, ReplayData replay, string? build = null)
    {
        var world = new World(content, replay.Setup);
        var stream = new CommandStream(replay);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        Dictionary<int, string> expected = replay.Checkpoints.ToDictionary(c => c.Tick, c => c.Hash);
        int checkedCount = 0;

        while (world.Tick < replay.EndTick)
        {
            stream.Step(world, commands);
            if (expected.TryGetValue(world.Tick, out string? want))
            {
                string got = world.ComputeHash().ToString("X16");
                if (got != want)
                    return new ReplayVerifyResult(false, content.Fingerprint == replay.ContentFingerprint, checkedCount,
                                                  world.Tick, want, got, got, replay.EndTick, replay.SimVersion, replay.Build, build);
                checkedCount++;
            }
        }

        return new ReplayVerifyResult(true, content.Fingerprint == replay.ContentFingerprint, checkedCount,
                                      null, null, null, world.ComputeHash().ToString("X16"), replay.EndTick, replay.SimVersion, replay.Build, build);
    }
}
