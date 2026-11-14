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
    int RecordedSimVersion = SimConstants.SimVersion)
{
    /// <summary>The replay was recorded by this sim version (else a mismatch is expected: the rules changed since).</summary>
    public bool SimMatches => RecordedSimVersion == SimConstants.SimVersion;

    private string SimNote => SimMatches ? ""
        : $" (warning: recorded with sim version {(RecordedSimVersion == 0 ? "0 (before versioning)" : RecordedSimVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))}, this build is {SimConstants.SimVersion}: the sim changed since)";

    public override string ToString() => Ok
        ? $"replay OK: {CheckpointsChecked} checkpoints match over {EndTick} ticks (final {FinalHash}){(ContentMatches ? "" : " (warning: content differs from recording)")}{SimNote}"
        : $"replay MISMATCH at tick {MismatchTick}: expected {ExpectedHash}, got {ActualHash}{(ContentMatches ? "" : " (content differs from recording)")}{SimNote}";
}

/// <summary>Plays a replay headlessly and checks every checkpoint hash.</summary>
public static class ReplayVerifier
{
    public static ReplayVerifyResult Verify(ContentSet content, ReplayData replay)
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
                                                  world.Tick, want, got, got, replay.EndTick, replay.SimVersion);
                checkedCount++;
            }
        }

        return new ReplayVerifyResult(true, content.Fingerprint == replay.ContentFingerprint, checkedCount,
                                      null, null, null, world.ComputeHash().ToString("X16"), replay.EndTick, replay.SimVersion);
    }
}
