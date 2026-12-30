using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Profile;

/// <summary>What one evaluation of a challenge found: its new progress state, whether it completed, and who (slot, −1 = the team).</summary>
public readonly record struct ChallengeEvaluation(JsonObject? State, bool Completed, int Slot = -1);

/// <summary>A challenge's progress as numbers (the UI shows them with the challenge's <c>progressText</c>).</summary>
public readonly record struct ChallengeProgress(int Current, int Target);

/// <summary>
/// The logic of a challenge (<c>challenge/…</c>, M4 Issue 8; meta-unlocks.md §3). Contract:
/// <c>Evaluate(runResult, state, params) → (state, completed)</c> and <c>Progress(state, params) → (current, target)</c>.
/// Pure: it reads only the <see cref="RunResult"/> and its own state (never the world or content), never changes its
/// inputs, and holds no state of its own. Checked by <see cref="PluginContracts.CheckChallenge"/>.
/// </summary>
public interface IChallengeLogic
{
    string Id { get; }
    Type ParamsType { get; }
    void Validate(object parameters, ParamValidation validation);
    /// <param name="state">The profile's progress for this challenge (null before the first evaluation); never changed.</param>
    ChallengeEvaluation Evaluate(RunResult result, JsonObject? state, object parameters);
    ChallengeProgress Progress(JsonObject? state, object parameters);
}

public sealed record BossKillWithBuildParams
{
    /// <summary>The wave whose slot must end Cleared (killed, not withdrawn).</summary>
    public required string Boss { get; init; }
    /// <summary>
    /// A set key, <c>&lt;strain tag&gt;#&lt;count&gt;</c> (<c>strain:neural#2</c>): some player's snapshot at that kill holds it
    /// (<see cref="PlayerBuild.ActiveSets"/>). The count is the target (G20: no hard-coded count). Null: the kill alone.
    /// </summary>
    public string? Set { get; init; }
}

/// <summary>
/// <c>challenge/boss-kill-with-build</c> (meta-unlocks.md §3, Steady Hand and Cold Storage): a slot whose wave is
/// <c>boss</c> ended Cleared and, in that slot's end snapshot, any player's <c>activeSets</c> holds <c>set</c>. Any
/// difficulty, player count and character; out players count (they hold their build). Progress is the best count of
/// that strain held at a kill, stored as <c>{"best": n}</c>; the target is the set key's count.
/// </summary>
public sealed class BossKillWithBuildChallenge : IChallengeLogic
{
    public string Id => "challenge/boss-kill-with-build";
    public Type ParamsType => typeof(BossKillWithBuildParams);

