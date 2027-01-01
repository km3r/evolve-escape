using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Bots;

/// <summary>
/// What the sensible and fusion-seeking shoppers share: what an item is roughly worth to this player. The price is the
/// designer's own estimate; cards that do nothing for the weapons held are worth nothing, and each further copy a bit less.
/// Nobody knows exact values in a shop, so this stays rough on purpose.
/// </summary>
internal static class CardSense
{
    /// <summary>An item of price 30 counts like a tenth more damage.</summary>
    private const float PerPrice = 0.0035f, Repeat = 0.85f;

    public static float Item(World w, int p, string id)
    {
        ItemDef d = w.Content.Item(id);
        List<Pairing> fits = w.Fits(p, d.Modifiers, d.Effects, null);
        float fit = 1f;
        foreach (Pairing x in fits)
        {
            if (x.Kind == PairingKind.FitsNone) return 0f;
            if (x.Kind == PairingKind.Fits && x.Of > 0) fit = 0.5f + 0.7f * x.Count / x.Of;
        }
        int have = w.Items(p).Count(x => x == id);
        return Math.Max(d.Price, 15) * PerPrice * fit * SimMath.Pow(Repeat, have);
    }
}

/// <summary>
/// <c>sensible</c>: a person who plays to win without a plan. Weapons by the damage they really add (a full loadout only swaps
/// its weakest), fusions when they come up and never sold again, then items that fit, and rerolls with money left over.
/// </summary>
public sealed class SensiblePolicy : BuildPolicy
{
    public override string Id => "sensible";
    protected override bool TakesFusions => true;

    /// <summary>Below this much more damage a card isn't worth the click.</summary>
    private const float Useful = 0.03f;

    protected override int MaxRerolls(BotTurn t) => t.World.Currency(t.Slot) > 4 * t.World.WeaponPrice(1) ? 4 : 2;

    /// <summary>People aim by hand part of the time: an aimed weapon counts between its two rates.</summary>
    private static float Dps(World w, int p, string id, int tier) => 0.6f * w.EstimateDps(p, id, tier) + 0.4f * w.EstimateDps(p, id, tier, byHand: false);

    private static bool Evolved(World w, string id) => w.Content.RecipeByResult(id) != null;

    protected override float? CardValue(BotTurn t, int index, ShopOffer o)
    {
        World w = t.World;
        int p = t.Slot;
        float worth;
        if (o.Kind == ShopOfferKind.Item) worth = CardSense.Item(w, p, o.Id);
        else
        {
            if (w.WhyCannotHold(p, o.Id) != null) return null;
            float have = 0f, worst = float.MaxValue;
            bool partner = false;
            for (int i = 0; i < w.WeaponCount(p); i++)
            {
                string held = w.WeaponId(p, i);
                float dps = Dps(w, p, held, w.WeaponAt(p, i).Tier);
                have += dps;
                if (!Evolved(w, held)) worst = MathF.Min(worst, dps);
                partner |= w.RecipeFor(held, o.Id) != null;
            }
            bool twin = IsTwin(w, p, o), full = w.WeaponCount(p) >= w.WeaponSlotCount(p);
            float add = twin ? Dps(w, p, o.Id, o.Tier + 1) - Dps(w, p, o.Id, o.Tier) : Dps(w, p, o.Id, o.Tier);
            if (full && !twin)
            {
                if (w.CanPlaceWeapon(p, o.Id, o.Tier)) add = MathF.Max(0.2f * have, 1f); // feeds or makes an Evolved weapon
                else if (worst == float.MaxValue) return null;
                else add -= worst;
            }
            if (add <= 0f) return null;
            worth = SimMath.Log((MathF.Max(have, 1f) + add) / MathF.Max(have, 1f)) + (partner && !twin ? 0.1f : 0f);
        }
        return worth < Useful ? null : worth / SimMath.Pow(Math.Max(1, o.Price), 0.7f);
    }

    /// <summary>Only ranks what to sell (the card's own value already counts the loss): the weakest, never a fusion.</summary>
    protected override float HeldValue(BotTurn t, int index)
    {
        World w = t.World;
        string id = w.WeaponId(t.Slot, index);
        return Evolved(w, id) ? float.MaxValue : Dps(w, t.Slot, id, w.WeaponAt(t.Slot, index).Tier) * 1e-7f;
    }

    protected override float PickScore(BotTurn t, PickOffer offer, int i) => offer.Kind switch
    {
        PickKind.Item => CardSense.Item(t.World, t.Slot, offer.Cards[i].Id) * 1000f,
        PickKind.Mutation => base.PickScore(t, offer, i) + (t.World.Fits(t.Slot, t.World.Content.Mutation(offer.Cards[i].Id)) ? 0f : -100f),
        _ => base.PickScore(t, offer, i),
    };
}
