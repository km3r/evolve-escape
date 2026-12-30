using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Weapons;

/// <summary>What a weapon delivery sees: one weapon in one player's loadout, this tick.</summary>
public interface IWeaponContext
{
    /// <summary>A continuous delivery finished a cycle that hit something (one saw revolution); fired cycles are counted for you.</summary>
    void Cycle();
    ContentSet Content { get; }
    int Tick { get; }
    int Owner { get; }
    /// <summary>Index into <see cref="ContentSet.WeaponList"/>.</summary>
    int Weapon { get; }
    float X { get; }
    float Y { get; }
    /// <summary>Range after the range stat.</summary>
    float Range { get; }
    /// <summary>True when this shot is hand-aimed (aimed weapon, not on fallback): unique effects apply.</summary>
    bool ByHand { get; }
    /// <summary>
    /// True when this shot is an aimed weapon's idle fallback (N1 Issue 23): the plain shot. Never for autos, hybrids,
    /// a hybrid's auto part, landings or continuous parts, so <c>ByHand</c> = false alone doesn't mean fallback.
    /// </summary>
    bool OnFallback { get; }
    /// <summary>The enemy the auto aim points at this shot (on fallback: the fallback lock), or -1.</summary>
    int TargetEnemy { get; }
    /// <summary>The direction to fire: the hand aim when <see cref="ByHand"/>, else toward the auto target (if any).</summary>
    float AimX { get; }
    float AimY { get; }
    ref Pcg32 Random { get; }

    /// <summary>Nearest living enemy within <paramref name="range"/> with a clear shot; false if none.</summary>
    bool NearestEnemy(float range, out int enemyId, out float x, out float y);

    /// <summary>True if a straight shot from the player to (x, y) crosses no wall that stops shots (the clear-shot test of <see cref="NearestEnemies"/>).</summary>
    bool ClearShot(float x, float y);

    /// <summary>Where an enemy is (for aiming from somewhere other than the player).</summary>
    (float X, float Y) EnemyPosition(int enemyId);

    /// <summary>Up to <paramref name="count"/> nearest enemies within range with a clear shot from (x, y), nearest first.</summary>
    IReadOnlyList<int> NearestEnemies(float x, float y, float range, int count);

    /// <summary>A standard projectile from the player along a direction (weapon speed and range), piercing <paramref name="pierce"/> extra enemies.</summary>
    void Projectile(float dirX, float dirY, int pierce = 0, float fromX = float.NaN, float fromY = float.NaN);

    /// <summary>
    /// Hit one enemy with this weapon (the full damage formula), from the player or from (<paramref name="fromX"/>,
    /// <paramref name="fromY"/>: where its arc is drawn from, e.g. a planted turret). Returns the damage dealt to HP.
    /// </summary>
    float HitEnemy(int enemyId, float damageScale = 1f, int extraStatusStacks = 0, float fromX = float.NaN, float fromY = float.NaN);

    /// <summary>
    /// Hit enemies on a line from the player, nearest first, stopping at walls. Each one hit is then pulled up to
    /// <paramref name="pull"/> units toward the player, never closer than <paramref name="pullTo"/>. Returns how many were hit.
    /// </summary>
    int HitLine(float dirX, float dirY, float length, float width, int maxTargets, float damageScale = 1f, float pull = 0f, float pullTo = 0f);

    /// <summary>Hit enemies in a cone from the player (clear shot each), nearest first, and push each along the aim. Returns how many.</summary>
    int HitCone(float dirX, float dirY, float range, float halfAngleRadians, int maxTargets, float damageScale = 1f, float knockback = 0f);

    /// <summary>Push an enemy straight away from the player (elites half as far, bosses and anchored enemies not at all).</summary>
    void Push(int enemyId, float distance);

    /// <summary>Hit every enemy within a circle; those within <paramref name="coreRadius"/> get <paramref name="coreExtraStacks"/> more status stacks.</summary>
    int HitCircle(float x, float y, float radius, float damageScale = 1f, float coreRadius = 0f, int coreExtraStacks = 0);

    /// <summary>
    /// Lob to a point (ignores walls and enemies in flight); on landing either bursts or leaves a cloud. <paramref name="kind"/>
    /// is a <c>deploy/lob</c> kind from <c>registries/deployables.json</c> (null = the first such kind).
    /// </summary>
    void Lob(float targetX, float targetY, float speed, LobLanding landing, string? kind = null);

