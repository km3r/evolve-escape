using System;
using System.Collections.Generic;
using System.Linq;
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
    private readonly List<ActionRecord> _actions = [];
    private bool _started;
    private int _order;

    public void RecordConsole(int tick, string line) => _console.Add(new ConsoleCommand(tick, line, _order++));

    public void RecordAction(int tick, in Runs.BreakCommand c) => _actions.Add(new ActionRecord(tick, c.Slot, c.Action, c.Target, c.Index, _order++));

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
        SimVersion = SimConstants.SimVersion,
        Setup = setup,
        EndTick = endTick,
        Commands = [.. _changes],
        Checkpoints = [.. _checkpoints],
        Console = [.. _console],
        Actions = [.. _actions],
        Note = note,
    };
}

/// <summary>Turns a replay's command changes back into per-tick commands.</summary>
public sealed class CommandStream
{
    private readonly List<CommandChange> _changes;
    // Console lines and break actions, in the order they happened (by tick, then order).
    private List<(int Tick, int Order, string? Line, ActionRecord? Action)> _between = [];
    private readonly PlayerCommand[] _current = new PlayerCommand[SimConstants.MaxPlayers];
    private int _next, _nextBetween;

    public CommandStream(ReplayData replay)
    {
        _changes = [.. replay.Commands];
        _changes.Sort((a, b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) : a.Slot.CompareTo(b.Slot));
        foreach (ConsoleCommand c in replay.Console) _between.Add((c.Tick, c.Order, c.Line, null));
        foreach (ActionRecord a in replay.Actions) _between.Add((a.Tick, a.Order, null, a));
        // OrderBy is stable: old replays (order 0 everywhere, console only) keep their recorded order.
        _between = [.. _between.OrderBy(x => x.Tick).ThenBy(x => x.Order)];
    }

    /// <summary>Run the console lines and break actions recorded for the world's current tick, then step it with the recorded commands.</summary>
    public void Step(World world, PlayerCommand[] commands)
    {
        while (_nextBetween < _between.Count && _between[_nextBetween].Tick <= world.Tick)
        {
            var b = _between[_nextBetween++];
            if (b.Line != null) DebugConsole.Execute(world, b.Line);
            else world.Act(b.Action!.ToCommand());
        }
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
