using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;

namespace Evolve.Core.Runs;

/// <summary>
/// Which weapon a character may start a run with (piece 5 of the 2026-12-29 review): its own start, or one of its
/// <see cref="CharacterDef.StartingChoices"/>, or anything (<see cref="CharacterDef.StartingAny"/>). The pick goes into
/// <see cref="Simulation.WorldSetup.PlayerWeapons"/>, so replays and retries carry it; "" there is the character's own start.
/// </summary>
public static class StartRules
{
    /// <summary>
    /// The weapons a player can choose from, the character's own start first, then the choices the profile has unlocked
    /// (<paramref name="available"/>; null = everything). By family, then name, when it can be any weapon.
    /// </summary>
    public static IReadOnlyList<string> Options(ContentSet content, CharacterDef c, IReadOnlySet<string>? available = null)
    {
        string own = c.StartingWeapons[0];
        IEnumerable<string> more = c.StartingAny
            ? content.WeaponList.Where(w => IsBase(w) && CanHold(c, w)).OrderBy(Family, StringComparer.Ordinal).ThenBy(w => w.Display, StringComparer.Ordinal).Select(w => w.Id)
            : c.StartingChoices.Where(content.HasWeapon);
        return [own, .. more.Where(id => id != own && (available == null || available.Contains(id)))];
    }

    /// <summary>A weapon the shop sells at tier 1: not an Evolved one, not a part of another.</summary>
    internal static bool IsBase(WeaponDef w) => w.InShop && !w.Part && !w.Tags.Contains(EngineTags.TierEvolved);

    internal static bool CanHold(CharacterDef c, WeaponDef w) =>
        (c.OnlyUse.Length == 0 || w.Tags.Any(c.OnlyUse.Contains)) && !w.Tags.Any(c.CannotUse.Contains);

    private static string Family(WeaponDef w) => w.Tags.FirstOrDefault(t => t.StartsWith("family:", StringComparison.Ordinal)) ?? "";
}
