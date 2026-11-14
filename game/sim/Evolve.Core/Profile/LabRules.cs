using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Core.Profile;

/// <summary>A Lab card's state (ui-ux §20.5 "Card states"); the order is the Lab's sort order.</summary>
public enum LabState { Affordable, Short, Challenge, Unlocked }

/// <summary>
/// One unlockable thing in the Lab (ui-ux §20.8 <c>LabCatalog</c>): its kind (<c>character</c>, <c>weapon</c>,
/// <c>mutation</c>, <c>item</c>: the content kind, the ID's prefix), state, research cost (0 for a challenge), how much is
/// missing, the challenge that grants it, and whether it is in the profile's <c>newUnlocks</c>.
/// </summary>
public sealed record LabEntry(string Id, string Kind, string Display, LabState State, int Cost, int Need, string? Challenge, bool IsNew);

/// <summary>A Lab tab: one content kind, its entries in the Lab's order, and how many are still locked.</summary>
public sealed record LabTab(string Kind, IReadOnlyList<LabEntry> Entries)
{
    public int Locked => Entries.Count(e => e.State != LabState.Unlocked);
}

/// <summary>Why a purchase was refused (or <see cref="Ok"/>). <see cref="SaveFailed"/>: the store refused it, nothing was spent.</summary>
public enum BuyStatus { Ok, Short, ChallengeOnly, AlreadyUnlocked, StartsUnlocked, Unknown, ReadOnly, SaveFailed }

/// <summary>
/// The outcome of <see cref="ProfileRules.Buy"/>: the profile after it (unchanged unless <see cref="Ok"/>), the cost, how
/// much research is missing (<see cref="BuyStatus.Short"/>) and the player-facing reason.
/// </summary>
public sealed record BuyResult(BuyStatus Status, ProfileData Profile, int Cost, int Need, string Reason)
{
    public bool Ok => Status == BuyStatus.Ok;
}

/// <summary>The results / Lab "Next:" goal (ui-ux §20.4 <c>NextGoal</c>): the text, and whether it's affordable now (🔓).</summary>
public sealed record NextGoal(string Text, bool Affordable);

/// <summary>
/// The Lab (M4 Issue 7; ui-ux §20.5, meta-unlocks.md §2): what can be unlocked, how, and the purchase itself. Pure
/// functions of the profile and content, like <see cref="ProfileRules"/>, so they are unit-tested without the client.
/// Only content with an <c>unlock</c> rule that doesn't start unlocked is listed: exclusives follow their character,
/// Evolved weapons and recipes are never lockable, and dormant IDs (content not installed) stay invisible (Q-102).
/// </summary>
public static class LabRules
{
    /// <summary>The unlockable content kinds in tab order (ui-ux §20.5: SUBJECTS · WEAPONS · MUTATIONS · ITEMS). These are
    /// content kinds (the folders and ID prefixes the loader owns), not a registry.</summary>
    public static readonly IReadOnlyList<string> Kinds = ["character", "weapon", "mutation", "item"];

    /// <summary>The content kind of an ID (its prefix), or "".</summary>
    public static string KindOf(string id) => id.IndexOf('/') is int i and > 0 ? id[..i] : "";

    private static IEnumerable<(string Id, string Display)> OfKind(ContentSet content, string kind) => kind switch
    {
        "character" => content.CharacterList.Select(c => (c.Id, c.Display)),
        "weapon" => content.WeaponList.Select(w => (w.Id, w.Display)),
        "mutation" => content.MutationList.Select(m => (m.Id, m.Display)),
        "item" => content.ItemList.Select(i => (i.Id, i.Display)),
        _ => [],
    };

    /// <summary>One entry, or null when the ID isn't Lab content (not lockable, starts unlocked and was never bought, not installed).</summary>
    public static LabEntry? Entry(ContentSet content, ProfileData profile, string id)
    {
        if (!UnlockRules.IsLockable(content, id)) return null;
        bool owned = profile.Unlocks.Contains(id, StringComparer.Ordinal);
        bool start = content.StartsUnlocked(id);
        if (start && !owned) return null; // free for everyone: not a Lab card
        UnlockDef? u = content.UnlockOf(id);
        bool isNew = profile.NewUnlocks.Contains(id, StringComparer.Ordinal);
        string display = UnlockRules.Display(content, id);
        string kind = KindOf(id);
        // Content that became `start` in an update shows as unlocked with no NEW (ui-ux §20.5 edge cases).
        if (start) return new LabEntry(id, kind, display, LabState.Unlocked, 0, 0, null, false);
        int cost = u?.Cost ?? 0;
        string? challenge = u?.Challenge;
        if (owned) return new LabEntry(id, kind, display, LabState.Unlocked, cost, 0, challenge, isNew);
        if (u?.Cost is not int c) return new LabEntry(id, kind, display, LabState.Challenge, 0, 0, challenge, isNew);
        int need = Math.Max(0, c - profile.ResearchData);
        return new LabEntry(id, kind, display, need == 0 ? LabState.Affordable : LabState.Short, c, need, challenge, isNew);
    }

