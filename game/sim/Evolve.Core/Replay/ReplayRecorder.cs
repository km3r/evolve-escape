using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;

namespace Evolve.Core.Replay;

/// <summary>Records command changes and checkpoint hashes while a world runs.</summary>
public sealed class ReplayRecorder
{
    private readonly PlayerCommand[] _last = new PlayerCommand[SimConstants.MaxPlayers];
    private readonly List<CommandChange> _changes = [];
    private readonly List<Checkpoint> _checkpoints = [];
    private bool _started;

    public void RecordCommands(int tick, ReadOnlySpan<PlayerCommand> commands)
    {
        for (int slot = 0; slot < SimConstants.MaxPlayers; slot++)
        {
            PlayerCommand c = commands[slot];
            if (_started && c == _last[slot]) continue;
            _changes.Add(new CommandChange(tick, slot, c.MoveX, c.MoveY, c.AimX, c.AimY, c.Buttons));
            _last[slot] = c;
        }
        _started = true;
    }

    public void RecordCheckpoint(int tick, ulong hash) => _checkpoints.Add(new Checkpoint(tick, hash.ToString("X16")));

    public ReplayData Build(string contentFingerprint, WorldSetup setup, int endTick, string? note = null) => new()
    {
        ContentFingerprint = contentFingerprint,
        Setup = setup,
        EndTick = endTick,
        Commands = [.. _changes],
        Checkpoints = [.. _checkpoints],
        Note = note,
    };
}

/// <summary>Turns a replay's command changes back into per-tick commands.</summary>
public sealed class CommandStream
{
    private readonly List<CommandChange> _changes;
    private readonly PlayerCommand[] _current = new PlayerCommand[SimConstants.MaxPlayers];
    private int _next;

    public CommandStream(ReplayData replay)
    {
        _changes = [.. replay.Commands];
        _changes.Sort((a, b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) : a.Slot.CompareTo(b.Slot));
    }

    /// <summary>Fill <paramref name="commands"/> with the commands for <paramref name="tick"/>. Ticks must be visited in order.</summary>
    public void Fill(int tick, Span<PlayerCommand> commands)
    {
        while (_next < _changes.Count && _changes[_next].Tick <= tick)
        {
            CommandChange c = _changes[_next++];
            _current[c.Slot] = c.ToCommand();
        }
        _current.CopyTo(commands);
    }
}
