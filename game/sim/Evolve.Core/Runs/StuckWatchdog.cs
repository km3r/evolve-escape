using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>A wave or break where nothing moved forward for too long. <see cref="Slot"/> is the run slot (0-based),
/// <see cref="Replay"/> the saved replay (null when the sweep keeps no crash folder).</summary>
public sealed record StuckReport(int Tick, int Slot, string Wave, string Why, string? Replay)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"stuck at {Tick / (float)SimConstants.TickRate:0} s in {Wave} (slot {Slot + 1}): {Why}{(Replay != null ? $" (replay: {Replay})" : "")}");
}

/// <summary>How long the watchdog waits, in seconds. The defaults sit above the longest spells of healthy bot runs
/// (measured in <c>docs/qa/test-plans/0.2-rounded-set.md</c>).</summary>
/// <param name="Quiet">No progress and no fighting, or a break nobody leaves.</param>
/// <param name="Tried">No progress although someone was at the goal for this long in total (in the zone, or within <see cref="StuckWatchdog.Reach"/> of a target or boss).</param>
/// <param name="Static">No progress at all, whatever the players did: hurt bots flee from a goal for over a minute and a half.</param>
public sealed record StuckLimits(float Quiet = 30f, float Tried = 60f, float Static = 120f);

/// <summary>
/// The stuck-run watchdog (release-roadmap §5; 0.2 Issue 3): spots a wave that can't end, a boss that can't be hurt, or a
/// break nobody leaves, saves the replay and lets the run go on. It only reads the world, so a watched run plays exactly
/// like an unwatched one. Every wave has a hard limit, so a stuck wave doesn't hang a run, it fails it: without this, a
/// sweep only saw a lost wave.
/// <para>Progress means: the objective's own meter reaches a new best, a marked target or boss reaches a new low in HP, or a
/// boss enters a later phase. Kills don't count: a wave can feed enemies forever and still never end.</para>
/// </summary>
public sealed class StuckWatchdog(RunSession session, string? directory = null, StuckLimits? limits = null)
{
    /// <summary>Close enough to a target or a boss to be working on it: about a gun's range. A zone only counts from inside.</summary>
    public const float Reach = 10f;

    private readonly World _world = session.World;
    private readonly StuckLimits _limits = limits ?? new StuckLimits();
    private readonly List<StuckReport> _reports = [];
    private readonly Dictionary<int, (float Hp, int Phase)> _targets = [];
    private (int Slot, bool Break, bool Prep) _at = (-1, false, false);
    private string _wave = "", _line = "";
    private float _best;
    private int _movedTick, _foughtTick, _triedTicks;
    private bool _everMoved, _reported;

    public IReadOnlyList<StuckReport> Reports => _reports;

    /// <summary>Seconds since the goal moved, of those the ones spent at it, and since anything at all happened (for choosing the limits).</summary>
    public float StaticSeconds { get; private set; }
    public float TriedSeconds => _triedTicks / (float)SimConstants.TickRate;
    public float QuietSeconds { get; private set; }

    /// <summary>Call after every step.</summary>
    public void Observe()
    {
        RunView? run = _world.Run;
        bool inBreak = _world.InBreak;
        // A wave that ran into its hard limit without its goal ever moving, however short the limit is.
        if (!_at.Break && _at.Slot >= 0 && _world.WaveTimedOut && !_everMoved) Report($"the time ran out and the goal never moved, \"{_line}\"");
        if (run is { Phase: RunPhase.Won or RunPhase.Lost }) return;
        if (!inBreak && _world.Wave is not { Status: ObjectiveStatus.Running }) return; // a fixed scene, or a finished wave

        var at = (run?.WaveIndex ?? 0, inBreak, _world.IsPrepBreak);
        if (at != _at)
        {
            (_at, _wave, _movedTick, _foughtTick, _triedTicks, _everMoved, _reported) = (at, _world.Wave?.Id ?? "", _world.Tick, _world.Tick, 0, false, false);
            _targets.Clear();
            _best = MathF.Max(0f, _world.Wave?.Progress ?? 0f); // where it starts isn't progress (a fresh wave says -1, then 0)
        }
        if (!inBreak) // a break moves forward only by ending
        {
            _line = _world.Wave?.Text ?? "";
            if (Moved()) (_movedTick, _triedTicks, _everMoved) = (_world.Tick, 0, true);
            else if (AtTheGoal()) _triedTicks++;
            if (Fought()) _foughtTick = _world.Tick;
        }

        StaticSeconds = (_world.Tick - _movedTick) / (float)SimConstants.TickRate;
        QuietSeconds = (_world.Tick - Math.Max(_movedTick, _foughtTick)) / (float)SimConstants.TickRate;
        if (QuietSeconds >= _limits.Quiet) Report(inBreak ? "nobody leaves the break" : Why("and nobody is fighting"));
        else if (TriedSeconds >= _limits.Tried) Report(Why("though players are at it"));
        else if (StaticSeconds >= _limits.Static) Report(Why("though players fight on"));
    }

