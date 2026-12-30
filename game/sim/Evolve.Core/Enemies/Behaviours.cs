using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

/// <summary>
/// One behaviour's state on one enemy, owned and hashed by the world (plug-ins hold none). By convention
/// <see cref="Phase"/> 0 = idle: the world resets it to 0 (and drops the telegraph) when the enemy is frozen.
/// </summary>
public struct BehaviourState
{
    public int Phase;
    public int Timer;
    public int Cooldown;
    /// <summary>The behaviour's telegraph id, or -1.</summary>
    public int Telegraph;
    public float DirX, DirY, A, B, C;
}

/// <summary>The world as an enemy behaviour sees it, for one enemy, for one tick.</summary>
public interface IEnemyContext
{
    /// <summary>Break any breakable cover within <paramref name="radius"/> of a point (a ram impact). True if something broke.</summary>
    bool BreakCover(float x, float y, float radius) => false;
    ContentSet Content { get; }
    int Tick { get; }
    int EnemyId { get; }
    float X { get; }
    float Y { get; }
    float Radius { get; }

    /// <summary>The enemy-AI random stream.</summary>
    ref Pcg32 Random { get; }

    /// <summary>Nearest living player; false if none.</summary>
    bool TargetPlayer(out float x, out float y, out float distance);

    /// <summary>
    /// The nearest living player whose slot is not in <paramref name="excludeMask"/> (bit n = slot n); when every living
    /// player is excluded, the nearest living player. <paramref name="slot"/> is the one picked (-1 if none). Co-op
    /// behaviours use it to spread attacks over the players up (levels-and-bosses.md, M5 Issue 5). Default: no exclusion.
    /// </summary>
    bool TargetPlayerExcluding(int excludeMask, out float x, out float y, out float distance, out int slot)
    {
        slot = -1;
        return TargetPlayer(out x, out y, out distance);
    }

    /// <summary>A player on a leash now (the lowest slot), or -1.</summary>
    int LeashedPlayer(out float x, out float y) { (x, y) = (0f, 0f); return -1; }
    /// <summary>How fast the target walks now, units per second. A dash counts as walking that way, so it never throws an aim ahead.</summary>
    void TargetVelocity(out float vx, out float vy) => (vx, vy) = (0f, 0f);
    /// <summary>The spot between the target and the player nearest to it, when that one is within <paramref name="range"/>.</summary>
    bool TargetPair(float range, out float x, out float y) { (x, y) = (0f, 0f); return false; }
    /// <summary>Its walking speed, for a <see cref="MoveDirection"/> of its own.</summary>
    float WalkSpeed => 3f;
    /// <summary>Which way its shield faces (<see cref="EnemyDef.Shield"/>): a unit vector.</summary>
    void FaceShield(float dirX, float dirY) { }

    /// <summary>True if a shot from the enemy to (x, y) crosses no wall that stops shots.</summary>
    bool ClearShot(float x, float y);

    /// <summary>The shared "on screen" test (G13): this enemy's centre is at least the inset inside the sim's camera frame.</summary>
    bool OnScreen { get; }

    /// <summary>
    /// The core's gate for starting an attack: on screen (G13) and a free attack token on the current target (G23).
    /// Check it before every <see cref="BeginTelegraph"/>; when false, keep moving and retry. Started attacks always finish.
    /// </summary>
    bool CanStartAttack { get; }

    /// <summary>The arena's half extents (for picking positions).</summary>
    (float HalfWidth, float HalfDepth) ArenaHalfSize { get; }

    // Movement claims: the last claim this tick wins. No claim = stand still.
    void MoveAlongFlow(float speedScale = 1f);
    void MoveDirection(float dx, float dy, float speed, bool dash = false);
    /// <summary>This tick's move goes over things that stop feet but not shots (a leap over the lift's engine).</summary>
    void FlyOver() { }
    void Hold();
    /// <summary>Stand at this point from this tick on, whatever is in the way (a body on a rail).</summary>
    void SlideTo(float x, float y) { }
    /// <summary>Walk to a point round walls, by a way wide enough for the body (a boss among engines).</summary>
    void MoveToPoint(float x, float y) => MoveAlongFlow();

