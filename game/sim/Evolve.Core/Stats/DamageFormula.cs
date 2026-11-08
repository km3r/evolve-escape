using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Evolve.Core.Content;

namespace Evolve.Core.Stats;

/// <summary>One step of the damage breakdown: the value after this step and a short note.</summary>
public readonly record struct DamageStep(int Number, string Name, float Value, string Detail);

/// <summary>A resolved hit: final damage, whether it crit, and all 7 steps (interactions.md §2).</summary>
public sealed record DamageResult(float Final, bool Crit, IReadOnlyList<DamageStep> Steps)
{
    public string Describe()
    {
        var sb = new StringBuilder();
        foreach (DamageStep s in Steps)
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{s.Number}. {s.Name,-12} {s.Value,8:0.##}   {s.Detail}"));
        return sb.ToString();
    }
}

/// <summary>Inputs for one hit.</summary>
public readonly record struct HitInput(
    float BaseDamage,
    IReadOnlyCollection<string> WeaponTags,
    IReadOnlyList<ModifierDef> AttackerModifiers,
    float TargetArmor,
    float CritRoll,
    float Vulnerability = 0f,
    bool Explain = true);

/// <summary>
/// The damage formula, in the fixed order from interactions.md §2. Stats are found by role in the <see cref="StatRegistry"/>.
/// <list type="number">
/// <item>base: the weapon's damage</item>
/// <item>+ flat: <c>flat</c> modifiers on the role:Damage stat (damage points)</item>
/// <item>× (1 + increased pool): the Damage stat's default + its <c>increased</c> modifiers + ONE family stat
///       (a dual-family weapon uses the higher, never both)</item>
/// <item>× each <c>more</c> modifier on the Damage stat</item>
/// <item>× crit multiplier if the crit roll is below crit chance</item>
/// <item>× target: (1 − armor / (armor + armorConstant)), armor floored at 0; vulnerability (none yet)</item>
/// <item>clamp to at least minDamage</item>
/// </list>
/// All modifiers are filtered by the weapon's tags (hybrid weapons match auto/aimed filters at half strength).
/// </summary>
public static class DamageFormula
{
    /// <summary>
    /// The role:Damage stat's modifiers for one weapon, split the way the formula uses them: flat damage points (step 2),
    /// the increased pool including the stat's default (step 3, family stat not included), and the "more" product (step 4).
    /// UIs use this to show the damage stat; it isn't a plain stat value.
    /// </summary>
    public static (float Flat, float Increased, float More) DamageModifiers(StatRegistry stats, IReadOnlyList<ModifierDef> mods, IReadOnlyCollection<string> weaponTags)
    {
        StatDef? damageStat = stats.ByRole(StatRole.Damage);
        float flat = 0f, increased = damageStat?.Default ?? 0f, more = 1f;
        if (damageStat == null) return (flat, increased, more);
        for (int mi = 0; mi < mods.Count; mi++) // index loop: no boxed enumerator (perf review)
        {
            ModifierDef m = mods[mi];
            if (m.Stat != damageStat.Id || !TagFilter.Matches(m.Filter, weaponTags, out float strength)) continue;
            float v = m.Value * strength;
            switch (m.Op)
            {
                case ModifierOp.Flat: flat += v; break;
                case ModifierOp.Increased: increased += v; break;
                case ModifierOp.More: more *= 1f + v; break;
            }
        }
        return (flat, increased, more);
    }

