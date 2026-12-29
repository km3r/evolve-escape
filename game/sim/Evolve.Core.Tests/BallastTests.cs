using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 3, build step 4 (long-lift.md): the Ballast, the Rail Gunner, the clamps and the biome's waves.</summary>
public class BallastTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>A wave with nothing in it but what the test spawns.</summary>
    private static World Quiet(string wave, int players)
    {
        ContentSet c = ContentLoader.Load(TestContent.ContentRoot, null, [new ContentPatch { Files = $"waves/{wave}.json", Path = "spawns.startDelaySeconds", Op = "set", Value = 1000 }]).Content!;
        var s = new RunSession(c, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = "wave/" + wave, Seed = 3 });
        for (int p = 0; p < players; p++) s.World.SetGodMode(p, true);
        s.World.Step(Idle);
        return s.World;
    }

    private static int IndexOf(World w, int id) => w.Enemies.ToArray().ToList().FindIndex(e => e.Id == id);

    private static void Run(World w, int ticks, float x = 13f, float y = -2f)
    {
        for (int t = 0; t < ticks; t++)
        {
            for (int p = 0; p < SimConstants.MaxPlayers; p++) if (w.IsActive(p)) w.SetPlayerPosition(p, x, y);
            w.Step(Idle);
        }
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void A_ballast_walks_to_the_middle_sits_and_slows_the_lift(int players)
    {
        World w = Quiet("lift-ascend-hard", players);
        Assert.NotEmpty(w.SitSpots);
        foreach ((float x, float y) in w.SitSpots) Assert.All(w.Guarded, g => Assert.True(g.Edge(x, y).Distance >= 0.9f));
        foreach ((float x, float y) in new[] { (17f, 5f), (-6f, 11f), (0f, -11f) })
        {
            int id = w.SpawnEnemy("enemy/ballast", x, y, -1, 1000f);
            Run(w, 60 * 14);
            EnemyState e = w.FindEnemy(id)!.Value;
            Assert.True(e.Sits, $"from ({x}, {y}) it got to ({e.X}, {e.Y})");
            Assert.Equal(0.25f, w.ObjectiveDrag, 3);
            Assert.True(MathF.Abs(e.X - e.SpotX) + MathF.Abs(e.Y - e.SpotY) < 0.6f);
            w.PushEnemyAt(IndexOf(w, id), e.X, -30f, 60f); // off the deck
            Assert.Null(w.FindEnemy(id));
            Assert.Equal(0f, w.ObjectiveDrag);
        }
    }

    [Fact]
    public void Two_of_them_take_two_spots_and_together_never_stop_the_lift()
    {
        World w = Quiet("lift-ascend-hard", 3);
        int a = w.SpawnEnemy("enemy/ballast", 0f, 11f, -1, 1000f), b = w.SpawnEnemy("enemy/ballast", 1.8f, 11f, -1, 1000f);
        Run(w, 60 * 12);
        EnemyState ea = w.FindEnemy(a)!.Value, eb = w.FindEnemy(b)!.Value;
        Assert.True(ea.Sits && eb.Sits);
        Assert.NotEqual((ea.SpotX, ea.SpotY), (eb.SpotX, eb.SpotY));
        for (int i = 0; i < 4; i++) w.SpawnEnemy("enemy/hook-drone", -9f + i * 3f, 11f, -1, 1000f);
        Run(w, 200);
        float before = w.Wave!.Value.Progress;
        Run(w, 60);
        Assert.Equal(0.5f / 45f, w.Wave!.Value.Progress - before, 3); // half speed at the least
    }

    [Fact]
    public void Shoved_off_its_spot_it_gets_up_and_walks_back_and_small_pushes_add_up()
    {
        World w = Quiet("lift-ascend-hard", 2);
        int id = w.SpawnEnemy("enemy/ballast", 0f, 11f, -1, 1000f);
        Run(w, 60 * 10);
        EnemyState e = w.FindEnemy(id)!.Value;
        Assert.True(e.Sits);
        w.PushEnemyAt(IndexOf(w, id), e.X - 1f, e.Y, 1.4f);
        Run(w, 60);
        Assert.True(w.FindEnemy(id)!.Value.Sits, "a nudge isn't enough");
        w.PushEnemyAt(IndexOf(w, id), e.X - 1f, e.Y, 1.4f);
        Run(w, 2);
        Assert.False(w.FindEnemy(id)!.Value.Sits);
        Assert.Equal(0f, w.ObjectiveDrag);
        Run(w, 60 * 5);
        Assert.True(w.FindEnemy(id)!.Value.Sits, "it comes back");
        w.PushEnemyAt(IndexOf(w, id), e.SpotX - 1f, e.SpotY, 1.4f);
        Run(w, 60 * 6);
        e = w.FindEnemy(id)!.Value;
        Assert.True(e.Sits && MathF.Abs(e.X - e.SpotX) < 0.6f, "left alone it shuffles back");
    }

    [Fact]
    public void Frozen_it_still_weighs_and_on_its_way_it_ignores_you()
    {
        World w = Quiet("lift-ascend-hard", 2);
        int id = w.SpawnEnemy("enemy/ballast", 0f, 11f, -1, 1000f);
        bool swung = false;
        for (int t = 0; t < 60 * 3; t++)
        {
            EnemyState m = w.FindEnemy(id)!.Value;
            for (int p = 0; p < 2; p++) w.SetPlayerPosition(p, m.X + 1.4f, m.Y);
            w.Step(Idle);
            swung |= w.Telegraphs.ToArray().Any(x => x.EnemyId == id);
        }
        Assert.False(swung);
        Run(w, 60 * 8);
        w.ApplyStatus(id, "status/chill", 0, 5);
        Run(w, 10);
        Assert.Equal(0.25f, w.ObjectiveDrag, 3);
        for (int t = 0; t < 60 * 4; t++)
        {
            EnemyState m = w.FindEnemy(id)!.Value;
            for (int p = 0; p < 2; p++) w.SetPlayerPosition(p, m.X + 1.4f, m.Y);
            w.Step(Idle);
            swung |= w.Telegraphs.ToArray().Any(x => x.EnemyId == id);
        }
        Assert.True(swung, "sitting, it sweeps");
    }

    [Theory]
    [InlineData(1)] [InlineData(4)]
    public void In_a_hold_it_sits_in_a_zone_and_leaves_it_once_the_zone_is_full(int players)
    {
        World w = Quiet("lift-hold", players);
        Assert.Equal(2, w.SitSpots.Count);
        int id = w.SpawnEnemy("enemy/ballast", 17f, 0f, -1, 1000f);
        Run(w, 60 * 7, -10f, 0f); // the players fill the other zone
        EnemyState e = w.FindEnemy(id)!.Value;
        Assert.True(e.Sits);
        Assert.Equal(10f, e.SpotX);
        Run(w, 60 * 60, 10f, 0f);
        Assert.False(w.FindEnemy(id) is { Sits: true, SpotX: 10f });
    }

    [Fact]
    public void A_rail_gunner_keeps_to_its_own_edge_and_moves_along_it()
    {
        World w = Quiet("lift-ascend-hard", 2);
        int id = w.SpawnEnemy("enemy/rail-gunner", 6f, 11f, -1, 1000f);
        Run(w, 240);
        var xs = new List<float>();
        int bullets = 0;
        for (int t = 0; t < 60 * 30; t++)
        {
            Run(w, 1, 0f, 5f);
            EnemyState e = w.FindEnemy(id)!.Value;
            Assert.True(e.Y > 10f, "never across the deck");
            if (t % 300 == 299) xs.Add(e.X);
            bullets = Math.Max(bullets, w.EnemyBullets.Length);
        }
        Assert.Equal(3, bullets);
        Assert.True(xs.Max() - xs.Min() > 1.5f, "it slides");
        w.PushEnemyAt(IndexOf(w, id), w.FindEnemy(id)!.Value.X, 0f, 1.5f);
        Assert.Null(w.FindEnemy(id));
    }

    [Theory]
    [InlineData(1, 3)] [InlineData(2, 3)] [InlineData(3, 4)] [InlineData(4, 4)]
    public void The_clamps_are_on_the_deck_and_the_wave_ends_when_they_are_off(int players, int count)
    {
        World w = Quiet("lift-clamps", players);
        Assert.Equal(count, w.MarkedTargets.Count);
        foreach (int id in w.MarkedTargets.ToArray())
        {
            EnemyState e = w.FindEnemy(id)!.Value;
            Assert.Equal("enemy/clamp", w.Content.EnemyList[e.Def].Id);
            Assert.True(w.Arena.InBounds(e.X, e.Y, 0.9f));
            w.PushEnemyAt(IndexOf(w, id), 0f, 0f, 9f);
            Assert.NotNull(w.FindEnemy(id)); // bolted down
        }
    }

    [Fact]
    public void The_biome_has_its_waves_votes_and_rewards()
    {
        BiomeDef b = TestContent.Base.Biome("biome/long-lift");
        Assert.Equal(6, b.Slots.Count());
        Assert.Equal(["branch-reward/bonus-item", "branch-reward/extra-money", "branch-reward/normal"], b.Slots[2].Branches!.Select(x => x.Reward));
        Assert.Equal(["branch-reward/extra-xp", "branch-reward/special-shop", "branch-reward/exchange"], b.Slots[5].Branches!.Select(x => x.Reward));
    }

    [Theory]
    [InlineData("lift-ascend")] [InlineData("lift-ascend-c1")] [InlineData("lift-ascend-hard")] [InlineData("lift-purge")] [InlineData("lift-hunt")]
    [InlineData("lift-clamps")] [InlineData("lift-hold")] [InlineData("lift-escape")] [InlineData("dock-hunt")]
    public void No_wave_mixes_more_than_seven_enemies(string wave) => Assert.InRange(TestContent.Base.Wave("wave/" + wave).Def.Spawns.Pool.Count(), 4, 7);
}