    /// <summary>The sweep gave up on a run that never ended (its time cap), though no single wave stood still for long.</summary>
    public void GaveUp() => Report("the run hit the sweep's time cap without ending");

    private bool Moved()
    {
        bool moved = false;
        if (_world.Wave is { Progress: var p } && p > _best) (_best, moved) = (p, true);
        foreach (BossBarView b in _world.BossBars) moved |= Further(b.EnemyId, b.Hp, b.Phase);
        if (_world.MarkedTargets.Count > 0)
            foreach (EnemyState e in _world.Enemies)
                if (_world.IsMarked(e.Id)) moved |= Further(e.Id, e.Dead ? 0f : e.Hp, 0);
        return moved;
    }

    /// <summary>A new low in HP or a later phase. Healing and losing it again isn't, nor is a target appearing.</summary>
    private bool Further(int id, float hp, int phase)
    {
        if (!_targets.TryGetValue(id, out (float Hp, int Phase) was))
        {
            _targets[id] = (hp, phase);
            return false;
        }
        if (hp >= was.Hp && phase <= was.Phase) return false;
        _targets[id] = (MathF.Min(hp, was.Hp), Math.Max(phase, was.Phase));
        return true;
    }

    /// <summary>Someone is where the work is: a goal zone, a marked target or a boss. A wave without such a place (a kill
    /// quota) is worked on anywhere.</summary>
    private bool AtTheGoal()
    {
        bool place = false;
        foreach (ObjectiveZone z in _world.ObjectiveZones)
            if (z.Goal) { place = true; if (Near(z.X, z.Y, z.Radius)) return true; }
        bool boss = _world.BossBar != null;
        if (boss || _world.MarkedTargets.Count > 0)
            foreach (EnemyState e in _world.Enemies)
                if (!e.Dead && (_world.IsMarked(e.Id) || boss && _world.Content.EnemyList[e.Def].Boss != null)) { place = true; if (Near(e.X, e.Y, Reach)) return true; }
        return !place;
    }

    private bool Near(float x, float y, float reach)
    {
        for (int p = 0; p < _world.Setup.PlayerCount; p++)
        {
            if (_world.IsOut(p)) continue;
            (float px, float py) = _world.Position(p);
            if ((px - x) * (px - x) + (py - y) * (py - y) <= reach * reach) return true;
        }
        return false;
    }

    private bool Fought()
    {
        foreach (SimEvent e in _world.Events)
            if (e.Type == SimEventType.Kill || e.Type is SimEventType.Hit or SimEventType.PlayerHurt && e.Amount > 0f) return true;
        return false;
    }

    private string Why(string but) =>
        $"{(_world.BossBars.Count > 0 ? "the boss takes no damage" : "the goal doesn't move")} {but}, \"{_line}\", {_world.Enemies.Length} enemies alive";

    /// <summary>Once per wave or break.</summary>
    private void Report(string why)
    {
        if (_reported) return;
        _reported = true;
        int slot = Math.Max(0, _at.Slot);
        string? file = null;
        if (directory != null)
        {
            file = Path.Combine(directory, $"stuck-seed{_world.Setup.Seed}-{_world.Setup.PlayerCount}p-slot{slot + 1}-{_wave.Replace("wave/", "")}-tick{_world.Tick}.replay.json");
            ReplayFile.Save(file, session.BuildReplay($"stuck: {why}"));
        }
        _reports.Add(new StuckReport(_world.Tick, slot, _wave, why, file));
    }
}
