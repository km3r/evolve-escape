using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Stats;

namespace Evolve.Core.Simulation;

/// <summary>How one of the player's mutations, items or set bonuses meets a weapon (ui-ux.md §5.4 "with your build").</summary>
public readonly record struct BuildLink(string Display, string Source, bool Applies, string Reason, string? BodySlot);

/// <summary>A fusion partner for a weapon: the recipe, the other parent, and whether (and where) the player holds it.</summary>
public readonly record struct FusionPartner(RecipeDef Recipe, string PartnerId, int OwnedIndex);

/// <summary>
/// What a weapon would do in this player's build (ui-ux.md §5.4, §9 <c>PreviewWeapon</c>). <see cref="Dps"/> is a rough
/// single-target estimate (base damage × tier × the player's damage pool × attack rate × expected crit); area, pierce,
/// chains, statuses and reactions are left out, so the UI labels it "est." until balance-analyst has a model.
/// </summary>
public sealed record WeaponPreview(
    string WeaponId, int Tier, float Dps, float IdleDps,
    string BestSameMode, float BestSameModeDps,
    int TwinIndex, bool CombinesOnBuy,
    IReadOnlyList<BuildLink> Links, IReadOnlyList<FusionPartner> Partners, string? CannotHold);

/// <summary>Combining a loadout weapon with its twin (§5.8 combine preview).</summary>
public readonly record struct CombinePreview(int FromTier, int ToTier, float DamageRatio, int SellBefore, int SellAfter, string? Blocked);

/// <summary>Fusing two loadout weapons (§5.8 craft preview): result, money, and why it can't happen yet.</summary>
public sealed record FusePreview(
    RecipeDef Recipe, string ResultId, int Fee, int Refund, int CurrencyAfter,
    IReadOnlyList<string> TagsKept, IReadOnlyList<string> TagsDropped, IReadOnlyList<BuildLink> Links, string? Blocked);

public sealed partial class World
{
    /// <summary>The shop reroll can't change anything: every card on offer is locked (QA plan G06).</summary>
    public string? WhyCannotRerollShop(int slot)
    {
        ReadOnlySpan<ShopOffer?> offers = ShopOffers(slot);
        bool allLocked = offers.Length > 0;
        foreach (ShopOffer? o in offers) allLocked &= o is ShopOffer { Locked: true };
        if (allLocked) return "all cards locked";
        int cost = ShopRerollCost(slot);
        return Currency(slot) < cost ? $"need {cost - Currency(slot)} more" : null;
    }

    /// <summary>Rough sustained single-target DPS for a weapon at a tier in this player's build (see <see cref="WeaponPreview"/>).</summary>
    public float EstimateDps(int slot, string weaponId, int tier, IReadOnlyCollection<string>? tags = null, bool byHand = true)
    {
        WeaponDef w = _content.Weapon(weaponId);
        tags ??= w.Tags;
        StatRegistry stats = _content.Stats;
        IReadOnlyList<ModifierDef> mods = _modifiers[slot];
        float[] curve = w.TierDamage ?? _content.Combat.TierDamage;
        float[] evo = _content.Combat.Evolved.TierDamage; // Q-109: an Evolved weapon's "tier" is its level E1-E3
        float tierMul = Array.IndexOf(w.Tags, EngineTags.TierEvolved) >= 0 ? evo[Math.Clamp(tier, 1, evo.Length) - 1] : curve[Math.Clamp(tier, 1, curve.Length) - 1];
        (float flat, _, _) = DamageFormula.DamageModifiers(stats, mods, tags);
        float hit = DamageFormula.ScaleNonHit(stats, mods, tags, w.Stats.Damage * tierMul + flat);
        StatDef? cc = stats.ByRole(StatRole.CritChance), cm = stats.ByRole(StatRole.CritMultiplier), atk = stats.ByRole(StatRole.AttackSpeed);
        float chance = cc != null ? Math.Clamp(StatEvaluator.Evaluate(cc, mods, tags).Value, 0f, 1f) : 0f;
        float mult = cm != null ? StatEvaluator.Evaluate(cm, mods, tags).Value : 1f;
        float speed = atk != null ? StatEvaluator.Evaluate(atk, mods, tags).Value : 0f;
        bool aimed = Array.IndexOf(tags.ToArray(), EngineTags.ModeAimed) >= 0;
        float rate = w.Stats.AttacksPerSecond * (1f + speed) * (aimed && !byHand ? _content.Combat.AimFallbackRate : 1f);
        return hit * (1f + chance * (mult - 1f)) * rate;
    }

