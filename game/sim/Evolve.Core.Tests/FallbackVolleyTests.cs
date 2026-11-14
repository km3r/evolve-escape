using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Simulation;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>C10 (combat-and-controls.md "Fallback read, second pass"): fallback volleys, the by-hand flag, the AimState event.</summary>
public class FallbackVolleyTests
{
    private static World Flare()
    {
        var w = new World(TestContent.Base, new WorldSetup { PlayerCount = 1, Seed = 3, PlayerWeapons = ["weapon/flare-pistol"] });
        w.SetGodMode(0, true);
        return w;
    }

    private static PlayerCommand[] Idle() => new PlayerCommand[SimConstants.MaxPlayers];

    [Fact]
    public void OnFallback_TheFlarePistol_FiresInPairs_AtTheSameAverageRate()
    {
        World w = Flare();
        var shots = new List<int>();
        for (int t = 0; t < 900; t++)
        {
            // Keep one target in range (respawn it when it dies), so the weapon never idles.
            if (!w.Enemies.ToArray().Any(e => !e.Dead)) w.SpawnEnemy("enemy/brute", 0f, 4f);
            w.Step(Idle());
            foreach (SimEvent e in w.Events)
                if (e.Type == SimEventType.Shot) { shots.Add(w.Tick); Assert.Equal(2f, e.Amount); Assert.Equal(0, e.Flags & SimEventFlags.ByHand); }
        }
        Assert.True(shots.Count >= 4);
        var gaps = shots.Zip(shots.Skip(1), (a, b) => b - a).ToList();
        Assert.Contains(6, gaps); // the volley's second shot
        var def = TestContent.Base.Weapon("weapon/flare-pistol");
        float interval = SimConstants.TickRate / (def.Stats.AttacksPerSecond * TestContent.Base.Combat.AimFallbackRate);
        float span = shots[^1] - shots[0];
        Assert.InRange(shots.Count - 1, span / interval - 1.5f, span / interval + 1.5f); // same average rate
    }

    [Fact]
    public void SwitchingToHandAim_RaisesAnAimStateEvent_AndFlagsHandShots()
    {
        World w = Flare();
        w.SpawnEnemy("enemy/brute", 0f, 4f);
        bool sawHand = false, sawEvent = false;
        for (int t = 0; t < 240; t++)
        {
            var cmds = Idle();
            if (t >= 60) cmds[0] = new PlayerCommand(0f, 0f, 0f, 1f, 0u); // aim up at it by hand
            w.Step(cmds);
            foreach (SimEvent e in w.Events)
            {
                if (e.Type == SimEventType.AimState && e.Amount == 1f) sawEvent = true;
                if (e.Type == SimEventType.Shot && (e.Flags & SimEventFlags.ByHand) != 0) { sawHand = true; Assert.Equal(1f, e.Amount); }
            }
        }
        Assert.True(sawEvent, "an AimState event when hand aim starts");
        Assert.True(sawHand, "hand-aimed shots carry the by-hand flag");
    }
}
