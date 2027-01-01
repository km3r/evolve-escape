using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

namespace Evolve.Core.Telemetry;

/// <summary>
/// Run telemetry (playtest tools; docs/tech/playtest-tools.md): watches a world after every step and builds a
/// <see cref="TelemetryReport"/>: per wave, per player, per weapon and per enemy type, plus a timeline of what mattered.
/// Read-only: it never changes the world, so a run plays the same with or without it. Clients, bots and the runner use the
/// same recorder, so human and bot numbers compare one to one.
/// </summary>
public sealed class RunTelemetry
{
    /// <summary>HP share at or under which a player is "in danger"; entering it counts a close call.</summary>
    public const float CloseCallShare = 0.2f;

    private readonly World _w;
    private readonly ContentSet _c;
    private readonly PlayerAcc[] _p;
    private readonly Dictionary<string, WeaponAcc>[] _weapons;
    private readonly Dictionary<string, EnemyAcc> _enemies = new(StringComparer.Ordinal);
    private readonly Dictionary<int, (int Def, int Born)> _alive = [];
    /// <summary>Every enemy ever seen → its type (kept after death: bullets and hazards outlive their shooter).</summary>
    private readonly Dictionary<int, int> _defOf = [];
    private readonly HashSet<int> _seen = [];
    private readonly List<TimelineEntry> _timeline = [];
    private readonly List<WaveStats> _waves = [];
    private readonly List<BreakEntry> _breakLog = [];
    private WaveAcc? _wave;
    private int _lastWaveIndex = -1;
    private RunPhase? _lastPhase;
    private readonly Dictionary<int, int> _bossPhase = [];

    public RunTelemetry(World world)
    {
        _w = world;
        _c = world.Content;
        _p = new PlayerAcc[SimConstants.MaxPlayers];
        _weapons = new Dictionary<string, WeaponAcc>[SimConstants.MaxPlayers];
        for (int i = 0; i < _p.Length; i++)
        {
            _p[i] = new PlayerAcc();
            _weapons[i] = new Dictionary<string, WeaponAcc>(StringComparer.Ordinal);
            if (world.IsActive(i)) (_p[i].LastX, _p[i].LastY) = world.Position(i);
        }
    }

    public World World => _w;

    /// <summary>Notes from outside the sim (a feedback note, a marker, a pause), placed on the timeline at the current tick.</summary>
    public void AddTimeline(string kind, int slot, string text) => _timeline.Add(new TimelineEntry(_w.Tick, kind, slot, text, CurrentWaveIndex));

    /// <summary>A console line that ran (tuning, gifts): on the timeline, so a report shows when the run was changed.</summary>
    public void NoteConsole(string line) => AddTimeline("console", -1, line);

    /// <summary>A break action that succeeded (buy, pick, sell, fuse …), with what it was about.</summary>
    public void NoteAction(int slot, string action, string? target, int index, string? what)
    {
        string label = what ?? (target ?? (index >= 0 ? $"#{index}" : ""));
        _breakLog.Add(new BreakEntry(_w.Tick, CurrentWaveIndex, slot, action.Replace("action/", ""), label));
    }

    private int CurrentWaveIndex => _w.Run is RunView r ? r.WaveIndex : 0;

    /// <summary>Call after each <see cref="World.Step"/>: reads the tick's events and samples the players.</summary>
    public void Observe()
    {
        TrackWave();
        TrackEnemies();
        foreach (SimEvent e in _w.Events) OnEvent(e);
        SamplePlayers();
    }

    // ---------------------------------------------------------------- waves

