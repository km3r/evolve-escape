using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

public enum ShopOfferKind { Weapon, Item }

/// <summary>One shop card: a weapon at a tier, or an item, at a price; locked cards survive rerolls and the next break.</summary>
public readonly record struct ShopOffer(ShopOfferKind Kind, string Id, int Tier, int Price, bool Locked);

/// <summary>
/// The between-wave shop (M2 Issue 8; core-loop.md, economy-m2.md §2–3): per-player stock on the player's own RNG
/// stream, rolled at break start (locked cards kept, with the price they had), buy, sell, reroll (rising price), lock.
/// Prices inflate by wave; numbers live in <c>registries/shop.json</c>.
/// </summary>
public sealed partial class World
{
    private readonly ShopOffer?[][] _shop = [new ShopOffer?[8], new ShopOffer?[8], new ShopOffer?[8], new ShopOffer?[8]];
    private readonly int[] _shopRerolls = new int[SimConstants.MaxPlayers];

    private ShopRulesDef ShopRules => _content.Shop;

    /// <summary>True while this break's shop runs the Special shop rules (the branch reward, M3 Issue 10).</summary>
    public bool SpecialShopOpen => InBreak && _breakShopRules == "specialShop";

    /// <summary>Cards on offer this break.</summary>
    private int OfferCount => SpecialShopOpen ? Math.Min(8, ShopRules.SpecialShop.Offers) : ShopRules.OffersPerBreak;

    /// <summary>The player's shop cards (null = bought, an empty card). Length = offers per break.</summary>
    /// <summary>Tests: put a weapon card in a shop slot at its normal price.</summary>
    internal void StockWeaponForTest(int slot, int index, string weaponId, int tier) =>
        _shop[slot][index] = new ShopOffer(ShopOfferKind.Weapon, weaponId, tier, WeaponPrice(tier), false);

    public ReadOnlySpan<ShopOffer?> ShopOffers(int slot) => _shop[slot].AsSpan(0, Math.Min(_shop[slot].Length, OfferCount));

    /// <summary>A base price inflated to the current wave: <c>round(base × (1 + inflation × (w − 1)))</c>.</summary>
    public int Inflate(float basePrice) => (int)MathF.Round(basePrice * (1f + ShopRules.Inflation * (PriceWave - 1)));

    /// <summary>A weapon's shop price at a tier this wave.</summary>
    public int WeaponPrice(int tier) => Inflate(ShopRules.WeaponPrice[Math.Clamp(tier, 1, ShopRules.WeaponPrice.Length) - 1]);

    /// <summary>What selling the player's weapon at <paramref name="index"/> pays now.</summary>
    public int SellValue(int slot, int index) =>
        index >= 0 && index < _loadout[slot].Count
            ? (int)MathF.Round(ShopRules.SellFraction * WeaponPrice(IsEvolved(_loadout[slot][index].Weapon)
                ? Math.Min(4, _loadout[slot][index].Tier + ShopRules.EvolvedSellTierOffset) // Q-109: an Evolved weapon sells by its level
                : _loadout[slot][index].Tier))
            : 0;

    /// <summary>What the next shop reroll costs this break.</summary>
    public int ShopRerollCost(int slot)
    {
        RerollRulesDef r = Progression.Rerolls;
        float baseCost = r.Base + r.PerWave * (PriceWave - 1);
        return Math.Max(r.Min, (int)MathF.Round(r.ShopFactor * baseCost * (1f + r.Step * _shopRerolls[slot])));
    }

    internal ActionResult Buy(int slot, int index, string? target = null)
    {
        if (index < 0 || index >= OfferCount || _shop[slot][index] is not ShopOffer o) return ActionResult.Fail("nothing to buy there");
        int feed = -1;
        if (o.Kind == ShopOfferKind.Weapon)
        {
            if (WhyCannotHold(slot, o.Id) is string why) return ActionResult.Fail(why);
            // Q-109: a parent copy feeds its held Evolved weapon: when asked, or with a full loadout and no twin to combine.
            feed = FeedTargetFor(slot, _content.WeaponIndex(o.Id));
            bool full = _loadout[slot].Count >= _weaponSlots[slot];
            if (target == "feed" && feed < 0) return ActionResult.Fail("no Evolved weapon of yours takes this");
            if (target != "feed" && (target == "add" || !full || BuyCombinesInto(slot, index) >= 0)) feed = -1;
            if (target == "add" && full) return ActionResult.Fail("no free weapon slot (sell one first)");
            if (full && feed < 0 && BuyCombinesInto(slot, index) < 0)
                return ActionResult.Fail("no free weapon slot (sell one first)");
        }
        if (!TrySpend(slot, o.Price)) return ActionResult.Fail($"can't afford ({o.Price})");
        if (o.Kind == ShopOfferKind.Weapon)
        {
            int twin = BuyCombinesInto(slot, index);
            if (feed >= 0) AddFeedPoints(slot, feed, FeedPoints(o.Tier));
            else if (twin >= 0)
            {
                // Full loadout + a twin held: the bought copy combines straight into it (QA plan G02; combining is free).
                WeaponSlot ws = _loadout[slot][twin];
                ws.Tier++;
                ws.Cooldown = 0f;
                _loadout[slot][twin] = ws;
                RefreshCountModifiers(slot);
            }
            else AddWeapon(slot, o.Id, o.Tier);
        }
        else GiveItem(slot, o.Id);
        _shop[slot][index] = null;
        return ActionResult.Done;
    }

