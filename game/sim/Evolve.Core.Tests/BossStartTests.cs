using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>N1 Issue 13: <c>--boss &lt;id&gt; --phase n</c> starts the boss's wave in its arena and enters phase n once the boss is in.</summary>
public class BossStartTests
{
    private static (RunSession Session, int EnteredAt) Start(string boss, int phase, int ticks = 120)
    {
        var setup = BossStart.Setup(TestContent.Base, boss, new WorldSetup { PlayerCount = 1, Seed = 7, PlayerWeapons = ["weapon/security-smg"] });
        var s = new RunSession(TestContent.Base, setup);
        s.Console("god all on");
        var idle = new PlayerCommand[SimConstants.MaxPlayers];
        int enteredAt = -1;
        for (int t = 0; t < ticks; t++)
        {
            s.Step(idle);
            if (enteredAt < 0 && BossStart.TryEnterPhase(s, phase)) enteredAt = s.World.Tick;
        }
        return (s, enteredAt);
    }

    [Fact]
    public void WaveFor_FindsTheBossWave_AndItsArena()
    {
        Assert.Equal("wave/warden-unit", BossStart.WaveFor(TestContent.Base, "enemy/warden-unit"));
        Assert.Equal("wave/lockdown-ai", BossStart.WaveFor(TestContent.Base, "enemy/lockdown-core"));
        Assert.Null(BossStart.WaveFor(TestContent.Base, "enemy/crawler"));
        Assert.Equal("arena/warden-yard", BossStart.Setup(TestContent.Base, "enemy/warden-unit").Arena);
        Assert.Equal(3, BossStart.Phases(TestContent.Base, "enemy/warden-unit"));
        Assert.Null(BossStart.Problem(TestContent.Base, "enemy/warden-unit", 2));
        Assert.Contains("not a boss", BossStart.Problem(TestContent.Base, "enemy/crawler", 1));
        Assert.Contains("phases 1-3", BossStart.Problem(TestContent.Base, "enemy/warden-unit", 4));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void WardenUnit_StartsInThePhase_AndReplays(int phase)
    {
        (RunSession s, int at) = Start("enemy/warden-unit", phase);
        Assert.True(at > 0 && at <= 2, $"entered at tick {at}"); // the boss is in from the first tick
        Assert.Equal(phase, s.World.BossBar!.Value.Phase + 1);
        Assert.True(ReplayVerifier.Verify(TestContent.Base, s.BuildReplay()).Ok); // the phase entry is a recorded command
    }

    [Fact]
    public void SamePhaseStart_IsDeterministic()
    {
        Assert.Equal(Start("enemy/warden-unit", 2, 300).Session.World.ComputeHash(), Start("enemy/warden-unit", 2, 300).Session.World.ComputeHash());
    }
}