    private void TrackWave()
    {
        RunView? run = _w.Run;
        WaveView? wave = _w.Wave;
        int index = run?.WaveIndex ?? 0;
        bool inWave = wave is WaveView wv && wv.Status == ObjectiveStatus.Running && (run == null || run.Value.Phase == RunPhase.Wave);
        if (_wave != null && (!inWave || index != _lastWaveIndex || wave?.Id != _wave.Id)) CloseWave();
        if (inWave && _wave == null)
        {
            _wave = new WaveAcc
            {
                Index = index,
                Id = wave!.Value.Id,
                Type = wave.Value.Type,
                StartTick = _w.Tick,
                HpStart = Players().ToDictionary(p => p, p => _w.Hp(p)),
            };
            foreach (int p in Players()) _wave.MinHpShare[p] = Share(p);
            _lastWaveIndex = index;
            _timeline.Add(new TimelineEntry(_w.Tick, "wave-start", -1, $"W{index + 1} {Short(wave.Value.Id)} ({wave.Value.Type})", index));
        }
        if (run is RunView rv && rv.Phase != _lastPhase)
        {
            if (rv.Phase is RunPhase.Won or RunPhase.Lost) _timeline.Add(new TimelineEntry(_w.Tick, "run-end", -1, rv.Phase == RunPhase.Won ? "run won" : "run lost", rv.WaveIndex));
            _lastPhase = rv.Phase;
        }
        if (_wave != null)
        {
            _wave.PeakAlive = Math.Max(_wave.PeakAlive, _w.Enemies.Length);
            _wave.AliveSum += _w.Enemies.Length;
            _wave.Samples++;
            if (wave is WaveView live) { _wave.Kills = live.Kills; _wave.Spawned = live.Spawned; }
        }
    }

    private void CloseWave()
    {
        WaveAcc a = _wave!;
        _wave = null;
        WaveView? wave = _w.Wave;
        string result = wave is WaveView v && v.Id == a.Id && v.Status != ObjectiveStatus.Running ? v.Status.ToString().ToLowerInvariant()
                      : _w.Run is RunView r && r.Phase == RunPhase.Lost ? "failed"
                      : _w.Run is RunView r2 && r2.Phase is RunPhase.Break or RunPhase.Won ? "success" : "ended";
        var players = new List<WavePlayerStats>();
        foreach (int p in Players())
        {
            a.DamageDealt.TryGetValue(p, out float dealt);
            a.DamageTaken.TryGetValue(p, out float taken);
            a.Downs.TryGetValue(p, out int downs);
            a.CloseCalls.TryGetValue(p, out int close);
            a.HpStart.TryGetValue(p, out float hp0);
            players.Add(new WavePlayerStats(p, R(dealt), R(taken), R(hp0), R(_w.Hp(p)), R(_w.MaxHp(p)), R2(a.MinHpShare.GetValueOrDefault(p, 1f)), downs, close,
                                            a.Kills_.GetValueOrDefault(p), BuildOf(p)));
        }
        int ticks = _w.Tick - a.StartTick;
        _waves.Add(new WaveStats(a.Index, a.Id, a.Type, result, a.StartTick, ticks, R1(ticks / (float)SimConstants.TickRate), a.Kills, a.Spawned,
                                 a.PeakAlive, a.Samples > 0 ? R1(a.AliveSum / (float)a.Samples) : 0, a.Heals, players));
        _timeline.Add(new TimelineEntry(_w.Tick, "wave-end", -1, $"W{a.Index + 1} {Short(a.Id)}: {result} in {ticks / SimConstants.TickRate}s", a.Index));
    }

    // ---------------------------------------------------------------- enemies

    private void TrackEnemies()
    {
        ReadOnlySpan<EnemyState> enemies = _w.Enemies;
        foreach (ref readonly EnemyState e in enemies)
        {
            if (_seen.Add(e.Id))
            {
                _alive[e.Id] = (e.Def, _w.Tick);
                _defOf[e.Id] = e.Def;
                Enemy(e.Def).Spawned++;
                if (e.Elite >= 0) Enemy(e.Def).Elites++;
                if (_c.EnemyList[e.Def].Boss != null) _timeline.Add(new TimelineEntry(_w.Tick, "boss", -1, $"{_c.EnemyList[e.Def].Display} appears", CurrentWaveIndex));
            }
            if (_c.EnemyList[e.Def].Boss != null && _bossPhase.GetValueOrDefault(e.Id) != e.BossPhase)
            {
                _bossPhase[e.Id] = e.BossPhase;
                _timeline.Add(new TimelineEntry(_w.Tick, "boss", -1, $"{_c.EnemyList[e.Def].Display} phase {e.BossPhase + 1} ({R(e.Hp / Math.Max(1f, e.MaxHp) * 100)}% HP)", CurrentWaveIndex));
            }
        }
    }

    private EnemyAcc Enemy(int def)
    {
        string id = _c.EnemyList[def].Id;
        if (!_enemies.TryGetValue(id, out EnemyAcc? a)) _enemies[id] = a = new EnemyAcc { Display = _c.EnemyList[def].Display, Boss = _c.EnemyList[def].Boss != null };
        return a;
    }

