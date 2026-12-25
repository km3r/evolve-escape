using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Encounters;

namespace Evolve.Core.Simulation;

/// <summary>
/// Boss rooms whose floor turns bad (Specimen Zero): what area pieces ask about an area, revive markers and second winds kept
/// on dry floor, and a boss's shots ending at its thresholds.
/// </summary>
public sealed partial class World
{
    /// <summary>A hazard that stays this long is floor to leave, not to wait out: markers move off it.</summary>
    private const int LastingTicks = 300;
    private const float DryClearance = 1f;

    /// <summary>
    /// A feature a boss or director made that hurts per tick, is on or warned, and lasts. Arena hazards have their own rule, and
    /// short bands (the Lockdown AI's live floor) come and go.
    /// </summary>
    private bool LastingHazard(in ArenaFeature f) =>
        f.Owner != FeatureOwnerArena && (f.Solid || f.State == FeatureState.Rising) && (f.LiveTicks < 0 || f.LiveTicks >= LastingTicks)
        && _content.FeatureKinds[f.Kind].Hurts?.DamagePerTick != null;

    /// <summary>True if a lasting hazard covers the point, with <paramref name="clearance"/> to spare.</summary>
    internal bool OnLastingHazard(float x, float y, float clearance = 0f)
    {
        foreach (ArenaFeature f in _features)
            if (LastingHazard(f) && x > f.MinX - clearance && x < f.MaxX + clearance && y > f.MinY - clearance && y < f.MaxY + clearance) return true;
        return false;
    }

    /// <summary>For bots: some lasting hazard is on, or has been warned for at least <paramref name="seenTicks"/>.</summary>
    internal bool AnyLastingHazard(int seenTicks)
    {
        foreach (ArenaFeature f in _features)
            if (LastingHazard(f) && (f.Solid || f.WarnUntil - Tick <= Math.Max(0, _content.FeatureKinds[f.Kind].WarningFrames - seenTicks))) return true;
        return false;
    }

    /// <summary>The nearest floor off every lasting hazard, with room for a teammate beside it; the point itself if there is none.</summary>
    internal (float X, float Y) NearestDryFloor(float x, float y)
    {
        for (float r = 0.5f; r <= 20f; r += 0.5f)
            for (int i = 0; i < 16; i++)
            {
                float a = i * MathF.PI / 8f, px = x + SimMath.Cos(a) * r, py = y + SimMath.Sin(a) * r;
                if (_arena.InBounds(px, py, DryClearance) && !_arena.Blocked(px, py, PlayerRadius) && !OnLastingHazard(px, py, DryClearance)) return (px, py);
            }
        return (x, y);
    }

    /// <summary>Revive markers on floor that floods move to the nearest dry floor, progress kept.</summary>
    private void KeepMarkersDry()
    {
        for (int m = 0; m < SimConstants.MaxPlayers; m++)
            if (_active[m] && _out[m] && !_left[m] && OnLastingHazard(_x[m], _y[m])) (_x[m], _y[m]) = NearestDryFloor(_x[m], _y[m]);
    }

    /// <summary>A breather deals no damage: the boss's own bullets and lobs in the air are gone.</summary>
    private void EndShotsOf(int enemyId)
    {
        _enemyBullets.RemoveAll(b => b.EnemyId == enemyId);
        for (int i = _pendingPools.Count - 1; i >= 0; i--)
        {
            if (_pendingPools[i].Enemy != enemyId) continue;
            int t = _pendingPools[i].Telegraph;
            _pendingPools.RemoveAt(i);
            _pendingBursts.RemoveAll(b => b.Telegraph == t);
            RemoveTelegraph(t);
        }
    }

    private sealed partial class EnemyRunner
    {
        public IReadOnlyDictionary<string, ArenaLayoutDef>? Layouts => world.ArenaLayouts;

        public bool PlayerUpAt(int slot, out float x, out float y)
        {
            (x, y) = (world._x[slot], world._y[slot]);
            return world._active[slot] && !world._out[slot];
        }

        public bool Hazardous(ObjectiveArea a)
        {
            float cx = (a.MinX + a.MaxX) * 0.5f, cy = (a.MinY + a.MaxY) * 0.5f;
            foreach (ArenaFeature f in world._features)
                if (f.State != FeatureState.Off && world._content.FeatureKinds[f.Kind].Hurts != null && f.Contains(cx, cy)) return true;
            return false;
        }

        public bool ReviveIn(ObjectiveArea a)
        {
            for (int m = 0; m < SimConstants.MaxPlayers; m++)
                if (world._active[m] && world._out[m] && !world._left[m] && world._reviveProgress[m] > 0f && a.Contains(world._x[m], world._y[m])) return true;
            return false;
        }

        public bool EnemyIn(string enemyId, ObjectiveArea a)
        {
            int def = world._content.EnemyIndex(enemyId);
            foreach (EnemyState e in world._enemies) if (e.Def == def && !e.Dead && a.Contains(e.X, e.Y)) return true;
            foreach (SpawnMarker m in world._spawner.Markers) if (m.Enemy == def && a.Contains(m.X, m.Y)) return true;
            return false;
        }
    }
}
