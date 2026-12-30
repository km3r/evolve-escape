using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Core.Profile;

/// <summary>
/// What a profile can use (meta-unlocks.md §2, M4 Issue 6): content whose <c>unlock</c> rule starts it unlocked, plus the
/// profile's bought or challenge-granted IDs. Exclusive mutations follow their character. Pure, so the client builds the
/// run's snapshot (<see cref="Simulation.WorldSetup.Available"/>) from it once at run start and the sim never reads the
/// profile.
/// </summary>
public static class UnlockRules
{
    /// <summary>
    /// The available character, weapon, mutation and item IDs for a profile that unlocked <paramref name="unlocks"/>,
    /// sorted (ordinal). IDs content doesn't have are ignored (dormant, Q-102).
    /// </summary>
    public static string[] Available(ContentSet content, IEnumerable<string> unlocks)
    {
        var owned = new HashSet<string>(unlocks, StringComparer.Ordinal);
        bool Open(string id) => content.StartsUnlocked(id) || owned.Contains(id);
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (CharacterDef c in content.CharacterList) if (Open(c.Id)) ids.Add(c.Id);
        foreach (WeaponDef w in content.WeaponList) if (Open(w.Id)) ids.Add(w.Id);
        foreach (ItemDef i in content.ItemList) if (Open(i.Id)) ids.Add(i.Id);
        foreach (MutationDef m in content.MutationList)
            if (Open(m.Id) && (m.Exclusive == null || ids.Contains(m.Exclusive))) ids.Add(m.Id);
        return [.. ids];
    }

    /// <summary>
    /// <see cref="Available(ContentSet, IEnumerable{string})"/> on one step of the ladder (Q-230): without the content of the
    /// systems the step closes, and without items that need them. An unknown or null step closes nothing.
    /// </summary>
    public static string[] Available(ContentSet content, IEnumerable<string> unlocks, string? step) => OnStep(content, Available(content, unlocks), step);

    /// <summary>Everything content has, on one step of the ladder; null when the step closes nothing (the sim's "everything").</summary>
    public static string[]? EverythingOn(ContentSet content, string? step) =>
        step != null && content.Difficulty(step) is { ClosedTools.Length: > 0 }
            ? OnStep(content, [.. content.CharacterList.Select(c => c.Id), .. content.WeaponList.Select(w => w.Id), .. content.ItemList.Select(i => i.Id), .. content.MutationList.Select(m => m.Id)], step)
            : null;

    private static string[] OnStep(ContentSet content, string[] ids, string? step)
    {
        if (step == null || content.Difficulty(step) is not { ClosedTools.Length: > 0 } d) return ids;
        var gone = new HashSet<string>(StringComparer.Ordinal);
        foreach (ToolDef t in content.Tools.Where(t => d.ClosedTools.Contains(t.Id)))
        {
            if (t.MutationKind is MutationKind kind) gone.UnionWith(content.MutationList.Where(m => m.Kind == kind).Select(m => m.Id));
            if (t.Evolved) gone.UnionWith(content.RecipeList.Select(r => r.Result));
            gone.UnionWith(content.ItemList.Where(i => i.NeedsTool == t.Id).Select(i => i.Id));
        }
        return [.. ids.Where(id => !gone.Contains(id)).OrderBy(id => id, StringComparer.Ordinal)];
    }

    /// <summary>The player-facing name of a character, weapon, mutation or item (the ID if content doesn't have it).</summary>
    public static string Display(ContentSet content, string id) =>
        content.CharacterList.FirstOrDefault(c => c.Id == id)?.Display
        ?? (content.HasWeapon(id) ? content.Weapon(id).Display : null)
        ?? content.MutationList.FirstOrDefault(m => m.Id == id)?.Display
        ?? content.ItemList.FirstOrDefault(i => i.Id == id)?.Display
        ?? id;

    /// <summary>
    /// The unlock line for the results and toasts (G21): "Sightline unlocked + Spotter Lens" names the exclusives that come
    /// along with a character; a weapon with a recipe partner adds "+ new recipe".
    /// </summary>
    public static string UnlockLine(ContentSet content, string id)
    {
        var extras = new List<string>();
        foreach (MutationDef m in content.MutationList)
            if (m.Exclusive == id && content.StartsUnlocked(m.Id)) extras.Add(m.Display);
        if (content.HasWeapon(id) && content.RecipeList.Any(r => r.Parents.Contains(id))) extras.Add("new recipe");
        return $"{Display(content, id)} unlocked" + string.Concat(extras.Select(e => " + " + e));
    }

    /// <summary>The available IDs of a profile (its installed unlocks).</summary>
    public static string[] Available(ContentSet content, ProfileData profile) => Available(content, profile.Unlocks);

    /// <summary>True when <paramref name="id"/> is lockable content (a character, weapon, mutation or item).</summary>
    public static bool IsLockable(ContentSet content, string id) =>
        content.CharacterList.Any(c => c.Id == id) || content.HasWeapon(id) || content.ItemList.Any(i => i.Id == id) || content.MutationList.Any(m => m.Id == id);

