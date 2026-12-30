using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>Where a run is: in a wave, in the break after one, or over.</summary>
public enum RunPhase { Wave, Break, Won, Lost }

/// <summary>How a run slot went (results run track, ui-ux §15.2).</summary>
public enum SlotResult { NotReached, Cleared, Failed, Lost }

/// <summary>One slot's outcome: the result, the branch it played (−1 if fixed), whether its branch reward was paid, the time
/// bonus paid each, and how long the fight took (wave ticks).</summary>
public readonly record struct SlotOutcome(SlotResult Result, int Branch, bool RewardPaid, int TimeBonus, int Ticks = 0);

/// <summary>The run's end (ui-ux §15): cleared (final boss dead), survived (the final boss withdrew), or lost.</summary>
public enum RunOutcome { Running, Cleared, Survived, Lost }

/// <summary>
/// The limit track (ui-ux §11.3), all in ticks from wave start: hard limit, soft limit and target (−1 when none), the
/// fade step, the fail-chip lead, the bonus now, the bonus after the next fade step and ticks until it.
/// </summary>
public readonly record struct WaveLimitView(int Elapsed, int Hard, int Soft, int Target, int FadeStep, int HardWarn,
                                            int BonusNow, int BonusNext, int TicksToStep);

/// <summary>Read-only view of a run (M2 Issue 2). <see cref="WaveIndex"/> and <see cref="WaveCount"/> count every fight
/// (slot) of the run; M3 biomes add where the current slot sits.</summary>
public readonly record struct RunView(string Id, RunPhase Phase, int WaveIndex, int WaveCount, int BreakTicks, int NudgeTicksLeft,
                                      string? BiomeId = null, int SlotInBiome = 0, int BiomeSlots = 0, string? Role = null);

