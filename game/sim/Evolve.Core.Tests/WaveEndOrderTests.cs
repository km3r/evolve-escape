using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issue 11: the wave-end order and "what stops at wave end" (core-loop.md).</summary>
public class WaveEndOrderTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Fact]
    public void WaveEnd_RunsEveryStep_BeforeTheBreakOpens()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 2, Run = "run/biome-1", Seed = 9,
                                                              PlayerCharacters = ["character/overclocked", "character/baseline"] });
        World w = s.World;
        (float x, float y) = w.Position(0);
        w.KillEnemy(w.SpawnEnemy("enemy/brute", x + 15f, y));          // currency on the floor, far away
        w.AddCircleZone(hostile: false, x, y, 2f, 1f, 600, owner: 0); // a friendly zone
        w.AddCircleZone(hostile: true, x + 4f, y, 2f, 1f, 600);       // a hostile one
        w.SetMechanicGaugeForTest(0, 0.7f);                            // Overclocked heat
        w.DamagePlayer(0, 10000f);                                     // P1 out
        w.DamagePlayer(1, 20f);                                        // P2 hurt
        int floor = 0;
        foreach (PickupState k in w.Pickups) floor += k.Amount;
        int money = w.Currency(0) + w.Currency(1);
        float max1 = w.MaxHp(1), hp1 = w.Hp(1);
        Assert.True(floor > 0);

        Assert.True(w.EndWaveNow(win: true));
        Assert.True(w.InBreak);
        Assert.Empty(w.Pickups.ToArray());                                    // step 2: pulled in
        Assert.Equal(money + floor, w.Currency(0) + w.Currency(1));           //   and credited, out players included
        Assert.False(w.IsOut(0));                                             // step 3: back
        Assert.Equal(w.MaxHp(0) * (0.5f + 0.35f), w.Hp(0), 1);                //   at 50%, then step 4's +35% (Q-232)
        Assert.Equal(MathF.Min(max1, hp1 + max1 * 0.35f), w.Hp(1), 1);         // step 4
        Assert.Empty(w.Zones.ToArray());                                      // every zone despawns
        Assert.Equal(0f, w.MechanicView(0)!.Value.Gauge, 3);                  // heat 0
        Assert.Equal(0, w.DashCooldown(0));
    }
}
