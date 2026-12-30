using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Biome 3, build step 5 (foreman.md): the crane that sits down on the engines, and gets knocked off.</summary>
public class ForemanTests
{
    private const string Engine = "feature/bay-engine";

    /// <summary>The fight without its adds; every player in god mode, standing at <c>stand</c> (or where they start).</summary>
    private sealed class Fight
    {
        public readonly World W;
        private readonly PlayerCommand[] _idle = new PlayerCommand[SimConstants.MaxPlayers];
        public (float X, float Y)[]? Stand;
        public int Sat, Off;
        public float DamageWhileSitting; // per tick, share of max HP

        public Fight(int players)
        {
            ContentSet c = ContentLoader.Load(TestContent.ContentRoot, null, [new ContentPatch { Files = "waves/foreman.json", Path = "spawns.startDelaySeconds", Op = "set", Value = 1000 }]).Content!;
            W = new RunSession(c, new WorldSetup { PlayerCount = players, PlayerWeapons = [.. Enumerable.Repeat("weapon/cattle-prod", players)], Wave = "wave/foreman", Seed = 3 }).World;
            for (int p = 0; p < players; p++) W.SetGodMode(p, true);
            W.Step(_idle);
        }

        public BossBarView Bar => W.BossBar!.Value;
        public EnemyState Boss => W.FindEnemy(Bar.EnemyId)!.Value;
        public float Channel(string id) => W.BossChannel(Bar.EnemyId, id);
        public bool Sitting => Channel(EngineChannels.Winding) > 0f;
        public IReadOnlyList<ObjectiveArea> Engines => W.FeatureAreas(Engine, warned: false);

        public void Step()
        {
            if (Stand != null) for (int p = 0; p < W.Setup.PlayerCount; p++) W.SetPlayerPosition(p, Stand[p % Stand.Length].X, Stand[p % Stand.Length].Y);
            if (DamageWhileSitting > 0f && Sitting) W.DamageEnemyForTest(Bar.EnemyId, Bar.MaxHp * DamageWhileSitting);
            W.Step(_idle);
            foreach (SimEvent e in W.Events)
            {
                if (e.Type != SimEventType.Cue || W.BossBar is not { } bar || e.EntityId != bar.EnemyId) continue;
                if (e.Flags == W.Content.CueIndex(EngineCues.SatDown)) Sat++;
                if (e.Flags == W.Content.CueIndex(EngineCues.KnockedOff)) Off++;
            }
        }

        public bool Until(Func<bool> done, int ticks)
        {
            for (int t = 0; t < ticks; t++) { if (done()) return true; Step(); }
            return done();
        }

        /// <summary>Which engine it is at, by index.</summary>
        public int At() => Enumerable.Range(0, Engines.Count).MinBy(i => Distance(Engines[i]));

        public float Distance(ObjectiveArea a)
        {
            float dx = Math.Clamp(Boss.X, a.MinX, a.MaxX) - Boss.X, dy = Math.Clamp(Boss.Y, a.MinY, a.MaxY) - Boss.Y;
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        public void ToPhase(int phase)
        {
            for (int i = 0; i < 20 && Bar.Phase < phase; i++) { W.DamageEnemyForTest(Bar.EnemyId, 1e6f); Until(() => !Bar.Breather, 200); }
            Assert.Equal(phase, Bar.Phase);
        }
    }