/// <summary>
/// One fight of a run (M3 Issue 2): a fixed wave, or a choice between branches. Flat M2 runs are one slot per wave and no
/// biome. <see cref="Biome"/> is the biome's index in the run (-1 for flat runs).
/// </summary>
public readonly record struct RunSlot(int Biome, string? BiomeId, int IndexInBiome, int BiomeSlotCount, string? Wave, BranchDef[] Branches, string? Role,
                                     string? Reward = null)
{
    public bool IsChoice => Branches.Length > 0;
}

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
    private readonly List<RunSlot> _slots = [];
    /// <summary>Per slot: the branch a choice slot plays (0 until a vote picks one, M3 Issue 9).</summary>
    private int[] _chosenBranch = [];

    /// <summary>The run, or null for a single-wave or fixed scene.</summary>
    public RunView? Run
    {
        get
        {
            if (_run == null) return null;
            RunSlot s = _slots[Math.Min(_waveIndex, _slots.Count - 1)];
            return new RunView(_run.Id, _phase, _waveIndex, _slots.Count, _breakTicks, _nudgeLeft, s.BiomeId, s.IndexInBiome, s.BiomeSlotCount, s.Role);
        }
    }

    /// <summary>The run's fight at <paramref name="index"/> (0-based), for the HUD and break ("next: mini-boss").</summary>
    public RunSlot SlotAt(int index) => _slots[index];

    /// <summary>The wave a slot plays: its fixed wave, or the chosen branch's.</summary>
    public string WaveIdAt(int index)
    {
        RunSlot s = _slots[index];
        return s.Wave ?? ChoiceWave(index);
    }

    /// <summary>The branch a choice slot will play (0 until a vote picks one).</summary>
    public int ChosenBranch(int index) => _chosenBranch[index];

    /// <summary>True between waves of a run: break actions are allowed and the arena is frozen.</summary>
    public bool InBreak => _run != null && _phase == RunPhase.Break;

    public bool IsReady(int slot) => _ready[slot];

    private bool _prepBreak;

    /// <summary>
    /// The prep break before the first fight (Q-110): starting picks only; the shop opens after wave 1. Wave 1's arena is
    /// loaded and frozen; when everyone is ready, wave 1 starts fresh.
    /// </summary>
    public bool IsPrepBreak => _prepBreak;

    /// <summary>The slot the current break leads into (the prep break: the first fight).</summary>
    public int NextSlot => _prepBreak ? _waveIndex : _waveIndex + 1;

    private static readonly string[] PrepActions = ["action/pick", "action/reroll-pick", "action/ready"];

    /// <summary>Mark a player ready (or not). The next wave starts at the next step once every active player is.</summary>
    public void SetReady(int slot, bool ready) => _ready[slot] = ready && _active[slot];

    /// <summary>
    /// Run a break action now, between ticks. Rejected commands change nothing. Use <see cref="Replay.RunSession.Act"/>
    /// so it's recorded.
    /// </summary>
    public ActionResult Act(in BreakCommand command)
    {
        if (command.Slot is < 0 or >= SimConstants.MaxPlayers || !_active[command.Slot]) return ActionResult.Fail("no such player");
        if (_left[command.Slot]) return ActionResult.Fail("you left the run");
        if (!_content.Plugins.TryGetBreakAction(command.Action, out IBreakAction action))
            return ActionResult.Fail($"unknown action '{command.Action}'");
        if (!InBreak) return ActionResult.Fail("only between waves");
        if (_prepBreak && Array.IndexOf(PrepActions, command.Action) < 0) return ActionResult.Fail("the shop opens after wave 1");
        return action.Run(this, command);
    }

    /// <summary>
    /// Debug (console <c>wave win|lose</c>): end the running wave now, through the normal wave-end path. False if no
    /// wave is running.
    /// </summary>
    public bool EndWaveNow(bool win)
    {
        LeavePrepBreak(); // debug skips the prep break; its picks stay pending
        if (_wave == null || _waveResult.Status != ObjectiveStatus.Running) return false;
        _waveResult = new ObjectiveResult(win ? ObjectiveStatus.Success : ObjectiveStatus.Failed, win ? "Won (debug)" : "Lost (debug)");
        if (win) EndWaveCleanup();
        OnRunWaveEnded();
        return true;
    }

    /// <summary>Debug (console <c>wave time</c>): set the running wave's clock. False without a running wave.</summary>
    internal bool DebugSetWaveTime(float seconds)
    {
        if (_wave == null || _waveResult.Status != ObjectiveStatus.Running) return false;
        _waveTicks = (int)(seconds * SimConstants.TickRate);
        return true;
    }

    /// <summary>Debug (console <c>run goto</c>): win waves (and end breaks, resolving votes) until slot <paramref name="index"/> runs.</summary>
    internal bool DebugGotoSlot(int index)
    {
        if (_run == null || index <= _waveIndex || index >= _slots.Count) return false;
        LeavePrepBreak();
        while (_waveIndex < index)
        {
            if (_phase == RunPhase.Wave && !EndWaveNow(true)) return false;
            if (_phase != RunPhase.Break) return false;
            ResolveVote(_waveIndex + 1);
            StartWave(_waveIndex + 1);
        }
        return true;
    }

    private void StartRun(RunDef run)
    {
        _run = run;
        _slots.Clear();
        if (run.Waves.Length > 0)
            foreach (string w in run.Waves) _slots.Add(new RunSlot(-1, null, _slots.Count, run.Waves.Length, w, [], null));
        for (int b = 0; b < run.Biomes.Length; b++)
        {
            BiomeDef biome = _content.Biome(run.Biomes[b]);
            for (int i = 0; i < biome.Slots.Length; i++)
                _slots.Add(new RunSlot(b, biome.Id, i, biome.Slots.Length, biome.Slots[i].Wave, biome.Slots[i].Branches, biome.Slots[i].Role, biome.Slots[i].Reward));
        }
        _chosenBranch = new int[_slots.Count];
        _outcomes = new SlotOutcome[_slots.Count];
        for (int i = 0; i < _outcomes.Length; i++) _outcomes[i] = new SlotOutcome(SlotResult.NotReached, -1, false, 0);
        ResolveVote(0);
        StartWave(0);
        if (run.StartingPicks.Length > 0)
        {
            // Q-110: a prep break first. Wave 1's arena is loaded; it restarts fresh when everyone is ready.
            _phase = RunPhase.Break;
            _prepBreak = true;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!_active[p]) continue;
                foreach (StartingPickDef sp in run.StartingPicks)
                    if (sp.Only == MutationKind.Serum ? HasSerums : sp.Only == MutationKind.Implant ? HasImplants : HasMutations)
                        _picks[p].Add(new PendingPick(0, PickKind.Mutation, Only: sp.Only));
                if (!HasMutations) _picks[p].Add(FreeItemPick()); // one free item stands in for all of them (Q-231)
            }
            StartBreakOffers(); // no shop: it opens after wave 1
        }
    }

    /// <summary>End the prep break and start wave 1 fresh (ready, or a debug skip).</summary>
    private void LeavePrepBreak()
    {
        if (!_prepBreak) return;
        _prepBreak = false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) _offer[p] = null; // offers re-roll at the next break (same RNG, picks kept)
        StartWave(0);
    }

    /// <summary>Load the run's wave at <paramref name="index"/> with fresh wave state.</summary>
    private void StartWave(int index)
    {
        CloseExchange(); // the break ends: pending requests end with nothing moved
        CloseChargeShop();
        _waveIndex = index;
        _wave = _content.Wave(WaveIdAt(index));
        _waveResult = new ObjectiveResult(ObjectiveStatus.Running, _wave.Def.Display);
        _waveTicks = _waveKills = _waveSpawned = 0;
        _healsThisWave = 0;
        _children.Clear();
        _phase = RunPhase.Wave;
        _breakTicks = 0;
        _nudgeLeft = -1;
        _waveTimedOut = false;
        _voteGraceLeft = -1;
        _spawner.StartWave();
        ResetObjectiveState();
        // The wave's own arena, else its biome's, else the run's (after the doors are cleared on the old arena).
        RunSlot slot = _slots[index];
        _scaling.Biome = slot.BiomeId;
        UseArena(_wave.Def.Arena ?? (slot.BiomeId != null ? _content.Biome(slot.BiomeId).Arena : null) ?? _content.RunArena(_run!.Id));
        RestoreCover(); // broken pillars and crates are back for the next fight
        PlaceArenaFeatures(); // the arena's static features (N1 Issue 6), after the old wave's were cleared
        Array.Clear(_ready);
    }

    private bool _waveTimedOut;

    /// <summary>True when the current (or just-ended) wave failed at its hard limit; the run goes on, its reward is lost.</summary>
    public bool WaveTimedOut => _waveTimedOut;

    /// <summary>The fast-clear bonus this wave would pay now, per player (0 without one, or once it has faded).</summary>
    public int WaveTimeBonusNow => TimeBonusAt(_waveTicks);

    /// <summary>The fast-clear bonus a win at wave tick <paramref name="ticks"/> pays (per player).</summary>
    private int TimeBonusAt(int ticks)
    {
        if (_wave?.Def.TargetSeconds is not float target || _wave.Def.SoftLimitSeconds is not float soft) return 0;
        float t = ticks / (float)SimConstants.TickRate;
        if (t >= soft) return 0;
        TimeBonusRulesDef r = Progression.TimeBonus;
        float share = t <= target ? 1f : MathF.Max(0f, 1f - r.FadeStep * (int)((t - target) / r.FadeStepSeconds)); // −25% per full 5 s
        var amounts = new Runs.GrantCurrencyRewardParams { AmountByWave = r.AmountByWave };
        return (int)MathF.Round(Runs.GrantCurrencyReward.AmountAt(amounts, PriceWave) * share);
    }

    /// <summary>The limit track for the running wave (null without a wave); every value from data, no client math.</summary>
    public WaveLimitView? WaveLimits
    {
        get
        {
            if (_wave == null) return null;
            int T(float? s) => s is float v ? (int)(v * SimConstants.TickRate) : -1;
            int target = T(_wave.Def.TargetSeconds), soft = T(_wave.Def.SoftLimitSeconds);
            TimeBonusRulesDef r = Progression.TimeBonus;
            int step = Math.Max(1, (int)(r.FadeStepSeconds * SimConstants.TickRate));
            int now = WaveTimeBonusNow, next = 0, toStep = 0;
            if (target >= 0 && soft >= 0 && _waveTicks < soft)
            {
                // The next change of the bonus: the target, then each full fade step, then the soft limit.
                int at = _waveTicks < target ? target : target + step * (1 + (_waveTicks - target) / step);
                at = Math.Min(at, soft);
                toStep = at - _waveTicks;
                next = at >= soft ? 0 : TimeBonusAt(at);
            }
            float warn = _run?.HardWarnSeconds ?? 20f;
            return new WaveLimitView(_waveTicks, T(_wave.Def.HardLimitSeconds), soft, target, step, (int)(warn * SimConstants.TickRate), now, next, toStep);
        }
    }

    private SlotOutcome[] _outcomes = [];
    private int _runEndTick = -1;

    /// <summary>Per run slot: how it went (results run track). Presentation-only record of what already happened (not hashed).</summary>
    public IReadOnlyList<SlotOutcome> SlotOutcomes => _outcomes;

    /// <summary>The run's outcome: a won run whose final slot failed means the final boss withdrew (survived, not a loss).</summary>
    public RunOutcome RunOutcome => _phase switch
    {
        RunPhase.Lost => RunOutcome.Lost,
        RunPhase.Won => _outcomes.Length > 0 && _outcomes[^1].Result == SlotResult.Failed ? RunOutcome.Survived : RunOutcome.Cleared,
        _ => RunOutcome.Running,
    };

    /// <summary>Run time in ticks (breaks included, pauses excluded: the world doesn't step while paused); final once the run ends.</summary>
    public int RunTicks => _runEndTick >= 0 ? _runEndTick : Tick;

    /// <summary>The last wave that ended (index), or −1.</summary>
    public int LastEndedSlot { get; private set; } = -1;

    private void RecordOutcome(SlotResult result)
    {
        if (_waveIndex >= _outcomes.Length) return;
        SlotOutcome o = _outcomes[_waveIndex];
        _outcomes[_waveIndex] = o with { Result = result, Branch = _slots[_waveIndex].IsChoice ? _chosenBranch[_waveIndex] : -1, Ticks = _waveTicks };
        LastEndedSlot = _waveIndex;
        SnapshotSlotBuild(_waveIndex);
    }

    /// <summary>Pay the fast-clear bonus to every run player (out ones too), for a won wave only.</summary>
    private void PayTimeBonus()
    {
        if (_waveTimedOut || _waveResult.Status != ObjectiveStatus.Success) return;
        int amount = WaveTimeBonusNow;
        if (amount <= 0) return;
        if (_waveIndex < _outcomes.Length) _outcomes[_waveIndex] = _outcomes[_waveIndex] with { TimeBonus = amount };
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p]) AddCurrency(p, amount);
        _events.Add(new SimEvent(SimEventType.WaveEnd, -1, _waveIndex, 0f, 0f, 3f)); // amount 3 = a time bonus paid (HUD banner)
    }

    private int SoftLimitSteps
    {
        get
        {
            if (_wave?.Def.SoftLimitSeconds is not float soft) return 0;
            float past = _waveTicks / (float)SimConstants.TickRate - soft;
            return past < 0f ? 0 : 1 + (int)(past / Progression.SoftLimit.StepSeconds);
        }
    }

    /// <summary>Currency (and XP if set) per kill now: 1 until the soft limit, then down a step every interval to the floor.</summary>
    public float WaveRewardScale
    {
        get
        {
            SoftLimitRulesDef r = Progression.SoftLimit;
            return MathF.Max(r.CurrencyFloor, 1f - r.CurrencyStep * SoftLimitSteps);
        }
    }

    private float SoftLimitSpawnScale => 1f + MathF.Min(Progression.SoftLimit.SpawnCap, Progression.SoftLimit.SpawnStep * SoftLimitSteps);

    /// <summary>Ticks until the soft limit (−1 without one or once past it) and until the hard limit, for the HUD.</summary>
    public int WaveSoftLimitTicksLeft =>
        _wave?.Def.SoftLimitSeconds is float soft && _waveTicks < soft * SimConstants.TickRate ? (int)(soft * SimConstants.TickRate) - _waveTicks : -1;

    public int WaveHardLimitTicksLeft => _wave == null ? -1 : Math.Max(0, (int)(_wave.Def.HardLimitSeconds * SimConstants.TickRate) - _waveTicks);

    /// <summary>The last wave of a biome is done and another follows: what the next one gives on arrival (Q-188).</summary>
    private void PayBiomeArrival()
    {
        if (_waveIndex + 1 >= _slots.Count || _slots[_waveIndex + 1].BiomeId is not string next || next == _slots[_waveIndex].BiomeId) return;
        if (_content.Biome(next).Arrival is not Content.BiomeArrivalDef gift) return;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && !_left[p]) _hp[p] = MathF.Max(_hp[p], MaxHp(p) * gift.HealToFraction);
        if (gift.ReviveCharges > 0) SetReviveCharges(Math.Max(ReviveCharges, Math.Min(StartingCharges, ReviveCharges + gift.ReviveCharges)));
    }

    /// <summary>Called once when the wave's result leaves Running: the wave-end order (core-loop.md) for runs.</summary>
    private void OnRunWaveEnded()
    {
        if (_run == null) return;
        if (_waveResult.Status == ObjectiveStatus.Failed && !_waveTimedOut)
        {
            _phase = RunPhase.Lost; // a wipe (or a lost objective) ends the run; the hard limit doesn't (Issue 4)
            RecordOutcome(SlotResult.Lost);
            _runEndTick = Tick;
            return;
        }
        RecordOutcome(_waveTimedOut ? SlotResult.Failed : SlotResult.Cleared);
        PayTimeBonus();    // step 2b: the fast-clear bonus first (m3-wave-types.md §3.1), then …
        PayBranchReward(); // … the chosen branch's reward, only for a won wave
        // core-loop.md wave-end order, steps 3–4: out players return at a share of max HP, then everyone heals a share.
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _left[p]) continue; // a player who left stays out
            float max = MaxHp(p);
            if (_out[p])
            {
                _out[p] = false;
                _hp[p] = max * _run.ReturnHpFraction;
            }
            _hp[p] = MathF.Min(max, _hp[p] + max * _run.WaveEndHealFraction);
            _dashCooldown[p] = 0; // dash ready, i-frames end (core-loop.md "What stops at wave end")
            _dashLeft[p] = 0;     // a dash in flight stops too
            _iframes[p] = 0;
            ClearTimedEffects(p); // effect cooldowns, timed buffs, focus target (QA plan G03)
            _invulnUntil[p] = 0;
            if (_mechanic[p] != null) _mechState[p] = Characters.MechanicState.Fresh; // heat 0, vent and warning end
        }
        PayBiomeArrival();
        ClearSecondWinds();
        RaiseWaveEndEffects(); // step 5: on-wave-end effects (Lockbox interest)
        SnapshotCurrency();
        _phase = _waveIndex + 1 < _slots.Count ? RunPhase.Break : RunPhase.Won;
        if (_phase == RunPhase.Won) _runEndTick = Tick;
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
        TickTrades();
        TickChargeBuy();
        int active = 0, ready = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!InRun(p)) continue; // a player who left counts as ready (never waited on)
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
        if (active > 0 && AllActiveReady() && _prepBreak)
        {
            LeavePrepBreak();
            return;
        }
        if (active > 0 && AllActiveReady())
        {
            // Q-100 (user: "Keep the grace for now"): 2P+, players who haven't voted get a short grace before it resolves.
            if (NeedsVoteGrace())
            {
                if (_voteGraceLeft < 0) _voteGraceLeft = (int)(_run!.VoteGraceSeconds * SimConstants.TickRate);
                if (_voteGraceLeft > 0) { _voteGraceLeft--; return; }
            }
            ResolveVote(_waveIndex + 1); // the vote resolves the tick the break ends (branch-rewards.md §3)
            StartWave(_waveIndex + 1);
        }
        else _voteGraceLeft = -1;
    }

    private int _voteGraceLeft = -1;

    /// <summary>Ticks left in the vote grace (everyone ready, someone hasn't voted), or −1.</summary>
    public int VoteGraceTicksLeft => _voteGraceLeft;

    private bool NeedsVoteGrace()
    {
        if (VoteSlot < 0) return false;
        int active = 0, unvoted = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!InRun(p)) continue;
            active++;
            if (VoteOf(p) == -1) unvoted++; // NoVote (−2) is a decision: the last call doesn't wait on it
        }
        return active >= 2 && unvoted > 0; // solo: your vote (or none: the default) is the only one
    }

    private bool AllActiveReady()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (InRun(p) && !_ready[p]) return false;
        return true;
    }

    private void MixRunHash(ref ulong h)
    {
        if (_run == null) return;
        StateHash.Mix(ref h, (int)_phase);
        StateHash.Mix(ref h, _waveIndex);
        StateHash.Mix(ref h, _breakTicks);
        StateHash.Mix(ref h, _nudgeLeft);
        foreach (int c in _chosenBranch) StateHash.Mix(ref h, c);
        StateHash.Mix(ref h, _waveTimedOut ? 1 : 0);
        StateHash.Mix(ref h, _voteGraceLeft);
        StateHash.Mix(ref h, _prepBreak ? 1 : 0);
        for (int p = 0; p < SimConstants.MaxPlayers; p++) StateHash.Mix(ref h, _ready[p] ? 1 : 0);
    }
}
