using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Profile;

/// <summary>
/// The ladder (Q-230): the difficulties in registry order are steps, and beating one opens the next. A step is beaten when its
/// own run is won with the last boss killed (a boss that leaves at the time limit doesn't count). Pure, like the other rules.
/// </summary>
public static class LadderRules
{
    /// <summary>
    /// The IDs of the open steps, in order: everything up to one past the highest beaten step. A profile that won a run before
    /// the ladder existed has beaten the first one. <paramref name="openAll"/>: the setting for experienced groups.
    /// </summary>
    public static string[] Open(ContentSet content, ProfileData profile, bool openAll = false)
    {
        IReadOnlyList<DifficultyDef> steps = content.Difficulties;
        int open = openAll ? steps.Count : HighestBeaten(steps, profile) + 2;
        return [.. steps.Take(Math.Min(open, steps.Count)).Select(d => d.Id)];
    }

    /// <summary>The step to start on when nothing was played yet: the highest open one, so a new profile begins at the bottom.</summary>
    public static string? Start(ContentSet content, ProfileData profile) => Open(content, profile) is { Length: > 0 } open ? open[^1] : null;

    /// <summary>Whether a step has a system (registries/tools.json); no step has everything.</summary>
    public static bool Has(DifficultyDef? step, string tool) => step == null || !step.ClosedTools.Contains(tool);

    /// <summary>Whether a step has this kind of mutation: no system it closes holds them.</summary>
    public static bool HasKind(ContentSet content, DifficultyDef? step, MutationKind kind) => content.Tools.Where(t => t.MutationKind == kind).All(t => Has(step, t.Id));

    /// <summary>The systems a step doesn't have yet, by name, in registry order.</summary>
    public static string[] Later(ContentSet content, DifficultyDef step) => [.. content.Tools.Where(t => !Has(step, t.Id)).Select(t => t.Display)];

    /// <summary>The step before or after one (<paramref name="by"/> -1 or +1), or null at the ends.</summary>
    public static DifficultyDef? Beside(ContentSet content, DifficultyDef step, int by) =>
        content.Difficulties.ToList().FindIndex(d => d.Id == step.Id) is >= 0 and int at ? content.Difficulties.ElementAtOrDefault(at + by) : null;

    /// <summary>The runs the ladder plays, in order, each once.</summary>
    public static string[] Runs(ContentSet content) => [.. content.Difficulties.Select(d => d.Run).OfType<string>().Distinct()];

    /// <summary>The profile after a run, and the step it opened (null when none did).</summary>
    public static (ProfileData Profile, DifficultyDef? Opened) Beat(ContentSet content, ProfileData profile, RunResult result)
    {
        if (RealWin(content, result) is not DifficultyDef d || profile.StepsBeaten.Contains(d.Id)) return (profile, null);
        // RunsCleared already counts this run; the ladder's "won before it existed" rule must see the profile without it.
        int before = Open(content, profile with { RunsCleared = profile.RunsCleared - 1 }).Length;
        ProfileData next = profile with { StepsBeaten = [.. profile.StepsBeaten.Append(d.Id).OrderBy(x => x, StringComparer.Ordinal)] };
        int after = Open(content, next).Length;
        return (next, after > before ? content.Difficulties[after - 1] : null);
    }

    /// <summary>
    /// The profile with the best win of every character on a team that just won. Wins still in the run history count too
    /// (<see cref="PastWin"/>), so a save from before this was tracked keeps what it can prove.
    /// </summary>
    public static ProfileData Credit(ContentSet content, ProfileData profile, RunResult result)
    {
        var best = new Dictionary<string, string>(profile.CharacterBest, StringComparer.Ordinal); // keeps IDs the content doesn't have now
        void Win(IEnumerable<string?> team, int step)
        {
            if (step < 0) return;
            foreach (string c in team.OfType<string>())
                if (!best.TryGetValue(c, out string? had) || step > StepIndex(content, had)) best[c] = content.Difficulties[step].Id;
        }
        foreach (RunSummary run in profile.RunHistory) Win(run.Characters, PastWin(content, run));
        if (RealWin(content, result) is DifficultyDef won) Win(result.Characters, StepIndex(content, won.Id));
        return best.Count == profile.CharacterBest.Count && best.All(b => profile.CharacterBest.TryGetValue(b.Key, out string? was) && was == b.Value) ? profile : profile with { CharacterBest = best };
    }

    /// <summary>The highest step a character has won, or null.</summary>
    public static DifficultyDef? BestOf(ContentSet content, ProfileData profile, string character)
    {
        int best = profile.CharacterBest.TryGetValue(character, out string? id) ? StepIndex(content, id) : -1;
        foreach (RunSummary run in profile.RunHistory)
            if (run.Characters.Contains(character)) best = Math.Max(best, PastWin(content, run));
        return best >= 0 ? content.Difficulties[best] : null;
    }

    /// <summary>
    /// The step a run in the history won, or -1. The history doesn't say which run it was, and before the ladder every
    /// difficulty played the short one: a win counts for the highest step up to its own that has no more fights than it had.
    /// </summary>
    private static int PastWin(ContentSet content, RunSummary run)
    {
        if (run.Outcome != Cleared) return -1;
        int fights = run.SlotsCleared + run.SlotsFailed;
        for (int i = StepIndex(content, run.Difficulty); i >= 0; i--)
            if (content.Difficulties[i].Run is string id && Fights(content, id) <= fights) return i;
        return -1;
    }

    /// <summary><see cref="RunSummary.Outcome"/> of a won run, as <see cref="ProfileRules"/> writes it.</summary>
    private static readonly string Cleared = RunOutcome.Cleared.ToString().ToLowerInvariant();

    private static int Fights(ContentSet content, string run)
    {
        RunDef def = content.Run(run);
        return def.Biomes.Length > 0 ? def.Biomes.Sum(b => content.Biome(b).Slots.Length) : def.Waves.Length;
    }

    private static int StepIndex(ContentSet content, string id)
    {
        for (int i = 0; i < content.Difficulties.Count; i++) if (content.Difficulties[i].Id == id) return i;
        return -1;
    }

    /// <summary>The step a run won: cleared to the end on that step's own run, with no scenario or debug help.</summary>
    private static DifficultyDef? RealWin(ContentSet content, RunResult result) =>
        result is { Outcome: RunOutcome.Cleared, Abandoned: false, Scenario: false, Tainted: false } && ProfileRules.DifficultyOf(result, content) is DifficultyDef d && d.Run == result.Run ? d : null;

    private static int HighestBeaten(IReadOnlyList<DifficultyDef> steps, ProfileData profile)
    {
        int best = profile.RunsCleared > 0 ? 0 : -1;
        for (int i = 0; i < steps.Count; i++) if (profile.StepsBeaten.Contains(steps[i].Id)) best = i;
        return best;
    }
}
