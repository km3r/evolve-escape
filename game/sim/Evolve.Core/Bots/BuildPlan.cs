using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>What a player who knows what they want goes for: a character, a start, and the pieces they buy and pick first.</summary>
/// <param name="Rerolls">Shop rerolls a break spent looking for them before settling for something else.</param>
public sealed record BuildPlan(string Character, string Start, string[] Weapons, string[] Items, string[] Mutations, string[] Stats, int Rerolls)
{
    public IEnumerable<string> Pieces => [.. Weapons, .. Items, .. Mutations, .. Stats];
    public string Key => string.Join(",", new[] { Character, Start }.Concat(Pieces.Order(StringComparer.Ordinal)).Append(Rerolls.ToString(System.Globalization.CultureInfo.InvariantCulture)));
}

/// <summary>
/// Follows a <see cref="BuildPlan"/>: shops like <see cref="SensiblePolicy"/>, but wanted cards count four times as much, it
/// locks one it can't pay yet, and it rerolls for them before it settles for other items. Every wanted piece still has
/// to be offered by the real shop and level-ups.
/// </summary>
public sealed class PlanPolicy(BuildPlan plan, string id = "plan") : SensiblePolicy
{
    public override string Id => id;
    protected override int MaxRerolls(BotTurn t) => plan.Rerolls;
    protected override int RerollReserve(BotTurn t) => 0;

    /// <summary>How much more a wanted card counts than the same card to a shopper without a plan, and the least it is worth.</summary>
    private const float Keen = 4f, Least = 0.1f;

    private bool Wanted(string weapon) => Array.IndexOf(plan.Weapons, weapon) >= 0;

    protected override float? CardValue(BotTurn t, int index, ShopOffer o)
    {
        World w = t.World;
        int p = t.Slot;
        float? plain = base.CardValue(t, index, o);
        float least = Least / SimMath.Pow(MathF.Max(1f, o.Price), 0.7f);
        if (o.Kind == ShopOfferKind.Item && Array.IndexOf(plan.Items, o.Id) >= 0) return Keen * MathF.Max(plain ?? 0f, least);
        if (o.Kind == ShopOfferKind.Weapon && Wanted(o.Id) && w.WhyCannotHold(p, o.Id) == null
            && (w.CanPlaceWeapon(p, o.Id, o.Tier) || Enumerable.Range(0, w.WeaponCount(p)).Any(i => HeldValue(t, i) < 1f))) // full: only in place of one the plan doesn't name
            return Keen * MathF.Max(plain ?? 0f, least);
        // Still looking: leave other items for after the rerolls. Weapons that help are never passed up.
        bool searching = o.Kind == ShopOfferKind.Item && w.ShopRerolls(p) < plan.Rerolls && w.WhyCannotRerollShop(p) == null && w.Currency(p) >= w.ShopRerollCost(p);
        return searching ? null : plain;
    }

    protected override float HeldValue(BotTurn t, int index) =>
        Wanted(t.World.WeaponId(t.Slot, index)) ? 20f + t.World.WeaponAt(t.Slot, index).Tier : base.HeldValue(t, index);

    protected override float PickScore(BotTurn t, PickOffer offer, int i)
    {
        string id = offer.Cards[i].Id;
        string[] wanted = offer.Kind switch { PickKind.Stat => plan.Stats, PickKind.Item => plan.Items, _ => plan.Mutations };
        int at = Array.IndexOf(wanted, id);
        if (at < 0) return base.PickScore(t, offer, i);
        // A wanted implant never replaces another wanted one.
        if (offer.Kind == PickKind.Mutation && t.World.ReplacedBy(t.Slot, id) is string old && Array.IndexOf(wanted, old) >= 0) return -200f;
        return 100_000f - at * 100f + offer.Cards[i].Tier * 30f;
    }
}