    /// <summary>A friendly zone from this weapon (its element applies per tick); this weapon copy keeps at most <paramref name="cap"/>.</summary>
    void Zone(float x, float y, float radius, float seconds, float damagePerTick, int cap, int intervalTicks = 0);

    /// <summary>Place a mine (a <c>deploy/mine</c> kind; null = the first); this weapon copy keeps at most <paramref name="cap"/> of that kind (the oldest goes).</summary>
    void PlaceMine(float x, float y, int armTicks, float triggerRadius, float burstRadius, int cap, string? kind = null);

    /// <summary>This weapon copy's drone position (a <c>deploy/drone</c> kind; null = the first; it follows the owner), creating it if needed.</summary>
    (float X, float Y) Drone(float orbitRadius, string? kind = null);

    /// <summary>
    /// This weapon copy's planted turret (a <c>deploy/turret</c> kind; null = the first): planted at the player when it isn't
    /// out, and again once the player is more than <paramref name="leash"/> away. False while it sets up (<paramref name="setUpTicks"/>).
    /// </summary>
    bool Turret(float leash, int setUpTicks, string? kind, out float x, out float y);

    /// <summary>
    /// Send a leech (a <c>deploy/leech</c> kind) from (<paramref name="x"/>, <paramref name="y"/>) at the enemy within
    /// <paramref name="range"/> that carries the fewest of this copy's leeches. False with no enemy, or with its cap out.
    /// </summary>
    bool Leech(LeechParams leech, float x, float y, float range);

    /// <summary>A charge on the floor (a <c>deploy/fuse</c> kind) that bursts after <paramref name="ticks"/>, whoever is near.</summary>
    void Fuse(float x, float y, int ticks, float burstRadius, string? kind = null);

    /// <summary>Turn the turret to face a direction (presentation; the shot itself is <see cref="Projectile"/> or <see cref="HitEnemy"/>).</summary>
    void FaceTurret(float dirX, float dirY, string? kind = null);

    /// <summary>This weapon's attacks per second after the attack-speed stat (orbits spin at this rate).</summary>
    float AttackRate { get; }

    /// <summary>A presentation point for the client (an orbiting saw); no gameplay effect.</summary>
    void Marker(float x, float y);

    /// <summary>Per-weapon-copy memory a delivery may use (e.g. which enemy a saw hit this spin). Keyed by any int.</summary>
    int LastHitTick(int enemyId);
    void SetLastHitTick(int enemyId, int tick);
}

/// <summary>
/// How a weapon attacks (ADR-0003 §5 plug-in pattern): referenced from weapon data as
/// <c>"delivery": { "use": "delivery/beam", "params": { ... } }</c>. <see cref="Fire"/> runs when the weapon's cooldown is
/// up (return false when there was nothing to fire at, so it stays ready); <see cref="Tick"/> runs every tick (orbits).
/// Same contract as other plug-ins: deterministic, no state, the world only through the context.
/// </summary>
public interface IWeaponDelivery
{
    /// <summary><c>delivery/&lt;name&gt;</c>.</summary>
    string Id { get; }
    Type ParamsType { get; }
    void Validate(object parameters, ParamValidation validation);
    bool Fire(object parameters, IWeaponContext context);
    void Tick(object parameters, IWeaponContext context);
}

// IWeaponContext.Cycle(): continuous deliveries (orbits) call it once per revolution that hit something, so mechanics
// that count weapon cycles (the heat gauge, interactions.md §5.11 G06) see them. Fired cycles are counted by the world.

public abstract class WeaponDelivery<TParams> : IWeaponDelivery where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);
    void IWeaponDelivery.Validate(object parameters, ParamValidation validation) => Validate((TParams)parameters, validation);
    bool IWeaponDelivery.Fire(object parameters, IWeaponContext context) => Fire((TParams)parameters, context);
    void IWeaponDelivery.Tick(object parameters, IWeaponContext context) => Tick((TParams)parameters, context);
    protected virtual void Validate(TParams parameters, ParamValidation validation) { }
    protected abstract bool Fire(TParams parameters, IWeaponContext context);
    protected virtual void Tick(TParams parameters, IWeaponContext context) { }
}

public sealed record CompiledDelivery(IWeaponDelivery Delivery, object Params);

// ---------------------------------------------------------------- the slice's deliveries

public sealed record ProjectileParams
{
    public int Pierce { get; init; }
    /// <summary>Projectiles per shot, in a fan (Viper: 3).</summary>
    public int Count { get; init; } = 1;
    /// <summary>Degrees between two of them.</summary>
    public float SpreadDegrees { get; init; } = 8f;
}