    /// <summary>Show a telegraph; impact comes after <paramref name="windupTicks"/> (never fewer than the floor). Returns its id.</summary>
    int BeginTelegraph(TelegraphShape shape, float dirX, float dirY, float length, float width, int windupTicks, int count = 0);

    /// <summary>The run's difficulty × player count (M4 Issue 4): <see cref="BeginTelegraph"/> already scales its wind-up;
    /// a behaviour that times part of a telegraph itself (the Sniper's track) scales that part here. Default: neutral.</summary>
    RunScaling Scaling => RunScaling.Neutral;

    /// <summary>True once the telegraph's impact tick has come.</summary>
    bool TelegraphReady(int telegraph);

    /// <summary>Move a telegraph's anchor (a sweep that follows the body; a fan that turns). Its timing never changes.</summary>
    void MoveTelegraph(int telegraph, float x, float y, float dirX, float dirY);

    /// <summary>
    /// Damage every living player inside the telegraph's shape, each at most once per telegraph, pushing them
    /// <paramref name="knockback"/> units away from its origin. Does nothing before impact. Returns how many were hit.
    /// </summary>
    int HitPlayersInTelegraph(int telegraph, float damage, DamageKind kind, float knockback = 0f, bool targeted = true);

    /// <summary>
    /// A burst that outlives the enemy: a circle telegraph at its position now, and the hit at impact (death bursts).
    /// </summary>
    void DelayedBurst(float radius, int windupTicks, float damage, DamageKind kind);
    /// <summary>As <see cref="DelayedBurst"/>, at a point (a dropped pod's impact ring).</summary>
    void DelayedBurstAt(float x, float y, float radius, int windupTicks, float damage, DamageKind kind);
    /// <summary>
    /// A lob that outlives the enemy: in the air for <paramref name="flightTicks"/> with its landing circle showing, then a
    /// hit in the circle and a hostile pool there. Pools hurt per zone tick; a player in several takes one tick.
    /// </summary>
    void LobAt(float x, float y, float radius, int flightTicks, float damage, DamageKind kind, float poolRadius, int poolTicks, float poolDamage) =>
        DelayedBurstAt(x, y, radius, flightTicks, damage, kind);
    /// <summary>Ticks until a telegraph's impact (0 = now or past, or it's gone).</summary>
    int TelegraphTicksLeft(int telegraph) => 0;
    /// <summary>Presentation: something flies from a point to this telegraph's spot in its last <paramref name="airTicks"/> ticks
    /// (a lob; or, for an enemy's own telegraph, the enemy leaping).</summary>
    void SetTelegraphFlight(int telegraph, float fromX, float fromY, int airTicks) { }
    /// <summary>Leash every player inside a telegraph that has reached impact (not dashing, not leashed or just freed): they can't
    /// get further from this enemy than <paramref name="radius"/> until it ends. Returns how many.</summary>
    int LeashPlayersInTelegraph(int telegraph, float radius, int ticks, int immuneTicks) => 0;
    /// <summary>Go underground (out of reach, touching nothing) or come up.</summary>
    void SetUnderground(bool on) { }
    /// <summary>The most hurt enemy in range that may be healed, has lost at least this share of its HP and has no cord yet; -1 = none.</summary>
    int MostHurtAlly(float range, float minLost) => -1;
    /// <summary>That enemy is alive, healable and this close.</summary>
    bool AllyInReach(int enemyId, float range) => false;
    /// <summary>Heal it for this tick; false when it is full.</summary>
    bool HealAlly(int enemyId, float sharePerSecond, float maxPerSecond, float eliteShare) => false;
    /// <summary>The cord to an enemy (-1 = none), charging or healing: the client draws it, and no second cord goes to that enemy.</summary>
    void SetCord(int enemyId, bool healing) { }
    /// <summary>As <see cref="SpawnChild"/>, for a spawner that counts its own: the child counts in <see cref="OwnAlive"/>.</summary>
    void SpawnOwnChild(string enemyId, float x, float y, int markerTicks) => SpawnChild(enemyId, x, y, markerTicks);
    /// <summary>This enemy's own children alive now, their spawn markers included.</summary>
    int OwnAlive => 0;
    /// <summary>The wave is at its alive cap: a spawner waits.</summary>
    bool AtAliveCap => false;
    /// <summary>Alive enemies of a type, spawn markers included.</summary>
    int AliveOf(string enemyId) => 0;
    /// <summary>The way the target faces: its hand aim, else its last move direction.</summary>
    void TargetFacing(out float dirX, out float dirY) => (dirX, dirY) = (0f, 1f);
    /// <summary>Presentation: show a circle telegraph as an expanding ring at this radius (its start radius in the wind-up).</summary>
    void SetTelegraphRing(int telegraph, float radius);
    /// <summary>Presentation: this telegraph is a sweep (or one of its beams) that starts at <paramref name="from"/> (radians)
    /// and turns <paramref name="turn"/> (signed, + counter-clockwise), with <paramref name="beams"/> beams spread evenly.</summary>
    void SetTelegraphSweep(int telegraph, float from, float turn, int beams = 1);

