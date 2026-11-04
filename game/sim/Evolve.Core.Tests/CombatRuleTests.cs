using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>QA-gap rules from combat-and-controls.md: dash buffer (G25), aim-state cooldown rescale (G08), contact grace (G12).</summary>
public class CombatRuleTests
{
    private static readonly PlayerCommand Dash = new(1f, 0f, 0f, 0f, (uint)CommandButtons.Dash);

    private static World Make(params EnemySpawn[] enemies) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Enemies = enemies });

    private static int DashesOver(World w, Func<int, PlayerCommand> input, int ticks)
    {
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        int dashes = 0;
        for (int t = 0; t < ticks; t++)
        {
            c[0] = input(t);
            w.Step(c);
            dashes += w.Events.Count(e => e.Type == SimEventType.Dash);
        }
        return dashes;
    }

    [Fact]
    public void DashPress_InTheLast6FramesOfCooldown_IsBuffered_EarlierIsDropped()
    {
        int cooldown = (int)MathF.Round(TestContent.Base.Combat.DashCooldownSeconds * SimConstants.TickRate);
        // Press at t=0 (dash), then a single-frame press 4 frames before ready: buffered → second dash.
        World late = Make();
        Assert.Equal(2, DashesOver(late, t => t == 0 || t == cooldown - 4 ? Dash : default, cooldown + 20));
        // A press 30 frames before ready is dropped.
        World early = Make();
        Assert.Equal(1, DashesOver(early, t => t == 0 || t == cooldown - 30 ? Dash : default, cooldown + 20));
    }

    [Fact]
    public void ContactGrace_CapsAPinnedPlayerAtOneContactHitPer10Frames()
    {
        EnemySpawn[] pile = Enumerable.Range(0, 6).Select(i => new EnemySpawn("enemy/crawler", 0.5f * MathF.Cos(i), 0.5f * MathF.Sin(i))).ToArray();
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/railgun"], Enemies = pile });
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        var hurtTicks = new List<int>();
        for (int t = 0; t < 60; t++)
        {
            w.Step(c);
            if (w.Events.Any(e => e.Type == SimEventType.PlayerHurt)) hurtTicks.Add(w.Tick);
            Assert.True(w.Events.Count(e => e.Type == SimEventType.PlayerHurt) <= 1);
        }
        Assert.NotEmpty(hurtTicks);
        for (int i = 1; i < hurtTicks.Count; i++) Assert.True(hurtTicks[i] - hurtTicks[i - 1] >= 10, $"hits at {hurtTicks[i - 1]} and {hurtTicks[i]}");
    }

    [Fact]
    public void StartingToAim_RescalesTheFallbackCooldown_SoItNeverWaitsItOut()
    {
        // Railgun on fallback fires, then the player starts aiming: the next shot comes at the full-rate cadence.
        World w = Make(new EnemySpawn("enemy/sentry", 5f, 0f));
        var c = new PlayerCommand[SimConstants.MaxPlayers];
        int firstShot = -1, secondShot = -1;
        for (int t = 0; t < 400 && secondShot < 0; t++)
        {
            c[0] = firstShot >= 0 ? new PlayerCommand(0f, 0f, 1f, 0f, 0u) : default;
            w.Step(c);
            if (!w.Events.Any(e => e.Type == SimEventType.Shot)) continue;
            if (firstShot < 0) firstShot = w.Tick;
            else secondShot = w.Tick;
        }
        float aps = TestContent.Base.Weapon("weapon/railgun").Stats.AttacksPerSecond;
        int full = (int)MathF.Ceiling(SimConstants.TickRate / aps), fallback = (int)MathF.Ceiling(full / TestContent.Base.Combat.AimFallbackRate);
        Assert.InRange(secondShot - firstShot, full - 2, full + 2);
        Assert.True(secondShot - firstShot < fallback);
    }
}
