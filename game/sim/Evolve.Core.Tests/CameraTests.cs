using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

/// <summary>M0 Issue 9: camera framing between closest and max zoom, and the hard wall at max zoom.</summary>
public class CameraTests
{
    private static readonly CameraRules Rules = new(TestContent.Base.Camera);

    private static CameraPlayers Players(params (float X, float Y)[] positions)
    {
        var p = new CameraPlayers();
        for (int i = 0; i < positions.Length; i++) p.Set(i, positions[i].X, positions[i].Y);
        return p;
    }

    private static World MakeWorld(int players) =>
        new(TestContent.Base, new WorldSetup { PlayerCount = players, PlayerWeapons = Enumerable.Repeat("weapon/security-smg", players).ToArray() });

    private static PlayerCommand Move(float x, float y) => new(x, y, 0f, 0f, 0u);

    [Fact]
    public void PlayersTogether_UseClosestZoom()
    {
        CameraFrame f = Rules.Frame(Players((0f, 0f), (1f, 0f)));
        Assert.Equal(Rules.Def.MinSize, f.Size);
        Assert.False(f.AtMaxZoom);
    }

    [Fact]
    public void Spreading_ZoomsOut_UntilMaxZoom_AndNoFurther()
    {
        float previous = 0f;
        foreach (float spread in new[] { 10f, 25f, 35f, 60f, 100f })
        {
            CameraFrame f = Rules.Frame(Players((-spread / 2, 0f), (spread / 2, 0f)));
            Assert.True(f.Size >= previous);
            Assert.True(f.Size <= Rules.Def.MaxSize);
            previous = f.Size;
        }
        Assert.Equal(Rules.Def.MaxSize, previous);
        Assert.True(Rules.Frame(Players((-50f, 0f), (50f, 0f))).AtMaxZoom);
    }

    [Fact]
    public void MaxZoomFrame_IsAbout46By33()
    {
        Assert.Equal(46f, Rules.GroundWidth(Rules.Def.MaxSize), 0);
        Assert.Equal(33f, Rules.GroundDepth(Rules.Def.MaxSize), 0);
    }

    [Fact]
    public void AtMaxZoom_PlayerIsAtLeast48PxTall_At800p()
    {
        Assert.True(Rules.PlayerHeightPixels(Rules.Def.MaxSize, 800f) >= 48f);
    }

    [Fact]
    public void Wall_StopsAPlayerFromStretchingTheGroup()
    {
        World w = MakeWorld(2);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        commands[0] = Move(-1f, 0f);
        commands[1] = Move(1f, 0f);
        for (int t = 0; t < 600; t++) w.Step(commands);

        float spread = w.Position(1).X - w.Position(0).X;
        Assert.Equal(Rules.WallWidth, spread, 2);
        AssertInsideInsetFrame(w, 2);
    }

    [Fact]
    public void Wall_AlsoHoldsInDepth_WithFourPlayers()
    {
        World w = MakeWorld(4);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        commands[0] = Move(0f, -1f);
        commands[1] = Move(1f, 1f);
        commands[2] = Move(-1f, 1f);
        commands[3] = Move(0.3f, -1f);
        for (int t = 0; t < 600; t++) w.Step(commands);
        AssertInsideInsetFrame(w, 4);
    }

    [Fact]
    public void WalkingTogether_IsNeverBlocked()
    {
        World w = MakeWorld(2);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        commands[0] = commands[1] = Move(1f, 0f);
        float start = w.Position(0).X;
        for (int t = 0; t < 60; t++) w.Step(commands);
        Assert.Equal(start + 6f, w.Position(0).X, 2); // 6 u/s for 1 s
    }

    [Fact]
    public void PlayerAtTheWall_CanStillMoveInward()
    {
        World w = MakeWorld(2);
        w.SetPlayerPosition(0, -20f, 0f);
        w.SetPlayerPosition(1, -20f + Rules.WallWidth, 0f);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        commands[1] = Move(1f, 0f);
        w.Step(commands);
        Assert.Equal(-20f + Rules.WallWidth, w.Position(1).X, 3);
        commands[1] = Move(-1f, 0f);
        w.Step(commands);
        Assert.True(w.Position(1).X < -20f + Rules.WallWidth);
    }

    private static void AssertInsideInsetFrame(World w, int players)
    {
        CameraFrame f = w.CameraTarget;
        float halfW = f.Width / 2 * (1f - 2f * Rules.Def.WallInset) + 0.01f;
        float halfD = f.Depth / 2 * (1f - 2f * Rules.Def.WallInset) + 0.01f;
        for (int p = 0; p < players; p++)
        {
            (float x, float y) = w.Position(p);
            Assert.InRange(x, f.CenterX - halfW, f.CenterX + halfW);
            Assert.InRange(y, f.CenterY - halfD, f.CenterY + halfD);
        }
    }
}