    /// <summary>Distance from the enemy along a direction to the first wall that stops shots (at most <paramref name="max"/>).</summary>
    float RayLength(float dirX, float dirY, float max);

    /// <summary>Nearest other living enemy that doesn't share the running behaviour; false if none.</summary>
    bool NearestAlly(out float x, out float y, out float distance);

    /// <summary>Bubble up to <paramref name="maxTargets"/> nearby enemies (see <c>behaviour/shield-projector</c>). Returns how many.</summary>
    int ShieldAllies(float radius, int maxTargets, float fraction, float min, float max, int lockoutTicks, float leash, string? priorityTag, string? excludeTag);

    /// <summary>Fire an enemy bullet; only from a telegraph that has reached impact. Bullets hurt players and stop at walls.</summary>
    void FireBullet(int telegraph, float dirX, float dirY, float speed, float damage, int lifeTicks, DamageKind kind, float radius = 0.2f);

    void EndTelegraph(int telegraph);

    /// <summary>Mark how a telegraph should read (tracking, locked). Presentation only: timing and damage never change.</summary>
    void SetTelegraphPhase(int telegraph, TelegraphPhase phase);

    /// <summary>The enemy dies (no kill credit), e.g. after its own burst.</summary>
    void Die();

    // ---- bosses (M3 Issue 13)

    /// <summary>Walk to the closest thing the team guards (Ascend's engines), round walls.</summary>
    void MoveToGuarded(float speedScale = 1f) => MoveAlongFlow(speedScale);
    /// <summary>There is one that can be attacked; <paramref name="distance"/> is from this enemy's edge to its body.</summary>
    bool GuardedInReach(out float distance) { distance = float.MaxValue; return false; }
    /// <summary>Damage the closest one.</summary>
    void HurtGuarded(float damage) { }
    /// <summary>A cable from this enemy to a point on the floor for this tick (the client draws it); <paramref name="drag"/> is the
    /// share it takes off the objective's progress while hooked, 0 while the cable is still flying (Hook Drone).</summary>
    void HookTo(float x, float y, float drag) { }
    /// <summary>Take one of the objective's spots, or keep the one it has (Ballast); false when none is free.</summary>
    bool TakeSpot(out float x, out float y) { (x, y) = (0f, 0f); return false; }
    /// <summary>Walk to the spot it has taken, round walls.</summary>
    void MoveToSpot(float speedScale) => MoveAlongFlow(speedScale);
    bool Sitting => false;
    /// <summary>Sit down or get up; sitting takes <paramref name="weight"/> (a share) off the objective's progress, frozen or not.</summary>
    void SitDown(bool on, float weight = 0f) { }
    /// <summary>Ticks since a player last hurt this enemy (1000 = long ago or never).</summary>
    int TicksSinceHit => 1000;

