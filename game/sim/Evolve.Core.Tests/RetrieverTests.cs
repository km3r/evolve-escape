using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 3, build step 6 (retriever.md): one fight in three parts, its shared stages, the hook, and the end of the run.</summary>
public class RetrieverTests
{
    private const int West = 0, East = 1, Head = 2;

    /// <summary>The fight without its adds; every player in god mode, at <c>Stand</c>.</summary>
    private sealed class Fight
    {
        public readonly World W;
        public readonly PlayerCommand[] Input = new PlayerCommand[SimConstants.MaxPlayers];
        public (float X, float Y)[] Stand = [(0f, -9f), (1f, -9f), (-1f, -9f), (2f, -9f)];
        public bool Hold = true;
        public int Hooked, Broken;

        public Fight(int players)
        {
            ContentSet c = ContentLoader.Load(TestContent.ContentRoot, null, [new ContentPatch { Files = "waves/retriever.json", Path = "spawns.startDelaySeconds", Op = "set", Value = 1000 }]).Content!;
            W = new RunSession(c, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = "wave/retriever", Seed = 3 }).World;
            for (int p = 0; p < players; p++) W.SetGodMode(p, true);
            Step();
        }

        public BossStageView Stage => W.BossLink!.Stage!;
        public int Id(int part) => W.BossLink!.Members[part];
        public EnemyState Part(int part) => W.FindEnemy(Id(part))!.Value;
        public bool Up(int part) => W.FindEnemy(Id(part)) is EnemyState { Under: false };
        public float Share(int part) => Part(part).Hp / Part(part).MaxHp;
        public void Hit(int part, float share) => W.DamageEnemyForTest(Id(part), Part(part).MaxHp * share);

        public void Step()
        {
            if (Hold) for (int p = 0; p < W.Setup.PlayerCount; p++) if (W.Leash(p) == null) W.SetPlayerPosition(p, Stand[p].X, Stand[p].Y);
            W.Step(Input);
            foreach (SimEvent e in W.Events)
                if (e.Type == SimEventType.Cue) { if (e.Flags == W.Content.CueIndex(EngineCues.Hooked)) Hooked++; else if (e.Flags == W.Content.CueIndex(EngineCues.HookBroken)) Broken++; }
        }

        public bool Until(Func<bool> done, int ticks)
        {
            for (int t = 0; t < ticks; t++) { if (done()) return true; Step(); }
            return done();
        }

