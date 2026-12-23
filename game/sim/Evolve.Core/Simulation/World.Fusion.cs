using System;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>
/// Fusion (M2 Issue 11; progression.md §4; reworked by Q-109, 2026-11-13): two specific weapons, both tier 2+, plus a
/// fee, become a hand-made Evolved weapon in one slot. The parents' tiers give feed points; the Evolved weapon's level
/// (E1–E3) follows from them, and a copy of either parent fed in later adds more (no refund any more). A shop card can
/// fuse straight into a held partner, so no free slot is needed. Evolved weapons never fuse again. Recipes are data.
/// </summary>
public sealed partial class World
{
    /// <summary>The recipe for the weapons at loadout slots <paramref name="a"/> and <paramref name="b"/>, or null.</summary>
    public RecipeDef? RecipeFor(int slot, int a, int b)
    {
        if (a == b || a < 0 || b < 0 || a >= _loadout[slot].Count || b >= _loadout[slot].Count) return null;
        return RecipeFor(_content.WeaponList[_loadout[slot][a].Weapon].Id, _content.WeaponList[_loadout[slot][b].Weapon].Id);
    }

    /// <summary>The fusion fee now, after the player's discounts (floored at a share of the full fee).</summary>
    public int FusionFee(int slot)
    {
        // Discounts (Recipe Scanner, special shops) sum in stat/fusion-fee; the fee never drops below a quarter (economy-m2.md §4).
        float discount = _content.Stats.ByRole(StatRole.FusionFee) is StatDef s ? PlayerStat(slot, s).Value : 0f;
        if (SpecialShopOpen) discount -= ShopRules.SpecialShop.FusionFeeDiscount; // the Special shop break (never carries over)
        return Inflate(ShopRules.FusionFee * MathF.Max(0.25f, 1f + discount));
    }

    /// <summary>Retired by Q-109 (high-tier parents now give feed points instead): always 0.</summary>
    public int FusionRefund(int slot, int a, int b) => 0;

    /// <summary>Feed points a parent copy at <paramref name="tier"/> is worth.</summary>
    public int FeedPoints(int tier)
    {
        int[] p = _content.Combat.Evolved.PointsByTier;
        return p[Math.Clamp(tier, 1, p.Length) - 1];
    }

    /// <summary>The Evolved level (1–3) for a points total.</summary>
    public int EvolvedLevelFor(int points)
    {
        int[] steps = _content.Combat.Evolved.LevelPoints;
        int level = 1;
        for (int i = 0; i < steps.Length; i++) if (points >= steps[i]) level = i + 1;
        return level;
    }

    /// <summary>The level two parent tiers fuse into (Q-109), for previews.</summary>
    public int FusedLevel(int tierA, int tierB) => EvolvedLevelFor(Math.Min(FeedPoints(tierA) + FeedPoints(tierB), _content.Combat.Evolved.LevelPoints[^1]));

    /// <summary>Points needed for the next level (the top level's total at E-max).</summary>
    public int NextLevelPoints(int level) => _content.Combat.Evolved.LevelPoints[Math.Clamp(level, 1, _content.Combat.Evolved.LevelPoints.Length) - (level >= EvolvedMaxLevel ? 1 : 0)];

    /// <summary>
    /// The held weapon a shop weapon card fuses straight into (Q-109 fuse-in: a recipe partner, not Evolved, both tiers at
    /// the gate, the result allowed), or -1.
    /// </summary>
    public int ShopFusePartner(int slot, int card)
    {
        if (card < 0 || card >= OfferCount || _shop[slot][card] is not ShopOffer o || o.Kind != ShopOfferKind.Weapon) return -1;
        return FusePartnerFor(slot, o.Id, o.Tier);
    }

    /// <summary>The held weapon that a weapon at a tier would fuse with (both at the fusion tier or above), or -1.</summary>
    internal int FusePartnerFor(int slot, string weaponId, int tier)
    {
        int gate = ShopRules.FusionMinTier;
        if (tier < gate) return -1;
        for (int i = 0; i < _loadout[slot].Count; i++)
        {
            WeaponSlot h = _loadout[slot][i];
            if (IsEvolved(h.Weapon) || h.Tier < gate) continue;
            if (RecipeFor(weaponId, _content.WeaponList[h.Weapon].Id) is RecipeDef r && WhyCannotHold(slot, r.Result) == null) return i;
        }
        return -1;
    }

    /// <summary>The top Evolved level.</summary>
    public int EvolvedMaxLevel => _content.Combat.Evolved.LevelPoints.Length;

    /// <summary>A new Evolved weapon slot from two parent tiers.</summary>
    private WeaponSlot EvolvedSlot(string result, int tierA, int tierB)
    {
        int points = Math.Min(FeedPoints(tierA) + FeedPoints(tierB), _content.Combat.Evolved.LevelPoints[^1]);
        return new WeaponSlot { Weapon = _content.WeaponIndex(result), AimX = 0f, AimY = 1f, Tier = EvolvedLevelFor(points), EvolvedPoints = points, LockTarget = -1, PartLock = -1 };
    }