    /// <summary>Everything the weapon offer modal shows for a weapon at a tier (shop card or owned tile).</summary>
    public WeaponPreview PreviewWeapon(int slot, string weaponId, int tier, int ownedIndex = -1)
    {
        WeaponDef w = _content.Weapon(weaponId);
        string[] tags = ownedIndex >= 0 && ownedIndex < _loadout[slot].Count ? EffectiveTags(slot, _loadout[slot][ownedIndex].Weapon) : w.Tags;
        float dps = EstimateDps(slot, weaponId, tier, tags);
        if (w.AutoPart is string second && w.Tags.Contains(EngineTags.ModeAuto)) dps += EstimateDps(slot, second, tier); // both parts always fire
        float idle = w.AutoPart is string part && !w.Tags.Contains(EngineTags.ModeAuto) ? EstimateDps(slot, part, tier) : Array.IndexOf(tags, EngineTags.ModeAimed) >= 0 ? EstimateDps(slot, weaponId, tier, tags, byHand: false) : dps;

        // The best weapon of the same mode the player already holds (not this one).
        string mode = ModeTag(tags);
        string best = "";
        float bestDps = 0f;
        int twin = -1;
        for (int i = 0; i < _loadout[slot].Count; i++)
        {
            if (i == ownedIndex) continue;
            WeaponSlot ws = _loadout[slot][i];
            WeaponDef held = _content.WeaponList[ws.Weapon];
            if (held.Id == weaponId && ws.Tier == tier && twin < 0) twin = i;
            if (ModeTag(held.Tags) != mode) continue;
            float d = EstimateDps(slot, held.Id, ws.Tier, EffectiveTags(slot, ws.Weapon));
            if (d > bestDps) (best, bestDps) = (held.Display, d);
        }
        bool combines = ownedIndex < 0 && twin >= 0 && _loadout[slot].Count >= _weaponSlots[slot];

        var partners = new List<FusionPartner>();
        foreach (RecipeDef r in _content.RecipeList)
        {
            int at = Array.IndexOf(r.Parents, weaponId);
            if (at < 0 || !RecipeAvailable(r)) continue; // hints never name a locked partner
            string other = r.Parents[1 - at];
            int owned = -1;
            for (int i = 0; i < _loadout[slot].Count && owned < 0; i++)
                if (i != ownedIndex && _content.WeaponList[_loadout[slot][i].Weapon].Id == other) owned = i;
            partners.Add(new FusionPartner(r, other, owned));
        }
        partners.Sort((a, b) => (b.OwnedIndex >= 0).CompareTo(a.OwnedIndex >= 0));
        return new WeaponPreview(weaponId, tier, dps, idle, best, bestDps, twin, combines, BuildLinks(slot, tags), partners, WhyCannotHold(slot, weaponId));
    }

    /// <summary>Combining the weapon at <paramref name="index"/> with its twin, before it happens.</summary>
    public CombinePreview PreviewCombine(int slot, int index)
    {
        if (index < 0 || index >= _loadout[slot].Count) return new(0, 0, 1f, 0, 0, "no weapon there");
        WeaponSlot a = _loadout[slot][index];
        float[] curve = _content.WeaponList[a.Weapon].TierDamage ?? _content.Combat.TierDamage;
        string? blocked = IsEvolved(a.Weapon) ? "Evolved weapons never combine or fuse again"
            : a.Tier >= curve.Length ? $"already tier {curve.Length}"
            : CombinePartner(slot, index) < 0 ? $"needs a second {_content.WeaponList[a.Weapon].Display} at tier {a.Tier}" : null;
        int to = Math.Min(a.Tier + 1, curve.Length);
        float ratio = curve[to - 1] / curve[Math.Clamp(a.Tier, 1, curve.Length) - 1];
        int sellAfter = (int)MathF.Round(ShopRules.SellFraction * WeaponPrice(to));
        return new CombinePreview(a.Tier, to, ratio, SellValue(slot, index), sellAfter, blocked);
    }