/// <summary><c>delivery/projectile</c>: a projectile along the aim (the default when a weapon names no delivery).</summary>
public sealed class ProjectileDelivery : WeaponDelivery<ProjectileParams>
{
    public override string Id => "delivery/projectile";

    protected override void Validate(ProjectileParams p, ParamValidation v)
    {
        if (p.Count is < 1 or > 9) v.Error("count", "must be 1-9");
        if (p.SpreadDegrees is not (>= 0f and <= 45f)) v.Error("spreadDegrees", "must be 0-45");
    }

    protected override bool Fire(ProjectileParams p, IWeaponContext ctx)
    {
        if (ctx.AimX == 0f && ctx.AimY == 0f) return false;
        if (p.Count == 1)
        {
            ctx.Projectile(ctx.AimX, ctx.AimY, p.Pierce);
            return true;
        }
        for (int i = 0; i < p.Count; i++)
        {
            float a = (i - (p.Count - 1) * 0.5f) * p.SpreadDegrees * MathF.PI / 180f, cos = SimMath.Cos(a), sin = SimMath.Sin(a);
            ctx.Projectile(ctx.AimX * cos - ctx.AimY * sin, ctx.AimX * sin + ctx.AimY * cos, p.Pierce);
        }
        return true;
    }
}

public sealed record BeamParams
{
    public float Width { get; init; } = 0.4f;
    /// <summary>Extra enemies a hand-aimed (charged) beam passes through.</summary>
    public int ChargedPierce { get; init; } = 5;
    public float ChargedDamageScale { get; init; } = 1f;
    /// <summary>Pierce on fallback (uncharged).</summary>
    public int UnchargedPierce { get; init; }
    /// <summary>Hand-aimed: units each enemy hit is pulled toward the player (Frost Harpoon). 0 = none; 0.5 or more interrupts a wind-up.</summary>
    public float Pull { get; init; }
    /// <summary>A pull stops this far from the player.</summary>
    public float PullTo { get; init; } = 1.8f;
}

/// <summary><c>delivery/beam</c> (Railgun): an instant line to the range or the first wall; charged (hand-aimed) shots pierce.</summary>
public sealed class BeamDelivery : WeaponDelivery<BeamParams>
{
    public override string Id => "delivery/beam";

    protected override void Validate(BeamParams p, ParamValidation v)
    {
        if (p.Pull is not (>= 0f and <= 12f)) v.Error("pull", "must be 0-12");
        if (p.PullTo is not (>= 0.5f and <= 6f)) v.Error("pullTo", "must be 0.5-6");
    }

    protected override bool Fire(BeamParams p, IWeaponContext ctx)
    {
        if (ctx.AimX == 0f && ctx.AimY == 0f) return false;
        int targets = 1 + (ctx.ByHand ? p.ChargedPierce : p.UnchargedPierce);
        ctx.HitLine(ctx.AimX, ctx.AimY, ctx.Range, p.Width, targets, ctx.ByHand ? p.ChargedDamageScale : 1f, ctx.ByHand ? p.Pull : 0f, p.PullTo);
        return true;
    }
}

public sealed record LobParams
{
    public float Speed { get; init; } = 14f;
    public float MinRange { get; init; } = 3f;
    public float BurstRadius { get; init; } = 2.2f;
    /// <summary>Hand-aimed lobs give enemies within this radius extra status stacks (the flash-freeze core).</summary>
    public float CoreRadius { get; init; }
    public int CoreExtraStacks { get; init; }
    /// <summary>0 = a burst; otherwise the landing leaves a cloud (Spore Pod) instead.</summary>
    public float CloudRadius { get; init; }
    public float CloudSeconds { get; init; } = 3.5f;
    public float CloudDamagePerTick { get; init; } = 4f;
    public int CloudCap { get; init; } = 3;
    /// <summary>Hand-aimed: where it lands, every enemy within this is dragged toward the middle before the burst (Gravity Gun). 0 = none.</summary>
    public float GatherRadius { get; init; }
    /// <summary>The most units it drags one; the push rules hold (elites half, bosses and anchored enemies stay).</summary>
    public float Gather { get; init; } = 4f;
    /// <summary>
    /// N1 Issue 23: on fallback the target must be in line of sight (the clear-shot test); lob over cover is a hand
    /// effect. False = keep lobbing at the fallback lock after it moves behind cover.
    /// </summary>
    public bool FallbackNeedsSight { get; init; } = true;
    /// <summary>The deployable kind it throws (N1 Issue 7): any <c>deploy/lob</c> kind in <c>registries/deployables.json</c>.</summary>
    public string Kind { get; init; } = "deployable/lob";
}

