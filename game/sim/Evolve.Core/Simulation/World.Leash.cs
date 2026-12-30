using System;

namespace Evolve.Core.Simulation;

/// <summary>A player on an enemy's leash (Snare Vine): who holds it, how far they may go, and the tick it ends.</summary>
public readonly record struct PlayerLeash(int EnemyId, float Radius, int Until, float Reel = PlayerLeash.Fast)
{
    /// <summary>How fast it draws in from further out than its radius (units per tick), unless it says otherwise.</summary>
    public const float Fast = 0.19f;
}

/// <summary>
/// Leashes (snare-vine.md, Q-192): the only enemy effect on where a player can go. A leashed player walks, aims and shoots
/// as normal inside a circle around the enemy. It ends when they dash, when the enemy dies, freezes or is stunned, when the
/// floor under them is about to go, when the camera wall pulls them away, or by itself after a while. One at a time.
/// </summary>
public sealed partial class World
{
    private readonly PlayerLeash?[] _leash = new PlayerLeash?[SimConstants.MaxPlayers];
    private readonly int[] _leashImmuneUntil = new int[SimConstants.MaxPlayers];
    /// <summary>The attack-token key the leash keeps until it ends, so nothing in the same group pins that player too.</summary>
    private readonly int[] _leashToken = new int[SimConstants.MaxPlayers];
    private readonly int[] _leashImmuneAfter = new int[SimConstants.MaxPlayers];

    /// <summary>The leash a player is on, or null.</summary>
    public PlayerLeash? Leash(int slot) => _leash[slot];

    internal void SetHpForTest(int slot, float hp) => _hp[slot] = hp;

    private void StartLeash(int slot, int enemyId, float radius, int ticks, int immuneTicks, int token, float reel = PlayerLeash.Fast)
    {
        _leash[slot] = new PlayerLeash(enemyId, radius, Tick + ticks, reel);
        _leashToken[slot] = token;
        _leashImmuneAfter[slot] = immuneTicks;
    }

    private void EndLeash(int slot)
    {
        if (_leash[slot] == null) return;
        _leash[slot] = null;
        _leashToken[slot] = 0;
        _leashImmuneUntil[slot] = Tick + _leashImmuneAfter[slot];
    }

    private void ClearLeashes()
    {
        Array.Clear(_leash);
        Array.Clear(_leashToken);
        Array.Clear(_leashImmuneUntil);
        Array.Clear(_leashImmuneAfter);
    }

    /// <summary>Keep a leashed player's step inside the circle (reeling them in first); ends leashes that no longer hold.</summary>
    private (float X, float Y) HoldOnLeash(int p, float x, float y)
    {
        if (_leash[p] is not PlayerLeash l) return (x, y);
        if (_dashLeft[p] > 0 || Tick >= l.Until || !_enemyIndexById.TryGetValue(l.EnemyId, out int i) || _enemies[i].Dead
            || _enemies[i].FrozenTicks > 0 || _enemies[i].StunTicks > 0 || FloorWarned(x, y))
        {
            EndLeash(p);
            return (x, y);
        }
        float ex = _enemies[i].X, ey = _enemies[i].Y;
        float now = SimMath.Sqrt((_x[p] - ex) * (_x[p] - ex) + (_y[p] - ey) * (_y[p] - ey));
        float reach = MathF.Max(l.Radius, now - l.Reel);
        float dx = x - ex, dy = y - ey, d = SimMath.Sqrt(dx * dx + dy * dy);
        return d <= reach || d < 1e-4f ? (x, y) : (ex + dx / d * reach, ey + dy / d * reach);
    }

    /// <summary>Something else moved the player well outside the circle (the camera wall, a push): the leash snaps.</summary>
    private void SnapLeash(int p)
    {
        if (_leash[p] is not PlayerLeash l || !_enemyIndexById.TryGetValue(l.EnemyId, out int i)) return;
        float before = SimMath.Sqrt((_prevX[p] - _enemies[i].X) * (_prevX[p] - _enemies[i].X) + (_prevY[p] - _enemies[i].Y) * (_prevY[p] - _enemies[i].Y));
        float dx = _x[p] - _enemies[i].X, dy = _y[p] - _enemies[i].Y;
        if (SimMath.Sqrt(dx * dx + dy * dy) > MathF.Max(l.Radius, before) + 0.3f) EndLeash(p);
    }

