using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>A card the shop could roll: a weapon at a tier (1–4), or an item.</summary>
public readonly record struct OfferCandidate(WeaponDef? Weapon, ItemDef? Item, int Tier);

/// <summary>
/// Shop steering plug-ins (Q-183, user 2026-12-22: "steer probabilities without fully just stopping"; CLAUDE.md rule 9):
/// each says whether a possible card is in some state for a player, and <c>registries/shop.json</c> <c>steer.rules</c>
/// gives that state a weight. A card's chance is multiplied by the weight of every rule that matches it. Weights are above
/// 0 (the loader checks), so a steered card gets rarer or more common, never impossible. New reasons register here.
/// </summary>
public static class OfferSteer
{
    private static readonly Dictionary<string, Func<World, int, OfferCandidate, bool>> Registry = new(StringComparer.Ordinal)
    {
        // A weapon this player couldn't take now without selling one: no free slot, and it doesn't combine, feed or fuse.
        ["steer/no-room"] = (w, p, c) => c.Weapon != null && !w.CanPlaceWeapon(p, c.Weapon.Id, c.Tier),
        // An item that only helps some weapons, none of which the player holds (the "fits none of your weapons" mark).
        ["steer/helps-nothing"] = (w, p, c) => c.Item != null && w.Fits(p, c.Item.Modifiers, c.Item.Effects, null).Exists(x => x.Kind == PairingKind.FitsNone),
        // A weapon that would fuse with a held one right now (both at the fusion tier): the last step of a fusion.
        ["steer/fuses-now"] = (w, p, c) => c.Weapon != null && w.FusePartnerFor(p, c.Weapon.Id, c.Tier) >= 0,
    };

    public static IReadOnlyDictionary<string, Func<World, int, OfferCandidate, bool>> Rules => Registry;

    /// <summary>Add a plug-in (packs or later code). An existing ID is replaced.</summary>
    public static void Register(string id, Func<World, int, OfferCandidate, bool> when) => Registry[id] = when;

    /// <summary>The product of the weights of every rule that matches (1 = not steered).</summary>
    public static float Weight(ShopSteerDef steer, World w, int slot, OfferCandidate c)
    {
        float k = 1f;
        foreach (ShopSteerRuleDef r in steer.Rules)
            if (Registry.TryGetValue(r.When, out var when) && when(w, slot, c)) k *= r.Weight;
        return k;
    }

    /// <summary>
    /// The chance that a card is an item: the base chance, moved by how much each kind's pool is steered on average. With
    /// nothing steered it is the base chance; when most weapons don't fit, items take part of their place.
    /// </summary>
    public static float ItemChance(float baseChance, float itemAverage, float weaponAverage)
    {
        float i = baseChance * itemAverage, w = (1f - baseChance) * weaponAverage;
        return i + w > 0f ? i / (i + w) : baseChance;
    }
}
