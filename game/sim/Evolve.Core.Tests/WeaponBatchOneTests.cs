using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-210, first batch: Revolver, Eel Lash, Plasma Cutter and six fusions.</summary>
public class WeaponBatchOneTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static readonly PlayerCommand[] AimRight = [new PlayerCommand { AimX = 1f }, default, default, default];

    private static World With(string weapon, params (float X, float Y)[] brutes)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = [weapon], Arena = "arena/cellblock-a", Seed = 3 });
        w.SetPlayerPosition(0, 0f, 0f);
        w.SetGodMode(0, true);
        foreach ((float x, float y) in brutes) w.SpawnEnemy("enemy/brute", x, y);
        return w;
    }

    private static World Run(string weapon, PlayerCommand[] input, int ticks, params (float X, float Y)[] brutes)
    {
        World w = With(weapon, brutes);
        for (int t = 0; t < ticks; t++) w.Step(input);
        return w;
    }

    private static float Lost(World w, int i) => TestContent.Base.Enemy("enemy/brute").Stats.Hp - w.Enemies[i].Hp;

    private static int Hurt(World w) => Enumerable.Range(0, w.Enemies.Length).Count(i => Lost(w, i) > 0f);

    private static ZoneState[] Mine(World w) => [.. w.Zones.ToArray().Where(z => z.Owner == 0 && !z.Hostile)];

    [Theory]
    [InlineData("railgun", "flare-pistol", "weapon/sunlance")]
    [InlineData("acid-sprayer", "cryo-grenade", "weapon/permafrost-mortar")]
    [InlineData("bone-saw", "cattle-prod", "weapon/arc-saw")]
    [InlineData("attack-drone", "spore-pod", "weapon/crop-duster")]
    [InlineData("auto-shotgun", "plasma-cutter", "weapon/dragons-breath")]
    [InlineData("revolver", "eel-lash", "weapon/stormshot")]
    public void The_pairs_fuse(string a, string b, string result)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"], Run = "run/test-3" });
        s.Console("give currency 500");
        s.Console("wave win");
        Assert.True(s.Console($"give weapon {a} 1 2").Ok);
        Assert.True(s.Console($"give weapon {b} 1 2").Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/fuse", "2", 1)).Ok);
        Assert.Equal(result, s.World.WeaponId(0, 1));
    }

    [Fact]
    public void No_weapon_has_more_than_two_partners_and_both_sides_list_each_other()
    {
        foreach (WeaponDef w in TestContent.Base.WeaponList.Where(x => x.InShop && !x.Part))
        {
            string[] partners = [.. TestContent.Base.RecipeList.Where(r => r.Parents.Contains(w.Id)).Select(r => r.Parents.First(p => p != w.Id)).Order(StringComparer.Ordinal)];
            Assert.InRange(partners.Length, 1, 2);
            Assert.Equal(partners, w.FusesWith.Order(StringComparer.Ordinal));
        }
    }

    [Theory]
    [InlineData("weapon/revolver", 2)]
    [InlineData("weapon/stormshot", 4)]
    public void A_hand_aimed_round_bounces_and_an_idle_one_does_not(string weapon, int struck)
    {
        // A chain: each stands within a jump of the one before it, and only the first is on the line of fire.
        (float, float)[] chain = [(3f, 0f), (5f, 3f), (7.5f, 5.5f), (4f, 7f), (0.5f, 8.5f)];
        Assert.Equal(struck, Hurt(Run(weapon, AimRight, 12, chain)));
        Assert.Equal(1, Hurt(Run(weapon, Idle, 12, chain)));
    }

    [Fact]
    public void Eel_Lash_sweeps_a_pack_by_hand_and_flicks_at_one_when_idle()
    {
        (float, float)[] pack = [(3f, 0f), (3f, 2f), (3f, -2f)];
        World hand = Run("weapon/eel-lash", AimRight, 1, pack);
        Assert.Equal(3, Hurt(hand));
        Assert.True(hand.StatusStacks(hand.Enemies[1].Id, "status/jolt") > 0);
        World idle = Run("weapon/eel-lash", Idle, 1, (3f, 0f), (-4f, 0f), (0f, 4.5f));
        Assert.Equal(1, Hurt(idle));
    }

    [Fact]
    public void Plasma_Cutter_stacks_burn_on_the_nearest_enemy_alone()
    {
        World w = Run("weapon/plasma-cutter", Idle, 60, (1.5f, 0f), (0f, 4.5f));
        Assert.True(w.StatusStacks(w.Enemies[0].Id, "status/burn") >= 4);
    }

    [Fact]
    public void Sunlance_burns_and_marks_the_whole_line_only_by_hand()
    {
        (float, float)[] line = [(3f, 0f), (5f, 0f), (7f, 0f)];
        World hand = Run("weapon/sunlance", AimRight, 2, line), idle = Run("weapon/sunlance", Idle, 2, line);
        for (int i = 0; i < 3; i++)
        {
            Assert.True(hand.StatusStacks(hand.Enemies[i].Id, "status/burn") > 0);
            Assert.True(hand.StatusStacks(hand.Enemies[i].Id, "status/mark") > 0);
        }
        Assert.Equal(1, Hurt(idle));
        Assert.Equal(0, idle.StatusStacks(idle.Enemies[0].Id, "status/mark"));
    }

    [Fact]
    public void Permafrost_Mortar_chills_and_leaves_one_acid_pool_that_reacts()
    {
        World w = Run("weapon/permafrost-mortar", AimRight, 45, (5f, 0f), (5f, 1f));
        Assert.Contains(Mine(w), z => z.Radius > 2f);
        int reactions = 0;
        for (int t = 0; t < 120; t++)
        {
            w.Step(AimRight);
            reactions += w.Events.ToArray().Count(e => e.Type == SimEventType.Reaction);
        }
        Assert.True(reactions > 0, "acid on a chilled enemy is Frostbite");
        World idle = Run("weapon/permafrost-mortar", Idle, 60, (5f, 0f));
        Assert.True(Lost(idle, 0) > 0f);
        Assert.Empty(Mine(idle));
    }

    [Fact]
    public void Arc_Saw_jolts_what_it_touches()
    {
        World w = Run("weapon/arc-saw", Idle, 60, (1.9f, 0f), (3.6f, 0f));
        Assert.True(Hurt(w) == 2, "the second is out of the saws' reach: the lightning got it");
    }

    [Fact]
    public void Crop_Duster_covers_the_crowd_in_clouds_up_to_its_cap()
    {
        World w = With("weapon/crop-duster", (5f, 0f), (5f, 1f));
        int most = 0;
        for (int t = 0; t < 400; t++) { w.Step(Idle); most = Math.Max(most, Mine(w).Length); }
        Assert.InRange(most, 2, 3);
    }

    [Fact]
    public void Dragons_Breath_burns_a_pack_without_aiming()
    {
        World w = Run("weapon/dragons-breath", Idle, 1, (3f, 0f), (4f, 1f), (4f, -1f));
        Assert.Equal(3, Hurt(w));
        Assert.True(w.StatusStacks(w.Enemies[2].Id, "status/burn") > 0);
    }
}
