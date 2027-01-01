using System;
using System.Collections.Generic;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// What a step of the ladder switches on (Q-239): boss moves (<c>fromDifficulty</c> on a pattern condition, a director entry, an
/// adaptive number's <c>from</c>), enemies that take another's place (<see cref="EnemyVariantDef"/>), elite traits. The run's step
/// never changes, so nothing here is state.
/// </summary>
public sealed partial class World
{
    private readonly Dictionary<string, bool> _stepReached = new(StringComparer.Ordinal);

    /// <summary><see cref="StepReached"/> as one delegate: bosses ask for their numbers every tick.</summary>
    private Func<string, bool> Reached => _reached ??= StepReached;
    private Func<string, bool>? _reached;

    /// <summary>The run plays this step of the ladder or a later one. A run without a difficulty has reached none.</summary>
    internal bool StepReached(string difficultyId)
    {
        if (_stepReached.TryGetValue(difficultyId, out bool known)) return known;
        bool reached = _scaling.DifficultyId is string id && _content.Difficulty(id) is { } now && _content.Difficulty(difficultyId) is { } need && now.Order >= need.Order;
        return _stepReached[difficultyId] = reached;
    }

    /// <summary>A variant's share on this step (0 = it doesn't come).</summary>
    internal float VariantShare(EnemyVariantDef v)
    {
        (int order, float share) = (int.MinValue, 0f);
        foreach ((string step, float s) in v.Share)
            if (StepReached(step) && _content.Difficulty(step)!.Order is int o && o > order) (order, share) = (o, s);
        return share;
    }

    /// <summary>How fast a player walks with their build, units per second.</summary>
    internal float BotWalkSpeed(int p) => PlayerSpeed * (1f + (_content.Stats.ByRole(StatRole.MoveSpeed) is StatDef s ? PlayerStat(p, s).Value : 0f));

    /// <summary>A player's speed over the ground this tick, never faster than they walk (a dash is a walk that way).</summary>
    private (float X, float Y) WalkVelocity(int p)
    {
        float vx = (_x[p] - _prevX[p]) * SimConstants.TickRate, vy = (_y[p] - _prevY[p]) * SimConstants.TickRate;
        float walk = BotWalkSpeed(p);
        float v = SimMath.Sqrt(vx * vx + vy * vy);
        return v > walk ? (vx / v * walk, vy / v * walk) : (vx, vy);
    }

    /// <summary>The share of a shot's damage that gets past an enemy's shield (<see cref="EnemyShieldDef"/>): all of it from the side or behind.</summary>
    private float PastShield(in EnemyState e, in ProjectileState pr)
    {
        if (_content.EnemyList[e.Def].Shield is not { } shield || e.ShieldX == 0f && e.ShieldY == 0f || e.StunTicks > 0 || e.FrozenTicks > 0 || pr.Pierce > 0) return 1f;
        float v = SimMath.Sqrt(pr.VX * pr.VX + pr.VY * pr.VY);
        if (v < 1e-4f) return 1f;
        bool front = -(pr.VX * e.ShieldX + pr.VY * e.ShieldY) / v >= SimMath.Cos(shield.HalfAngleDegrees * MathF.PI / 180f);
        return front ? 1f - shield.Block : 1f;
    }

    /// <summary>Tests: change one enemy (stun it, heal it).</summary>
    internal void SetEnemyForTest(int id, int? stunTicks = null, float? hp = null)
    {
        ref EnemyState e = ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_enemies)[_enemyIndexById[id]];
        if (stunTicks is int s) e.StunTicks = s;
        if (hp is float h) e.Hp = h;
    }

    /// <summary>Tests: a boss's channel now.</summary>
    internal float ChannelForTest(int id, string channel) => FindEnemy(id) is EnemyState e ? ChannelValue(e, _content.EnemyPattern(e.Def)!, channel) : 0f;

    /// <summary>The rallying elites up now, found once a tick (derived, not state).</summary>
    private readonly List<(int Id, float X, float Y, EliteRallyDef Rally)> _rallies = [];

    private void FindRallies()
    {
        _rallies.Clear();
        foreach (EnemyState e in _enemies)
            if (!e.Dead && e.Elite >= 0 && _content.EliteTraits[e.Elite].Rally is { } r) _rallies.Add((e.Id, e.X, e.Y, r));
    }

    /// <summary>The best walking bonus a rallying elite near it gives (they never add up, and never to itself).</summary>
    private float RalliedBy(in EnemyState e)
    {
        float best = 0f;
        foreach ((int id, float x, float y, EliteRallyDef r) in _rallies)
            if (id != e.Id && r.SpeedBonus > best && (x - e.X) * (x - e.X) + (y - e.Y) * (y - e.Y) <= r.Radius * r.Radius) best = r.SpeedBonus;
        return best;
    }

    private sealed partial class WaveSpawner
    {
        /// <summary>
        /// The enemy a purchase becomes: itself, or a variant that takes its place on this step. Draws a number only when
        /// one could, so runs without variants keep their streams.
        /// </summary>
        private int Vary(int enemy, ref Pcg32 rng)
        {
            int[] variants = w._content.VariantsOf(enemy);
            if (variants.Length == 0) return enemy;
            float total = 0f;
            foreach (int v in variants) if (Comes(v)) total += w.VariantShare(w._content.EnemyList[v].Variant!);
            if (total <= 0f) return enemy;
            float r = rng.NextFloat();
            foreach (int v in variants)
            {
                if (!Comes(v)) continue;
                r -= w.VariantShare(w._content.EnemyList[v].Variant!);
                if (r >= 0f) continue;
                int[] cap = w._content.EnemyList[v].MaxAlive;
                return cap.Length == SimConstants.MaxPlayers && AliveOf(v) >= w._scaling.ByPlayers(cap) ? enemy : v;
            }
            return enemy;
        }

        private bool Comes(int variant)
        {
            string[] biomes = w._content.EnemyList[variant].Variant!.Biomes;
            return biomes.Length == 0 || w._scaling.Biome is string b && Array.IndexOf(biomes, b) >= 0;
        }

        /// <summary>Alive of exactly this type, markers included (<see cref="AliveOfType"/> counts an enemy's variants with it).</summary>
        private int AliveOf(int def)
        {
            int count = 0;
            foreach (EnemyState e in w._enemies) if (e.Def == def && !e.Dead) count++;
            foreach (SpawnMarker m in _spawnMarkers) if (m.Enemy == def) count++;
            return count;
        }
    }
}
