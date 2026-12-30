using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 3, build step 3 (long-lift.md "Hazards"): the open edge and the passing girder.</summary>
public class OpenEdgeTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World In(string arena, int players = 1)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/railgun", players)], Arena = arena, Seed = 4 });
        for (int p = 0; p < players; p++) { w.SetGodMode(p, true); w.SetPlayerPosition(p, 0f, -4f - p); }
        return w;
    }

    private static int IndexOf(World w, int id) => w.Enemies.ToArray().ToList().FindIndex(e => e.Id == id);

    /// <summary>Push an enemy standing at (x, y) away from the middle; true if it is gone.</summary>
    private static bool Over(World w, string enemy, float x, float y, float push, string? trait = null)
    {
        int id = trait == null ? w.SpawnEnemy(enemy, x, y) : w.SpawnElite(enemy, trait, x, y);
        float len = MathF.Sqrt(x * x + y * y);
        w.PushEnemyAt(IndexOf(w, id), x - x / len, y - y / len, push);
        return w.FindEnemy(id) == null;
    }

    [Theory]
    [InlineData("arena/lift-deck", 0f, 11f, true)] [InlineData("arena/lift-deck", 17f, 0f, true)]
    [InlineData("arena/lift-deck", 0f, -11f, true)] [InlineData("arena/lift-deck", -17f, 0f, true)]
    [InlineData("arena/lift-deck", 12.2f, 7.2f, true)] // the cut corner is open too
    [InlineData("arena/loading-dock", 0f, 12f, true)] // only its shaft side is open
    [InlineData("arena/loading-dock", 0f, -12f, false)] [InlineData("arena/loading-dock", 19.5f, 0f, false)]
    [InlineData("arena/cellblock-a", 0f, 11f, false)]
    public void Pushed_past_an_open_edge_is_gone(string arena, float x, float y, bool over) => Assert.Equal(over, Over(In(arena), "enemy/crawler", x, y, 2f));

    [Fact]
    public void It_pays_in_full_and_its_coins_land_on_the_deck()
    {
        World w = In("arena/lift-deck");
        w.Step(Idle);
        float xp = w.XpEarned(0);
        int id = w.SpawnEnemy("enemy/brute", 0f, 11f);
        w.PushEnemyAt(IndexOf(w, id), 0f, 10f, 2f);
        Assert.Null(w.FindEnemy(id));
        Assert.Contains(w.Events, e => e.Type == SimEventType.Kill && e.EntityId == id);
        Assert.Contains(w.Events, e => e.Type == SimEventType.Cue && e.Flags == w.Content.CueIndex(EngineCues.PushedOver) && e.EntityId == id);
        Assert.True(w.XpEarned(0) > xp);
        PickupState coin = Assert.Single(w.Pickups.ToArray());
        Assert.True(w.Arena.InBounds(coin.X, coin.Y, 0.9f));
    }

    [Fact]
    public void The_player_who_pushed_gets_the_kill()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/railgun", "weapon/riot-shield"], Arena = "arena/lift-deck", Seed = 4 });
        w.SetGodMode(0, true);
        w.SetGodMode(1, true);
        w.SetPlayerPosition(1, 0f, 9.6f);
        int id = w.SpawnEnemy("enemy/brute", 0f, 11f, -1, 1000f);
        bool byTwo = false;
        for (int t = 0; t < 240 && w.FindEnemy(id) != null; t++)
        {
            w.SetPlayerPosition(1, 0f, 9.6f);
            w.Step(Idle);
            foreach (SimEvent e in w.Events) byTwo |= e.Type == SimEventType.Kill && e.EntityId == id && e.Owner == 1;
        }
        Assert.True(byTwo);
    }

    [Fact]
    public void Elites_need_twice_the_push_and_immovable_ones_never_go()
    {
        World w = In("arena/lift-deck");
        Assert.False(Over(w, "enemy/crawler", 0f, 10.4f, 1.6f, "elite-trait/armored"));
        Assert.True(Over(w, "enemy/crawler", 0f, 10.4f, 3.2f, "elite-trait/armored"));
        Assert.False(Over(w, "enemy/sentry", 0f, 10.8f, 5f));
    }

    [Fact]
    public void What_it_does_when_it_dies_happens_in_the_shaft()
    {
        World w = In("arena/lift-deck");
        Assert.True(Over(w, "enemy/splitter", 0f, 11f, 2f));
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.DoesNotContain(w.Enemies.ToArray(), e => w.Content.EnemyList[e.Def].Id == "enemy/splitling");
    }

    [Fact]
    public void A_crowd_never_pushes_its_own_over_and_players_are_always_stopped()
    {
        World w = In("arena/lift-deck");
        w.SetPlayerPosition(0, 0f, 11.4f);
        for (int i = 0; i < 40; i++) w.SpawnEnemy("enemy/crawler", -4f + i % 9, 8f + i / 9 * 0.8f, -1, 1000f);
        var north = new PlayerCommand[SimConstants.MaxPlayers];
        north[0] = new PlayerCommand(0f, 1f, 0f, 0f, 0u);
        for (int t = 0; t < 300; t++) w.Step(north);
        Assert.Equal(40, w.Enemies.Length);
        Assert.True(w.Arena.InBounds(w.Position(0).X, w.Position(0).Y, 0.3f));
    }

    [Fact]
    public void A_hunts_target_is_pushed_but_never_over()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Wave = "wave/labs-hunt", Arena = "arena/lift-deck", Seed = 3 });
        World w = s.World;
        w.SetGodMode(0, true);
        for (int t = 0; t < 60 * 20 && w.MarkedTargets.Count == 0; t++) w.Step(Idle);
        int id = w.MarkedTargets[0];
        EnemyState e = w.FindEnemy(id)!.Value;
        for (int k = 0; k < 12; k++) w.PushEnemyAt(IndexOf(w, id), e.X, -20f, 4f); // north, far past the rail
        Assert.NotNull(w.FindEnemy(id));
        Assert.True(w.FindEnemy(id)!.Value.Y > 10f, "it does move");
    }

    // ---- the girder

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void The_girder_warns_then_hits_everyone_on_its_strip_once(int players)
    {
        ContentSet quiet = ContentLoader.Load(TestContent.ContentRoot, null, [new ContentPatch { Files = "waves/lift-ascend.json", Path = "spawns.startDelaySeconds", Op = "set", Value = 1000 }]).Content!;
        var s = new RunSession(quiet, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = "wave/lift-ascend", Seed = 3 });
        World w = s.World;
        w.Step(Idle);
        int id = -1;
        var hits = new int[players];
        int warned = 0;
        for (int t = 1; t < 660; t++)
        {
            if (t == 560) id = w.SpawnEnemy("enemy/sentry", -5.75f, 8f, -1, 10f); // it doesn't walk off
            for (int p = 0; p < players; p++) w.SetPlayerPosition(p, -5.75f, -8f + p);
            w.Step(Idle);
            if (w.Telegraphs.Length > 0 && w.Tick < 600) warned++;
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.PlayerHurt) hits[e.Owner]++;
        }
        Assert.InRange(warned, 85, 91);
        Assert.All(hits, h => Assert.Equal(1, h));
        Assert.All(Enumerable.Range(0, players), p => Assert.InRange(w.MaxHp(p) - w.Hp(p), 10f, 15.1f)); // 15 before armor and regen
        EnemyState hurt = w.FindEnemy(id)!.Value;
        Assert.Equal(82.5f, hurt.MaxHp - hurt.Hp, 1);
    }

    [Theory]
    [InlineData("engines-solo")] [InlineData("engines-team")] [InlineData("engines-four")]
    public void The_girders_never_touch_an_engine(string layout)
    {
        ArenaDef deck = TestContent.Base.Arena("arena/lift-deck");
        foreach (ArenaFeatureDef f in deck.Features)
            foreach (float[] e in deck.Layouts[layout].Points)
                Assert.True(f.Rect![2] <= e[0] - 3.5f || f.Rect[0] >= e[0] + 3.5f, $"{layout} at {e[0]}");
    }
}
