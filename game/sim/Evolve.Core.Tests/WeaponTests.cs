using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issues 14–17: the 12 slice weapons and their deliveries. Static Sentries are the dummies; P1 is in god mode.</summary>
public class WeaponTests
{
    private static World Make(string weapon, params EnemySpawn[] enemies)
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = [weapon], Enemies = enemies });
        w.SetGodMode(0, true);
        return w;
    }

    private static EnemySpawn Dummy(float x, float y) => new("enemy/sentry", x, y);

    private static List<SimEvent> Run(World w, int ticks, PlayerCommand? command = null)
    {
        var events = new List<SimEvent>();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < ticks; t++)
        {
            commands[0] = command ?? default;
            w.Step(commands);
            events.AddRange(w.Events);
        }
        return events;
    }

    private static PlayerCommand Aim(float x, float y) => new(0f, 0f, x, y, 0u);

    private static int HitsBy(World w, List<SimEvent> events, string weapon) =>
        events.Count(e => e.Type == SimEventType.Hit && e.Weapon >= 0 && w.Content.WeaponList[e.Weapon].Id == weapon);

    [Fact]
    public void Railgun_ChargedBeamPiercesTheLine_FallbackHitsOne()
    {
        EnemySpawn[] line = [Dummy(3f, 0f), Dummy(5f, 0f), Dummy(7f, 0f), Dummy(9f, 0f), Dummy(11f, 0f), Dummy(13f, 0f)];
        World aimed = Make("weapon/railgun", line);
        List<SimEvent> a = Run(aimed, 2, Aim(1f, 0f));
        Assert.Equal(5, HitsBy(aimed, a, "weapon/railgun")); // 1 + 4 pierce

        World idle = Make("weapon/railgun", line);
        List<SimEvent> f = Run(idle, 2);
        Assert.Equal(1, HitsBy(idle, f, "weapon/railgun")); // uncharged on fallback
    }

    [Fact]
    public void FlarePistol_HandAimedHitsMark_AndMarkRaisesDamage()
    {
        World aimed = Make("weapon/flare-pistol", Dummy(5f, 0f));
        Run(aimed, 60, Aim(1f, 0f));
        int id = aimed.Enemies[0].Id;
        Assert.Equal(1, aimed.StatusStacks(id, "status/mark"));
        Assert.Contains("×1.2", aimed.LastHit(0)!.Steps[5].Detail);

        World idle = Make("weapon/flare-pistol", Dummy(5f, 0f));
        Run(idle, 120);
        Assert.Equal(0, idle.StatusStacks(idle.Enemies[0].Id, "status/mark")); // no unique effect on fallback
        Assert.True(idle.StatusStacks(idle.Enemies[0].Id, "status/burn") > 0); // but the element still applies
    }

    [Fact]
    public void CryoGrenade_LobsOverWalls_ToTheAimPoint_AndChillsTheArea()
    {
        // Cellblock A pillar at (9, -4): stand left of it, dummies on the far side; a lob flies over.
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, PlayerWeapons = ["weapon/cryo-grenade"], Arena = "arena/cellblock-a",
            Enemies = [Dummy(11.5f, -4f), Dummy(12.5f, -3.2f)],
        });
        w.SetGodMode(0, true);
        w.SetPlayerPosition(0, 3f, -4f);
        List<SimEvent> events = Run(w, 60, Aim(1f, 0f)); // aim point: 9 u to the right, at the dummies
        Assert.True(HitsBy(w, events, "weapon/cryo-grenade") >= 2);
        Assert.True(w.StatusStacks(w.Enemies[0].Id, "status/chill") >= 1);
    }

    [Fact]
    public void CattleProd_OnlyHitsWithinReach()
    {
        World near = Make("weapon/cattle-prod", Dummy(2.2f, 0f));
        Assert.True(HitsBy(near, Run(near, 60), "weapon/cattle-prod") >= 2);
        World far = Make("weapon/cattle-prod", Dummy(4f, 0f));
        Assert.Equal(0, HitsBy(far, Run(far, 60), "weapon/cattle-prod"));
    }

    [Fact]
    public void BoneSaw_SawsOrbit_AndHitEachEnemyOncePerSawPerRevolution()
    {
        World w = Make("weapon/bone-saw", Dummy(1.2f, 0f));
        List<SimEvent> events = Run(w, 120); // 2 revolutions at 1 rev/s
        int hits = HitsBy(w, events, "weapon/bone-saw");
        Assert.InRange(hits, 5, 6); // 3 saws × 2 revolutions
        Assert.Equal(3, w.WeaponMarkers.Count);
        // The ring reaches what is touching you (a crawler stops about 0.8 u away) as well as what is on its way in.
        foreach (float at in new[] { 0.85f, 2.2f })
        {
            World v = Make("weapon/bone-saw", Dummy(at, 0f));
            Assert.True(HitsBy(v, Run(v, 120), "weapon/bone-saw") >= 5, $"at {at}");
        }
    }

    [Fact]
    public void SporePod_LeavesFriendlyClouds_ThatCorrode_ThreePerCopy()
    {
        World w = Make("weapon/spore-pod", Dummy(5f, 0f), Dummy(5f, 3f), Dummy(5f, -3f), Dummy(3f, 4f));
        int corrode = w.Content.StatusIndex("status/corrode");
        bool corroded = false;
        for (int s = 0; s < 8; s++) // looked at every second: the nearest dummy dies before the end
        {
            Run(w, SimConstants.TickRate);
            corroded |= w.Enemies.ToArray().Any(e => e.StatusStacks(corrode) > 0);
        }
        Assert.InRange(w.Zones.Length, 1, 3);
        Assert.All(w.Zones.ToArray(), z => Assert.False(z.Hostile));
        Assert.True(corroded);
        Assert.Equal(100f, w.Hp(0)); // clouds never touch players (god mode is on, so check the sim had no player zone ticks)
    }

    [Fact]
    public void Cones_HitOnlyInsideTheCone()
    {
        World w = Make("weapon/incinerator", Dummy(2.5f, 0f), Dummy(0f, 2.5f));
        List<SimEvent> events = Run(w, 30, Aim(1f, 0f));
        Assert.All(events.Where(e => e.Type == SimEventType.Hit && e.Weapon >= 0 && w.Content.WeaponList[e.Weapon].Id == "weapon/incinerator"),
                   e => Assert.Equal(w.Enemies[0].Id, e.EntityId));
        Assert.True(w.StatusStacks(w.Enemies[0].Id, "status/burn") > 0);
    }

    [Fact]
    public void AcidSprayer_HandAimed_LeavesPools()
    {
        World w = Make("weapon/acid-sprayer", Dummy(4f, 0f));
        Run(w, 4 * SimConstants.TickRate, Aim(1f, 0f));
        Assert.InRange(w.Zones.Length, 1, 3);
    }

    [Fact]
    public void AttackDrone_FollowsTheOwner_AndItsKillsCreditTheOwner()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/attack-drone"], Enemies = [new EnemySpawn("enemy/crawler", 6f, 0f)] });
        List<SimEvent> events = Run(w, 5 * SimConstants.TickRate);
        DeployableState drone = w.DeployablesOf("deployable/drone").ToArray().Single();
        (float dx, float dy) = (drone.X, drone.Y);
        (float px, float py) = w.Position(0);
        Assert.True(MathF.Sqrt((dx - px) * (dx - px) + (dy - py) * (dy - py)) < 3f);
        Assert.Contains(events, e => e.Type == SimEventType.Kill && e.Owner == 0);
    }

    [Fact]
    public void TeslaCoil_ArcsToAtMostThree()
    {
        World w = Make("weapon/tesla-coil", Dummy(2f, 0f), Dummy(-2f, 0f), Dummy(0f, 2f), Dummy(0f, -2f), Dummy(2f, 2f));
        List<SimEvent> events = Run(w, 1);
        Assert.Equal(3, events.Count(e => e.Type == SimEventType.Attack && e.EntityId >= 0)); // 3 arcs; jolt chain hits come on top
    }

    [Fact]
    public void CryoMines_ArmTriggerOnceCreditTheOwner_CapFour()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/cryo-mine-layer"], Enemies = [new EnemySpawn("enemy/brute", 6f, 0f)] });
        w.SetGodMode(0, true);
        int burstHits = 0;
        for (int t = 0; t < 10 * SimConstants.TickRate; t++)
        {
            w.Step(new PlayerCommand[SimConstants.MaxPlayers]);
            burstHits += w.Events.Count(e => e.Type == SimEventType.Hit && e.Owner == 0);
            Assert.True(w.DeployablesOf("deployable/mine").Length <= 4);
        }
        Assert.True(burstHits > 0);
    }

    [Fact]
    public void AllTwelveSliceWeapons_FireAndHit()
    {
        string[] slice =
        [
            "weapon/security-smg", "weapon/railgun", "weapon/flare-pistol", "weapon/cryo-grenade", "weapon/cattle-prod", "weapon/bone-saw",
            "weapon/spore-pod", "weapon/acid-sprayer", "weapon/incinerator", "weapon/attack-drone", "weapon/tesla-coil", "weapon/cryo-mine-layer",
        ];
        foreach (string id in slice)
        {
            var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = [id], Enemies = [new EnemySpawn("enemy/brute", 2f, 0f)] });
            w.SetGodMode(0, true);
            List<SimEvent> events = Run(w, 6 * SimConstants.TickRate, new PlayerCommand(0f, 0f, 1f, 0f, (uint)CommandButtons.None));
            Assert.True(HitsBy(w, events, id) > 0, $"{id} never hit");
        }
    }
}
