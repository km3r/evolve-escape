using System;
using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Enemies;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

/// <summary>
/// A behaviour piece's state (ADR-0004 §3): a fixed-size struct the pattern runner owns and hashes. Pieces keep no other
/// state (no <c>EnemyState</c> fields, no static or instance fields).
/// </summary>
public struct PieceState
{
    public int Stage, Timer, Count, Links;
    public float F0, F1, F2, F3;
    public int Tel0, Tel1, Tel2, Tel3;

    /// <summary>A fresh state: every telegraph handle is -1.</summary>
    public static PieceState Fresh => new() { Tel0 = -1, Tel1 = -1, Tel2 = -1, Tel3 = -1 };

    /// <summary>Telegraph handle n (0-3).</summary>
    public readonly int Tel(int n) => n switch { 0 => Tel0, 1 => Tel1, 2 => Tel2, _ => Tel3 };

    public void SetTel(int n, int id)
    {
        switch (n)
        {
            case 0: Tel0 = id; break;
            case 1: Tel1 = id; break;
            case 2: Tel2 = id; break;
            default: Tel3 = id; break;
        }
    }

    internal readonly void MixInto(ref ulong h)
    {
        StateHash.Mix(ref h, Stage);
        StateHash.Mix(ref h, Timer);
        StateHash.Mix(ref h, Count);
        StateHash.Mix(ref h, Links);
        StateHash.Mix(ref h, F0);
        StateHash.Mix(ref h, F1);
        StateHash.Mix(ref h, F2);
        StateHash.Mix(ref h, F3);
        StateHash.Mix(ref h, Tel0);
        StateHash.Mix(ref h, Tel1);
        StateHash.Mix(ref h, Tel2);
        StateHash.Mix(ref h, Tel3);
    }
}

/// <summary>What a piece's tick returned: still running, or done with one of its declared outcomes.</summary>
public readonly record struct PieceResult(bool Done, string Outcome)
{
    public static readonly PieceResult Running = new(false, "");
    public static PieceResult Finish(string outcome) => new(true, outcome);
}

/// <summary>
/// The world as a pattern (and its pieces) sees it, for one patterned enemy, for one tick (ADR-0004 §3): the enemy context,
/// plus adaptive values, target selectors, channels and a few read-only facts. Follow-ups go through the deferred queue;
/// randomness comes from the enemy-AI stream (<see cref="IEnemyContext.Random"/>).
/// </summary>
public interface IPatternContext : IEnemyContext
{
    /// <summary>An adaptive number for the players up now, the run's player count and this boss phase.</summary>
    float Resolve(Adaptive value);

    /// <summary>
    /// Pick a player with a <c>target/…</c> selector. <paramref name="newChain"/> starts a chain (a fresh attack); false =
    /// the next link of the current chain. The selectors' memory (last player, players hit this chain) is the runner's.
    /// </summary>
    bool PickTarget(string selector, bool newChain, out float x, out float y, out float distance, out int slot);

    /// <summary>A channel's value (ADR-0004 §4), by ID; the runner's built-ins included (<c>channel/phase</c>, <c>channel/breather</c>).</summary>
    float Channel(string id);

    /// <summary>Set one of the boss's channels for <paramref name="frames"/> (0 = until changed).</summary>
    void SetChannel(string id, float value, int frames);

    /// <summary>The run plays this step of the ladder or a later one.</summary>
    bool StepReached(string difficulty) => false;

    /// <summary>The telegraph still exists (not ended, not cleared by an interrupt).</summary>
    bool TelegraphAlive(int telegraph);

    /// <summary>The direction the enemy last moved in (unit), or +x when it hasn't.</summary>
    (float X, float Y) Facing { get; }

