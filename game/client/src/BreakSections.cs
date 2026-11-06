using System;
using System.Collections.Generic;
using System.Globalization;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Client;

/// <summary>The break panel sections the game ships with (M2). Each is a <see cref="BreakSection"/> added to <see cref="BreakPanels"/>.</summary>
public static class BreakSections
{
    /// <summary>Recipes this profile has discovered (hints show exact partners for these).</summary>
    public static HashSet<string> Discovered { get; } = new(StringComparer.Ordinal);

    /// <summary>Level-up picks (Issue 4): the oldest pending pick's cards and a reroll.</summary>
    public static void Picks(World w, int slot, List<BreakEntry> entries)
    {
        int waiting = w.PendingPicks(slot).Count;
        entries.Add(new BreakEntry($"$ {w.Currency(slot)}   ·   level {w.Level(slot)}{(waiting > 0 ? $"   ·   {waiting} pick(s) waiting" : "")}"));
        // Strains held (Issue 7): count, and * per active set bonus.
        var strains = new List<string>();
        foreach (StrainDef s in w.Content.StrainList)
        {
            int n = w.StrainCount(slot, s.Tag);
            if (n == 0) continue;
            int sets = 0;
            foreach (string k in w.ActiveSetBonuses(slot)) if (k.StartsWith(s.Id + "#", StringComparison.Ordinal)) sets++;
            strains.Add($"{s.Display} {n}{new string('*', sets)}");
        }
        if (strains.Count > 0) entries.Add(new BreakEntry("strains: " + string.Join("  ", strains)));
        if (w.CurrentOffer(slot) is not PickOffer offer)
        {
            if (waiting > 0) entries.Add(new BreakEntry("(mutation picks arrive with mutations)"));
            return;
        }
        entries.Add(new BreakEntry($"LEVEL {offer.Level}: choose a {(offer.Kind == PickKind.Stat ? "stat" : "mutation")}"));
        for (int i = 0; i < offer.Cards.Count; i++)
        {
            PickCard card = offer.Cards[i];
            string label = offer.Kind == PickKind.Stat ? Describe(w.Content, card) : DescribeMutation(w.Content, card.Id);
            string? old = offer.Kind == PickKind.Mutation ? w.ReplacedBy(slot, card.Id) : null;
            int cardIndex = i;
            Func<IReadOnlyList<StatChange>> preview = () =>
            {
                (List<ModifierDef> added, List<ModifierDef> removed) = w.OfferModifiers(slot, cardIndex);
                return w.PreviewStats(slot, added, removed);
            };
            if (old == null)
            {
                entries.Add(new BreakEntry("   " + label, new BreakCommand(slot, "action/pick", Index: i), Preview: preview));
                continue;
            }
            // An implant for a full slot: the card shows what it replaces; the confirm line lists the losses (Issue 6).
            entries.Add(new BreakEntry($"   {label}  (replaces {w.Content.Mutation(old).Display})"));
            entries.Add(new BreakEntry($"      Confirm replace: {string.Join(", ", w.ReplaceLosses(slot, old))}", new BreakCommand(slot, "action/pick", "replace", i), Preview: preview));
        }
        int cost = w.RerollCost(slot, offer.Kind);
        entries.Add(new BreakEntry($"   Reroll ($ {cost})", new BreakCommand(slot, "action/reroll-pick"), w.Currency(slot) >= cost));
        entries.Add(new BreakEntry(""));
    }

    private static HashSet<string> AllRecipes(ContentSet c)
    {
        var all = new HashSet<string>(Discovered, StringComparer.Ordinal);
        foreach (RecipeDef r in c.RecipeList) all.Add(r.Id);
        return all;
    }

