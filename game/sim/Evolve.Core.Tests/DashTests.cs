using Evolve.Core.Content;
using Evolve.Core.Debug;
using Evolve.Core.Input;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M1 Issue 4: the universal dash (distance, i-frames, cooldown, walls) and hit vs zone damage.</summary>
public class DashTests
{
    private static readonly PlayerCommand[] Idle = new PlayerCommand[SimConstants.MaxPlayers];

    private static World Make(int players = 1, string? arena = null, string[]? items = null) => new(TestContent.Base, new WorldSetup
    {
        PlayerCount = players,
        PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray(),
        PlayerItems = items != null ? [items] : [],
        Arena = arena,
    });

    private static PlayerCommand Dash(float mx = 1f, float my = 0f) => new(mx, my, 0f, 0f, (uint)CommandButtons.Dash);
    private static PlayerCommand Walk(float mx = 1f, float my = 0f) => new(mx, my, 0f, 0f, 0u);

    private static void Step(World w, PlayerCommand c, int ticks = 1)
    {
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        commands[0] = c;
        for (int t = 0; t < ticks; t++) w.Step(commands);
    }

    [Fact]
    public void Dash_CoversItsDistance_InItsTicks()
    {
        World w = Make();
        CombatRulesDef rules = TestContent.Base.Combat;
        float x0 = w.Position(0).X;
        Step(w, Dash());
        Assert.True(w.IsDashing(0));
        Step(w, Walk(0f, 0f), rules.DashTicks - 1);
        Assert.False(w.IsDashing(0));
        Assert.Equal(x0 + rules.DashDistance, w.Position(0).X, 2);
    }

    [Fact]
    public void HitsDuringIFrames_DealNothing_AfterwardsTheyLand()
    {
        World w = Make();
        Step(w, Dash());
        Assert.True(w.IFrames(0) > 0);
        Assert.Equal(0f, w.DamagePlayer(0, 10f));
        Step(w, Walk(0f, 0f), TestContent.Base.Combat.DashIFrames + 1);
        Assert.Equal(0, w.IFrames(0));
        Assert.Equal(10f, w.DamagePlayer(0, 10f));
    }

    [Fact]
    public void Zones_StillHurtDuringIFrames()
    {
        World w = Make();
        Step(w, Dash());
        Assert.Equal(10f, w.DamagePlayer(0, 10f, kind: DamageKind.Zone));
    }

    [Fact]
    public void DashingAcrossAThinZone_CostsExactlyOneEntryTick()
    {
        World w = Make();
        w.AddZone(hostile: true, 1.5f, 0f, 0.5f, 3f, damage: 10f); // 1 u wide strip just ahead
        var hurt = new List<SimEvent>();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        commands[0] = Dash();
        for (int t = 0; t < 20; t++)
        {
            w.Step(commands);
            hurt.AddRange(w.Events.Where(e => e.Type == SimEventType.PlayerHurt));
            commands[0] = Walk(0f, 0f);
        }
        Assert.True(w.Position(0).X > 2.5f, "the dash should have carried the player through the strip");
        Assert.Single(hurt);
        Assert.Equal(90f, w.Hp(0));
    }

    [Fact]
    public void StandingInAZone_TicksEveryInterval()
    {
        World w = Make();
        w.AddZone(hostile: true, 0f, 0f, 2f, 2f, damage: 5f);
        int interval = TestContent.Base.Combat.ZoneIntervalTicks;
        Step(w, Walk(0f, 0f), interval * 3);
        Assert.Equal(100f - 5f * 3, w.Hp(0), 3); // entry, then every interval
    }

    [Fact]
    public void Dash_StopsAtWalls_AndAtTheCameraWall()
    {
        // Cellblock A: a pillar spans x -10..-8 at y 3..5. Dash from just right of it, leftwards.
        World w = Make(arena: "arena/cellblock-a");
        w.SetPlayerPosition(0, -6.9f, 4f);
        Step(w, Dash(-1f, 0f), 12);
        Assert.True(w.Position(0).X >= -8f + 0.5f - 0.01f, $"dashed into the pillar: x = {w.Position(0).X}");

        World pair = Make(players: 2);
        CameraRules camera = new(TestContent.Base.Camera);
        pair.SetPlayerPosition(0, -20f, 0f);
        pair.SetPlayerPosition(1, -20f + camera.WallWidth - 0.5f, 0f);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        commands[1] = Dash(1f, 0f);
        for (int t = 0; t < 12; t++) pair.Step(commands);
        Assert.True(pair.Position(1).X - pair.Position(0).X <= camera.WallWidth + 0.01f);
    }

    [Fact]
    public void Cooldown_FollowsTheStat_AndHoldingDoesntRepeat()
    {
        World plain = Make();
        int ticks = plain.DashCooldownTicks(0);
        Assert.Equal((int)(TestContent.Base.Combat.DashCooldownSeconds * SimConstants.TickRate), ticks);
        Step(plain, Dash(), ticks + 5); // held the whole time
        Assert.Equal(1, CountDashes(plain, ticks + 5));

        using var temp = new TempContent();
        temp.Pack("base", new()
        {
            ["items/boots.json"] = "{\"id\":\"item/boots\",\"display\":\"b\",\"modifiers\":[{\"stat\":\"stat/dash-cooldown\",\"op\":\"flat\",\"value\":0.5}]}",
            ["weapons/w.json"] = TempContent.Weapon("w"),
        });
        LoadResult r = temp.Load();
        Assert.True(r.Ok, r.Report.ToString());
        var fast = new World(r.Content!, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/w"], PlayerItems = [["item/boots"]] });
        Assert.Equal(ticks / 2, fast.DashCooldownTicks(0));

        static int CountDashes(World w, int ticks)
        {
            var fresh = new World(TestContent.Base, w.Setup);
            int n = 0;
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            commands[0] = Dash();
            for (int t = 0; t < ticks; t++)
            {
                fresh.Step(commands);
                n += fresh.Events.Count(e => e.Type == SimEventType.Dash);
            }
            return n;
        }
    }

    [Fact]
    public void AcidZoneFromTheConsole_Replays()
    {
        var s = new RunSession(TestContent.Base, new WorldSetup { PlayerCount = 1, PlayerWeapons = ["weapon/security-smg"] });
        DebugResult r = s.Console("zone acid 2 0 1 4 8");
        Assert.True(r.Ok, r.Output);
        Assert.False(s.Console("zone acid 2 0 -1 4").Ok);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        for (int t = 0; t < 120; t++)
        {
            commands[0] = t % 40 < 20 ? Walk(1f, 0f) : Walk(-1f, 0f);
            if (t == 30) commands[0] = Dash(-1f, 0f);
            s.Step(commands);
        }
        Assert.True(s.World.Hp(0) < 100f);
        ReplayVerifyResult v = ReplayVerifier.Verify(TestContent.Base, s.BuildReplay());
        Assert.True(v.Ok, v.ToString());
    }
}