    public static DamageResult Resolve(StatRegistry stats, in HitInput hit)
    {
        var steps = new List<DamageStep>(7);
        IReadOnlyList<ModifierDef> mods = hit.AttackerModifiers;
        IReadOnlyCollection<string> ctx = hit.WeaponTags;
        StatDef? damageStat = stats.ByRole(StatRole.Damage);
        (float flat, float increased, float more) = DamageModifiers(stats, mods, ctx);

        // 1. Base
        float dmg = hit.BaseDamage;
        steps.Add(new DamageStep(1, "base", dmg, "weapon damage"));

        // 2. + flat added damage
        dmg += flat;
        bool x = hit.Explain;
        steps.Add(new DamageStep(2, "+ flat", dmg, x ? Fmt($"+{flat:0.##}") : ""));

        // 3. × (1 + increased pool), with one family stat
        (float family, StatDef? familyStat) = FamilyBonus(stats, mods, ctx);
        string familyNote = !x ? "" : familyStat == null ? "no family stat" : Fmt($"{familyStat.Display} {family:+0%;-0%;+0%}");
        float pool = IncreasedPool(damageStat, increased, family);
        dmg *= 1f + pool;
        steps.Add(new DamageStep(3, "× increased", dmg, x ? Fmt($"×{1f + pool:0.###} (damage {increased:+0%;-0%;+0%}, {familyNote})") : ""));

        // 4. × each "more" multiplier
        dmg *= more;
        steps.Add(new DamageStep(4, "× more", dmg, x ? Fmt($"×{more:0.###}") : ""));

        // 5. × crit
        StatDef? cc = stats.ByRole(StatRole.CritChance), cm = stats.ByRole(StatRole.CritMultiplier);
        float chance = cc != null ? StatEvaluator.Evaluate(cc, mods, ctx).Value : 0f;
        float mult = cm != null ? StatEvaluator.Evaluate(cm, mods, ctx).Value : 1f;
        bool crit = hit.CritRoll < chance;
        if (crit) dmg *= mult;
        steps.Add(new DamageStep(5, "× crit", dmg, x ? Fmt($"{(crit ? $"CRIT ×{mult:0.##}" : "no crit")} (chance {chance:0%})") : ""));

        // 6. × target modifiers
        float armor = MathF.Max(0f, hit.TargetArmor);
        float reduction = 1f - ArmorFactor(stats, armor);
        dmg *= (1f - reduction) * (1f + hit.Vulnerability);
        steps.Add(new DamageStep(6, "× target", dmg, x ? Fmt($"armor {armor:0.#} → −{reduction:0%}; vulnerability ×{1f + hit.Vulnerability:0.##}") : ""));

        // 7. clamp
        dmg = MathF.Max(stats.DamageRules.MinDamage, dmg);
        steps.Add(new DamageStep(7, "clamp", dmg, x ? Fmt($"min {stats.DamageRules.MinDamage:0.##}") : ""));

        return new DamageResult(dmg, crit, steps);
    }

    /// <summary>
    /// Steps 3–4 only (increased pool with one family stat, then "more"), for damage that isn't a weapon hit:
    /// status damage snapshots and, later, reaction damage. No flat points, no crit, no armor.
    /// </summary>
    public static float ScaleNonHit(StatRegistry stats, IReadOnlyList<ModifierDef> mods, IReadOnlyCollection<string> weaponTags, float baseValue)
    {
        (_, float increased, float more) = DamageModifiers(stats, mods, weaponTags);
        (float family, _) = FamilyBonus(stats, mods, weaponTags);
        return baseValue * (1f + IncreasedPool(stats.ByRole(StatRole.Damage), increased, family)) * more;
    }

    /// <summary>Step 6's armor part: the share of damage that gets through, 1 − armor / (armor + armorConstant), armor floored at 0.</summary>
    public static float ArmorFactor(StatRegistry stats, float armor)
    {
        armor = MathF.Max(0f, armor);
        return armor <= 0f ? 1f : 1f - armor / (armor + stats.DamageRules.ArmorConstant);
    }

    /// <summary>The one family stat a hit uses: the highest among the weapon's <c>family:</c> tags (dual-family weapons never add both).</summary>
    private static (float Value, StatDef? Stat) FamilyBonus(StatRegistry stats, IReadOnlyList<ModifierDef> mods, IReadOnlyCollection<string> ctx)
    {
        float best = 0f;
        StatDef? bestStat = null;
        foreach (string tag in ctx)
        {
            if (!tag.StartsWith("family:", StringComparison.Ordinal)) continue;
            StatDef? fs = stats.FamilyStat(tag);
            if (fs == null) continue;
            float v = StatEvaluator.Evaluate(fs, mods, ctx).Value;
            if (bestStat == null || v > best)
            {
                best = v;
                bestStat = fs;
            }
        }
        return (best, bestStat);
    }

    // `increased` already includes the Damage stat's default.
    private static float IncreasedPool(StatDef? damageStat, float increased, float family)
    {
        float pool = increased + family;
        return damageStat != null ? Math.Clamp(pool, damageStat.Min, damageStat.Max) : pool;
    }

    private static string Fmt(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