    [Theory]
    [InlineData(1, 1)] [InlineData(2, 2)] [InlineData(3, 2)] [InlineData(4, 3)]
    public void Engines_come_by_player_count_and_it_sits_down_on_one_early(int players, int engines)
    {
        var f = new Fight(players);
        Assert.Equal(engines, f.Engines.Count);
        foreach (ObjectiveArea a in f.Engines) Assert.True(f.W.Arena.Blocked((a.MinX + a.MaxX) / 2f, (a.MinY + a.MaxY) / 2f, 0.3f)); // solid to feet
        for (int p = 0; p < players; p++) Assert.False(f.W.Arena.Blocked(f.W.Position(p).X, f.W.Position(p).Y, 0.3f));
        Assert.True(f.Until(() => f.Sitting, 60 * 7), "the first sit comes in the first seconds");
        Assert.True(f.Distance(f.Engines[f.At()]) < 2.1f, "against the engine, not across the room");
        Assert.False(f.W.Arena.Blocked(f.Boss.X, f.Boss.Y, 1f), "beside it, not inside");
    }

    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Standing_at_an_engine_sends_it_to_another(int players)
    {
        for (int held = 0; held < (players == 4 ? 3 : 2); held++)
        {
            var f = new Fight(players);
            ObjectiveArea a = f.Engines[held];
            f.Stand = [((a.MinX + a.MaxX) / 2f, a.MinY - 1f)];
            Assert.True(f.Until(() => f.Sitting, 60 * 25));
            Assert.NotEqual(held, f.At());
        }
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Enough_damage_knocks_it_off_dazed(int players)
    {
        var f = new Fight(players) { DamageWhileSitting = 0.001f };
        Assert.True(f.Until(() => f.Off == 1, 60 * 12));
        Assert.True(f.Bar.Vulnerable);
        Assert.False(f.Sitting);
        (float x, float y) = (f.Boss.X, f.Boss.Y);
        for (int t = 0; t < 110; t++) { f.Step(); Assert.True(f.Bar.Vulnerable); }
        Assert.True(MathF.Abs(f.Boss.X - x) + MathF.Abs(f.Boss.Y - y) < 0.2f, "dazed: it stays put");
        Assert.DoesNotContain(f.W.Telegraphs.ToArray(), t => t.EnemyId == f.Bar.EnemyId);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Left_alone_it_lets_go_and_after_two_of_those_half_the_damage_is_enough(int players)
    {
        var f = new Fight(players);
        for (int i = 1; i <= 2; i++)
        {
            Assert.True(f.Until(() => f.Sitting, 60 * 30));
            Assert.True(f.Until(() => !f.Sitting, 60 * 9));
            Assert.Equal(0, f.Off);
            f.Step();
            Assert.Contains(f.W.Telegraphs.ToArray(), t => t.EnemyId == f.Bar.EnemyId && t.Shape == TelegraphShape.Circle && t.Length >= 11f);
            Assert.Equal(i, f.Channel("channel/sits-missed"));
        }
        Assert.True(f.Until(() => f.Sitting, 60 * 30));
        float hp = f.Boss.Hp;
        f.DamageWhileSitting = 0.001f;
        Assert.True(f.Until(() => f.Off == 1, 60 * 5));
        Assert.InRange((hp - f.Boss.Hp) / f.Bar.MaxHp, 0.03f, 0.045f);
        Assert.Equal(-1, f.Channel("channel/sits-missed")); // below 0: sits broken in a row (Q-239)
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void In_its_last_phase_it_wears_an_engine_and_never_sits_again(int players)
    {
        var f = new Fight(players);
        int engines = f.Engines.Count;
        ObjectiveArea[] before = [.. f.Engines];
        f.ToPhase(2);
        Assert.True(f.Until(() => f.Engines.Count == engines - 1, 200));
        ObjectiveArea gone = before.Single(a => !f.Engines.Contains(a));
        Assert.False(f.W.Arena.Blocked((gone.MinX + gone.MaxX) / 2f, (gone.MinY + gone.MaxY) / 2f, 0.3f), "its place is floor again");
        int sat = f.Sat, charges = 0;
        for (int t = 0; t < 60 * 40; t++)
        {
            f.Step();
            if (f.W.BossBar == null) break;
            Assert.False(f.W.Arena.Blocked(f.Boss.X, f.Boss.Y, 1f), $"in a wall or an engine at ({f.Boss.X}, {f.Boss.Y})");
            if (f.W.Telegraphs.ToArray().Any(x => x.EnemyId == f.Bar.EnemyId && x.Shape == TelegraphShape.Line && x.Width > 2f)) charges++;
        }
        Assert.Equal(sat, f.Sat);
        Assert.True(charges > 0);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void Its_charge_overheats_it_only_when_it_rams_a_bollard_and_that_one_is_gone(bool behindBollard)
    {
        var f = new Fight(1);
        f.ToPhase(2);
        (float x, float y) = (6f, -7f); // a bollard
        bool open = false, broke = false;
        for (int t = 0; t < 60 * 40 && !open; t++)
        {
            bool line = f.W.Telegraphs.ToArray().Any(v => v.EnemyId == f.Bar.EnemyId && v.Shape == TelegraphShape.Line);
            float dx = x - f.Boss.X, dy = y - f.Boss.Y, d = MathF.Sqrt(dx * dx + dy * dy);
            if (!line && behindBollard) f.W.SetPlayerPosition(0, x + dx / d * 2.4f, y + dy / d * 2.4f);
            else if (!line) f.W.SetPlayerPosition(0, 0f, f.Boss.Y > 0f ? -10f : 10f); // nothing but floor and wall on the way
            f.Step();
            if (f.W.BossBar == null) break;
            open |= f.Bar.Vulnerable;
            broke |= !f.W.Arena.Blocked(x, y, 0.1f);
        }
        Assert.Equal((behindBollard, behindBollard), (open, broke));
    }

    [Fact]
    public void It_is_the_biomes_mini_boss_and_pays_a_bonus_item()
    {
        BiomeSlotDef slot = TestContent.Base.Biome("biome/long-lift").Slots.Single(s => s.Role == "slot-role/mini-boss");
        Assert.Equal("wave/foreman", slot.Wave);
        Assert.Equal("branch-reward/bonus-item", slot.Reward);
    }
}
