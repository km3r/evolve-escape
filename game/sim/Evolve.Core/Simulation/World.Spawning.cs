using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

public sealed partial class World
{
    /// <summary>
    /// Wave spawning and the threat budget (M3 architecture review R2; M4 Issue 2): the spend curve or rate, the
    /// starvation guard, per-type caps, spawn points and floor markers. A pure move out of <see cref="World"/>: the same
    /// RNG draws and hash order as before. Difficulty knobs (difficulty.md Base modes) come from <see cref="RunScaling"/>.
    /// </summary>
    /// <remarks>It still reads the world (enemies, players, arena, the objective's caps and vents) through <c>w</c>;
    /// narrowing that to an interface is a later step, once R3 settles arena features.</remarks>
    private sealed partial class WaveSpawner(World w)
    {
        private readonly List<SpawnMarker> _spawnMarkers = [];
        private float _spawnCredit;
        private float _threatSpent;
        private int _cappedTicks;
        private (int Enemy, int Elite, float Cost)? _pendingPurchase;
        private float _budgetAccrued;
        private int _lastGuardTick = -999;
        private float _curvePrev;

        /// <summary>Lockdown: vents spit in bursts every this many ticks (0 = every tick). Set by the objective.</summary>
        public int BurstTicks;

        public ReadOnlySpan<SpawnMarker> Markers => CollectionsMarshal.AsSpan(_spawnMarkers);
        public float ThreatSpent => _threatSpent;
        public int CappedTicks => _cappedTicks;
        /// <summary>The spend target: what the rate or the curve has accrued (scaled tick by tick).</summary>
        public float Target => _budgetAccrued;

        /// <summary>Fresh budget state for a new wave (the objective resets <see cref="BurstTicks"/>).</summary>
        public void StartWave()
        {
            _spawnCredit = 0f;
            _threatSpent = 0f;
            _cappedTicks = 0;
            _pendingPurchase = null;
            _budgetAccrued = 0f;
            _curvePrev = 0f;
            _lastGuardTick = -999;
        }

        /// <summary>Wave end: markers despawn with no effect.</summary>
        public void ClearMarkers() => _spawnMarkers.Clear();

        /// <summary>Move the markers <paramref name="move"/> says are on bad floor (a pit opened under them).</summary>
        public void MoveMarkers(Func<float, float, (float X, float Y)> move)
        {
            for (int i = 0; i < _spawnMarkers.Count; i++)
            {
                SpawnMarker m = _spawnMarkers[i];
                (float x, float y) = move(m.X, m.Y);
                if (x != m.X || y != m.Y) _spawnMarkers[i] = m with { X = x, Y = y };
            }
        }

        /// <summary>Mixed at the same point of <see cref="ComputeHash"/> as before the move.</summary>
        public void MixHash(ref ulong h)
        {
            StateHash.Mix(ref h, _spawnCredit);
            StateHash.Mix(ref h, _budgetAccrued);
            StateHash.Mix(ref h, _lastGuardTick);
            StateHash.Mix(ref h, _curvePrev);
            StateHash.Mix(ref h, _threatSpent);
            StateHash.Mix(ref h, _pendingPurchase is { } pp ? pp.Enemy * 97 + pp.Elite + 1 : 0);
            StateHash.Mix(ref h, _pendingPurchase?.Cost ?? 0f);
            foreach (SpawnMarker m in _spawnMarkers) { StateHash.Mix(ref h, m.Enemy); StateHash.Mix(ref h, m.Elite); StateHash.Mix(ref h, m.X); StateHash.Mix(ref h, m.Y); StateHash.Mix(ref h, m.SpawnTick); if (m.Parent != 0) StateHash.Mix(ref h, m.Parent); }
        }