/// <summary><c>delivery/lob</c> (Cryo Grenade, Spore Pod): arcs over cover to the aim point (or the auto target) and bursts or leaves a cloud.</summary>
public sealed class LobDelivery : WeaponDelivery<LobParams>
{
    public override string Id => "delivery/lob";

    protected override void Validate(LobParams p, ParamValidation v)
    {
        if (!v.HasDeployable(p.Kind, LobDeployable.BehaviourId)) v.Error("kind", $"'{p.Kind}' is not a {LobDeployable.BehaviourId} kind (registries/deployables.json)");
        if (p.GatherRadius is not (>= 0f and <= 10f)) v.Error("gatherRadius", "must be 0-10");
        if (p.Gather is not (>= 0f and <= 12f)) v.Error("gather", "must be 0-12");
    }

    protected override bool Fire(LobParams p, IWeaponContext ctx)
    {
        float tx, ty;
        if (ctx.ByHand)
        {
            // The aim point: the nearest enemy within 30 degrees of the aim (at least the minimum range), else full range.
            float d = ctx.Range;
            foreach (int id in ctx.NearestEnemies(ctx.X, ctx.Y, ctx.Range, 16))
            {
                (float ex, float ey) = ctx.EnemyPosition(id);
                float vx = ex - ctx.X, vy = ey - ctx.Y, len = SimMath.Sqrt(vx * vx + vy * vy);
                if (len < 1e-4f || (vx * ctx.AimX + vy * ctx.AimY) / len < 0.866f) continue;
                d = len;
                break;
            }
            d = Math.Clamp(d, MathF.Min(p.MinRange, ctx.Range), ctx.Range);
            tx = ctx.X + ctx.AimX * d;
            ty = ctx.Y + ctx.AimY * d;
        }
        else if (ctx.OnFallback)
        {
            // The plain lob (N1 Issue 23): onto the fallback lock's spot; with fallbackNeedsSight only at a target a
            // straight shot could reach (the lock if it still can, else the nearest that can; none = stay ready).
            int id = ctx.TargetEnemy;
            (tx, ty) = id >= 0 ? ctx.EnemyPosition(id) : (0f, 0f);
            if (id < 0 || (p.FallbackNeedsSight && !ctx.ClearShot(tx, ty)))
            {
                IReadOnlyList<int> near = ctx.NearestEnemies(ctx.X, ctx.Y, ctx.Range, 1);
                if (near.Count == 0) return false;
                (tx, ty) = ctx.EnemyPosition(near[0]);
            }
        }
        else if (!ctx.NearestEnemy(ctx.Range, out _, out tx, out ty)) return false;
        bool core = ctx.ByHand && p.CoreRadius > 0f;
        ctx.Lob(tx, ty, p.Speed, new LobLanding(p.BurstRadius, 1f, core ? p.CoreRadius : 0f, core ? p.CoreExtraStacks : 0,
                                                 p.CloudRadius, p.CloudSeconds, p.CloudDamagePerTick, p.CloudCap,
                                                 ctx.ByHand ? p.GatherRadius : 0f, p.Gather), p.Kind);
        return true;
    }
}

public sealed record StrikeParams
{
    /// <summary>Targets per strike (nearest first).</summary>
    public int Targets { get; init; } = 1;
    /// <summary>Units each target is pushed away from the player (Riot Shield). 0 = none; 0.5 or more interrupts a wind-up.</summary>
    public float Knockback { get; init; }
    /// <summary>One weapon copy pushes the same enemy at most once per this many ticks, so it can't hold one in place.</summary>
    public int KnockbackEveryTicks { get; init; } = 120;
}

/// <summary><c>delivery/strike</c> (Cattle Prod, Riot Shield): an instant hit on the nearest enemies within reach, with an optional push.</summary>
public sealed class StrikeDelivery : WeaponDelivery<StrikeParams>
{
    public override string Id => "delivery/strike";

    protected override void Validate(StrikeParams p, ParamValidation v)
    {
        if (p.Targets < 1) v.Error("targets", "must be >= 1");
        if (p.Knockback is not (>= 0f and <= 6f)) v.Error("knockback", "must be 0-6");
        if (p.KnockbackEveryTicks < 1) v.Error("knockbackEveryTicks", "must be >= 1");
    }

