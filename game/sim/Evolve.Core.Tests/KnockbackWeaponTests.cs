using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Sledge and Riot Shield: melee weapons that push (delivery/cone and delivery/strike <c>knockback</c>).</summary>
public class KnockbackWeaponTests
{
    private static World With(string weapon, params (string Enemy, float X, float Y)[] enemies)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = [weapon], Arena = "arena/cellblock-a", Seed = 3 });
        w.SetPlayerPosition(0, 0f, 0f);
        w.SetGodMode(0, true);
        foreach ((string id, float x, float y) in enemies) w.SpawnEnemy(id, x, y);
        return w;
    }

    private static PlayerCommand[] Aim(float x, float y) =>
        [new PlayerCommand { AimX = x, AimY = y }, default, default, default];

    [Fact]
    public void Sledge_by_hand_pushes_everyone_in_front_the_same_way()
    {
        World w = With("weapon/sledge", ("enemy/brute", 2.2f, 1f), ("enemy/brute", 2.2f, -1f), ("enemy/brute", -2.5f, 0f));
        for (int t = 0; t < 3; t++) w.Step(Aim(1f, 0f));
        EnemyState[] e = w.Enemies.ToArray();
        Assert.True(e[0].X > 3.5f && e[1].X > 3.5f, $"{e[0].X}, {e[1].X}");
        Assert.Equal(1f, e[0].Y, 0);
        Assert.Equal(-1f, e[1].Y, 0);
        Assert.True(e[2].X < -2f && e[2].Hp == TestContent.Base.Enemy("enemy/brute").Stats.Hp); // behind: untouched
    }

    [Fact]
    public void Sledge_on_fallback_taps_one_enemy()
    {
        World w = With("weapon/sledge", ("enemy/brute", 2.2f, 0.4f), ("enemy/brute", 2.3f, -0.4f));
        for (int t = 0; t < 3; t++) w.Step(new PlayerCommand[SimConstants.MaxPlayers]);
        float full = TestContent.Base.Enemy("enemy/brute").Stats.Hp;
        Assert.Equal(1, w.Enemies.ToArray().Count(e => e.Hp < full));
        Assert.All(w.Enemies.ToArray(), e => Assert.True(e.X < 3.4f));
    }

    [Fact]
    public void A_shield_shoves_an_enemy_once_every_two_seconds()
    {
        World w = With("weapon/riot-shield", ("enemy/brute", 2f, 0f));
        int shoves = 0;
        float last = w.Enemies[0].X;
        for (int t = 0; t < 230; t++)
        {
            w.Step(new PlayerCommand[SimConstants.MaxPlayers]);
            if (w.Enemies.Length == 0) break;
            if (w.Enemies[0].X - last > 0.8f) shoves++;
            last = w.Enemies[0].X;
        }
        Assert.Equal(2, shoves);
    }

    [Fact]
    public void Elites_move_half_as_far_and_anchored_enemies_stay()
    {
        World w = With("weapon/security-smg", ("enemy/crawler", 3f, 0f), ("enemy/crawler", 3f, 3f), ("enemy/sentry", 3f, -3f));
        EnemyState plain = w.Enemies[0], elite = w.Enemies[1], anchored = w.Enemies[2];
        elite.Elite = 0; // the first trait counts too
        w.PushEnemy(ref plain, 0f, 0f, 2f);
        w.PushEnemy(ref elite, 0f, 3f, 2f);
        w.PushEnemy(ref anchored, 0f, -3f, 2f);
        Assert.Equal(5f, plain.X, 2);
        Assert.Equal(4f, elite.X, 2);
        Assert.Equal(3f, anchored.X, 2);
    }
}
