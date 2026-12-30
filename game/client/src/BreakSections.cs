using System;
using System.Collections.Generic;
using System.Globalization;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Client;

/// <summary>Text helpers for break and HUD screens: stat values in their own format, stat cards, mutation lines.</summary>
public static class BreakSections
{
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
        StatFormat.Percent => (value * 100f).ToString(MathF.Abs(value) < 0.01f ? "0.##" : "0.#", CultureInfo.InvariantCulture) + "%",
        StatFormat.PerSecond => value.ToString("0.##", CultureInfo.InvariantCulture) + "/s",
        StatFormat.Multiplier => "×" + value.ToString("0.##", CultureInfo.InvariantCulture),
        _ => value.ToString("0.##", CultureInfo.InvariantCulture),
    };

    /// <summary>A stat's value as the player reads it: a percent bonus that starts at 0 is signed ("+0%", "+15%", "−5%"), so
    /// "+0%" damage reads as no bonus, not as no damage (review 2026-12-13 U13). Anything else as <see cref="Format"/>.</summary>
    public static string FormatBonus(StatDef stat, float value) =>
        stat.Format == StatFormat.Percent && MathF.Abs(stat.Default) < 0.0005f
            ? (value < -0.0005f ? "−" : "+") + (MathF.Abs(value) * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%"
            : Format(stat, value);

    /// <summary>A bonus as "+25% Damage" (The Gambler's roll for the wave).</summary>
    public static string Describe(ContentSet content, ModifierDef m)
    {
        StatDef stat = content.Stats.Get(m.Stat);
        return (stat.Format == StatFormat.Percent ? FormatBonus(stat, m.Value) : "+" + Format(stat, m.Value)) + " " + stat.Display;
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
