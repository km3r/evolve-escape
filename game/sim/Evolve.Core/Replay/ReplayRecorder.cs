using System;
using System.Collections.Generic;
using Evolve.Core.Debug;
using Evolve.Core.Simulation;

namespace Evolve.Core.Replay;

/// <summary>Records command changes and checkpoint hashes while a world runs.</summary>
public sealed class ReplayRecorder
{
    private readonly PlayerCommand[] _last = new PlayerCommand[SimConstants.MaxPlayers];
    private readonly List<CommandChange> _changes = [];
    private readonly List<Checkpoint> _checkpoints = [];
    private readonly List<ConsoleCommand> _console = [];
    private bool _started;

    public void RecordConsole(int tick, string line) => _console.Add(new ConsoleCommand(tick, line));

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
        Console = [.. _console],
        Note = note,
    };
}

/// <summary>Turns a replay's command changes back into per-tick commands.</summary>
public sealed class CommandStream
{
    private readonly List<CommandChange> _changes;
    private readonly List<ConsoleCommand> _console;
    private readonly PlayerCommand[] _current = new PlayerCommand[SimConstants.MaxPlayers];
    private int _next, _nextConsole;

    public CommandStream(ReplayData replay)
    {
        _changes = [.. replay.Commands];
        _changes.Sort((a, b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) : a.Slot.CompareTo(b.Slot));
        _console = [.. replay.Console];
        _console.Sort((a, b) => a.Tick.CompareTo(b.Tick)); // stable: same-tick lines keep their order
    }

    /// <summary>Run the console lines recorded for the world's current tick, then step it with the recorded commands.</summary>
    public void Step(World world, PlayerCommand[] commands)
    {
        while (_nextConsole < _console.Count && _console[_nextConsole].Tick <= world.Tick)
            DebugConsole.Execute(world, _console[_nextConsole++].Line);
        Fill(world.Tick, commands);
        world.Step(commands);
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
