using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Evolve.Sim
{
    /// <summary>
    /// The whole game state and rules for one run, advanced in fixed ticks by <see cref="Step"/>.
    /// Pure C#: no engine types, no device reads, no wall-clock time, no allocations per tick after warm-up.
    /// Same config + same seed + same inputs = same state, which <see cref="ComputeHash"/> lets you check.
    ///
    /// Entity data is stored as parallel arrays. Enemies and projectiles are densely packed:
    /// indices 0..Count-1 are alive, and removal swaps the last entry into the hole.
    /// Indices therefore change between ticks; use EnemyId for anything that must follow one enemy.
    /// Renderers may read the public arrays but must never write to them.
    /// </summary>
    public sealed class World
    {
        public const int MaxPlayers = 4;

        public readonly SimConfig Config;
        public readonly ArenaGrid Grid;
        public readonly SimProfile Profile = new SimProfile();
        public readonly List<SimEvent> Events = new List<SimEvent>(4096);

        public int Tick { get; private set; }
        public int WaveIndex { get; private set; }
        public int WaveTick { get; private set; }
        public bool RunOver { get; private set; }

        // ---- Players (index = player slot) ----
        public readonly bool[] PlayerActive = new bool[MaxPlayers];
        public readonly bool[] PlayerOut = new bool[MaxPlayers];
        public readonly bool[] PlayerAiming = new bool[MaxPlayers];
        public readonly float[] PlayerX = new float[MaxPlayers];
        public readonly float[] PlayerY = new float[MaxPlayers];
        public readonly float[] PlayerPrevX = new float[MaxPlayers];
        public readonly float[] PlayerPrevY = new float[MaxPlayers];
        public readonly float[] PlayerHp = new float[MaxPlayers];
        /// <summary>Last aim direction (unit vector) while the stick was outside the deadzone.</summary>
        public readonly float[] PlayerAimX = new float[MaxPlayers];
        public readonly float[] PlayerAimY = new float[MaxPlayers];
        /// <summary>Shot counters per player, for tests and balance stats.</summary>
        public readonly int[] ShotsAuto = new int[MaxPlayers];
        public readonly int[] ShotsAimed = new int[MaxPlayers];
        public readonly int[] ShotsAimedFallback = new int[MaxPlayers];

        private readonly int[] _hurtCooldown = new int[MaxPlayers];
        private readonly float[] _autoCooldown = new float[MaxPlayers];
        private readonly float[] _aimedCooldown = new float[MaxPlayers];

        // ---- Enemies ----
        public int EnemyCount { get; private set; }
        public readonly float[] EnemyX, EnemyY, EnemyPrevX, EnemyPrevY, EnemyHp;
        public readonly int[] EnemyId;
        private readonly bool[] _enemyDead;
        private readonly float[] _moveX, _moveY;
        private int _nextEnemyId;

        // ---- Projectiles ----
        public int ProjectileCount { get; private set; }
        public readonly float[] ProjX, ProjY, ProjPrevX, ProjPrevY, ProjVX, ProjVY, ProjDamage;
        public readonly int[] ProjLife;
        public readonly byte[] ProjOwner;

        // ---- Systems ----
        private readonly SpatialHash _enemyHash;
        private readonly FlowField _flow;
        private readonly int[] _goalCells = new int[MaxPlayers];
        private Pcg32 _spawnRng;
        private Pcg32 _stressRng;
        private float _spawnAccumulator;
        private int _stressOwner;
        private readonly float _dt;

        public World(SimConfig config)
        {
            config.Validate();
            Config = config;
            Grid = new ArenaGrid(config);
            _dt = 1f / config.TickRate;

            int me = config.MaxEnemies;
            EnemyX = new float[me]; EnemyY = new float[me];
            EnemyPrevX = new float[me]; EnemyPrevY = new float[me];
            EnemyHp = new float[me]; EnemyId = new int[me];
            _enemyDead = new bool[me]; _moveX = new float[me]; _moveY = new float[me];

            int mp = config.MaxProjectiles;
            ProjX = new float[mp]; ProjY = new float[mp];
            ProjPrevX = new float[mp]; ProjPrevY = new float[mp];
            ProjVX = new float[mp]; ProjVY = new float[mp];
            ProjDamage = new float[mp]; ProjLife = new int[mp]; ProjOwner = new byte[mp];

            _enemyHash = new SpatialHash(Grid, me);
            _flow = new FlowField(Grid);
            _spawnRng = new Pcg32(config.Seed, 1);
            _stressRng = new Pcg32(config.Seed, 2);

            for (int p = 0; p < config.PlayerCount; p++) ActivatePlayer(p);

            RebuildFlowField();
            _enemyHash.Build(EnemyX, EnemyY, 0);
        }

        private static readonly float[] SpawnX = { -2f, 2f, -2f, 2f };
        private static readonly float[] SpawnY = { -2f, -2f, 2f, 2f };

        /// <summary>
        /// A player joins mid-run ("press A to join"). They appear at their slot's spawn point with full HP.
        /// Does nothing if the slot is already active.
        /// </summary>
        public void JoinPlayer(int player)
        {
            if (PlayerActive[player]) return;
            ActivatePlayer(player);
            RebuildFlowField();
        }

        /// <summary>A player leaves (dropped controller, quit). Their slot becomes free.</summary>
        public void LeavePlayer(int player)
        {
            if (!PlayerActive[player]) return;
            PlayerActive[player] = false;
            PlayerOut[player] = false;
            PlayerAiming[player] = false;
            RebuildFlowField();
        }

        private void ActivatePlayer(int p)
        {
            PlayerActive[p] = true;
            PlayerOut[p] = false;
            PlayerX[p] = PlayerPrevX[p] = SpawnX[p];
            PlayerY[p] = PlayerPrevY[p] = SpawnY[p];
            PlayerHp[p] = Config.PlayerMaxHp;
            PlayerAimX[p] = 1f;
            PlayerAimY[p] = 0f;
            _hurtCooldown[p] = 0;
            _autoCooldown[p] = 0f;
            _aimedCooldown[p] = 0f;
        }

        /// <summary>The flow field enemies steer by. Read-only for debug drawing.</summary>
        public FlowField Flow => _flow;

        /// <summary>Advance one tick. <paramref name="inputs"/> has one entry per player slot (length >= PlayerCount).</summary>
        public void Step(PlayerInput[] inputs)
        {
            Events.Clear();
            if (RunOver)
            {
                Tick++;
                return;
            }

            bool prof = Profile.Enabled;
            long t = prof ? Stopwatch.GetTimestamp() : 0;

            Array.Copy(PlayerX, PlayerPrevX, MaxPlayers);
            Array.Copy(PlayerY, PlayerPrevY, MaxPlayers);
            Array.Copy(EnemyX, EnemyPrevX, EnemyCount);
            Array.Copy(EnemyY, EnemyPrevY, EnemyCount);
            Array.Copy(ProjX, ProjPrevX, ProjectileCount);
            Array.Copy(ProjY, ProjPrevY, ProjectileCount);

            if (Tick % Config.FlowFieldRebuildTicks == 0) RebuildFlowField();
            if (prof) t = Profile.Mark(SimPhase.FlowField, t);

            // Uses the enemy hash built at the end of the previous tick (enemies haven't changed since).
            UpdatePlayers(inputs);
            if (prof) t = Profile.Mark(SimPhase.Players, t);

            UpdateEnemies();
            if (prof) t = Profile.Mark(SimPhase.Enemies, t);

            _enemyHash.Build(EnemyX, EnemyY, EnemyCount);
            if (prof) t = Profile.Mark(SimPhase.HashBuild, t);

            UpdateContacts();
            if (prof) t = Profile.Mark(SimPhase.Contacts, t);

            UpdateProjectiles();
            CompactEnemies();
            if (prof) t = Profile.Mark(SimPhase.Projectiles, t);

            if (Config.Mode == SpawnMode.Stress) SpawnStress();
            else SpawnWave();
            if (prof) t = Profile.Mark(SimPhase.Spawning, t);

            _enemyHash.Build(EnemyX, EnemyY, EnemyCount);
            if (prof)
            {
                Profile.Mark(SimPhase.HashBuild, t);
                Profile.Steps++;
            }

            if (Config.Mode == SpawnMode.Wave)
            {
                WaveTick++;
                if (WaveTick >= Config.WaveDurationTicks) EndWave();
            }

            Tick++;
        }

        /// <summary>Add an enemy at a position (debug tooling and tests). Returns its index, or -1 if full.</summary>
        public int AddEnemy(float x, float y)
        {
            if (EnemyCount >= Config.MaxEnemies) return -1;
            int i = EnemyCount++;
            EnemyX[i] = EnemyPrevX[i] = x;
            EnemyY[i] = EnemyPrevY[i] = y;
            EnemyHp[i] = Config.EnemyMaxHp;
            EnemyId[i] = _nextEnemyId++;
            _enemyDead[i] = false;
            return i;
        }

        /// <summary>Set a player's HP directly (debug tooling and tests).</summary>
        public void SetPlayerHp(int player, float hp)
        {
            PlayerHp[player] = hp;
        }

        // ------------------------------------------------------------------ players

        private void UpdatePlayers(PlayerInput[] inputs)
        {
            SimConfig c = Config;
            float step = c.PlayerSpeed * _dt;
            float dead2 = c.AimDeadzone * c.AimDeadzone;

            for (int p = 0; p < MaxPlayers; p++)
            {
                if (!PlayerActive[p] || PlayerOut[p]) continue;
                PlayerInput input = inputs[p];

                float mx = input.MoveX, my = input.MoveY;
                float m2 = mx * mx + my * my;
                if (m2 > 1f)
                {
                    float inv = 1f / MathF.Sqrt(m2);
                    mx *= inv;
                    my *= inv;
                }
                float px = PlayerX[p], py = PlayerY[p];
                MoveWithObstacles(ref px, ref py, mx * step, my * step, c.PlayerRadius);
                PlayerX[p] = px;
                PlayerY[p] = py;

                float a2 = input.AimX * input.AimX + input.AimY * input.AimY;
                bool aiming = a2 >= dead2 && a2 > 0f;
                PlayerAiming[p] = aiming;
                if (aiming)
                {
                    float inv = 1f / MathF.Sqrt(a2);
                    PlayerAimX[p] = input.AimX * inv;
                    PlayerAimY[p] = input.AimY * inv;
                }

                // Auto weapon: fires at the nearest enemy in range.
                _autoCooldown[p] -= 1f;
                if (_autoCooldown[p] <= 0f)
                {
                    int target = FindNearestEnemy(px, py, c.AutoRange);
                    if (target >= 0)
                    {
                        FireAt(p, px, py, EnemyX[target], EnemyY[target], c.AutoDamage);
                        ShotsAuto[p]++;
                        _autoCooldown[p] += c.AutoIntervalTicks;
                    }
                    else
                    {
                        _autoCooldown[p] = 0f; // stay ready, don't bank shots
                    }
                }

                // Aimed weapon: fires along the right stick; when the stick is idle, auto-targets at a reduced rate (Q-005).
                _aimedCooldown[p] -= 1f;
                if (_aimedCooldown[p] <= 0f)
                {
                    if (aiming)
                    {
                        SpawnProjectile(p, px, py, PlayerAimX[p], PlayerAimY[p], c.AimedDamage);
                        ShotsAimed[p]++;
                        _aimedCooldown[p] += c.AimedIntervalTicks;
                    }
                    else
                    {
                        int target = FindNearestEnemy(px, py, c.AutoRange);
                        if (target >= 0)
                        {
                            FireAt(p, px, py, EnemyX[target], EnemyY[target], c.AimedDamage);
                            ShotsAimedFallback[p]++;
                            _aimedCooldown[p] += c.AimedIntervalTicks / c.AimedFallbackRateMultiplier;
                        }
                        else
                        {
                            _aimedCooldown[p] = 0f;
                        }
                    }
                }
            }
        }

        private int FindNearestEnemy(float x, float y, float range)
        {
            ArenaGrid g = Grid;
            int r = (int)Math.Ceiling(range / g.CellSize);
            int cx = g.CellX(x), cy = g.CellY(y);
            int x0 = Math.Max(0, cx - r), x1 = Math.Min(g.Width - 1, cx + r);
            int y0 = Math.Max(0, cy - r), y1 = Math.Min(g.Height - 1, cy + r);
            float best = range * range;
            int found = -1;
            int[] start = _enemyHash.CellStart, items = _enemyHash.Items;

            for (int yy = y0; yy <= y1; yy++)
            {
                int row = yy * g.Width;
                for (int xx = x0; xx <= x1; xx++)
                {
                    int c = row + xx;
                    for (int k = start[c], end = start[c + 1]; k < end; k++)
                    {
                        int e = items[k];
                        float dx = EnemyX[e] - x, dy = EnemyY[e] - y;
                        float d2 = dx * dx + dy * dy;
                        if (d2 < best)
                        {
                            best = d2;
                            found = e;
                        }
                    }
                }
            }
            return found;
        }

        private void FireAt(int owner, float x, float y, float tx, float ty, float damage)
        {
            float dx = tx - x, dy = ty - y;
            float d2 = dx * dx + dy * dy;
            if (d2 < 1e-10f)
            {
                dx = 1f;
                dy = 0f;
            }
            else
            {
                float inv = 1f / MathF.Sqrt(d2);
                dx *= inv;
                dy *= inv;
            }
            SpawnProjectile(owner, x, y, dx, dy, damage);
        }

        private void SpawnProjectile(int owner, float x, float y, float dirX, float dirY, float damage)
        {
            if (ProjectileCount >= Config.MaxProjectiles) return;
            int i = ProjectileCount++;
            ProjX[i] = ProjPrevX[i] = x;
            ProjY[i] = ProjPrevY[i] = y;
            ProjVX[i] = dirX * Config.ProjectileSpeed;
            ProjVY[i] = dirY * Config.ProjectileSpeed;
            ProjDamage[i] = damage;
            ProjLife[i] = Config.ProjectileLifeTicks;
            ProjOwner[i] = (byte)owner;
        }

        // ------------------------------------------------------------------ enemies

        private void RebuildFlowField()
        {
            int goals = 0;
            for (int p = 0; p < MaxPlayers; p++)
            {
                if (PlayerActive[p] && !PlayerOut[p]) _goalCells[goals++] = Grid.CellOf(PlayerX[p], PlayerY[p]);
            }
            _flow.Build(_goalCells, goals);
        }

        private void UpdateEnemies()
        {
            SimConfig c = Config;
            ArenaGrid g = Grid;
            float step = c.EnemySpeed * _dt;
            float minDist = c.EnemyRadius * 2f;
            float minDist2 = minDist * minDist;
            float maxMove = step * 2f;
            int[] start = _enemyHash.CellStart, items = _enemyHash.Items;
            int n = EnemyCount;

            // Pass 1: compute every enemy's move from the same snapshot, so results don't depend on update order.
            for (int i = 0; i < n; i++)
            {
                float x = EnemyX[i], y = EnemyY[i];
                int cx = g.CellX(x), cy = g.CellY(y);
                int cell = cy * g.Width + cx;

                float dx = _flow.DirX[cell], dy = _flow.DirY[cell];
                if (_flow.Dist[cell] <= 1)
                {
                    // Close to a player: steer straight at the nearest one instead of following cells.
                    float best = float.MaxValue;
                    for (int p = 0; p < MaxPlayers; p++)
                    {
                        if (!PlayerActive[p] || PlayerOut[p]) continue;
                        float ux = PlayerX[p] - x, uy = PlayerY[p] - y;
                        float u2 = ux * ux + uy * uy;
                        if (u2 < best)
                        {
                            best = u2;
                            dx = ux;
                            dy = uy;
                        }
                    }
                    if (best < float.MaxValue && best > 1e-8f)
                    {
                        float inv = 1f / MathF.Sqrt(best);
                        dx *= inv;
                        dy *= inv;
                    }
                    else
                    {
                        dx = 0f;
                        dy = 0f;
                    }
                }

                float vx = dx * step, vy = dy * step;

                // Separation: push apart from overlapping neighbors.
                float sx = 0f, sy = 0f;
                int x0 = Math.Max(0, cx - 1), x1 = Math.Min(g.Width - 1, cx + 1);
                int y0 = Math.Max(0, cy - 1), y1 = Math.Min(g.Height - 1, cy + 1);
                for (int yy = y0; yy <= y1; yy++)
                {
                    int row = yy * g.Width;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        int hc = row + xx;
                        for (int k = start[hc], end = start[hc + 1]; k < end; k++)
                        {
                            int j = items[k];
                            if (j == i) continue;
                            float ox = x - EnemyX[j], oy = y - EnemyY[j];
                            float o2 = ox * ox + oy * oy;
                            if (o2 >= minDist2) continue;
                            if (o2 > 1e-8f)
                            {
                                float d = MathF.Sqrt(o2);
                                float push = (minDist - d) / d * 0.5f;
                                sx += ox * push;
                                sy += oy * push;
                            }
                            else
                            {
                                sx += i < j ? 0.01f : -0.01f; // exactly on top of each other: split deterministically
                            }
                        }
                    }
                }

                float mx = vx + sx, my = vy + sy;
                float m2 = mx * mx + my * my;
                if (m2 > maxMove * maxMove)
                {
                    float s = maxMove / MathF.Sqrt(m2);
                    mx *= s;
                    my *= s;
                }
                _moveX[i] = mx;
                _moveY[i] = my;
            }

            // Pass 2: apply.
            float r = c.EnemyRadius;
            for (int i = 0; i < n; i++)
            {
                float x = EnemyX[i], y = EnemyY[i];
                MoveWithObstacles(ref x, ref y, _moveX[i], _moveY[i], r);
                EnemyX[i] = x;
                EnemyY[i] = y;
            }
        }

        private void UpdateContacts()
        {
            SimConfig c = Config;
            ArenaGrid g = Grid;
            float reach = c.PlayerRadius + c.EnemyRadius;
            float reach2 = reach * reach;
            int[] start = _enemyHash.CellStart, items = _enemyHash.Items;

            for (int p = 0; p < MaxPlayers; p++)
            {
                if (!PlayerActive[p] || PlayerOut[p]) continue;
                if (_hurtCooldown[p] > 0)
                {
                    _hurtCooldown[p]--;
                    continue;
                }

                float px = PlayerX[p], py = PlayerY[p];
                int cx = g.CellX(px), cy = g.CellY(py);
                bool touched = false;
                for (int yy = Math.Max(0, cy - 1); yy <= Math.Min(g.Height - 1, cy + 1) && !touched; yy++)
                {
                    for (int xx = Math.Max(0, cx - 1); xx <= Math.Min(g.Width - 1, cx + 1) && !touched; xx++)
                    {
                        int hc = yy * g.Width + xx;
                        for (int k = start[hc], end = start[hc + 1]; k < end; k++)
                        {
                            int e = items[k];
                            float dx = EnemyX[e] - px, dy = EnemyY[e] - py;
                            if (dx * dx + dy * dy < reach2)
                            {
                                touched = true;
                                break;
                            }
                        }
                    }
                }

                if (!touched) continue;
                _hurtCooldown[p] = c.PlayerHurtCooldownTicks;
                Events.Add(new SimEvent(SimEventType.PlayerHurt, p, 0, px, py));
                if (c.PlayersInvulnerable) continue;

                PlayerHp[p] -= c.EnemyContactDamage;
                if (PlayerHp[p] <= 0f)
                {
                    PlayerHp[p] = 0f;
                    PlayerOut[p] = true;
                    Events.Add(new SimEvent(SimEventType.PlayerOut, p, 0, px, py));
                }
            }

            int active = 0, outCount = 0;
            for (int p = 0; p < MaxPlayers; p++)
            {
                if (!PlayerActive[p]) continue;
                active++;
                if (PlayerOut[p]) outCount++;
            }
            if (active > 0 && outCount == active)
            {
                RunOver = true;
                Events.Add(new SimEvent(SimEventType.Wipe, 0, 0, 0f, 0f));
            }
        }

        // ------------------------------------------------------------------ projectiles

        private void UpdateProjectiles()
        {
            SimConfig c = Config;
            ArenaGrid g = Grid;
            float hit = c.ProjectileRadius + c.EnemyRadius;
            float hit2 = hit * hit;
            int[] start = _enemyHash.CellStart, items = _enemyHash.Items;

            int i = 0;
            while (i < ProjectileCount)
            {
                float x = ProjX[i] + ProjVX[i] * _dt;
                float y = ProjY[i] + ProjVY[i] * _dt;
                ProjX[i] = x;
                ProjY[i] = y;
                ProjLife[i]--;

                bool remove = ProjLife[i] <= 0 || x < g.MinX || x > g.MaxX || y < g.MinY || y > g.MaxY || g.IsBlocked(x, y);

                if (!remove)
                {
                    int cx = g.CellX(x), cy = g.CellY(y);
                    for (int yy = Math.Max(0, cy - 1); yy <= Math.Min(g.Height - 1, cy + 1) && !remove; yy++)
                    {
                        for (int xx = Math.Max(0, cx - 1); xx <= Math.Min(g.Width - 1, cx + 1) && !remove; xx++)
                        {
                            int hc = yy * g.Width + xx;
                            for (int k = start[hc], end = start[hc + 1]; k < end; k++)
                            {
                                int e = items[k];
                                if (_enemyDead[e]) continue;
                                float dx = EnemyX[e] - x, dy = EnemyY[e] - y;
                                if (dx * dx + dy * dy >= hit2) continue;

                                int owner = ProjOwner[i];
                                EnemyHp[e] -= ProjDamage[i];
                                Events.Add(new SimEvent(SimEventType.Hit, owner, EnemyId[e], x, y));
                                if (EnemyHp[e] <= 0f)
                                {
                                    _enemyDead[e] = true;
                                    Events.Add(new SimEvent(SimEventType.Kill, owner, EnemyId[e], EnemyX[e], EnemyY[e]));
                                }
                                remove = true;
                                break;
                            }
                        }
                    }
                }

                if (remove) RemoveProjectileAt(i); // last projectile moves into slot i and is processed next
                else i++;
            }
        }

        private void RemoveProjectileAt(int i)
        {
            int last = --ProjectileCount;
            if (i == last) return;
            ProjX[i] = ProjX[last]; ProjY[i] = ProjY[last];
            ProjPrevX[i] = ProjPrevX[last]; ProjPrevY[i] = ProjPrevY[last];
            ProjVX[i] = ProjVX[last]; ProjVY[i] = ProjVY[last];
            ProjDamage[i] = ProjDamage[last]; ProjLife[i] = ProjLife[last]; ProjOwner[i] = ProjOwner[last];
        }

        private void CompactEnemies()
        {
            int i = 0;
            while (i < EnemyCount)
            {
                if (!_enemyDead[i])
                {
                    i++;
                    continue;
                }
                int last = --EnemyCount;
                if (i != last)
                {
                    EnemyX[i] = EnemyX[last]; EnemyY[i] = EnemyY[last];
                    EnemyPrevX[i] = EnemyPrevX[last]; EnemyPrevY[i] = EnemyPrevY[last];
                    EnemyHp[i] = EnemyHp[last]; EnemyId[i] = EnemyId[last];
                    _enemyDead[i] = _enemyDead[last];
                }
                _enemyDead[last] = false;
            }
        }

        // ------------------------------------------------------------------ spawning & waves

        private void SpawnStress()
        {
            SimConfig c = Config;
            int needEnemies = Math.Min(c.StressEnemyTarget - EnemyCount, c.StressMaxSpawnPerTick);
            for (int k = 0; k < needEnemies; k++) SpawnEnemyAtEdge();

            int needShots = Math.Min(c.StressProjectileTarget - ProjectileCount, 400);
            for (int k = 0; k < needShots; k++)
            {
                int owner = NextStressOwner();
                if (owner < 0) break;
                // Random direction by rejection sampling: no trig, so results match on every runtime.
                float dx, dy, d2;
                do
                {
                    dx = _stressRng.Range(-1f, 1f);
                    dy = _stressRng.Range(-1f, 1f);
                    d2 = dx * dx + dy * dy;
                } while (d2 < 0.01f || d2 > 1f);
                float inv = 1f / MathF.Sqrt(d2);
                SpawnProjectile(owner, PlayerX[owner], PlayerY[owner], dx * inv, dy * inv, c.AutoDamage);
            }
        }

        private int NextStressOwner()
        {
            for (int tries = 0; tries < MaxPlayers; tries++)
            {
                int p = _stressOwner;
                _stressOwner = (_stressOwner + 1) % MaxPlayers;
                if (PlayerActive[p] && !PlayerOut[p]) return p;
            }
            return -1;
        }

        private void SpawnWave()
        {
            SimConfig c = Config;
            float progress = (float)WaveTick / c.WaveDurationTicks;
            float rate = c.WaveBaseSpawnPerSecond * (1f + 0.15f * WaveIndex) * (1f + progress);
            _spawnAccumulator += rate * _dt;
            while (_spawnAccumulator >= 1f)
            {
                if (EnemyCount >= c.MaxEnemies)
                {
                    _spawnAccumulator = 1f; // at the alive cap: don't bank spawns
                    break;
                }
                SpawnEnemyAtEdge();
                _spawnAccumulator -= 1f;
            }
        }

        private void SpawnEnemyAtEdge()
        {
            ArenaGrid g = Grid;
            const float inset = 1f;
            const float minPlayerDist2 = 5f * 5f;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                int side = _spawnRng.NextInt(4);
                float t = _spawnRng.NextFloat();
                float x, y;
                switch (side)
                {
                    case 0: x = g.MinX + inset; y = g.MinY + t * (g.MaxY - g.MinY); break;
                    case 1: x = g.MaxX - inset; y = g.MinY + t * (g.MaxY - g.MinY); break;
                    case 2: x = g.MinX + t * (g.MaxX - g.MinX); y = g.MinY + inset; break;
                    default: x = g.MinX + t * (g.MaxX - g.MinX); y = g.MaxY - inset; break;
                }
                if (g.IsBlocked(x, y)) continue;

                bool tooClose = false;
                for (int p = 0; p < MaxPlayers; p++)
                {
                    if (!PlayerActive[p] || PlayerOut[p]) continue;
                    float dx = PlayerX[p] - x, dy = PlayerY[p] - y;
                    if (dx * dx + dy * dy < minPlayerDist2)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                AddEnemy(x, y);
                return;
            }
        }

        private void EndWave()
        {
            Events.Add(new SimEvent(SimEventType.WaveEnded, WaveIndex, 0, 0f, 0f));
            EnemyCount = 0;
            ProjectileCount = 0;
            for (int p = 0; p < MaxPlayers; p++)
            {
                if (!PlayerActive[p]) continue;
                if (PlayerOut[p])
                {
                    PlayerOut[p] = false;
                    Events.Add(new SimEvent(SimEventType.PlayerReturned, p, 0, PlayerX[p], PlayerY[p]));
                }
                PlayerHp[p] = Config.PlayerMaxHp;
                _hurtCooldown[p] = 0;
            }
            WaveIndex++;
            WaveTick = 0;
            _spawnAccumulator = 0f;
            _enemyHash.Build(EnemyX, EnemyY, 0);
            RebuildFlowField();
        }

        // ------------------------------------------------------------------ helpers

        private void MoveWithObstacles(ref float x, ref float y, float dx, float dy, float radius)
        {
            // Axis-separated so entities slide along walls instead of sticking to them.
            ArenaGrid g = Grid;
            float nx = Clamp(x + dx, g.MinX + radius, g.MaxX - radius);
            if (!g.IsBlocked(nx, y)) x = nx;
            float ny = Clamp(y + dy, g.MinY + radius, g.MaxY - radius);
            if (!g.IsBlocked(x, ny)) y = ny;
        }

        private static float Clamp(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        /// <summary>
        /// FNV-1a style hash of the full simulation state. Two worlds with the same hash after the same
        /// number of ticks are (with overwhelming probability) identical. Used for replay and cross-engine checks.
        /// </summary>
        public ulong ComputeHash()
        {
            ulong h = 14695981039346656037UL;
            Mix(ref h, Tick); Mix(ref h, WaveIndex); Mix(ref h, WaveTick); Mix(ref h, RunOver ? 1 : 0);
            Mix(ref h, EnemyCount); Mix(ref h, ProjectileCount); Mix(ref h, _nextEnemyId); Mix(ref h, _stressOwner);
            Mix64(ref h, _spawnRng.State); Mix64(ref h, _stressRng.State); MixF(ref h, _spawnAccumulator);

            for (int p = 0; p < MaxPlayers; p++)
            {
                Mix(ref h, PlayerActive[p] ? 1 : 0); Mix(ref h, PlayerOut[p] ? 1 : 0);
                MixF(ref h, PlayerX[p]); MixF(ref h, PlayerY[p]); MixF(ref h, PlayerHp[p]);
                MixF(ref h, PlayerAimX[p]); MixF(ref h, PlayerAimY[p]);
                MixF(ref h, _autoCooldown[p]); MixF(ref h, _aimedCooldown[p]); Mix(ref h, _hurtCooldown[p]);
            }
            for (int i = 0; i < EnemyCount; i++)
            {
                Mix(ref h, EnemyId[i]); MixF(ref h, EnemyX[i]); MixF(ref h, EnemyY[i]); MixF(ref h, EnemyHp[i]);
            }
            for (int i = 0; i < ProjectileCount; i++)
            {
                MixF(ref h, ProjX[i]); MixF(ref h, ProjY[i]); MixF(ref h, ProjVX[i]); MixF(ref h, ProjVY[i]);
                Mix(ref h, ProjLife[i]); Mix(ref h, ProjOwner[i]); MixF(ref h, ProjDamage[i]);
            }
            return h;
        }

        private static void Mix(ref ulong h, int v)
        {
            unchecked
            {
                h ^= (uint)v;
                h *= 1099511628211UL;
            }
        }

        private static void Mix64(ref ulong h, ulong v)
        {
            Mix(ref h, (int)(v & 0xFFFFFFFFUL));
            Mix(ref h, (int)(v >> 32));
        }

        private static void MixF(ref ulong h, float f)
        {
            Mix(ref h, BitConverter.SingleToInt32Bits(f));
        }
    }
}