    /// <summary>Splits <c>strain:neural#2</c> into the tag and the count; false if it isn't one.</summary>
    public static bool TryParseSet(string key, out string tag, out int count)
    {
        int at = key.LastIndexOf('#');
        tag = at > 0 ? key[..at] : "";
        count = 0;
        return at > 0 && int.TryParse(key.AsSpan(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 1;
    }

    public void Validate(object parameters, ParamValidation v)
    {
        var p = (BossKillWithBuildParams)parameters;
        if (string.IsNullOrEmpty(p.Boss) || !p.Boss.StartsWith("wave/", StringComparison.Ordinal) || !v.HasId(p.Boss))
            v.Error("boss", $"'{p.Boss}' is not a loaded wave");
        if (p.Set == null) return;
        if (!TryParseSet(p.Set, out string tag, out _)) v.Error("set", $"'{p.Set}' must look like <strain tag>#<count>, e.g. strain:neural#2");
        else if (!v.HasTag(tag)) v.Error("set", $"'{tag}' is not a registered tag");
    }

    private static int Target(BossKillWithBuildParams p) => p.Set != null && TryParseSet(p.Set, out _, out int n) ? n : 1;

    private static int Best(JsonObject? state) =>
        state?["best"] is JsonValue v && v.TryGetValue(out int n) ? Math.Max(0, n) : 0;

    public ChallengeEvaluation Evaluate(RunResult result, JsonObject? state, object parameters)
    {
        var p = (BossKillWithBuildParams)parameters;
        int best = Best(state), target = Target(p);
        string tag = p.Set != null && TryParseSet(p.Set, out string t, out _) ? t : "";
        bool completed = false;
        int slot = -1;
        foreach (SlotRecord s in result.Slots)
        {
            if (s.Result != SlotResult.Cleared || s.Wave != p.Boss) continue;
            if (p.Set == null)
            {
                completed = true;
                best = Math.Max(best, 1);
                continue;
            }
            foreach (PlayerBuild b in s.Players)
            {
                best = Math.Max(best, b.StrainCounts.GetValueOrDefault(tag));
                if (!completed && b.ActiveSets.Contains(p.Set, StringComparer.Ordinal))
                {
                    completed = true;
                    slot = b.Slot;
                }
            }
        }
        if (completed) best = Math.Max(best, target);
        var next = new JsonObject { ["best"] = best };
        return new ChallengeEvaluation(next, completed, slot);
    }

    public ChallengeProgress Progress(JsonObject? state, object parameters)
    {
        int target = Target((BossKillWithBuildParams)parameters);
        return new ChallengeProgress(Math.Clamp(Best(state), 0, target), target);
    }
}

public sealed record BossKillWithWeaponsParams
{
    public required string Boss { get; init; }
    /// <summary>A tag every weapon of one player must have (<c>family:melee</c>).</summary>
    public required string Tag { get; init; }
}

/// <summary><c>challenge/boss-kill-with-weapons</c> (Q-220, Breaker): the boss fell while some player held only weapons with one tag. State <c>{"best": 0|1}</c>.</summary>
public sealed class BossKillWithWeaponsChallenge : IChallengeLogic
{
    public string Id => "challenge/boss-kill-with-weapons";
    public Type ParamsType => typeof(BossKillWithWeaponsParams);

    public void Validate(object parameters, ParamValidation v)
    {
        var p = (BossKillWithWeaponsParams)parameters;
        if (string.IsNullOrEmpty(p.Boss) || !p.Boss.StartsWith("wave/", StringComparison.Ordinal) || !v.HasId(p.Boss)) v.Error("boss", $"'{p.Boss}' is not a loaded wave");
        if (!v.HasTag(p.Tag)) v.Error("tag", $"'{p.Tag}' is not a registered tag");
    }

    public ChallengeEvaluation Evaluate(RunResult result, JsonObject? state, object parameters)
    {
        var p = (BossKillWithWeaponsParams)parameters;
        PlayerBuild? who = result.Slots.Where(s => s.Result == SlotResult.Cleared && s.Wave == p.Boss).SelectMany(s => s.Players)
            .FirstOrDefault(b => b.SharedWeaponTags.Contains(p.Tag, StringComparer.Ordinal));
        return new ChallengeEvaluation(new JsonObject { ["best"] = who != null ? 1 : HoldCurrencyChallenge.Best(state) }, who != null, who?.Slot ?? -1);
    }

    public ChallengeProgress Progress(JsonObject? state, object parameters) => new(Math.Min(1, HoldCurrencyChallenge.Best(state)), 1);
}

public sealed record HoldCurrencyParams
{
    public required int Amount { get; init; }
}

/// <summary><c>challenge/hold-currency</c> (Q-220, The Gambler): some player ended a cleared wave with this much unspent. State <c>{"best": n}</c>.</summary>
public sealed class HoldCurrencyChallenge : IChallengeLogic
{
    public string Id => "challenge/hold-currency";
    public Type ParamsType => typeof(HoldCurrencyParams);

    internal static int Best(JsonObject? state) => state?["best"] is JsonValue v && v.TryGetValue(out int n) ? Math.Max(0, n) : 0;

    public void Validate(object parameters, ParamValidation v)
    {
        if (((HoldCurrencyParams)parameters).Amount < 1) v.Error("amount", "must be >= 1");
    }

    public ChallengeEvaluation Evaluate(RunResult result, JsonObject? state, object parameters)
    {
        int amount = ((HoldCurrencyParams)parameters).Amount;
        PlayerBuild? most = result.Slots.Where(s => s.Result == SlotResult.Cleared).SelectMany(s => s.Players).MaxBy(b => b.Currency);
        bool done = most != null && most.Currency >= amount;
        return new ChallengeEvaluation(new JsonObject { ["best"] = Math.Max(Best(state), most?.Currency ?? 0) }, done, done ? most!.Slot : -1);
    }

    public ChallengeProgress Progress(JsonObject? state, object parameters)
    {
        int amount = ((HoldCurrencyParams)parameters).Amount;
        return new ChallengeProgress(Math.Min(Best(state), amount), amount);
    }
}

/// <summary>A challenge's state as the UI shows it (select's unlock box, the Lab, results; ui-ux §20.3–§20.5).</summary>
/// <param name="Attempted">The plug-in has evaluated at least one run (else "Not attempted yet").</param>
/// <param name="Evaluable">False when its plug-in is missing (not evaluated; progress kept).</param>
public sealed record ChallengeStatus(string Id, string Display, string Description, bool Completed, bool Attempted, bool Evaluable,
                                     ChallengeProgress Progress, string Text);

/// <summary>A challenge evaluated at the end of a run (results line and the NEW UNLOCK card, ui-ux §20.4).</summary>
/// <param name="Completed">It completed with this run.</param>
/// <param name="Slot">Who met it (−1: the team / no one).</param>
/// <param name="Unlocked">What it granted (only IDs that were still locked; a re-completion after <c>challenge reset</c> grants nothing).</param>
/// <param name="Lines">Per unlocked ID, "Sightline unlocked + Spotter Lens" (G21).</param>
public sealed record ChallengeOutcome(string Id, string Display, bool Completed, int Slot, string[] Unlocked, string[] Lines,
                                      ChallengeProgress Before, ChallengeProgress After, string Text);

/// <summary>
/// Challenges in the profile (M4 Issue 8; meta-unlocks.md §3, §4): evaluated at run end from the <see cref="RunResult"/>
/// only, in registry order, after research. Pure, like <see cref="ProfileRules"/>.
/// </summary>
public static class ChallengeRules
{
    /// <summary>
    /// Evaluate every challenge the profile hasn't completed against <paramref name="result"/>. A completion records the
    /// date and grants every still-locked ID that names the challenge (also into <c>newUnlocks</c>). A challenge whose
    /// plug-in is missing, and records of challenges content doesn't have, are kept untouched (Q-102). Scenario and
    /// tainted runs aren't evaluated (the caller, <see cref="ProfileRules.Apply(ProfileData, RunResult, string, ContentSet)"/>).
    /// </summary>
    public static (ProfileData Profile, IReadOnlyList<ChallengeOutcome> Outcomes) Evaluate(ContentSet content, ProfileData profile, RunResult result, string date)
    {
        var outcomes = new List<ChallengeOutcome>();
        var records = new Dictionary<string, ChallengeRecord>(profile.Challenges, StringComparer.Ordinal);
        ProfileData next = profile;
        foreach (CompiledChallenge ch in content.ChallengesInOrder)
        {
            if (ch.Logic is not IChallengeLogic logic || ch.Params is not object p) continue; // missing plug-in: not evaluated
            ChallengeRecord rec = records.GetValueOrDefault(ch.Def.Id) ?? new ChallengeRecord();
            if (rec.Completed) continue;
            ChallengeProgress before = logic.Progress(rec.Progress, p);
            ChallengeEvaluation e = logic.Evaluate(result, rec.Progress, p);
            ChallengeProgress after = logic.Progress(e.State, p);
            rec = rec with { Progress = e.State, Completed = e.Completed, CompletedOn = e.Completed ? date : null };
            records[ch.Def.Id] = rec;
            string[] granted = [];
            if (e.Completed) (next, granted) = Grant(content, next, ch.Def.Id);
            outcomes.Add(new ChallengeOutcome(ch.Def.Id, ch.Def.Display, e.Completed, e.Slot, granted,
                [.. granted.Select(id => UnlockRules.UnlockLine(content, id))], before, after, Text(ch.Def, after)));
        }
        return (next with { Challenges = records }, outcomes);
    }

    /// <summary>The IDs naming <paramref name="challengeId"/> that are still locked become unlocked (and new). Never revokes.</summary>
    private static (ProfileData, string[]) Grant(ContentSet content, ProfileData profile, string challengeId)
    {
        string[] granted = [.. content.UnlockedBy(challengeId).Where(id => !content.StartsUnlocked(id) && !profile.Unlocks.Contains(id))];
        if (granted.Length == 0) return (profile, granted);
        return (profile with
        {
            Unlocks = [.. profile.Unlocks.Concat(granted).Distinct().OrderBy(x => x, StringComparer.Ordinal)],
            NewUnlocks = [.. profile.NewUnlocks.Concat(granted).Distinct()],
        }, granted);
    }

    /// <summary>The progress text from data ("Best: Cryo 1/2").</summary>
    public static string Text(ChallengeDef def, ChallengeProgress p) =>
        def.ProgressText.Replace("{current}", p.Current.ToString(CultureInfo.InvariantCulture))
                        .Replace("{target}", p.Target.ToString(CultureInfo.InvariantCulture));

    /// <summary>A challenge's state for the UI (ui-ux §20.8 <c>ChallengeProgress</c>); null if content doesn't have it.</summary>
    public static ChallengeStatus? Status(ContentSet content, ProfileData profile, string id)
    {
        if (content.CompiledChallenge(id) is not CompiledChallenge ch) return null;
        ChallengeRecord? rec = profile.Challenges.GetValueOrDefault(id);
        bool evaluable = ch.Logic != null && ch.Params != null;
        ChallengeProgress progress = evaluable ? ch.Logic!.Progress(rec?.Progress, ch.Params!) : new ChallengeProgress(0, 1);
        bool attempted = rec?.Progress != null;
        bool completed = rec?.Completed == true;
        string text = completed ? "✔ Completed" : !evaluable ? "not available in this build" : attempted ? Text(ch.Def, progress) : "Not attempted yet";
        return new ChallengeStatus(id, ch.Def.Display, ch.Def.Description, completed, attempted, evaluable, progress, text);
    }

    /// <summary>
    /// Which outcomes the results show (ui-ux §20.4): completed ones first (registry order), else the ones whose progress
    /// changed this run, else the nearest to completion. At most <paramref name="max"/>.
    /// </summary>
    public static IReadOnlyList<ChallengeOutcome> Highlights(IReadOnlyList<ChallengeOutcome> outcomes, int max)
    {
        var done = outcomes.Where(o => o.Completed).ToList();
        if (done.Count > 0) return [.. done.Take(max)];
        var changed = outcomes.Where(o => o.After != o.Before).ToList();
        if (changed.Count > 0) return [.. changed.Take(max)];
        return [.. outcomes.OrderByDescending(o => o.After.Target > 0 ? o.After.Current / (double)o.After.Target : 0).Take(max)];
    }

    // ------------------------------------------------------------------ debug (G21)

    /// <summary><c>challenge complete &lt;id&gt;</c>: completed now, with its unlocks granted. Already completed: no change.</summary>
    public static (bool Ok, ProfileData Profile, string Output) Complete(ContentSet content, ProfileData profile, string id)
    {
        if (content.CompiledChallenge(id) is not CompiledChallenge ch) return (false, profile, $"'{id}' is not a loaded challenge");
        ChallengeRecord rec = profile.Challenges.GetValueOrDefault(id) ?? new ChallengeRecord();
        if (rec.Completed) return (true, profile, $"'{id}' is already completed");
        // The plug-in's progress stays as it was (it's the plug-in's to write); the UI shows "✔ Completed".
        var records = new Dictionary<string, ChallengeRecord>(profile.Challenges, StringComparer.Ordinal) { [id] = rec with { Completed = true } };
        (ProfileData next, string[] granted) = Grant(content, profile with { Challenges = records }, id);
        return (true, next, $"completed {ch.Def.Display}" + (granted.Length > 0 ? $"; unlocked {string.Join(", ", granted)} (from the next run)" : "; nothing new to unlock"));
    }

    /// <summary><c>challenge reset &lt;id&gt;</c>: progress and the completed flag cleared; unlocks are never revoked (G21).</summary>
    public static (bool Ok, ProfileData Profile, string Output) Reset(ContentSet content, ProfileData profile, string id)
    {
        if (content.CompiledChallenge(id) == null && !profile.Challenges.ContainsKey(id)) return (false, profile, $"'{id}' is not a loaded challenge");
        var records = new Dictionary<string, ChallengeRecord>(profile.Challenges, StringComparer.Ordinal);
        records.Remove(id);
        return (true, profile with { Challenges = records }, $"reset {id} (its unlocks stay; 'lock <id>' relocks)");
    }
}
