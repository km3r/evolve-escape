using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;

namespace Evolve.Core.Simulation;

/// <summary>
/// A thing the team protects (long-lift.md: a lift engine). Not an enemy and not a player: no statuses, no friendly fire, only
/// enemies that go for it hurt it. Its objective owns the rules (repair, stopping, restarting); the world keeps where it is,
/// its HP and who can reach it.
/// </summary>
public struct GuardedState
{
    public float X, Y, HalfW, HalfD, Hp, MaxHp;
    public bool Running;
    /// <summary>Nothing can hurt it before this tick.</summary>
    public int SafeUntil;
    /// <summary>The last tick something hurt it (-1 = never).</summary>
    public int LastHurt;
    /// <summary>0-1: how far a stopped one is towards starting again.</summary>
    public float Restart;

    public readonly ObjectiveArea Area => new(X - HalfW, Y - HalfD, X + HalfW, Y + HalfD);

    /// <summary>The closest point of its body, and how far that is.</summary>
    public readonly (float X, float Y, float Distance) Edge(float x, float y)
    {
        float ex = Math.Clamp(x, X - HalfW, X + HalfW), ey = Math.Clamp(y, Y - HalfD, Y + HalfD);
        float dx = ex - x, dy = ey - y;
        return (ex, ey, SimMath.Sqrt(dx * dx + dy * dy));
    }
}

public sealed partial class World
{
    private readonly List<GuardedState> _guarded = [];
    private FlowField? _guardFlow; // rebuilt from _guarded and the walls every few ticks

    /// <summary>The objective's guarded things (Ascend's engines), for bots, the HUD and the scene.</summary>
    public IReadOnlyList<GuardedState> Guarded => _guarded;

    /// <summary>Where the objective lets enemies in right now (Ascend: the landing the lift passes); empty = the wave's own points.</summary>
    public IReadOnlyList<(float X, float Y)> CalledSpawns => _objSpawnPoints;

    private bool Attackable(in GuardedState g) => g.Running && Tick >= g.SafeUntil;

    /// <summary>The closest guarded thing an enemy can go for: the nearest point of its body.</summary>
    private bool NearestGuarded(float x, float y, out int index, out float gx, out float gy, out float distance)
    {
        (index, gx, gy, distance) = (-1, 0f, 0f, float.MaxValue);
        for (int i = 0; i < _guarded.Count; i++)
        {
            GuardedState g = _guarded[i];
            if (!Attackable(g)) continue;
            (float ex, float ey, float d) = g.Edge(x, y);
            if (d < distance) (index, gx, gy, distance) = (i, ex, ey, d);
        }
        return index >= 0;
    }

    /// <summary>The way to the closest guarded thing that can be attacked, round walls; (0, 0) beside it or without one.</summary>
    private (float X, float Y) GuardDirection(float x, float y) => _guardFlow?.Direction(x, y) ?? (0f, 0f);

    /// <summary>Aim the second path field at the floor all round every guarded thing, so a crowd spreads over its sides.</summary>
    private void BuildGuardFlow()
    {
        if (_guarded.Count == 0) { _guardFlow = null; return; }
        if (Tick % FlowRebuildTicks != 0 && _guardFlow != null) return;
        _guardFlow ??= new FlowField(_flow);
        var at = new List<(float X, float Y)>();
        foreach (GuardedState g in _guarded)
        {
            if (!Attackable(g)) continue;
            float out_ = _flow.CellSize * 0.75f;
            for (float x = g.X - g.HalfW; x <= g.X + g.HalfW; x += _flow.CellSize) { at.Add((x, g.Y - g.HalfD - out_)); at.Add((x, g.Y + g.HalfD + out_)); }
            for (float y = g.Y - g.HalfD; y <= g.Y + g.HalfD; y += _flow.CellSize) { at.Add((g.X - g.HalfW - out_, y)); at.Add((g.X + g.HalfW + out_, y)); }
        }
        _guardFlow.Build(at.ToArray());
    }

    /// <summary>What every enemy that holds the objective back takes off its progress together (Hook Drones, a sitting Ballast).</summary>
    public float ObjectiveDrag
    {
        get
        {
            float sum = 0f;
            foreach (EnemyState e in _enemies) if (!e.Dead) sum += e.Drag + e.Weight;
            return sum;
        }
    }

    private sealed partial class EnemyRunner
    {
        public void HookTo(float x, float y, float drag) => (Me.Hooked, Me.HookX, Me.HookY, Me.Drag) = (true, x, y, drag);
    }

    private void HurtGuarded(int index, float damage)
    {
        GuardedState g = _guarded[index];
        if (!Attackable(g)) return;
        g.Hp = MathF.Max(0f, g.Hp - damage);
        g.LastHurt = Tick;
        _guarded[index] = g;
    }

    private void PushEnemiesFrom(float x, float y, float radius, float distance)
    {
        Span<EnemyState> enemies = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            float dx = enemies[i].X - x, dy = enemies[i].Y - y;
            if (!enemies[i].Dead && dx * dx + dy * dy <= radius * radius) PushEnemy(ref enemies[i], x, y, distance);
        }
    }

    private void MixGuardedHash(ref ulong h)
    {
        foreach (GuardedState g in _guarded)
        {
            StateHash.Mix(ref h, g.X);
            StateHash.Mix(ref h, g.Y);
            StateHash.Mix(ref h, g.Hp);
            StateHash.Mix(ref h, g.Running ? 1 : 0);
            StateHash.Mix(ref h, g.SafeUntil);
            StateHash.Mix(ref h, g.LastHurt);
            StateHash.Mix(ref h, g.Restart);
        }
    }
}
