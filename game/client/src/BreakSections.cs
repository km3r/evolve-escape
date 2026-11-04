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
    /// <summary>Level-up picks (Issue 4): the oldest pending pick's cards and a reroll.</summary>
    public static void Picks(World w, int slot, List<BreakEntry> entries)
    {
        int waiting = w.PendingPicks(slot).Count;
        entries.Add(new BreakEntry($"$ {w.Currency(slot)}   ·   level {w.Level(slot)}{(waiting > 0 ? $"   ·   {waiting} pick(s) waiting" : "")}"));
        if (w.CurrentOffer(slot) is not PickOffer offer)
        {
            if (waiting > 0) entries.Add(new BreakEntry("(mutation picks arrive with mutations)"));
            return;
        }
        entries.Add(new BreakEntry($"LEVEL {offer.Level}: choose a {(offer.Kind == PickKind.Stat ? "stat" : "mutation")}"));
        for (int i = 0; i < offer.Cards.Count; i++)
            entries.Add(new BreakEntry("   " + Describe(w.Content, offer.Cards[i]), new BreakCommand(slot, "action/pick", Index: i)));
        int cost = w.RerollCost(slot, offer.Kind);
        entries.Add(new BreakEntry($"   Reroll ($ {cost})", new BreakCommand(slot, "action/reroll-pick"), w.Currency(slot) >= cost));
        entries.Add(new BreakEntry(""));
    }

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