    protected override bool Fire(StrikeParams p, IWeaponContext ctx)
    {
        IReadOnlyList<int> targets = ctx.NearestEnemies(ctx.X, ctx.Y, ctx.Range, p.Targets);
        foreach (int id in targets)
        {
            ctx.HitEnemy(id);
            if (p.Knockback <= 0f || ctx.Tick - ctx.LastHitTick(id) < p.KnockbackEveryTicks) continue;
            ctx.SetLastHitTick(id, ctx.Tick);
            ctx.Push(id, p.Knockback);
        }
        return targets.Count > 0;
    }
}

public sealed record OrbitParams
{
    public int Saws { get; init; } = 2;
    public float Radius { get; init; } = 1.2f;
    public float SawRadius { get; init; } = 0.4f;
    /// <summary>Revolutions per attack-per-second (1 = the weapon's attack rate is its spin rate); capped below.</summary>
    public float RevolutionsPerSecond { get; init; } = 1f;
    public float MaxRevolutionsPerSecond { get; init; } = 2.5f;
}

/// <summary>
/// <c>delivery/orbit</c> (Bone Saw): saws circle the player all the time and hit what they touch, each enemy at most
/// once per saw per revolution. The weapon's attack rate sets the spin (attacks per second = revolutions per second).
/// </summary>
public sealed class OrbitDelivery : WeaponDelivery<OrbitParams>
{
    public override string Id => "delivery/orbit";

    protected override void Validate(OrbitParams p, ParamValidation v)
    {
        if (p.Saws is < 1 or > 8) v.Error("saws", "must be 1-8");
        if (!(p.Radius > 0f) || !(p.SawRadius > 0f)) v.Error("radius", "radii must be > 0");
    }

    protected override bool Fire(OrbitParams p, IWeaponContext ctx) => false; // continuous: see Tick

    protected override void Tick(OrbitParams p, IWeaponContext ctx)
    {
        float rev = Math.Min(MathF.Max(0.1f, ctx.AttackRate * p.RevolutionsPerSecond), p.MaxRevolutionsPerSecond);
        int spinTicks = Math.Max(1, (int)MathF.Round(SimConstants.TickRate / rev));
        float phase = ctx.Tick % spinTicks / (float)spinTicks * MathF.Tau;
        // A revolution that hit something is a weapon cycle (G06); an idle ring is not. Memory key -1 = last hit tick.
        if (ctx.Tick % spinTicks == 0 && ctx.Tick - ctx.LastHitTick(-1) <= spinTicks) ctx.Cycle();
        for (int s = 0; s < p.Saws; s++)
        {
            float a = phase + s * MathF.Tau / p.Saws;
            float sx = ctx.X + SimMath.Cos(a) * p.Radius, sy = ctx.Y + SimMath.Sin(a) * p.Radius;
            ctx.Marker(sx, sy);
            foreach (int id in ctx.NearestEnemies(sx, sy, p.SawRadius + 0.45f, 8))
            {
                int key = id * 8 + s;
                if (ctx.Tick - ctx.LastHitTick(key) < spinTicks) continue; // once per saw per revolution
                ctx.SetLastHitTick(key, ctx.Tick);
                ctx.SetLastHitTick(-1, ctx.Tick);
                ctx.HitEnemy(id);
            }
        }
    }
}

public sealed record ConeParams
{
    public float HalfAngleDegrees { get; init; } = 25f;
    /// <summary>Enemies a pulse can hit (pierce + 1).</summary>
    public int Targets { get; init; } = 3;
    /// <summary>Hand-aimed pulses leave a friendly pool at the far end (Acid Sprayer); 0 = none.</summary>
    public float PoolRadius { get; init; }
    public float PoolSeconds { get; init; } = 3.5f;
    public float PoolDamagePerTick { get; init; } = 2.5f;
    public int PoolCap { get; init; } = 3;
    /// <summary>Drop a pool every this many pulses.</summary>
    public int PoolEvery { get; init; } = 10;
    /// <summary>N1 Issue 23: on fallback (aimed weapon, not by hand) the pulse is a narrow jet at the lock: this half-angle…</summary>
    public float FallbackHalfAngleDegrees { get; init; } = 6f;
    /// <summary>…and at most this many targets, instead of <see cref="HalfAngleDegrees"/> / <see cref="Targets"/>. The wide spray needs the hand.</summary>
    public int FallbackTargets { get; init; } = 1;
    /// <summary>Units each enemy hit is pushed along the aim (Sledge: a lane). 0 = none; 0.5 or more interrupts a wind-up.</summary>
    public float Knockback { get; init; }
    /// <summary>The same on fallback: the big push needs the hand.</summary>
    public float FallbackKnockback { get; init; }
}

