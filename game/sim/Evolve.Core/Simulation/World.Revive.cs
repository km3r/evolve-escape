using System;
using Evolve.Core.Content;
using Evolve.Core.Encounters;

namespace Evolve.Core.Simulation;

/// <summary>
/// Revive charges and the solo second wind (M3 Issue 12; core-loop.md "Going down and reviving", Q-054, Q-061): a run-wide
/// team pool of charges (1/2/3/4 by the run's player count). Solo: going out spends a charge and the player is back after
/// a short delay, with a short full invulnerability. 2P+ (M5 Issue 2, coop.md "Revives at 2P+"): a player who goes out
/// leaves a revive marker at their body; an up teammate standing in its ring channels a revive that spends one charge on
/// completion. With no charges left the player returns at wave end.
/// </summary>
public sealed partial class World
{
    private int _reviveCharges = -1;
    private readonly int[] _secondWindAt = [-1, -1, -1, -1];
    private readonly int[] _invulnUntil = new int[SimConstants.MaxPlayers];
    // Marker revives, per downed slot: progress 0..1, ticks of grace left with nobody inside, the tick a hit pause ends.
    private readonly float[] _reviveProgress = new float[SimConstants.MaxPlayers];
    private readonly int[] _reviveGrace = new int[SimConstants.MaxPlayers];
    private readonly int[] _revivePauseUntil = new int[SimConstants.MaxPlayers];
    /// <summary>The marker each up player channels this tick (-1 none); recomputed every wave tick.</summary>
    private readonly int[] _reviverOf = [-1, -1, -1, -1];
    /// <summary>A landed hit since the last revive step (Q-151: a hit on a reviver pauses the channel).</summary>
    private readonly bool[] _hurtSinceRevive = new bool[SimConstants.MaxPlayers];
    /// <summary>The tick each player last came back up mid-wave (revive or second wind); far in the past otherwise. Rate
    /// mechanics count a revived player in A only after a grace (levels-and-bosses.md, Q-155).</summary>
    private readonly int[] _upSince = [NeverUp, NeverUp, NeverUp, NeverUp];
    private const int NeverUp = -1_000_000;

