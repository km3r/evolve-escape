using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 20: Cryo Failure's element fill, deep chill and long freeze (cryo-failure.md).</summary>
public class CryoFailureTests
{
    private static World Make(string character, string[] loadout, float x = 3f)
    {
        var w = new World(TestContent.Base, new WorldSetup
        {
            PlayerCount = 1, PlayerCharacters = [character], PlayerLoadouts = [loadout], Enemies = [new EnemySpawn("enemy/sentry", x, 0f)],
        });
        w.SetGodMode(0, true);
        return w;
    }

    private static int Weapon(string id) => TestContent.Base.WeaponList.Select((w, i) => (w.Id, i)).Single(p => p.Id == id).i;

    [Fact]
    public void ElementlessWeapons_TakeCryo_NativeElementsStay()
    {
        World w = Make("character/cryo-failure", ["weapon/security-smg", "weapon/cattle-prod"]);
        Assert.Equal("element:cryo", w.WeaponElement(0, Weapon("weapon/security-smg"))!.Tag);
        Assert.NotEqual("element:cryo", w.WeaponElement(0, Weapon("weapon/cattle-prod"))!.Tag);
        Assert.Contains("element:cryo", w.EffectiveTags(0, Weapon("weapon/security-smg")));

        World baseline = Make("character/baseline", ["weapon/security-smg"]);
        Assert.Null(baseline.WeaponElement(0, Weapon("weapon/security-smg")));
    }

    [Fact]
    public void FilledSmg_Chills_WithTheExtraStack()
    {
        World w = Make("character/cryo-failure", ["weapon/security-smg"]);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int id = w.Enemies[0].Id;
        for (int t = 0; t < 120 && w.StatusStacks(id, "status/chill") == 0; t++) w.Step(commands);
        Assert.Equal(2, w.StatusStacks(id, "status/chill")); // 1 per hit + 1 deep chill
    }

    [Fact]
    public void NativeShockWeapon_DoesNotChill()
    {
        World w = Make("character/cryo-failure", ["weapon/cattle-prod"], x: 2f);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 120; t++) w.Step(commands);
        Assert.Equal(0, w.StatusStacks(w.Enemies[0].Id, "status/chill"));
        Assert.True(w.StatusStacks(w.Enemies[0].Id, "status/jolt") > 0);
    }

    [Fact]
    public void Freeze_Lasts30PercentLonger()
    {
        int Freeze(string character, string weapon)
        {
            World w = Make(character, [weapon]);
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            int max = 0;
            for (int t = 0; t < 10 * SimConstants.TickRate && max == 0; t++)
            {
                w.Step(commands);
                if (w.Enemies.Length > 0) max = Math.Max(max, w.Enemies[0].FrozenTicks);
            }
            return max;
        }
        var freeze = (Effects.FreezeParams)TestContent.Base.StatusLogic(TestContent.Base.StatusIndex("status/chill"))!.Params;
        int baseline = (int)MathF.Round(freeze.FreezeSeconds * SimConstants.TickRate);
        int cryo = Freeze("character/cryo-failure", "weapon/security-smg");
        Assert.Equal((int)MathF.Round(baseline * 1.3f), cryo);
    }

    [Fact]
    public void CryoFailure_DealsLessDamage()
    {
        World w = Make("character/cryo-failure", ["weapon/security-smg"]);
        Assert.Equal(-0.12f, w.DamageModifiers(0).Increased, 4);
    }
}
