using Evolve.Core.Encounters;
using Evolve.Core.Encounters.Patterns;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Specimen Zero (docs/design/content/bosses/specimen-zero.md) and the Hive Node: the flood, the sinking islands, the openings and the nests.</summary>
public class SpecimenZeroTests
{
    private const string Flood = "feature/acid-flood";
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Fight(int players, int phase = 0, ulong seed = 5, bool god = true)
    {
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Wave = "wave/specimen-zero", Arena = "arena/specimen-vat", Seed = seed,
            PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)],
        });
        w.Step(Idle);
        for (int p = 0; p < players; p++) w.SetGodMode(p, god);
        if (phase > 0) w.ForceBossPhase(phase);
        return w;
    }

    /// <summary>The fight as the run's last slot, where revive markers and charges work.</summary>
    private static World RunFight(int players, int phase, ulong seed)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Run = "run/labs", Seed = seed, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)],
        }).SkipPrep();
        Assert.True(s.Console($"run goto {TestContent.Base.Biome("biome/overgrown-labs").Slots.Length}").Ok);
        World w = s.World;
        for (int t = 0; t < 400 && w.BossBar == null; t++) s.Step(Idle);
        for (int p = 0; p < players; p++) w.SetGodMode(p, true);
        w.ForceBossPhase(phase);
        return w;
    }

    private static EnemyState Boss(World w) => w.Enemies.ToArray().First(e => e.Id == w.BossBar!.Value.EnemyId);
    private static ObjectiveArea[] Islands => [.. TestContent.Base.Arena("arena/specimen-vat").Layouts!["islands"].Zones.Select(z => new ObjectiveArea(z.Rect![0], z.Rect[1], z.Rect[2], z.Rect[3]))];
    private static bool Wet(World w, ObjectiveArea a, bool warned = true) =>
        w.Features.ToArray().Any(f => f.Contains((a.MinX + a.MaxX) / 2, (a.MinY + a.MaxY) / 2) && (f.Solid || warned && f.Warned));

    private static float Gap(ObjectiveArea a, ObjectiveArea b)
    {
        float dx = MathF.Max(0f, MathF.Max(a.MinX - b.MaxX, b.MinX - a.MaxX)), dy = MathF.Max(0f, MathF.Max(a.MinY - b.MaxY, b.MinY - a.MaxY));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Every dry island can be reached from every other by hops of at most one dash.</summary>
    private static bool Connected(ObjectiveArea[] dry)
    {
        float dash = TestContent.Base.Combat.DashDistance;
        var seen = new HashSet<int> { 0 };
        var todo = new Queue<int>([0]);
        while (todo.TryDequeue(out int i))
            for (int j = 0; j < dry.Length; j++)
                if (Gap(dry[i], dry[j]) <= dash && seen.Add(j)) todo.Enqueue(j);
        return seen.Count == dry.Length;
    }

    [Fact]
    public void The_flood_waits_for_phase_2_and_is_warned_for_the_whole_breather()
    {
        World w = Fight(1);
        for (int t = 0; t < 300; t++) w.Step(Idle);
        Assert.DoesNotContain(w.Features.ToArray(), f => w.FeatureKind(f).Id == Flood);
        w.ForceBossPhase(1);
        w.Step(Idle);
        Assert.Equal(9, w.FeatureAreas(Flood, warned: true).Count);
        for (int t = 0; t < 110; t++) w.Step(Idle);
        Assert.Empty(w.FeatureAreas(Flood, warned: false));
        for (int t = 0; t < 15; t++) w.Step(Idle);
        Assert.Equal(9, w.FeatureAreas(Flood, warned: false).Count);
        Assert.All(Islands, a => Assert.False(Wet(w, a)));
        Assert.True(Connected(Islands));
        Assert.All(Islands, a => Assert.True(a.MaxX - a.MinX >= 4f && a.MaxY - a.MinY >= 4f, "room for two"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Islands_sink_in_turn_and_four_always_stay_connected(int players)
    {
        World w = Fight(players, phase: 2, seed: (ulong)(20 + players));
        var sets = new List<string>();
        string now = "";
        for (int t = 0; t < 60 * 100; t++)
        {
            w.Step(Idle);
            if (w.BossBar == null) break;
            ObjectiveArea[] dry = [.. Islands.Where(a => !Wet(w, a))];
            Assert.True(dry.Length >= 4 && Connected(dry), $"tick {t}: {dry.Length} dry");
            string set = string.Join(",", Islands.Select((a, i) => (a, i)).Where(x => Wet(w, x.a)).Select(x => x.i));
            if (set != now && set != "") sets.Add(set);
            now = set;
        }
        Assert.True(sets.Count >= 4, $"{sets.Count} sinks");
        for (int i = 1; i < sets.Count; i++) Assert.NotEqual(sets[i - 1], sets[i]);
    }

    [Fact]
    public void Nothing_starts_while_an_island_is_sinking_or_has_just_gone_under()
    {
        World w = Fight(1, phase: 2, seed: 9);
        int boss = w.BossBar!.Value.EnemyId, quiet = 0, seen = 0;
        for (int t = 0; t < 60 * 60; t++)
        {
            bool warned = Islands.Any(a => Wet(w, a) && !Wet(w, a, warned: false));
            quiet = warned ? 60 : quiet - 1;
            int before = w.Telegraphs.ToArray().Count(x => x.EnemyId == boss);
            w.Step(Idle);
            if (warned || quiet > 1)
            {
                seen++;
                Assert.True(w.Telegraphs.ToArray().Count(x => x.EnemyId == boss) <= before, $"an attack started at tick {t}");
            }
        }
        Assert.True(seen > 300);
    }

    [Fact]
    public void The_acid_hurts_players_but_not_the_boss_or_its_adds()
    {
        World w = Fight(1, phase: 1, god: false);
        for (int t = 0; t < 125; t++) w.Step(Idle);
        int add = w.SpawnEnemy("enemy/brute", 15f, 0f);
        w.SetPlayerPosition(0, -15f, 0f);
        float hp = w.Hp(0), addHp = w.Enemies.ToArray().First(e => e.Id == add).Hp;
        for (int t = 0; t < 31; t++) w.Step(Idle);
        float lost = hp - w.Hp(0);
        Assert.InRange(lost, 6.1f, 12f); // two ticks of 6 (one on entry, one half a second later), less armor
        Assert.Equal(addHp, w.Enemies.ToArray().First(e => e.Id == add).Hp);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_stomp_leaves_it_winded_and_open_in_every_phase(int phase)
    {
        World w = Fight(1, phase);
        int open = 0, best = 0, stomps = 0;
        for (int t = 0; t < 60 * 60; t++)
        {
            EnemyState b = Boss(w);
            foreach (EnemyState e in w.Enemies.ToArray()) if (e.Id != b.Id) w.KillEnemy(e.Id); // nothing to push it about
            w.SetPlayerPosition(0, b.X, b.Y - 3.2f); // a melee player who stays on it
            w.Step(Idle);
            b = Boss(w);
            if (w.BossChannel(b.Id, "channel/vuln") > 0f)
            {
                if (open++ == 0) stomps++;
                best = Math.Max(best, open);
                if (open > 1) Assert.Equal((b.PrevX, b.PrevY), (b.X, b.Y)); // it stands still
            }
            else open = 0;
        }
        Assert.True(stomps >= 3, $"{stomps} openings in a minute");
        Assert.InRange(best, 85, 95);
    }

    [Fact]
    public void Nobody_takes_the_foot_and_the_ring()
    {
        World w = Fight(1, god: false);
        int hits = 0;
        float last = w.Hp(0);
        for (int t = 0; t < 60 * 20 && !w.IsOut(0); t++)
        {
            EnemyState b = Boss(w);
            w.SetPlayerPosition(0, b.X, b.Y - 3.3f);
            bool winded = w.BossChannel(b.Id, "channel/vuln") > 0f;
            w.Step(Idle);
            if (winded && w.Hp(0) <= last - 15f) hits++; // the ring, after the foot already landed
            last = w.Hp(0);
        }
        Assert.Equal(0, hits);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    public void Nests_grow_on_an_empty_dry_island_up_to_the_cap(int players, int cap)
    {
        World w = Fight(players, phase: 2, seed: 31);
        var known = new HashSet<(float, float)>();
        int node = TestContent.Base.EnemyIndex("enemy/hive-node"), most = 0, grown = 0;
        for (int t = 0; t < 60 * 50; t++)
        {
            w.Step(Idle);
            foreach (SpawnMarker m in w.SpawnMarkers)
            {
                if (m.Enemy != node || !known.Add((m.X, m.Y + m.SpawnTick * 1000f))) continue;
                grown++;
                ObjectiveArea at = Islands.Single(a => a.Contains(m.X, m.Y));
                Assert.False(Wet(w, at));
                for (int p = 0; p < players; p++) Assert.False(at.Contains(w.Position(p).X, w.Position(p).Y));
            }
            most = Math.Max(most, w.Enemies.ToArray().Count(e => e.Def == node) + w.SpawnMarkers.ToArray().Count(m => m.Enemy == node));
        }
        Assert.True(grown >= 1);
        Assert.InRange(most, 1, cap);
    }

    [Fact]
    public void A_revive_marker_in_the_acid_moves_to_the_nearest_island()
    {
        World w = RunFight(2, 1, 5);
        for (int t = 0; t < 125; t++) w.Step(Idle);
        w.SetPlayerPosition(1, 6.5f, -6f);
        w.SetGodMode(1, false);
        w.DamagePlayer(1, 100000f);
        w.Step(Idle);
        w.Step(Idle);
        Assert.Contains(Islands, a => a.Contains(w.Position(1).X, w.Position(1).Y));
        Assert.False(w.OnLastingHazard(w.Position(1).X, w.Position(1).Y, 0.9f));
    }

    [Fact]
    public void An_island_with_a_revive_on_it_never_sinks()
    {
        int sinks = 0, held = 0;
        for (ulong seed = 1; seed <= 14; seed++)
        {
            World w = RunFight(2, 2, seed);
            w.SetGodMode(1, false);
            for (int t = 0; t < 60 * 5; t++)
            {
                bool reviving = w.HasReviveMarker(1) && w.ReviveProgress(1) > 0f;
                (float x, float y) = w.Position(1);
                if (t == 70) { w.SetPlayerPosition(1, 0f, -6f); w.DamagePlayer(1, 100000f); (x, y) = w.Position(1); }
                if (t >= 70) w.SetPlayerPosition(0, x + 0.4f, y);
                w.Step(Idle);
                ObjectiveArea[] going = [.. Islands.Where(a => Wet(w, a))];
                if (going.Length == 0) continue;
                sinks++;
                if (reviving) held++;
                if (reviving) Assert.DoesNotContain(going, a => a.Contains(x, y));
                break;
            }
        }
        Assert.True(sinks >= 10 && held >= 6, $"{sinks} sinks, {held} with a revive going");
    }

    [Fact]
    public void A_breather_does_no_damage()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            World w = Fight(1, phase: 1, seed: seed, god: false);
            for (int t = 0; t < 120 + 60 * (int)seed; t++) { w.SetPlayerPosition(0, 0f, -8f); w.Step(Idle); }
            if (w.IsOut(0) || !w.ForceBossPhase(2)) continue;
            foreach (EnemyState e in w.Enemies.ToArray()) if (e.Id != w.BossBar!.Value.EnemyId) w.KillEnemy(e.Id);
            w.SetPlayerPosition(0, 0f, -8f);
            for (int t = 0; t < 100; t++) w.Step(Idle);
            Assert.DoesNotContain(w.EnemyBullets.ToArray(), b => b.EnemyId == w.BossBar!.Value.EnemyId);
        }
    }

    [Fact]
    public void Every_warning_holds_the_telegraph_floor_at_every_player_count()
    {
        for (int players = 1; players <= 4; players++)
        {
            World w = Fight(players, phase: 2, seed: 77);
            for (int t = 0; t < 60 * 40; t++)
            {
                w.Step(Idle);
                foreach (TelegraphState x in w.Telegraphs) Assert.True(x.ImpactTick - x.StartTick >= 24 || x.Shape == TelegraphShape.Line && x.SweepBeams > 0 || x.ImpactTick <= x.StartTick, $"{x.Shape} {x.ImpactTick - x.StartTick}");
            }
        }
    }

    [Fact]
    public void The_run_ends_on_it()
    {
        var c = TestContent.Base;
        Assert.Equal("wave/specimen-zero", c.Biome("biome/overgrown-labs").Slots[^1].Wave);
        Assert.Equal("wave/specimen-zero", BossStart.WaveFor(c, "enemy/specimen-zero"));
        Assert.Equal(3, BossStart.Phases(c, "enemy/specimen-zero"));
    }

    [Fact]
    public void Sinking_never_picks_a_set_that_leaves_too_few()
    {
        var p = new SinkAreasParams { Areas = new() { Inline = [[0, 0, 4, 4], [5, 0, 9, 4]] }, Sets = [[0, 1], [2]], MinDry = 1 };
        var report = new Content.ValidationReport();
        ((IPatternPiece)new SinkAreasPiece()).Validate(p, Effects.ParamValidation.Standalone(TestContent.Base, report));
        Assert.Contains(report.Errors, e => e.Message.Contains("no area 2"));
    }

    // ---------------------------------------------------------------- Hive Node

    private static World Node(bool god = true)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cattle-prod"], Wave = "wave/labs-survive", Arena = "arena/cellblock-a", Seed = 3 });
        w.SetPlayerPosition(0, -9f, 0f);
        w.SetGodMode(0, god);
        return w;
    }

    /// <summary>One tick with the wave's own enemies cleared away, so only the node's children are left.</summary>
    private static void Quiet(World w)
    {
        w.SetPlayerPosition(0, -9f, 0f);
        foreach (EnemyState e in w.Enemies.ToArray())
            if (TestContent.Base.EnemyList[e.Def].Id is not ("enemy/hive-node" or "enemy/hatchling")) w.KillEnemy(e.Id);
        w.Step(Idle);
    }

    private static int Hatchlings(World w) => w.Enemies.ToArray().Count(e => TestContent.Base.EnemyList[e.Def].Id == "enemy/hatchling");

    [Fact]
    public void A_node_births_two_every_four_seconds_up_to_four_and_they_outlive_it()
    {
        World w = Node();
        int node = w.SpawnEnemy("enemy/hive-node", 9f, 0f), born = 0;
        for (int t = 0; t < 1200; t++)
        {
            foreach (EnemyState e in w.Enemies.ToArray())
                if (e.Id != node && Math.Abs(e.X) < 5f) w.KillEnemy(e.Id); // the ones that walked off are killed: it makes more
            Quiet(w);
            Assert.InRange(Hatchlings(w), 0, 4);
            born = Math.Max(born, Hatchlings(w));
            if (t == 238) Assert.Equal(0, born);
        }
        Assert.InRange(born, 2, 4);
        w.KillEnemy(node);
        int left = Hatchlings(w);
        Quiet(w);
        Assert.Equal(left, Hatchlings(w));
        for (int t = 0; t < 400; t++) Quiet(w);
        Assert.True(Hatchlings(w) <= left + 2, "only a brood already marked still comes");
    }

    [Fact]
    public void At_its_cap_a_node_waits()
    {
        World w = Node();
        w.SpawnEnemy("enemy/hive-node", 9f, 0f);
        int most = 0, hatchling = TestContent.Base.EnemyIndex("enemy/hatchling");
        for (int t = 0; t < 1500; t++)
        {
            Quiet(w);
            most = Math.Max(most, Hatchlings(w) + w.SpawnMarkers.ToArray().Count(m => m.Enemy == hatchling));
        }
        Assert.Equal(4, most);
    }

    [Fact]
    public void Hatchlings_pay_nothing()
    {
        var c = TestContent.Base;
        var d = c.Enemy("enemy/hatchling");
        Assert.False(d.CountsForQuota);
        Assert.Equal((0, 0f, 0f), (d.ThreatCost, d.Xp, d.Currency));
        Assert.Equal(c.Enemy("enemy/crawler").Stats, d.Stats); // a Crawler in all but pay
    }

    [Fact]
    public void Freeze_pauses_the_brood()
    {
        World w = Node();
        int node = w.SpawnEnemy("enemy/hive-node", 9f, 0f);
        for (int t = 0; t < 270; t++)
        {
            if (t % 20 == 0) w.ApplyStatus(node, "status/chill", 0, 5);
            Quiet(w);
        }
        Assert.Equal(0, Hatchlings(w) + w.SpawnMarkers.ToArray().Count(m => TestContent.Base.EnemyList[m.Enemy].Id == "enemy/hatchling"));
    }
}
