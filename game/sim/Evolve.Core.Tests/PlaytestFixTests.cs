using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 playtest changes the user approved (C1, C2, BUG-0002; docs/playtests/2026-11-04-m1-debrief.md).</summary>
public class PlaytestFixTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    [Fact]
    public void C2_Dash_IsFourUnits_OverEightFrames()
    {
        Assert.Equal(4f, TestContent.Base.Combat.DashDistance);
        Assert.Equal(8, TestContent.Base.Combat.DashTicks);
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"] });
        (float x0, _) = w.Position(0);
        var dash = new PlayerCommand[SimConstants.MaxPlayers];
        dash[0] = new PlayerCommand(1f, 0f, 0f, 0f, (uint)Input.CommandButtons.Dash);
        w.Step(dash);
        for (int t = 0; t < 7; t++) w.Step(Idle);
        Assert.Equal(4f, w.Position(0).X - x0, 1);
    }

    private static int ZoneHits(World w, int enemy, int ticks)
    {
        int hits = 0;
        for (int t = 0; t < ticks; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Hit && e.EntityId == enemy) hits++;
        }
        return hits;
    }

    [Fact]
    public void Bug0002_OverlappingZonesFromOneCopy_TickOncePerInterval_TwoCopiesTickSeparately()
    {
        int spore = TestContent.Base.WeaponIndex("weapon/spore-pod");
        int interval = TestContent.Base.Combat.ZoneIntervalTicks;
        World one = new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/spore-pod", "weapon/spore-pod"]] });
        int a = one.SpawnEnemy("enemy/brute", 0f, 9f);
        for (int i = 0; i < 3; i++) one.AddWeaponZone(0, spore, 0f, 9f, 2f, 5f, 1f, 0, slot: 0); // 3 clouds, one copy
        int sameCopy = ZoneHits(one, a, interval * 2);

        World two = new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerLoadouts = [["weapon/spore-pod", "weapon/spore-pod"]] });
        int b = two.SpawnEnemy("enemy/brute", 0f, 9f);
        two.AddWeaponZone(0, spore, 0f, 9f, 2f, 5f, 1f, 0, slot: 0);
        two.AddWeaponZone(0, spore, 0f, 9f, 2f, 5f, 1f, 0, slot: 1); // the second copy
        int twoCopies = ZoneHits(two, b, interval * 2);

        Assert.Equal(2, sameCopy); // entry + one interval, not 3 × that
        Assert.Equal(2 * sameCopy, twoCopies);
    }

    [Fact]
    public void C1_FallbackKeepsItsTarget_UntilAThreatComesClose()
    {
        // Posts that don't move or die, and an aimed gun, so only the targeting rule decides.
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/gun.json"] = TempContent.Weapon("gun", damage: 0.01f, tags: "\"mode:aimed\",\"family:firearm\",\"delivery:projectile\",\"tier:1\"", range: 20, aps: 4),
            ["enemies/post.json"] = TempContent.Enemy("post", hp: 1e9f),
        });
        LoadResult r = c.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var w = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/gun"] });
        (float x, float y) = w.Position(0);
        int first = w.SpawnEnemy("enemy/post", x + 8f, y);
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(first, w.WeaponAt(0, 0).LockTarget);

        w.SpawnEnemy("enemy/post", x - 5f, y); // nearer, but outside the threat range: the lock holds
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(first, w.WeaponAt(0, 0).LockTarget);

        int threat = w.SpawnEnemy("enemy/post", x + 0.5f, y + 2f); // inside 2.75 u: switch
        for (int t = 0; t < 60; t++) w.Step(Idle);
        Assert.Equal(threat, w.WeaponAt(0, 0).LockTarget);
    }
}
