using System.Linq;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>Bugs from the 2026-11-13 balance pass (docs/balance/2026-11-13-playtest-numbers.md).</summary>
public class Bug0011Tests
{
    private static PlayerCommand[] Right()
    {
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        c[0] = new PlayerCommand(0f, 0f, 1f, 0f, 0);
        return c;
    }

    /// <summary>BUG-0011: the Spore Pod cloud dealt its T1 damage at every tier.</summary>
    [Fact]
    public void SporePodClouds_ScaleWithTheWeaponTier()
    {
        float CloudDamage(int tier)
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/spore-pod"]] });
            w.SetGodMode(0, true);
            if (tier > 1)
            {
                Assert.True(w.AddWeapon(0, "weapon/spore-pod", tier));
                Assert.True(w.RemoveWeapon(0, 0));
            }
            Assert.Equal(tier, w.WeaponAt(0, 0).Tier);
            (float x, float y) = w.Position(0);
            w.SpawnEnemy("enemy/brute", x + 5f, y);
            for (int t = 0; t < 60 && w.Zones.Length == 0; t++) w.Step(new PlayerCommand[SimConstants.MaxPlayers]);
            return w.Zones.ToArray().First(z => !z.Hostile).Damage;
        }
        float t1 = CloudDamage(1), t3 = CloudDamage(3);
        float[] curve = TestContent.Base.Combat.TierDamage;
        Assert.Equal(t1 * curve[2] / curve[0], t3, 3);
    }

    /// <summary>Hydra Gland copies hand-aimed Cryo Grenade lobs (reported as never firing; confirmed working).</summary>
    [Fact]
    public void HydraGland_CopiesHandAimedCryoGrenades()
    {
        int MostLobs(bool hydra)
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/cryo-grenade"]] });
            w.SetGodMode(0, true);
            if (hydra) w.GiveMutation(0, "mutation/hydra-gland");
            (float x, float y) = w.Position(0);
            w.SpawnEnemy("enemy/brute", x + 5f, y);
            int most = 0;
            for (int t = 0; t < 120; t++) { w.Step(Right()); most = System.Math.Max(most, w.DeployablesOf("deployable/lob").Length); }
            return most;
        }
        Assert.Equal(1, MostLobs(hydra: false));
        Assert.Equal(3, MostLobs(hydra: true));
    }

    /// <summary>Cryo-Lattice bursts from hand-aimed Cryo Grenade hits (it once needed a crit; the 2026-11-13 pass dropped that).</summary>
    [Fact]
    public void CryoLattice_BurstsFromHandAimedCryoGrenadeHits()
    {
        int Hits(bool lattice)
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/cryo-grenade"]] });
            w.SetGodMode(0, true);
            if (lattice) w.GiveMutation(0, "mutation/cryo-lattice-implant");
            (float x, float y) = w.Position(0);
            w.SpawnEnemy("enemy/brute", x + 5f, y);
            w.SpawnEnemy("enemy/brute", x + 5.5f, y + 3.2f);
            int hits = 0;
            for (int t = 0; t < 180; t++) { w.Step(Right()); hits += w.Events.ToArray().Count(e => e.Type == SimEventType.Hit); }
            return hits;
        }
        Assert.True(Hits(lattice: true) > Hits(lattice: false), "the frost burst adds hits");
    }
}