        /// <summary>One wave tick: due markers spawn, the budget accrues and spends (or the per-second rate runs).</summary>
        public void Tick(CompiledWave wave)
        {
            WaveSpawnsDef spawns = wave.Def.Spawns;
            SpawnMarkedEnemies();
            bool breather = BossInBreather();
            if (spawns.Budget is WaveBudgetDef cb && cb.Rate == null)
            {
                // Curve budgets accrue their per-tick delta × the scales (so a soft-limit step or vent easing never jumps the total).
                float curve = CurveTarget(cb);
                if (!breather) _budgetAccrued += (curve - _curvePrev) * w.SoftLimitSpawnScale * w._objSpawnScale;
                _curvePrev = curve;
            }
            if (!breather && spawns.Budget is { Rate: float rate } rb && w._waveTicks >= spawns.StartDelaySeconds * SimConstants.TickRate)
            {
                // Ramp, then plateau (m3-wave-types.md §1); the soft-limit ramp and the objective's output scale multiply it.
                float t = (w._waveTicks - spawns.StartDelaySeconds * SimConstants.TickRate) / SimConstants.TickRate;
                float ramp = rb.RampSeconds <= 0f || t >= rb.RampSeconds ? 1f : rb.RampFrom + (1f - rb.RampFrom) * t / rb.RampSeconds;
                _budgetAccrued += rate * ramp * w._scaling.Budget(rb.PlayerMultiplier) * w.SoftLimitSpawnScale * w._objSpawnScale * SimConstants.TickSeconds;
            }
            bool burstTick = BurstTicks <= 0 || w._waveTicks % BurstTicks == 0; // Lockdown: vents spit in bursts
            if (spawns.Budget is WaveBudgetDef budget && !breather && burstTick) SpendBudget(wave, budget); // a boss breather brings no new adds
            else if (w._waveTicks >= spawns.StartDelaySeconds * SimConstants.TickRate)
            {
                _spawnCredit += spawns.PerSecond * SimConstants.TickSeconds;
                ref Pcg32 rng = ref w.Rng.System(RngSystem.Spawns);
                while (_spawnCredit >= 1f && w._enemies.Count + _spawnMarkers.Count < spawns.MaxAlive)
                {
                    int pick = PickFromPool(wave, ref rng);
                    if (TypeCapped(wave, pick)) pick = PickFromPool(wave, ref rng, float.MaxValue);
                    if (pick < 0) break; // every type is at its cap: wait
                    pick = Vary(pick, ref rng);
                    _spawnCredit -= 1f;
                    (float x, float y) = w.WaveSpawnPoints.Length > 0 ? DataSpawnPoint(ref rng, spawns) : EdgeSpawnPoint(ref rng, spawns.MinPlayerDistance);
                    Queue(pick, -1, x, y, w._scaling.EnemyHp(1f), w._scaling.SpawnMarker(spawns.SpawnMarkerTicks));
                }
                if (_spawnCredit > 1f) _spawnCredit = 1f; // at the alive cap: don't bank a burst
            }
        }

        /// <summary>A boss is in its breather (no new adds, levels-and-bosses.md boss framework).</summary>
        private bool BossInBreather()
        {
            foreach (EnemyState e in w._enemies)
                if (!e.Dead && e.BreatherTicks > 0) return true;
            return false;
        }

        /// <summary>The spend target: what the rate or the curve has accrued (scaled tick by tick).</summary>
        private float BudgetTarget(WaveBudgetDef b) => _budgetAccrued;

        /// <summary>The curve's unscaled cumulative target now (the total × the curve share, growing past the window when sustained).</summary>
        private float CurveTarget(WaveBudgetDef b)
        {
            float t = (w._waveTicks - w._wave!.Def.Spawns.StartDelaySeconds * SimConstants.TickRate) / (b.Seconds * SimConstants.TickRate);
            if (t <= 0f) return 0f;
            if (t >= 1f) return b.Threat * w._scaling.Budget(b.PlayerMultiplier) * (b.Sustain ? t : 1f); // sustained: keeps growing
            float pos = t * (b.Curve.Length - 1);
            int i = (int)pos;
            float share = b.Curve[i] + (b.Curve[i + 1] - b.Curve[i]) * (pos - i);
            return b.Threat * w._scaling.Budget(b.PlayerMultiplier) * share;
        }