    private string SourceName(int enemyId) =>
        enemyId >= 0 && _defOf.TryGetValue(enemyId, out int def) ? _c.EnemyList[def].Id : enemyId >= 0 ? "enemy/(unseen)" : "hazard";

    /// <summary>What hurt a player when it wasn't an enemy's own hit: <c>hazard/&lt;feature kind&gt;</c>, a pool an enemy left, or a burst.</summary>
    private string HazardName(int p)
    {
        (float x, float y) = _w.Position(p);
        foreach (ZoneState z in _w.Zones)
        {
            if (!z.Hostile || !z.Contains(x, y, 0.5f)) continue;
            if (z.Copy == World.EnemyPoolCopy) return "hazard/enemy-pool";
            foreach (ArenaFeature f in _w.Features)
                if (f.Zone == z.Id) return "hazard/" + Kind(f);
            return "hazard/zone";
        }
        foreach (ArenaFeature f in _w.Features)
            if (f.Solid && _w.FeatureKind(f).Hurts != null && f.Contains(x, y)) return "hazard/" + Kind(f);
        return "hazard/burst";
    }

    private string Kind(in ArenaFeature f) => _w.FeatureKind(f).Id.Replace("feature/", "");

    // ---------------------------------------------------------------- events

    private void OnEvent(in SimEvent e)
    {
        int p = e.Owner;
        bool player = p >= 0 && p < SimConstants.MaxPlayers;
        switch (e.Type)
        {
            case SimEventType.Shot when player:
                Weapon(p, e.Weapon).Shots++;
                break;
            case SimEventType.Hit when player:
            case SimEventType.StatusTick when player:
            {
                float dmg = e.Amount;
                _p[p].Dealt += dmg;
                WeaponAcc w = Weapon(p, e.Weapon);
                w.Damage += dmg;
                if (e.Type == SimEventType.Hit) w.Hits++;
                string mode = (e.Flags & SimEventFlags.ReactionHit) != 0 ? "reaction" : e.Type == SimEventType.StatusTick ? "status"
                            : (e.Flags & SimEventFlags.ByHand) != 0 ? "hand" : IsAimed(e.Weapon) ? "fallback" : "auto";
                w.ByMode[mode] = w.ByMode.GetValueOrDefault(mode) + dmg;
                _p[p].ByMode[mode] = _p[p].ByMode.GetValueOrDefault(mode) + dmg;
                if (_alive.TryGetValue(e.EntityId, out var target)) Enemy(target.Def).DamageTaken += dmg;
                if (_wave != null) _wave.DamageDealt[p] = _wave.DamageDealt.GetValueOrDefault(p) + dmg;
                _p[p].RecentDamage.Enqueue((_w.Tick, dmg));
                break;
            }
            case SimEventType.Kill:
            {
                if (_alive.TryGetValue(e.EntityId, out var dead))
                {
                    EnemyAcc ea = Enemy(dead.Def);
                    ea.Kills++;
                    ea.LifeTicks += _w.Tick - dead.Born;
                    _alive.Remove(e.EntityId);
                    if (ea.Boss) _timeline.Add(new TimelineEntry(_w.Tick, "boss", p, $"{ea.Display} defeated", CurrentWaveIndex));
                }
                if (player)
                {
                    _p[p].Kills++;
                    Weapon(p, e.Weapon).Kills++;
                    if (_wave != null) _wave.Kills_[p] = _wave.Kills_.GetValueOrDefault(p) + 1;
                }
                break;
            }
            case SimEventType.PlayerHurt when player:
            {
                PlayerAcc a = _p[p];
                if (e.Amount <= 0f) { if (!_w.IsGod(p)) a.Dodged++; break; } // 0 = dodged, or god mode (not a dodge)
                a.Taken += e.Amount;
                a.HitsTaken++;
                string src = e.EntityId < 0 ? HazardName(p) : SourceName(e.EntityId);
                a.TakenBy[src] = a.TakenBy.GetValueOrDefault(src) + e.Amount;
                if (_defOf.TryGetValue(e.EntityId, out int hurter)) Enemy(hurter).DamageDealt += e.Amount;
                if (_wave != null) _wave.DamageTaken[p] = _wave.DamageTaken.GetValueOrDefault(p) + e.Amount;
                break;
            }
            case SimEventType.PlayerOut when player && e.Amount > 0f: // amount 1 = back up mid-wave (second wind, marker revive)
                _p[p].Revived++;
                _timeline.Add(new TimelineEntry(_w.Tick, "revive", p, $"P{p + 1} back up", CurrentWaveIndex));
                break;
            case SimEventType.PlayerOut when player:
            {
                _p[p].Downs++;
                string by = SourceName(e.EntityId);
                _p[p].DownedBy[by] = _p[p].DownedBy.GetValueOrDefault(by) + 1;
                if (_wave != null) _wave.Downs[p] = _wave.Downs.GetValueOrDefault(p) + 1;
                _timeline.Add(new TimelineEntry(_w.Tick, "down", p, $"P{p + 1} down ({DisplayOf(by)})", CurrentWaveIndex));
                break;
            }
            case SimEventType.Dash when player: _p[p].Dashes++; break;
            case SimEventType.LevelUp when player:
                _p[p].LevelUps++;
                _timeline.Add(new TimelineEntry(_w.Tick, "level", p, $"P{p + 1} level {(int)e.Amount}", CurrentWaveIndex));
                break;
            case SimEventType.Pickup when player: _p[p].Picked += (int)e.Amount; break;
            case SimEventType.HealPickup when player:
                _p[p].Healed += e.Amount;
                if (_wave != null) _wave.Heals++;
                break;
            case SimEventType.Reaction:
            {
                string id = e.Amount >= 0 && (int)e.Amount < _c.Reactions.Count ? _c.Reactions[(int)e.Amount].Id : "reaction";
                if (player) _p[p].Reactions[id] = _p[p].Reactions.GetValueOrDefault(id) + 1;
                break;
            }
            case SimEventType.Fused when player:
                _timeline.Add(new TimelineEntry(_w.Tick, "fuse", p, $"P{p + 1} fused {WeaponName(e.EntityId)}", CurrentWaveIndex));
                break;
            case SimEventType.PlayerLeft when player:
                _timeline.Add(new TimelineEntry(_w.Tick, "left", p, $"P{p + 1} left the run", CurrentWaveIndex));
                break;
        }
    }