/// <summary><c>delivery/cone</c> (Acid Sprayer, Incinerator, Sledge): each pulse or swing hits the nearest enemies in a cone.</summary>
public sealed class ConeDelivery : WeaponDelivery<ConeParams>
{
    public override string Id => "delivery/cone";

    protected override void Validate(ConeParams p, ParamValidation v)
    {
        if (!(p.HalfAngleDegrees > 0f) || p.HalfAngleDegrees > 90f) v.Error("halfAngleDegrees", "must be > 0 and <= 90");
        if (p.Targets < 1) v.Error("targets", "must be >= 1");
        if (!(p.FallbackHalfAngleDegrees > 0f) || p.FallbackHalfAngleDegrees > 90f) v.Error("fallbackHalfAngleDegrees", "must be > 0 and <= 90");
        if (p.FallbackTargets < 1) v.Error("fallbackTargets", "must be >= 1");
        if (p.Knockback is not (>= 0f and <= 6f) || p.FallbackKnockback is not (>= 0f and <= 6f)) v.Error("knockback", "knockback and fallbackKnockback must be 0-6");
    }

    protected override bool Fire(ConeParams p, IWeaponContext ctx)
    {
        if (ctx.AimX == 0f && ctx.AimY == 0f) return false;
        // N1 Issue 23: the idle fallback fires the plain shot, a narrow jet at the lock; the wide spray needs the hand.
        float half = ctx.OnFallback ? p.FallbackHalfAngleDegrees : p.HalfAngleDegrees;
        int targets = ctx.OnFallback ? p.FallbackTargets : p.Targets;
        ctx.HitCone(ctx.AimX, ctx.AimY, ctx.Range, half * MathF.PI / 180f, targets, knockback: ctx.OnFallback ? p.FallbackKnockback : p.Knockback);
        if (p.PoolRadius > 0f && ctx.ByHand && ctx.Tick % Math.Max(1, p.PoolEvery * 6) < 6)
            ctx.Zone(ctx.X + ctx.AimX * ctx.Range * 0.8f, ctx.Y + ctx.AimY * ctx.Range * 0.8f, p.PoolRadius, p.PoolSeconds, p.PoolDamagePerTick, p.PoolCap);
        return true;
    }
}

public sealed record AuraParams
{
    public int Arcs { get; init; } = 3;
}

/// <summary><c>delivery/aura</c> (Tesla Coil): each pulse arcs to the nearest few enemies in range (walls block arcs).</summary>
public sealed class AuraDelivery : WeaponDelivery<AuraParams>
{
    public override string Id => "delivery/aura";

    protected override bool Fire(AuraParams p, IWeaponContext ctx)
    {
        IReadOnlyList<int> targets = ctx.NearestEnemies(ctx.X, ctx.Y, ctx.Range, p.Arcs);
        foreach (int id in targets) ctx.HitEnemy(id);
        return targets.Count > 0;
    }
}

public sealed record SummonParams
{
    public float OrbitRadius { get; init; } = 1.8f;
    /// <summary>The deployable kind it keeps out (N1 Issue 7): any <c>deploy/drone</c> kind.</summary>
    public string Kind { get; init; } = "deployable/drone";
}

/// <summary><c>delivery/summon</c> (Attack Drone): a drone follows the owner and shoots the nearest enemy from where it is.</summary>
public sealed class SummonDelivery : WeaponDelivery<SummonParams>
{
    public override string Id => "delivery/summon";

    protected override void Validate(SummonParams p, ParamValidation v)
    {
        if (!v.HasDeployable(p.Kind, DroneDeployable.BehaviourId)) v.Error("kind", $"'{p.Kind}' is not a {DroneDeployable.BehaviourId} kind (registries/deployables.json)");
    }

    protected override bool Fire(SummonParams p, IWeaponContext ctx)
    {
        (float dx, float dy) = ctx.Drone(p.OrbitRadius, p.Kind);
        IReadOnlyList<int> near = ctx.NearestEnemies(dx, dy, ctx.Range, 1);
        if (near.Count == 0) return false;
        (float ex, float ey) = ctx.EnemyPosition(near[0]);
        float vx = ex - dx, vy = ey - dy, len = SimMath.Sqrt(vx * vx + vy * vy);
        if (len < 1e-4f) return false;
        ctx.Projectile(vx / len, vy / len, 0, dx, dy);
        return true;
    }

    protected override void Tick(SummonParams p, IWeaponContext ctx) => ctx.Drone(p.OrbitRadius, p.Kind); // keep it alongside
}

