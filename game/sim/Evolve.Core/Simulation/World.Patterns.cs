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
/// Boss patterns in the world (ADR-0004 §2–§4, N1 Issue 8): a patterned boss is ticked by the generic pattern runner in
/// place of its behaviours, through the same enemy context (so the same movement claims, telegraphs, hits and RNG stream).
/// Channels with an engine role drive the engine: <c>damage-taken</c> = the damage window (joins the vulnerability pool),
/// <c>immune</c> = the shell (no damage while set).
/// </summary>
public sealed partial class World
{
    private EncounterVerbContext? _encounterVerbs;

    private void TickPattern(ref EnemyState e)
    {
        CompiledPattern p = _content.EnemyPattern(e.Def)!;
        _enemyRunner.BeginPattern(p, e.Pattern!);
        PatternRunner.Tick(p, e.Pattern!, _enemyRunner);
    }

    private void InterruptPattern(ref EnemyState e)
    {
        if (!e.Pattern!.InFlight || !_enemyIndexById.TryGetValue(e.Id, out int index)) return;
        CompiledPattern p = _content.EnemyPattern(e.Def)!;
        _enemyRunner.Begin(index);
        _enemyRunner.BeginPattern(p, e.Pattern);
        PatternRunner.Interrupt(p, e.Pattern, _enemyRunner);
    }

    /// <summary>Per tick: timed channel values run out and go back to their defaults.</summary>
    private void TickChannels(ref EnemyState e)
    {
        PatternState s = e.Pattern!;
        CompiledPattern p = _content.EnemyPattern(e.Def)!;
        for (int i = 0; i < p.Channels.Length; i++)
            if (s.ChannelFrames[i] > 0 && --s.ChannelFrames[i] == 0) SetChannelValue(ref e, p, i, p.ChannelDefs[i].Default, 0);
    }

    private void SetChannelValue(ref EnemyState e, CompiledPattern p, int slot, float value, int frames)
    {
        PatternState s = e.Pattern!;
        ChannelDef def = p.ChannelDefs[slot];
        float before = s.Channel[slot];
        s.Channel[slot] = value;
        s.ChannelFrames[slot] = frames;
        switch (def.Role)
        {
            case "damage-taken": // joins the vulnerability pool and its cap, as the old behaviour window did
                if (frames > 0)
                {
                    s.DamageTaken = value;
                    s.DamageTakenFrames = Math.Max(s.DamageTakenFrames, frames);
                    s.ChannelFrames[slot] = 0; // DamageTakenFrames runs it down
                }
                else s.DamageTaken = value;
                break;
            case "immune":
                s.Shell = value > 0f;
                break;
        }
        // The runner event channel-closed:<id> (ADR-0004 §2 pending): the channel's gate closed. For an immune channel that is
        // the shell shutting (0 → > 0; the old ShellJustClosed); for any other, its window ending (> 0 → 0).
        if (def.Role == "immune" ? before <= 0f && value > 0f : before > 0f && value <= 0f)
        {
            int ev = Array.IndexOf(p.PendingEvents, "channel-closed:" + p.Channels[slot]);
            if (ev >= 0) s.Pending |= 1 << ev;
        }
    }

    /// <summary>A channel's value on a patterned enemy; the runner's built-ins included.</summary>
    private float ChannelValue(in EnemyState e, CompiledPattern p, string id)
    {
        int slot = p.ChannelSlot(id);
        if (slot >= 0)
            return p.ChannelDefs[slot].Role == "damage-taken" ? (e.Pattern!.DamageTakenFrames > 0 ? e.Pattern.DamageTaken : p.ChannelDefs[slot].Default) : e.Pattern!.Channel[slot];
        ChannelDef? def = null;
        foreach (ChannelDef c in _content.Channels) if (c.Id == id) def = c;
        return def?.Role switch { "phase" => e.BossPhase, "breather" => e.BreatherTicks > 0 ? 1f : 0f, _ => def?.Default ?? 0f };
    }

    /// <summary>Tests and the debug overlay: a patterned boss's channel value (0 when it has no pattern).</summary>
    public float BossChannel(int enemyId, string channel) =>
        FindEnemy(enemyId) is EnemyState e && e.Pattern != null ? ChannelValue(e, _content.EnemyPattern(e.Def)!, channel) : 0f;

    private sealed partial class EnemyRunner : IPatternRuntime
    {
        private CompiledPattern? _pattern;
        private PatternState? _state;

        public void BeginPattern(CompiledPattern p, PatternState s)
        {
            _pattern = p;
            _state = s;
        }

        public float Resolve(Adaptive value) => value.On(world.StepReached).Resolve(PlayersUp, PlayerCount, Math.Max(0, BossPhase));
        public bool StepReached(string difficulty) => world.StepReached(difficulty);

        public bool PickTarget(string selector, bool newChain, out float x, out float y, out float distance, out int slot)
        {
            if (!world._content.Plugins.TryGetTarget(selector, out ITargetSelector target)) throw new InvalidOperationException($"unknown target selector '{selector}'");
            return target.Pick(ref _state!.Targets, newChain, this, out x, out y, out distance, out slot);
        }

        public float Channel(string id) => world.ChannelValue(Me, _pattern!, id);

        public void SetChannel(string id, float value, int frames)
        {
            int slot = _pattern!.ChannelSlot(id);
            if (slot >= 0) world.SetChannelValue(ref Me, _pattern, slot, value, frames);
        }

        public float PauseScale => world._bossGroup == null ? 1f : world.GroupPauseScale(Me.Id);
        public bool BigAttacksTaken => world.BigAttacksTaken(Me.Id);
        public bool InOtherBossLane(float x, float y) => world.InOtherBossLane(Me.Id, x, y);