    /// <summary>
    /// The select screen's unlock box for a locked character (ui-ux §20.3): a header, then the condition lines. Research:
    /// "{rd} 80 · you have 64" and how much more; challenge: its name and condition text. Progress bars are the UI's.
    /// </summary>
    public static UnlockCondition? Condition(ContentSet content, string id, ProfileData profile)
    {
        if (content.UnlockOf(id) is not UnlockDef u || content.StartsUnlocked(id)) return null;
        string type = content.UnlockTypes.TryGetValue(u.Type, out UnlockTypeDef? t) ? t.Display : u.Type;
        if (u.Cost is int cost)
        {
            int have = profile.ResearchData;
            return new UnlockCondition(type.ToUpperInvariant(), $"{cost.ToString(CultureInfo.InvariantCulture)} · you have {have.ToString(CultureInfo.InvariantCulture)}",
                have >= cost ? "ready to unlock in the LAB" : $"{(cost - have).ToString(CultureInfo.InvariantCulture)} more · unlock in the LAB (main menu)",
                Math.Clamp(cost > 0 ? have / (float)cost : 1f, 0f, 1f), have >= cost);
        }
        if (u.Challenge is string ch && ChallengeRules.Status(content, profile, ch) is ChallengeStatus cs)
        {
            // Progress from the plug-in (M4 Issue 8): "Best: Neural 1/2", or "Not attempted yet" with no bar.
            float fraction = cs.Attempted && cs.Evaluable && cs.Progress.Target > 0 ? Math.Clamp(cs.Progress.Current / (float)cs.Progress.Target, 0f, 1f) : -1f;
            return new UnlockCondition(type.ToUpperInvariant(), cs.Display, cs.Text, fraction, false) { Condition = cs.Description };
        }
        return new UnlockCondition("LOCKED", "not available in this build", "", -1f, false);
    }
}

/// <summary>A locked thing's unlock box: kind ("RESEARCH"), the main line, a detail line, progress 0–1 (−1 = none), affordable now.</summary>
public sealed record UnlockCondition(string Kind, string Line, string Detail, float Progress, bool Affordable)
{
    /// <summary>A challenge's condition text (data), for the column and the Details Unlock page; empty otherwise.</summary>
    public string Condition { get; init; } = "";
}

/// <summary>
/// Debug console lines that change the profile, not the sim (meta-unlocks.md §4 "Debug commands"): <c>research add
/// &lt;n&gt;</c>, <c>unlock &lt;id&gt;</c>, <c>lock &lt;id&gt;</c>. Pure; the client saves the result and taints the session.
/// Unlocks apply from the next run (the running one keeps its snapshot).
/// </summary>
public static class ProfileConsole
{
    public const string Usage =
        "  research add <n>                add research data to the profile (negative takes it; never below 0)\n" +
        "  unlock <id>                     unlock content for the profile (from the next run)\n" +
        "  lock <id>                       relock content the profile unlocked (debug)\n" +
        "  challenge complete <id>         complete a challenge and grant its unlocks (from the next run)\n" +
        "  challenge reset <id>            clear a challenge's progress and completed flag (never relocks)\n";

    /// <summary>Null when the line isn't a profile command; else whether it worked, the new profile and a message.</summary>
    public static (bool Ok, ProfileData Profile, string Output)? Execute(ContentSet content, ProfileData profile, string line)
    {
        string[] t = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (t.Length == 0) return null;
        switch (t[0].ToLowerInvariant())
        {
            case "research":
                if (t.Length != 3 || t[1] != "add" || !int.TryParse(t[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                    return (false, profile, "usage: research add <n>");
                long next = Math.Clamp((long)profile.ResearchData + n, 0, int.MaxValue);
                return (true, profile with { ResearchData = (int)next }, $"research data: {next}");
            case "unlock":
            case "lock":
            {
                if (t.Length != 2) return (false, profile, $"usage: {t[0]} <id>");
                string id = t[1];
                if (!UnlockRules.IsLockable(content, id)) return (false, profile, $"'{id}' is not a character, weapon, mutation or item");
                if (content.StartsUnlocked(id)) return (false, profile, $"'{id}' starts unlocked");
                bool has = profile.Unlocks.Contains(id);
                if (t[0] == "unlock")
                    return has ? (true, profile, $"'{id}' is already unlocked")
                        : (true, profile with { Unlocks = [.. profile.Unlocks.Append(id).OrderBy(x => x, StringComparer.Ordinal)], NewUnlocks = [.. profile.NewUnlocks.Append(id).Distinct()] },
                           $"unlocked {id} (from the next run)");
                return !has ? (true, profile, $"'{id}' is already locked")
                    : (true, profile with { Unlocks = [.. profile.Unlocks.Where(x => x != id)], NewUnlocks = [.. profile.NewUnlocks.Where(x => x != id)] }, $"locked {id} (from the next run)");
            }
            case "challenge":
            {
                if (t.Length != 3 || t[1] is not ("complete" or "reset")) return (false, profile, "usage: challenge complete|reset <id>");
                return t[1] == "complete" ? ChallengeRules.Complete(content, profile, t[2]) : ChallengeRules.Reset(content, profile, t[2]);
            }
            default:
                return null;
        }
    }
}