    /// <summary>
    /// Every Lab tab in <see cref="Kinds"/> order (a kind with nothing lockable still gets its tab, so positions never
    /// move). Entries: affordable (cheapest first) → short (cheapest first) → challenge → unlocked; ties by ID.
    /// </summary>
    public static IReadOnlyList<LabTab> Catalog(ContentSet content, ProfileData profile) =>
        [.. Kinds.Select(kind => new LabTab(kind, [.. OfKind(content, kind)
            .Select(x => Entry(content, profile, x.Id)).OfType<LabEntry>()
            .OrderBy(e => e.State).ThenBy(e => e.State is LabState.Affordable or LabState.Short ? e.Cost : 0).ThenBy(e => e.Id, StringComparer.Ordinal)]))];

    /// <summary>How many research unlocks the profile can afford now (the main menu's LAB item, 🔓 n).</summary>
    public static int Affordable(ContentSet content, ProfileData profile) =>
        Catalog(content, profile).Sum(t => t.Entries.Count(e => e.State == LabState.Affordable));

    /// <summary>How many Lab entries are still locked (research or challenge).</summary>
    public static int Locked(ContentSet content, ProfileData profile) => Catalog(content, profile).Sum(t => t.Locked);

    /// <summary>The installed IDs in <c>newUnlocks</c> (dormant ones stay in the profile but never show, Q-102).</summary>
    public static string[] NewInstalled(ContentSet content, ProfileData profile) => [.. profile.NewUnlocks.Where(content.Contains)];

    /// <summary>
    /// The next goal (ui-ux §20.4): the cheapest affordable research unlock ("Next: Triage · ready in the LAB", + "and n
    /// more"), else the cheapest one still short ("Next: Triage, 17 more"); null when nothing is left to buy.
    /// </summary>
    public static NextGoal? Next(ContentSet content, ProfileData profile)
    {
        var research = Catalog(content, profile).SelectMany(t => t.Entries)
            .Where(e => e.State is LabState.Affordable or LabState.Short)
            .OrderBy(e => e.Need).ThenBy(e => e.Cost).ThenBy(e => e.Id, StringComparer.Ordinal).ToList();
        if (research.Count == 0) return null;
        var affordable = research.Where(e => e.State == LabState.Affordable).OrderBy(e => e.Cost).ThenBy(e => e.Id, StringComparer.Ordinal).ToList();
        if (affordable.Count > 0)
            return new NextGoal($"Next: {affordable[0].Display} · ready in the LAB" + (affordable.Count > 1 ? $" (and {affordable.Count - 1} more)" : ""), true);
        LabEntry n = research[0];
        return new NextGoal($"Next: {n.Display}, {n.Need.ToString(CultureInfo.InvariantCulture)} more", false);
    }

    /// <summary>The profile with <paramref name="ids"/> taken out of <c>newUnlocks</c> (seen in the Lab or select); the same instance when nothing changed.</summary>
    public static ProfileData MarkSeen(ProfileData profile, IEnumerable<string> ids)
    {
        var seen = new HashSet<string>(ids, StringComparer.Ordinal);
        if (!profile.NewUnlocks.Any(seen.Contains)) return profile;
        return profile with { NewUnlocks = [.. profile.NewUnlocks.Where(id => !seen.Contains(id))] };
    }

    /// <summary>The player-facing reason for a refused purchase (ui-ux §20.5 toasts).</summary>
    public static string Reason(BuyStatus status, int need) => status switch
    {
        BuyStatus.Ok => "",
        BuyStatus.Short => $"Need {need.ToString(CultureInfo.InvariantCulture)} more research data",
        BuyStatus.ChallengeOnly => "Unlocked by a challenge · see CHALLENGES",
        BuyStatus.AlreadyUnlocked => "Already unlocked",
        BuyStatus.StartsUnlocked => "Available from the start",
        BuyStatus.ReadOnly => "Read-only profile: from a newer version",
        BuyStatus.SaveFailed => "Couldn't save · nothing was spent",
        _ => "Not available in this build",
    };

    /// <summary>
    /// The atomic purchase (ui-ux §20.5, QA G10): <see cref="ProfileRules.Buy"/>, then <paramref name="save"/> the new
    /// profile. Only when the save succeeds is the new profile returned; if it fails (false or an I/O error) the result is
    /// <see cref="BuyStatus.SaveFailed"/> with the old profile, so nothing is spent and nothing unlocks.
    /// </summary>
    public static BuyResult Purchase(ContentSet content, ProfileData profile, string id, Func<ProfileData, bool> save, bool readOnly = false)
    {
        BuyResult r = ProfileRules.Buy(profile, id, content, readOnly);
        if (!r.Ok) return r;
        bool saved;
        try
        {
            saved = save(r.Profile);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            saved = false;
        }
        return saved ? r : new BuyResult(BuyStatus.SaveFailed, profile, r.Cost, 0, Reason(BuyStatus.SaveFailed, 0));
    }
}
