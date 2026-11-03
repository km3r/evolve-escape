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
    int EndTick)
{
    public override string ToString() => Ok
        ? $"replay OK: {CheckpointsChecked} checkpoints match over {EndTick} ticks (final {FinalHash}){(ContentMatches ? "" : " (warning: content differs from recording)")}"
        : $"replay MISMATCH at tick {MismatchTick}: expected {ExpectedHash}, got {ActualHash}{(ContentMatches ? "" : " (content differs from recording)")}";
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
            stream.Fill(world.Tick, commands);
            world.Step(commands);
            if (expected.TryGetValue(world.Tick, out string? want))
            {
                string got = world.ComputeHash().ToString("X16");
                if (got != want)
                    return new ReplayVerifyResult(false, content.Fingerprint == replay.ContentFingerprint, checkedCount,
                                                  world.Tick, want, got, got, replay.EndTick);
                checkedCount++;
            }
        }

        return new ReplayVerifyResult(true, content.Fingerprint == replay.ContentFingerprint, checkedCount,
                                      null, null, null, world.ComputeHash().ToString("X16"), replay.EndTick);
    }
}
