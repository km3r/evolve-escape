using Evolve.Core.Input;
using Evolve.Core.Simulation;

namespace Evolve.Core.Tests;

public class InputTests
{
    private static readonly DeviceId Pad0 = DeviceId.Pad(0), Pad1 = DeviceId.Pad(1), Pad2 = DeviceId.Pad(2), Pad3 = DeviceId.Pad(3);

    [Fact]
    public void PadLayout_MatchesQ055()
    {
        var s = new DeviceState { LeftTrigger = 1f, RightTrigger = 0.9f, LeftBumper = true, RightBumper = true };
        var b = (CommandButtons)InputMapping.FromPad(s).Buttons;
        Assert.Equal(CommandButtons.Dash | CommandButtons.Fire | CommandButtons.Interact | CommandButtons.Reserved, b);
        Assert.Equal(CommandButtons.None, (CommandButtons)InputMapping.FromPad(new DeviceState { LeftTrigger = 0.3f }).Buttons);
    }

    [Fact]
    public void PadSticks_ApplyDeadzones()
    {
        PlayerCommand small = InputMapping.FromPad(new DeviceState { LeftX = 0.1f, RightX = 0.2f });
        Assert.Equal((0f, 0f), (small.MoveX, small.MoveY));
        Assert.Equal((0f, 0f), (small.AimX, small.AimY)); // idle aim → auto fallback in the sim

        PlayerCommand full = InputMapping.FromPad(new DeviceState { LeftX = 1f, RightY = 0.8f });
        Assert.Equal(1f, full.MoveX, 3);
        Assert.Equal(0.8f, full.AimY, 3);
    }

    [Fact]
    public void KeyboardMouse_AimsOnlyWhileFireIsHeld()
    {
        var notFiring = new DeviceState { CursorValid = true, CursorDirX = 1f, CursorDirY = 0f };
        PlayerCommand idle = InputMapping.FromKeyboardMouse(notFiring);
        Assert.Equal((0f, 0f), (idle.AimX, idle.AimY));
        Assert.False(((CommandButtons)idle.Buttons).HasFlag(CommandButtons.Fire));

        PlayerCommand firing = InputMapping.FromKeyboardMouse(notFiring with { MouseFire = true });
        Assert.Equal((1f, 0f), (firing.AimX, firing.AimY));
        Assert.True(((CommandButtons)firing.Buttons).HasFlag(CommandButtons.Fire));
    }

    [Fact]
    public void KeyboardDiagonal_IsNormalized()
    {
        PlayerCommand c = InputMapping.FromKeyboardMouse(new DeviceState { Up = true, Right = true });
        Assert.Equal(1f, c.MoveX * c.MoveX + c.MoveY * c.MoveY, 3);
    }

    [Fact]
    public void FifthDevice_CannotJoin()
    {
        var r = new SlotRouter();
        Assert.True(r.TryJoin(Pad0));
        Assert.True(r.TryJoin(Pad1));
        Assert.True(r.TryJoin(DeviceId.KeyboardMouse));
        Assert.True(r.TryJoin(Pad2));
        Assert.False(r.TryJoin(Pad3));
        Assert.Equal(4, r.JoinedCount);
        Assert.False(r.TryJoin(Pad0)); // already in
    }

    [Fact]
    public void PlayerCount_LocksAtRunStart()
    {
        var r = new SlotRouter();
        r.TryJoin(Pad0);
        r.TryJoin(Pad1);
        r.Leave(Pad0);
        Assert.True(r.Start());
        Assert.Equal(RouterPhase.Running, r.Phase);
        Assert.Equal(Pad1, r.DeviceInSlot(0)); // compacted to slot 0
        Assert.False(r.TryJoin(Pad2));
        Assert.False(r.Leave(Pad1));
        Assert.False(new SlotRouter().Start()); // can't start with nobody
    }

    [Fact]
    public void ContinueWithout_ReleasesTheDroppedSlot_AndEndsThePause()
    {
        // M5 Issue 8: after "continue without P2" the slot no longer holds the disconnect pause; P2's pad is free.
        var r = new SlotRouter();
        r.TryJoin(Pad0);
        r.TryJoin(Pad1);
        r.Start();
        r.DeviceDisconnected(Pad1);
        Assert.True(r.Paused);
        r.Release(1);
        Assert.False(r.Paused);
        Assert.Empty(r.DroppedSlots());
        r.DeviceConnected(Pad1);
        Assert.Equal(-1, r.SlotOf(Pad1)); // no rejoin
        Assert.Contains(r.Log, l => l.Contains("left the run"));
    }

    [Fact]
    public void UnplugMidRun_PausesUntilTheSamePadReconnects()
    {
        var r = new SlotRouter();
        r.TryJoin(Pad0);
        r.TryJoin(Pad1);
        r.Start();

        r.DeviceDisconnected(Pad1);
        Assert.True(r.Paused);
        r.DeviceConnected(Pad2); // a different pad doesn't resume
        Assert.True(r.Paused);
        r.DeviceConnected(Pad1);
        Assert.False(r.Paused);
        Assert.Contains(r.Log, l => l.Contains("paused"));
    }

    [Fact]
    public void UnplugWhileJoining_FreesTheSlot()
    {
        var r = new SlotRouter();
        r.TryJoin(Pad0);
        r.DeviceDisconnected(Pad0);
        Assert.Equal(0, r.JoinedCount);
        Assert.False(r.Paused);
    }

    [Fact]
    public void Gather_SendsNothingForEmptyOrDisconnectedSlots()
    {
        var r = new SlotRouter();
        r.TryJoin(Pad0);
        r.TryJoin(Pad1);
        r.Start();
        r.DeviceDisconnected(Pad1);
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        r.Gather(_ => new DeviceState { LeftX = 1f }, commands);
        Assert.True(commands[0].MoveX > 0.9f);
        Assert.Equal(PlayerCommand.None, commands[1]);
        Assert.Equal(PlayerCommand.None, commands[2]);
    }

    [Fact]
    public void CompactOnLeave_MovesLaterPlayersDown_WhileJoining()
    {
        var r = new SlotRouter { CompactOnLeave = true };
        r.TryJoin(Pad0);
        r.TryJoin(Pad1);
        r.TryJoin(Pad2);
        Assert.True(r.Leave(Pad0));
        Assert.Equal(Pad1, r.DeviceInSlot(0));
        Assert.Equal(Pad2, r.DeviceInSlot(1));
        Assert.Null(r.DeviceInSlot(2));
        r.DeviceDisconnected(Pad1);
        Assert.Equal(Pad2, r.DeviceInSlot(0));
        Assert.Equal(1, r.JoinedCount);
    }

    [Fact]
    public void ADroppedSlot_CanBeTakenOverByAFreeDevice()
    {
        var r = new SlotRouter();
        r.TryJoin(DeviceId.Pad(0));
        r.TryJoin(DeviceId.Pad(1));
        r.Start();
        r.DeviceDisconnected(DeviceId.Pad(1));
        Assert.True(r.Paused);
        Assert.Equal([1], r.DroppedSlots());
        Assert.False(r.TakeOver(1, DeviceId.Pad(0))); // already has a slot
        Assert.True(r.TakeOver(1, DeviceId.KeyboardMouse));
        Assert.False(r.Paused);
        Assert.Equal(DeviceId.KeyboardMouse, r.DeviceInSlot(1));
        Assert.False(r.TakeOver(0, DeviceId.Pad(5))); // P1 is connected
    }
}