        /// <summary>Spend the threat budget up to the curve (difficulty.md spawn rules, G23).</summary>
        private void SpendBudget(CompiledWave wave, WaveBudgetDef b)
        {
            RunScaling sc = w._scaling;
            int maxAlive = sc.ByPlayers(b.MaxAlive);
            float target = BudgetTarget(b);
            ref Pcg32 rng = ref w.Rng.System(RngSystem.Spawns);
            bool capped = false;
            while (true)
            {
                if (_pendingPurchase == null)
                {
                    int enemy = Vary(PickFromPool(wave, ref rng), ref rng);
                    int elite = -1;
                    float cost = w._content.EnemyList[enemy].ThreatCost;
                    if (rng.NextFloat() < sc.EliteChance(b.EliteChance, b.EliteChanceMultiplier) && w.RollEliteTrait(w._content.EnemyList[enemy].Id) is string trait)
                    {
                        elite = w._content.EliteTraitIndex(trait);
                        cost *= b.EliteThreatMultiplier;
                    }
                    _pendingPurchase = (enemy, elite, cost);
                }
                (int e, int el, float c) = _pendingPurchase.Value;
                if (_threatSpent + c > target + 1e-4f)
                {
                    // Starvation guard (Purge): below the floor of alive enemies the next purchase is due now, at most 10/s.
                    bool starving = b.MinAlive.Length == 4 && w._enemies.Count + _spawnMarkers.Count < sc.BudgetCount(sc.ByPlayers(b.MinAlive))
                                    && w._waveTicks - _lastGuardTick >= SimConstants.TickRate / 10
                                    && w._waveTicks >= wave.Def.Spawns.StartDelaySeconds * SimConstants.TickRate
                                    && w._enemies.Count + _spawnMarkers.Count < Math.Min(maxAlive, w._objAliveCap);
                    if (!starving) break;
                    _lastGuardTick = w._waveTicks;
                    target = _threatSpent + c;
                    if (b.Rate != null) _budgetAccrued = MathF.Max(_budgetAccrued, target);
                }
                if (TypeCapped(wave, e))
                {
                    int other = PickFromPool(wave, ref rng, target - _threatSpent);
                    if (other < 0) break; // nothing affordable under its cap: wait with the purchase held
                    other = Vary(other, ref rng);
                    _pendingPurchase = (other, -1, w._content.EnemyList[other].ThreatCost);
                    continue;
                }
                if (w._enemies.Count + _spawnMarkers.Count >= Math.Min(maxAlive, w._objAliveCap))
                {
                    capped = true;
                    _threatSpent = MathF.Max(_threatSpent, target - c); // paused: hold one purchase, drop the rest (no catch-up)
                    break;
                }
                ref Pcg32 placement = ref w.Rng.System(RngSystem.Spawns);
                (float x, float y) = w._content.EnemyList[e].FloorSpawn is FloorSpawnDef floor && FloorSpawnPoint(ref placement, e, floor) is (float, float) open ? open
                    : w._objSpawnPoints.Count > 0 ? VentSpawnPoint(ref placement) // Lockdown: out of the open vents
                    : w.WaveSpawnPoints.Length > 0 ? DataSpawnPoint(ref placement, wave.Def.Spawns) // the arena's vents / gates
                    : EdgeSpawnPoint(ref placement, wave.Def.Spawns.MinPlayerDistance);
                Queue(e, el, x, y, sc.EnemyHp(sc.ByPlayers(b.EnemyHpMultiplier)), sc.SpawnMarker(wave.Def.Spawns.SpawnMarkerTicks));
                _threatSpent += c;
                _pendingPurchase = null;
            }
            if (capped) _cappedTicks++;
        }

        /// <summary>Alive enemies of a type and its variants, spawn markers included (they're about to act).</summary>
        public int AliveOfType(int def)
        {
            int count = 0;
            foreach (EnemyState e in w._enemies)
                if (!e.Dead && (e.Def == def || w._content.BaseOf(e.Def) == def)) count++;
            foreach (SpawnMarker m in _spawnMarkers)
                if (m.Enemy == def || w._content.BaseOf(m.Enemy) == def) count++;
            return count;
        }

