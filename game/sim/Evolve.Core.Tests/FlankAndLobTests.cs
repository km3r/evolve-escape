using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Spitter, Slammer and Stalker: the enemies that don't walk straight at a player (playtest 2026-12-22, H4).</summary>
public class FlankAndLobTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World With(params (string Enemy, float X, float Y)[] enemies)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cattle-prod"], Arena = "arena/cellblock-a", Seed = 3 });
        w.SetPlayerPosition(0, 0f, 0f);
        foreach ((string id, float x, float y) in enemies) w.SpawnEnemy(id, x, y);
        return w;
    }

    private static PlayerCommand[] Command(float moveX = 0f, float moveY = 0f, float aimX = 0f) =>
        [new PlayerCommand { MoveX = moveX, MoveY = moveY, AimX = aimX }, default, default, default];

    private static void KillAll(World w) { foreach (EnemyState e in w.Enemies.ToArray()) w.KillEnemy(e.Id); }

    [Fact]
    public void Spitter_lob_shows_where_it_lands_then_leaves_a_pool()
    {
        World w = With(("enemy/spitter", 7f, 0f));
        w.SetGodMode(0, true);
        bool shown = false;
        for (int t = 0; t < 240 && w.Zones.Length == 0; t++)
        {
            w.Step(Idle);
            foreach (TelegraphState x in w.Telegraphs)
                if (x.EnemyId < 0)
                {
                    shown = true;
                    Assert.True(x.AirTicks >= 24, "the landing circle shows for the whole flight");
                    Assert.True(x.Contains(0f, 0f, 0.4f));
                }
        }
        Assert.True(shown);
        ZoneState pool = w.Zones[0];
        Assert.True(pool.Hostile && !pool.HurtsEnemies && pool.Contains(0f, 0f, 0f));
    }

    [Fact]
    public void Spitter_lob_still_lands_after_the_spitter_dies()
    {
        World w = With(("enemy/spitter", 7f, 0f));
        w.SetGodMode(0, true);
        for (int t = 0; t < 240; t++)
        {
            w.Step(Idle);
            if (w.Telegraphs.ToArray().Any(x => x.EnemyId < 0)) break;
        }
        KillAll(w);
        for (int t = 0; t < 90 && w.Zones.Length == 0; t++) w.Step(Idle);
        Assert.Equal(1, w.Zones.Length);
    }

    [Fact]
    public void Overlapping_pools_hurt_once()
    {
        float Lost(int pools)
        {
            World w = With();
            for (int i = 0; i < pools; i++) w.AddEnemyPool(0.2f * i, 0f, 1.5f, 300, 3f);
            float hp = w.Hp(0);
            for (int t = 0; t < 60; t++) w.Step(Idle);
            return hp - w.Hp(0);
        }
        Assert.True(Lost(1) > 0f);
        Assert.Equal(Lost(1), Lost(3), 3);
    }

    [Fact]
    public void Slammer_lands_where_you_stood_so_walking_away_is_enough()
    {
        World stand = With(("enemy/slammer", 6f, 0f)), walk = With(("enemy/slammer", 6f, 0f));
        float full = stand.Hp(0);
        int slams = 0;
        for (int t = 0; t < 70; t++)
        {
            stand.Step(Idle);
            bool leaping = walk.Telegraphs.ToArray().Any(x => x.Shape == TelegraphShape.Circle);
            walk.Step(Command(moveX: leaping ? -1f : 0f));
            if (leaping) slams++;
        }
        Assert.True(slams > 0);
        Assert.True(stand.Hp(0) < full, "standing still is punished");
        Assert.Equal(full, walk.Hp(0));
        Assert.True(MathF.Abs(stand.Enemies[0].X) < 1.5f, "it landed on the spot"); // knocked the player off it
    }

    [Fact]
    public void Slammer_knocked_out_of_its_leap_does_not_slam()
    {
        World w = With(("enemy/slammer", 6f, 0f));
        for (int t = 0; t < 60 && w.Telegraphs.Length == 0; t++) w.Step(Idle);
        for (int t = 0; t < 30; t++) w.Step(Idle); // in the air
        EnemyState e = w.Enemies[0];
        float full = w.Hp(0);
        w.PushEnemyAt(0, e.X - 1f, e.Y, 1.2f); // a nudge under 1.1 u isn't enough (Q-233)
        for (int t = 0; t < 25; t++) w.Step(Idle);
        Assert.Equal(full, w.Hp(0));
    }

    [Fact]
    public void Stalker_circles_out_of_your_aim_before_it_rushes()
    {
        World w = With(("enemy/stalker", 9f, 0f));
        w.SetGodMode(0, true);
        for (int t = 0; t < 400; t++)
        {
            w.Step(Command(aimX: 1f)); // aiming straight at where it comes from; the prod is automatic and out of reach
            if (w.Telegraphs.Length == 0) continue;
            EnemyState e = w.Enemies[0];
            float angle = MathF.Abs(MathF.Atan2(e.Y, e.X)) * 180f / MathF.PI;
            Assert.True(angle >= 95f, $"rushed from {angle:0} degrees");
            return;
        }
        Assert.Fail("it never rushed");
    }

    [Fact]
    public void Stalker_you_keep_facing_rushes_in_the_end()
    {
        World w = With(("enemy/stalker", 6f, 0f));
        w.SetGodMode(0, true);
        for (int t = 0; t < 500; t++)
        {
            EnemyState e = w.Enemies[0];
            w.Step([new PlayerCommand { AimX = e.X, AimY = e.Y }, default, default, default]);
            if (w.Telegraphs.Length > 0) return;
        }
        Assert.Fail("staring it down stalls the wave");
    }

    [Fact]
    public void Every_wave_has_enemies_that_do_not_chase()
    {
        string[] straight = ["enemy/crawler", "enemy/lunger", "enemy/bloater", "enemy/brute"];
        foreach (WaveDef wave in TestContent.Base.WaveList.Select(x => x.Def).Where(x => x.Id.StartsWith("wave/cellblock") || x.Id.StartsWith("wave/checkpoint") || x.Id.StartsWith("wave/freight")))
        {
            float all = wave.Spawns.PoolWeights.Sum(), chase = wave.Spawns.Pool.Select((e, i) => straight.Contains(e) ? wave.Spawns.PoolWeights[i] : 0f).Sum();
            Assert.True(chase / all <= 0.7f, $"{wave.Id}: {chase / all:P0}");
        }
    }
}
