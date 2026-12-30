using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Effects.Verbs;
using Evolve.Core.Encounters;
using Evolve.Core.Encounters.Patterns;

namespace Evolve.Core.Simulation;

/// <summary>
/// Boss directors in the world (ADR-0004 §7, N1 Issue 9): a patterned boss's second track, run by <c>objective/boss</c> at the
/// objective's place in the tick (after the enemies), exactly where the old <c>objective/lockdown-ai</c> ran. It sees the world
/// through the objective's view (objective-owned features, the encounter random stream, objective targets) plus the boss's
/// channels.
/// </summary>
public sealed partial class World
{
    private DirectorRuntime? _directorRuntime;
    /// <summary>The last success line a director showed (the boss is gone by the tick its wave is won). Presentation only.</summary>
    private string? _directorSuccessText;

    /// <summary>Run a boss's director for this tick (no-op for a boss without one).</summary>
    internal void TickBossDirector(int enemyId)
    {
        if (!_enemyIndexById.TryGetValue(enemyId, out int index)) return;
        EnemyState e = _enemies[index];
        if (e.Dead || e.Pattern?.Director is not DirectorState d) return;
        CompiledPattern p = _content.EnemyPattern(e.Def)!;
        _directorRuntime ??= new DirectorRuntime(this);
        _directorRuntime.Begin(index, p, d);
        DirectorRunner.Tick(p, d, _directorRuntime);
    }

    /// <summary>The HUD line of the wave's boss director (the first marked target), or null.</summary>
    private DirectorStatus? BossDirectorStatus(int playersUp)
    {
        int id = _marked.Count > 0 ? _marked[0] : -1;
        if (id < 0 || !_enemyIndexById.TryGetValue(id, out int index)) return _directorSuccessText != null ? new DirectorStatus("", null, _directorSuccessText) : null;
        EnemyState e = _enemies[index];
        if (e.Pattern?.Director is not DirectorState d) return null;
        DirectorStatus? status = DirectorRunner.Status(_content.EnemyPattern(e.Def)!, d, playersUp, _content.EnemyList[e.Def].Display, ArenaLayouts);
        if (status?.SuccessText != null) _directorSuccessText = status.SuccessText;
        return status;
    }

    /// <summary>The director's view (ADR-0004 §7): the objective world's, narrowed, plus the boss's channels and its segments.</summary>
    private sealed class DirectorRuntime(World world) : IDirectorRuntime
    {
        private int _index;
        private CompiledPattern _pattern = null!;
        private DirectorState _state = null!;
        private DirectorVerbContext? _verbs;

        public int Entry { get; set; }

        public void Begin(int index, CompiledPattern p, DirectorState s)
        {
            _index = index;
            _pattern = p;
            _state = s;
        }

        private ref EnemyState Me => ref CollectionsMarshal.AsSpan(world._enemies)[_index];
        private IObjectiveWorld Obj => world._objWorld;

        public int BossId => Me.Id;
        public float BossX => Me.X;
        public float BossY => Me.Y;
        public int Phase => Me.BossPhase;
        public int PlayerCount => world.Setup.PlayerCount;
        public int PlayersUp => Obj.PlayersUp;
        public float Resolve(Adaptive value) => value.On(world.StepReached).Resolve(PlayersUp, PlayerCount, Math.Max(0, Phase));
        public bool StepReached(string difficulty) => world.StepReached(difficulty);
        public ref Pcg32 Random => ref world.Rng.System(RngSystem.Encounters);
        public (float HalfWidth, float HalfDepth) ArenaHalf => Obj.ArenaHalf;
        public IReadOnlyDictionary<string, ArenaLayoutDef>? Layouts => world.ArenaLayouts;
        public (float X, float Y) PlayerAt(int slot) => Obj.PlayerAt(slot);
        public bool IsUpPlayer(int slot) => Obj.IsUpPlayer(slot);
        public bool ReviveMarkerOpen(int slot) => Obj.ReviveMarkerOpen(slot);
        public int SpawnUnmarked(string enemyId, float x, float y, float hp) => Obj.SpawnUnmarked(enemyId, x, y, hp);
        public void Remove(int enemyId) => Obj.Remove(enemyId);
        public bool IsUp(int enemyId) => Obj.IsUp(enemyId);
        public void ShowZone(float x, float y, float radius, float fill, bool goal) => Obj.ShowZone(x, y, radius, fill, goal);
        public void SetSpawns(IReadOnlyList<(float X, float Y)> points, float scale) => Obj.SetSpawns(points, scale);
        public void SetFeatures(string kind, IReadOnlyList<ObjectiveArea> on, IReadOnlyList<ObjectiveArea> warning, FeatureWith with) => Obj.SetFeatures(kind, on, warning, with);
        public void AddFeature(string kind, ObjectiveArea a, int warnFrames, float? damage) =>
            world.AddFeature(new FeatureRequest(world._content.FeatureKindIndex(kind), a.MinX, a.MinY, a.MaxX, a.MaxY, WarnTicks: warnFrames,
                                                Owner: FeatureOwnerObjective, Damage: damage is float d ? world._scaling.EnemyDamage(d) : null));
        public float Channel(string id) => world.ChannelValue(Me, _pattern, id);

        public void SetChannel(string id, float value, int frames)
        {
            int slot = _pattern.ChannelSlot(id);
            if (slot >= 0) world.SetChannelValue(ref Me, _pattern, slot, value, frames);
        }

        public SegmentSet Segments => _state.Segments;