    // What area pieces ask (AreaPieces.cs).
    /// <summary>The arena's named layouts.</summary>
    IReadOnlyDictionary<string, Content.ArenaLayoutDef>? Layouts => null;
    /// <summary>Where a player stands; false if that slot isn't up.</summary>
    bool PlayerUpAt(int slot, out float x, out float y)
    {
        (x, y) = (0f, 0f);
        return false;
    }
    /// <summary>A feature that hurts covers the area's middle, or is about to.</summary>
    bool Hazardous(ObjectiveArea area) => false;
    /// <summary>Someone in the area is part-way through a revive.</summary>
    bool ReviveIn(ObjectiveArea area) => false;
    /// <summary>An enemy of this type (or its marker) is in the area.</summary>
    bool EnemyIn(string enemyId, ObjectiveArea area) => false;
    // What docking asks (DockPieces.cs).
    float Hp => 0f;
    float MaxHp => 1f;
    /// <summary>The areas of a feature kind that are on.</summary>
    IReadOnlyList<ObjectiveArea> FeaturesOn(string kind) => [];
    /// <summary>How far the body gets in a straight line before a wall, a solid feature or the arena's side stops it.</summary>
    float BodyReach(float dirX, float dirY, float max) => max;
    void PlayCue(string id, float value) { }
    // What parts of one fight ask (GripPieces.cs, link.stages).
    /// <summary>All the damage it ever took, what it shrugged off at a phase's end included.</summary>
    float Hurt => MaxHp - Hp;
    /// <summary>The fight keeps it out of the way now.</summary>
    bool SittingOut => false;
    /// <summary>It is where nothing reaches it (<see cref="IEnemyContext.SetUnderground"/>).</summary>
    bool Away => false;
    /// <summary>Every other part of the fight is out of the way or dead.</summary>
    bool AloneInFight => false;
    /// <summary>Be somewhere else at once (only while nobody can see it).</summary>
    void Place(float x, float y) { }
    /// <summary>The nearest player in range who may be hooked; false if there is none, or <paramref name="maxHeld"/> are already.</summary>
    bool HookTarget(float range, int maxHeld, out float x, out float y, out bool dashReady)
    {
        (x, y, dashReady) = (0f, 0f, false);
        return false;
    }
    /// <summary>Put the nearest player in a telegraph on a leash; their slot, or -1.</summary>
    int HookPlayer(int telegraph, float radius, float reelSpeed, int ticks, int immuneTicks) => -1;
    /// <summary>This enemy still has that player on its leash.</summary>
    bool Holds(int slot) => false;
    void Free(int slot) { }
    /// <summary>Someone is on a leash, or was just freed from one.</summary>
    bool SomeoneLeashed => false;
    /// <summary>Another boss's lane or sweep covers the spot, warned or live.</summary>
    bool InOtherBossLane(float x, float y) => false;
}

/// <summary>
/// A behaviour piece (ADR-0004 §3): a typed, generic C# plug-in for an attack part steps can't express, used from pattern data
/// as <c>{ "use": "piece/…", "params": { … }, "on": { outcome: [steps] } }</c>. Registered by ID like verbs. Contract:
/// <see cref="PatternContracts.CheckPiece"/>.
/// </summary>
public interface IPatternPiece
{
    /// <summary><c>piece/&lt;kebab-name&gt;</c>, named by what it does, never by a boss.</summary>
    string Id { get; }
    Type ParamsType { get; }
    /// <summary>Declared outcomes; the validator checks the data's <c>on</c> keys against them.</summary>
    IReadOnlyList<string> Outcomes { get; }
    void Validate(object parameters, ParamValidation validation);
    /// <summary>Every wind-up it can show (every adaptive value), for the telegraph floor.</summary>
    IEnumerable<int> WindupTicks(object parameters);
    IEnumerable<int> RecoveryTicks(object parameters);
    /// <summary>Starts on the tick the step is reached (it may already show telegraphs).</summary>
    void Start(object parameters, ref PieceState state, IPatternContext context);
    /// <summary>Each later tick until it returns an outcome.</summary>
    PieceResult Tick(object parameters, ref PieceState state, IPatternContext context);
    /// <summary>A phase threshold (or freeze) cut it short: end every telegraph and feature it made.</summary>
    void Interrupt(object parameters, ref PieceState state, IPatternContext context);

    /// <summary>
    /// Frames the runner's gap must at least last after this piece is interrupted (beyond the runner's 30 f). Port quirk, as
    /// coded (Q-176 (b)): the legacy Warden reused its gap counter as the charge's frame count, so a threshold mid-charge left
    /// a gap of the frames the charge had left. Default 0.
    /// </summary>
    int InterruptGap(object parameters, in PieceState state) => 0;
}

/// <summary>Typed base class for pieces.</summary>
public abstract class PatternPiece<TParams> : IPatternPiece where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);
    public abstract IReadOnlyList<string> Outcomes { get; }
    void IPatternPiece.Validate(object p, ParamValidation v) => Validate((TParams)p, v);
    IEnumerable<int> IPatternPiece.WindupTicks(object p) => WindupTicks((TParams)p);
    IEnumerable<int> IPatternPiece.RecoveryTicks(object p) => RecoveryTicks((TParams)p);
    void IPatternPiece.Start(object p, ref PieceState s, IPatternContext ctx) => Start((TParams)p, ref s, ctx);
    PieceResult IPatternPiece.Tick(object p, ref PieceState s, IPatternContext ctx) => Tick((TParams)p, ref s, ctx);
    void IPatternPiece.Interrupt(object p, ref PieceState s, IPatternContext ctx) => Interrupt((TParams)p, ref s, ctx);
    protected virtual void Validate(TParams p, ParamValidation v) { }
    protected virtual IEnumerable<int> WindupTicks(TParams p) => [];
    protected virtual IEnumerable<int> RecoveryTicks(TParams p) => [];
    protected abstract void Start(TParams p, ref PieceState s, IPatternContext ctx);
    protected abstract PieceResult Tick(TParams p, ref PieceState s, IPatternContext ctx);

    /// <summary>Default: end telegraphs 0-3.</summary>
    protected virtual void Interrupt(TParams p, ref PieceState s, IPatternContext ctx)
    {
        for (int i = 0; i < 4; i++)
            if (s.Tel(i) >= 0) { ctx.EndTelegraph(s.Tel(i)); s.SetTel(i, -1); }
    }

    protected static IEnumerable<int> Ints(Adaptive a)
    {
        foreach (float v in a.All) yield return (int)v;
    }
}

