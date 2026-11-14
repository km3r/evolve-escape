using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Core.Runs;

/// <summary>
/// Recipe hints (M2 Issue 13; progression.md §4 "Hints"): until a recipe is discovered, a weapon names each partner by
/// its tags ("fuses with an aimed firearm weapon"); once discovered, by name and result. Discovery is presentation-only
/// meta kept in the profile (no power), so the sim never reads it.
/// </summary>
public static class RecipeHints
{
    /// <summary>
    /// One line per recipe the weapon is a parent of. <paramref name="available"/> (the run's unlock snapshot,
    /// <see cref="Simulation.World.IsAvailable"/>): a recipe with a locked parent is left out, so a hint never names a
    /// locked partner (M4 Issue 6). Null = everything is available.
    /// </summary>
    public static IReadOnlyList<string> For(ContentSet content, string weaponId, IReadOnlyCollection<string> discovered, Func<string, bool>? available = null)
    {
        var lines = new List<string>();
        foreach (RecipeDef r in content.RecipeList)
        {
            int i = Array.IndexOf(r.Parents, weaponId);
            if (i < 0) continue;
            if (available != null && !(available(r.Parents[0]) && available(r.Parents[1]))) continue;
            WeaponDef partner = content.Weapon(r.Parents[1 - i]);
            lines.Add(discovered.Contains(r.Id)
                ? $"fuses with {partner.Display} → {content.Weapon(r.Result).Display}"
                : $"fuses with {Describe(partner)}");
        }
        return lines;
    }

    /// <summary>"an aimed firearm weapon" / "a Shock tech weapon": the partner's element (else its mode) and family.</summary>
    public static string Describe(WeaponDef w)
    {
        string? Tag(string ns) => w.Tags.FirstOrDefault(t => t.StartsWith(ns + ":", StringComparison.Ordinal))?[(ns.Length + 1)..];
        string? element = Tag("element"), mode = Tag("mode"), family = Tag("family");
        string first = element != null ? char.ToUpperInvariant(element[0]) + element[1..] : mode ?? "";
        string article = first.Length > 0 && "aeiouAEIOU".Contains(first[0]) ? "an" : "a";
        return $"{article} {first} {family ?? ""} weapon".Replace("  ", " ");
    }

    /// <summary>The recipe a fusion made (by its result weapon), for marking it discovered.</summary>
    public static RecipeDef? MadeBy(ContentSet content, string resultWeaponId) =>
        content.RecipeList.FirstOrDefault(r => r.Result == resultWeaponId);
}
