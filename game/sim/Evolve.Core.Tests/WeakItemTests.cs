using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Xunit;

namespace Evolve.Core.Tests;

/// <summary>The three reworked items of 2026-12-25: Power Cell, Culture Medium, Hot Mic.</summary>
public class WeakItemTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static RunSession Wave(int players, params string[] weapons)
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = weapons, Wave = "wave/cellblock-survive", Seed = 4 });
        for (int p = 0; p < players; p++) s.World.SetGodMode(p, true);
        return s;
    }

    private static float Speed(World w, int p) => w.EstimateDps(p, "weapon/security-smg", 1);

    [Fact]
    public void Power_Cell_charges_tech_weapons_over_twenty_seconds_and_no_others()
    {
        World w = Wave(1, "weapon/tesla-coil").World;
        w.GiveItem(0, "item/power-cell");
        float tech = w.EstimateDps(0, "weapon/tesla-coil", 1), gun = w.EstimateDps(0, "weapon/security-smg", 1);
        for (int t = 0; t < 10 * SimConstants.TickRate; t++) w.Step(Idle);
        Assert.InRange(w.EstimateDps(0, "weapon/tesla-coil", 1) / tech, 1.36f, 1.42f);
        for (int t = 0; t < 14 * SimConstants.TickRate; t++) w.Step(Idle);
        Assert.InRange(w.EstimateDps(0, "weapon/tesla-coil", 1) / tech, 1.79f, 1.81f); // full, and it stops there
        Assert.Equal(gun, w.EstimateDps(0, "weapon/security-smg", 1), 3);
    }

    [Fact]
    public void Items_with_a_filtered_buff_say_which_weapons_they_fit()
    {
        World w = Wave(1, "weapon/security-smg").World;
        ContentSet c = w.Content;
        Assert.Contains(w.Fits(0, [], c.Item("item/culture-medium").Effects, null), x => x.Kind == PairingKind.FitsNone);
        Assert.Contains(w.Fits(0, [], c.Item("item/relay-sight").Effects, null), x => x.Kind == PairingKind.Fits); // auto weapons
        Assert.Empty(w.Fits(0, [], c.Item("item/hot-mic").Effects, null)); // for every weapon
        w.AddWeapon(0, "weapon/spore-pod", 1);
        Assert.Contains(w.Fits(0, [], c.Item("item/culture-medium").Effects, null), x => x is { Kind: PairingKind.Fits, Count: 1, Of: 2 });
    }

    [Fact]
    public void Hot_Mic_speeds_up_the_team_in_range_and_two_of_them_dont_add_up()
    {
        World w = Wave(3, "weapon/security-smg", "weapon/security-smg", "weapon/security-smg").World;
        for (int p = 0; p < 2; p++)
        {
            w.GiveItem(p, "item/hot-mic");
            for (int i = 0; i < 25; i++) w.GiveItem(p, "item/scope-shard"); // crits nearly every shot
        }
        float before = Speed(w, 2);
        w.SpawnEnemy("enemy/brute", 0f, 4f, -1, 500f);
        float near = 0f, far = 0f;
        for (int t = 0; t < 6 * SimConstants.TickRate; t++)
        {
            w.SetPlayerPosition(0, 0f, 0f); w.SetPlayerPosition(1, 1f, 0f); w.SetPlayerPosition(2, 3f, 0f);
            w.Step(Idle);
            near = MathF.Max(near, Speed(w, 2) / before - 1f);
        }
        Assert.Equal(0.2f, near, 3); // four times 5%, from two owners
        for (int t = 0; t < 6 * SimConstants.TickRate; t++)
        {
            w.SetPlayerPosition(0, 0f, 0f); w.SetPlayerPosition(1, 1f, 0f); w.SetPlayerPosition(2, 15f, 0f);
            w.Step(Idle);
            far = Speed(w, 2) / before - 1f;
        }
        Assert.Equal(0f, far, 3); // out of range: it runs out
    }
}