    private bool IsAimed(int weapon) => weapon >= 0 && weapon < _c.WeaponList.Count && (_c.WeaponList[weapon].Tags.Contains(EngineTags.ModeAimed) || _c.WeaponList[weapon].Tags.Contains(EngineTags.ModeHybrid));

    private WeaponAcc Weapon(int p, int weapon)
    {
        string id = weapon >= 0 && weapon < _c.WeaponList.Count ? _c.WeaponList[weapon].Id : "(items and effects)";
        if (!_weapons[p].TryGetValue(id, out WeaponAcc? a)) _weapons[p][id] = a = new WeaponAcc { Mode = weapon >= 0 && IsAimed(weapon) ? "aimed" : weapon >= 0 ? "auto" : "" };
        return a;
    }

    private string WeaponName(int weapon) => weapon >= 0 && weapon < _c.WeaponList.Count ? _c.WeaponList[weapon].Display : "?";

    private string DisplayOf(string id) => _c.EnemyList.FirstOrDefault(d => d.Id == id)?.Display ?? id;

    // ---------------------------------------------------------------- per-tick samples

    private void SamplePlayers()
    {
        bool fighting = _wave != null;
        foreach (int p in Players())
        {
            PlayerAcc a = _p[p];
            var (x, y) = _w.Position(p);
            if (fighting && !_w.IsOut(p))
            {
                a.Distance += SimMath.Sqrt((x - a.LastX) * (x - a.LastX) + (y - a.LastY) * (y - a.LastY));
                a.TicksUp++;
                a.AimTicks[(int)_w.Aim(p)]++;
                float nearest = float.MaxValue;
                foreach (int q in Players())
                    if (q != p && !_w.IsOut(q)) { var (qx, qy) = _w.Position(q); nearest = MathF.Min(nearest, SimMath.Sqrt((qx - x) * (qx - x) + (qy - y) * (qy - y))); }
                if (nearest < float.MaxValue) { a.MateDistSum += nearest; a.MateSamples++; }
            }
            a.LastX = x;
            a.LastY = y;
            if (fighting)
            {
                float share = Share(p);
                _wave!.MinHpShare[p] = MathF.Min(_wave.MinHpShare.GetValueOrDefault(p, 1f), share);
                bool danger = share <= CloseCallShare && !_w.IsOut(p);
                if (danger && !a.InDanger)
                {
                    a.CloseCalls++;
                    _wave.CloseCalls[p] = _wave.CloseCalls.GetValueOrDefault(p) + 1;
                    _timeline.Add(new TimelineEntry(_w.Tick, "close-call", p, $"P{p + 1} at {R(share * 100)}% HP", CurrentWaveIndex));
                }
                a.InDanger = danger;
                if (danger) a.DangerTicks++;
            }
            while (a.RecentDamage.Count > 0 && a.RecentDamage.Peek().Tick < _w.Tick - DpsWindowTicks) a.RecentDamage.Dequeue();
        }
    }