public sealed record MineParams
{
    public int ArmTicks { get; init; } = 30;
    public float TriggerRadius { get; init; } = 0.8f;
    public float BurstRadius { get; init; } = 1.6f;
    public int Cap { get; init; } = 4;
    /// <summary>The deployable kind it places (N1 Issue 7): any <c>deploy/mine</c> kind.</summary>
    public string Kind { get; init; } = "deployable/mine";
}

/// <summary><c>delivery/mine</c> (Cryo Mine Layer): places a mine in an enemy's path; it arms, then bursts when an enemy steps near.</summary>
public sealed class MineDelivery : WeaponDelivery<MineParams>
{
    public override string Id => "delivery/mine";

    protected override void Validate(MineParams p, ParamValidation v)
    {
        if (!v.HasDeployable(p.Kind, MineDeployable.BehaviourId)) v.Error("kind", $"'{p.Kind}' is not a {MineDeployable.BehaviourId} kind (registries/deployables.json)");
    }

    protected override bool Fire(MineParams p, IWeaponContext ctx)
    {
        if (!ctx.NearestEnemy(ctx.Range, out _, out float ex, out float ey)) return false;
        // Between the player and the enemy, a little ahead of the enemy's path.
        float mx = ctx.X + (ex - ctx.X) * 0.6f, my = ctx.Y + (ey - ctx.Y) * 0.6f;
        ctx.PlaceMine(mx, my, p.ArmTicks, p.TriggerRadius, p.BurstRadius, p.Cap, p.Kind);
        return true;
    }
}

public sealed record TurretParams
{
    /// <summary>It is planted again once its owner is further away than this.</summary>
    public float Leash { get; init; } = 8f;
    /// <summary>Ticks it needs to set up each time it is planted; it doesn't fire meanwhile.</summary>
    public int SetUpTicks { get; init; } = 30;
    /// <summary>0 = it shoots at the nearest enemy; otherwise it zaps this many of the nearest at once (Tesla Tower).</summary>
    public int Arcs { get; init; }
    /// <summary>Set: it sends leeches instead of shooting (Leech Nest).</summary>
    public LeechParams? Hatch { get; init; }
    /// <summary>Extra enemies each of its shots passes through.</summary>
    public int Pierce { get; init; }
    /// <summary>The deployable kind it plants: any <c>deploy/turret</c> kind.</summary>
    public string Kind { get; init; } = "deployable/turret";
}

/// <summary>
/// <c>delivery/turret</c> (Auto-Turret, Tesla Tower): one gun per weapon copy, planted where its owner stands. It holds that
/// spot and fires from it (range counts from the turret) until its owner has moved on, then it is planted again.
/// </summary>
public sealed class TurretDelivery : WeaponDelivery<TurretParams>
{
    public override string Id => "delivery/turret";

    protected override void Validate(TurretParams p, ParamValidation v)
    {
        if (!(p.Leash >= 2f)) v.Error("leash", "must be >= 2");
        if (p.SetUpTicks < 0) v.Error("setUpTicks", "must be >= 0");
        if (p.Arcs is < 0 or > 12) v.Error("arcs", "must be 0-12");
        if (p.Pierce < 0) v.Error("pierce", "must be >= 0");
        p.Hatch?.Check(v, "hatch.");
        if (!v.HasDeployable(p.Kind, TurretDeployable.BehaviourId)) v.Error("kind", $"'{p.Kind}' is not a {TurretDeployable.BehaviourId} kind (registries/deployables.json)");
    }

    protected override bool Fire(TurretParams p, IWeaponContext ctx)
    {
        if (!ctx.Turret(p.Leash, p.SetUpTicks, p.Kind, out float x, out float y)) return false;
        if (p.Hatch != null) return ctx.Leech(p.Hatch, x, y, ctx.Range);
        IReadOnlyList<int> near = ctx.NearestEnemies(x, y, ctx.Range, Math.Max(1, p.Arcs));
        if (near.Count == 0) return false;
        (float ex, float ey) = ctx.EnemyPosition(near[0]);
        float vx = ex - x, vy = ey - y, len = SimMath.Sqrt(vx * vx + vy * vy);
        (vx, vy) = len < 1e-4f ? (1f, 0f) : (vx / len, vy / len);
        ctx.FaceTurret(vx, vy, p.Kind);
        if (p.Arcs == 0) ctx.Projectile(vx, vy, p.Pierce, x, y);
        else
            foreach (int id in near) ctx.HitEnemy(id, fromX: x, fromY: y);
        return true;
    }