        /// <summary>True if one more of this type would break its per-type cap this wave (G23).</summary>
        private bool TypeCapped(CompiledWave wave, int def) =>
            wave.TypeCaps != null && wave.TypeCaps.TryGetValue(w._content.BaseOf(def), out int[]? caps) && AliveOfType(w._content.BaseOf(def)) >= w._scaling.ByPlayers(caps);

        /// <summary>
        /// Re-pick (Spawns stream) among pool types under their cap that cost at most <paramref name="maxCost"/>, by pool
        /// weight; -1 if none fits.
        /// </summary>
        private int PickFromPool(CompiledWave wave, ref Pcg32 rng, float maxCost)
        {
            float[] weights = wave.Def.Spawns.PoolWeights;
            bool weighted = weights.Length == wave.Pool.Length;
            float total = 0f;
            for (int i = 0; i < wave.Pool.Length; i++)
                if (Fits(i)) total += weighted ? weights[i] : 1f;
            if (total <= 0f) return -1;
            float r = rng.NextFloat() * total;
            int last = -1;
            for (int i = 0; i < wave.Pool.Length; i++)
            {
                if (!Fits(i)) continue;
                last = wave.Pool[i];
                r -= weighted ? weights[i] : 1f;
                if (r < 0f) return last;
            }
            return last;

            bool Fits(int i) => (!weighted || weights[i] > 0f) && InDifficulty(wave, i) && w._content.EnemyList[wave.Pool[i]].ThreatCost <= maxCost + 1e-4f && !TypeCapped(wave, wave.Pool[i]);
        }

        private int PickFromPool(CompiledWave wave, ref Pcg32 rng)
        {
            float[] weights = wave.Def.Spawns.PoolWeights;
            if (weights.Length != wave.Pool.Length) return wave.Pool[rng.NextInt(wave.Pool.Length)];
            float total = 0f;
            for (int i = 0; i < weights.Length; i++) if (InDifficulty(wave, i)) total += weights[i];
            float r = rng.NextFloat() * total;
            int last = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (!InDifficulty(wave, i)) continue;
                last = i;
                r -= weights[i];
                if (r < 0f) return wave.Pool[i];
            }
            return wave.Pool[last];
        }

        /// <summary>False for a pool enemy that only comes from a harder difficulty than this run's.</summary>
        private bool InDifficulty(CompiledWave wave, int i)
        {
            Dictionary<string, string> from = wave.Def.Spawns.FromDifficulty;
            if (from.Count == 0 || !from.TryGetValue(w._content.EnemyList[wave.Pool[i]].Id, out string? least)) return true;
            return w.StepReached(least);
        }

        public void Queue(int enemy, int elite, float x, float y, float hpScale, int markerTicks)
        {
            w._waveSpawned++;
            if (markerTicks <= 0)
            {
                w.SpawnEnemy(w._content.EnemyList[enemy].Id, x, y, elite, hpScale);
                return;
            }
            _spawnMarkers.Add(new SpawnMarker(enemy, elite, x, y, hpScale, w.Tick + markerTicks));
        }

        private void SpawnMarkedEnemies()
        {
            for (int i = 0; i < _spawnMarkers.Count; i++)
            {
                SpawnMarker m = _spawnMarkers[i];
                if (w.Tick < m.SpawnTick) continue;
                w.SpawnEnemy(w._content.EnemyList[m.Enemy].Id, m.X, m.Y, m.Elite, m.HpScale);
                if (m.Parent > 0) CollectionsMarshal.AsSpan(w._enemies)[^1].Parent = m.Parent;
                _spawnMarkers.RemoveAt(i--);
            }
        }

