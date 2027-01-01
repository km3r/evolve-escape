using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

public enum ShopOfferKind { Weapon, Item }

/// <summary>One shop card: a weapon at a tier, or an item, at a price; locked cards survive rerolls and the next break.
/// <paramref name="Normal"/>: what it would cost anyone else, when this player's prices swing (The Gambler); 0 = the price is the normal one.</summary>
public readonly record struct ShopOffer(ShopOfferKind Kind, string Id, int Tier, int Price, bool Locked, int Normal = 0);

/// <summary>
/// The between-wave shop (M2 Issue 8; core-loop.md, economy-m2.md §2–3): per-player stock on the player's own RNG
/// stream, rolled at break start (locked cards kept, with the price they had), buy, sell, reroll (rising price), lock.
/// Prices inflate by wave; numbers live in <c>registries/shop.json</c>.
/// </summary>
public sealed partial class World
{
    private readonly ShopOffer?[][] _shop = [new ShopOffer?[8], new ShopOffer?[8], new ShopOffer?[8], new ShopOffer?[8]];
    private readonly int[] _shopRerolls = new int[SimConstants.MaxPlayers];
    /// <summary>Q-140 shop pity: breaks in a row whose shop showed no on-build weapon card.</summary>
    private readonly int[] _shopDry = new int[SimConstants.MaxPlayers];

