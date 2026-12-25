using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>The Snare Vine's leash (Q-192) and what players get on arriving in Biome 2 (Q-188).</summary>
public class SnareVineTests
{
    private static PlayerCommand[] Move(float x, float y, bool dash = false) =>
        [new PlayerCommand { MoveX = x, MoveY = y, Buttons = dash ? (uint)Input.CommandButtons.Dash : 0 }, default, default, default];

    private static World Caught(out int vine)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cryo-mine-layer"], Arena = "arena/cellblock-a", Seed = 3 });
        w.SetPlayerPosition(0, 4.2f, 0f);
        w.SetGodMode(0, true);
        vine = w.SpawnEnemy("enemy/snare-vine", 0f, 0f);
        for (int t = 0; t < 60 && w.Leash(0) == null; t++) w.Step(Move(0f, 0f));
        Assert.NotNull(w.Leash(0));
        return w;
    }

    private static float From(World w, int id)
    {
        EnemyState v = w.FindEnemy(id)!.Value;
        (float x, float y) = w.Position(0);
        return MathF.Sqrt((x - v.X) * (x - v.X) + (y - v.Y) * (y - v.Y));
    }

    [Fact]
    public void A_leash_reels_you_in_and_holds_you_to_its_circle_but_you_can_still_walk()
    {
        World w = Caught(out int vine);
        for (int t = 0; t < 15; t++) w.Step(Move(1f, 0f));
        Assert.InRange(From(w, vine), 2.5f, 3.01f);
        (float _, float y0) = w.Position(0);
        for (int t = 0; t < 20; t++) w.Step(Move(0f, 1f));
        Assert.True(w.Position(0).Y > y0 + 1f, "it takes space, never control");
        Assert.True(From(w, vine) <= 3.01f);
    }

    [Fact]
    public void A_dash_breaks_it_at_full_length_and_you_are_safe_for_a_while()
    {
        World w = Caught(out int vine);
        for (int t = 0; t < 10; t++) w.Step(Move(1f, 0f));
        w.Step(Move(1f, 0f, dash: true));
        Assert.Null(w.Leash(0));
        for (int t = 0; t < 12; t++) w.Step(Move(0f, 0f));
        Assert.True(From(w, vine) > 6.5f);
    }

    [Fact]
    public void It_lets_go_of_a_player_who_goes_out()
    {
        World w = Caught(out _);
        w.SetGodMode(0, false);
        w.SetHpForTest(0, 0.5f);
        (float x, float y) = w.Position(0);
        for (int i = 0; i < 4; i++) w.SpawnEnemy("enemy/crawler", x + 0.6f, y + 0.3f * (i - 1.5f));
        for (int t = 0; t < 80 && !w.IsOut(0); t++) { Assert.NotNull(w.Leash(0)); w.Step(Move(0f, 0f)); }
        Assert.True(w.IsOut(0));
        Assert.Null(w.Leash(0));
    }

    [Fact]
    public void It_ends_by_itself_and_when_the_vine_dies()
    {
        World w = Caught(out int vine);
        int held = 0;
        while (w.Leash(0) != null && held < 200) { w.Step(Move(0f, 0f)); held++; }
        Assert.InRange(held, 80, 92);
        for (int t = 0; t < 150; t++) { w.Step(Move(0f, 0f)); Assert.Null(w.Leash(0)); } // not caught again at once

        World k = Caught(out int second);
        k.KillEnemy(second);
        k.Step(Move(1f, 0f));
        k.Step(Move(1f, 0f));
        Assert.Null(k.Leash(0));
        _ = vine;
    }

    [Fact]
    public void While_leashed_no_slammer_or_burrower_attack_starts_on_you()
    {
        World w = Caught(out _);
        w.SpawnEnemy("enemy/slammer", 7f, 3f);
        while (w.Leash(0) != null)
        {
            w.Step(Move(0f, 0f));
            if (w.Leash(0) != null) Assert.DoesNotContain(w.Telegraphs.ToArray(), t => t.Shape == TelegraphShape.Circle);
        }
    }

    [Fact]
    public void Plants_grow_on_open_floor_away_from_players_and_nests()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 4, PlayerWeapons = ["weapon/cattle-prod", "weapon/cattle-prod", "weapon/cattle-prod", "weapon/cattle-prod"], Run = "run/labs", Seed = 5 }).SkipPrep();
        s.Console("god all on");
        Assert.True(s.Console("run goto 2").Ok);
        int seen = 0;
        for (int t = 0; t < 1500; t++)
        {
            s.Step(new PlayerCommand[SimConstants.MaxPlayers]);
            foreach (SpawnMarker m in s.World.SpawnMarkers)
                if (s.World.Content.EnemyList[m.Enemy].Id == "enemy/snare-vine")
                {
                    seen++;
                    Assert.False(s.World.OverPit(m.X, m.Y));
                    foreach (ArenaFeature f in s.World.Features) Assert.False(f.Contains(m.X, m.Y));
                }
        }
        Assert.True(seen > 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Arriving_in_biome_2_heals_everyone_and_gives_one_charge_back(int players)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Run = "run/two-biomes", Seed = 5 }).SkipPrep();
        World w = s.World;
        int full = w.ReviveCharges;
        Assert.True(s.Console("run goto 7").Ok);
        w.SetReviveCharges(0);
        for (int p = 0; p < players; p++) w.SetHpForTest(p, 5f);
        Assert.True(s.Console("wave win").Ok);
        for (int p = 0; p < players; p++) Assert.Equal(w.MaxHp(p), w.Hp(p), 1);
        Assert.Equal(1, w.ReviveCharges);
        Assert.True(full >= 1);
    }

    [Fact]
    public void A_full_team_gets_no_extra_charge()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 2, PlayerWeapons = ["weapon/cattle-prod", "weapon/cattle-prod"], Run = "run/two-biomes", Seed = 5 }).SkipPrep();
        Assert.True(s.Console("run goto 7").Ok);
        int full = s.World.ReviveCharges;
        Assert.True(s.Console("wave win").Ok);
        Assert.Equal(full, s.World.ReviveCharges);
    }
}