        public void Emit(string outcome)
        {
            if (!_pattern.Director[Entry].On.TryGetValue(outcome, out int list)) return;
            _verbs ??= new DirectorVerbContext(world, this);
            int entry = Entry;
            DirectorRunner.RunBranch(_pattern, list, _verbs);
            Entry = entry;
        }

        /// <summary>A <c>verb/feature-set</c> from a branch: the director's pieces first (a deck's handles), else the world's features.</summary>
        public int SetFeature(string handle, string op)
        {
            int entry = Entry;
            try
            {
                for (int i = 0; i < _pattern.Director.Length; i++)
                {
                    Entry = i;
                    if (_pattern.Director[i].Piece.OnFeatureSet(_pattern.Director[i].Params, _state.Pieces[i], this, handle, op)) return 1;
                }
            }
            finally { Entry = entry; }
            return world.SetFeature(handle, op);
        }

        public int EnemyId => Me.Id;
    }

    /// <summary>The encounter context a director branch's <c>do</c> verbs see: the event is at the boss; random = the encounter stream.</summary>
    private sealed class DirectorVerbContext(World world, DirectorRuntime director) : IEncounterContext
    {
        public ContentSet Content => world._content;
        public int Tick => world.Tick;
        public EffectEvent Event => new("encounter", 0, -1, -1, director.EnemyId, director.BossX, director.BossY, 0f, 0f);
        public ref Pcg32 Random => ref world.Rng.System(RngSystem.Encounters);
        public bool LogEnabled => world.ProcLog.Enabled;
        public void Log(string text) => world.ProcLog.Add(world.Tick, 0, text);

        public float Resolve(Adaptive value) => director.Resolve(value);
        public (float X, float Y) FreePoint(float minPlayerDistance) => world.InsideSpawnPoint(ref world.Rng.System(RngSystem.Encounters), minPlayerDistance);
        public (float X, float Y) Self => (director.BossX, director.BossY);

        public void SpawnAdd(string enemyId, float x, float y, int markerFrames)
        {
            (x, y) = world._arena.Resolve(x, y, world._content.Enemy(enemyId).Stats.Radius);
            world._spawner.Queue(world._content.EnemyIndex(enemyId), -1, x, y, world._scaling.EnemyHp(1f), Math.Max(1, world._scaling.SpawnMarker(markerFrames)));
        }

        public void ImpactAt(float x, float y, float radius, int windupFrames, float damage) => world.OwnerlessBurst(x, y, radius, windupFrames, damage, director.EnemyId);
        public void SetChannel(string channel, float value, int frames) => director.SetChannel(channel, value, frames);
        public void PlayCue(string cueId, float value) => world.RaiseCue(world._content.CueIndex(cueId), -1, director.EnemyId, director.BossX, director.BossY, value);

        public bool AddFeature(string kind, float minX, float minY, float maxX, float maxY, float radius, int warningFrames, int frames, string? handle, float? damage)
        {
            int k = world._content.FeatureKindIndex(kind);
            float? scaled = damage is float d && k >= 0 && world._content.FeatureKinds[k].Hurts?.DamagePerTick != null ? world._scaling.EnemyDamage(d) : damage;
            return world.AddFeature(new FeatureRequest(k, minX, minY, maxX, maxY, radius, warningFrames, frames, FeatureOwnerObjective, scaled, Handle: handle, AttackWarning: true));
        }

        public int SetFeature(string handle, string op) => director.SetFeature(handle, op);

        private static NotSupportedException PlayerOnly() => new("a player-effect operation in a boss director");
        public float PlayerStat(int slot, string statId) => 0f;
        public bool ApplyStatus(int enemyId, string statusId, int owner, int weapon, int stacks) => throw PlayerOnly();
        public void Raise(string trigger, int target, float amount) => throw PlayerOnly();
        public int PlayerLevel(int slot) => 0;
        public int DamageArea(float x, float y, in AreaHit area) => throw PlayerOnly();
        public int SeekHits(int count, float radius, float share, string? statusId, int stacks) => throw PlayerOnly();
        public int ExtraShots(int count, float spreadDegrees, float share) => throw PlayerOnly();
        public int HatchLeeches(int count, Weapons.LeechParams leech) => throw PlayerOnly();
        public int DetonateDeployables(float radius, bool onlyArmed) => throw PlayerOnly();
        public void SpawnZone(float x, float y, in ZoneSpawn zone) => throw PlayerOnly();
        public int PlayerCurrency(int slot) => 0;
        public void GrantCurrency(int slot, int amount) => throw PlayerOnly();
        public bool BounceHit(float range, float share, int jumps = 1, float drag = 0f) => throw PlayerOnly();
        public void BuffPlayer(int slot, string key, ModifierDef modifier, int frames, int maxStacks, float radius = 0f) => throw PlayerOnly();
    }

    /// <summary>An owner-less circle hit after a wind-up (a pod's impact, from a director), as the enemy context's delayed burst.</summary>
    private void OwnerlessBurst(float x, float y, float radius, int windupTicks, float damage, int source)
    {
        int windup = _scaling.AttackTelegraph(windupTicks);
        var t = new TelegraphState
        {
            Id = _nextTelegraphId++, EnemyId = -1, Shape = TelegraphShape.Circle, X = x, Y = y, DirX = 0f, DirY = 1f,
            Length = radius, StartTick = Tick, ImpactTick = Tick + windup,
        };
        _telegraphs.Add(t);
        _pendingBursts.Add((t.Id, _scaling.EnemyDamage(damage), DamageKind.Hit));
        _events.Add(new SimEvent(SimEventType.Telegraph, -1, source, x, y, windup));
    }
}