        /// <summary>Break what the running stage asks for, whenever it can be hit.</summary>
        public void Next()
        {
            int now = Stage.Stage;
            Assert.True(Until(() =>
            {
                foreach (int part in now == 0 ? new[] { West, East } : [Head]) if (W.FindEnemy(Id(part)) is EnemyState { Under: false, BreatherTicks: 0 }) Hit(part, 0.02f);
                return Stage.Stage > now;
            }, 60 * 60));
            Assert.True(Until(() => !Stage.Breather, 200));
        }
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void The_parts_share_one_bar_and_their_phases(int players)
    {
        var f = new Fight(players);
        Assert.Equal((0, 3), (f.Stage.Stage, f.Stage.Count));
        Assert.True(f.Up(West) && f.Up(East) && !f.Up(Head));
        f.Hit(Head, 0.5f);
        Assert.Equal(1f, f.Stage.Hp / f.Stage.MaxHp, 3);
        // One big blow takes a claw to 60% and not further; it lets go, the other one stays, and the phase goes on.
        Assert.True(f.Until(() => f.Up(West) && f.Part(West).Pattern!.Attack < 0, 600));
        f.Hit(West, 5f);
        f.Step();
        Assert.Equal(0.6f, f.Share(West), 3);
        Assert.True(f.Until(() => !f.Up(West), 60));
        for (int t = 0; t < 300; t++) { f.Step(); Assert.False(f.Up(West)); }
        Assert.Equal(0, f.Stage.Stage);
        Assert.True(f.Until(() => f.Up(East), 200));
        f.Hit(East, 5f);
        f.Step();
        Assert.Equal(1, f.Stage.Stage);
        Assert.True(f.Stage.Breather);
        Assert.False(f.Up(West) || f.Up(East) || f.Up(Head));
        Assert.All([West, East, Head], p => Assert.Equal(1, f.Part(p).BossPhase));
        Assert.Single(f.Stage.Marks);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void In_the_second_phase_one_claw_at_a_time_comes_with_the_head_and_loses_no_more_than_a_quarter(int players)
    {
        var f = new Fight(players);
        f.Next();
        bool west = false, east = false;
        for (int t = 0; t < 60 * 45; t++)
        {
            f.Step();
            Assert.False(f.Up(West) && f.Up(East), $"both claws at tick {t}");
            (west, east) = (west | f.Up(West), east | f.Up(East));
            if (f.Up(West)) f.Hit(West, 0.01f);
        }
        f.Step();
        Assert.True(west && east && f.Part(Head).Hp > 0f);
        Assert.Equal(0.35f, f.Share(West), 3);
        Assert.Equal(1, f.Stage.Stage);
        f.Next();
        Assert.Equal(2, f.Stage.Stage);
        Assert.Equal(0.5f, f.Share(Head), 2);
    }

    [Theory]
    [InlineData(1, 0)] [InlineData(2, 1)] [InlineData(3, 2)] [InlineData(4, 2)]
    public void All_three_in_the_last_phase_and_any_order_wins(int players, int first)
    {
        var f = new Fight(players);
        f.Next();
        f.Next();
        Assert.True(f.Until(() => f.Up(West) && f.Up(East) && f.Up(Head), 300));
        foreach (int part in new[] { first, (first + 1) % 3, (first + 2) % 3 })
        {
            Assert.Equal(ObjectiveStatus.Running, f.W.Wave!.Value.Status);
            Assert.False(f.W.BossLink!.Enraged);
            Assert.True(f.Until(() => f.Up(part), 400));
            f.Hit(part, 2f);
            f.Step();
            Assert.Null(f.W.FindEnemy(f.Id(part)));
        }
        Assert.Equal(ObjectiveStatus.Success, f.W.Wave!.Value.Status);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void The_hook_is_a_leash_that_damage_or_a_dash_breaks(int players)
    {
        foreach (bool dash in new[] { false, true })
        {
            var f = new Fight(players) { Stand = [(-6f, -8f), (5f, -9f), (6f, -9f), (7f, -9f)] };
            f.Next();
            // In the way of whichever claw is up, a few units off, until a hook lands.
            Assert.True(f.Until(() =>
            {
                int claw = f.Up(East) ? East : West;
                f.Stand[0] = (f.Part(claw).X * 0.45f, f.Part(claw).Y - 1f);
                return f.Hooked > 0;
            }, 60 * 60), "a hook lands on someone who stands still");
            int slot = Enumerable.Range(0, players).Single(p => f.W.Leash(p) != null);
            int holder = Enumerable.Range(0, 2).Single(c => f.Id(c) == f.W.Leash(slot)!.Value.EnemyId);
            float far = Away(f, slot, holder);
            f.Hold = false;
            float sign = f.Part(holder).X < 0f ? 1f : -1f;
            f.Input[slot] = new PlayerCommand(sign, 0f, 0f, 0f, 0u); // away from it
            for (int t = 0; t < 40; t++) f.Step();
            Assert.NotNull(f.W.Leash(slot));
            Assert.InRange(Away(f, slot, holder), 4.9f, far + 0.1f); // no further than it was, and never yanked in
            Assert.True(far - Away(f, slot, holder) < 2.5f);
            if (dash)
            {
                f.Input[slot] = new PlayerCommand(sign, 0f, 0f, 0f, (uint)Evolve.Core.Input.CommandButtons.Dash);
                f.Step(); f.Step();
                Assert.Null(f.W.Leash(slot));
                Assert.Equal(0, f.Broken);
            }
            else
            {
                f.Hit(holder, 0.045f);
                f.Step(); f.Step();
                Assert.Null(f.W.Leash(slot));
                Assert.Equal(1, f.Broken);
                Assert.True(f.Part(holder).Pattern!.DamageTakenFrames > 0, "it stumbles, open");
            }
        }
    }

    private static float Away(Fight f, int slot, int part)
    {
        (float x, float y) = f.W.Position(slot);
        float dx = x - f.Part(part).X, dy = y - f.Part(part).Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    [Theory]
    [InlineData(1, 1, 1)] [InlineData(2, 1, 1)] [InlineData(3, 2, 1)] [InlineData(4, 2, 2)]
    public void No_more_big_attacks_and_hooks_at_once_than_the_team_can_take(int players, int big, int hooks)
    {
        var f = new Fight(players);
        f.Next();
        f.Next();
        int most = 0, held = 0;
        for (int t = 0; t < 60 * 60; t++)
        {
            f.Step();
            int now = 0;
            foreach (int part in new[] { West, East, Head })
                if (f.W.FindEnemy(f.Id(part)) is EnemyState { Pattern: { Attack: >= 0 } s } e && f.W.Content.EnemyPattern(e.Def)!.Big[s.Attack]) now++;
            most = Math.Max(most, now);
            held = Math.Max(held, Enumerable.Range(0, players).Count(p => f.W.Leash(p) != null));
        }
        Assert.InRange(most, 1, big);
        Assert.InRange(held, 0, hooks);
    }

    [Fact]
    public void The_debug_command_goes_to_a_phase_of_the_whole_fight()
    {
        var f = new Fight(2);
        Assert.True(f.W.ForceBossPhase(2));
        f.Step();
        Assert.Equal(2, f.Stage.Stage);
        Assert.Empty(f.Stage.Marks);
    }

    [Fact]
    public void It_ends_the_biome_and_the_biome_has_an_ending()
    {
        BiomeDef b = TestContent.Base.Biome("biome/long-lift");
        Assert.Equal(("wave/retriever", "slot-role/boss"), (b.Slots[^1].Wave, b.Slots[^1].Role));
        Assert.Equal(["cleared", "survived"], b.Ending.Keys.Order());
        Assert.Equal("biome/long-lift", TestContent.Base.Run("run/three-biomes").Biomes[^1]);
    }
}