    protected override void Tick(TurretParams p, IWeaponContext ctx) => ctx.Turret(p.Leash, p.SetUpTicks, p.Kind, out _, out _); // plant it, or follow the owner
}

/// <summary>One leech: how long it lives, how often it bites and how far it jumps (Leech Swarm, Leech Nest, Parasite).</summary>
public sealed record LeechParams
{
    public int BiteTicks { get; init; } = 30;
    /// <summary>A bite's share of the weapon's damage (Parasite's leeches bite harder than its needles).</summary>
    public float DamageScale { get; init; } = 1f;
    public float LifeSeconds { get; init; } = 4f;
    /// <summary>When its host dies it jumps to another enemy within this, or waits on the floor for one.</summary>
    public float HopRange { get; init; } = 4f;
    public float Speed { get; init; } = 12f;
    /// <summary>The most of them one weapon copy has out.</summary>
    public int Cap { get; init; } = 8;
    /// <summary>The deployable kind: any <c>deploy/leech</c> kind.</summary>
    public string Kind { get; init; } = "deployable/leech";

    internal void Check(ParamValidation v, string at = "")
    {
        if (BiteTicks < 6) v.Error(at + "biteTicks", "must be >= 6");
        if (!(DamageScale > 0f)) v.Error(at + "damageScale", "must be > 0");
        if (!(LifeSeconds > 0f)) v.Error(at + "lifeSeconds", "must be > 0");
        if (HopRange < 0f) v.Error(at + "hopRange", "must be >= 0");
        if (!(Speed > 0f)) v.Error(at + "speed", "must be > 0");
        if (Cap is < 1 or > 16) v.Error(at + "cap", "must be 1-16");
        if (!v.HasDeployable(Kind, LeechDeployable.BehaviourId)) v.Error(at + "kind", $"'{Kind}' is not a {LeechDeployable.BehaviourId} kind (registries/deployables.json)");
    }
}

/// <summary><c>delivery/leech</c> (Leech Swarm): each shot is a leech that jumps on an enemy in range, bites on its own and moves on when it dies.</summary>
public sealed class LeechDelivery : WeaponDelivery<LeechParams>
{
    public override string Id => "delivery/leech";

    protected override void Validate(LeechParams p, ParamValidation v) => p.Check(v);

    protected override bool Fire(LeechParams p, IWeaponContext ctx) => ctx.Leech(p, ctx.X, ctx.Y, ctx.Range);
}

public sealed record TrailParams
{
    public float Radius { get; init; } = 1.4f;
    /// <summary>A cloud at the player's feet each shot: how long it stays, its damage per zone tick, and how many one copy keeps.</summary>
    public float Seconds { get; init; } = 4f;
    public float DamagePerTick { get; init; } = 4f;
    public int Cap { get; init; } = 10;
    /// <summary>Above 0: no cloud but a charge that bursts after this many ticks for the weapon's damage (Backdraft).</summary>
    public int BurstAfterTicks { get; init; }
    public string Kind { get; init; } = "deployable/fuse";
}

/// <summary><c>delivery/trail</c> (Fumigator, Backdraft): leaves something where its owner walks, while an enemy is within its range.</summary>
public sealed class TrailDelivery : WeaponDelivery<TrailParams>
{
    public override string Id => "delivery/trail";

    protected override void Validate(TrailParams p, ParamValidation v)
    {
        if (!(p.Radius > 0f)) v.Error("radius", "must be > 0");
        if (!(p.Seconds > 0f)) v.Error("seconds", "must be > 0");
        if (p.Cap is < 1 or > 16) v.Error("cap", "must be 1-16");
        if (p.BurstAfterTicks < 0) v.Error("burstAfterTicks", "must be >= 0");
        if (p.BurstAfterTicks > 0 && !v.HasDeployable(p.Kind, FuseDeployable.BehaviourId)) v.Error("kind", $"'{p.Kind}' is not a {FuseDeployable.BehaviourId} kind (registries/deployables.json)");
    }

    protected override bool Fire(TrailParams p, IWeaponContext ctx)
    {
        if (!ctx.NearestEnemy(ctx.Range, out _, out _, out _)) return false;
        if (p.BurstAfterTicks > 0) ctx.Fuse(ctx.X, ctx.Y, p.BurstAfterTicks, p.Radius, p.Kind);
        else ctx.Zone(ctx.X, ctx.Y, p.Radius, p.Seconds, p.DamagePerTick, p.Cap);
        return true;
    }
}