    /// <summary>The boss phase (0-based) of this enemy; 0 for others.</summary>
    int BossPhase { get; }

    /// <summary>The run's player count and the players still up (mechanics scale by min(A, …)).</summary>
    int PlayerCount { get; }
    int PlayersUp { get; }

    /// <summary>Damage players inside a ring band around the telegraph's centre (an expanding shock ring), each at most once
    /// per telegraph. Does nothing before impact.</summary>
    int HitPlayersInRing(int telegraph, float inner, float outer, float damage, DamageKind kind);

    /// <summary>Damage players within <paramref name="reach"/> of the enemy's body now (a charge passing), each at most once
    /// per telegraph. Does nothing before the telegraph's impact.</summary>
    int HitPlayersNearBody(int telegraph, float reach, float damage, DamageKind kind);

    /// <summary>Queue an add at a point: a spawn marker shows for <paramref name="markerTicks"/> first (a pod landing).</summary>
    void SpawnAdd(string enemyId, float x, float y, int markerTicks);

    /// <summary>As <see cref="SpawnAdd"/>, for an enemy this one turns into: it gets the wave's enemy HP multiplier, as its parent did.</summary>
    void SpawnChild(string enemyId, float x, float y, int markerTicks) => SpawnAdd(enemyId, x, y, markerTicks);

    /// <summary>Ticks of the burst this enemy's elite trait leaves when it dies here (0 = none), so children can wait it out.</summary>
    int DeathBurstTicks => 0;

    /// <summary>
    /// An arena feature this enemy owns (ADR-0004 §5, N1 Issue 6) over the rectangle: it warns for <paramref name="warnTicks"/>
    /// (scaled like an attack wind-up; a telegraph for <c>warningTelegraph</c> kinds such as the live floor), then is on for
    /// <paramref name="liveTicks"/>. <paramref name="damage"/> overrides the kind's hurt amount (before difficulty scaling).
    /// </summary>
    void AddFeature(string kind, float minX, float minY, float maxX, float maxY, int warnTicks, int liveTicks, float? damage = null);

    /// <summary>Ends this enemy's features now: warnings not yet on are cancelled (their telegraphs go), live zones go.
    /// Nothing happens if it has none.</summary>
    void EndFeatures();

    /// <summary>A point inside the arena at least <paramref name="minPlayerDistance"/> from every player.</summary>
    (float X, float Y) FreePoint(float minPlayerDistance);
}

/// <summary>
/// Movement or attack patterns enemies combine (ADR-0003 §5: <c>IEnemyBehaviour</c>), referenced from enemy data as
/// <c>{ "use": "behaviour/lunge", "params": { ... } }</c>. Same contract as other plug-ins (<see cref="PluginContracts"/>).
/// </summary>
public interface IEnemyBehaviour
{
    /// <summary><c>behaviour/&lt;name&gt;</c>.</summary>
    string Id { get; }
    Type ParamsType { get; }
    void Validate(object parameters, ParamValidation validation);

    /// <summary>The wind-ups (ticks) its attacks declare, so validation can enforce the telegraph floor.</summary>
    IEnumerable<int> WindupTicks(object parameters);

    /// <summary>The recovery (ticks) after its attack, so validation can check <c>heavy</c> attacks (G17). Empty = no attack.</summary>
    IEnumerable<int> RecoveryTicks(object parameters);

    void Tick(object parameters, ref BehaviourState state, IEnemyContext context);

    /// <summary>The enemy has just been killed (by players or itself); last chance for death effects.</summary>
    void OnKilled(object parameters, ref BehaviourState state, IEnemyContext context);

    /// <summary>True if <see cref="OnKilled"/> also runs when the floor kills it (acid, gas): "on death, any cause".</summary>
    bool OnEnvironmentDeath => false;

