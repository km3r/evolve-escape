using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-220 batch 2: the Hive and Cardio strains, Medic Specimen and Swarm Host, small drones, turrets and healing.</summary>
public class HiveCardioTests
{
    private const string Vine = "enemy/snare-vine"; // never moves
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static ContentSet C => TestContent.Base;
    private static readonly int Small = C.DeployableIndex("deployable/small-drone"), Turret = C.DeployableIndex("deployable/pod-turret");

    /// <summary>Players in the middle of an arena with a weapon that never hits anything here.</summary>
    private static World Solo(string? mutation = null, string weapon = "weapon/cryo-mine-layer", string? character = null, int players = 1, bool god = true)
    {
        var w = new World(C, new WorldSetup
        {
            PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat(weapon, players)], Arena = "arena/cellblock-a", Seed = 9,
            PlayerCharacters = character == null ? [] : [character],
        });
        if (mutation != null) w.GiveMutation(0, mutation);
        for (int p = 0; p < players; p++)
        {
            w.SetPlayerPosition(p, 0f, p * -2f);
            w.SetGodMode(p, god);
        }
        return w;
    }

    private static void Steps(World w, int n, PlayerCommand[]? cmd = null) { for (int t = 0; t < n; t++) w.Step(cmd ?? Idle); }
    private static int Drones(World w, int p = 0) => w.Deployables.Of(Small).ToArray().Count(d => d.Owner == p);
    private static int Turrets(World w) => w.Deployables.Of(Turret).Length;
    private static float Stat(World w, string id, int p = 0) => w.PlayerStat(p, C.Stats.Get(id)).Value;
    private static float Lost(World w, int id, float hp) => hp - w.FindEnemy(id)!.Value.Hp;

    /// <summary>The first two Hive pieces that make no drones of their own when nothing hits.</summary>
    private static World Hive2(string weapon = "weapon/cryo-mine-layer", int players = 1)
    {
        World w = Solo("mutation/royal-serum", weapon, players: players);
        w.GiveMutation(0, "mutation/pheromone-serum");
        return w;
    }

    // ---------------------------------------------------------------- small drones

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Hive_2_keeps_one_drone_out_for_its_owner_only(int players)
    {
        World w = Hive2(players: players);
        Steps(w, 300);
        Assert.Equal(1, Drones(w));
        for (int p = 1; p < players; p++) Assert.Equal(0, Drones(w, p));
        DeployableState d = w.Deployables.Of(Small)[0];
        (float x, float y) = w.Position(0);
        Assert.InRange(MathF.Sqrt((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y)), 1f, 1.8f); // it circles its owner
    }

    [Fact]
    public void A_drone_shoots_the_nearest_enemy_in_reach_and_its_kill_is_the_owners()
    {
        World w = Hive2();
        int near = w.SpawnEnemy(Vine, 4f, 0f, -1, 500f), far = w.SpawnEnemy(Vine, 14f, 0f, -1, 500f);
        float hp = w.FindEnemy(near)!.Value.Hp;
        bool shot = false;
        for (int t = 0; t < 240; t++) { w.Step(Idle); shot |= w.Events.ToArray().Any(e => e.Type == SimEventType.DroneShot && e.Owner == 0 && e.EntityId == near); }
        Assert.True(shot);
        Assert.True(Lost(w, near, hp) > 0f);
        Assert.Equal(hp, w.FindEnemy(far)!.Value.Hp);
        int weak = w.SpawnEnemy("enemy/crawler", 2f, 0f, -1, 0.05f);
        bool credited = false;
        for (int t = 0; t < 240 && !credited; t++) { w.Step(Idle); credited = w.Events.ToArray().Any(e => e.Type == SimEventType.Kill && e.EntityId == weak && e.Owner == 0); }
        Assert.True(credited);
    }

    [Fact]
    public void Royal_Serum_and_Hive_Mind_make_drones_hit_harder()
    {
        float Dealt(params string[] more)
        {
            World w = Solo("mutation/brood-serum");
            foreach (string m in more) w.GiveMutation(0, m);
            int id = w.SpawnEnemy(Vine, 4f, 0f, -1, 500f);
            float hp = w.FindEnemy(id)!.Value.Hp;
            float amount = 0f;
            for (int t = 0; t < 120; t++) { w.Step(Idle); foreach (SimEvent e in w.Events) if (e.Type == SimEventType.DroneShot) amount = e.Amount; }
            Assert.True(Lost(w, id, hp) > 0f);
            return amount; // of one shot, before the enemy's armor
        }
        float plain = Dealt();
        Assert.True(plain > 0f);
        Assert.Equal(1.25f, Dealt("mutation/royal-serum") / plain, 2);
        Assert.Equal(1.4f, Dealt("mutation/hive-mind") / plain, 2);
    }

    [Fact]
    public void Brood_Serum_costs_everything_but_drones_damage()
    {
        MutationDef m = C.Mutation("mutation/brood-serum");
        ModifierDef cost = Assert.Single(m.Modifiers, x => x.Stat == "stat/damage");
        Assert.False(Stats.TagFilter.Matches(cost.Filter!, C.Weapon("weapon/attack-drone").Tags, out _));
        Assert.True(Stats.TagFilter.Matches(cost.Filter!, C.Weapon("weapon/railgun").Tags, out _));
    }

    [Fact]
    public void Six_drones_at_most_and_drone_weapons_count_toward_them()
    {
        World w = Solo("mutation/brood-serum");
        for (int i = 0; i < 9; i++) w.GiveMutation(0, "mutation/brood-serum");
        Steps(w, 10);
        Assert.Equal(6, Drones(w));
        World v = Solo("mutation/brood-serum", "weapon/attack-drone");
        for (int i = 0; i < 9; i++) v.GiveMutation(0, "mutation/brood-serum");
        Steps(v, 10);
        Assert.Equal((5, 6), (Drones(v), v.DroneCount(0)));
    }

    [Fact]
    public void Hive_3_gives_small_drones_the_first_weapons_element()
    {
        foreach ((string weapon, string? status) in new[] { ("weapon/cryo-mine-layer", "status/chill"), ("weapon/riot-shield", null) })
        {
            World w = Hive2(weapon);
            w.GiveMutation(0, "mutation/brood-serum");
            int id = w.SpawnEnemy(Vine, 5f, 0f, -1, 500f);
            bool any = false;
            for (int t = 0; t < 300; t++) { w.Step(Idle); any |= w.FindEnemy(id)!.Value.Statuses?.Any(s => s is { StackList.Count: > 0 }) == true || w.FindEnemy(id)!.Value.FrozenTicks > 0; }
            Assert.Equal(status != null, any);
            Assert.Equal(3, Drones(w)); // Hive 2, Hive 3, Brood Serum
        }
    }

    [Fact]
    public void Drones_fight_on_for_5_seconds_after_their_owner_goes_out_then_rest()
    {
        World w = Hive2(players: 2);
        int id = w.SpawnEnemy(Vine, 4f, 0f, -1, 5000f);
        Steps(w, 60);
        w.SetPlayerOut(0, true);
        bool early = false, late = false;
        for (int t = 0; t < 600; t++)
        {
            w.Step(Idle);
            bool shot = w.Events.ToArray().Any(e => e.Type == SimEventType.DroneShot && e.EntityId == id);
            if (t < 290) early |= shot; else if (t > 305) late |= shot;
        }
        Assert.True(early);
        Assert.False(late);
        w.SetPlayerOut(0, false);
        w.SetHpForTest(0, 50f);
        Steps(w, 5);
        Assert.True(w.DronesAwake(0));
    }

    [Fact]
    public void Hatchery_Grips_launches_one_on_every_12th_weapon_hit_and_it_leaves()
    {
        World w = Solo("mutation/hatchery-grips", "weapon/security-smg");
        int id = w.SpawnEnemy(Vine, 4f, 0f, -1, 9000f);
        int hits = 0;
        for (int t = 0; t < 1200 && Drones(w) == 0; t++) { w.Step(Idle); hits += w.Events.ToArray().Count(e => e.Type == SimEventType.Hit && e.Weapon >= 0); }
        Assert.InRange(hits, 12, 13); // real hits, whatever the weapon's proc coefficient
        w.DamageEnemyForTest(id, 1e6f);
        Steps(w, 480 + 5);
        Assert.Equal(0, Drones(w));
    }

    [Fact]
    public void Hive_Spine_releases_two_when_hit_with_a_cooldown()
    {
        World w = Solo("mutation/hive-spine", god: false);
        w.DamagePlayer(0, 5f);
        Steps(w, 2);
        Assert.Equal(2, Drones(w));
        w.DamagePlayer(0, 5f);
        Steps(w, 2);
        Assert.Equal(2, Drones(w));
        Steps(w, 380);
        Assert.Equal(0, Drones(w));
    }

    [Fact]
    public void Drop_Pods_leaves_a_turret_where_the_dash_started_and_it_shoots()
    {
        World w = Solo("mutation/drop-pods");
        int id = w.SpawnEnemy(Vine, -3f, 0f, -1, 500f);
        float hp = w.FindEnemy(id)!.Value.Hp;
        w.Step([new PlayerCommand { MoveX = 1f, Buttons = (uint)Input.CommandButtons.Dash }, default, default, default]);
        Steps(w, 30);
        DeployableState t = Assert.Single(w.Deployables.Of(Turret).ToArray());
        Assert.True(MathF.Abs(t.X) < 1f && w.Position(0).X > 1.5f);
        Steps(w, 60);
        Assert.True(Lost(w, id, hp) > 0f);
        Assert.Equal(0, w.DroneCount(0)); // a turret is not a drone
        Steps(w, 300);
        Assert.Equal(0, Turrets(w));
    }

    [Fact]
    public void Hive_Mind_sends_drones_at_what_you_hit_by_hand()
    {
        World w = Solo("mutation/hive-mind", "weapon/railgun");
        w.GiveMutation(0, "mutation/brood-serum");
        w.SpawnEnemy(Vine, -3f, 0f, -1, 9000f); // nearer, on the other side
        int aimed = w.SpawnEnemy(Vine, 5f, 0f, -1, 9000f);
        var cmd = new PlayerCommand[] { new() { AimX = 1f, Buttons = (uint)Input.CommandButtons.Fire }, default, default, default };
        int at = 0, else_ = 0;
        for (int t = 0; t < 600; t++)
        {
            w.Step(cmd);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.DroneShot && t > 200) { if (e.EntityId == aimed) at++; else else_++; }
        }
        Assert.True(at > 5 * else_ && at > 0, $"{at} at the aimed one, {else_} elsewhere");
    }

    [Fact]
    public void Pheromone_and_Carapace_Nest_count_drones_live()
    {
        World w = Solo("mutation/pheromone-serum", character: "character/swarm-host");
        w.GiveMutation(0, "mutation/carapace-nest");
        w.GiveMutation(0, "mutation/brood-serum");
        Steps(w, 3);
        int n = w.DroneCount(0);
        Assert.Equal(4, n); // Swarm Host starts with 1, then Hive 2, Hive 3 and Brood Serum
        Assert.Equal(0.03f * n, Stat(w, "stat/attack-speed"), 3);
        Assert.Equal(0.04f * n, Stat(w, "stat/damage-reduction"), 3);
    }

    [Fact]
    public void A_drone_serum_only_fits_once_something_makes_drones()
    {
        MutationDef royal = C.Mutation("mutation/royal-serum");
        Assert.False(Solo().Fits(0, royal));
        Assert.True(Solo(weapon: "weapon/attack-drone").Fits(0, royal));
        Assert.True(Solo("mutation/hive-spine").Fits(0, royal));
        Assert.True(Solo("mutation/brood-serum").Fits(0, royal));
        Assert.True(Solo().Fits(0, C.Mutation("mutation/plasma-serum")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Swarm_Host_starts_with_a_drone_hatches_one_every_2_levels_and_refuses_firearms(int players)
    {
        World w = Solo(character: "character/swarm-host", players: players);
        Assert.NotNull(w.PreviewWeapon(0, "weapon/security-smg", 1).CannotHold);
        Assert.Null(w.PreviewWeapon(0, "weapon/tesla-coil", 1).CannotHold);
        foreach ((int level, int want) in new[] { (1, 1), (2, 2), (5, 3), (8, 5), (10, 6), (16, 6) })
        {
            while (w.Level(0) < level) w.GiveXp(0, 50f);
            Steps(w, 3);
            Assert.Equal(want, Drones(w));
        }
    }

    // ---------------------------------------------------------------- healing

    [Fact]
    public void Cardio_3_heals_you_and_allies_near_you_when_hit_low()
    {
        World w = Solo("mutation/donor-serum", players: 3, god: false);
        w.GiveMutation(0, "mutation/vigor-serum");
        w.GiveMutation(0, "mutation/vital-scanner");
        w.SetPlayerPosition(2, 0f, 12f);
        for (int p = 0; p < 3; p++) w.SetHpForTest(p, 60f);
        w.DamagePlayer(0, 5f);
        Steps(w, 30);
        Assert.InRange(w.Hp(1), 60f, 60.01f); // still above 30%
        w.SetHpForTest(0, 28f);
        w.DamagePlayer(0, 5f);
        float low = w.Hp(0);
        Steps(w, 250);
        Assert.InRange(w.Hp(0) - low, 23f, 28f); // 6 per second for 4 s, and Cardio 2's own regen
        Assert.InRange(w.Hp(1) - 60f, 23f, 25f);
        Assert.Equal(60f, w.Hp(2), 2); // too far
        w.SetHpForTest(0, 20f);
        w.DamagePlayer(0, 2f);
        low = w.Hp(0);
        Steps(w, 120);
        Assert.InRange(w.Hp(0) - low, 0f, 1.5f); // 20 s cooldown
    }

    [Fact]
    public void Second_Heart_heals_only_after_4_quiet_seconds()
    {
        var s = new RunSession(C, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cryo-mine-layer"], Wave = "wave/cellblock-survive", Seed = 4 });
        World w = s.World;
        w.GiveMutation(0, "mutation/second-heart");
        Steps(w, 10);
        w.SetHpForTest(0, 50f);
        w.DamagePlayer(0, 1f);
        w.SetGodMode(0, true);
        float hp = w.Hp(0);
        Steps(w, 230);
        Assert.Equal(hp, w.Hp(0), 2);
        Steps(w, 130);
        Assert.InRange(w.Hp(0) - hp, 4f, 8f);
    }

    [Fact]
    public void Transfusion_Grips_heals_you_and_only_the_nearest_hurt_ally()
    {
        World w = Solo("mutation/transfusion-grips", "weapon/security-smg", players: 3);
        w.SetPlayerPosition(2, 0f, 4f);
        w.SpawnEnemy(Vine, 4f, 0f, -1, 9000f);
        for (int p = 0; p < 3; p++) w.SetHpForTest(p, 50f);
        Steps(w, 600);
        Assert.True(w.Hp(0) > 52f);
        Assert.True(w.Hp(1) > 52f);
        Assert.Equal(50f, w.Hp(2), 2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void Pulse_Boots_heals_everyone_near_with_Support_power_and_a_cooldown(int players)
    {
        World w = Solo("mutation/pulse-boots", players: players);
        w.GiveMutation(0, "mutation/donor-serum");
        float regen = Stat(w, "stat/hp-regen") * 6f / 60f;
        for (int p = 0; p < players; p++) w.SetHpForTest(p, 50f);
        w.Step([new PlayerCommand { MoveX = 1f, Buttons = (uint)Input.CommandButtons.Dash }, default, default, default]);
        Steps(w, 5);
        Assert.Equal(50f + 4f * 1.3f + regen, w.Hp(0), 2);
        for (int p = 1; p < players; p++) Assert.Equal(p * 2f < 6f ? 55.2f : 50f, w.Hp(p), 2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Medic_Specimen_heals_when_currency_is_picked_up_allies_more(int players)
    {
        World w = Solo("mutation/stim-drip", character: "character/medic-specimen", players: players);
        for (int p = 0; p < players; p++) w.SetHpForTest(p, 50f);
        int picked = 0;
        for (int i = 0; i < 200 && picked < 8; i++) // every 8th pickup heals
        {
            for (int p = 0; p < players; p++) Assert.Equal(50f, w.Hp(p), 2);
            Pick();
        }
        void Pick()
        {
            w.DamageEnemyForTest(w.SpawnEnemy("enemy/brute", 0.5f, 0.3f), 1e6f);
            for (int t = 0; t < 30; t++) { w.Step(Idle); picked += w.Events.ToArray().Count(e => e.Type == SimEventType.Pickup && e.Owner == 0); }
        }
        Assert.True(picked >= 8);
        Steps(w, 2);
        Assert.Equal(54f, w.Hp(0), 2);
        for (int p = 1; p < players; p++) Assert.Equal(58f, w.Hp(p), 2);
        for (int p = 0; p < players; p++) Assert.Equal(0.15f, Stat(w, "stat/attack-speed", p), 3);
    }

    // ---------------------------------------------------------------- data

    [Fact]
    public void Each_new_character_leans_to_its_strain_and_has_one_exclusive_in_it()
    {
        foreach ((string id, string strain) in new[] { ("character/medic-specimen", "strain:cardio"), ("character/swarm-host", "strain:hive") })
        {
            Assert.Equal([strain], C.Character(id).StrainLean);
            MutationDef own = Assert.Single(C.MutationList, m => m.Exclusive == id);
            Assert.Equal((strain, MutationKind.Implant), (own.Strain, own.Kind));
        }
    }

    [Fact]
    public void A_drone_kind_without_a_gun_and_a_bad_condition_fail_the_load()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["registries/deployables.json"] = """{"deployables":[{"id":"deployable/x","use":"deploy/guard-drone","presentation":"x"}]}""",
            ["characters/a.json"] = """{"id":"character/a","display":"A","role":"any","startingWeapons":["weapon/w"],"effects":[{"on":"trigger:on-kill","if":{"hpAtOrBelow":3},"do":[{"verb":"verb/heal","amount":1}]}]}""",
        });
        LoadResult r = c.Load();
        Assert.False(r.Ok);
        Assert.Contains("needs a drone block", r.Report.ToString());
        Assert.Contains("hpAtOrBelow", r.Report.ToString());
    }

    [Fact]
    public void A_replay_of_a_drone_fight_ends_on_the_same_hash()
    {
        ulong Run()
        {
            World w = Solo("mutation/hatchery-grips", "weapon/security-smg", "character/medic-specimen", players: 2);
            foreach (string m in new[] { "hive-mind", "hive-spine", "drop-pods", "brood-serum", "plasma-serum", "donor-serum" }) w.GiveMutation(0, "mutation/" + m);
            for (int i = 0; i < 20; i++) w.SpawnEnemy("enemy/crawler", 5f + i * 0.4f, i % 3);
            Steps(w, 600);
            return w.ComputeHash();
        }
        Assert.Equal(Run(), Run());
    }
}
