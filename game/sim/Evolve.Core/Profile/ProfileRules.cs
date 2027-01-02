using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Profile;

/// <summary>One line of the research breakdown (ui-ux §20.4): a formula term, its label (data) and what it added.</summary>
/// <param name="Key">The term (<c>base</c>, <c>slotsCleared</c>, <c>slotsFailed</c>, <c>bossKills</c>, <c>outcome.&lt;outcome&gt;</c>, <c>multiplier</c>, <c>floor</c>).</param>
public sealed record ResearchLine(string Key, string Label, int Amount);

/// <summary>
/// What a run did to the profile: the new profile, the research earned, the breakdown lines (they sum to
/// <see cref="Research"/>), and why nothing was earned (<see cref="NoResearch"/>: a scenario or debug run; null otherwise).
/// </summary>
public sealed record ApplyResult(ProfileData Profile, int Research, IReadOnlyList<ResearchLine> Lines, string? NoResearch = null)
{
    /// <summary>The challenges evaluated after research (M4 Issue 8), in registry order; empty for scenario and debug runs.</summary>
    public IReadOnlyList<ChallengeOutcome> Challenges { get; init; } = [];

    /// <summary>The step of the ladder this run opened (Q-230), or null.</summary>
    public DifficultyDef? OpenedStep { get; init; }

    /// <summary>Everything this run unlocked (challenge completions), in the order they completed.</summary>
    public IEnumerable<string> NewUnlocks => Challenges.SelectMany(c => c.Unlocked);
}

/// <summary>
/// How a run changes the profile (M4 Issues 3 and 5; meta-unlocks.md §1, §4): a pure function of the profile, the run
/// result, the date and the resolved rules (meta.json and the run's difficulty), so it is unit-tested without files or a
/// world. Challenges (Issue 8) extend it.
/// </summary>
public static class ProfileRules
{
    public const int DefaultHistoryMax = 20;

    /// <summary>
    /// <see cref="Apply(ProfileData, RunResult, string, MetaRulesDef, DifficultyDef?)"/> with the rules the content holds,
    /// then the challenges (M4 Issue 8, after research; scenario and debug runs evaluate none).
    /// </summary>
    public static ApplyResult Apply(ProfileData profile, RunResult result, string date, ContentSet content)
    {
        ApplyResult applied = Apply(profile, result, date, content.Meta, DifficultyOf(result, content));
        if (result.Scenario || result.Tainted) return applied;
        (ProfileData next, IReadOnlyList<ChallengeOutcome> outcomes) = ChallengeRules.Evaluate(content, applied.Profile, result, date);
        next = LadderRules.Credit(content, next, result);
        (next, DifficultyDef? opened) = LadderRules.Beat(content, next, result);
        return applied with { Profile = next, Challenges = outcomes, OpenedStep = opened };
    }

    /// <summary>
    /// Buy <paramref name="id"/> with research data (M4 Issue 7; ui-ux §20.5, Q-118: only in the Lab). Pure: on success the
    /// returned profile has the cost deducted, the ID in <c>unlocks</c> and in <c>newUnlocks</c>; otherwise it is the same
    /// profile with the reason (QA G10): read-only (a newer build's save), unknown or dormant (content doesn't have it, or
    /// it isn't lockable), starts unlocked, already unlocked, challenge-only, or short (never goes negative). Saving is
    /// the caller's: <see cref="LabRules.Purchase"/> makes deduct + unlock + save one step.
    /// </summary>
    public static BuyResult Buy(ProfileData profile, string id, ContentSet content, bool readOnly = false)
    {
        BuyResult No(BuyStatus s, int cost = 0, int need = 0) => new(s, profile, cost, need, LabRules.Reason(s, need));
        if (readOnly) return No(BuyStatus.ReadOnly);
        if (!content.Contains(id) || !UnlockRules.IsLockable(content, id)) return No(BuyStatus.Unknown);
        if (profile.Unlocks.Contains(id, StringComparer.Ordinal)) return No(BuyStatus.AlreadyUnlocked);
        if (content.StartsUnlocked(id)) return No(BuyStatus.StartsUnlocked);
        if (content.UnlockOf(id)?.Cost is not int cost || cost <= 0) return No(BuyStatus.ChallengeOnly);
        if (profile.ResearchData < cost) return No(BuyStatus.Short, cost, cost - profile.ResearchData);
        ProfileData next = profile with
        {
            ResearchData = profile.ResearchData - cost,
            Unlocks = [.. profile.Unlocks.Append(id).OrderBy(x => x, StringComparer.Ordinal)],
            NewUnlocks = [.. profile.NewUnlocks.Append(id).Distinct()],
        };
        return new BuyResult(BuyStatus.Ok, next, cost, 0, "");
    }

    /// <summary>The run's difficulty as content has it (null result field = the default; unknown = null, ×1).</summary>
    public static DifficultyDef? DifficultyOf(RunResult result, ContentSet content) =>
        result.Difficulty is string id ? content.Difficulty(id) : content.DefaultDifficulty;

