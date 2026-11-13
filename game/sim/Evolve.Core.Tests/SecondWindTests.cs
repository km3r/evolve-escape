using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M3 Issue 12: revive charges and the solo second wind (Q-054, Q-061).</summary>
public class SecondWindTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession Run(int players) =>
        new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = 2,
                                               PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() }).SkipPrep();

    [Fact]
    public void Solo_FirstDeath_SpendsTheCharge_AndComesBackAtHalfHp_Invulnerable()
    {
        RunSession s = Run(1);
        World w = s.World;
        Assert.Equal(1, w.ReviveCharges);
        w.DamagePlayer(0, 10000f);
        Assert.True(w.IsOut(0));
        Assert.Equal(1, w.ReviveCharges); // spent on the way back up, not on the way down (BUG-0006)
        int delay = (int)(TestContent.Base.Combat.SecondWind.DelaySeconds * SimConstants.TickRate);
        for (int t = 0; t < delay - 2; t++)
        {
            s.Step(Idle);
            Assert.True(w.IsOut(0));
            Assert.Equal(RunPhase.Wave, w.Run!.Value.Phase); // a pending second wind is not a wipe
        }
        for (int t = 0; t < 4; t++) s.Step(Idle);
        Assert.False(w.IsOut(0));
        Assert.Equal(0, w.ReviveCharges);
        Assert.Equal(w.MaxHp(0) * 0.5f, w.Hp(0), 1);
        Assert.True(w.IsInvulnerable(0));
        Assert.Equal(0f, w.DamagePlayer(0, 50f));
    }

    [Fact]
    public void Solo_SecondDeath_WithNoChargeLeft_EndsTheRun()
    {
        RunSession s = Run(1);
        World w = s.World;
        w.DamagePlayer(0, 10000f);
        for (int t = 0; t < 5 * SimConstants.TickRate && (w.IsInvulnerable(0) || w.IsOut(0)); t++) s.Step(Idle); // bounded (QA review: precedence)
        for (int t = 0; t < 3 * SimConstants.TickRate && w.IsInvulnerable(0); t++) s.Step(Idle);
        w.DamagePlayer(0, 10000f);
        s.Step(Idle);
        Assert.Equal(RunPhase.Lost, w.Run!.Value.Phase);
    }

    [Fact]
    public void TwoPlayers_HaveTwoCharges_ButNoSecondWind_UntilM5()
    {
        RunSession s = Run(2);
        World w = s.World;
        Assert.Equal(2, w.ReviveCharges);
        w.DamagePlayer(0, 10000f);
        for (int t = 0; t < 4 * SimConstants.TickRate; t++) s.Step(Idle);
        Assert.True(w.IsOut(0)); // out until wave end (marker revives arrive in M5)
        Assert.Equal(2, w.ReviveCharges);
    }

    [Fact]
    public void WaveEnd_DuringASecondWind_ReturnsThePlayer_AndKeepsTheCharge()
    {
        RunSession s = Run(1);
        World w = s.World;
        w.DamagePlayer(0, 10000f);
        s.Console("wave win");
        Assert.True(w.InBreak);
        Assert.False(w.IsOut(0));
        Assert.Equal(-1, w.SecondWindTicksLeft(0));
        Assert.Equal(1, w.ReviveCharges); // BUG-0006: a wave won during (or on the tick of) the fall keeps the charge
    }
}