    private const int DpsWindowTicks = 5 * SimConstants.TickRate;

    private float Share(int p) => _w.MaxHp(p) > 0f ? Math.Clamp(_w.Hp(p) / _w.MaxHp(p), 0f, 1f) : 0f;

    private IEnumerable<int> Players()
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_w.IsActive(p)) yield return p;
    }

    // ---------------------------------------------------------------- live view (the client's stats panel)

    /// <summary>A player's damage per second over the last 5 s.</summary>
    public float RecentDps(int slot) => _p[slot].RecentDamage.Sum(x => x.Damage) / (DpsWindowTicks / (float)SimConstants.TickRate);

    /// <summary>The live per-player numbers so far (the stats panel reads these every frame).</summary>
    public PlayerStats LivePlayer(int slot) => PlayerStatsOf(slot);

    /// <summary>The wave being fought: its damage dealt and taken so far per player (null between waves).</summary>
    public (float Dealt, float Taken, float MinShare)? LiveWave(int slot) => _wave == null ? null
        : (_wave.DamageDealt.GetValueOrDefault(slot), _wave.DamageTaken.GetValueOrDefault(slot), _wave.MinHpShare.GetValueOrDefault(slot, 1f));

    // ---------------------------------------------------------------- the report

    /// <summary>The report so far (a wave still being fought is closed into it as "ongoing").</summary>
    public TelemetryReport Build(string? note = null)
    {
        var waves = new List<WaveStats>(_waves);
        if (_wave != null)
        {
            WaveAcc keep = _wave;
            CloseWave();
            waves.Add(_waves[^1] with { Result = "ongoing" });
            _waves.RemoveAt(_waves.Count - 1);
            _timeline.RemoveAt(_timeline.Count - 1);
            _wave = keep;
        }
        RunView? run = _w.Run;
        return new TelemetryReport
        {
            Format = TelemetryReport.CurrentFormat,
            Note = note,
            Seed = _w.Setup.Seed,
            Players = _w.Setup.PlayerCount,
            Run = _w.Setup.Run,
            Difficulty = _w.DifficultyId,
            ContentFingerprint = _c.Fingerprint,
            Tuning = _w.Tuning.ToDictionary(k => k.Key, k => k.Value),
            Ticks = _w.Tick,
            Seconds = R1(_w.Tick / (float)SimConstants.TickRate),
            Outcome = run is RunView r ? r.Phase switch { RunPhase.Won => "won", RunPhase.Lost => "lost", _ => "running" } : "scene",
            WavesReached = run is RunView r3 ? r3.WaveIndex + 1 : waves.Count,
            WaveCount = run?.WaveCount ?? 1,
            Waves = waves,
            PlayerStats = [.. Players().Select(PlayerStatsOf)],
            Enemies = [.. _enemies.OrderByDescending(kv => kv.Value.DamageDealt).Select(kv => new EnemyStats(kv.Key, kv.Value.Display, kv.Value.Spawned, kv.Value.Kills, kv.Value.Elites,
                         R(kv.Value.DamageDealt), R(kv.Value.DamageTaken), kv.Value.Kills > 0 ? R1(kv.Value.LifeTicks / (float)kv.Value.Kills / SimConstants.TickRate) : 0))],
            Timeline = [.. _timeline],
            Breaks = [.. _breakLog],
        };
    }

    private PlayerStats PlayerStatsOf(int p)
    {
        PlayerAcc a = _p[p];
        int aimTotal = Math.Max(1, a.AimTicks.Sum());
        return new PlayerStats
        {
            Slot = p,
            Character = _w.Character(p)?.Id,
            Level = _w.Level(p),
            Earned = _w.CurrencyEarned(p),
            Spent = _w.CurrencySpent(p),
            DamageDealt = R(a.Dealt),
            DamageByMode = a.ByMode.OrderByDescending(kv => kv.Value).ToDictionary(kv => kv.Key, kv => R(kv.Value)),
            Dps = a.TicksUp > 0 ? R1(a.Dealt / (a.TicksUp / (float)SimConstants.TickRate)) : 0,
            Kills = a.Kills,
            DamageTaken = R(a.Taken),
            HitsTaken = a.HitsTaken,
            Dodged = a.Dodged,
            TakenBy = a.TakenBy.OrderByDescending(kv => kv.Value).ToDictionary(kv => kv.Key, kv => R(kv.Value)),
            Downs = a.Downs,
            Revived = a.Revived,
            DownedBy = new Dictionary<string, int>(a.DownedBy),
            CloseCalls = a.CloseCalls,
            SecondsInDanger = R1(a.DangerTicks / (float)SimConstants.TickRate),
            Healed = R(a.Healed),
            Dashes = a.Dashes,
            LevelUps = a.LevelUps,
            CurrencyPicked = a.Picked,
            DistanceMoved = R(a.Distance),
            AvgTeammateDistance = a.MateSamples > 0 ? R1(a.MateDistSum / a.MateSamples) : -1,
            AimShare = Enum.GetValues<AimState>().ToDictionary(s => s.ToString().ToLowerInvariant(), s => R2(a.AimTicks[(int)s] / (float)aimTotal)),
            Reactions = new Dictionary<string, int>(a.Reactions),
            Weapons = [.. _weapons[p].OrderByDescending(kv => kv.Value.Damage).Select(kv => new WeaponStats(kv.Key, kv.Value.Mode, R(kv.Value.Damage),
                         a.Dealt > 0 ? R2(kv.Value.Damage / a.Dealt) : 0, kv.Value.Shots, kv.Value.Hits, kv.Value.Kills,
                         kv.Value.ByMode.ToDictionary(m => m.Key, m => R(m.Value))))],
            Build = BuildOf(p),
        };
    }

    private BuildSnapshot BuildOf(int p) => new(
        [.. Enumerable.Range(0, _w.WeaponCount(p)).Select(i => $"{_w.WeaponId(p, i)}@{_w.WeaponAt(p, i).Tier}")],
        [.. _w.Items(p)], [.. _w.Mutations(p)]);

    private static string Short(string id) => id[(id.IndexOf('/') + 1)..];
    private static float R(float v) => MathF.Round(v);
    private static float R1(float v) => MathF.Round(v, 1);
    private static float R2(float v) => MathF.Round(v, 2);

    private sealed class PlayerAcc
    {
        public float Dealt, Taken, Healed, Distance, LastX, LastY, MateDistSum;
        public int Kills, HitsTaken, Dodged, Downs, Revived, Dashes, LevelUps, Picked, CloseCalls, DangerTicks, TicksUp, MateSamples;
        public bool InDanger;
        public readonly int[] AimTicks = new int[Enum.GetValues<AimState>().Length];
        public readonly Dictionary<string, float> ByMode = new(StringComparer.Ordinal);
        public readonly Dictionary<string, float> TakenBy = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> DownedBy = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> Reactions = new(StringComparer.Ordinal);
        public readonly Queue<(int Tick, float Damage)> RecentDamage = new();
    }

    private sealed class WeaponAcc
    {
        public string Mode = "";
        public float Damage;
        public int Shots, Hits, Kills;
        public readonly Dictionary<string, float> ByMode = new(StringComparer.Ordinal);
    }

    private sealed class EnemyAcc
    {
        public string Display = "";
        public bool Boss;
        public int Spawned, Kills, Elites, LifeTicks;
        public float DamageDealt, DamageTaken;
    }

    private sealed class WaveAcc
    {
        public int Index, StartTick, Kills, Spawned, PeakAlive, Samples, Heals;
        public long AliveSum;
        public string Id = "", Type = "";
        public Dictionary<int, float> HpStart = [];
        public readonly Dictionary<int, float> DamageDealt = [], DamageTaken = [], MinHpShare = [];
        public readonly Dictionary<int, int> Downs = [], CloseCalls = [], Kills_ = [];
    }
}
