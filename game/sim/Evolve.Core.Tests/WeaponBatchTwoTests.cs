using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Q-210, second batch: Frost Harpoon, Auto-Turret, Needle Gun and four fusions; pulls and planted guns.</summary>
public class WeaponBatchTwoTests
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

    private static int Hurt(World w) => Enumerable.Range(0, w.Enemies.Length).Count(i => Lost(w, i) > 0f);

    private static float FromPlayer(World w, int i) => MathF.Sqrt(w.Enemies[i].X * w.Enemies[i].X + w.Enemies[i].Y * w.Enemies[i].Y);

    [Theory]
    [InlineData("revolver", "frost-harpoon", "weapon/whaler")]
    [InlineData("frost-harpoon", "cryo-mine-layer", "weapon/trapline")]
    [InlineData("tesla-coil", "auto-turret", "weapon/tesla-tower")]
    [InlineData("security-smg", "needle-gun", "weapon/viper")]
    public void The_pairs_fuse(string a, string b, string result)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/plasma-cutter"], Run = "run/test-3" });
        s.Console("give currency 500");
        s.Console("wave win");
        Assert.True(s.Console($"give weapon {a} 1 2").Ok);
        Assert.True(s.Console($"give weapon {b} 1 2").Ok);
        Assert.True(s.Act(new BreakCommand(0, "action/fuse", "2", 1)).Ok);
        Assert.Equal(result, s.World.WeaponId(0, 1));
    }

    [Fact]
    public void Frost_Harpoon_yanks_a_line_by_hand_and_only_spears_one_when_idle()
    {
        (float, float)[] line = [(4f, 0f), (6f, 0f), (7.5f, 0f)];
        World hand = Run("weapon/frost-harpoon", AimRight, 1, line), idle = Run("weapon/frost-harpoon", Idle, 1, line);
        Assert.Equal(3, Hurt(hand));
        Assert.InRange(FromPlayer(hand, 0), 1.7f, 2.1f); // stops short of you
        Assert.InRange(FromPlayer(hand, 1), 1.7f, 2.3f);
        Assert.InRange(FromPlayer(hand, 2), 3.2f, 3.7f); // 4 u is all the chain has
        Assert.Equal(1, Hurt(idle));
        Assert.True(FromPlayer(idle, 0) > 3.8f);
    }

    [Fact]
    public void A_pull_never_pushes_away_and_leaves_bosses_where_they_are()
    {
        World near = Run("weapon/frost-harpoon", AimRight, 1, (1.5f, 0f));
        Assert.InRange(FromPlayer(near, 0), 1.3f, 1.6f);
        string boss = TestContent.Base.EnemyList.First(e => e.Tags.Contains("enemy:boss")).Id;
        World w = With("weapon/frost-harpoon", boss, (6f, 0f));
        w.PullEnemy(0, 0f, 0f, 4f, 1.9f);
        Assert.Equal(6f, w.Enemies[0].X, 0.01f);
    }

    [Fact]
    public void Auto_Turret_holds_its_spot_until_you_leave_it_behind()
    {
        World w = With("weapon/auto-turret", "enemy/brute", (5f, 0f));
        w.Step(Idle);
        DeployableState planted = Assert.Single(w.DeployablesOf("deployable/turret").ToArray());
        Assert.True(planted.ArmTicks > 0);
        Assert.Empty(w.Projectiles.ToArray()); // still setting up
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.True(Lost(w, 0) > 0f);
        w.SetPlayerPosition(0, 0f, 6f); // inside the leash
        w.Step(Idle);
        Assert.Equal((planted.X, planted.Y), (w.DeployablesOf("deployable/turret")[0].X, w.DeployablesOf("deployable/turret")[0].Y));
        w.SetPlayerPosition(0, -9f, 0f);
        w.Step(Idle);
        DeployableState moved = Assert.Single(w.DeployablesOf("deployable/turret").ToArray());
        Assert.InRange(moved.X, -9.9f, -8.1f);
        Assert.True(moved.ArmTicks > 0);
    }

    [Fact]
    public void Two_turrets_stand_side_by_side()
    {
        World w = With("weapon/auto-turret", "enemy/brute");
        w.AddWeapon(0, "weapon/auto-turret");
        w.Step(Idle);
        DeployableState[] two = w.DeployablesOf("deployable/turret").ToArray();
        Assert.Equal(2, two.Length);
        float dx = two[0].X - two[1].X, dy = two[0].Y - two[1].Y;
        Assert.True(MathF.Sqrt(dx * dx + dy * dy) > 0.5f, "both would draw as one");
    }

    [Fact]
    public void A_turret_leaves_at_wave_end()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/auto-turret"], Run = "run/test-3" });
        for (int t = 0; t < 30; t++) s.World.Step(Idle);
        Assert.Single(s.World.DeployablesOf("deployable/turret").ToArray());
        s.Console("wave win"); // selling and fusing only happen in the break, so no turret outlives its weapon
        Assert.Empty(s.World.DeployablesOf("deployable/turret").ToArray());
    }

    [Fact]
    public void Needle_Gun_goes_through_a_line_and_corrodes()
    {
        World w = Run("weapon/needle-gun", Idle, 90, (3f, 0f), (4.5f, 0f), (6f, 0f));
        Assert.True(Hurt(w) >= 2);
        Assert.True(w.StatusStacks(w.Enemies[0].Id, "status/corrode") > 0);
    }

    [Fact]
    public void Whaler_drags_the_pack_together_only_by_hand()
    {
        (float, float)[] pack = [(4f, 0f), (6f, 4f), (9f, 5f), (10f, 0.5f)];
        static float Spread(World w) => Enumerable.Range(1, w.Enemies.Length - 1).Sum(i => MathF.Abs(w.Enemies[i].X - w.Enemies[0].X) + MathF.Abs(w.Enemies[i].Y - w.Enemies[0].Y));
        World hand = Run("weapon/whaler", AimRight, 14, pack), idle = Run("weapon/whaler", Idle, 14, pack);
        Assert.True(Hurt(hand) >= 3);
        Assert.True(Spread(hand) < Spread(idle) - 4f, $"{Spread(hand)} against {Spread(idle)}");
        Assert.Equal(1, Hurt(idle));
    }

    [Fact]
    public void Trapline_lays_mines_alone_and_yanks_by_hand()
    {
        World w = With("weapon/trapline", "enemy/brute", (7f, 0f));
        w.Step(AimRight);
        Assert.InRange(FromPlayer(w, 0), 1.7f, 2.1f);
        World idle = With("weapon/trapline", "enemy/brute", (7f, 0f));
        int most = 0;
        for (int t = 0; t < 240; t++) { idle.Step(Idle); most = Math.Max(most, idle.MineCount); }
        Assert.InRange(most, 1, 4);
    }

    [Fact]
    public void A_yanked_enemy_stops_on_a_mine_in_its_way_and_sets_it_off()
    {
        World w = With("weapon/trapline", "enemy/brute", (7f, 0f));
        w.AddMineForTest(0, 0, "weapon/trapline-mines", 4f, 0.3f);
        w.PullEnemy(0, 0f, 0f, 6f, 1.9f);
        Assert.Equal(4f, w.Enemies[0].X, 0.05f);
        float before = Lost(w, 0);
        w.Step(Idle);
        Assert.True(Lost(w, 0) > before);
        World off = With("weapon/trapline", "enemy/brute", (7f, 0f));
        off.AddMineForTest(0, 0, "weapon/trapline-mines", 4f, 0f, armTicks: 20);
        off.PullEnemy(0, 0f, 0f, 6f, 1.9f);
        Assert.Equal(1.9f, off.Enemies[0].X, 0.05f); // still arming: it slides past
    }

    [Fact]
    public void Tesla_Tower_zaps_five_around_itself_not_around_you()
    {
        World w = With("weapon/tesla-tower", "enemy/brute");
        for (int t = 0; t < 40; t++) w.Step(Idle);
        w.SetPlayerPosition(0, -7f, 0f); // the tower stays at the origin
        foreach ((float x, float y) in new[] { (3f, 0f), (0f, 3f), (3f, 2f), (0f, -3f), (2f, -2f), (4f, 1f) }) w.SpawnEnemy("enemy/brute", x, y);
        SimEvent[] zaps = [];
        for (int t = 0; t < 40 && zaps.Length == 0; t++)
        {
            w.Step(Idle);
            zaps = [.. w.Events.ToArray().Where(e => e.Type == SimEventType.Attack && e.Weapon >= 0)];
        }
        Assert.Equal(5, zaps.Length); // the jolt it leaves arcs on from there
        Assert.All(zaps, e => Assert.InRange(MathF.Abs(e.X) + MathF.Abs(e.Y), 0f, 1.2f));
        Assert.True(w.StatusStacks(w.Enemies[0].Id, "status/jolt") > 0);
    }

    [Fact]
    public void Viper_fires_three_needles()
    {
        World w = Run("weapon/viper", Idle, 1, (8f, 0f));
        Assert.Equal(3, w.Projectiles.Length);
        Assert.Equal(3, w.Projectiles.ToArray().Select(p => p.VY).Distinct().Count());
    }
}
