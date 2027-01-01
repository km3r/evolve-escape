using System;
using Evolve.Core.Runs;

namespace Evolve.Core.Simulation;

/// <summary>
/// "Continue without Pn" (M5 Issue 8, Q-064, coop.md "Continue without Pn"): a player leaves the run for good. Their
/// character stays out (no marker, never revived), their wallet freezes, and they drop out of every count that asks who
/// is still in (pull-in, splits, Exchange, votes, branch conditions, requirements, the wipe check), while scaling keeps
/// the run's player count (Q-053). Their lingering damage keeps going but their on-X effects never fire again. It is a
/// sim command (console <c>leave &lt;slot&gt;</c>), so replays record it.
/// </summary>
public sealed partial class World
{
    private readonly bool[] _left = new bool[SimConstants.MaxPlayers];

    /// <summary>True once this player has left the run ("continue without").</summary>
    public bool HasLeft(int slot) => _left[slot];

    /// <summary>Why this player can't be removed now (null = they can): solo, already gone, or the last player in.</summary>
    public string? WhyCannotLeave(int slot)
    {
        if (slot is < 0 or >= SimConstants.MaxPlayers || !_active[slot]) return "no such player";
        if (_run == null) return "only in a run";
        if (_left[slot]) return "already left";
        if (PlayersInRun <= 1) return "last player in";
        return null;
    }

    /// <summary>Remove a player for the rest of the run. False (and nothing changes) when <see cref="WhyCannotLeave"/> says no.</summary>
    public bool LeaveRun(int slot)
    {
        if (WhyCannotLeave(slot) != null) return false;
        _left[slot] = true;
        bool wasOut = _out[slot];
        _out[slot] = true; // out for the rest of the run: never a target, never revived
        _hp[slot] = 0f;
        _secondWindAt[slot] = -1;
        (_reviveProgress[slot], _reviveGrace[slot], _revivePauseUntil[slot]) = (0f, 0, 0); // a channel on them aborts, no charge
        _reviverOf[slot] = -1;
        _ready[slot] = false;
        _vote[slot] = -1;
        if (VoteSlot is >= 0 and int next) // a branch that needs two players went with them: votes for it are open again (BUG-0016)
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (_vote[p] >= 0 && !((System.Collections.Generic.List<int>)ValidBranches(next)).Contains(_vote[p])) _vote[p] = -1;
        EndLeash(slot);
        DropAurasOf(slot);
        if (!wasOut) _events.Add(new SimEvent(SimEventType.PlayerOut, slot, -1, _x[slot], _y[slot], 0f));
        // In a break: their requests and any charge purchase end with nothing moved.
        for (int i = _trades.Count - 1; i >= 0; i--)
        {
            TradeRequest t = _trades[i];
            if (t.From != slot && t.To != slot) continue;
            _trades.RemoveAt(i);
            Refund(t, TradeEvent.Cancelled);
        }
        if (_chargeBuy != null) CancelChargeBuy(TradeEvent.Cancelled, slot);
        if (_pool is TradePool pool && (pool.Initiator == slot || pool.Asks[slot] > 0)) EndPool(TradeEvent.Cancelled, slot);
        if (PlayersInRun < 2) _exchangeOpen = false;
        _events.Add(new SimEvent(SimEventType.PlayerLeft, slot, -1, _x[slot], _y[slot], 0f));
        if (ProcLog.Enabled) ProcLog.Add(Tick, 0, Fmt($"{PlayerName(slot)} left the run (wallet frozen at {_currency[slot]})"));
        return true;
    }

    private void MixLeaveHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++) StateHash.Mix(ref h, _left[p] ? 1 : 0);
    }
}
