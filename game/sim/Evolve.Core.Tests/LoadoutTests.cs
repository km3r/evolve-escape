using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 5: four weapon slots, each firing on its own cadence.</summary>
public class LoadoutTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    /// <summary>Four test weapons at 1, 2, 3 and 6 attacks per second, and an immobile target dummy.</summary>
    private static ContentSet Load()
    {
        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["weapons/a1.json"] = TempContent.Weapon("a1", aps: 1, range: 30),
            ["weapons/a2.json"] = TempContent.Weapon("a2", aps: 2, range: 30),
            ["weapons/a3.json"] = TempContent.Weapon("a3", aps: 3, range: 30),
            ["weapons/a6.json"] = TempContent.Weapon("a6", aps: 6, range: 30),
            ["weapons/a9.json"] = TempContent.Weapon("a9", aps: 9, range: 30),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", hp: 1000000),
        });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static WorldSetup Setup(params string[] loadout) => new()
    {
        PlayerCount = 1,
        PlayerWeapons = [loadout[0]],
        PlayerLoadouts = [loadout],
        Enemies = [new EnemySpawn("enemy/dummy", 6f, 0f)],
    };

    [Fact]
    public void FourWeapons_EachFireAtTheirOwnRate()
    {
        ContentSet c = Load();
        var w = new World(c, Setup("weapon/a1", "weapon/a2", "weapon/a3", "weapon/a6"));
        var shots = new Dictionary<string, int>();
        for (int t = 0; t < 10 * SimConstants.TickRate; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Shot)
                {
                    string id = c.WeaponList[e.Weapon].Id;
                    shots[id] = shots.GetValueOrDefault(id) + 1;
                }
        }
        Assert.InRange(shots["weapon/a1"], 10, 11);
        Assert.InRange(shots["weapon/a2"], 20, 21);
        Assert.InRange(shots["weapon/a3"], 30, 31);
        Assert.InRange(shots["weapon/a6"], 60, 61);
    }

    [Fact]
    public void HitsAndBreakdown_NameTheWeapon()
    {
        ContentSet c = Load();
        var w = new World(c, Setup("weapon/a1", "weapon/a6"));
        var hitWeapons = new HashSet<string>();
        for (int t = 0; t < 120; t++)
        {
            w.Step(Idle);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Hit) hitWeapons.Add(c.WeaponList[e.Weapon].Id);
        }
        Assert.Equal(["weapon/a1", "weapon/a6"], hitWeapons.Order());
        Assert.StartsWith("weapon/a", w.LastHitWeapon(0));
    }

    [Fact]
    public void FullLoadout_RefusesAFifthWeapon_AndChangesNothing()
    {
        ContentSet c = Load();
        var s = new RunSession(c, Setup("weapon/a1", "weapon/a2", "weapon/a3", "weapon/a6"));
        ulong before = s.World.ComputeHash();
        DebugResult r = s.Console("give weapon a9");
        Assert.False(r.Ok);
        Assert.Contains("no free weapon slot", r.Output);
        Assert.Equal(before, s.World.ComputeHash());
        Assert.Equal(4, s.World.WeaponCount(0));

        Assert.True(s.Console("drop weapon 2").Ok);
        Assert.Equal(["weapon/a1", "weapon/a3", "weapon/a6"], Enumerable.Range(0, 3).Select(i => s.World.WeaponId(0, i)));
        Assert.True(s.Console("give weapon a9").Ok);
        Assert.Equal("weapon/a9", s.World.WeaponId(0, 3));
        Assert.False(s.Console("drop weapon 7").Ok);
    }

    [Fact]
    public void TooManyStartingWeapons_IsRejected()
    {
        ContentSet c = Load();
        Assert.Throws<ArgumentException>(() => new World(c, Setup("weapon/a1", "weapon/a2", "weapon/a3", "weapon/a6", "weapon/a9")));
    }

    [Fact]
    public void MixedLoadouts_Replay()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup
        {
            PlayerCount = 2,
            PlayerWeapons = ["weapon/security-smg", "weapon/security-smg"],
            PlayerLoadouts = [["weapon/flare-pistol", "weapon/security-smg", "weapon/auto-shotgun"], ["weapon/auto-shotgun"]],
            Enemies = [.. Scenes.DemoScenes.Ring("enemy/crawler", 16, 7f)],
        });
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 600; t++)
        {
            if (t == 200) s.Console("give weapon flare-pistol 2");
            SkeletonInput.Fill(s.World.Tick, commands);
            s.Step(commands);
        }
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
