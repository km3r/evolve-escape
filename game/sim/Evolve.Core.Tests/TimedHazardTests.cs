using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 2 floor hazards: arena features on a timetable (spore vents, falling floor), and what may rest on bad floor.</summary>
public class TimedHazardTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Room(string wave, int players = 1)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = wave, Arena = TestContent.Base.Wave(wave).Def.Arena, Seed = 11 });
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        return w;
    }

    /// <summary>A run (revive markers need one), jumped to a slot of the Labs.</summary>
    private static RunSession Run(int slot, int players)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Run = "run/labs", Seed = 5 }).SkipPrep();
        if (slot > 1) Assert.True(s.Console($"run goto {slot}").Ok);
        for (int t = 0; t < 400 && s.World.InBreak; t++) s.Step(Idle);
        return s;
    }

    private static void Quiet(World w) { foreach (EnemyState e in w.Enemies.ToArray()) w.KillEnemy(e.Id); }

    private static void StepTo(World w, int waveTick, bool quiet = true)
    {
        while (w.Wave!.Value.ElapsedTicks < waveTick) { w.Step(Idle); if (quiet) Quiet(w); }
    }

    private static string[] On(World w, bool warned) => [.. w.FeatureAreas("feature/spore-vent", warned).Select(a => FormattableString.Invariant($"{(a.MinX + a.MaxX) / 2:0},{(a.MinY + a.MaxY) / 2:0}")).Order(StringComparer.Ordinal)];

    [Fact]
    public void Spore_sets_take_turns_and_warn_for_a_full_second()
    {
        World w = Room("wave/labs-survive");
        w.SetPlayerPosition(0, 19f, 0f);
        StepTo(w, 299);
        Assert.Empty(w.Features.ToArray());
        StepTo(w, 330);
        Assert.Equal(["-10,8", "10,-8"], On(w, warned: true)); // A: from 5 s
        Assert.Empty(On(w, warned: false));
        string[][] sets = [["-10,8", "10,-8"], ["-10,-2", "10,2"], ["0,0"], ["-10,8", "10,-8"]];
        for (int i = 0; i < sets.Length; i++)
        {
            StepTo(w, 360 + 240 * i + 90);
            Assert.Equal(sets[i].Order(StringComparer.Ordinal), On(w, warned: false)); // one set at a time
            StepTo(w, 360 + 240 * i + 185);
            Assert.Empty(On(w, warned: false));
        }
    }

    [Fact]
    public void Every_timed_feature_shows_its_whole_warning_first()
    {
        foreach (string wave in new[] { "wave/labs-survive", "wave/labs-hold" })
        {
            World w = Room(wave);
            w.SetPlayerPosition(0, 19f, 0f);
            var since = new Dictionary<(float, float), int>();
            int seen = 0;
            for (int t = 0; t < 1700; t++)
            {
                w.Step(Idle);
                Quiet(w);
                foreach (ArenaFeature f in w.Features)
                {
                    if (f.Owner != World.FeatureOwnerArena) continue;
                    if (f.State == FeatureState.Rising) since.TryAdd((f.MinX, f.MinY), t);
                    else if (since.Remove((f.MinX, f.MinY), out int from))
                    {
                        seen++;
                        Assert.True(t - from >= Math.Max(w.FeatureKind(f).WarningFrames, w.Content.Combat.TelegraphFloorTicks), $"{wave}: warned {t - from} frames");
                    }
                }
            }
            Assert.True(seen >= 3);
        }
    }

    [Fact]
    public void Spores_hurt_players_and_enemies_only_while_they_are_up_and_never_add_up_with_a_pool()
    {
        float Lost(bool pool)
        {
            World w = Room("wave/labs-survive");
            w.SetPlayerPosition(0, -10f, 8f);
            StepTo(w, 355);
            float hp = w.Hp(0);
            w.SetGodMode(0, false);
            if (pool) w.AddEnemyPool(-10f, 8f, 1.5f, 400, 4f);
            else Assert.Equal(hp, w.Hp(0));
            StepTo(w, 420);
            return hp - w.Hp(0);
        }
        float cloud = Lost(false);
        Assert.True(cloud > 0f);
        Assert.InRange(Lost(true), 0.1f, cloud + 5.01f); // the pool was there a moment sooner, but no tick lands twice

        World e = Room("wave/labs-survive");
        e.SetPlayerPosition(0, 19f, 12f);
        StepTo(e, 365);
        int id = e.SpawnEnemy("enemy/crawler", 10f, -8f);
        float max = e.Enemies.ToArray().First(x => x.Id == id).Hp;
        for (int t = 0; t < 5; t++) e.Step(Idle);
        Assert.True(e.Enemies.ToArray().First(x => x.Id == id).Hp < max);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Falling_floor_pushes_players_out_with_one_hit_and_enemies_without_any(int players)
    {
        World w = Room("wave/labs-hold", players);
        for (int p = 0; p < players; p++) w.SetPlayerPosition(p, 6f + p, -5f);
        StepTo(w, 470);
        for (int p = 0; p < players; p++) w.SetGodMode(p, false);
        float[] hp = [.. Enumerable.Range(0, players).Select(p => w.Hp(p))];
        int brute = w.SpawnEnemy("enemy/brute", 9.4f, -3f);
        float bruteHp = w.Enemies.ToArray().First(x => x.Id == brute).Hp;
        int hits = 0;
        for (int t = 0; t < 30; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events) if (e.Type == SimEventType.PlayerHurt) hits++;
        }
        Assert.Equal(players, hits);
        for (int p = 0; p < players; p++)
        {
            (float x, float y) = w.Position(p);
            Assert.False(w.OverPit(x, y));
            Assert.True(w.Hp(p) < hp[p]);
        }
        EnemyState b = w.Enemies.ToArray().First(x => x.Id == brute);
        Assert.False(w.OverPit(b.X, b.Y));
        if (players == 1) Assert.Equal(bruteHp, b.Hp); // out of the one weapon's reach: the floor itself did nothing
        StepTo(w, 1500);
        Assert.Equal(3, w.FeatureAreas("feature/collapsing-floor", warned: false).Count); // they stay
        w.SetPlayerPosition(0, 4f, -5f);
        for (int t = 0; t < 120; t++) { w.Step([new PlayerCommand { MoveX = 1f }, default, default, default]); Quiet(w); }
        Assert.True(w.Position(0).X < 5f); // solid
        Assert.True(w.Arena.ShotClear(4f, -5f, 12f, -5f)); // but shots cross it
        Assert.False(w.Arena.StopsShot(7.5f, -5f));
    }

    [Fact]
    public void Big_enemies_walk_round_the_holes_from_every_side()
    {
        foreach ((float ex, float ey, float px, float py) in new[] { (-18f, -5f, 18f, -5f), (18f, 5f, -18f, 5f), (-1f, 11f, -1f, -11f), (-6f, 5f, 4f, 5f), (4f, -5f, 12f, -5f) })
        {
            World w = Room("wave/labs-hold");
            w.SetPlayerPosition(0, px, py);
            StepTo(w, 1500);
            int id = w.SpawnEnemy("enemy/brute", ex, ey);
            float best = float.MaxValue;
            for (int t = 0; t < 2000 && best > 3f; t++)
            {
                w.Step(Idle);
                foreach (EnemyState e in w.Enemies.ToArray())
                {
                    if (e.Id != id) { w.KillEnemy(e.Id); continue; }
                    Assert.False(w.OverPit(e.X, e.Y));
                    best = MathF.Min(best, MathF.Sqrt((e.X - px) * (e.X - px) + (e.Y - py) * (e.Y - py)));
                }
                if (w.Wave!.Value.Status != Encounters.ObjectiveStatus.Running) break;
            }
            Assert.True(best <= 3f, $"stuck {best:0.0} u away, from ({ex}, {ey})");
        }
    }

    [Fact]
    public void Pickups_and_heals_never_rest_over_a_hole()
    {
        World w = Room("wave/labs-hold");
        w.SetPlayerPosition(0, -19f, 0f);
        StepTo(w, 400);
        w.DropHealForTest(7.5f, -5f);
        for (int i = 0; i < 12; i++) w.SpawnEnemy("enemy/brute", 6f + i * 0.25f, -5f);
        Quiet(w);
        Assert.True(w.Pickups.Length > 0);
        StepTo(w, 485);
        Assert.True(w.FeatureAreas("feature/collapsing-floor", warned: false).Count > 0);
        foreach (PickupState k in w.Pickups) Assert.False(w.OverPit(k.X, k.Y));
        foreach (HealPickupState k in w.HealPickups) Assert.False(w.OverPit(k.X, k.Y));
        Assert.True(w.HealPickups.Length >= 1, "moved, not lost"); // a kill may drop one more
        // One that was flying across when its player left the magnet range lands beside it, too.
        w.DropHealForTest(8f, -6f);
        w.Step(Idle);
        foreach (HealPickupState k in w.HealPickups) Assert.False(w.OverPit(k.X, k.Y));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_revive_marker_moves_off_a_hole_that_opens_under_it(int players)
    {
        RunSession s = Run(5, players); // after The Brood's slot
        World w = s.World;
        Assert.Equal("wave/labs-hold", w.Wave!.Value.Id);
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.SetPlayerPosition(1, 7f, -5f);
        Assert.True(s.Console("out 2").Ok);
        Assert.True(w.HasReviveMarker(1));
        w.SetPlayerPosition(0, -18f, 10f);
        StepTo(w, 470);
        Assert.Equal((7f, -5f), w.Position(1)); // the warning alone doesn't move it
        StepTo(w, 485);
        (float x, float y) = w.Position(1);
        Assert.False(w.OverPit(x, y));
        Assert.True(w.HasReviveMarker(1));
        w.SetPlayerPosition(0, x, y); // a teammate can stand in its ring
        for (int t = 0; t < 400 && w.IsOut(1); t++) { w.Step(Idle); Quiet(w); }
        Assert.False(w.IsOut(1));
        Assert.False(w.OverPit(w.Position(1).X, w.Position(1).Y));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void A_revive_marker_moves_off_acid_and_out_of_a_cloud_that_comes_up(int players)
    {
        RunSession s = Run(1, players);
        World w = s.World;
        Assert.Equal("wave/labs-survive", w.Wave!.Value.Id);
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.SetPlayerPosition(1, -10f, 8f);
        Assert.True(s.Console("out 2").Ok);
        StepTo(w, 340);
        Assert.Equal((-10f, 8f), w.Position(1));
        StepTo(w, 400);
        (float x, float y) = w.Position(1);
        Assert.True((x + 10f) * (x + 10f) + (y - 8f) * (y - 8f) >= 4f * 4f);
        Assert.False(w.Arena.Blocked(x, y, 0.4f));

        s = Run(2, players);
        w = s.World;
        w.SetPlayerPosition(1, -8.5f, 4.5f); // the west channel
        Assert.True(s.Console("out 2").Ok);
        for (int t = 0; t < 3; t++) w.Step(Idle);
        Assert.False(w.Zones.ToArray().Any(z => z.Contains(w.Position(1).X, w.Position(1).Y, 0f)));
    }

    [Fact]
    public void A_timed_room_plays_the_same_twice()
    {
        ulong Play(int nudge)
        {
            World w = Room("wave/labs-survive", 2);
            for (int t = 0; t < 900 + nudge; t++) w.Step(Idle);
            return w.ComputeHash();
        }
        Assert.Equal(Play(0), Play(0));
        Assert.NotEqual(Play(0), Play(1));
    }

    [Fact]
    public void Timetables_that_skip_the_warning_or_overlap_are_errors()
    {
        ContentSet c = TestContent.Base;
        ArenaDef room = c.Arena("arena/hydroponics");
        foreach (ArenaFeatureDef f in room.Features)
        {
            FeatureKindDef kind = c.FeatureKinds[c.FeatureKindIndex(f.Kind)];
            Assert.True(f.Schedule!.StartFrames >= kind.WarningFrames);
            Assert.True(f.Schedule.EveryFrames >= f.Schedule.OnFrames + kind.WarningFrames);
        }
        string[] Errors(string start, string every)
        {
            string dir = Path.Combine(Path.GetTempPath(), "evolve-hazard-" + Guid.NewGuid().ToString("N"));
            try
            {
                TestContent.CopyDir(TestContent.ContentRoot, dir);
                string file = Path.Combine(dir, "base", "arenas", "hydroponics.json");
                File.WriteAllText(file, File.ReadAllText(file).Replace("\"startFrames\": 360", $"\"startFrames\": {start}").Replace("\"everyFrames\": 720", $"\"everyFrames\": {every}"));
                return [.. ContentLoader.Load(dir).Report.Errors.Select(e => e.Field)];
            }
            finally { Directory.Delete(dir, true); }
        }
        Assert.Contains("features[0].schedule.startFrames", Errors("20", "720"));
        Assert.Contains("features[1].schedule.everyFrames", Errors("360", "200"));
    }
}
