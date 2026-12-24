using System;

namespace Evolve.Core.Simulation;

/// <summary>A player on an enemy's leash (Snare Vine): who holds it, how far they may go, and the tick it ends.</summary>
public readonly record struct PlayerLeash(int EnemyId, float Radius, int Until);

/// <summary>
/// Leashes (snare-vine.md, Q-192): the only enemy effect on where a player can go. A leashed player walks, aims and shoots
/// as normal inside a circle around the enemy. It ends when they dash, when the enemy dies, freezes or is stunned, when the
/// floor under them is about to go, when the camera wall pulls them away, or by itself after a while. One at a time.
/// </summary>
public sealed partial class World
{
    /// <summary>How fast a leash reels someone in from further out than its radius (units per tick).</summary>
    private const float LeashReel = 0.19f;

    private readonly PlayerLeash?[] _leash = new PlayerLeash?[SimConstants.MaxPlayers];
    private readonly int[] _leashImmuneUntil = new int[SimConstants.MaxPlayers];
    /// <summary>The attack-token key the leash keeps until it ends, so nothing in the same group pins that player too.</summary>
    private readonly int[] _leashToken = new int[SimConstants.MaxPlayers];
    private readonly int[] _leashImmuneAfter = new int[SimConstants.MaxPlayers];

    /// <summary>The leash a player is on, or null.</summary>
    public PlayerLeash? Leash(int slot) => _leash[slot];

    internal void SetHpForTest(int slot, float hp) => _hp[slot] = hp;

    private void StartLeash(int slot, int enemyId, float radius, int ticks, int immuneTicks, int token)
    {
        _leash[slot] = new PlayerLeash(enemyId, radius, Tick + ticks);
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
        float reach = MathF.Max(l.Radius, now - LeashReel);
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

    private void MixLeashHash(ref ulong h)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (_leash[p] is PlayerLeash l)
            {
                StateHash.Mix(ref h, l.EnemyId);
                StateHash.Mix(ref h, l.Radius);
                StateHash.Mix(ref h, l.Until);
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
