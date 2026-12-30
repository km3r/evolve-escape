using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-210, third batch: Leech Swarm, Gravity Gun, Fumigator and five fusions; leeches, gathering lobs and trails.</summary>
public class WeaponBatchThreeTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static readonly PlayerCommand[] AimRight = [new PlayerCommand { AimX = 1f }, default, default, default];

    private static World With(string weapon, string enemy, params (float X, float Y)[] at)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = [weapon], Arena = "arena/cellblock-a", Seed = 3 });
        w.SetPlayerPosition(0, 0f, 0f);
        w.SetGodMode(0, true);
        foreach ((float x, float y) in at) w.SpawnEnemy(enemy, x, y);
        return w;
    }

    private static World Run(string weapon, PlayerCommand[] input, int ticks, params (float X, float Y)[] brutes)
    {
        World w = With(weapon, "enemy/brute", brutes);
        for (int t = 0; t < ticks; t++) w.Step(input);
        return w;
    }

    private static float Lost(World w, int i) => TestContent.Base.Enemy("enemy/brute").Stats.Hp - w.Enemies[i].Hp;

    private static DeployableState[] Leeches(World w) => w.DeployablesOf("deployable/leech").ToArray();

    private static ZoneState[] Mine(World w) => [.. w.Zones.ToArray().Where(z => z.Owner == 0 && !z.Hostile)];

    private static float Spread(World w) => Enumerable.Range(1, w.Enemies.Length - 1).Max(i => MathF.Sqrt(MathF.Pow(w.Enemies[i].X - w.Enemies[0].X, 2) + MathF.Pow(w.Enemies[i].Y - w.Enemies[0].Y, 2)));

    [Theory]
    [InlineData("eel-lash", "gravity-gun", "weapon/storm-well")]
    [InlineData("gravity-gun", "fumigator", "weapon/vacuum")]
    [InlineData("plasma-cutter", "fumigator", "weapon/backdraft")]
    [InlineData("leech-swarm", "needle-gun", "weapon/parasite")]
    [InlineData("leech-swarm", "auto-turret", "weapon/leech-nest")]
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
    public void The_roster_is_24_and_24_and_every_weapon_has_exactly_two_partners()
    {
        WeaponDef[] shop = [.. TestContent.Base.WeaponList.Where(x => x.InShop && !x.Part)];
        Assert.Equal(24, shop.Length);
        Assert.Equal(24, TestContent.Base.RecipeList.Count);
        Assert.All(shop, w => Assert.Equal(2, TestContent.Base.RecipeList.Count(r => r.Parents.Contains(w.Id))));
    }

    [Fact]
    public void Leeches_spread_over_the_enemies_and_bite_until_their_time_is_up()
    {
        World w = Run("weapon/leech-swarm", Idle, 200, (4f, 0f), (0f, 4f), (-4f, 0f));
        Assert.True(Leeches(w).Length >= 3);
        Assert.Equal(3, Leeches(w).Select(l => l.Target).Distinct().Count());
        for (int i = 0; i < 3; i++) Assert.True(Lost(w, i) > 0f);
        Assert.InRange(Leeches(w).Length, 1, 5); // one a second, four seconds each
        w.SetPlayerPosition(0, -14f, 0f); // out of reach of a new launch
        for (int t = 0; t < 300; t++) { w.SetPlayerPosition(0, -14f, 0f); w.Step(Idle); if (Leeches(w).Length == 0) break; }
        Assert.True(Leeches(w).Length <= 5);
    }

    [Fact]
    public void A_leech_moves_on_when_its_host_dies()
    {
        World w = With("weapon/leech-swarm", "enemy/crawler", (3f, 0f));
        w.SpawnEnemy("enemy/brute", 5f, 0f);
        int brute = w.Enemies[1].Id;
        for (int t = 0; t < 40; t++) w.Step(Idle);
        for (int t = 0; t < 200 && w.Enemies.Length > 1; t++) w.Step(Idle);
        Assert.Equal(1, w.Enemies.Length); // the Crawler is dead
        for (int t = 0; t < 30; t++) w.Step(Idle);
        Assert.Contains(Leeches(w), l => l.Target == brute);
    }

    [Fact]
    public void Leech_bites_heal_their_owner()
    {
        World w = With("weapon/leech-swarm", "enemy/brute", (4f, 0f));
        w.SetGodMode(0, false);
        w.DamagePlayer(0, 40f);
        float before = w.Hp(0);
        for (int t = 0; t < 100 && w.Hp(0) <= before; t++) { w.SetPlayerPosition(0, 0f, 0f); w.Step(Idle); }
        Assert.True(w.Hp(0) > before);
    }

    [Fact]
    public void Gravity_Gun_gathers_the_pack_only_by_hand()
    {
        (float, float)[] pack = [(6f, 0f), (6f, 3.5f), (6f, -3.5f), (9f, 0f)];
        World hand = Run("weapon/gravity-gun", AimRight, 24, pack), idle = Run("weapon/gravity-gun", Idle, 24, pack); // 8 ticks after it lands: they stay together
        Assert.True(Spread(hand) < Spread(idle) - 0.7f, $"{Spread(hand)} against {Spread(idle)}");
        Assert.True(Enumerable.Range(0, 4).Count(i => Lost(hand, i) > 0f) >= 3);
        Assert.InRange(Enumerable.Range(0, 4).Count(i => Lost(idle, i) > 0f), 1, 2);
    }

    [Fact]
    public void A_pull_along_an_open_rail_never_throws_an_enemy_over_but_a_push_does()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/gravity-gun"], Arena = "arena/lift-deck", Seed = 3 });
        w.SetGodMode(0, true);
        w.SpawnEnemy("enemy/crawler", 0f, 11f);
        int id = w.Enemies[0].Id;
        w.PullEnemy(0, 5f, 11.4f, 4f, 0f); // toward an orb that landed at the rail
        Assert.NotNull(w.FindEnemy(id));
        Assert.True(w.FindEnemy(id)!.Value.X > 2f);
        w.PushEnemyAt(0, w.Enemies[0].X, 9f, 3f);
        Assert.Null(w.FindEnemy(id));
    }

    [Fact]
    public void Fumigator_leaves_a_trail_only_with_enemies_near_and_keeps_to_its_cap()
    {
        World alone = Run("weapon/fumigator", Idle, 60);
        Assert.Empty(Mine(alone));
        World w = With("weapon/fumigator", "enemy/brute", (6f, 0f));
        int most = 0;
        for (int t = 0; t < 300; t++)
        {
            w.SetPlayerPosition(0, 0f, -4f + t * 0.03f);
            w.Step(Idle);
            most = Math.Max(most, Mine(w).Length);
        }
        Assert.InRange(most, 6, 10);
        Assert.True(Mine(w).Max(z => z.Y) - Mine(w).Min(z => z.Y) > 3f, "it's a trail, not a pile");
    }

    [Fact]
    public void Storm_Well_and_Vacuum_leave_something_in_the_middle_by_hand()
    {
        foreach ((string weapon, string status) in new[] { ("weapon/storm-well", "status/jolt"), ("weapon/vacuum", "status/corrode") })
        {
            World w = Run(weapon, AimRight, 30, (6f, 0f), (6f, 3f), (7f, -3f));
            Assert.Contains(Mine(w), z => MathF.Abs(z.X - 6f) < 2.5f && z.Radius > 1.5f);
            Assert.True(w.StatusStacks(w.Enemies[0].Id, status) > 0);
        }
    }

    [Fact]
    public void Vacuum_keeps_its_trail_when_idle()
    {
        World w = Run("weapon/vacuum", Idle, 30, (6f, 0f));
        Assert.NotEmpty(Mine(w));
        Assert.Equal(0f, Lost(w, 0)); // no orb: the enemy is outside the gas
    }

    [Fact]
    public void Backdraft_sets_off_Combust_by_itself()
    {
        World w = With("weapon/backdraft", "enemy/brute", (1f, 0f));
        int combusts = 0;
        for (int t = 0; t < 180; t++)
        {
            w.SetPlayerPosition(0, 0f, 0f);
            w.Step(Idle);
            combusts += w.Events.ToArray().Count(e => e.Type == SimEventType.Reaction);
        }
        Assert.True(combusts > 0);
    }

    [Fact]
    public void Parasite_hatches_leeches_from_what_it_kills()
    {
        World w = With("weapon/parasite", "enemy/crawler", (4f, 0f));
        w.SpawnEnemy("enemy/brute", 6f, 1f);
        w.SpawnEnemy("enemy/brute", 6f, -1f);
        w.Step(Idle);
        Assert.Empty(Leeches(w));
        for (int t = 0; t < 120 && Leeches(w).Length == 0; t++) w.Step(Idle);
        Assert.Equal(2, Leeches(w).Length);
    }

    [Fact]
    public void Leech_Nest_hatches_from_the_nest_up_to_its_cap()
    {
        World w = With("weapon/leech-nest", "enemy/brute", (5f, 0f), (0f, 5f));
        for (int t = 0; t < 32; t++) w.Step(Idle);
        DeployableState nest = Assert.Single(w.DeployablesOf("deployable/turret").ToArray());
        w.SetPlayerPosition(0, -6f, 0f);
        int most = 0;
        for (int t = 0; t < 400; t++)
        {
            w.SetPlayerPosition(0, -6f, 0f);
            w.Step(Idle);
            most = Math.Max(most, Leeches(w).Length);
        }
        Assert.Equal((nest.X, nest.Y), (w.DeployablesOf("deployable/turret")[0].X, w.DeployablesOf("deployable/turret")[0].Y));
        Assert.InRange(most, 4, 9);
    }
}