        private (float X, float Y) EdgeSpawnPoint(ref Pcg32 rng, float minDistance)
        {
            float halfW = w._arena.HalfWidth - 1f, halfD = w._arena.HalfDepth - 1f;
            float x = 0f, y = 0f;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int side = rng.NextInt(4);
                float t = rng.NextFloat() * 2f - 1f;
                (x, y) = side switch
                {
                    0 => (t * halfW, halfD),
                    1 => (t * halfW, -halfD),
                    2 => (halfW, t * halfD),
                    _ => (-halfW, t * halfD),
                };
                bool clear = !w._arena.Blocked(x, y, w._maxEnemyRadius);
                for (int p = 0; p < SimConstants.MaxPlayers && clear; p++)
                {
                    if (!w._active[p]) continue;
                    float dx = x - w._x[p], dy = y - w._y[p];
                    clear = dx * dx + dy * dy >= minDistance * minDistance;
                }
                if (clear) break;
            }
            return (x, y);
        }

        /// <summary>An open spot on the floor for a plant, or null when it finds none (then it comes in like the rest).</summary>
        private (float X, float Y)? FloorSpawnPoint(ref Pcg32 rng, int def, FloorSpawnDef d)
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float x = (rng.NextFloat() * 2f - 1f) * (w._arena.HalfWidth - 2.5f), y = (rng.NextFloat() * 2f - 1f) * (w._arena.HalfDepth - 2.5f);
                bool ok = !w._arena.Blocked(x, y, 1f) && !w.OverPit(x, y);
                for (int p = 0; p < SimConstants.MaxPlayers && ok; p++)
                    if (w._active[p] && !w._out[p]) ok = Far(x, y, w._x[p], w._y[p], d.FromPlayers);
                foreach (EnemyState o in w._enemies)
                    if (ok && !o.Dead && (o.Def == def || w.IsObjectiveTarget(o))) ok = Far(x, y, o.X, o.Y, o.Def == def ? d.FromOwnKind : d.FromObjectives);
                foreach (SpawnMarker m in _spawnMarkers)
                    if (ok && m.Enemy == def) ok = Far(x, y, m.X, m.Y, d.FromOwnKind);
                foreach (Encounters.ObjectiveZone z in w.ObjectiveZones)
                    if (ok) ok = Far(x, y, z.X, z.Y, z.Radius + d.FromObjectives);
                foreach (ArenaFeature f in w._features)
                    if (ok) ok = !f.Contains(x - d.FromHazards, y) && !f.Contains(x + d.FromHazards, y) && !f.Contains(x, y - d.FromHazards) && !f.Contains(x, y + d.FromHazards) && !f.Contains(x, y);
                if (ok) return (x, y);
            }
            return null;

            static bool Far(float ax, float ay, float bx, float by, float min) => (ax - bx) * (ax - bx) + (ay - by) * (ay - by) >= min * min;
        }

        /// <summary>A spawn vent or gate from the wave's data (≥ the point distance from every player; else the farthest), jittered.</summary>
        private (float X, float Y) DataSpawnPoint(ref Pcg32 rng, WaveSpawnsDef spawns)
        {
            float[][] pts = w.WaveSpawnPoints;
            Span<int> ok = stackalloc int[pts.Length];
            int count = 0, far = 0;
            float farD = -1f;
            for (int i = 0; i < pts.Length; i++)
            {
                float near = float.MaxValue;
                for (int p = 0; p < SimConstants.MaxPlayers; p++)
                {
                    if (!w._active[p]) continue;
                    float dx = pts[i][0] - w._x[p], dy = pts[i][1] - w._y[p];
                    near = MathF.Min(near, SimMath.Sqrt(dx * dx + dy * dy));
                }
                if (near >= spawns.PointMinPlayerDistance) ok[count++] = i;
                if (near > farD) { farD = near; far = i; }
            }
            int pick = count > 0 ? ok[rng.NextInt(count)] : far;
            float a = rng.NextFloat() * MathF.Tau;
            return w._arena.Resolve(pts[pick][0] + SimMath.Cos(a) * 1.2f, pts[pick][1] + SimMath.Sin(a) * 1.2f, w._maxEnemyRadius);
        }

        /// <summary>A spawn point next to one of the open vents (the objective's spawn points), jittered.</summary>
        private (float X, float Y) VentSpawnPoint(ref Pcg32 rng)
        {
            (float x, float y) = w._objSpawnPoints[rng.NextInt(w._objSpawnPoints.Count)];
            float a = rng.NextFloat() * MathF.Tau;
            return w._arena.Resolve(x + SimMath.Cos(a) * 1.5f, y + SimMath.Sin(a) * 1.5f, w._maxEnemyRadius);
        }
    }
}