    /// <summary>
    /// With a full loadout, the held weapon a bought weapon card combines into (same weapon and tier, below the top tier,
    /// not Evolved), or -1. With a free slot the buy just adds the weapon (combine stays a separate choice).
    /// </summary>
    public int BuyCombinesInto(int slot, int index)
    {
        if (index < 0 || index >= OfferCount || _shop[slot][index] is not ShopOffer o || o.Kind != ShopOfferKind.Weapon) return -1;
        if (_loadout[slot].Count < _weaponSlots[slot]) return -1;
        int weapon = _content.WeaponIndex(o.Id);
        if (IsEvolved(weapon)) return -1;
        int max = (_content.WeaponList[weapon].TierDamage ?? _content.Combat.TierDamage).Length;
        if (o.Tier >= max) return -1;
        for (int i = 0; i < _loadout[slot].Count; i++)
            if (_loadout[slot][i].Weapon == weapon && _loadout[slot][i].Tier == o.Tier) return i;
        return -1;
    }

    internal ActionResult Sell(int slot, int weaponIndex)
    {
        if (weaponIndex < 0 || weaponIndex >= _loadout[slot].Count) return ActionResult.Fail("no weapon there");
        if (_loadout[slot].Count == 1) return ActionResult.Fail("you need at least one weapon");
        int value = SellValue(slot, weaponIndex);
        _loadout[slot].RemoveAt(weaponIndex);
        RefreshCountModifiers(slot);
        Earn(slot, value);
        return ActionResult.Done;
    }

    internal ActionResult RerollShop(int slot)
    {
        // Every card locked: a reroll would change nothing, so it is refused and costs nothing (QA plan G06).
        if (WhyCannotRerollShop(slot) == "all cards locked") return ActionResult.Fail("all cards locked");
        int cost = ShopRerollCost(slot);
        if (!TrySpend(slot, cost)) return ActionResult.Fail($"can't afford ({cost})");
        _shopRerolls[slot]++;
        RollShop(slot);
        return ActionResult.Done;
    }

    internal ActionResult ToggleLock(int slot, int index)
    {
        if (index < 0 || index >= OfferCount || _shop[slot][index] is not ShopOffer o) return ActionResult.Fail("nothing to lock there");
        _shop[slot][index] = o with { Locked = !o.Locked };
        return ActionResult.Done;
    }

