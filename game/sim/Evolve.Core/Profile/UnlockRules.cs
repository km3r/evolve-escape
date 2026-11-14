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
        if (u.Challenge is string ch && content.Challenge(ch) is ChallengeDef cd)
            return new UnlockCondition(type.ToUpperInvariant(), cd.Display, cd.Description, -1f, false);
        return new UnlockCondition("LOCKED", "not available in this build", "", -1f, false);
    }
}

/// <summary>A locked thing's unlock box: kind ("RESEARCH"), the main line, a detail line, progress 0–1 (−1 = none), affordable now.</summary>
public sealed record UnlockCondition(string Kind, string Line, string Detail, float Progress, bool Affordable);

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
        "  lock <id>                       relock content the profile unlocked (debug)\n";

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
            default:
                return null;
        }
    }
}
