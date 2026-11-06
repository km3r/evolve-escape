using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>The M2 pending engine pieces (interactions.md §10.5) and the specs they unlock.</summary>
public class PendingPieceTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];
    private static StatDef Stat(string id) => TestContent.Base.Stats.Get(id);

    private static World Solo(params string[] loadout) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [loadout.Length > 0 ? loadout : ["weapon/railgun"]] });

    [Fact]
    public void FocusSerum_AppliesOnlyWhileAimingByHand()
    {
        World w = Solo("weapon/railgun");
        w.GiveMutation(0, "mutation/focus-serum");
        float baseCrit = Stat("stat/crit-chance").Default;
        w.Step(Idle); // not aiming: fallback
        Assert.Equal(baseCrit, w.PlayerStat(0, Stat("stat/crit-chance")).Value, 3);
        var aim = new PlayerCommand[SimConstants.MaxPlayers];
        aim[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0);
        w.Step(aim);
        Assert.Equal(baseCrit + 0.08f, w.PlayerStat(0, Stat("stat/crit-chance")).Value, 3);
    }

    [Fact]
    public void OverclockSerum_FlipsAtHalfHp()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/overclock-serum");
        w.Step(Idle);
        Assert.Equal(0.25f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
        w.DamagePlayer(0, w.Hp(0) * 0.6f);
        w.Step(Idle);
        Assert.Equal(-0.15f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
    }

    [Fact]
    public void SynapseRelay_AndVoltSets_RaiseChainStats()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/synapse-relay");
        Assert.Equal(1f, w.PlayerStat(0, Stat("stat/chain-jumps")).Value, 3);
        w.GiveMutation(0, "mutation/ionized-serum"); // Volt 2: +1 jump
        Assert.Equal(2f, w.PlayerStat(0, Stat("stat/chain-jumps")).Value, 3);
        w.GiveMutation(0, "mutation/galvanic-serum"); // Volt 3: chains can react
        Assert.Equal(1f, w.PlayerStat(0, Stat("stat/chain-can-react")).Value, 3);
    }

    [Fact]
    public void MoreChainJumps_MeansMoreChainHits()
    {
        int ChainHits(bool relay)
        {
            World w = Solo("weapon/tesla-coil");
            if (relay) w.GiveMutation(0, "mutation/synapse-relay");
            (float x, float y) = w.Position(0);
            for (int i = 0; i < 6; i++) w.SpawnEnemy("enemy/brute", x + 2.5f + i * 1.4f, y);
            int hits = 0;
            for (int t = 0; t < 120; t++)
            {
                w.Step(Idle);
                foreach (SimEvent e in w.Events) if (e.Type == SimEventType.Hit) hits++;
            }
            return hits;
        }
        Assert.True(ChainHits(true) > ChainHits(false));
    }

    [Fact]
    public void ConditionalModifiers_AreRemovedWithTheirMutation()
    {
        World w = Solo();
        w.GiveMutation(0, "mutation/overclock-serum");
        w.Step(Idle);
        Assert.True(w.RemoveMutation(0, "mutation/overclock-serum"));
        w.Step(Idle);
        Assert.Equal(0f, w.PlayerStat(0, Stat("stat/attack-speed")).Value, 3);
    }
}