/// <summary>The memory target selectors share on one patterned enemy: the last player picked (+1; 0 = none) and the players hit in the current chain (bit n = slot n).</summary>
public struct TargetMemory
{
    public int Last;
    public int Chain;
}

/// <summary>
/// A <c>target/…</c> selector (ADR-0004 §2 "Targets"): picks a player for an attack, registered like plug-ins, with a
/// contract test. These are the Warden's M5 co-op rules moved out of its class.
/// </summary>
public interface ITargetSelector
{
    string Id { get; }
    bool Pick(ref TargetMemory memory, bool newChain, IEnemyContext context, out float x, out float y, out float distance, out int slot);
}

/// <summary><c>target/nearest</c>: the enemy's current target (its Threat-weighted pick), else the nearest player up.</summary>
public sealed class NearestTarget : ITargetSelector
{
    public string Id => "target/nearest";

    public bool Pick(ref TargetMemory m, bool newChain, IEnemyContext ctx, out float x, out float y, out float d, out int slot)
    {
        slot = -1;
        return ctx.TargetPlayer(out x, out y, out d);
    }
}

/// <summary><c>target/not-last</c>: never the player picked last time while 2+ are up; else the enemy's own pick. A pick starts a new chain.</summary>
public sealed class NotLastTarget : ITargetSelector
{
    public string Id => "target/not-last";

    public bool Pick(ref TargetMemory m, bool newChain, IEnemyContext ctx, out float x, out float y, out float d, out int slot) =>
        PickNotLast(ref m, ctx, out x, out y, out d, out slot);

    internal static bool PickNotLast(ref TargetMemory m, IEnemyContext ctx, out float x, out float y, out float d, out int slot)
    {
        int last = m.Last - 1;
        slot = -1;
        (x, y, d) = (0f, 0f, float.MaxValue);
        bool found = ctx.PlayersUp >= 2 && last >= 0 && ctx.TargetPlayerExcluding(1 << last, out x, out y, out d, out slot);
        if (slot < 0) found = ctx.TargetPlayerExcluding(0, out x, out y, out d, out slot); // the enemy's own pick
        m.Last = slot + 1;
        m.Chain = slot >= 0 ? 1 << slot : 0;
        return found;
    }
}

/// <summary><c>target/leashed</c>: a player who is on a leash now; with none, as <c>target/nearest</c>.</summary>
public sealed class LeashedTarget : ITargetSelector
{
    public string Id => "target/leashed";

    public bool Pick(ref TargetMemory m, bool newChain, IEnemyContext ctx, out float x, out float y, out float d, out int slot)
    {
        slot = ctx.LeashedPlayer(out x, out y);
        if (slot < 0) return ctx.TargetPlayer(out x, out y, out d);
        d = SimMath.Sqrt((x - ctx.X) * (x - ctx.X) + (y - ctx.Y) * (y - ctx.Y));
        return true;
    }
}

/// <summary>
/// <c>target/spread</c>: the next link of a chain takes the nearest player up not yet hit in it; once all have been, a new
/// round that excludes only the last one. So a chain covers min(A, links) players. A new chain starts as <c>target/not-last</c>.
/// </summary>
public sealed class SpreadTarget : ITargetSelector
{
    public string Id => "target/spread";

    public bool Pick(ref TargetMemory m, bool newChain, IEnemyContext ctx, out float x, out float y, out float d, out int slot)
    {
        if (newChain) return NotLastTarget.PickNotLast(ref m, ctx, out x, out y, out d, out slot);
        int victims = m.Chain, last = m.Last - 1;
        if (!ctx.TargetPlayerExcluding(victims, out x, out y, out d, out slot)) return false;
        if (slot >= 0 && (victims & 1 << slot) != 0) // everyone up was hit: a new round
        {
            victims = last >= 0 ? 1 << last : 0;
            if (ctx.PlayersUp >= 2 && last >= 0) ctx.TargetPlayerExcluding(victims, out x, out y, out d, out slot);
        }
        if (slot >= 0)
        {
            m.Last = slot + 1;
            m.Chain = victims | 1 << slot;
        }
        return true;
    }
}
