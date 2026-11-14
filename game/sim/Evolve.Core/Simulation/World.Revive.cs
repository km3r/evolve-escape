using System;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// Revive charges and the solo second wind (M3 Issue 12; core-loop.md "Going down and reviving", Q-054, Q-061): a run-wide
/// team pool of charges (1/2/3/4 by the run's player count). Solo: going out spends a charge and the player is back after
/// a short delay, with a short full invulnerability. 2P+ revives (standing on the marker) arrive in M5; until then a
/// 2P+ player who goes out returns at wave end as before.
/// </summary>
public sealed partial class World
{
    private int _reviveCharges = -1;
    private readonly int[] _secondWindAt = [-1, -1, -1, -1];
    private readonly int[] _invulnUntil = new int[SimConstants.MaxPlayers];

    /// <summary>The team's revive charges left this run.</summary>
    public int ReviveCharges => _reviveCharges < 0 ? StartingCharges : _reviveCharges;

    /// <summary>The run's starting pool: <c>combat.reviveCharges[n]</c> + the difficulty's bonus (Easy +1).</summary>
    private int StartingCharges => _scaling.ReviveCharges(_content.Combat.ReviveCharges);

    /// <summary>Ticks until this player's second wind brings them back, or −1 if none is pending.</summary>
    public int SecondWindTicksLeft(int slot) => _secondWindAt[slot] < 0 ? -1 : Math.Max(0, _secondWindAt[slot] - Tick);

    /// <summary>True while the player can't be damaged at all (just back from a second wind).</summary>
    public bool IsInvulnerable(int slot) => Tick < _invulnUntil[slot];

    /// <summary>A player just went out: in a solo run with a charge left, the second wind starts. The charge is spent when
    /// the player comes back, so a wave won meanwhile (even on the same tick) keeps it (BUG-0006).</summary>
    private void OnPlayerOut(int slot)
    {
        DropAurasOf(slot); // a character aura (Triage) stops the same tick (G19)
        if (Setup.PlayerCount != 1 || _run == null) return; // 2P+ marker revives: M5
        if (ReviveCharges <= 0) return;
        _secondWindAt[slot] = Tick + (int)MathF.Round(_content.Combat.SecondWind.DelaySeconds * SimConstants.TickRate);
    }

    /// <summary>Bring back players whose second wind is due (runs before the wipe check).</summary>
    private void TickSecondWinds()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (_secondWindAt[p] < 0 || Tick < _secondWindAt[p]) continue;
            _secondWindAt[p] = -1;
            if (!_active[p] || !_out[p]) continue;
            _reviveCharges = ReviveCharges - 1; // spent now, on the way back up
            SecondWindDef sw = _content.Combat.SecondWind;
            _out[p] = false;
            if (InGas(_x[p], _y[p])) (_x[p], _y[p]) = OutOfGas(_x[p], _y[p]); // stand up on open floor (QA G03)
            _hp[p] = MaxHp(p) * sw.HpFraction;
            _invulnUntil[p] = Tick + (int)MathF.Round(sw.InvulnSeconds * SimConstants.TickRate);
            _events.Add(new SimEvent(SimEventType.PlayerOut, p, -2, _x[p], _y[p], 1f)); // EntityId −2 + amount 1 = back up
        }
    }

    /// <summary>Players who count as up for the wipe check: not out, or about to come back.</summary>
    private int PlayersUpOrReturning()
    {
        int up = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && (!_out[p] || _secondWindAt[p] >= 0)) up++;
        return up;
    }

    /// <summary>Wave end: a pending second wind is cancelled and its charge kept (everyone returns at wave end anyway).</summary>
    private void ClearSecondWinds() => Array.Fill(_secondWindAt, -1);

    private void MixReviveHash(ref ulong h)
    {
        StateHash.Mix(ref h, _reviveCharges);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _secondWindAt[p]);
            StateHash.Mix(ref h, _invulnUntil[p]);
        }
    }
}
