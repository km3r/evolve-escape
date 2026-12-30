using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issue 17: the Biome 1 content (containment.md, m3-wave-types.md) and the engine pieces it needs.</summary>
public class BiomeContentTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static int Seconds(float s) => (int)(s * SimConstants.TickRate);

    private static RunSession Biome1(int players = 1)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = 7,
                                                              PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        s.Console("god all on");
        return s.SkipPrep();
    }

    [Fact]
    public void TheBiome_HasContainmentsSlots()
    {
        World w = Biome1().World;
        Assert.Equal(7, w.Run!.Value.WaveCount);
        Assert.Equal("slot-role/mini-boss", w.SlotAt(3).Role);
        Assert.Equal("slot-role/boss", w.SlotAt(6).Role);
        Assert.Equal(3, w.SlotAt(2).Branches.Length);
        Assert.Equal(3, w.SlotAt(5).Branches.Length);
        Assert.Equal("wave-type/hold", TestContent.Base.Wave(w.WaveIdAt(4)).Type.Id);
    }

    [Theory]
    [InlineData(1, "arena/cellblock-a")]
    [InlineData(4, "arena/warden-yard")]
    [InlineData(5, "arena/checkpoint")]
    [InlineData(7, "arena/lockdown-core")]
    public void EachWave_PlaysInItsArena_AndPlayersStandOnItsSpawns(int slot, string arena)
    {
        RunSession s = Biome1(2);
        if (slot > 1) Assert.True(s.Console($"run goto {slot}").Ok);
        Assert.Equal(arena, s.World.ArenaId);
        ArenaDef def = TestContent.Base.Arena(arena);
        Assert.Equal(def.Width, s.World.Arena.Width);
        for (int p = 0; p < 2; p++)
        {
            (float x, float y) = s.World.Position(p);
            Assert.True(MathF.Abs(x - def.PlayerSpawns[p].X) < 0.5f && MathF.Abs(y - def.PlayerSpawns[p].Y) < 0.5f, $"P{p + 1} at ({x}, {y})");
        }
        for (int t = 0; t < 120; t++) s.Step(Idle); // the new arena plays (pathing, grid)
    }

    [Fact]
    public void ArenaSwitches_ReplayBitForBit()
    {
        RunSession s = Biome1(2);
        Assert.True(s.Console("run goto 4").Ok);
        for (int t = 0; t < 300; t++) s.Step(Idle);
        Assert.True(s.Console("run goto 5").Ok);
        for (int t = 0; t < 300; t++) s.Step(Idle);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }

    [Fact]
    public void UntimedWaves_SpendAtARate_RampingOverTheFirst15Seconds()
    {
        RunSession s = Biome1();
        Assert.True(s.Console("run goto 5").Ok); // the Hold (no starvation guard, unlike the Purge)
        WaveBudgetDef b = TestContent.Base.Wave("wave/checkpoint-hold").Def.Spawns.Budget!;
        float rate = b.Rate!.Value * b.PlayerMultiplier[0];
        TestSteps.Until(s, () => s.World.Wave!.Value.ElapsedTicks >= Seconds(16f), Seconds(20f), "16 s into the Hold"); // 15 s of ramp after the 1 s delay
        float ramped = s.World.WaveThreatTarget;
        Assert.InRange(ramped, rate * 0.65f * 15f * 0.97f, rate * 0.65f * 15f * 1.03f); // ∫ 0.3 → 1 over 15 s = 0.65 × 15 s
        TestSteps.Until(s, () => s.World.Wave!.Value.ElapsedTicks >= Seconds(26f), Seconds(15f), "26 s into the Hold");
        Assert.InRange(s.World.WaveThreatTarget - ramped, rate * 10f * 0.97f, rate * 10f * 1.03f); // the plateau
    }

    [Fact]
    public void Spawns_ComeOutOfTheArenasVents()
    {
        RunSession s = Biome1();
        float[][] vents = TestContent.Base.Wave("wave/cellblock-survive").Def.Spawns.Points.Inline!;
        int checkedMarkers = 0;
        for (int t = 0; t < Seconds(12f); t++)
        {
            s.Step(Idle);
            foreach (SpawnMarker m in s.World.SpawnMarkers)
            {
                float best = vents.Min(v => MathF.Sqrt((m.X - v[0]) * (m.X - v[0]) + (m.Y - v[1]) * (m.Y - v[1])));
                Assert.True(best <= 2.5f, $"a spawn at ({m.X}, {m.Y}) is {best} u from the nearest vent");
                checkedMarkers++;
            }
        }
        Assert.True(checkedMarkers > 0);
    }

    [Fact]
    public void HuntTargets_SpawnOnASocket()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-hunt", Seed = 3, PlayerWeapons = ["weapon/security-smg"] });
        w.SetGodMode(0, true);
        for (int t = 0; t < Seconds(4.5f) && w.MarkedTargets.Count == 0; t++) w.Step(Idle);
        Assert.Single(w.MarkedTargets);
        EnemyState target = w.Enemies.ToArray().First(e => e.Id == w.MarkedTargets[0]);
        float[][] sockets = [[0, 4], [-13, -1], [13, 1]];
        Assert.Contains(sockets, so => MathF.Abs(so[0] - target.X) < 1.5f && MathF.Abs(so[1] - target.Y) < 1.5f);
    }

    [Fact]
    public void Purge_StopsBuyingOnceTheAliveCoverTheRemainingKills()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-purge", Seed = 3, PlayerWeapons = ["weapon/security-smg"] });
        w.SetGodMode(0, true);
        Assert.True(Debug.DebugConsole.Execute(w, "drop weapon 1").Ok);
        int quota = PurgeObjective.QuotaFor((PurgeParams)TestContent.Base.Wave("wave/cellblock-purge").ObjectiveParams, 1);
        for (int t = 0; t < Seconds(60f); t++)
        {
            w.Step(Idle);
            Assert.True(w.Enemies.Length + w.SpawnMarkers.Length <= quota + PurgeObjective.CrispMargin);
        }
    }
}
