using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 3, build step 1 (long-lift.md): the lift, its engines and the Cutters that go for them.</summary>
public class AscendTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>The same content with nothing spawning in the Ascend wave.</summary>
    private static readonly ContentSet Quiet = ContentLoader.Load(TestContent.ContentRoot, null,
        [new ContentPatch { Files = "waves/lift-ascend.json", Path = "spawns.startDelaySeconds", Op = "set", Value = 1000 }]).Content!;

    /// <summary>The Ascend wave with god mode on; quiet, so a test places what it needs.</summary>
    private static World Lift(int players = 1)
    {
        var s = new RunSession(Quiet, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = "wave/lift-ascend", Seed = 3 });
        for (int p = 0; p < players; p++) { s.World.SetGodMode(p, true); s.World.SetPlayerPosition(p, 15f, 10f - p); }
        s.World.Step(Idle);
        return s.World;
    }

    private static void Run(World w, float seconds) { for (int t = 0; t < seconds * 60; t++) w.Step(Idle); }

    private static void Swarm(World w, int n)
    {
        for (int i = 0; i < n; i++) w.SpawnEnemy("enemy/cutter", -10f, -3f + i, -1, 100f);
    }

    [Theory]
    [InlineData(1, 1)] [InlineData(2, 2)] [InlineData(3, 2)] [InlineData(4, 3)]
    public void The_lift_has_an_engine_count_for_every_team(int players, int engines) => Assert.Equal(engines, Lift(players).Guarded.Count);

    [Fact]
    public void An_untouched_lift_reaches_the_top_in_its_climb_time()
    {
        World w = Lift();
        int t = 0;
        for (; t < 60 * 60 && w.Wave!.Value.Status == ObjectiveStatus.Running; t++) w.Step(Idle);
        Assert.InRange(t / 60f, 44f, 46f);
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
    }

    [Fact]
    public void Cutters_walk_past_the_player_and_stop_the_engine()
    {
        World w = Lift();
        w.SetPlayerPosition(0, -14f, 9f); // near their way in, out of the weapon's reach
        Swarm(w, 6);
        Run(w, 4f);
        Assert.True(w.Guarded[0].Hp < w.Guarded[0].MaxHp, "nobody reached it");
        Assert.Matches(@"ENGINE \d+%", w.Wave!.Value.Text); // the engine can be off the screen: the line says what it has left
        Run(w, 8f);
        Assert.False(w.Guarded[0].Running);
        Assert.Contains("ENGINE STOPPED", w.Wave!.Value.Text);
    }

    [Fact]
    public void A_hit_turns_a_Cutter_on_the_player_and_it_goes_back_after_three_seconds()
    {
        World w = Lift();
        int id = w.SpawnEnemy("enemy/cutter", 8f, 0f, -1, 100f);
        w.SetPlayerPosition(0, 9.2f, 0f); // in reach of the Cattle Prod for a moment
        for (int t = 0; t < 120 && w.FindEnemy(id)!.Value.SinceHit > 5; t++) w.Step(Idle);
        Assert.True(w.FindEnemy(id)!.Value.SinceHit <= 5, "never hit");
        w.SetPlayerPosition(0, 15f, 0f);
        float x = w.FindEnemy(id)!.Value.X;
        Run(w, 1.5f);
        Assert.True(w.FindEnemy(id)!.Value.X > x + 2f, "it should chase the player");
        Assert.Equal(w.Guarded[0].MaxHp, w.Guarded[0].Hp);
        w.SetPlayerPosition(0, -17f, 11f); // far off: nothing hits it again
        Run(w, 8f);
        Assert.True(w.Guarded[0].Hp < w.Guarded[0].MaxHp, "it should be back at the engine");
    }

    [Fact]
    public void Standing_by_a_stopped_engine_starts_it_again_and_clears_its_sides()
    {
        World w = Lift();
        Swarm(w, 8);
        for (int t = 0; t < 20 * 60 && w.Guarded[0].Running; t++) w.Step(Idle);
        Assert.False(w.Guarded[0].Running);
        w.SetPlayerPosition(0, 0f, -3f);
        Assert.NotEmpty(w.ObjectiveZones); // the ring that says where to stand
        for (int t = 0; t < 6 * 60 && !w.Guarded[0].Running; t++) { w.SetPlayerPosition(0, 0f, -3f); w.Step(Idle); }
        Assert.True(w.Guarded[0].Running);
        Assert.Equal(0.6f * w.Guarded[0].MaxHp, w.Guarded[0].Hp, 1);
        foreach (EnemyState e in w.Enemies)
            if (!e.Dead) Assert.True(w.Guarded[0].Edge(e.X, e.Y).Distance > 0.8f, "still at it");
        Run(w, 6f);
        Assert.True(w.Guarded[0].Hp >= 0.6f * w.Guarded[0].MaxHp, "nothing hurts it for 8 s");
    }

    [Fact]
    public void Left_alone_the_lift_still_arrives()
    {
        World w = Lift();
        Swarm(w, 12);
        int t = 0;
        for (; t < 110 * 60 && w.Wave!.Value.Status == ObjectiveStatus.Running; t++) w.Step(Idle);
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status); // the emergency power
        Assert.InRange(t / 60f, 60f, 80f);
    }

    [Fact]
    public void Enemies_board_from_one_side_at_a_time_never_the_same_twice()
    {
        World w = Lift();
        var sides = new List<int>();
        for (int t = 0; t < 44 * 60; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Cue && e.Flags == w.Content.CueIndex(EngineCues.LandingPassed)) sides.Add((int)e.Amount);
        }
        Assert.InRange(sides.Count, 3, 5);
        for (int i = 1; i < sides.Count; i++) Assert.NotEqual(sides[i - 1], sides[i]);
    }

    [Fact]
    public void Without_an_engine_a_Cutter_chases()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Arena = "arena/lift-deck", Seed = 2 });
        w.SetGodMode(0, true);
        w.SetPlayerPosition(0, 12f, 0f);
        int id = w.SpawnEnemy("enemy/cutter", -12f, 0f, -1, 500f);
        Run(w, 3f);
        Assert.True(w.FindEnemy(id)!.Value.X > -6f);
    }

    // ---- build step 2: teams, the Boarder, the Hook Drone

    [Theory]
    [InlineData(1, 1)] [InlineData(2, 2)] [InlineData(3, 2)] [InlineData(4, 2)]
    public void Teams_get_two_sides_at_once_so_they_have_to_split(int players, int sides)
    {
        World w = Lift(players);
        Assert.Equal(sides * 3, w.CalledSpawns.Count); // three points a side
    }

    /// <summary>Drones that nobody reaches, hooked: how far the lift gets in ten seconds next to one with none.</summary>
    private static float Climb(int drones, int players = 1)
    {
        World w = Lift(players);
        for (int i = 0; i < drones; i++) w.SpawnEnemy("enemy/hook-drone", -9f + i * 3f, 11f, -1, 1000f);
        for (int p = 0; p < players; p++) w.SetPlayerPosition(p, 0f, -10f);
        Run(w, 6f);
        float before = w.Wave!.Value.Progress;
        Run(w, 10f);
        return w.Wave!.Value.Progress - before;
    }

    [Fact]
    public void Hook_drones_slow_the_lift_but_never_below_half()
    {
        float free = Climb(0);
        Assert.InRange(Climb(1) / free, 0.84f, 0.86f);
        Assert.InRange(Climb(2) / free, 0.69f, 0.71f);
        Assert.InRange(Climb(6) / free, 0.49f, 0.51f);
        Assert.InRange(Climb(1, 4) / free, 0.84f, 0.86f); // the same at every player count
    }

    [Fact]
    public void A_hook_drone_stays_at_its_rail_and_a_push_tears_its_cable_off_for_three_seconds()
    {
        World w = Lift();
        int id = w.SpawnEnemy("enemy/hook-drone", 0f, 11f, -1, 1000f);
        w.SetPlayerPosition(0, 0f, -10f);
        Run(w, 6f);
        EnemyState d = w.FindEnemy(id)!.Value;
        Assert.InRange(d.Y, 10f, 11f);
        Assert.InRange(MathF.Abs(d.X), 0f, 11f); // the corners are cut off
        Assert.True(d.Hooked && d.Drag > 0f);
        Assert.Contains("SLOWED 15%", w.Wave!.Value.Text);
        int i = w.Enemies.ToArray().ToList().FindIndex(e => e.Id == id);
        w.PushEnemyAt(i, d.X, d.Y + 1f, 1f);
        w.Step(Idle);
        Assert.False(w.FindEnemy(id)!.Value.Hooked);
        Assert.Equal(0f, w.ObjectiveDrag);
        Run(w, 3f);
        Assert.Equal(0f, w.ObjectiveDrag);
        Run(w, 2.5f);
        Assert.True(w.ObjectiveDrag > 0f, "it hooks on again");
    }

    [Fact]
    public void A_boarder_leaps_over_the_engine_and_lands_where_the_player_stood()
    {
        World w = Lift();
        int id = w.SpawnEnemy("enemy/boarder", 0f, 4.4f, -1, 1000f);
        w.SetPlayerPosition(0, 0f, -4.4f);
        bool leapt = false;
        for (int t = 0; t < 120 && !leapt; t++) { w.Step(Idle); w.SetPlayerPosition(0, 0f, -4.4f); leapt = w.Telegraphs.Length > 0; }
        Assert.True(leapt, "it never leapt");
        for (int t = 0; t < 72; t++) { w.Step(Idle); w.SetPlayerPosition(0, 0f, -4.4f); }
        EnemyState b = w.FindEnemy(id)!.Value;
        Assert.InRange(b.Y, -6.5f, -3f); // across the engine, on the player's side (it may be nudged off the player)
        Assert.Equal(w.Guarded[0].MaxHp, w.Guarded[0].Hp); // it never hurts an engine
    }

    [Fact]
    public void A_push_in_the_air_knocks_a_boarder_down_and_nothing_lands()
    {
        World w = Lift();
        int id = w.SpawnEnemy("enemy/boarder", -10f, -8f, -1, 1000f);
        w.SetPlayerPosition(0, -4f, -8f);
        for (int t = 0; t < 120 && w.Telegraphs.Length == 0; t++) { w.Step(Idle); w.SetPlayerPosition(0, -4f, -8f); }
        Run(w, 55f / 60f); // in the air
        Assert.Equal(1, w.Telegraphs.Length);
        int i = w.Enemies.ToArray().ToList().FindIndex(e => e.Id == id);
        w.PushEnemyAt(i, w.FindEnemy(id)!.Value.X + 1f, -8f, 1f);
        Assert.Equal(0, w.Telegraphs.Length);
    }

    [Theory]
    [InlineData("wave/lift-ascend", 1)] [InlineData("wave/lift-ascend", 2)] [InlineData("wave/lift-ascend", 3)] [InlineData("wave/lift-ascend", 4)]
    [InlineData("wave/lift-ascend-c1", 1)] [InlineData("wave/lift-ascend-c1", 2)] [InlineData("wave/lift-ascend-c1", 3)] [InlineData("wave/lift-ascend-c1", 4)]
    public void Every_team_size_reaches_the_top_whatever_happens(string wave, int players)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = wave, Seed = 11 });
        World w = s.World;
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int t = 0;
        for (; t < 120 * 60 && w.Wave!.Value.Status == ObjectiveStatus.Running; t++)
        {
            Bots.BotInput.Fill(w, commands, profile: Bots.BotProfile.HumanNormal);
            s.Step(commands);
            foreach (EnemyState e in w.Enemies)
                if (!e.Dead) Assert.True(w.Arena.InBounds(e.X, e.Y, 0f), $"{w.Content.EnemyList[e.Def].Id} left the deck");
        }
        Assert.Equal(ObjectiveStatus.Success, w.Wave!.Value.Status);
        Assert.InRange(t / 60f, 44f, 111f); // the worst climb the spec allows is 110 s
    }
}
