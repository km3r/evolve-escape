using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 6: aim states for aimed weapons (aiming, grace, focus, fallback) and the aimed-only effect flag.</summary>
public class AimTests
{
    private const string AimedTags = "\"mode:aimed\",\"family:firearm\",\"delivery:projectile\",\"tier:1\"";
    private const string HybridTags = "\"mode:hybrid\",\"family:firearm\",\"delivery:projectile\",\"tier:evolved\"";

    /// <summary>An aimed gun (6/s), an auto gun (6/s), a hybrid, an aimed gun with an aimed-only and a fallback-only effect, and a dummy.</summary>
    private static ContentSet Load()
    {
        using var temp = new TempContent();
        string effects = ",\"effects\":[" +
            "{\"on\":\"trigger:on-hit\",\"if\":{\"aimed\":true},\"do\":[{\"verb\":\"verb/apply-status\",\"status\":\"status/mark\"}]}," +
            "{\"on\":\"trigger:on-hit\",\"if\":{\"aimed\":false},\"do\":[{\"verb\":\"verb/apply-status\",\"status\":\"status/plain\"}]}]";
        temp.Pack("base", new()
        {
            ["registries/statuses.json"] = "{\"statuses\":[" +
                "{\"id\":\"status/mark\",\"display\":\"m\",\"maxStacks\":999,\"durationSeconds\":60}," +
                "{\"id\":\"status/plain\",\"display\":\"p\",\"maxStacks\":999,\"durationSeconds\":60}]}",
            ["weapons/aimed.json"] = TempContent.Weapon("aimed", tags: AimedTags, aps: 6, range: 30),
            ["weapons/auto.json"] = TempContent.Weapon("auto", aps: 6, range: 30),
            ["weapons/hybrid.json"] = TempContent.Weapon("hybrid", tags: HybridTags, aps: 6, range: 30),
            ["weapons/marker.json"] = TempContent.Weapon("marker", tags: AimedTags, aps: 6, range: 30, extra: effects),
            ["enemies/dummy.json"] = TempContent.Enemy("dummy", hp: 1000000),
        });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        return r.Content!;
    }

    private static World Make(ContentSet c, string weapon) => new(c, new WorldSetup
    {
        PlayerCount = 1,
        PlayerWeapons = [weapon],
        Enemies = [new EnemySpawn("enemy/dummy", 6f, 0f)], // to the right
    });

    private static PlayerCommand Cmd(float ax = 0f, float ay = 0f, bool fire = false) =>
        new(0f, 0f, ax, ay, fire ? (uint)CommandButtons.Fire : 0u);

