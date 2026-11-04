using Evolve.Core.Characters;
using Evolve.Core.Content;
using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 19: Overclocked's heat gauge (overclocked.md, interactions.md §5.11).</summary>
public class HeatGaugeTests
{
    private static readonly HeatGaugeParams P = new();
    private static readonly ICharacterMechanic Heat = new HeatGauge();

    private sealed class Ctx : ICharacterMechanicContext
    {
        public int Tick { get; set; }
        public int Slot => 0;
        public bool IsDashing { get; set; }
        public List<(int Tick, MechanicSignal Signal)> Signals { get; } = [];
        public void Signal(MechanicSignal signal) => Signals.Add((Tick, signal));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.45f, 0.25f)]
    [InlineData(0.9f, 0.5f)]
    [InlineData(0.99f, 0.5f)]
    public void FireRateBonus_ScalesLinearlyTo90Percent_ThenFlat(float heat, float bonus)
    {
        MechanicState s = MechanicState.Fresh;
        s.Gauge = heat;
        Assert.Equal(bonus, Heat.AttackSpeedBonus(P, s), 4);
    }

    [Fact]
    public void World_FireRateFollowsHeat()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/overclocked"] });
        Assert.Equal(0f, w.AttackSpeed(0, 0), 4);
        w.SetMechanicGaugeForTest(0, 0.9f);
        Assert.Equal(0.5f, w.AttackSpeed(0, 0), 4);
    }

    [Fact]
    public void Warning_AlwaysRuns30FramesBeforeAVent_EvenWhenHeatJumpsTo100()
    {
        var c = new Ctx();
        MechanicState s = MechanicState.Fresh;
        c.Tick = 10;
        Heat.OnCycle(P, ref s, 0.01f, c); // a huge cycle: 0 → 100% at once
        Assert.True(s.Latched);
        for (int t = 10; t < 80; t++)
        {
            c.Tick = t;
            Heat.Tick(P, ref s, c);
        }
        int warn = c.Signals.Single(x => x.Signal == MechanicSignal.Warning).Tick;
        int vent = c.Signals.Single(x => x.Signal == MechanicSignal.ActiveStart).Tick;
        Assert.True(vent - warn >= 30, $"warning at {warn}, vent at {vent}");
    }

    [Fact]
    public void Vent_NeverStartsDuringADash_AndADashNeverCancelsIt()
    {
        var c = new Ctx();
        MechanicState s = MechanicState.Fresh;
        s.Gauge = 0.99f;
        Heat.OnCycle(P, ref s, 0.5f, c); // reaches 100%: latched at tick 0
        c.IsDashing = true;
        Heat.OnDash(P, ref s, c); // sheds heat, but the latch stays (G05)
        Assert.True(s.Latched);
        for (int t = 1; t <= 60; t++)
        {
            c.Tick = t;
            Heat.Tick(P, ref s, c);
            Assert.True(s.Active == 0, $"vent started at {t} during a dash");
        }
        c.IsDashing = false;
        c.Tick = 61;
        Heat.Tick(P, ref s, c);
        Assert.True(s.Active > 0); // first tick after the dash
    }

    [Fact]
    public void Vent_StopsWeaponsAndHalvesMove_ForAtMost45Frames_ThenCapsHeatFor300()
    {
        var c = new Ctx();
        MechanicState s = MechanicState.Fresh;
        s.Gauge = 1f;
        int ventStart = -1, ventEnd = -1;
        for (int t = 0; t < 1000; t++)
        {
            c.Tick = t;
            Heat.Tick(P, ref s, c);
            if (s.Active > 0)
            {
                Assert.True(Heat.WeaponsStopped(P, s));
                Assert.Equal(0.5f, Heat.MoveSpeedScale(P, s));
                if (ventStart < 0) ventStart = t;
            }
            else if (ventStart >= 0 && ventEnd < 0) ventEnd = t;
            if (ventEnd >= 0 && t - ventEnd < 300)
            {
                Heat.OnCycle(P, ref s, 0.01f, c); // try to overheat during the lockout
                Assert.True(s.Gauge <= P.LockoutCap + 1e-5f);
                Assert.False(s.Latched);
            }
        }
        Assert.InRange(ventEnd - ventStart, 1, 45);
    }

    [Fact]
    public void Overclocked_InAFight_WarnsVentsAndRecovers()
    {
        EnemySpawn[] dummies = Enumerable.Range(0, 8).Select(i => new EnemySpawn("enemy/sentry", 3f + i % 4, -2f + i / 4 * 4f)).ToArray();
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, PlayerCharacters = ["character/overclocked"], Enemies = dummies,
            PlayerLoadouts = [["weapon/security-smg", "weapon/flare-pistol", "weapon/tesla-coil", "weapon/cattle-prod"]],
        });
        w.SetGodMode(0, true);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int warn = -1, vent = -1, ventEnd = -1, shotsInVent = 0;
        for (int t = 0; t < 40 * SimConstants.TickRate && ventEnd < 0; t++)
        {
            w.Step(commands);
            foreach (SimEvent e in w.Events)
            {
                if (e.Type == SimEventType.Mechanic && (MechanicSignal)(int)e.Amount == MechanicSignal.Warning && warn < 0) warn = w.Tick;
                if (e.Type == SimEventType.Mechanic && (MechanicSignal)(int)e.Amount == MechanicSignal.ActiveStart) vent = w.Tick;
                if (e.Type == SimEventType.Mechanic && (MechanicSignal)(int)e.Amount == MechanicSignal.ActiveEnd) ventEnd = w.Tick;
                if (e.Type == SimEventType.Shot && vent >= 0 && ventEnd < 0) shotsInVent++;
            }
        }
        Assert.True(vent > 0, "never vented");
        Assert.True(vent - warn >= 30);
        Assert.InRange(ventEnd - vent, 1, 45);
        Assert.Equal(0, shotsInVent);
        Assert.Equal(0.3f, w.MechanicView(0)!.Value.Gauge, 2);
    }

    [Fact]
    public void IdleSawRing_AddsNoHeat()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerCharacters = ["character/overclocked"], PlayerLoadouts = [["weapon/bone-saw"]] });
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 300; t++) w.Step(commands);
        Assert.Equal(0f, w.MechanicView(0)!.Value.Gauge);

        var busy = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, PlayerCharacters = ["character/overclocked"], PlayerLoadouts = [["weapon/bone-saw"]], Enemies = [new EnemySpawn("enemy/sentry", 1.2f, 0f)],
        });
        busy.SetGodMode(0, true);
        for (int t = 0; t < 300; t++) busy.Step(commands);
        Assert.True(busy.MechanicView(0)!.Value.Gauge > 0f); // a revolution that hits is a cycle
    }

    [Fact]
    public void BadHeatParams_AreErrors()
    {
        using var c = new TempContent().Pack("p", new()
        {
            ["weapons/w.json"] = TempContent.Weapon("w"),
            ["characters/hot.json"] = "{\"id\":\"character/hot\",\"display\":\"Hot\",\"role\":\"damage\",\"startingWeapons\":[\"weapon/w\"],"
                + "\"mechanic\":{\"use\":\"mechanic/heat-gauge\",\"params\":{\"ventTicks\":60,\"warnMinTicks\":10}}}",
            ["characters/cold.json"] = "{\"id\":\"character/cold\",\"display\":\"Cold\",\"role\":\"damage\",\"startingWeapons\":[\"weapon/w\"],"
                + "\"mechanic\":{\"use\":\"mechanic/nope\"}}",
        });
        string report = c.Load().Report.ToString();
        Assert.Contains("ventTicks", report);
        Assert.Contains("warnMinTicks", report);
        Assert.Contains("unknown mechanic 'mechanic/nope'", report);
    }
}