    /// <summary>At break start: a fresh reroll counter and a restocked shop for every active player.</summary>
    private void StartBreakShop()
    {
        Array.Clear(_shopRerolls);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) RollShop(p);
    }

    /// <summary>Replace every card that isn't locked (bought cards included) with a new roll.</summary>
    private void RollShop(int slot)
    {
        ShopRulesDef rules = ShopRules;
        for (int i = OfferCount; i < _shop[slot].Length; i++) _shop[slot][i] = null; // cards past this break's count (a Special shop's 5th) go
        ref Pcg32 rng = ref Rng.Player(slot);
        int[] odds = rules.TierOdds[0].Weights;
        int oddsWave = PriceWave + (SpecialShopOpen ? rules.SpecialShop.TierWaveShift : 0); // special: better tiers
        foreach (ShopTierOddsDef t in rules.TierOdds)
            if (oddsWave >= t.FromWave) odds = t.Weights;
        var items = new List<ItemDef>();
        foreach (ItemDef item in _content.ItemList)
            if (item.Price > 0 && !(item.Unique && _ownedItems[slot].Contains(item.Id)) && IsAvailable(item.Id)) items.Add(item); // unique items: offered once
        var weapons = new List<WeaponDef>();
        foreach (WeaponDef wd in _content.WeaponList)
            if (wd.InShop && !IsEvolved(_content.WeaponIndex(wd.Id)) && WhyCannotHold(slot, wd.Id) == null && IsAvailable(wd.Id)) weapons.Add(wd); // banned families aren't rolled (economy-m2.md §2)

        // No duplicate cards in one shop (locked cards count): what's already on offer leaves the pools.
        for (int i = 0; i < OfferCount; i++)
            if (_shop[slot][i] is ShopOffer { Locked: true } kept)
            {
                items.RemoveAll(x => x.Id == kept.Id);
                weapons.RemoveAll(x => x.Id == kept.Id);
            }
        for (int i = 0; i < OfferCount; i++)
        {
            if (_shop[slot][i] is ShopOffer { Locked: true }) continue;
            bool item = items.Count > 0 && (weapons.Count == 0 || rng.NextFloat() < rules.ItemChance);
            if (item)
            {
                ItemDef it = SpecialShopOpen
                    ? items[WeightedItem(items, ref rng, x => x.Rarity >= 3 ? rules.SpecialShop.ItemRarity3Mult : 1f)] // rare stock
                    : items[rng.NextInt(items.Count)];
                items.Remove(it);
                _shop[slot][i] = new ShopOffer(ShopOfferKind.Item, it.Id, 0, Inflate(it.Price), false);
            }
            else if (weapons.Count > 0)
            {
                WeaponDef wd = weapons[rng.NextInt(weapons.Count)];
                weapons.Remove(wd);
                int tier = RollTier(ref rng, odds) + 1;
                _shop[slot][i] = new ShopOffer(ShopOfferKind.Weapon, wd.Id, tier, WeaponPrice(tier), false);
            }
            else _shop[slot][i] = null;
        }
        if (SpecialShopOpen && rules.SpecialShop.MinItemRarity > 0)
        {
            // If items are on offer, at least one is uncommon or better (branch-rewards.md §1.5).
            bool anyItem = false, good = false;
            int lowest = -1;
            for (int i = 0; i < OfferCount; i++)
                if (_shop[slot][i] is ShopOffer { Kind: ShopOfferKind.Item } so)
                {
                    anyItem = true;
                    int r = _content.Item(so.Id).Rarity;
                    if (r >= rules.SpecialShop.MinItemRarity) good = true;
                    else if (!so.Locked) lowest = i;
                }
            var better = items.FindAll(x => x.Rarity >= rules.SpecialShop.MinItemRarity);
            if (anyItem && !good && lowest >= 0 && better.Count > 0)
            {
                ItemDef up = better[rng.NextInt(better.Count)];
                _shop[slot][lowest] = new ShopOffer(ShopOfferKind.Item, up.Id, 0, Inflate(up.Price), false);
            }
        }
        if (SpecialShopOpen && rules.SpecialShop.RecipeCard) PlaceRecipeCard(slot, ref rng, odds);
        // Early shops always offer a weapon (C10): if none rolled, the last unlocked item card becomes one.
        if (PriceWave <= rules.GuaranteeWeaponThroughWave && weapons.Count > 0)
        {
            bool hasWeapon = false;
            for (int i = 0; i < OfferCount; i++)
                if (_shop[slot][i] is ShopOffer { Kind: ShopOfferKind.Weapon }) hasWeapon = true;
            for (int i = OfferCount - 1; i >= 0 && !hasWeapon; i--)
            {
                if (_shop[slot][i] is ShopOffer { Locked: true }) continue;
                WeaponDef wd = weapons[rng.NextInt(weapons.Count)];
                int tier = RollTier(ref rng, odds) + 1;
                _shop[slot][i] = new ShopOffer(ShopOfferKind.Weapon, wd.Id, tier, WeaponPrice(tier), false);
                hasWeapon = true;
            }
        }
    }

    /// <summary>Special shop: one unlocked card becomes a fusion partner of a weapon the player holds at the fusion tier
    /// (one they can hold), at a random tier ≥ the fusion tier (branch-rewards.md §1.5). None possible: unchanged.</summary>
    private void PlaceRecipeCard(int slot, ref Pcg32 rng, int[] odds)
    {
        var partners = new List<string>();
        foreach (WeaponSlot ws in _loadout[slot])
        {
            if (ws.Tier < ShopRules.FusionMinTier) continue;
            string held = _content.WeaponList[ws.Weapon].Id;
            foreach (RecipeDef r in _content.RecipeList)
            {
                int i = Array.IndexOf(r.Parents, held);
                if (i < 0 || !RecipeAvailable(r)) continue; // a recipe with a locked parent doesn't exist this run
                string other = r.Parents[1 - i];
                if (_content.Weapon(other).InShop && WhyCannotHold(slot, other) == null && !partners.Contains(other)) partners.Add(other);
            }
        }
        if (partners.Count == 0) return;
        for (int i = OfferCount - 1; i >= 0; i--)
        {
            if (_shop[slot][i] is ShopOffer { Locked: true }) continue;
            string id = partners[rng.NextInt(partners.Count)];
            int tier = Math.Max(ShopRules.FusionMinTier, RollTier(ref rng, odds) + 1);
            _shop[slot][i] = new ShopOffer(ShopOfferKind.Weapon, id, tier, WeaponPrice(tier), false);
            return;
        }
    }

    private void MixShopHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _shopRerolls[p]);
            foreach (ShopOffer? o in _shop[p])
            {
                if (o is not ShopOffer s)
                {
                    StateHash.Mix(ref h, -1);
                    continue;
                }
                StateHash.Mix(ref h, (int)s.Kind);
                StateHash.Mix(ref h, s.Id);
                StateHash.Mix(ref h, s.Tier);
                StateHash.Mix(ref h, s.Price);
                StateHash.Mix(ref h, s.Locked);
            }
        }
    }
}