    private bool FloorWarned(float x, float y)
    {
        foreach (ArenaFeature f in _features)
            if (f.State == FeatureState.Rising && _content.FeatureKinds[f.Kind] is { } k && (k.NoFloor || k.Hurts != null) && f.Contains(x, y)) return true;
        return false;
    }

    /// <summary>Someone is on a leash, or can't be caught again yet.</summary>
    private bool SomeoneLeashed
    {
        get
        {
            for (int p = 0; p < SimConstants.MaxPlayers; p++) if (_active[p] && !_out[p] && (_leash[p] != null || Tick < _leashImmuneUntil[p])) return true;
            return false;
        }
    }

    /// <summary>The nearest player a hook may be thrown at: up, not on a leash or just freed, not reviving, not in another part's lane.</summary>
    private bool HookTarget(in EnemyState e, float range, int maxHeld, out float x, out float y, out bool dashReady)
    {
        (x, y, dashReady) = (0f, 0f, false);
        int held = 0;
        float best = range * range;
        bool any = false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || _exited[p]) continue;
            if (_leash[p] != null) { held++; continue; }
            if (Tick < _leashImmuneUntil[p] || _reviverOf[p] >= 0 || InOtherBossLane(e.Id, _x[p], _y[p])) continue;
            float dx = _x[p] - e.X, dy = _y[p] - e.Y, d2 = dx * dx + dy * dy;
            if (d2 >= best) continue;
            (best, x, y, dashReady, any) = (d2, _x[p], _y[p], _dashCooldown[p] == 0, true);
        }
        return any && held < maxHeld;
    }

    private int HookPlayer(in EnemyState e, int telegraph, float radius, float reelSpeed, int ticks, int immuneTicks)
    {
        int i = TelegraphIndex(telegraph), caught = -1;
        if (i < 0 || Tick < _telegraphs[i].ImpactTick) return -1;
        float best = float.MaxValue;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!_active[p] || _out[p] || _exited[p] || _leash[p] != null || Tick < _leashImmuneUntil[p]) continue;
            if (_iframes[p] > 0 || _dashLeft[p] > 0 || Tick < _invulnUntil[p] || !_telegraphs[i].Contains(_x[p], _y[p], PlayerRadius)) continue;
            float dx = _x[p] - e.X, dy = _y[p] - e.Y, d2 = dx * dx + dy * dy;
            if (d2 < best) (best, caught) = (d2, p);
        }
        if (caught >= 0) StartLeash(caught, e.Id, radius, ticks, immuneTicks, -1, reelSpeed * SimConstants.TickSeconds);
        return caught;
    }

    private void MixLeashHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (_leash[p] is PlayerLeash l)
            {
                StateHash.Mix(ref h, l.EnemyId);
                StateHash.Mix(ref h, l.Radius);
                StateHash.Mix(ref h, l.Until);
                if (l.Reel != PlayerLeash.Fast) StateHash.Mix(ref h, l.Reel);
                StateHash.Mix(ref h, _leashToken[p]);
                StateHash.Mix(ref h, _leashImmuneAfter[p]);
            }
            if (_leashImmuneUntil[p] > Tick) StateHash.Mix(ref h, _leashImmuneUntil[p]);
        }
    }

    private sealed partial class EnemyRunner
    {
        public int LeashPlayersInTelegraph(int telegraph, float radius, int ticks, int immuneTicks)
        {
            int i = world.TelegraphIndex(telegraph), caught = 0;
            if (i < 0 || world.Tick < world._telegraphs[i].ImpactTick) return 0;
            TelegraphState t = world._telegraphs[i];
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!world._active[p] || world._out[p] || world._exited[p] || world._leash[p] != null || world.Tick < world._leashImmuneUntil[p]) continue;
                if (world._iframes[p] > 0 || world._dashLeft[p] > 0 || world.Tick < world._invulnUntil[p] || !t.Contains(world._x[p], world._y[p], PlayerRadius)) continue;
                world.StartLeash(p, Me.Id, radius, ticks, immuneTicks, TokenKey);
                caught++;
            }
            return caught;
        }
    }
}