    /// <summary>Q-140: weapon IDs that are on-build for this player (an affinity plug-in in shop.json says so).</summary>
    public HashSet<string> OnBuildWeapons(int slot)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        string[] match = ShopRules.Affinity?.Match ?? (ShopRules.Pity != null ? new ShopAffinityDef().Match : []);
        if (match.Length == 0) return set;
        var held = new List<string>();
        var elements = new List<string>();
        foreach (WeaponSlot ws in _loadout[slot])
        {
            held.Add(_content.WeaponList[ws.Weapon].Id);
            foreach (string t in EffectiveTags(slot, ws.Weapon))
                if (_content.ElementForTag(t) != null && !elements.Contains(t)) elements.Add(t);
        }
        var ctx = new AffinityContext(_content, held, RecipeAvailable, elements);
        foreach (WeaponDef wd in _content.WeaponList)
            foreach (string id in match)
                if (OfferAffinity.Matchers.TryGetValue(id, out var fn) && fn(ctx, wd)) { set.Add(wd.Id); break; }
        return set;
    }

    /// <summary>Q-140 explore: true when the player holds no weapon sharing a value in the explore namespace with this one.</summary>
    private bool IsNewTo(int slot, WeaponDef wd, string ns)
    {
        string prefix = ns + ":";
        bool any = false;
        foreach (string t in wd.Tags)
        {
            if (!t.StartsWith(prefix, StringComparison.Ordinal)) continue;
            any = true;
            foreach (WeaponSlot ws in _loadout[slot])
                if (Array.IndexOf(EffectiveTags(slot, ws.Weapon), t) >= 0) return false;
        }
        return any;
    }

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

    /// <summary>Shop rerolls the player has paid for this break.</summary>
    public int ShopRerolls(int slot) => _shopRerolls[slot];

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
        if (_pool is TradePool pb && pb.Initiator == slot && pb.Card == index) return ActionResult.Fail("the team is pooling for this one");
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
        return _loadout[slot].Count < _weaponSlots[slot] ? -1 : TwinFor(slot, _content.WeaponIndex(o.Id), o.Tier);
    }

    /// <summary>The held weapon a copy at this tier combines with (same weapon and tier, below the top tier, not Evolved), or -1.</summary>
    private int TwinFor(int slot, int weapon, int tier)
    {
        if (IsEvolved(weapon) || tier >= (_content.WeaponList[weapon].TierDamage ?? _content.Combat.TierDamage).Length) return -1;
        for (int i = 0; i < _loadout[slot].Count; i++)
            if (_loadout[slot][i].Weapon == weapon && _loadout[slot][i].Tier == tier) return i;
        return -1;
    }

    /// <summary>
    /// Could the player take this weapon at this tier without selling one: a free slot, or it combines, feeds a held
    /// Evolved weapon or fuses with a held one. The shop's steering (<see cref="OfferSteer"/>) reads it before a card exists.
    /// </summary>
    public bool CanPlaceWeapon(int slot, string weaponId, int tier)
    {
        if (_loadout[slot].Count < _weaponSlots[slot]) return true;
        int weapon = _content.WeaponIndex(weaponId);
        return TwinFor(slot, weapon, tier) >= 0 || FeedTargetFor(slot, weapon) >= 0 || FusePartnerFor(slot, weaponId, tier) >= 0;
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
        RollShop(slot, breakStart: false);
        return ActionResult.Done;
    }

    internal ActionResult ToggleLock(int slot, int index)
    {
        if (index < 0 || index >= OfferCount || _shop[slot][index] is not ShopOffer o) return ActionResult.Fail("nothing to lock there");
        if (_pool is TradePool pb && pb.Initiator == slot && pb.Card == index) return ActionResult.Fail("held for the pool");
        _shop[slot][index] = o with { Locked = !o.Locked };
        return ActionResult.Done;
    }

    /// <summary>At break start: a fresh reroll counter and a restocked shop for every active player.</summary>
    private void StartBreakShop()
    {
        Array.Clear(_shopRerolls);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) RollShop(p, breakStart: true);
    }

    /// <summary>
    /// Replace every card that isn't locked (bought cards included) with a new roll. Q-140 (a): weapon draws lean toward
    /// on-build weapons (<c>affinity</c>), one card shows a family the player doesn't hold (<c>explore</c>), and a run of
    /// break-start shops with nothing on-build ends in one that has a card (<c>pity</c>).
    /// </summary>
    private void RollShop(int slot, bool breakStart = true)
    {
        RollShopCards(slot, breakStart);
        if (Character(slot)?.PriceSwing is not (> 0f and var swing)) return;
        // The Gambler: every new card gets its own price; a locked one keeps the price it was locked at.
        ref Pcg32 rng = ref Rng.Player(slot);
        for (int i = 0; i < OfferCount; i++)
            if (_shop[slot][i] is ShopOffer { Locked: false } o)
                _shop[slot][i] = o with { Normal = o.Price, Price = Math.Max(1, (int)MathF.Round(o.Price * (1f + swing * (2f * rng.NextFloat() - 1f)))) };
    }

    private void RollShopCards(int slot, bool breakStart)
    {
        ShopRulesDef rules = ShopRules;
        for (int i = OfferCount; i < _shop[slot].Length; i++) _shop[slot][i] = null; // cards past this break's count (a Special shop's 5th) go
        ref Pcg32 rng = ref Rng.Player(slot);
        int[] odds = rules.TierOdds[0].Weights;
        int oddsWave = PriceWave + (SpecialShopOpen ? rules.SpecialShop.TierWaveShift : 0); // special: better tiers
        foreach (ShopTierOddsDef t in rules.TierOdds)
            if (oddsWave >= t.FromWave) odds = t.Weights;
        odds = LuckyTiers(slot, odds);
        var items = new List<ItemDef>();
        foreach (ItemDef item in _content.ItemList)
            if (item.Price > 0 && CanHoldMore(slot, item) && IsAvailable(item.Id)) items.Add(item); // unique items: offered once
        var weapons = new List<WeaponDef>();
        foreach (WeaponDef wd in _content.WeaponList)
            if (wd.InShop && !IsEvolved(_content.WeaponIndex(wd.Id)) && WhyCannotHold(slot, wd.Id) == null && IsAvailable(wd.Id)) weapons.Add(wd); // banned families aren't rolled (economy-m2.md §2)

        HashSet<string> onBuild = OnBuildWeapons(slot);
        float k = rules.Affinity is ShopAffinityDef af ? OfferAffinity.Multiplier(af, weapons.Count(x => onBuild.Contains(x.Id)), weapons.Count) : 1f;

        // Steering (Q-183): a weapon's weight is its lean times how much of its tier odds is steered, and its tier is drawn
        // with the same weights, so a copy at the tier you hold beats one you can't use. No rules: the draws are untouched.
        ShopSteerDef? steer = rules.Steer is { Rules.Length: > 0 } sd ? sd : null;
        float Lean(WeaponDef x) => (onBuild.Contains(x.Id) ? k : 1f) * WeaponNudge(slot, x);
        float Steered(WeaponDef x)
        {
            if (steer == null) return 1f;
            float sum = 0f, all = 0f;
            for (int t = 0; t < odds.Length; t++)
            {
                all += odds[t];
                if (odds[t] > 0) sum += odds[t] * OfferSteer.Weight(steer!, this, slot, new OfferCandidate(x, null, t + 1));
            }
            return sum / all;
        }
        // Combo nudge: an item that goes with what they own is a little likelier; it lifts the item share a little too.
        bool weighted = steer != null || rules.Nudge != null || rules.Luck != null;
        float SteeredItem(ItemDef x) => (steer == null ? 1f : OfferSteer.Weight(steer, this, slot, new OfferCandidate(null, x, 0))) * ItemNudge(slot, x);
        int TierOf(WeaponDef x, ref Pcg32 r) => (steer == null ? RollTier(ref r, odds) : SteeredTier(slot, x, steer, odds, ref r)) + 1;
        float ItemShare()
        {
            if (!weighted || items.Count == 0) return rules.ItemChance;
            float lean = weapons.Sum(Lean);
            return lean <= 0f ? rules.ItemChance : OfferSteer.ItemChance(rules.ItemChance, items.Average(SteeredItem), weapons.Sum(x => Lean(x) * Steered(x)) / lean);
        }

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
            bool item = items.Count > 0 && (weapons.Count == 0 || rng.NextFloat() < ItemShare());
            if (item)
            {
                ItemDef it = SpecialShopOpen
                    ? items[WeightedItem(items, ref rng, x => (x.Rarity >= 3 ? rules.SpecialShop.ItemRarity3Mult : 1f) * SteeredItem(x) * RarityLuck(slot, x))] // rare stock
                    : weighted ? items[WeightedIndex(items, ref rng, x => SteeredItem(x) * RarityLuck(slot, x))]
                    : items[rng.NextInt(items.Count)];
                items.Remove(it);
                _shop[slot][i] = new ShopOffer(ShopOfferKind.Item, it.Id, 0, ItemPrice(slot, it), false);
            }
            else if (weapons.Count > 0)
            {
                WeaponDef wd = weighted ? weapons[WeightedIndex(weapons, ref rng, x => Lean(x) * Steered(x))]
                    : rules.Affinity != null ? weapons[WeightedIndex(weapons, ref rng, Lean)]
                    : weapons[rng.NextInt(weapons.Count)];
                weapons.Remove(wd);
                int tier = TierOf(wd, ref rng);
                _shop[slot][i] = new ShopOffer(ShopOfferKind.Weapon, wd.Id, tier, WeaponPrice(tier), false);
            }
            else _shop[slot][i] = null;
        }
        // Explore (Q-140): if no card is new to the player, the last unlocked card that isn't on-build becomes one.
        var placed = new HashSet<int>();
        if (rules.Explore is { Slots: > 0 } ex)
        {
            int have = 0;
            for (int i = 0; i < OfferCount; i++)
                if (_shop[slot][i] is ShopOffer { Kind: ShopOfferKind.Weapon } so && IsNewTo(slot, _content.Weapon(so.Id), ex.Namespace)) { have++; placed.Add(i); }
            for (int i = OfferCount - 1; i >= 0 && have < ex.Slots; i--)
            {
                if (placed.Contains(i) || _shop[slot][i] is ShopOffer { Locked: true }
                    || _shop[slot][i] is ShopOffer { Kind: ShopOfferKind.Weapon } on && onBuild.Contains(on.Id)) continue;
                var fresh = weapons.FindAll(x => IsNewTo(slot, x, ex.Namespace));
                if (fresh.Count == 0) break;
                if (steer != null && rng.NextFloat() >= MathF.Min(1f, fresh.Average(Steered))) break; // with no room for it, the new family shows up less often too
                WeaponDef wd = steer != null ? fresh[WeightedIndex(fresh, ref rng, Steered)] : fresh[rng.NextInt(fresh.Count)];
                weapons.Remove(wd);
                if (_shop[slot][i] is ShopOffer { Kind: ShopOfferKind.Weapon } back) ReturnToPool(weapons, back.Id);
                int tier = TierOf(wd, ref rng);
                _shop[slot][i] = new ShopOffer(ShopOfferKind.Weapon, wd.Id, tier, WeaponPrice(tier), false);
                placed.Add(i);
                have++;
            }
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
                _shop[slot][lowest] = new ShopOffer(ShopOfferKind.Item, up.Id, 0, ItemPrice(slot, up), false);
            }
        }
        if (SpecialShopOpen && rules.SpecialShop.RecipeCard) PlaceRecipeCard(slot, ref rng, odds);
        if (rules.Pity is ShopPityDef pity) ShopPity(slot, pity, breakStart, onBuild, weapons, placed, ref rng, odds, steer);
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

    /// <summary>
    /// Q-140 shop pity: a shop that shows an on-build weapon card (or a Special shop) resets the count; a break-start shop
    /// with none adds one, and at <see cref="ShopPityDef.Breaks"/> its last free card becomes an on-build weapon.
    /// </summary>
    private void ShopPity(int slot, ShopPityDef pity, bool breakStart, HashSet<string> onBuild, List<WeaponDef> pool, HashSet<int> keep, ref Pcg32 rng, int[] odds, ShopSteerDef? steer)
    {
        bool shown = false;
        for (int i = 0; i < OfferCount; i++)
            if (_shop[slot][i] is ShopOffer { Kind: ShopOfferKind.Weapon } so && onBuild.Contains(so.Id) && (steer == null || CanPlaceWeapon(slot, so.Id, so.Tier))) shown = true; // steered: a copy you can't take doesn't count
        if (shown || (SpecialShopOpen && pity.ResetOnSpecial))
        {
            _shopDry[slot] = 0;
            return;
        }
        var candidates = pool.FindAll(x => onBuild.Contains(x.Id));
        if (!breakStart || candidates.Count == 0) return;
        if (++_shopDry[slot] < pity.Breaks) return;
        for (int i = OfferCount - 1; i >= 0; i--)
        {
            if (keep.Contains(i) || _shop[slot][i] is ShopOffer { Locked: true }) continue;
            WeaponDef wd = steer != null
                ? candidates[WeightedIndex(candidates, ref rng, x => Enumerable.Range(0, odds.Length).Sum(t => odds[t] * OfferSteer.Weight(steer, this, slot, new OfferCandidate(x, null, t + 1))))]
                : candidates[rng.NextInt(candidates.Count)];
            int tier = (steer != null ? SteeredTier(slot, wd, steer, odds, ref rng) : RollTier(ref rng, odds)) + 1;
            _shop[slot][i] = new ShopOffer(ShopOfferKind.Weapon, wd.Id, tier, WeaponPrice(tier), false);
            _shopDry[slot] = 0;
            return;
        }
    }

    /// <summary>A tier (0-based) by the wave's odds times the steering of this weapon at each tier.</summary>
    private int SteeredTier(int slot, WeaponDef wd, ShopSteerDef steer, int[] odds, ref Pcg32 rng)
    {
        List<int> tiers = [.. Enumerable.Range(0, odds.Length).Where(t => odds[t] > 0)];
        return tiers[WeightedIndex(tiers, ref rng, t => odds[t] * OfferSteer.Weight(steer, this, slot, new OfferCandidate(wd, null, t + 1)))];
    }

    private void ReturnToPool(List<WeaponDef> pool, string id)
    {
        WeaponDef wd = _content.Weapon(id);
        if (!pool.Contains(wd)) pool.Add(wd);
    }

    private static int WeightedIndex<T>(List<T> list, ref Pcg32 rng, Func<T, float> weight)
    {
        float total = 0f;
        foreach (T x in list) total += weight(x);
        float r = rng.NextFloat() * total;
        for (int i = 0; i < list.Count; i++)
        {
            r -= weight(list[i]);
            if (r < 0f) return i;
        }
        return list.Count - 1;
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
            StateHash.Mix(ref h, _shopDry[p]);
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
                if (s.Normal > 0) StateHash.Mix(ref h, s.Normal);
                StateHash.Mix(ref h, s.Locked);
            }
        }
    }
}
