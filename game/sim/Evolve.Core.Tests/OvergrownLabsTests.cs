using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 2, Overgrown Labs (docs/design/content/biomes/overgrown-labs.md): the two-biome run and the acid floor.</summary>
public class OvergrownLabsTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static void KillAll(World w) { foreach (EnemyState e in w.Enemies.ToArray()) w.KillEnemy(e.Id); }

    private static World Purge()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cattle-prod"], Run = "run/labs", Seed = 5 }).SkipPrep();
        Assert.True(s.Console("wave win").Ok);
        s.Act(new BreakCommand(0, "action/ready"));
        for (int t = 0; t < 200 && s.World.InBreak; t++) s.Step(Idle);
        Assert.Equal("wave/labs-purge", s.World.Wave!.Value.Id);
        return s.World;
    }

    [Fact]
    public void Two_biomes_play_one_after_the_other()
    {
        var c = TestContent.Base;
        int first = c.Biome("biome/containment").Slots.Length;
        Assert.Equal(first + c.Biome("biome/overgrown-labs").Slots.Length, c.RunSlotCount("run/two-biomes"));
    }

    [Fact]
    public void The_second_vote_offers_the_escape_the_hardened_nest_and_the_hunt()
    {
        var choice = TestContent.Base.Biome("biome/overgrown-labs").Slots.Where(x => x.Branches is { Length: > 0 }).Last();
        Assert.Equal(["wave/labs-escape", "wave/labs-nest-hard", "wave/labs-hunt-hard"], choice.Branches!.Select(b => b.Wave));
        Assert.Equal("wave/labs-escape", choice.Branches!.Single(b => b.Default).Wave);
    }

    [Theory]
    [InlineData("wave/labs-nest", 1)]
    [InlineData("wave/labs-nest-hard", 4)]
    public void Nests_are_named_on_the_hud_and_breaking_them_all_wins(string wave, int players)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = wave, Seed = 5 });
        for (int t = 0; t < 240; t++) s.Step(Idle);
        Assert.Contains("nests destroyed", s.World.Wave!.Value.Text);
        for (int t = 0; t < 600 && s.World.Wave!.Value.Status == Evolve.Core.Encounters.ObjectiveStatus.Running; t++) { KillAll(s.World); s.Step(Idle); }
        Assert.Equal(Evolve.Core.Encounters.ObjectiveStatus.Success, s.World.Wave!.Value.Status);
    }

    [Fact]
    public void Acid_hurts_a_player_and_never_adds_up_with_a_spitters_pool()
    {
        float Lost(bool pool)
        {
            World w = Purge();
            KillAll(w);
            w.SetPlayerPosition(0, -8.5f, 4.5f); // in the west channel
            if (pool) w.AddEnemyPool(-8.5f, 4.5f, 1.5f, 300, 4f);
            float hp = w.Hp(0);
            for (int t = 0; t < 60; t++) { w.Step(Idle); KillAll(w); }
            return hp - w.Hp(0);
        }
        float acid = Lost(false);
        Assert.True(acid > 0f);
        Assert.InRange(Lost(true), 0.1f, acid + 0.01f);
    }

    [Fact]
    public void An_enemy_that_dies_in_acid_counts_for_the_purge_but_drops_nothing()
    {
        World w = Purge();
        w.SetGodMode(0, true);
        KillAll(w);
        int money = w.Currency(0), kills = w.Wave!.Value.Kills;
        w.SetPlayerPosition(0, -0.5f, 4.5f);
        kills = w.Wave!.Value.Kills;
        w.SpawnEnemy("enemy/crawler", -13.5f, 4.5f); // the whole west channel lies between it and the player
        bool died = false;
        for (int t = 0; t < 400 && !died; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events) died |= e.Type == SimEventType.Kill && e.Owner < 0;
        }
        Assert.True(died);
        Assert.True(w.Wave!.Value.Kills > kills);
        Assert.Equal(money, w.Currency(0));
    }
}
