using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Bosses that share a fight (BossLinkParams) and The Brood (docs/design/content/bosses/brood.md): the window, the rage, both dead = won.</summary>
public class BossLinkTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Fight(int players, ulong seed = 5, bool god = true)
    {
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = players, Wave = "wave/brood", Arena = "arena/brood-nest", Seed = seed,
            PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)],
        });
        w.Step(Idle);
        for (int p = 0; p < players; p++) w.SetGodMode(p, god);
        return w;
    }

    private static BossLinkParams Link => ((BossWaveParams)TestContent.Base.Wave("wave/brood").ObjectiveParams).Link!;
    private static bool Won(World w) => w.Wave is { Status: ObjectiveStatus.Success };
    private static void Steps(World w, int n) { for (int i = 0; i < n; i++) w.Step(Idle); }
    private static int InFlight(World w, int id) => w.FindEnemy(id)!.Value.Pattern!.Attack;

    [Fact]
    public void Both_halves_are_in_from_the_start_with_a_bar_each()
    {
        World w = Fight(1);
        Assert.Equal(["Claw", "Maw"], w.BossBars.Select(b => b.Name));
        BossLinkView link = w.BossLink!;
        Assert.Equal(["Claw", "Maw"], link.Names);
        Assert.Equal((2, -1, false), (link.Alive, link.WindowLeft, link.Enraged));
        Assert.Equal("wave/brood", BossStart.WaveFor(TestContent.Base, "enemy/brood-maw"));
        Assert.Equal("wave/brood", BossStart.WaveFor(TestContent.Base, "enemy/brood-claw"));
    }

    [Theory]
    [InlineData(1, 12, 1)] [InlineData(2, 9, 1)] [InlineData(3, 7, 2)] [InlineData(4, 6, 2)]
    [InlineData(1, 12, 2)] [InlineData(4, 6, 1)]
    public void The_window_lasts_by_player_count_then_the_other_is_enraged_and_never_immune(int players, int seconds, int first)
    {
        World w = Fight(players);
        Assert.True(w.ForceBossDeath(first));
        w.Step(Idle);
        Assert.False(Won(w));
        BossBarView left = Assert.Single(w.BossBars);
        Assert.Equal(first == 1 ? "Maw" : "Claw", left.Name);
        Assert.Equal((1, seconds * 60, seconds * 60), (w.BossLink!.Alive, w.BossLink.WindowLeft, w.BossLink.WindowTotal));
        Steps(w, seconds * 60 - 1);
        Assert.False(w.BossLink!.Enraged);
        w.Step(Idle);
        Assert.True(w.BossLink!.Enraged);
        Assert.Equal(-1, w.BossLink.WindowLeft);
        float hp = w.BossBars[0].Hp; // whatever the prods did to it
        w.DamageEnemyForTest(left.EnemyId, 100f);
        Assert.Equal(hp - 100f, w.BossBars[0].Hp, 1);
        Steps(w, 600);
        Assert.True(w.BossLink!.Enraged);
        Assert.True(w.ForceBossDeath(1));
        w.Step(Idle);
        Assert.True(Won(w));
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Killing_the_other_in_time_or_on_the_same_tick_wins_without_a_rage(int players)
    {
        World w = Fight(players);
        w.ForceBossDeath(2);
        Steps(w, 120);
        w.ForceBossDeath(1);
        w.Step(Idle);
        Assert.True(Won(w));

        w = Fight(players);
        w.ForceBossDeath(1);
        w.ForceBossDeath(1);
        w.Step(Idle);
        Assert.True(Won(w));
        Assert.Equal((0, false), (w.BossLink!.Alive, w.BossLink.Enraged));
    }

    [Fact]
    public void Someone_going_out_makes_the_window_longer_never_shorter()
    {
        World w = Fight(2);
        w.ForceBossDeath(1);
        Steps(w, 60);
        int left = w.BossLink!.WindowLeft;
        Assert.True(Debug.DebugConsole.Execute(w, "out 2").Ok);
        w.Step(Idle);
        Assert.Equal(12 * 60, w.BossLink!.WindowTotal);
        Assert.InRange(w.BossLink.WindowLeft, left + 178, left + 180);
        Assert.True(Debug.DebugConsole.Execute(w, "revive 2").Ok);
        w.Step(Idle);
        Assert.Equal(12 * 60, w.BossLink!.WindowTotal);
    }

    [Fact]
    public void The_window_waits_while_the_one_left_is_shielded_in_its_breather()
    {
        World w = Fight(1);
        w.ForceBossDeath(1);
        Steps(w, 30);
        w.ForceBossPhase(1);
        int left = w.BossLink!.WindowLeft;
        Steps(w, 60);
        Assert.True(w.BossBars[0].Breather);
        Assert.Equal(left, w.BossLink!.WindowLeft);
        Steps(w, 120);
        Assert.True(w.BossLink!.WindowLeft < left);
    }

    [Fact]
    public void The_one_left_takes_more_damage_only_during_the_window()
    {
        float Hit(int at)
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/brood", Arena = "arena/brood-nest", Seed = 3, PlayerWeapons = ["weapon/security-smg"] });
            w.Step(Idle);
            w.SetGodMode(0, true);
            if (at >= 0) w.ForceBossDeath(1);
            Steps(w, Math.Max(1, at));
            return w.VulnerabilityForTest(w.BossBars[^1].EnemyId);
        }
        Assert.Equal(0f, Hit(-1));
        Assert.Equal(Link.DamageTaken, Hit(5));
        Assert.Equal(0f, Hit(12 * 60 + 200));
    }

    [Fact]
    public void The_one_left_pauses_after_the_death_so_the_switch_is_no_surprise()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            World w = Fight(1, seed);
            Steps(w, 90 + (int)seed * 23);
            int maw = w.BossBars[1].EnemyId, was = InFlight(w, maw);
            w.ForceBossDeath(1);
            w.Step(Idle);
            int quiet = 0;
            for (int t = 0; t < 600; t++)
            {
                w.Step(Idle);
                int now = InFlight(w, maw);
                if (now < 0) { was = -1; quiet++; continue; }
                if (was < 0) break; // a new attack
            }
            Assert.True(quiet >= Link.PauseFrames - 2, $"seed {seed}: {quiet} f");
        }
    }

    [Theory]
    [InlineData(1, 1)] [InlineData(2, 1)] [InlineData(3, 2)] [InlineData(4, 2)]
    public void A_charge_and_a_beam_overlap_only_with_three_or_more_players(int players, int most)
    {
        var p = TestContent.Base;
        int max = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            World w = Fight(players, seed);
            Steps(w, 5);
            w.ForceBossPhase(1);
            for (int t = 0; t < 60 * 60 && w.BossBars.Count == 2; t++)
            {
                w.Step(Idle);
                int big = 0;
                foreach (EnemyState e in w.Enemies)
                    if (e.Pattern is { Attack: >= 0 } s && p.EnemyPattern(e.Def)!.Big[s.Attack]) big++;
                max = Math.Max(max, big);
            }
        }
        Assert.Equal(most, max);
    }

    [Fact]
    public void Lobs_skip_anyone_standing_in_the_others_lane()
    {
        int lobs = 0, lanes = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            World w = Fight(4, seed);
            int claw = w.BossBars[0].EnemyId;
            var seen = new HashSet<int>();
            for (int t = 0; t < 60 * 40 && w.BossBars.Count == 2; t++)
            {
                TelegraphState[] before = [.. w.Telegraphs.ToArray().Where(x => x.EnemyId == claw && x.Shape == TelegraphShape.Line)];
                w.Step(Idle);
                foreach (TelegraphState c in w.Telegraphs)
                {
                    if (c.Shape != TelegraphShape.Circle || MathF.Abs(c.Length - 1.5f) > 0.01f || !seen.Add(c.Id)) continue;
                    lobs++;
                    lanes += before.Length;
                    Assert.DoesNotContain(before, l => w.Telegraphs.ToArray().Any(x => x.Id == l.Id) && l.Contains(c.X, c.Y, 0.4f));
                }
            }
        }
        Assert.True(lobs > 20 && lanes > 0, $"{lobs} lobs, {lanes} with a lane up");
    }

    [Fact]
    public void One_boss_fights_have_no_link()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/warden-unit", Arena = "arena/warden-yard", Seed = 2, PlayerWeapons = ["weapon/cattle-prod"] });
        w.Step(Idle);
        Assert.Null(w.BossLink);
        Assert.Equal(w.BossBar, Assert.Single(w.BossBars));
    }

    [Fact]
    public void A_charge_ends_stuck_and_open_in_a_wall_or_an_egg()
    {
        World w = Fight(1);
        int claw = w.BossBars[0].EnemyId, stuck = 0;
        for (int t = 0; t < 60 * 60; t++)
        {
            w.Step(Idle);
            if (w.BossChannel(claw, "channel/jammed") > 0f) { stuck++; Assert.True(w.BossBars[0].Vulnerable); }
        }
        Assert.True(stuck >= 180, $"{stuck} f stuck in a minute");
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void The_camera_holds_the_whole_nest_and_the_slot_pays_like_the_Warden(int players)
    {
        World w = Fight(players);
        CompiledWave brood = TestContent.Base.Wave("wave/brood"), warden = TestContent.Base.Wave("wave/warden-unit");
        Assert.True(brood.Type.CameraArenaFit);
        Assert.Equal(warden.Type.Id, brood.Type.Id);
        BiomeSlotDef Mini(string biome) => TestContent.Base.Biome(biome).Slots.Single(s => s.Role == "slot-role/mini-boss");
        Assert.Equal(Mini("biome/containment").Reward, Mini("biome/overgrown-labs").Reward);
        Assert.Equal("wave/brood", Mini("biome/overgrown-labs").Wave);
        Assert.Equal(2, w.BossBars.Count);
    }
}