    /// <summary>
    /// The profile after <paramref name="result"/> ended. Scenario runs (Q-107 (a)) and debug-tainted runs change
    /// nothing: no research, no challenge progress, no history entry, no counters.
    /// </summary>
    public static ApplyResult Apply(ProfileData profile, RunResult result, string date, MetaRulesDef meta, DifficultyDef? difficulty)
    {
        if (result.Scenario || result.Tainted)
        {
            string key = result.Scenario ? "none.scenario" : "none.tainted";
            return new ApplyResult(profile, 0, [], Label(meta.Research, key, 0, difficulty));
        }
        (int research, IReadOnlyList<ResearchLine> lines) = Research(result, meta.Research, difficulty);
        string? noResearch = SlotsCleared(result) + SlotsFailed(result) == 0 ? Label(meta.Research, "none.noFights", 0, difficulty) : null;
        var summary = new RunSummary
        {
            Date = date,
            SimVersion = result.SimVersion,
            Build = result.Build,
            Difficulty = result.Difficulty ?? "",
            PlayerCount = result.PlayerCount,
            Characters = result.Characters,
            Outcome = result.Abandoned ? "abandoned" : result.Outcome.ToString().ToLowerInvariant(),
            SlotsCleared = SlotsCleared(result),
            SlotsFailed = SlotsFailed(result),
            BossesKilled = BossesKilled(result),
            Ticks = result.Ticks,
            Research = research,
        };
        RunSummary[] history = [.. profile.RunHistory, summary];
        int keep = Math.Max(0, meta.RunHistoryMax);
        ProfileData next = profile with
        {
            ResearchData = AddClamped(profile.ResearchData, research),
            ResearchEarnedTotal = AddClamped(profile.ResearchEarnedTotal, research),
            RunHistory = history.Length > keep ? history[^keep..] : history,
            RunsEnded = profile.RunsEnded + 1,
            RunsCleared = profile.RunsCleared + (result.Outcome == RunOutcome.Cleared && !result.Abandoned ? 1 : 0),
        };
        return new ApplyResult(next, research, lines, noResearch);
    }

    /// <summary>
    /// The research a run earns and its breakdown (meta-unlocks.md §1; ui-ux §20.4 <c>ResearchBreakdown</c>). Fixed-point
    /// (QA G02): the multiplier is used in ‰ and rounded half up once, so 0.70 × 45 is exactly 32. The floor is flat and
    /// only for a lost run that ended enough slots; an abandoned run gets neither the outcome bonus nor the floor. Scenario
    /// and tainted runs aren't handled here (<see cref="Apply(ProfileData, RunResult, string, MetaRulesDef, DifficultyDef?)"/>).
    /// </summary>
    public static (int Research, IReadOnlyList<ResearchLine> Lines) Research(RunResult result, ResearchRulesDef rules, DifficultyDef? difficulty)
    {
        var lines = new List<ResearchLine>();
        int cleared = SlotsCleared(result), failed = SlotsFailed(result), bosses = BossesKilled(result);
        long raw = 0;
        void Term(string key, int count, long amount, bool always = false)
        {
            if (amount == 0 && !always) return;
            raw += amount;
            lines.Add(new ResearchLine(key, Label(rules, key, count, difficulty), (int)amount));
        }
        if (cleared + failed == 0) return (0, lines); // no fight finished, no research (Q-134): no base, bonus or floor
        Term("base", 0, rules.Base);
        Term("slotsCleared", cleared, (long)rules.PerSlotCleared * cleared);
        Term("slotsFailed", failed, (long)rules.PerSlotFailed * failed);
        Term("bossKills", bosses, (long)rules.PerBossKill * bosses);
        if (!result.Abandoned && result.Outcome != RunOutcome.Running)
        {
            string outcome = result.Outcome.ToString().ToLowerInvariant();
            Term("outcome." + outcome, 0, rules.OutcomeBonus.GetValueOrDefault(outcome));
        }

        int permille = Permille(difficulty?.ResearchMultiplier ?? 1f);
        long earned = (raw * permille + 500) / 1000; // half up (raw and ‰ are >= 0)
        if (earned != raw) lines.Add(new ResearchLine("multiplier", Label(rules, "multiplier", 0, difficulty), (int)(earned - raw)));
        if (result.Outcome == RunOutcome.Lost && !result.Abandoned && cleared + failed >= rules.FloorMinSlotsEnded && earned < rules.LostFloor)
        {
            lines.Add(new ResearchLine("floor", Label(rules, "floor", 0, difficulty), (int)(rules.LostFloor - earned)));
            earned = rules.LostFloor;
        }
        return ((int)Math.Min(earned, int.MaxValue), lines);
    }

    /// <summary>A multiplier in ‰, half up (decimal, so 1.4f is exactly 1400).</summary>
    public static int Permille(float multiplier) =>
        float.IsFinite(multiplier) && multiplier > 0f
            ? (int)Math.Min(int.MaxValue, Math.Round((decimal)multiplier * 1000m, MidpointRounding.AwayFromZero))
            : 0;

    private static string Label(ResearchRulesDef rules, string key, int count, DifficultyDef? difficulty)
    {
        if (!rules.Labels.TryGetValue(key, out string? text)) return key;
        float m = difficulty?.ResearchMultiplier ?? 1f;
        return text.Replace("{n}", count.ToString(CultureInfo.InvariantCulture))
                   .Replace("{difficulty}", difficulty?.Display ?? "")
                   .Replace("{multiplier}", (Permille(m) / 1000m).ToString("0.###", CultureInfo.InvariantCulture));
    }

    private static int AddClamped(int a, int b) => (int)Math.Clamp((long)a + b, 0, int.MaxValue);

    public static int SlotsCleared(RunResult result) => result.Slots.Count(s => s.Result == SlotResult.Cleared);

    public static int SlotsFailed(RunResult result) => result.Slots.Count(s => s.Result == SlotResult.Failed);

    /// <summary>Slots whose role has the <c>boss</c> flag (boss and mini-boss) that ended Cleared (killed, not withdrawn).</summary>
    public static int BossesKilled(RunResult result) =>
        result.Slots.Count(s => s.Result == SlotResult.Cleared && s.Boss);
}