    /// <summary>Fusing the weapons at <paramref name="a"/> and <paramref name="b"/>, before it happens (null when they don't fuse).</summary>
    public FusePreview? PreviewFuse(int slot, int a, int b)
    {
        if (RecipeFor(slot, a, b) is not RecipeDef recipe) return null;
        WeaponSlot wa = _loadout[slot][a], wb = _loadout[slot][b];
        int gate = ShopRules.FusionMinTier, fee = FusionFee(slot), refund = FusionRefund(slot, a, b);
        string? blocked = null;
        if (IsEvolved(wa.Weapon) || IsEvolved(wb.Weapon)) blocked = "Evolved weapons never fuse again";
        else if (wa.Tier < gate || wb.Tier < gate)
        {
            WeaponSlot low = wa.Tier < gate ? wa : wb;
            blocked = $"needs T{gate}+: {_content.WeaponList[low.Weapon].Display} T{low.Tier}";
        }
        else if (WhyCannotHold(slot, recipe.Result) is string why) blocked = why;
        else if (Currency(slot) < fee) blocked = $"fee {fee} · you have {Currency(slot)}";
        WeaponDef result = _content.Weapon(recipe.Result);
        var parentTags = new HashSet<string>(EffectiveTags(slot, wa.Weapon).Concat(EffectiveTags(slot, wb.Weapon)), StringComparer.Ordinal);
        parentTags.RemoveWhere(t => t.StartsWith("tier:", StringComparison.Ordinal) || t.StartsWith("mode:", StringComparison.Ordinal));
        var kept = result.Tags.Where(parentTags.Contains).ToList();
        var dropped = parentTags.Where(t => Array.IndexOf(result.Tags, t) < 0).OrderBy(t => t, StringComparer.Ordinal).ToList();
        return new FusePreview(recipe, recipe.Result, fee, refund, Currency(slot) - fee + refund, kept, dropped, BuildLinks(slot, result.Tags), blocked);
    }

    /// <summary>
    /// The player's mutations, items and active set bonuses that are aimed at some weapons (a tag filter, a family stat, a
    /// source filter, a filtered buff or a fill) and whether this weapon gets them. Unfiltered "all weapons" bonuses are left out (noise).
    /// </summary>
    public IReadOnlyList<BuildLink> BuildLinks(int slot, IReadOnlyCollection<string> tags)
    {
        var links = new List<BuildLink>();
        foreach (string id in _mutations[slot])
        {
            MutationDef m = _content.Mutation(id);
            if (Link(m.Modifiers, m.Effects, m.Fill?.Filter, tags) is (bool applies, string reason))
                links.Add(new BuildLink(m.Display, "mutation", applies, reason, m.Slot));
        }
        foreach (string id in _ownedItems[slot].Distinct())
        {
            ItemDef it = _content.Item(id);
            if (Link(it.Modifiers, it.Effects, null, tags) is (bool applies, string reason))
                links.Add(new BuildLink(it.Display, "item", applies, reason, null));
        }
        foreach (StrainDef s in _content.StrainList)
            foreach (SetBonusDef set in s.Sets)
                if (_activeSets[slot].Contains($"{s.Id}#{set.Count}") && Link(set.Modifiers, set.Effects, null, tags) is (bool applies, string reason))
                    links.Add(new BuildLink($"{s.Display} {set.Count}★", "set", applies, reason, null));
        return links;
    }

    private (bool Applies, string Reason)? Link(ModifierDef[] mods, EffectDef[] effects, TagFilterDef? fill, IReadOnlyCollection<string> tags)
    {
        TagFilterDef? filter = fill;
        foreach (ModifierDef m in mods)
        {
            if (m.Filter != null) { filter ??= m.Filter; continue; }
            if (_content.Stats.Contains(m.Stat) && _content.Stats.Get(m.Stat).FamilyTag is string fam)
                filter ??= new TagFilterDef { All = [fam] };
        }
        foreach (EffectDef e in effects)
            if (e.If?.Source is TagFilterDef src) filter ??= src;
        foreach (EffectDef e in effects)
            foreach (VerbCallDef call in e.Do)
                filter ??= call.BuffFilter; // a buff only some weapons get (Power Cell, Culture Medium, Relay Sight)
        if (filter == null) return null;
        bool ok = TagFilter.Matches(filter, tags, out _);
        return (ok, ok ? "" : Describe(filter));
    }

    /// <summary>"aimed projectile weapons only", "tech weapons only", "not for melee".</summary>
    private static string Describe(TagFilterDef f)
    {
        static string Word(string tag) => tag[(tag.IndexOf(':') + 1)..].Replace('-', ' ');
        if (f.All.Length > 0) return string.Join(" ", f.All.Select(Word)) + " weapons only";
        if (f.Any.Length > 0) return string.Join(" or ", f.Any.Select(Word)) + " weapons only";
        if (f.None.Length > 0) return "not for " + string.Join(" or ", f.None.Select(Word)) + " weapons";
        return "";
    }

    private static string ModeTag(IReadOnlyCollection<string> tags) =>
        tags.Contains(EngineTags.ModeHybrid) ? EngineTags.ModeHybrid : tags.Contains(EngineTags.ModeAimed) ? EngineTags.ModeAimed : EngineTags.ModeAuto;
}
