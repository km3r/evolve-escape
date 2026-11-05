using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;

namespace Evolve.Core.Tests;

/// <summary>M0 Issue 7: stat registry, modifiers with tag filters, the 7-step damage formula, items.</summary>
public class StatsTests
{
    private static readonly StatRegistry Stats = TestContent.Base.Stats;
    private static readonly string[] Firearm = ["mode:auto", "family:firearm", "delivery:projectile", "tier:1"];
    private static readonly string[] Bio = ["mode:auto", "family:bio", "delivery:area", "tier:1"];
    private static readonly string[] Hybrid = ["mode:hybrid", "family:firearm", "family:tech", "delivery:beam", "tier:evolved"];

    private static ModifierDef Mod(string stat, ModifierOp op, float value, params string[] all) =>
        new() { Stat = stat, Op = op, Value = value, Filter = all.Length > 0 ? new TagFilterDef { All = all } : null };

    private static DamageResult Hit(float baseDamage, string[] tags, float armor = 0f, float critRoll = 0.99f, params ModifierDef[] mods) =>
        DamageFormula.Resolve(Stats, new HitInput(baseDamage, tags, mods, armor, critRoll));

    [Fact]
    public void Breakdown_ListsAllSevenSteps()
    {
        DamageResult r = Hit(10, Firearm);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], r.Steps.Select(s => s.Number));
        Assert.Equal(10f, r.Final, 3);
    }

    [Fact]
    public void IncreasedModifiers_AddUpInOnePool()
    {
        DamageResult r = Hit(10, Firearm, mods: [Mod("stat/damage", ModifierOp.Increased, 0.1f), Mod("stat/damage", ModifierOp.Increased, 0.1f)]);
        Assert.Equal(12f, r.Final, 3); // ×1.2, not ×1.21
    }

    [Fact]
    public void MoreModifiers_MultiplySeparately()
    {
        DamageResult r = Hit(10, Firearm, mods: [Mod("stat/damage", ModifierOp.More, 0.5f), Mod("stat/damage", ModifierOp.More, 0.5f)]);
        Assert.Equal(22.5f, r.Final, 3); // ×1.5 ×1.5
    }

    [Fact]
    public void FlatDamage_IsAddedBeforeTheIncreasedPool()
    {
        DamageResult r = Hit(10, Firearm, mods: [Mod("stat/damage", ModifierOp.Flat, 5f), Mod("stat/damage", ModifierOp.Increased, 1f)]);
        Assert.Equal(30f, r.Final, 3); // (10 + 5) × 2
    }

    [Fact]
    public void FamilyFilteredModifier_DoesNotApplyToOtherFamilies()
    {
        ModifierDef firearmOnly = Mod("stat/damage", ModifierOp.Increased, 0.5f, "family:firearm");
        Assert.Equal(15f, Hit(10, Firearm, mods: firearmOnly).Final, 3);
        Assert.Equal(10f, Hit(10, Bio, mods: firearmOnly).Final, 3);
    }

    [Fact]
    public void FamilyStat_JoinsThePool_AndDualFamilyUsesTheHigher()
    {
        ModifierDef firearm = Mod("stat/firearm-damage", ModifierOp.Flat, 0.2f);
        ModifierDef tech = Mod("stat/tech-damage", ModifierOp.Flat, 0.5f);
        Assert.Equal(12f, Hit(10, Firearm, mods: [firearm, tech]).Final, 3);   // only firearm applies
        Assert.Equal(15f, Hit(10, Hybrid, mods: [firearm, tech]).Final, 3);    // higher of the two, not 1.7
    }

    [Fact]
    public void AimedModifier_AppliesToHybridAtHalfStrength()
    {
        ModifierDef aimed = Mod("stat/damage", ModifierOp.Increased, 0.4f, "mode:aimed");
        Assert.Equal(12f, Hit(10, Hybrid, mods: aimed).Final, 3);   // +20%, not +40%
        Assert.Equal(10f, Hit(10, Firearm, mods: aimed).Final, 3);  // auto weapon: not at all
    }

    [Fact]
    public void Crit_UsesCritChanceAndMultiplierStats()
    {
        // Base crit chance 5%, multiplier 1.5.
        Assert.True(Hit(10, Firearm, critRoll: 0.01f).Crit);
        Assert.Equal(15f, Hit(10, Firearm, critRoll: 0.01f).Final, 3);
        Assert.False(Hit(10, Firearm, critRoll: 0.5f).Crit);
        Assert.True(Hit(10, Firearm, critRoll: 0.5f, mods: Mod("stat/crit-chance", ModifierOp.Flat, 0.6f)).Crit);
    }

    [Fact]
    public void Armor_ReducesDamage_AndCantGoBelowZero()
    {
        Assert.Equal(5f, Hit(10, Firearm, armor: 15f).Final, 3);    // 15 / (15 + 15) = 50%
        Assert.Equal(10f, Hit(10, Firearm, armor: -20f).Final, 3);  // floored at 0: no bonus damage
    }

    [Fact]
    public void Damage_IsClampedToTheMinimum()
    {
        Assert.Equal(1f, Hit(0.2f, Firearm).Final, 3);
    }

    [Fact]
    public void StatCaps_AreRespected()
    {
        StatDef dodge = Stats.Get("stat/dodge");
        StatValue v = StatEvaluator.Evaluate(dodge, [Mod("stat/dodge", ModifierOp.Flat, 0.9f)], []);
        Assert.Equal(0.6f, v.Value, 3);
    }

    [Fact]
    public void DiminishingStats_Combine_AsOneMinusProduct()
    {
        StatDef cdr = Stats.Get("stat/dash-cooldown");
        StatValue v = StatEvaluator.Evaluate(cdr, [Mod("stat/dash-cooldown", ModifierOp.Flat, 0.5f), Mod("stat/dash-cooldown", ModifierOp.Flat, 0.5f)], []);
        Assert.Equal(0.75f, v.Value, 3);
    }

    [Fact]
    public void NewStat_AddedOnlyToTheRegistry_CanBeModifiedByItems()
    {
        string stats = TestContent.BaseStatsJson.Replace(
            "\"stats\": [",
            "\"stats\": [ { \"id\": \"stat/mutagen-affinity\", \"display\": \"Mutagen affinity\", \"format\": \"percent\", \"default\": 0, \"min\": 0, \"max\": 2 },");
        using var c = new TempContent().Pack("p", new()
        {
            ["registries/stats.json"] = stats,
            ["items/odd-serum.json"] = "{\"id\":\"item/odd-serum\",\"display\":\"Odd Serum\",\"modifiers\":[{\"stat\":\"stat/mutagen-affinity\",\"op\":\"flat\",\"value\":0.3}]}",
            ["weapons/gun.json"] = TempContent.Weapon("gun"),
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());

        var world = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/gun"], PlayerItems = [["item/odd-serum"]] });
        StatDef newStat = r.Content!.Stats.Get("stat/mutagen-affinity");
        Assert.Equal(0.3f, world.PlayerStat(0, newStat).Value, 3);
        Assert.Contains(r.Content.Stats.All, s => s.Id == "stat/mutagen-affinity"); // the overlay lists registry stats generically
    }

    [Fact]
    public void ItemWithUnknownStat_FailsValidation()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["items/bad.json"] = "{\"id\":\"item/bad\",\"display\":\"Bad\",\"modifiers\":[{\"stat\":\"stat/charisma\",\"op\":\"flat\",\"value\":1}]}",
        });
        ValidationIssue issue = Assert.Single(c.Load().Report.Errors);
        Assert.Equal("modifiers[0].stat", issue.Field);
        Assert.Contains("stat/charisma", issue.Message);
    }

    [Fact]
    public void StatRegistry_MissingARequiredRole_FailsValidation()
    {
        string noCrit = TestContent.BaseStatsJson.Replace("\"role\": \"critChance\"", "\"role\": \"none\"");
        using var c = new TempContent().Pack("p", new() { ["registries/stats.json"] = noCrit });
        Assert.Contains(c.Load().Report.Errors, e => e.Message.Contains("critChance"));
    }

    [Fact]
    public void BallisticsChip_MakesTheSmgKillFaster()
    {
        int KillTick(string[] items)
        {
            var world = new World(TestContent.Base, new WorldSetup
            {
                PlayerCount = 1,
                PlayerWeapons = ["weapon/security-smg"],
                PlayerItems = [items],
                Enemies = [new EnemySpawn("enemy/brute", 5f, 0f)], // enough HP that +10% firearm damage saves shots
                Seed = 3,
            });
            world.SetGodMode(0, true);
            var idle = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < 2400; t++)
            {
                world.Step(idle);
                if (world.Events.Any(e => e.Type == SimEventType.Kill)) return world.Tick;
            }
            return -1;
        }

        int plain = KillTick([]), chipped = KillTick(["item/ballistics-chip"]);
        Assert.True(chipped > 0 && plain > 0);
        Assert.True(chipped < plain, $"the chip should speed up the kill ({chipped} vs {plain} ticks)");
    }
}
