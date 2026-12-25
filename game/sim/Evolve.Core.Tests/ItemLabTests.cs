using Evolve.Core.Balance;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>The item lab (docs/balance/item-simulator-plan.md) and the item features its candidates use.</summary>
public class ItemLabTests
{
    private static readonly string Fixtures = Path.Combine(TestContent.ContentRoot, "..", "fixtures", "item-lab");
    private static readonly Lazy<ItemLab> Lab = new(() =>
    {
        LoadResult r = ItemLab.LoadWithPack(TestContent.ContentRoot, Path.Combine(Fixtures, "pack"));
        Assert.True(r.Ok, r.Report.ToString());
        return new ItemLab(r.Content!, ItemLab.ReadSetup(Path.Combine(Fixtures, "builds.json"))) { Jobs = 4 };
    });

    private static LabBuild Build(string id) => Lab.Value.Setup.Builds.First(b => b.Id == id);

    private static World Fresh(int players = 1) => new RunSession(Lab.Value.Content, new WorldSetup
    {
        PlayerCount = players, Wave = ItemLab.Wave, Arena = "arena/cellblock-a", PlayerCharacters = [.. Enumerable.Repeat("character/baseline", players)],
    }).World;

    private static float Stat(World w, int p, string id) => w.PlayerStat(p, w.Content.Stats.Get(id)).Value;

    [Fact]
    public void Lab_only_items_never_reach_the_shipped_content()
    {
        ContentSet shipped = ContentLoader.Load(TestContent.ContentRoot).Content!;
        Assert.False(shipped.HasItem("item/lab-damage"));
        Assert.True(shipped.HasItem("item/black-budget"));
        Assert.True(Lab.Value.Content.HasItem("item/lab-damage"));
        Assert.True(Lab.Value.Content.HasItem("item/riot-vest"));
    }

    [Fact]
    public void Every_lab_build_loads_and_falls()
    {
        foreach (LabBuild b in Lab.Value.Setup.Builds)
        {
            LabScore s = Lab.Value.Run(b, [], [], 3);
            Assert.InRange(s.Seconds, 15f, 385f);
            Assert.True(s.DamagePerSecond > 0f);
        }
    }

    [Fact]
    public void Scores_are_the_same_for_any_number_of_jobs()
    {
        LabJob[] jobs = [.. Enumerable.Range(1, 6).Select(i => new LabJob(Build("auto-tech"), ["item/riot-vest"], [], (ulong)i))];
        Assert.Equal(Lab.Value.RunAll(jobs), new ItemLab(Lab.Value.Content, Lab.Value.Setup) { Jobs = 1 }.RunAll(jobs));
    }

    [Fact]
    public void Three_vests_carry_a_build_further()
    {
        var none = LabTrial.Mean(Lab.Value, Build("melee-tank"), [], [], 30, 1);
        var vests = LabTrial.Mean(Lab.Value, Build("melee-tank"), ["item/riot-vest", "item/riot-vest", "item/riot-vest"], [], 30, 1);
        Assert.True(vests.Mean > none.Mean + 0.03, $"{vests.Mean:0.000} vs {none.Mean:0.000}");
    }

    [Fact]
    public void The_regression_finds_single_effects_and_pairs()
    {
        var ridge = new Ridge(4); // base, A, B, A and B
        var rng = new Random(5);
        for (int i = 0; i < 4000; i++)
        {
            bool a = rng.NextDouble() < 0.4, b = rng.NextDouble() < 0.4;
            var on = new List<int> { 0 };
            if (a) on.Add(1);
            if (b) on.Add(2);
            if (a && b) on.Add(3);
            ridge.Add(on, 1.0 + (a ? 0.10 : 0) + (b ? 0.05 : 0) + (a && b ? 0.20 : 0) + (rng.NextDouble() - 0.5) * 0.2);
        }
        (double[] beta, double[] error, _) = ridge.Solve(_ => 1e-3);
        double[] want = [1.0, 0.10, 0.05, 0.20];
        for (int k = 0; k < 4; k++) Assert.InRange(beta[k], want[k] - 4 * error[k], want[k] + 4 * error[k]);
        Assert.True(error[3] < 0.02);
    }