    /// <summary>The held Evolved weapon (below the top level) that weapon <paramref name="weapon"/> is a parent of, or -1.</summary>
    public int FeedTargetFor(int slot, int weapon)
    {
        string id = _content.WeaponList[weapon].Id;
        for (int i = 0; i < _loadout[slot].Count; i++)
        {
            WeaponSlot e = _loadout[slot][i];
            if (!IsEvolved(e.Weapon) || e.Tier >= EvolvedMaxLevel) continue;
            if (_content.RecipeByResult(_content.WeaponList[e.Weapon].Id) is RecipeDef r && Array.IndexOf(r.Parents, id) >= 0) return i;
        }
        return -1;
    }

    /// <summary>For the Evolved weapon at <paramref name="evolved"/>: the held parent copy to feed it (highest tier first), or -1.</summary>
    public int FeedCopyFor(int slot, int evolved)
    {
        if (evolved < 0 || evolved >= _loadout[slot].Count) return -1;
        WeaponSlot e = _loadout[slot][evolved];
        if (!IsEvolved(e.Weapon) || e.Tier >= EvolvedMaxLevel || _content.RecipeByResult(_content.WeaponList[e.Weapon].Id) is not RecipeDef r) return -1;
        int best = -1;
        for (int i = 0; i < _loadout[slot].Count; i++)
        {
            if (i == evolved || Array.IndexOf(r.Parents, _content.WeaponList[_loadout[slot][i].Weapon].Id) < 0) continue;
            if (best < 0 || _loadout[slot][i].Tier > _loadout[slot][best].Tier) best = i;
        }
        return best;
    }

    /// <summary>Feed the parent copy at <paramref name="copy"/> into the Evolved weapon at <paramref name="evolved"/> (free).</summary>
    internal ActionResult Feed(int slot, int evolved, int copy)
    {
        WeaponSlot e = _loadout[slot][evolved];
        if (e.Tier >= EvolvedMaxLevel) return ActionResult.Fail($"already E{EvolvedMaxLevel}");
        AddFeedPoints(slot, evolved, FeedPoints(_loadout[slot][copy].Tier));
        _loadout[slot].RemoveAt(copy);
        RefreshCountModifiers(slot);
        return ActionResult.Done;
    }

    private void AddFeedPoints(int slot, int evolved, int points)
    {
        WeaponSlot e = _loadout[slot][evolved];
        e.EvolvedPoints = Math.Min(e.EvolvedPoints + points, _content.Combat.Evolved.LevelPoints[^1]); // overflow is lost
        e.Tier = EvolvedLevelFor(e.EvolvedPoints);
        e.Cooldown = 0f;
        _loadout[slot][evolved] = e;
        _events.Add(new SimEvent(SimEventType.Fed, slot, e.Weapon, _x[slot], _y[slot], e.Tier));
    }

    /// <summary>
    /// Buy shop card <paramref name="card"/> and fuse it straight into the held weapon at <paramref name="held"/> (Q-109): the
    /// recipe, tier gate and fee as a loadout fuse, no free slot needed.
    /// </summary>
    internal ActionResult BuyFuse(int slot, int card, int held)
    {
        if (card < 0 || card >= OfferCount || _shop[slot][card] is not ShopOffer o || o.Kind != ShopOfferKind.Weapon) return ActionResult.Fail("no weapon card there");
        if (held < 0 || held >= _loadout[slot].Count) return ActionResult.Fail("no weapon there");
        WeaponSlot h = _loadout[slot][held];
        if (IsEvolved(h.Weapon)) return ActionResult.Fail("Evolved weapons never fuse again");
        if (RecipeFor(o.Id, _content.WeaponList[h.Weapon].Id) is not RecipeDef recipe) return ActionResult.Fail("these two don't fuse");
        int gate = ShopRules.FusionMinTier;
        if (o.Tier < gate || h.Tier < gate) return ActionResult.Fail($"both weapons must be tier {gate}+");
        if (WhyCannotHold(slot, recipe.Result) is string why) return ActionResult.Fail(why);
        int fee = FusionFee(slot), total = o.Price + fee;
        if (!TrySpend(slot, total)) return ActionResult.Fail($"can't afford ({total})");
        _loadout[slot][held] = EvolvedSlot(recipe.Result, o.Tier, h.Tier);
        _shop[slot][card] = null;
        RefreshCountModifiers(slot);
        _events.Add(new SimEvent(SimEventType.Fused, slot, _content.WeaponIndex(recipe.Result), _x[slot], _y[slot], 0f));
        return ActionResult.Done;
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
        // Per-weapon state (cooldowns, charge) is consumed; the Evolved weapon starts fresh in the first parent's slot,
        // at the level its parents' tiers are worth (Q-109).
        int keep = Math.Min(a, b), drop = Math.Max(a, b);
        _loadout[slot][keep] = EvolvedSlot(recipe.Result, wa.Tier, wb.Tier);
        _loadout[slot].RemoveAt(drop);
        RefreshCountModifiers(slot);
        _events.Add(new SimEvent(SimEventType.Fused, slot, _content.WeaponIndex(recipe.Result), _x[slot], _y[slot], 0f));
        return ActionResult.Done;
    }

    private bool IsEvolved(int weapon) => Array.IndexOf(_content.WeaponList[weapon].Tags, EngineTags.TierEvolved) >= 0;
}
