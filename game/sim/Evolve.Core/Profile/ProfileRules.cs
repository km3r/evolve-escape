using System;
using System.Linq;
using Evolve.Core.Simulation;

namespace Evolve.Core.Profile;

/// <summary>
/// How a run changes the profile (M4 Issue 3; meta-unlocks.md §4): a pure function of the profile, the run result and
/// the date, so it is unit-tested without files or a world. Research (Issue 5) and challenges (Issue 8) extend it.
/// </summary>
public static class ProfileRules
{
    public const int DefaultHistoryMax = 20;

    /// <summary>
    /// The profile after <paramref name="result"/> ended. Scenario runs (Q-107 (a)) and debug-tainted runs change
    /// nothing: no research, no challenge progress, no history entry, no counters.
    /// </summary>
    public static ProfileData Apply(ProfileData profile, RunResult result, string date, int historyMax = DefaultHistoryMax)
    {
        if (result.Scenario || result.Tainted) return profile;
        int research = 0; // Issue 5: the research formula
        var summary = new RunSummary
        {
            Date = date,
            SimVersion = result.SimVersion,
            Difficulty = result.Difficulty ?? "",
            PlayerCount = result.PlayerCount,
            Characters = result.Characters,
            Outcome = result.Abandoned ? "abandoned" : result.Outcome.ToString().ToLowerInvariant(),
            SlotsCleared = result.Slots.Count(s => s.Result == SlotResult.Cleared),
            SlotsFailed = result.Slots.Count(s => s.Result == SlotResult.Failed),
            BossesKilled = BossesKilled(result),
            Ticks = result.Ticks,
            Research = research,
        };
        RunSummary[] history = [.. profile.RunHistory, summary];
        int keep = Math.Max(0, historyMax);
        return profile with
        {
            ResearchData = profile.ResearchData + research,
            ResearchEarnedTotal = profile.ResearchEarnedTotal + research,
            RunHistory = history.Length > keep ? history[^keep..] : history,
            RunsEnded = profile.RunsEnded + 1,
            RunsCleared = profile.RunsCleared + (result.Outcome == RunOutcome.Cleared && !result.Abandoned ? 1 : 0),
        };
    }

    /// <summary>Boss and mini-boss slots that ended Cleared (killed, not withdrawn).</summary>
    public static int BossesKilled(RunResult result) =>
        result.Slots.Count(s => s.Result == SlotResult.Cleared && s.Role is "boss" or "mini-boss");
}
