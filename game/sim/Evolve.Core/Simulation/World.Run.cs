using System;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>Where a run is: in a wave, in the break after one, or over.</summary>
public enum RunPhase { Wave, Break, Won, Lost }

/// <summary>Read-only view of a run (M2 Issue 2).</summary>
public readonly record struct RunView(string Id, RunPhase Phase, int WaveIndex, int WaveCount, int BreakTicks, int NudgeTicksLeft);

/// <summary>
/// A run of waves with a break after each (M2 Issue 2; M3 replaces the flat wave list with biomes). In the break the
/// arena is empty and frozen: players don't move or fire; only break actions (<see cref="IBreakAction"/>) change
/// things, and the next wave starts once every active player is ready.
/// </summary>
public sealed partial class World
{
    private RunDef? _run;
    private int _waveIndex;
    private RunPhase _phase;
    private int _breakTicks;
    private int _nudgeLeft = -1;
    private readonly bool[] _ready = new bool[SimConstants.MaxPlayers];

    /// <summary>The run, or null for a single-wave or fixed scene.</summary>
    public RunView? Run => _run == null ? null
        : new RunView(_run.Id, _phase, _waveIndex, _run.Waves.Length, _breakTicks, _nudgeLeft);

    /// <summary>True between waves of a run: break actions are allowed and the arena is frozen.</summary>
    public bool InBreak => _run != null && _phase == RunPhase.Break;

    public bool IsReady(int slot) => _ready[slot];

    /// <summary>Mark a player ready (or not). The next wave starts at the next step once every active player is.</summary>
    public void SetReady(int slot, bool ready) => _ready[slot] = ready && _active[slot];

    /// <summary>
    /// Run a break action now, between ticks. Rejected commands change nothing. Use <see cref="Replay.RunSession.Act"/>
    /// so it's recorded.
    /// </summary>
    public ActionResult Act(in BreakCommand command)
    {
        if (command.Slot is < 0 or >= SimConstants.MaxPlayers || !_active[command.Slot]) return ActionResult.Fail("no such player");
        if (!_content.Plugins.TryGetBreakAction(command.Action, out IBreakAction action))
            return ActionResult.Fail($"unknown action '{command.Action}'");
        if (!InBreak) return ActionResult.Fail("only between waves");
        return action.Run(this, command);
    }

    /// <summary>
    /// Debug (console <c>wave win|lose</c>): end the running wave now, through the normal wave-end path. False if no
    /// wave is running.
    /// </summary>
    public bool EndWaveNow(bool win)
    {
        if (_wave == null || _waveResult.Status != ObjectiveStatus.Running) return false;
        _waveResult = new ObjectiveResult(win ? ObjectiveStatus.Success : ObjectiveStatus.Failed, win ? "Won (debug)" : "Lost (debug)");
        if (win) EndWaveCleanup();
        OnRunWaveEnded();
        return true;
    }

    private void StartRun(RunDef run)
    {
        _run = run;
        StartWave(0);
    }

    /// <summary>Load the run's wave at <paramref name="index"/> with fresh wave state.</summary>
    private void StartWave(int index)
    {
        _waveIndex = index;
        _wave = _content.Wave(_run!.Waves[index]);
        _waveResult = new ObjectiveResult(ObjectiveStatus.Running, _wave.Def.Display);
        _waveTicks = _waveKills = _waveSpawned = 0;
        _spawnCredit = 0f;
        _threatSpent = 0f;
        _cappedTicks = 0;
        _pendingPurchase = null;
        _phase = RunPhase.Wave;
        _breakTicks = 0;
        _nudgeLeft = -1;
        Array.Clear(_ready);
    }

    /// <summary>Called once when the wave's result leaves Running: the wave-end order (core-loop.md) for runs.</summary>
    private void OnRunWaveEnded()
    {
        if (_run == null) return;
        if (_waveResult.Status == ObjectiveStatus.Failed)
        {
            _phase = RunPhase.Lost;
            return;
        }
        // core-loop.md wave-end order, steps 3–4: out players return at a share of max HP, then everyone heals a share.
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p]) continue;
            float max = MaxHp(p);
            if (_out[p])
            {
                _out[p] = false;
                _hp[p] = max * _run.ReturnHpFraction;
            }
            _hp[p] = MathF.Min(max, _hp[p] + max * _run.WaveEndHealFraction);
            _dashCooldown[p] = 0; // dash ready, i-frames end (core-loop.md "What stops at wave end")
            _iframes[p] = 0;
            ClearTimedEffects(p); // effect cooldowns, timed buffs, focus target (QA plan G03)
        }
        RaiseWaveEndEffects(); // step 5: on-wave-end effects (Lockbox interest)
        _phase = _waveIndex + 1 < _run.Waves.Length ? RunPhase.Break : RunPhase.Won;
        if (_phase == RunPhase.Break)
        {
            StartBreakOffers();
            StartBreakShop();
        }
        _events.Add(new SimEvent(SimEventType.WaveEnd, -1, _waveIndex, 0f, 0f, _phase == RunPhase.Won ? 1f : 0f));
    }

    /// <summary>One break tick: the nudge countdown (Q-051), then the next wave when everyone is ready.</summary>
    private void TickBreak()
    {
        _breakTicks++;
        int active = 0, ready = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p]) continue;
            active++;
            if (_ready[p]) ready++;
        }
        // 2P+: once all but one are ready, a countdown nudges the last player. It never forces (Q-051): at 0 it stays at
        // 0 and the panel says everyone is waiting; the last player readies themselves.
        if (active >= 2 && ready == active - 1)
        {
            if (_nudgeLeft < 0) _nudgeLeft = (int)(_run!.BreakNudgeSeconds * SimConstants.TickRate);
            else if (_nudgeLeft > 0) _nudgeLeft--;
        }
        else _nudgeLeft = -1;
        if (active > 0 && AllActiveReady())
            StartWave(_waveIndex + 1);
    }

    private bool AllActiveReady()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && !_ready[p]) return false;
        return true;
    }

    private void MixRunHash(ref ulong h)
    {
        if (_run == null) return;
        StateHash.Mix(ref h, (int)_phase);
        StateHash.Mix(ref h, _waveIndex);
        StateHash.Mix(ref h, _breakTicks);
        StateHash.Mix(ref h, _nudgeLeft);
        for (int p = 0; p < SimConstants.MaxPlayers; p++) StateHash.Mix(ref h, _ready[p] ? 1 : 0);
    }
}
