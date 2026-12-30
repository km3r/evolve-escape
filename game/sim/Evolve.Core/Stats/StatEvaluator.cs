using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Stats;

/// <summary>The parts a stat value is built from, for previews and the breakdown overlay.</summary>
public readonly record struct StatValue(float Value, float Base, float Flat, float Increased, float More, bool WasSet);

/// <summary>
/// Computes stat values from modifiers (ADR-0003 §3, interactions.md §5.1).
/// Additive stats: (default + Σflat) × (1 + Σincreased) × Π(1 + more), clamped. Diminishing stats: 1 − Π(1 − flat).
/// A <c>set</c> modifier overrides the result. Modifiers only count when their tag filter matches the context
/// (e.g. the weapon being fired); <c>mode:hybrid</c> contexts match auto/aimed filters at half strength.
/// </summary>
public static class StatEvaluator
{
    public static StatValue Evaluate(StatDef stat, IReadOnlyList<ModifierDef> modifiers, IReadOnlyCollection<string> context)
    {
        float flat = 0f, increased = 0f, more = 1f, diminishing = 1f, max = stat.Default;
        float? set = null;

        for (int mi = 0; mi < modifiers.Count; mi++) // index loop: no boxed enumerator (perf review)
        {
            ModifierDef m = modifiers[mi];
            if (m.Stat != stat.Id) continue;
            if (!TagFilter.Matches(m.Filter, context, out float strength)) continue;
            float v = m.Value * strength;
            switch (m.Op)
            {
                case ModifierOp.Flat:
                    flat += v;
                    diminishing *= 1f - v;
                    max = MathF.Max(max, v);
                    break;
                case ModifierOp.Increased:
                    increased += v;
                    break;
                case ModifierOp.More:
                    more *= 1f + v;
                    break;
                case ModifierOp.Set:
                    set = m.Value;
                    break;
            }
        }

        float value = stat.Stacking switch
        {
            StatStacking.Diminishing => 1f - (1f - stat.Default) * diminishing,
            StatStacking.Max => max,
            // Damage is a bonus on each weapon's own damage, so its default is 0 and "increased" adds to it (DamageFormula, step 3); flat points aren't a percentage.
            _ when stat.Role == StatRole.Damage => (1f + stat.Default + increased) * more - 1f,
            _ => (stat.Default + flat) * (1f + increased) * more,
        };
        if (set is float s) value = s;
        value = Math.Clamp(value, stat.Min, stat.Max);
        return new StatValue(value, stat.Default, flat, increased, more, set.HasValue);
    }
}

/// <summary>Tag filter matching for modifiers.</summary>
public static class TagFilter
{
    private const string Hybrid = EngineTags.ModeHybrid;
    private const string Auto = EngineTags.ModeAuto;
    private const string Aimed = EngineTags.ModeAimed;

    /// <summary>
    /// True when <paramref name="filter"/> matches <paramref name="context"/>. <paramref name="strength"/> is 0.5 when the
    /// match only works because a hybrid weapon counts as auto/aimed (interactions.md §5.3), else 1.
    /// </summary>
    public static bool Matches(TagFilterDef? filter, IReadOnlyCollection<string> context, out float strength)
    {
        strength = 1f;
        if (filter == null) return true;
        bool hybrid = Contains(context, Hybrid);
        bool usedHybrid = false;

        foreach (string t in filter.All)
        {
            if (Contains(context, t)) continue;
            if (hybrid && t is Auto or Aimed)
            {
                usedHybrid = true;
                continue;
            }
            return false;
        }

        if (filter.Any.Length > 0)
        {
            bool any = false, anyViaHybrid = false;
            foreach (string t in filter.Any)
            {
                if (Contains(context, t)) any = true;
                else if (hybrid && t is Auto or Aimed) anyViaHybrid = true;
            }
            if (!any && !anyViaHybrid) return false;
            if (!any) usedHybrid = true;
        }

        foreach (string t in filter.None)
            if (Contains(context, t)) return false;

        if (usedHybrid) strength = 0.5f;
        return true;
    }

    private static bool Contains(IReadOnlyCollection<string> context, string tag)
    {
        foreach (string c in context)
            if (string.Equals(c, tag, StringComparison.Ordinal)) return true;
        return false;
    }
}