        public float Hp => Me.Hp;
        public float MaxHp => Me.MaxHp;
        public IReadOnlyList<ObjectiveArea> FeaturesOn(string kind) => world.FeatureAreas(kind, warned: false);

        public float BodyReach(float dirX, float dirY, float max)
        {
            float r = world.EnemyRadius(Me), pad = r - 0.15f; // it may stand against something already
            for (float at = 0.25f; at < max + 0.25f; at += 0.25f)
            {
                float d = MathF.Min(at, max), x = Me.X + dirX * d, y = Me.Y + dirY * d;
                if (!world._arena.InBounds(x, y, pad) || world._arena.Blocked(x, y, pad)) return d - 0.25f;
            }
            return max;
        }

        public void MoveToPoint(float x, float y)
        {
            if (!world.WideWay(Me.X, Me.Y, x, y, world.EnemyRadius(Me), out float dx, out float dy) && world._flow.Direction(Me.X, Me.Y) is var narrow && narrow != default) (dx, dy) = narrow;
            MoveDirection(dx, dy, world._content.EnemyList[Me.Def].Stats.MoveSpeed);
        }

        public float Hurt => Me.MaxHp - Me.Hp + (Me.Pattern?.Shrugged ?? 0f);
        public bool SittingOut => world._bossGroup != null && world.SitsOut(Me);
        public bool Away => Me.Under;
        public bool AloneInFight => world._bossGroup != null && world.AloneInFight(Me);
        public void SlideTo(float x, float y) => (Me.X, Me.Y) = (x, y);
        public void Place(float x, float y) => (Me.X, Me.Y, Me.PrevX, Me.PrevY) = (x, y, x, y);

        public bool HookTarget(float range, int maxHeld, out float x, out float y, out bool dashReady) => world.HookTarget(Me, range, maxHeld, out x, out y, out dashReady);
        public int HookPlayer(int telegraph, float radius, float reelSpeed, int ticks, int immuneTicks) => world.HookPlayer(Me, telegraph, radius, reelSpeed, ticks, immuneTicks);
        public bool Holds(int slot) => slot >= 0 && world._leash[slot] is PlayerLeash l && l.EnemyId == Me.Id;
        public void Free(int slot) { if (Holds(slot)) world.EndLeash(slot); }
        public bool SomeoneLeashed => world.SomeoneLeashed;

        public void PlayCue(string id, float value) => world.RaiseCue(world._content.CueIndex(id), -1, Me.Id, Me.X, Me.Y, value);

        public bool TelegraphAlive(int telegraph) => telegraph >= 0 && world.TelegraphIndex(telegraph) >= 0;

        public (float X, float Y) Facing
        {
            get
            {
                float dx = Me.X - Me.PrevX, dy = Me.Y - Me.PrevY, d = SimMath.Sqrt(dx * dx + dy * dy);
                return d > 1e-5f ? (dx / d, dy / d) : (1f, 0f);
            }
        }

        public IEncounterContext Verbs
        {
            get
            {
                world._encounterVerbs ??= new EncounterVerbContext(world);
                world._encounterVerbs.Begin(this);
                return world._encounterVerbs;
            }
        }
    }

    /// <summary>The context a boss pattern's <c>do</c> verbs see (ADR-0004 §8 encounter context): the event is at the boss.</summary>
    private sealed class EncounterVerbContext(World world) : IEncounterContext
    {
        private EnemyRunner _runner = null!;

        public void Begin(EnemyRunner runner) => _runner = runner;

        public ContentSet Content => world._content;
        public int Tick => world.Tick;
        public EffectEvent Event => new("encounter", 0, -1, -1, _runner.EnemyId, _runner.X, _runner.Y, 0f, 0f);
        public ref Pcg32 Random => ref world.Rng.System(RngSystem.EnemyAi);
        public bool LogEnabled => world.ProcLog.Enabled;
        public void Log(string text) => world.ProcLog.Add(world.Tick, 0, text);

        public float Resolve(Adaptive value) => _runner.Resolve(value);
        public (float X, float Y) FreePoint(float minPlayerDistance) => _runner.FreePoint(minPlayerDistance);
        public (float X, float Y) Self => (_runner.X, _runner.Y);
        public void SpawnAdd(string enemyId, float x, float y, int markerFrames) => _runner.SpawnAdd(enemyId, x, y, markerFrames);
        public void ImpactAt(float x, float y, float radius, int windupFrames, float damage) => _runner.DelayedBurstAt(x, y, radius, windupFrames, damage, DamageKind.Hit);
        public void SetChannel(string channel, float value, int frames) => _runner.SetChannel(channel, value, frames);

        public void PlayCue(string cueId, float value) => world.RaiseCue(world._content.CueIndex(cueId), -1, _runner.EnemyId, _runner.X, _runner.Y, value);

        public bool AddFeature(string kind, float minX, float minY, float maxX, float maxY, float radius, int warningFrames, int frames, string? handle, float? damage)
        {
            int k = world._content.FeatureKindIndex(kind);
            float? scaled = damage is float d && k >= 0 && world._content.FeatureKinds[k].Hurts?.DamagePerTick != null ? world._scaling.EnemyDamage(d) : damage;
            return world.AddFeature(new FeatureRequest(k, minX, minY, maxX, maxY, radius, warningFrames, frames, _runner.EnemyId, scaled, Handle: handle, AttackWarning: true));
        }

        public int SetFeature(string handle, string op) => world.SetFeature(handle, op);

        // Player-effect operations: encounter verbs never call them (the validator keeps player-only verbs out of patterns).
        private static NotSupportedException PlayerOnly() => new("a player-effect operation in a boss pattern");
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
}