    /// <summary>The shop (Issue 8): cards to buy (X / L locks), your weapons to sell, and a reroll.</summary>
    public static void Shop(World w, int slot, List<BreakEntry> entries)
    {
        entries.Add(new BreakEntry($"SHOP   ·   weapons {w.WeaponCount(slot)}/{w.WeaponSlotCount(slot)}   ·   X / L: lock"));
        ReadOnlySpan<ShopOffer?> offers = w.ShopOffers(slot);
        for (int i = 0; i < offers.Length; i++)
        {
            if (offers[i] is not ShopOffer o)
            {
                entries.Add(new BreakEntry("   (sold)"));
                continue;
            }
            string name = o.Kind == ShopOfferKind.Weapon ? $"{w.Content.Weapon(o.Id).Display} T{o.Tier}" : w.Content.Item(o.Id).Display;
            ModifierDef[] itemMods = o.Kind == ShopOfferKind.Item ? w.Content.Item(o.Id).Modifiers : [];
            if (w.BuyCombinesInto(slot, i) >= 0) name += $" → combines to T{o.Tier + 1}";
            entries.Add(new BreakEntry($"   {(o.Locked ? "[L] " : "")}Buy {name}  ($ {o.Price})", new BreakCommand(slot, "action/buy", Index: i),
                w.Currency(slot) >= o.Price, Alt: new BreakCommand(slot, "action/lock", Index: i),
                Preview: itemMods.Length > 0 ? () => w.PreviewStats(slot, itemMods) : null));
        }
        int cost = w.ShopRerollCost(slot);
        entries.Add(new BreakEntry($"   Reroll shop ($ {cost})", new BreakCommand(slot, "action/reroll-shop"), w.Currency(slot) >= cost));
        // Recipe hints (Issue 13), one per owned weapon that has partners.
        for (int i = 0; i < w.WeaponCount(slot); i++)
        {
            string id = w.Content.WeaponList[w.WeaponAt(slot, i).Weapon].Id;
            IReadOnlyCollection<string> known = w.RevealsRecipes(slot) ? AllRecipes(w.Content) : Discovered; // Recipe Scanner: exact, this run
            foreach (string hint in Evolve.Core.Runs.RecipeHints.For(w.Content, id, known))
                entries.Add(new BreakEntry($"   {w.Content.Weapon(id).Display}: {hint}"));
        }
        // Fusion (Issue 11): every owned pair with a recipe.
        for (int a = 0; a < w.WeaponCount(slot); a++)
            for (int b = a + 1; b < w.WeaponCount(slot); b++)
                if (w.RecipeFor(slot, a, b) is RecipeDef recipe)
                {
                    int fee = w.FusionFee(slot);
                    string pa = w.Content.WeaponList[w.WeaponAt(slot, a).Weapon].Display, pb = w.Content.WeaponList[w.WeaponAt(slot, b).Weapon].Display;
                    bool tierOk = w.WeaponAt(slot, a).Tier >= w.Content.Shop.FusionMinTier && w.WeaponAt(slot, b).Tier >= w.Content.Shop.FusionMinTier;
                    entries.Add(new BreakEntry($"   Fuse {pa} + {pb} → {w.Content.Weapon(recipe.Result).Display}  ($ {fee}){(tierOk ? "" : $"  needs T{w.Content.Shop.FusionMinTier}+")}",
                        new BreakCommand(slot, "action/fuse", b.ToString(System.Globalization.CultureInfo.InvariantCulture), a), tierOk && w.Currency(slot) >= fee));
                }
        for (int i = 0; i < w.WeaponCount(slot); i++)
        {
            WeaponSlot ws = w.WeaponAt(slot, i);
            int partner = w.CombinePartner(slot, i);
            if (partner > i && ws.Tier < 4)
                entries.Add(new BreakEntry($"   Combine 2× {w.Content.WeaponList[ws.Weapon].Display} T{ws.Tier} → T{ws.Tier + 1}", new BreakCommand(slot, "action/combine", Index: i)));
            entries.Add(new BreakEntry($"   Sell {w.Content.WeaponList[ws.Weapon].Display} T{ws.Tier}  (+$ {w.SellValue(slot, i)})",
                new BreakCommand(slot, "action/sell", Index: i), w.WeaponCount(slot) > 1));
        }
        entries.Add(new BreakEntry(""));
    }

    /// <summary>"Adrenal Serum (serum · Myo): +15% attack speed, +5% move speed."</summary>
    public static string DescribeMutation(ContentSet content, string id)
    {
        MutationDef m = content.Mutation(id);
        string strain = m.Strain.Split(':')[1];
        string kind = m.Kind == MutationKind.Serum ? "serum" : m.Slot!.Split(':')[1] + " implant";
        return $"{m.Display} ({kind} · {char.ToUpperInvariant(strain[0])}{strain[1..]}): {m.Description}";
    }

    /// <summary>A stat value in its own format (percent stats are fractions in data).</summary>
    public static string Format(StatDef stat, float value) => stat.Format switch
    {
        StatFormat.Percent => (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%",
        StatFormat.PerSecond => value.ToString("0.##", CultureInfo.InvariantCulture) + "/s",
        StatFormat.Multiplier => "×" + value.ToString("0.##", CultureInfo.InvariantCulture),
        _ => value.ToString("0.##", CultureInfo.InvariantCulture),
    };

    /// <summary>"+8% Attack speed  (II)": the stat's own format (percent stats are fractions in data).</summary>
    public static string Describe(ContentSet content, PickCard card)
    {
        string tier = card.Tier switch { 1 => "I", 2 => "II", _ => "III" };
        if (!content.Stats.Contains(card.Id)) return $"{card.Id} +{card.Value}  ({tier})";
        StatDef stat = content.Stats.Get(card.Id);
        string value = stat.Format switch
        {
            StatFormat.Percent => (card.Value * 100f).ToString("+0.#;-0.#", CultureInfo.InvariantCulture) + "%",
            StatFormat.PerSecond => card.Value.ToString("+0.##;-0.##", CultureInfo.InvariantCulture) + "/s",
            _ => card.Value.ToString("+0.##;-0.##", CultureInfo.InvariantCulture),
        };
        return $"{value} {stat.Display}  ({tier})";
    }
}