    [Fact]
    public void Rejection_meds_count_implants()
    {
        World w = Fresh();
        w.GiveItem(0, "item/rejection-meds");
        float armor = Stat(w, 0, "stat/armor"), hp = Stat(w, 0, "stat/max-hp");
        w.GiveMutation(0, "mutation/spring-tendons");
        w.GiveMutation(0, "mutation/ionized-serum"); // a serum does not count (and is not Myo, whose set adds armor)
        Assert.Equal(armor + 1, Stat(w, 0, "stat/armor"), 3);
        Assert.Equal(hp + w.Content.Item("item/rejection-meds").CountModifiers.First(m => m.Stat == "stat/max-hp").ValuePer, Stat(w, 0, "stat/max-hp"), 3);
    }

    [Fact]
    public void Loose_change_follows_the_wallet_during_a_wave()
    {
        World w = Fresh();
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        w.GiveItem(0, "item/loose-change");
        float Damage() => w.EstimateDps(0, w.WeaponId(0, 0), 1);
        float none = Damage();
        w.AddCurrency(0, 90);
        w.Step(c);
        Assert.Equal(none * 1.06f, Damage(), 2);
        w.AddCurrency(0, 900);
        w.Step(c);
        Assert.Equal(none * 1.12f, Damage(), 2); // the cap
    }

    [Fact]
    public void Shared_battery_reaches_allies_in_range_and_copies_do_not_add_up()
    {
        World w = Fresh(2);
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        w.GiveItem(0, "item/shared-battery");
        w.Step(c);
        Assert.Equal(0.08f, Stat(w, 0, "stat/attack-speed"), 3);
        Assert.Equal(0.08f, Stat(w, 1, "stat/attack-speed"), 3);
        w.GiveItem(1, "item/shared-battery");
        w.Step(c);
        Assert.Equal(0.08f, Stat(w, 0, "stat/attack-speed"), 3);
    }

    [Fact]
    public void Black_budget_costs_half_more_per_copy()
    {
        World w = Fresh();
        ItemDef d = w.Content.Item("item/black-budget");
        int first = w.ItemPrice(0, d);
        w.GiveItem(0, d.Id);
        Assert.Equal(first * 1.5, w.ItemPrice(0, d), 0);
        w.GiveItem(0, d.Id);
        Assert.Equal(first * 2.25, w.ItemPrice(0, d), 0);
    }

    [Fact]
    public void Waves_cleared_never_passes_the_run_length()
    {
        BotRunSummary s = BotRunner.Run(Lab.Value.Content, new BotRunOptions { Seeds = 2, Players = 4, Run = "run/biome-1", Character = "character/baseline", God = true, Jobs = 2, BudgetMsPerTick = 1e9 });
        Assert.All(s.Runs, r => Assert.InRange(r.WavesCleared, 1, Lab.Value.Content.RunSlotCount("run/biome-1")));
    }

    // ---------------------------------------------------------------- lifesteal and melee (2026-12-22 melee pass)