    /// <summary>A boss phase has just started (<see cref="IEnemyContext.BossPhase"/> is the new one), after its attacks were
    /// interrupted and before its breather. Behaviours don't tick during the breather, so phase-bound clean-up goes here.</summary>
    void OnBossPhase(object parameters, ref BehaviourState state, IEnemyContext context);
}

public abstract class EnemyBehaviour<TParams> : IEnemyBehaviour where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);
    void IEnemyBehaviour.Validate(object parameters, ParamValidation validation) => Validate((TParams)parameters, validation);
    IEnumerable<int> IEnemyBehaviour.WindupTicks(object parameters) => WindupTicks((TParams)parameters);
    IEnumerable<int> IEnemyBehaviour.RecoveryTicks(object parameters) => RecoveryTicks((TParams)parameters);
    void IEnemyBehaviour.Tick(object parameters, ref BehaviourState state, IEnemyContext context) => Tick((TParams)parameters, ref state, context);
    void IEnemyBehaviour.OnKilled(object parameters, ref BehaviourState state, IEnemyContext context) => OnKilled((TParams)parameters, ref state, context);
    void IEnemyBehaviour.OnBossPhase(object parameters, ref BehaviourState state, IEnemyContext context) => OnBossPhase((TParams)parameters, ref state, context);
    protected virtual void OnKilled(TParams parameters, ref BehaviourState state, IEnemyContext context) { }
    protected virtual void OnBossPhase(TParams parameters, ref BehaviourState state, IEnemyContext context) { }
    protected virtual void Validate(TParams parameters, ParamValidation validation) { }
    protected virtual IEnumerable<int> WindupTicks(TParams parameters) => [];
    protected virtual IEnumerable<int> RecoveryTicks(TParams parameters) => [];
    protected abstract void Tick(TParams parameters, ref BehaviourState state, IEnemyContext context);
}

/// <summary>A behaviour with its parameters and the attack data around it (<c>heavy</c>, <c>tokensPerTarget</c>).</summary>
public sealed record CompiledBehaviour(IEnemyBehaviour Behaviour, object Params, bool Heavy = false, int? TokensPerTarget = null, string? TokenGroup = null);

public sealed record ChaseParams
{
    public float SpeedScale { get; init; } = 1f;
    /// <summary>Take a way wide enough for the whole body (a big boss among engines and bollards), not the crowd's.</summary>
    public bool Wide { get; init; }
}

/// <summary><c>behaviour/chase</c>: walk the flow field toward the nearest player (around walls). Enemies with no behaviours chase.</summary>
public sealed class ChaseBehaviour : EnemyBehaviour<ChaseParams>
{
    public override string Id => "behaviour/chase";

    protected override void Validate(ChaseParams p, ParamValidation v)
    {
        if (p.SpeedScale < 0f) v.Error("speedScale", "must be >= 0");
    }

    protected override void Tick(ChaseParams p, ref BehaviourState state, IEnemyContext ctx)
    {
        if (!p.Wide) ctx.MoveAlongFlow(p.SpeedScale);
        else if (ctx.TargetPlayer(out float x, out float y, out float d) && d > ctx.Radius + 0.5f) ctx.MoveToPoint(x, y);
        else ctx.Hold();
    }
}

public sealed record LungeParams
{
    /// <summary>Starts a lunge when a player is this close and in the clear.</summary>
    public float TriggerRange { get; init; } = 6f;
    public required int WindupTicks { get; init; }
    public float Length { get; init; } = 5f;
    public float Width { get; init; } = 0.9f;
    public float DashSpeed { get; init; } = 25f;
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    public int RecoveryTicks { get; init; } = 30;
    public int CooldownTicks { get; init; } = 150;
    /// <summary>Only from at least this far off the way the target faces (Stalker). 0 = from anywhere.</summary>
    public float MinFacingAngleDegrees { get; init; }
    /// <summary>After this long in range it goes anyway, so staring one down buys time but never stalls a wave.</summary>
    public int PatienceTicks { get; init; } = 240;
    /// <summary>Rushes again this many times, each on a new line at where the target is then, before it recovers.</summary>
    public int Repeats { get; init; }
    public int RepeatWindupTicks { get; init; } = 30;
}