    private static (int Shots, List<(float X, float Y)> Dirs) Run(World w, int ticks, Func<int, PlayerCommand> command)
    {
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int shots = 0;
        var dirs = new List<(float, float)>();
        for (int t = 0; t < ticks; t++)
        {
            commands[0] = command(t);
            w.Step(commands);
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Shot) shots++;
            for (int i = 0; i < w.WeaponCount(0); i++)
                if (w.Events.Any(e => e.Type == SimEventType.Shot)) dirs.Add((w.WeaponAt(0, i).AimX, w.WeaponAt(0, i).AimY));
        }
        return (shots, dirs);
    }

    [Fact]
    public void Aiming_FiresAtFullRate_FallbackAt45Percent()
    {
        ContentSet c = Load();
        (int aimed, _) = Run(Make(c, "weapon/aimed"), 600, _ => Cmd(1f, 0f));
        (int idle, _) = Run(Make(c, "weapon/aimed"), 600, _ => Cmd());
        Assert.InRange(aimed, 59, 61);
        Assert.InRange(idle, 26, 28); // 6/s × 0.45 × 10 s
        Assert.Equal(AimState.Fallback, Make(c, "weapon/aimed").Aim(0));
    }

    [Fact]
    public void AutoWeapons_IgnoreTheStick()
    {
        ContentSet c = Load();
        (int idle, _) = Run(Make(c, "weapon/auto"), 600, _ => Cmd());
        (int aimed, _) = Run(Make(c, "weapon/auto"), 600, _ => Cmd(0f, 1f));
        Assert.Equal(idle, aimed);
        Assert.InRange(idle, 59, 61);
    }

    [Fact]
    public void AimingFiresAlongTheStick_EvenWithNoTargetThere()
    {
        World w = Make(Load(), "weapon/aimed");
        (int shots, var dirs) = Run(w, 60, _ => Cmd(0f, 1f)); // straight up; the dummy is to the right
        Assert.InRange(shots, 6, 7); // 1 s at 6/s
        Assert.All(dirs, d => Assert.Equal((0f, 1f), d));
        Assert.Equal(AimState.Aiming, w.Aim(0));
    }

    [Fact]
    public void Focus_KeepsTheLastDirection_WhileRtIsHeld()
    {
        World w = Make(Load(), "weapon/aimed");
        Run(w, 10, _ => Cmd(0f, 1f));                    // aim up
        (_, var dirs) = Run(w, 120, _ => Cmd(fire: true)); // let go of the stick, hold RT
        Assert.Equal(AimState.Focus, w.Aim(0));
        Assert.All(dirs, d => Assert.Equal((0f, 1f), d)); // never retargets the dummy
    }

    [Fact]
    public void Grace_LastsTheDataTicks_ThenFallbackRetargets()
    {
        ContentSet c = Load();
        World w = Make(c, "weapon/aimed");
        Run(w, 10, _ => Cmd(0f, 1f));
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 1; t <= c.Combat.AimGraceTicks; t++)
        {
            w.Step(commands);
            Assert.Equal(AimState.Grace, w.Aim(0));
        }
        w.Step(commands);
        Assert.Equal(AimState.Fallback, w.Aim(0));
        (_, var dirs) = Run(w, 60, _ => Cmd());
        Assert.Contains(dirs, d => d.X > 0.99f); // fallback aims at the dummy on the right
    }

    [Fact]
    public void AimedOnlyEffects_SkipFallbackShots()
    {
        ContentSet c = Load();
        World aimed = Make(c, "weapon/marker");
        Run(aimed, 120, _ => Cmd(1f, 0f));
        int dummy = aimed.Enemies[0].Id;
        Assert.True(aimed.StatusStacks(dummy, "status/mark") > 0);
        Assert.Equal(0, aimed.StatusStacks(dummy, "status/plain"));

        World idle = Make(c, "weapon/marker");
        Run(idle, 120, _ => Cmd());
        Assert.Equal(0, idle.StatusStacks(idle.Enemies[0].Id, "status/mark"));
        Assert.True(idle.StatusStacks(idle.Enemies[0].Id, "status/plain") > 0);
    }

    [Fact]
    public void Hybrid_AlwaysFiresItsAutoPart_AndCountsAsAimedWhileAiming()
    {
        ContentSet c = Load();
        (int idle, _) = Run(Make(c, "weapon/hybrid"), 600, _ => Cmd());
        Assert.InRange(idle, 59, 61); // no fallback penalty for hybrids
        World w = Make(c, "weapon/hybrid");
        Run(w, 5, _ => Cmd(0f, 1f));
        Assert.Contains(w.Projectiles.ToArray(), p => p.Aimed && p.VX > 0f); // aimed bonus, auto-targeted part
    }

    [Fact]
    public void KeyboardMouse_WithoutFireHeld_IsOnFallback()
    {
        PlayerCommand noFire = InputMapping.FromKeyboardMouse(new DeviceState { CursorDirX = 0f, CursorDirY = 1f, CursorValid = true });
        PlayerCommand fire = InputMapping.FromKeyboardMouse(new DeviceState { CursorDirX = 0f, CursorDirY = 1f, CursorValid = true, MouseFire = true });
        World a = Make(Load(), "weapon/aimed"), b = Make(Load(), "weapon/aimed");
        Run(a, 30, _ => noFire);
        Run(b, 30, _ => fire);
        Assert.Equal(AimState.Fallback, a.Aim(0));
        Assert.Equal(AimState.Aiming, b.Aim(0));
    }

    [Fact]
    public void PadDeadzone_ComesFromData()
    {
        float dz = TestContent.Base.Combat.AimDeadzone;
        Assert.Equal(0f, InputMapping.FromPad(new DeviceState { RightX = dz * 0.9f }, dz).AimX);
        Assert.NotEqual(0f, InputMapping.FromPad(new DeviceState { RightX = dz * 1.1f }, dz).AimX);
    }
}
