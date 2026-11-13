using System.Linq;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Heal pickups (Q-108): rare shared drops that heal every up player near them.</summary>
public class HealPickupTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Wave(int players)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = players, Wave = "wave/cellblock-survive", Seed = 5,
                                                         PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });
        w.Step(Idle);
        return w;
    }

    [Fact]
    public void AHeal_WaitsWhileEveryoneNearIsFull_ThenHealsTheHurt()
    {
        World w = Wave(1);
        w.SetPlayerPosition(0, 0f, 0f);
        w.DropHealForTest(0f, 0f);
        w.Step(Idle);
        Assert.Equal(1, w.HealPickups.Length); // full HP: it stays
        float max = w.MaxHp(0);
        w.DamagePlayer(0, 40f);
        float hurt = w.Hp(0);
        w.Step(Idle);
        Assert.Equal(0, w.HealPickups.Length);
        Assert.Equal(System.MathF.Min(max, hurt + 0.15f * max), w.Hp(0), 2);
        Assert.Contains(w.Events.ToArray(), e => e.Type == SimEventType.HealPickup && e.Owner == 0);
    }

    [Fact]
    public void AHeal_HealsEveryUpPlayerInItsRadius_NotTheOnesFarAway()
    {
        World w = Wave(3);
        for (int p = 0; p < 3; p++) w.DamagePlayer(p, 50f);
        w.SetPlayerPosition(0, 0f, 0f);
        w.SetPlayerPosition(1, 3f, 0f);  // inside 5 u
        w.SetPlayerPosition(2, 12f, 0f); // outside
        float[] before = [w.Hp(0), w.Hp(1), w.Hp(2)];
        w.DropHealForTest(0f, 0f);
        w.Step(Idle);
        Assert.True(w.Hp(0) > before[0]);
        Assert.True(w.Hp(1) > before[1]);
        Assert.Equal(before[2], w.Hp(2), 3);
    }

    [Fact]
    public void FloorHeals_AreClearedAtWaveEnd()
    {
        var s = new Evolve.Core.Replay.RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Run = "run/biome-1", Seed = 5, PlayerWeapons = ["weapon/security-smg"] });
        s.Step(Idle);
        s.World.DropHealForTest(5f, 5f);
        Assert.Equal(1, s.World.HealPickups.Length);
        Assert.True(s.Console("wave win").Ok);
        s.Step(Idle);
        Assert.Equal(0, s.World.HealPickups.Length);
    }

    [Fact]
    public void Drops_AreRare_AndCappedPerWave()
    {
        // 1P Survive with a bot: the per-wave cap (2 at 1P) is never passed.
        var s = new Evolve.Core.Replay.RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, Wave = "wave/cellblock-survive", Seed = 9,
                                                                                    PlayerWeapons = ["weapon/security-smg", "weapon/flare-pistol"] });
        s.Console("god all on");
        var cmds = new PlayerCommand[SimConstants.MaxPlayers];
        int most = 0;
        for (int t = 0; t < 45 * SimConstants.TickRate; t++)
        {
            Bots.BotInput.Fill(s.World, cmds);
            s.Step(cmds);
            most = System.Math.Max(most, s.World.HealPickups.Length);
        }
        Assert.InRange(most, 0, 2);
    }
}
