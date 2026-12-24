using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Enemies;

namespace Evolve.Core.Simulation;

/// <summary>
/// Biome 2 floor hazards (docs/design/content/biomes/overgrown-labs.md): static arena features on a timetable (spore
/// vents, falling floor), what may rest on bad floor (nothing over a pit; revive markers off acid and spores too), and
/// what an enemy still does when the floor kills it.
/// </summary>
public sealed partial class World
{
    // ---------------------------------------------------------------- timetables

    private readonly List<(FeatureRequest Request, FeatureScheduleDef Schedule)> _featureSchedules = [];

    /// <summary>
    /// Starts every timed feature whose warning is due this wave tick. Stateless: the wave clock and the data say when, so a
    /// repeat can't drift, and the instance then lives as any timed feature (rising, on, gone).
    /// </summary>
    private void TickFeatureSchedules()
    {
        if (_featureSchedules.Count == 0 || _wave == null || _waveResult.Status != Encounters.ObjectiveStatus.Running) return;
        foreach ((FeatureRequest request, FeatureScheduleDef s) in _featureSchedules)
        {
            int warn = _content.FeatureKinds[request.Kind].WarningFrames, since = _waveTicks - (s.StartFrames - warn);
            if (since < 0 || (s.EveryFrames is int every ? since % every != 0 : since != 0)) continue;
            AddFeature(request with { WarnTicks = warn });
        }
    }

    /// <summary>Arenas with timed features only, so every older arena keeps its hash.</summary>
    private void MixScheduleHash(ref ulong h)
    {
        if (_children.Count > 0) StateHash.Mix(ref h, _children.Count);
        if (_featureSchedules.Count == 0) return;
        foreach (ArenaFeature f in _features)
        {
            if (f.Owner != FeatureOwnerArena) continue;
            StateHash.Mix(ref h, f.Kind * 4 + (int)f.State);
            StateHash.Mix(ref h, f.WarnUntil);
            StateHash.Mix(ref h, f.MinX);
            StateHash.Mix(ref h, f.MinY);
        }
    }

    // ---------------------------------------------------------------- resting on bad floor

    private const float PickupRestRadius = 0.3f, MarkerClearance = 1f;

    private bool AnyPit()
    {
        foreach ((_, _, bool pit) in _wallsApplied) if (pit) return true;
        return false;
    }

    /// <summary>True over a pit that is open now.</summary>
    public bool OverPit(float x, float y)
    {
        foreach ((Rect r, _, bool pit) in _wallsApplied) if (pit && r.Contains(x, y)) return true;
        return false;
    }

    /// <summary>
    /// Pickups, heals and spawn markers over a pit go to its edge: the ones it opened under, and a pickup whose player walked
    /// off while it was flying across. (Players, revive markers and enemies are pushed out by <see cref="ApplyWalls"/>.)
    /// </summary>
    private void SettleOnFloor()
    {
        if (!AnyPit()) return;
        foreach (ref PickupState k in CollectionsMarshal.AsSpan(_pickups))
            if (k.X == k.PrevX && k.Y == k.PrevY && OverPit(k.X, k.Y)) (k.X, k.Y) = _arena.Resolve(k.X, k.Y, PickupRestRadius);
        foreach (ref HealPickupState k in CollectionsMarshal.AsSpan(_heals))
            if (OverPit(k.X, k.Y)) (k.X, k.Y) = _arena.Resolve(k.X, k.Y, PickupRestRadius);
        _spawner.MoveMarkers((x, y) => OverPit(x, y) ? _arena.Resolve(x, y, _maxEnemyRadius) : (x, y));
    }

    /// <summary>True in an arena hazard that is on and hurts per tick (acid, spores): no place for a revive marker.</summary>
    private bool OnArenaHazard(float x, float y)
    {
        foreach (ArenaFeature f in _features)
            if (f.Owner == FeatureOwnerArena && f.Solid && _content.FeatureKinds[f.Kind].Hurts?.DamagePerTick != null && f.Contains(x, y)) return true;
        return false;
    }

    /// <summary>
    /// The nearest floor with room for a teammate beside the marker: off every arena hazard that is on or warned, off gas and
    /// out of walls and pits. Rings of 16 points, nearest ring first; the point itself if the whole room is bad.
    /// </summary>
    private (float X, float Y) NearestSafeFloor(float x, float y)
    {
        for (float r = 0.5f; r <= 15f; r += 0.5f)
            for (int i = 0; i < 16; i++)
            {
                float a = i * MathF.PI / 8f, px = x + SimMath.Cos(a) * r, py = y + SimMath.Sin(a) * r;
                if (_arena.InBounds(px, py, MarkerClearance) && !_arena.Blocked(px, py, PlayerRadius) && SafeFloor(px, py)) return (px, py);
            }
        return (x, y);
    }

    private bool SafeFloor(float x, float y)
    {
        foreach (ArenaFeature f in _features)
        {
            if (f.State == FeatureState.Off || f.Owner == FeatureOwnerObjective && !ShareHurts(_content.FeatureKinds[f.Kind])) continue;
            float cx = Math.Clamp(x, f.MinX, f.MaxX), cy = Math.Clamp(y, f.MinY, f.MaxY), reach = MarkerClearance;
            if (f.Radius > 0f) (cx, cy, reach) = (f.CenterX, f.CenterY, f.Radius + MarkerClearance);
            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < reach * reach) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- floor kills and children

    /// <summary>IDs of this wave's children (<see cref="EnemyDef.CountsForQuota"/> false): their kills aren't quota.</summary>
    private readonly HashSet<int> _children = [];

    /// <summary>The floor killed it: no credit, no drops, no elite burst, but behaviours that say "any cause" still get their death (a Splitter splits).</summary>
    private void EnvironmentDeath(in EnemyState e, int index)
    {
        if (e.Behaviour == null) return;
        IReadOnlyList<CompiledBehaviour> behaviours = _content.EnemyBehaviours(e.Def);
        for (int b = 0; b < behaviours.Count; b++)
        {
            if (!behaviours[b].Behaviour.OnEnvironmentDeath) continue;
            _enemyRunner.Begin(index, behaviours[b].Behaviour, b);
            behaviours[b].Behaviour.OnKilled(behaviours[b].Params, ref e.Behaviour[b], _enemyRunner);
        }
    }

    /// <summary>The wave's enemy HP multiplier for an enemy that isn't bought from the budget.</summary>
    private float WaveEnemyHpScale => _scaling.EnemyHp(_wave?.Def.Spawns.Budget is WaveBudgetDef b ? _scaling.ByPlayers(b.EnemyHpMultiplier) : 1f);

    /// <summary>The fuse of the burst an elite leaves when it dies here, or 0 (no such trait, or off screen: it fizzles).</summary>
    private int EliteBurstTicks(in EnemyState e) =>
        e.Elite >= 0 && _content.EliteTraits[e.Elite].DeathBurst is EliteDeathBurstDef burst && OnScreen(e.X, e.Y) ? _scaling.AttackTelegraph(burst.FuseTicks) : 0;
}