    /// <summary>Up players who have been up for at least <paramref name="ticks"/> (a revive restarts the count).</summary>
    public int PlayersUpFor(int ticks)
    {
        int n = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_active[p] && !_out[p] && Tick - _upSince[p] >= ticks) n++;
        return n;
    }

    /// <summary>The team's revive charges left this run.</summary>
    public int ReviveCharges => _reviveCharges < 0 ? StartingCharges : _reviveCharges;

    /// <summary>The run's starting pool: <c>combat.reviveCharges[n]</c> + the difficulty's bonus (Easy +1).</summary>
    private int StartingCharges => _scaling.ReviveCharges(_content.Combat.ReviveCharges);

    /// <summary>Ticks until this player's second wind brings them back, or −1 if none is pending.</summary>
    public int SecondWindTicksLeft(int slot) => _secondWindAt[slot] < 0 ? -1 : Math.Max(0, _secondWindAt[slot] - Tick);

    /// <summary>True while the player can't be damaged at all (just back from a second wind or a revive).</summary>
    public bool IsInvulnerable(int slot) => Tick < _invulnUntil[slot];

    /// <summary>A player just went out: in a solo run with a charge left, the second wind starts. The charge is spent when
    /// the player comes back, so a wave won meanwhile (even on the same tick) keeps it (BUG-0006). 2P+: the body is the
    /// revive marker (nothing to start; the revive step picks it up).</summary>
    private void OnPlayerOut(int slot)
    {
        EndLeash(slot); // a Snare Vine lets go of someone who is out
        DropAurasOf(slot); // a character aura (Triage) stops the same tick (G19)
        (_reviveProgress[slot], _reviveGrace[slot], _revivePauseUntil[slot]) = (0f, 0, 0);
        if (Setup.PlayerCount != 1 || _run == null) return;
        if (ReviveCharges <= 0) return;
        _secondWindAt[slot] = Tick + Ticks(_content.Combat.SecondWind.DelaySeconds);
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
            if (OnLastingHazard(_x[p], _y[p])) (_x[p], _y[p]) = NearestDryFloor(_x[p], _y[p]);
            _out[p] = false;
            if (InShareHurt(_x[p], _y[p])) (_x[p], _y[p]) = OutOfShareHurt(_x[p], _y[p]); // stand up on open floor (QA G03)
            if (OnArenaHazard(_x[p], _y[p])) (_x[p], _y[p]) = NearestSafeFloor(_x[p], _y[p]);
            _hp[p] = MaxHp(p) * sw.HpFraction;
            _invulnUntil[p] = Tick + Ticks(sw.InvulnSeconds);
            _upSince[p] = Tick;
            _events.Add(new SimEvent(SimEventType.PlayerOut, p, -2, _x[p], _y[p], 1f)); // EntityId −2 + amount 1 = back up
        }
    }

    // ------------------------------------------------------------------ 2P+ marker revives (M5 Issue 2)

    /// <summary>Marker revives run in 2P+ runs (single test waves keep "out until wave end"; solo keeps the second wind).</summary>
    public bool MarkerRevivesOn => _run != null && Setup.PlayerCount >= 2;

    /// <summary>True while this slot's revive marker is on the floor (2P+, out, mid-wave).</summary>
    public bool HasReviveMarker(int slot) =>
        MarkerRevivesOn && _active[slot] && _out[slot] && !_left[slot] && _wave != null && _waveResult.Status == ObjectiveStatus.Running;

    /// <summary>The marker's channel progress 0..1 (0 without a marker).</summary>
    public float ReviveProgress(int slot) => HasReviveMarker(slot) ? _reviveProgress[slot] : 0f;

    /// <summary>True while a landed hit on a reviver holds the channel (Q-151).</summary>
    public bool RevivePaused(int slot) => HasReviveMarker(slot) && Tick < _revivePauseUntil[slot];

    /// <summary>True when the team has no charges left: the marker can't be used until wave end (ui-ux §22.1 "locked").</summary>
    public bool ReviveLocked(int slot) => HasReviveMarker(slot) && ReviveCharges <= 0;

    /// <summary>The marker this player channelled on the last wave tick (-1 none), for the HUD and bots.</summary>
    public int RevivingMarker(int slot) => _reviverOf[slot];

    /// <summary>Bit mask of the players channelling this slot's marker.</summary>
    public int Revivers(int slot)
    {
        int mask = 0;
        for (int r = 0; r < SimConstants.MaxPlayers; r++)
            if (_reviverOf[r] == slot) mask |= 1 << r;
        return mask;
    }

    private static int Ticks(float seconds) => (int)MathF.Round(seconds * SimConstants.TickRate);

    /// <summary>
    /// The revive step, after this tick's damage and downs (QA G05): markers slide off gas; each up player channels the
    /// nearest marker whose ring holds their centre (≤ radius, G19; ties to the lower slot); progress rises, pauses on a
    /// landed hit, holds then resets when the ring is empty. Returns the markers that completed, in slot order (G09), each
    /// backed by a charge. The caller applies them after the objective (a win the same tick aborts them, no charge spent).
    /// </summary>
    private int TickMarkerRevives()
    {
        Array.Fill(_reviverOf, -1);
        if (!MarkerRevivesOn)
        {
            Array.Clear(_hurtSinceRevive);
            return 0;
        }
        KeepMarkersDry();
        ReviveDef rv = _content.Combat.Revive;
        float r2 = rv.Radius * rv.Radius;
        for (int m = 0; m < SimConstants.MaxPlayers; m++)
            if (_active[m] && _out[m] && !_left[m] && InShareHurt(_x[m], _y[m])) (_x[m], _y[m]) = OutOfShareHurt(_x[m], _y[m]); // bad ground: slide, progress kept
        for (int m = 0; m < SimConstants.MaxPlayers; m++)
            if (_active[m] && _out[m] && !_left[m] && OnArenaHazard(_x[m], _y[m])) (_x[m], _y[m]) = NearestSafeFloor(_x[m], _y[m]); // acid and spores too (pits: ApplyWalls)
        for (int r = 0; r < SimConstants.MaxPlayers; r++)
        {
            if (!_active[r] || _out[r] || _exited[r] || _secondWindAt[r] >= 0) continue;
            float best = float.MaxValue;
            for (int m = 0; m < SimConstants.MaxPlayers; m++)
            {
                if (!_active[m] || !_out[m] || _left[m]) continue; // a player who left has no marker
                float dx = _x[m] - _x[r], dy = _y[m] - _y[r], d2 = dx * dx + dy * dy;
                if (d2 <= r2 && d2 < best) (best, _reviverOf[r]) = (d2, m);
            }
        }
        int charges = ReviveCharges, done = 0;
        int channelTicks = Math.Max(1, Ticks(rv.ChannelSeconds));
        for (int m = 0; m < SimConstants.MaxPlayers; m++)
        {
            if (!_active[m] || !_out[m] || _left[m]) continue;
            int n = 0;
            float hands = 0f; // the fastest reviver's bonus (Triage)
            for (int r = 0; r < SimConstants.MaxPlayers; r++)
            {
                if (_reviverOf[r] != m) continue;
                n++;
                hands = MathF.Max(hands, RoleStat(r, StatRole.ReviveSpeed));
                if (_hurtSinceRevive[r]) _revivePauseUntil[m] = Tick + Ticks(rv.HitPauseSeconds);
            }
            if (charges <= 0) // locked: nobody can use it until wave end
            {
                (_reviveProgress[m], _reviveGrace[m]) = (0f, 0);
                continue;
            }
            if (n == 0)
            {
                if (_reviveProgress[m] > 0f && --_reviveGrace[m] <= 0) _reviveProgress[m] = 0f;
                continue;
            }
            _reviveGrace[m] = Ticks(rv.LeaveGraceSeconds);
            if (Tick >= _revivePauseUntil[m]) _reviveProgress[m] += (n >= 2 ? rv.GroupSpeed : 1f) * (1f + hands) / channelTicks;
            if (_reviveProgress[m] >= 1f - 1e-5f)
            {
                done |= 1 << m;
                charges--;
            }
        }
        Array.Clear(_hurtSinceRevive);
        return done;
    }

    /// <summary>Stand the completed markers' players up: one charge each, back at the return HP on the marker's cell.</summary>
    private void ApplyMarkerRevives(int done)
    {
        ReviveDef rv = _content.Combat.Revive;
        for (int m = 0; m < SimConstants.MaxPlayers; m++)
        {
            if ((done & (1 << m)) == 0 || !_out[m] || ReviveCharges <= 0) continue;
            _reviveCharges = ReviveCharges - 1;
            (_reviveProgress[m], _reviveGrace[m], _revivePauseUntil[m]) = (0f, 0, 0);
            _out[m] = false;
            (_x[m], _y[m]) = _arena.Resolve(_x[m], _y[m], PlayerRadius);
            _hp[m] = MaxHp(m) * rv.HpFraction;
            _invulnUntil[m] = Tick + Ticks(rv.InvulnSeconds); // full invulnerability, as the second wind (QA G15)
            _dashCooldown[m] = 0;
            _upSince[m] = Tick;
            if (_mechanic[m] != null) _mechState[m] = Characters.MechanicState.Fresh; // heat 0
            _events.Add(new SimEvent(SimEventType.PlayerOut, m, -3, _x[m], _y[m], 1f, Flags: Revivers(m))); // EntityId −3 + amount 1 = marker revive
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

    /// <summary>Debug and tests: set the team's charges (console <c>charges &lt;n&gt;</c>).</summary>
    public void SetReviveCharges(int n) => _reviveCharges = Math.Max(0, n);

    /// <summary>Wave end: a pending second wind or marker channel is cancelled and its charge kept (everyone returns at wave end anyway).</summary>
    private void ClearSecondWinds()
    {
        Array.Fill(_secondWindAt, -1);
        Array.Fill(_upSince, NeverUp); // everyone starts the next wave settled
        Array.Clear(_reviveProgress);
        Array.Clear(_reviveGrace);
        Array.Clear(_revivePauseUntil);
        Array.Fill(_reviverOf, -1);
        Array.Clear(_hurtSinceRevive);
    }

    private void MixReviveHash(ref ulong h)
    {
        StateHash.Mix(ref h, _reviveCharges);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            StateHash.Mix(ref h, _secondWindAt[p]);
            StateHash.Mix(ref h, _invulnUntil[p]);
            StateHash.Mix(ref h, _reviveProgress[p]);
            StateHash.Mix(ref h, _reviveGrace[p]);
            StateHash.Mix(ref h, _revivePauseUntil[p]);
            StateHash.Mix(ref h, _reviverOf[p]);
            StateHash.Mix(ref h, _hurtSinceRevive[p]);
            StateHash.Mix(ref h, _upSince[p]);
        }
    }
}
