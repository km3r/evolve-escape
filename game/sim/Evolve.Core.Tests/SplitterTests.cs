using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>The Splitter and <c>behaviour/split-on-death</c> (docs/design/content/enemies/splitter.md).</summary>
public class SplitterTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private const string Big = "enemy/splitter", Small = "enemy/splitling";

    private static World Purge(int players = 1)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = "wave/labs-purge", Arena = "arena/culture-floor", Seed = 4 });
        for (int p = 0; p < players; p++) { w.SetGodMode(p, true); w.SetPlayerPosition(p, 16f, 0f); }
        return w;
    }

    private static List<EnemyState> All(World w, string id) => [.. w.Enemies.ToArray().Where(e => w.Content.EnemyList[e.Def].Id == id && !e.Dead)];
    private static int MarkersOf(World w, string id) => w.SpawnMarkers.ToArray().Count(m => w.Content.EnemyList[m.Enemy].Id == id);
    /// <summary>Steps the world and takes everything else off the floor.</summary>
    private static void Step(World w, int ticks = 1)
    {
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            foreach (EnemyState e in w.Enemies.ToArray()) if (w.Content.EnemyList[e.Def].Id is not (Big or Small)) w.KillEnemy(e.Id);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void It_dies_into_three_splitlings_on_a_ring_after_a_marker(int players)
    {
        float hp = TestContent.Base.Wave("wave/labs-purge").Def.Spawns.Budget!.EnemyHpMultiplier[players - 1];
        World w = Purge(players);
        int id = w.SpawnEnemy(Big, -2f, 0f);
        w.KillEnemy(id);
        w.Step(Idle);
        Assert.Equal(3, MarkersOf(w, Small));
        for (int t = 0; t < 10; t++) { w.Step(Idle); Assert.Empty(All(w, Small)); } // the marker: nothing to hurt or be hurt by
        Step(w, 4);
        List<EnemyState> kids = All(w, Small);
        Assert.Equal(3, kids.Count);
        foreach (EnemyState k in kids)
        {
            Assert.InRange(MathF.Sqrt((k.X + 2f) * (k.X + 2f) + k.Y * k.Y), 0.9f, 1.5f);
            Assert.Equal(9f * hp, k.MaxHp, 2); // the wave's HP for this many players
            Assert.True(k.Elite < 0);
        }
    }

    [Fact]
    public void Splitlings_pay_nothing_and_never_split()
    {
        World w = Purge();
        w.KillEnemy(w.SpawnEnemy(Big, -2f, 0f));
        Step(w, 16);
        List<EnemyState> kids = All(w, Small);
        Assert.Equal(3, kids.Count);
        foreach (EnemyState e in w.Enemies.ToArray()) if (!kids.Any(k => k.Id == e.Id)) w.KillEnemy(e.Id);
        w.Step(Idle);
        int pickups = w.Pickups.Length, heals = w.HealPickups.Length;
        float xp = w.Xp(0);
        int level = w.Level(0);
        foreach (EnemyState k in kids) w.KillEnemy(k.Id);
        w.Step(Idle);
        Assert.Equal((pickups, heals, xp, level), (w.Pickups.Length, w.HealPickups.Length, w.Xp(0), w.Level(0)));
        Assert.Equal(0, MarkersOf(w, Small));
    }

    [Fact]
    public void Only_the_splitter_itself_is_quota()
    {
        int Kills(string enemy)
        {
            World w = Purge();
            for (int i = 0; i < 4; i++) w.SpawnEnemy(enemy, -10f + i, 4.5f); // dies in the west channel, inside the tick
            int before = w.Wave!.Value.Kills;
            for (int t = 0; t < 50; t++) w.Step(Idle);
            Assert.Empty(All(w, enemy));
            return w.Wave!.Value.Kills - before;
        }
        Assert.Equal(0, Kills(Small));
        Assert.True(TestContent.Base.Enemy(Big).CountsForQuota);
    }

    [Fact]
    public void Acid_kills_split_too()
    {
        World w = Purge();
        w.SpawnEnemy(Big, -8.5f, 4.5f);
        w.SetPlayerPosition(0, -4f, 4.5f); // holds it in the channel
        bool split = false;
        for (int t = 0; t < 900 && !split; t++)
        {
            w.Step(Idle);
            split = MarkersOf(w, Small) == 3;
        }
        Assert.True(split);
        Assert.Equal(1, w.Wave!.Value.Kills); // one kill for the quota
    }

    [Fact]
    public void An_explosive_elite_bursts_before_its_children_appear()
    {
        World w = Purge();
        w.SetPlayerPosition(0, 4f, 0f);
        Step(w, 5);
        int id = w.SpawnElite(Big, "elite-trait/explosive", 0f, 0f);
        w.KillEnemy(id);
        w.Step(Idle);
        TelegraphState ring = Assert.Single(w.Telegraphs.ToArray(), t => t.EnemyId < 0);
        foreach (SpawnMarker m in w.SpawnMarkers) if (w.Content.EnemyList[m.Enemy].Id == Small) Assert.True(m.SpawnTick > ring.ImpactTick);
        Assert.Equal(3, MarkersOf(w, Small));
    }

    [Fact]
    public void Children_never_appear_over_a_hole()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cattle-prod"], Wave = "wave/labs-hold", Arena = "arena/sublevel", Seed = 4 });
        w.SetGodMode(0, true);
        w.SetPlayerPosition(0, 18f, 8f);
        while (w.Wave!.Value.ElapsedTicks < 500) Step(w);
        w.KillEnemy(w.SpawnEnemy(Big, 4.2f, -5f)); // beside the first hole
        w.KillEnemy(w.SpawnEnemy(Big, 7f, -1.2f));
        Step(w);
        Assert.True(MarkersOf(w, Small) >= 6);
        foreach (SpawnMarker m in w.SpawnMarkers) Assert.False(w.OverPit(m.X, m.Y));
        for (int t = 0; t < 20; t++) { Step(w); foreach (EnemyState k in All(w, Small)) Assert.False(w.OverPit(k.X, k.Y)); }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_full_house_splitting_at_once_stays_bounded(int players)
    {
        World w = Purge(players);
        int cap = w.Content.Enemy(Big).MaxAlive[players - 1];
        for (int i = 0; i < cap; i++) w.SpawnEnemy(Big, -15f + i * 1.6f, -1f);
        foreach (EnemyState e in w.Enemies.ToArray()) w.KillEnemy(e.Id);
        Step(w, 16);
        Assert.InRange(All(w, Small).Count, cap * 3, cap * 3);
        Assert.Equal(0, w.EffectQueue.DroppedByCap);
    }
}
