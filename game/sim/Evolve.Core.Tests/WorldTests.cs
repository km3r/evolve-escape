using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

public class WorldTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static WorldSetup Solo(string weapon, params EnemySpawn[] enemies) => new()
    {
        PlayerCount = 1,
        PlayerWeapons = [weapon],
        Enemies = enemies,
    };

    /// <summary>Steps until a Kill event or the tick limit; returns the kill tick (or -1) and the event.</summary>
    private static (int Tick, SimEvent Kill) RunUntilKill(World world, int maxTicks = 600)
    {
        for (int t = 0; t < maxTicks; t++)
        {
            world.Step(Idle);
            foreach (SimEvent e in world.Events)
                if (e.Type == SimEventType.Kill) return (world.Tick, e);
        }
        return (-1, default);
    }

    [Fact]
    public void Smg_KillsCrawler_AndCreditsTheShooter()
    {
        var world = new World(TestContent.Base, Solo("weapon/security-smg", new EnemySpawn("enemy/crawler", 5f, 0f)));
        (int tick, SimEvent kill) = RunUntilKill(world);

        Assert.True(tick > 0, "the crawler should die");
        Assert.Equal(0, kill.Owner);
        Assert.Equal(0, world.Enemies.Length);
        // 20 HP / 4 damage = 5 hits at 6 shots/s, plus travel time: well under 2 s.
        Assert.InRange(tick, 30, 120);
    }

    [Fact]
    public void ChangingDamageInJson_ChangesTimeToKill_WithNoCodeChange()
    {
        int KillTick(float damage)
        {
            using var c = new TempContent().Pack("p", new()
            {
                ["weapons/gun.json"] = TempContent.Weapon("gun", damage: damage),
                ["enemies/dummy.json"] = TempContent.Enemy("dummy", hp: 40),
            });
            LoadResult r = c.Load();
            Assert.True(r.Ok, r.Report.ToString());
            var world = new World(r.Content!, Solo("weapon/gun", new EnemySpawn("enemy/dummy", 4f, 0f)));
            return RunUntilKill(world).Tick;
        }

        int weak = KillTick(4), strong = KillTick(8);
        Assert.True(weak > 0 && strong > 0);
        Assert.True(strong < weak, $"double damage should kill faster ({strong} vs {weak} ticks)");
    }

    [Fact]
    public void SecondWeapon_DefinedOnlyInData_Works()
    {
        var world = new World(TestContent.Base, Solo("weapon/auto-shotgun", new EnemySpawn("enemy/crawler", 4f, 0f)));
        Assert.True(RunUntilKill(world).Tick > 0, "the auto-shotgun (data only) should kill the crawler");
    }

    [Fact]
    public void EnemyOutOfRange_IsNotShot()
    {
        var world = new World(TestContent.Base, Solo("weapon/auto-shotgun", new EnemySpawn("enemy/crawler", 20f, 0f)));
        for (int t = 0; t < 120; t++) world.Step(Idle);
        Assert.Equal(0, world.Projectiles.Length);
        Assert.Equal(1, world.Enemies.Length);
    }

    [Fact]
    public void FourSlots_AlwaysExist_AndOnlyActiveOnesAct()
    {
        var world = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 2,
            PlayerWeapons = ["weapon/security-smg", "weapon/auto-shotgun"],
            Enemies = [new EnemySpawn("enemy/crawler", 0f, 4f)],
        });
        Assert.True(world.IsActive(0) && world.IsActive(1));
        Assert.False(world.IsActive(2) || world.IsActive(3));
        world.Step(Idle);
        Assert.All(world.Events.Where(e => e.Type == SimEventType.Shot), e => Assert.InRange(e.Owner, 0, 1));
        Assert.Throws<ArgumentException>(() => world.Step(new PlayerCommand[1]));
    }

    [Fact]
    public void UnknownWeaponInSetup_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new World(TestContent.Base, Solo("weapon/nope")));
    }

    [Fact]
    public void SkeletonInput_MovesPlayerOne()
    {
        var world = new World(TestContent.Base, Solo("weapon/security-smg"));
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < SimConstants.TickRate; t++)
        {
            SkeletonInput.Fill(world.Tick, commands);
            world.Step(commands);
        }
        Assert.InRange(world.Position(0).X, 5.9f, 6.1f);
    }
}
