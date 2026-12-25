using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// What an affinity plug-in sees: the content, the player's held weapon IDs, the recipes that exist this run, and the
/// distinct <c>element:</c> tags the player's weapons carry as held (native or filled; N1 Issue 24).
/// </summary>
public readonly record struct AffinityContext(ContentSet Content, IReadOnlyList<string> Held, Func<RecipeDef, bool> RecipeAvailable, IReadOnlyList<string>? HeldElements = null);

/// <summary>
/// Shop affinity plug-ins (Q-140 (a); CLAUDE.md rule 9): each says whether a weapon card is "on-build" for a player.
/// <c>registries/shop.json</c> <c>affinity.match</c> names them; new ways to fit a build (a strain's favourite family,
/// a set bonus's tag) register here without touching <c>RollShop</c>.
/// </summary>
public static class OfferAffinity
{
    private static readonly Dictionary<string, Func<AffinityContext, WeaponDef, bool>> Registry = new(StringComparer.Ordinal)
    {
        // A copy of a weapon the player holds (it combines to the next tier, or feeds an Evolved parent's line).
        ["affinity/held-copy"] = (ctx, w) => Contains(ctx.Held, w.Id),
        // A recipe partner of a held weapon (or a parent of a held Evolved weapon: it feeds it).
        ["affinity/recipe-partner"] = (ctx, w) =>
        {
            foreach (RecipeDef r in ctx.Content.RecipeList)
            {
                int at = Array.IndexOf(r.Parents, w.Id);
                if (at < 0 || !ctx.RecipeAvailable(r)) continue;
                if (Contains(ctx.Held, r.Parents[1 - at]) || Contains(ctx.Held, r.Result)) return true;
            }
            return false;
        },
        // interactions.md §16.6 (F6, solo access to reactions): while the player holds exactly one distinct element, a
        // weapon card carrying a different element counts as a match (0 or 2+ held elements: no effect).
        ["affinity/element-complement"] = (ctx, w) =>
        {
            if (ctx.HeldElements is not { Count: 1 } held) return false;
            foreach (string t in w.Tags)
                if (t != held[0] && ctx.Content.ElementForTag(t) != null) return true;
            return false;
        },
    };

    public static IReadOnlyDictionary<string, Func<AffinityContext, WeaponDef, bool>> Matchers => Registry;

    /// <summary>Add a plug-in (packs or later code). An existing ID is replaced.</summary>
    public static void Register(string id, Func<AffinityContext, WeaponDef, bool> match) => Registry[id] = match;

    private static bool Contains(IReadOnlyList<string> list, string id)
    {
        foreach (string s in list) if (s == id) return true;
        return false;
    }

    /// <summary>
    /// The weight that makes <paramref name="onBuild"/> of <paramref name="total"/> cards about <c>targetShare</c> of draws:
    /// k·n / (k·n + rest) = t → k = t·rest / ((1 − t)·n), clamped. 1 when nothing (or everything) is on-build.
    /// </summary>
    public static float Multiplier(ShopAffinityDef a, int onBuild, int total)
    {
        int rest = total - onBuild;
        if (onBuild <= 0 || rest <= 0) return 1f;
        float k = a.TargetShare * rest / ((1f - a.TargetShare) * onBuild);
        return Math.Clamp(k, a.MinMultiplier, a.MaxMultiplier);
    }
}