    /// <summary>One player at the centre with a weapon, a tough enemy beside them, and some HP missing.</summary>
    private static World Close(string weapon, params string[] items)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [[weapon]], PlayerItems = [items], Enemies = [new EnemySpawn("enemy/brute", 1.6f, 0f)] });
        w.DamagePlayer(0, 50f);
        return w;
    }

    [Fact]
    public void Holding_a_melee_weapon_gives_armor_until_it_is_gone()
    {
        World w = Fresh();
        float armor = Stat(w, 0, "stat/armor");
        Assert.True(w.AddWeapon(0, "weapon/bone-saw"));
        Assert.True(w.AddWeapon(0, "weapon/bone-saw"));
        Assert.Equal(armor + 4, Stat(w, 0, "stat/armor"), 3); // copies add up
        w.RemoveWeapon(0, 1);
        Assert.Equal(armor + 2, Stat(w, 0, "stat/armor"), 3);
        w.RemoveWeapon(0, 1);
        Assert.Equal(armor, Stat(w, 0, "stat/armor"), 3);
    }

    [Fact]
    public void A_starting_melee_weapon_gives_its_armor_too() =>
        Assert.Equal(2f, Stat(new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/cattle-prod"]] }), 0, "stat/armor"), 3);

    [Fact]
    public void Melee_hits_heal_and_gun_hits_do_not()
    {
        float Healed(string weapon)
        {
            World w = Close(weapon);
            var c = new PlayerCommand[SimConstants.MaxPlayers];
            float healed = 0f, last = w.Hp(0);
            for (int t = 0; t < 40; t++) // before the brute's first sweep lands
            {
                w.Step(c);
                if (w.Hp(0) > last) healed += w.Hp(0) - last;
                last = w.Hp(0);
            }
            return healed;
        }
        Assert.True(Healed("weapon/cattle-prod") > 0f);
        Assert.Equal(0f, Healed("weapon/security-smg"));
    }

    [Fact]
    public void Lifesteal_stops_at_its_cap()
    {
        ContentSet c = Lab.Value.Content;
        var w = new World(c, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/railgun", "weapon/security-smg"]], PlayerItems = [[.. Enumerable.Repeat("item/donor-bag", 10)]], Enemies = [new EnemySpawn("enemy/brute", 7f, 0f)] });
        w.DamagePlayer(0, 30f);
        w.SetGodMode(0, true);
        float max = w.MaxHp(0), start = w.Hp(0);
        var cmd = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 2 * SimConstants.TickRate; t++) w.Step(cmd);
        Assert.True(w.Hp(0) > start);
        Assert.True(w.Hp(0) - start <= max * c.Combat.LifestealCap * 3.05f); // 2 s of the rate, plus the 1 s it may bank
    }

    [Fact]
    public void Melee_loop_hits_give_armor_and_armor_gives_damage_and_healing()
    {
        (float Armor, float Rate) After(string weapon)
        {
            World w = Fresh();
            while (w.WeaponCount(0) > 0) w.RemoveWeapon(0, 0);
            w.AddWeapon(0, weapon);
            w.GiveItem(0, "item/scar-tissue");
            w.GiveItem(0, "item/blood-pump");
            float start = Stat(w, 0, "stat/armor");
            w.SetGodMode(0, true);
            float armor = 0f, rate = 0f;
            var cmd = new PlayerCommand[SimConstants.MaxPlayers];
            for (int t = 0; t < 20 * SimConstants.TickRate; t++)
            {
                w.Step(cmd);
                armor = Math.Max(armor, Stat(w, 0, "stat/armor") - start);
                rate = Math.Max(rate, Stat(w, 0, "stat/lifesteal-rate"));
            }
            return (armor, rate);
        }
        (float meleeArmor, float meleeRate) = After("weapon/cattle-prod");
        Assert.InRange(meleeArmor, 3f, 12f);
        Assert.True(meleeRate >= 0.99f * TestContent.Base.Item("item/blood-pump").CountModifiers[0].ValuePer * meleeArmor, $"armor {meleeArmor}, healing limit +{meleeRate}");
        Assert.Equal((0f, 0f), After("weapon/security-smg")); // guns build no scar tissue
    }

    [Fact]
    public void Matched_set_and_element_mixer_count_the_loadout()
    {
        World w = Fresh();
        while (w.WeaponCount(0) > 0) w.RemoveWeapon(0, 0);
        w.AddWeapon(0, "weapon/security-smg");
        float Damage() => w.EstimateDps(0, "weapon/security-smg", 1);
        float none = Damage();
        w.GiveItem(0, "item/matched-set");
        Assert.Equal(none * 1.06f, Damage(), 2);
        w.AddWeapon(0, "weapon/railgun"); // the same family
        w.AddWeapon(0, "weapon/tesla-coil"); // another one
        Assert.Equal(none * 1.12f, Damage(), 2);
        w.GiveItem(0, "item/element-mixer");
        Assert.Equal(none * 1.21f, Damage(), 2); // one element: Shock
    }

    [Fact]
    public void Every_designed_combo_names_real_parts()
    {
        foreach (LabCombo c in Lab.Value.Setup.Combos)
        {
            Assert.Contains(Lab.Value.Setup.Builds, b => b.Id == c.Build);
            foreach (string part in c.Parts.SelectMany(x => x.Split('+')))
                Assert.True(part.StartsWith("item/", StringComparison.Ordinal) ? Lab.Value.Content.HasItem(part) : Lab.Value.Content.HasMutation(part), part);
        }
    }

    [Fact]
    public void Every_stat_card_changes_something()
    {
        // Lifesteal and Luck were offered for months and did nothing (BUG-0014, BUG-0015). A stat with no role and no data that scales by it is dead.
        string[] scaled = [.. TestContent.Base.MutationList.Select(m => m.Aura?.ScaleStat), .. TestContent.Base.CharacterList.Select(c => c.Aura?.ScaleStat)];
        string[] dead = [.. TestContent.Base.StatPicks.Cards.Select(c => c.Stat).Where(s => TestContent.Base.Stats.Get(s).Role == StatRole.None && !scaled.Contains(s))];
        Assert.Empty(dead);
    }

    // ---------------------------------------------------------------- the combo nudge (2026-12-23)

    [Fact]
    public void An_item_is_likelier_for_each_piece_it_goes_with()
    {
        World w = Fresh();
        ShopNudgeDef n = w.Content.Shop.Nudge!;
        ItemDef needles = w.Content.Item("item/hollow-needles");
        Assert.Equal(1f, w.ItemNudge(0, needles), 3);
        w.GiveItem(0, "item/scope-shard");
        Assert.Equal(1f + n.PerPiece, w.ItemNudge(0, needles), 3);
        w.GiveItem(0, "item/scope-shard"); // a second copy isn't a second piece
        Assert.Equal(1f + n.PerPiece, w.ItemNudge(0, needles), 3);
        w.GiveItem(0, "item/nerve-stapler");
        Assert.Equal(1f + 2 * n.PerPiece, w.ItemNudge(0, needles), 3);
        for (int i = 0; i < 3; i++) w.GiveItem(0, new[] { "item/splinter-rounds", "item/hot-mic", "item/hollow-needles" }[i]);
        Assert.Equal(1f + n.MaxPieces * n.PerPiece, w.ItemNudge(0, needles), 3); // the cap
        Assert.Equal(1f, w.ItemNudge(0, w.Content.Item("item/lockbox")), 3); // no theme
    }

    [Fact]
    public void Items_nudge_the_mutations_and_weapons_of_their_theme()
    {
        World w = Fresh();
        ShopNudgeDef n = w.Content.Shop.Nudge!;
        MutationDef implant = w.Content.Mutation("mutation/reactive-plating");
        Assert.Equal(1f, w.MutationNudge(0, implant), 3);
        Assert.Equal(1f, w.WeaponNudge(0, w.Content.Weapon("weapon/bone-saw")), 3);
        w.GiveItem(0, "item/rejection-meds");
        Assert.Equal(1f + n.PerPiece * n.MutationCards, w.MutationNudge(0, implant), 3);
        w.GiveItem(0, "item/spiked-harness");
        Assert.Equal(1f + n.PerPiece * n.WeaponCards, w.WeaponNudge(0, w.Content.Weapon("weapon/bone-saw")), 3);
        Assert.Equal(1f, w.WeaponNudge(0, w.Content.Weapon("weapon/security-smg")), 3);
    }

    [Fact]
    public void The_shop_shows_the_missing_piece_more_often_but_not_always()
    {
        int Shown(params string[] owned)
        {
            int n = 0;
            for (ulong seed = 1; seed <= 400; seed++)
            {
                var s = new RunSession(Lab.Value.Content, new WorldSetup { PlayerCount = 1, Seed = seed, Run = "run/golden", PlayerCharacters = ["character/baseline"], PlayerItems = [owned] });
                s.Console("god all on");
                Assert.True(s.Console("wave win").Ok);
                var c = new PlayerCommand[SimConstants.MaxPlayers];
                for (int t = 0; t < 600 && s.World.Run?.Phase != RunPhase.Break; t++) s.Step(c);
                if (s.World.ShopOffers(0).ToArray().Any(o => o?.Id == "item/hollow-needles")) n++;
            }
            return n;
        }
        int plain = Shown(), nudged = Shown("item/scope-shard", "item/nerve-stapler");
        Assert.True(nudged > plain * 1.4, $"{plain} -> {nudged} of 400");
        Assert.True(nudged < 200, $"{nudged} of 400");
    }

    [Fact]
    public void A_card_says_what_it_combines_with()
    {
        World w = Fresh();
        w.GiveItem(0, "item/scope-shard");
        w.OfferItemsForTest(0, "item/hollow-needles");
        Pairing combo = Assert.Single(w.PickPairings(0, 0), x => x.Kind == PairingKind.Combo);
        Assert.Equal("Scope Shard", combo.Name);
    }

    [Fact]
    public void Every_theme_names_real_parts_and_has_two_items()
    {
        ContentSet c = Lab.Value.Content;
        foreach (LinkDef l in c.Links)
        {
            Assert.True(c.ItemList.Count(i => i.Price > 0 && i.Links.Contains(l.Id)) >= (l.Implants ? 1 : 2), l.Id);
            Assert.All(l.Mutations, m => Assert.True(c.HasMutation(m), m));
            Assert.All(l.WeaponTags, t => Assert.True(c.Tags.Contains(t), t));
        }
    }

    // ---------------------------------------------------------------- the third pass's item rules

    [Fact]
    public void Spiked_harness_follows_armor_and_only_helps_melee()
    {
        World w = Fresh();
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        w.AddWeapon(0, "weapon/bone-saw");
        float Saw() => w.EstimateDps(0, "weapon/bone-saw", 1);
        float Gun() => w.EstimateDps(0, "weapon/security-smg", 1);
        float saw = Saw(), gun = Gun(), armor = Stat(w, 0, "stat/armor"), per = w.Content.Item("item/spiked-harness").CountModifiers[0].ValuePer;
        w.GiveItem(0, "item/spiked-harness");
        Assert.Equal(saw * (1f + per * armor), Saw(), 2);
        Assert.Equal(gun, Gun(), 3);
        w.GiveItem(0, "item/lead-apron");
        w.Step(c);
        Assert.Equal(saw * (1f + per * (armor + 4)), Saw(), 2);
    }

    [Fact]
    public void Blast_size_widens_explosions()
    {
        World w = Fresh();
        Assert.Equal(1f, w.BlastSize(0), 3);
        w.GiveItem(0, "item/wide-charge");
        Assert.Equal(1.4f, w.BlastSize(0), 3);
    }

    [Fact]
    public void Kills_make_the_dash_recharge_faster()
    {
        var w = new World(Lab.Value.Content, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/railgun"]], PlayerItems = [["item/quick-release-heels"]], Enemies = [new EnemySpawn("enemy/crawler", 5f, 0f)] });
        int before = w.DashCooldownTicks(0);
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        c[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0u);
        for (int t = 0; t < 300 && w.Enemies.Length > 0; t++) w.Step(c);
        Assert.True(w.DashCooldownTicks(0) < before);
    }
}
