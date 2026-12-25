using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Slag Hammer, Breacher and Siege Ram (Q-186), and Rot Grinder's lobbed spores.</summary>
public class MeleeFusionTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World With(string weapon, params (string Enemy, float X, float Y)[] enemies)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = [weapon], Arena = "arena/cellblock-a", Seed = 3 });
        w.SetPlayerPosition(0, 0f, 0f);
        w.SetGodMode(0, true);
        foreach ((string id, float x, float y) in enemies) w.SpawnEnemy(id, x, y);
        return w;
    }

    private static PlayerCommand[] AimRight() => [new PlayerCommand { AimX = 1f }, default, default, default];

    private static ZoneState[] Mine(World w) => [.. w.Zones.ToArray().Where(z => z.Owner == 0 && !z.Hostile)];

    private static float Lost(World w, int index) => TestContent.Base.Enemy("enemy/brute").Stats.Hp - w.Enemies[index].Hp;

    [Theory]
    [InlineData("sledge", "incinerator", "weapon/slag-hammer")]
    [InlineData("riot-shield", "auto-shotgun", "weapon/breacher")]
    [InlineData("sledge", "riot-shield", "weapon/siege-ram")]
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
    public void Slag_Hammer_leaves_fire_only_when_swung_by_hand()
    {
        World idle = With("weapon/slag-hammer", ("enemy/brute", 2.2f, 0f));
        for (int t = 0; t < 30; t++) idle.Step(Idle);
        Assert.True(Lost(idle, 0) > 0f);
        Assert.Empty(Mine(idle));

        World aimed = With("weapon/slag-hammer", ("enemy/brute", 2.2f, 0.5f), ("enemy/brute", 2.2f, -0.5f));
        for (int t = 0; t < 3; t++) aimed.Step(AimRight());
        Assert.Single(Mine(aimed)); // two hits, one patch
    }

    [Fact]
    public void A_weapons_own_effects_grow_with_its_level()
    {
        // Player weapons start at the lowest level (E1): the fire's number in the data is the one at E3.
        World w = With("weapon/slag-hammer", ("enemy/brute", 2.2f, 0f));
        for (int t = 0; t < 3; t++) w.Step(AimRight());
        Assert.Equal(24f * TestContent.Base.Combat.Evolved.TierDamage[0], Mine(w).Single().Damage, 3);
    }

    [Fact]
    public void Breacher_blasts_the_enemies_it_cannot_reach()
    {
        // 3 in reach get the bash; the fourth stands behind the nearest, past the bash's 2.8 u.
        World w = With("weapon/breacher", ("enemy/brute", 2f, 0f), ("enemy/brute", 0f, 2.2f), ("enemy/brute", 0f, -2.2f), ("enemy/brute", 4.6f, 0f));
        w.Step(Idle);
        w.Step(Idle);
        Assert.True(Lost(w, 3) > 0f);
    }

    [Fact]
    public void Siege_Ram_bashes_alone_and_its_wave_grows_with_armor()
    {
        World idle = With("weapon/siege-ram", ("enemy/brute", 2.2f, 0f));
        for (int t = 0; t < 30; t++) idle.Step(Idle);
        Assert.True(Lost(idle, 0) > 0f);

        // The one behind the target is out of the swing's reach (3.4 u): only the shockwave gets there.
        float Wave(int vests)
        {
            World w = With("weapon/siege-ram", ("enemy/brute", 2.6f, 0f), ("enemy/brute", 4.9f, 0f));
            for (int i = 0; i < vests; i++) w.GiveItem(0, "item/riot-vest");
            w.Step(AimRight());
            w.Step(AimRight());
            return Lost(w, 1);
        }
        float bare = Wave(0), armored = Wave(3);
        Assert.True(bare > 0f, "the wave reaches past the swing");
        Assert.True(armored > bare + 1f, $"{armored} vs {bare}");
    }

    [Fact]
    public void Rot_Grinder_lobs_spores_at_enemies_its_saws_cannot_reach()
    {
        World w = With("weapon/rot-grinder", ("enemy/sentry", 6f, 0f));
        for (int t = 0; t < 90; t++) w.Step(Idle);
        Assert.InRange(Mine(w).Length, 1, 2);
        Assert.True(w.StatusStacks(w.Enemies[0].Id, "status/corrode") > 0);
    }
}