/// <summary>
/// <c>behaviour/lunge</c> (Lunger): hold still and telegraph a line toward the target for the wind-up, then dash along
/// exactly that line (damaging players inside it), then recover. The line is the true hit area.
/// Phases: 0 idle, 1 wind-up, 2 dash, 3 recovery.
/// </summary>
public sealed class LungeBehaviour : EnemyBehaviour<LungeParams>
{
    public override string Id => "behaviour/lunge";

    protected override void Validate(LungeParams p, ParamValidation v)
    {
        if (!(p.Length > 0f) || !(p.Width > 0f)) v.Error("length", "length and width must be > 0");
        if (!(p.DashSpeed > 0f)) v.Error("dashSpeed", "must be > 0");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
        if (p.RecoveryTicks < 0 || p.CooldownTicks < 0) v.Error("cooldownTicks", "timers must be >= 0");
        if (p.MinFacingAngleDegrees is < 0f or >= 180f) v.Error("minFacingAngleDegrees", "must be 0 to 180");
        if (p.Repeats < 0) v.Error("repeats", "must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(LungeParams p) => p.Repeats > 0 ? [p.WindupTicks, p.RepeatWindupTicks] : [p.WindupTicks];
    protected override IEnumerable<int> RecoveryTicks(LungeParams p) => [p.RecoveryTicks];

    protected override void Tick(LungeParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0)
                {
                    s.Cooldown--;
                    return;
                }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || d > p.TriggerRange || !ctx.ClearShot(px, py) || !ctx.CanStartAttack) return;
                if (p.MinFacingAngleDegrees > 0f)
                {
                    ctx.TargetFacing(out float fx, out float fy);
                    bool inFront = ((ctx.X - px) * fx + (ctx.Y - py) * fy) / MathF.Max(d, 1e-4f) > SimMath.Cos(p.MinFacingAngleDegrees * MathF.PI / 180f);
                    if (inFront && ++s.B < p.PatienceTicks) return;
                    s.B = 0f;
                }
                s.DirX = d > 1e-4f ? (px - ctx.X) / d : 1f;
                s.DirY = d > 1e-4f ? (py - ctx.Y) / d : 0f;
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Line, s.DirX, s.DirY, p.Length, p.Width, p.WindupTicks);
                s.Phase = 1;
                s.C = 0f; // rushes made again
                ctx.Hold();
                return;
            case 1:
                ctx.Hold();
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                s.Phase = 2;
                s.A = 0f; // distance dashed
                goto case 2;
            case 2:
                float step = p.DashSpeed * SimConstants.TickSeconds;
                ctx.MoveDirection(s.DirX, s.DirY, p.DashSpeed, dash: true); // a dash: haste never changes it
                ctx.HitPlayersInTelegraph(s.Telegraph, p.Damage, p.Kind);
                s.A += step;
                if (s.A + step <= p.Length) return;
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                if (s.C < p.Repeats && ctx.TargetPlayer(out px, out py, out d) && d > 1e-4f && ctx.ClearShot(px, py))
                {
                    s.C += 1f;
                    s.DirX = (px - ctx.X) / d;
                    s.DirY = (py - ctx.Y) / d;
                    s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Line, s.DirX, s.DirY, p.Length, p.Width, p.RepeatWindupTicks);
                    s.Phase = 1;
                    return;
                }
                s.Phase = 3;
                s.Timer = p.RecoveryTicks;
                return;
            case 3:
                ctx.Hold();
                if (--s.Timer > 0) return;
                s.Phase = 0;
                s.Cooldown = p.CooldownTicks;
                return;
        }
    }
}
