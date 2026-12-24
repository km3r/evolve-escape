using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 2: the Burrower, the Mender and regenerating elites.</summary>
public class BurrowAndMendTests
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

    private static EnemyState Only(World w, string id) => w.Enemies.ToArray().First(e => TestContent.Base.EnemyList[e.Def].Id == id);

    [Fact]
    public void Burrower_cannot_be_shot_underground_and_comes_up_exposed()
    {
        World w = With("weapon/security-smg", ("enemy/burrower", 5f, 0f));
        for (int t = 0; t < 200 && !w.Enemies[0].Under; t++) w.Step(Idle);
        float hp = w.Enemies[0].Hp;
        bool cracked = false;
        int t2 = 0;
        for (; t2 < 260 && w.Enemies[0].Under; t2++)
        {
            w.Step(Idle);
            if (w.Enemies[0].Under) Assert.Equal(hp, w.Enemies[0].Hp);
            cracked |= w.Telegraphs.ToArray().Any(x => x.Shape == TelegraphShape.Circle);
        }
        Assert.True(cracked, "the ground cracks before it bursts");
        Assert.InRange(t2, 42, 230); // 180 underground + the 42 f crack at most
        for (int t = 0; t < 60 && w.Enemies.Length > 0; t++) w.Step(Idle);
        Assert.True(w.Enemies.Length == 0 || w.Enemies[0].Hp < hp, "above ground it can be shot");
    }

    [Fact]
    public void Damage_over_time_follows_it_underground()
    {
        World w = With("weapon/cattle-prod", ("enemy/burrower", 9f, 0f));
        w.ApplyStatus(w.Enemies[0].Id, "status/burn", 0, 3);
        for (int t = 0; t < 60 && !w.Enemies[0].Under; t++) w.Step(Idle);
        float hp = w.Enemies[0].Hp;
        for (int t = 0; t < 40; t++) w.Step(Idle);
        Assert.True(w.Enemies[0].Under && w.Enemies[0].Hp < hp);
    }

    [Fact]
    public void Burrower_and_slammer_never_pin_one_player_together()
    {
        World w = With("weapon/cattle-prod", ("enemy/burrower", 5f, 1f), ("enemy/burrower", 5f, -1f), ("enemy/slammer", -6f, 0f), ("enemy/slammer", 0f, 6f));
        for (int t = 0; t < 900; t++)
        {
            w.Step(Idle);
            Assert.True(w.Telegraphs.ToArray().Count(x => x.Shape == TelegraphShape.Circle && x.ImpactTick > w.Tick) <= 2, "one per player, plus one that ran out of time underground");
        }
    }

    [Fact]
    public void Mender_heals_the_most_hurt_and_a_push_breaks_the_cord()
    {
        World w = With("weapon/cattle-prod", ("enemy/mender", 9f, 0f), ("enemy/brute", 8f, 4f), ("enemy/guard", 9f, -3f));
        EnemyState brute = Only(w, "enemy/brute");
        w.DamageEnemyForTest(brute.Id, brute.MaxHp * 0.6f);
        for (int t = 0; t < 80; t++) w.Step(Idle);
        EnemyState mender = Only(w, "enemy/mender");
        Assert.Equal(brute.Id, mender.Cord);
        Assert.True(mender.CordOn);
        Assert.True(Only(w, "enemy/brute").Hp > brute.MaxHp * 0.4f + 1f);
        w.PushEnemyAt(0, mender.X - 1f, mender.Y, 1f);
        Assert.Equal(-1, Only(w, "enemy/mender").Cord);
    }

    [Fact]
    public void Healing_never_passes_the_cap_or_max_hp()
    {
        World w = With("weapon/cattle-prod", ("enemy/mender", 9f, 0f), ("enemy/guard", 7f, 2f));
        EnemyState guard = Only(w, "enemy/guard");
        w.DamageEnemyForTest(guard.Id, guard.MaxHp * 0.3f);
        float before = 0f;
        for (int t = 0; t < 600; t++)
        {
            w.Step(Idle);
            float hp = Only(w, "enemy/guard").Hp;
            if (before > 0f) Assert.True(hp - before <= 20f / 60f + 0.01f);
            Assert.True(hp <= guard.MaxHp + 0.01f);
            before = hp;
        }
        Assert.True(before > guard.MaxHp * 0.85f, "it was healed well past where it started"); // the cord snaps if it wanders off
    }

    [Fact]
    public void Regenerating_elite_heals_only_when_left_alone()
    {
        World w = With("weapon/cattle-prod");
        int id = w.SpawnElite("enemy/guard", "elite-trait/regenerating", 9f, 6f);
        float max = w.Enemies[0].MaxHp;
        w.DamageEnemyForTest(id, max * 0.5f);
        for (int t = 0; t < 80; t++) w.Step(Idle);
        Assert.Equal(max * 0.5f, w.Enemies[0].Hp, 1); // still waiting
        for (int t = 0; t < 60; t++) w.Step(Idle);
        float healed = w.Enemies[0].Hp;
        Assert.True(healed > max * 0.5f + 1f);
        w.DamageEnemyForTest(id, 1f);
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(healed - 1f, w.Enemies[0].Hp, 1); // any damage stops it
    }

    [Fact]
    public void Regenerating_rolls_only_in_the_overgrown_labs()
    {
        static bool Rolls(string run)
        {
            var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cattle-prod"], Run = run, Seed = 5 }).SkipPrep();
            return Enumerable.Range(0, 60).Any(_ => s.World.RollEliteTrait("enemy/brute") == "elite-trait/regenerating");
        }
        Assert.False(Rolls("run/biome-1"));
        Assert.True(Rolls("run/labs"));
    }
}
