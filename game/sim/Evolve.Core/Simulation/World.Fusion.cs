using System;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>
/// Fusion (M2 Issue 11; progression.md §4, economy-m2.md §4): two specific weapons, both tier 2+, plus a fee, become
/// a hand-made Evolved weapon in one slot. Parents above tier 2 refund part of their extra tiers' sell value. Evolved
/// weapons never fuse or combine again. Recipes are data (<c>recipes/</c>).
/// </summary>
public sealed partial class World
{
    /// <summary>The recipe for the weapons at loadout slots <paramref name="a"/> and <paramref name="b"/>, or null.</summary>
    public RecipeDef? RecipeFor(int slot, int a, int b)
    {
        if (a == b || a < 0 || b < 0 || a >= _loadout[slot].Count || b >= _loadout[slot].Count) return null;
        return _content.RecipeFor(_content.WeaponList[_loadout[slot][a].Weapon].Id, _content.WeaponList[_loadout[slot][b].Weapon].Id);
    }

    /// <summary>The fusion fee now, after the player's discounts (floored at a share of the full fee).</summary>
    public int FusionFee(int slot)
    {
        // Discounts (Recipe Scanner, special shops) sum in stat/fusion-fee; the fee never drops below a quarter (economy-m2.md §4).
        float discount = _content.Stats.ByRole(StatRole.FusionFee) is StatDef s ? PlayerStat(slot, s).Value : 0f;
        if (SpecialShopOpen) discount -= ShopRules.SpecialShop.FusionFeeDiscount; // the Special shop break (never carries over)
        return Inflate(ShopRules.FusionFee * MathF.Max(0.25f, 1f + discount));
    }

    /// <summary>What fusing pays back for parents above tier 2: a share of (sell value − a tier-2 sell value) each.</summary>
    public int FusionRefund(int slot, int a, int b)
    {
        ShopRulesDef r = ShopRules;
        float t2 = r.SellFraction * WeaponPrice(2), refund = 0f;
        foreach (int i in new[] { a, b })
            if (_loadout[slot][i].Tier > 2) refund += r.FusionRefundShare * (SellValue(slot, i) - t2);
        return (int)MathF.Round(refund);
    }

    internal ActionResult Fuse(int slot, int a, int b)
    {
        if (a < 0 || b < 0 || a >= _loadout[slot].Count || b >= _loadout[slot].Count || a == b) return ActionResult.Fail("pick two of your weapons");
        WeaponSlot wa = _loadout[slot][a], wb = _loadout[slot][b];
        if (IsEvolved(wa.Weapon) || IsEvolved(wb.Weapon)) return ActionResult.Fail("Evolved weapons never fuse again");
        if (RecipeFor(slot, a, b) is not RecipeDef recipe) return ActionResult.Fail("these two don't fuse");
        int gate = ShopRules.FusionMinTier;
        if (wa.Tier < gate || wb.Tier < gate) return ActionResult.Fail($"both weapons must be tier {gate}+");
        if (WhyCannotHold(slot, recipe.Result) is string why) return ActionResult.Fail(why);
        int fee = FusionFee(slot);
        if (!TrySpend(slot, fee)) return ActionResult.Fail($"can't afford the fee ({fee})");
        Earn(slot, FusionRefund(slot, a, b));
        // Per-weapon state (cooldowns, charge) is consumed; the Evolved weapon starts fresh in the first parent's slot.
        int keep = Math.Min(a, b), drop = Math.Max(a, b);
        _loadout[slot][keep] = new WeaponSlot { Weapon = _content.WeaponIndex(recipe.Result), AimX = 0f, AimY = 1f, Tier = 1, LockTarget = -1, PartLock = -1 };
        _loadout[slot].RemoveAt(drop);
        RefreshCountModifiers(slot);
        _events.Add(new SimEvent(SimEventType.Fused, slot, _content.WeaponIndex(recipe.Result), _x[slot], _y[slot], 0f));
        return ActionResult.Done;
    }

    private bool IsEvolved(int weapon) => Array.IndexOf(_content.WeaponList[weapon].Tags, EngineTags.TierEvolved) >= 0;
}
