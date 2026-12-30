using System;
using Evolve.Core.Content;
using Evolve.Core.Simulation;

namespace Evolve.Core.Weapons;

/// <summary>What a deployable behaviour sees while it runs one deployable.</summary>
public interface IDeployableContext
{
    ContentSet Content { get; }
    int Tick { get; }

    /// <summary>True if a living enemy that proximity can read (not an objective target) is within <paramref name="radius"/> of (x, y).</summary>
    bool EnemyWithin(float x, float y, float radius);

    /// <summary>
    /// Hit every enemy in a circle as the deployable's weapon copy (its owner, slot, weapon and extra flag);
    /// <paramref name="aimed"/> = the hits count as hand-aimed. Returns how many were hit.
    /// </summary>
    int Burst(in DeployableState d, float x, float y, float radius, bool aimed, float damageScale = 1f, float coreRadius = 0f, int coreExtraStacks = 0);

    /// <summary>A friendly zone from the deployable's weapon copy (damage per tick scales with its tier); the copy keeps at most <paramref name="cap"/>.</summary>
    void Cloud(in DeployableState d, float x, float y, float radius, float seconds, float damagePerTick, int cap);

    /// <summary>Drag every enemy in sight within <paramref name="radius"/> up to <paramref name="distance"/> toward (x, y); the push rules hold.</summary>
    void Gather(in DeployableState d, float x, float y, float radius, float distance);

    /// <summary>Where a living enemy is; false once it's gone.</summary>
    bool EnemyAt(int enemyId, out float x, out float y);

    /// <summary>An enemy in sight within <paramref name="range"/>: the one with the fewest leeches of this weapon copy, then the nearest; -1 if none.</summary>
    int LeechHost(in DeployableState d, float x, float y, float range);

    /// <summary>Hit one enemy as the deployable's weapon copy (a leech's bite): an ordinary, not hand-aimed weapon hit.</summary>
    void Bite(in DeployableState d, int enemyId, float damageScale);

    /// <summary>The nearest open point to (x, y) in the arena (walls pushed out by <paramref name="margin"/>).</summary>
    (float X, float Y) Resolve(float x, float y, float margin);

    /// <summary>One tick of a small drone or turret with its kind's gun (<see cref="DroneDef"/>): move, aim, shoot.</summary>
    void RunDrone(ref DeployableState d) { }
}

/// <summary>
/// How one kind of deployable behaves (N1 Issue 7, ADR-0003 §5 plug-in pattern): referenced from
/// <c>registries/deployables.json</c> as <c>"use": "deploy/&lt;name&gt;"</c>. Kinds that reuse a behaviour with their own
/// presentation key and lifetime are data only; a new behaviour is one class registered with
/// <see cref="Effects.PluginRegistry.AddDeployable"/>. Same contract as other plug-ins: deterministic, no state of its own.
/// </summary>
public interface IDeployableBehaviour
{
    /// <summary><c>deploy/&lt;name&gt;</c>.</summary>
    string Id { get; }

    /// <summary>Takes an ID from the world's deployable counter when placed (mines).</summary>
    bool UsesIds { get; }

    /// <summary>Stays out between waves (drones follow their owner); other kinds despawn with no effect at wave end.</summary>
    bool KeptBetweenWaves { get; }

    /// <summary>Copied by extra shots (Hydra Gland) when a hand-aimed shot spawned it (lobs).</summary>
    bool CopiedByExtraShots { get; }

    /// <summary>Goes off early through <c>verb/detonate-deployables</c> (mines).</summary>
    bool Detonates { get; }

    /// <summary>Counts as a drone out (<c>count/drones-out</c>).</summary>
    bool IsDrone => false;

    /// <summary>Its kind must bring a gun (<see cref="DeployableKindDef.Drone"/>).</summary>
    bool NeedsGun => false;

    /// <summary>One tick. Return false when it's done: the store removes it, then calls <see cref="End"/>.</summary>
    bool Update(ref DeployableState d, IDeployableContext ctx);

    /// <summary>It finished (landed, triggered): its effect, after it left the store.</summary>
    void End(in DeployableState d, IDeployableContext ctx);

    /// <summary>Set off early (<see cref="Detonates"/>), after it left the store: root hits, not hand-aimed.</summary>
    void Detonate(in DeployableState d, IDeployableContext ctx);

    /// <summary>Turn a copy of a spawned deployable into an extra shot rotated by (cos, sin), at <paramref name="share"/> of the damage.</summary>
    void MakeExtra(ref DeployableState copy, float cos, float sin, float share, IDeployableContext ctx);

    /// <summary>Mix the fields that matter for the world hash.</summary>
    void MixHash(ref ulong h, in DeployableState d);
}

/// <summary>Defaults for behaviours: never copied or detonated, nothing at the end.</summary>
public abstract class DeployableBehaviour : IDeployableBehaviour
{
    public abstract string Id { get; }
    public virtual bool UsesIds => false;
    public virtual bool KeptBetweenWaves => false;
    public virtual bool CopiedByExtraShots => false;
    public virtual bool Detonates => false;
    public virtual bool IsDrone => false;
    public virtual bool NeedsGun => false;
    public abstract bool Update(ref DeployableState d, IDeployableContext ctx);
    public virtual void End(in DeployableState d, IDeployableContext ctx) { }
    public virtual void Detonate(in DeployableState d, IDeployableContext ctx) { }
    public virtual void MakeExtra(ref DeployableState copy, float cos, float sin, float share, IDeployableContext ctx) { }
    public abstract void MixHash(ref ulong h, in DeployableState d);
}

/// <summary>What a lob does when it lands.</summary>
public sealed record LobLanding(float BurstRadius, float DamageScale, float CoreRadius, int CoreExtraStacks, float CloudRadius = 0f, float CloudSeconds = 0f, float CloudDamagePerTick = 0f, int CloudCap = 0,
                                float GatherRadius = 0f, float Gather = 0f);

/// <summary>
/// <c>deploy/lob</c> (Cryo Grenade, Spore Pod): flies over everything from (FromX, FromY) to (X, Y) in
/// <see cref="DeployableState.Duration"/> ticks, then bursts (statuses, core bonus) or leaves a cloud
/// (<see cref="DeployableState.Data"/> is its <see cref="LobLanding"/>).
/// </summary>
public sealed class LobDeployable : DeployableBehaviour
{
    public const string BehaviourId = "deploy/lob";
    public override string Id => BehaviourId;
    public override bool CopiedByExtraShots => true;

    public override bool Update(ref DeployableState d, IDeployableContext ctx)
    {
        d.Elapsed++;
        return d.Elapsed < d.Duration;
    }

    public override void End(in DeployableState d, IDeployableContext ctx)
    {
        var landing = (LobLanding)d.Data!;
        if (landing.GatherRadius > 0f) ctx.Gather(d, d.X, d.Y, landing.GatherRadius, landing.Gather);
        if (landing.CloudRadius > 0f)
        {
            // The cloud scales with the weapon's tier like every other hit (BUG-0011: it used the T1 value at every tier).
            ctx.Cloud(d, d.X, d.Y, landing.CloudRadius, landing.CloudSeconds, landing.CloudDamagePerTick, landing.CloudCap);
            return;
        }
        ctx.Burst(d, d.X, d.Y, landing.BurstRadius, d.Aimed, landing.DamageScale, landing.CoreRadius, landing.CoreExtraStacks);
    }

    public override void MakeExtra(ref DeployableState copy, float cos, float sin, float share, IDeployableContext ctx)
    {
        float vx = copy.X - copy.FromX, vy = copy.Y - copy.FromY;
        (copy.X, copy.Y) = ctx.Resolve(copy.FromX + vx * cos - vy * sin, copy.FromY + vx * sin + vy * cos, 0.1f);
        copy.Elapsed = 0;
        copy.Extra = true;
        // No unique effects: no core bonus, no cloud; the burst at a share of the damage.
        var landing = (LobLanding)copy.Data!;
        copy.Data = landing with { DamageScale = landing.DamageScale * share, CoreRadius = 0f, CoreExtraStacks = 0, CloudRadius = 0f, GatherRadius = 0f };
    }

    public override void MixHash(ref ulong h, in DeployableState d)
    {
        DeployableHash.Mix(ref h, d.X);
        DeployableHash.Mix(ref h, d.Y);
        DeployableHash.Mix(ref h, d.Elapsed);
    }
}

/// <summary><c>deploy/mine</c> (Cryo Mine Layer): arms, then bursts when an enemy comes within its trigger radius.</summary>
public sealed class MineDeployable : DeployableBehaviour
{
    public const string BehaviourId = "deploy/mine";
    public override string Id => BehaviourId;
    public override bool UsesIds => true;
    public override bool Detonates => true;

    public override bool Update(ref DeployableState d, IDeployableContext ctx)
    {
        if (d.ArmTicks > 0)
        {
            d.ArmTicks--;
            return true;
        }
        return !ctx.EnemyWithin(d.X, d.Y, d.TriggerRadius);
    }

    // G16: a hand-placed mine bursts as hand-aimed.
    public override void End(in DeployableState d, IDeployableContext ctx) => ctx.Burst(d, d.X, d.Y, d.BurstRadius, d.Aimed);

    public override void Detonate(in DeployableState d, IDeployableContext ctx) => ctx.Burst(d, d.X, d.Y, d.BurstRadius, aimed: false); // root hits, like a trigger

    public override void MixHash(ref ulong h, in DeployableState d)
    {
        DeployableHash.Mix(ref h, d.X);
        DeployableHash.Mix(ref h, d.ArmTicks);
        if (d.Aimed) DeployableHash.Mix(ref h, 1);
    }
}

/// <summary>
/// <c>deploy/drone</c> (Attack Drone): one per weapon copy, kept between waves; the delivery moves it alongside the owner
/// and fires from it (<see cref="IWeaponContext.Drone"/>). It re-forms at its owner on a new arena.
/// </summary>
public sealed class DroneDeployable : DeployableBehaviour
{
    public const string BehaviourId = "deploy/drone";
    public override string Id => BehaviourId;
    public override bool IsDrone => true;
    public override bool KeptBetweenWaves => true;

    public override bool Update(ref DeployableState d, IDeployableContext ctx) => true;

    public override void MixHash(ref ulong h, in DeployableState d)
    {
        DeployableHash.Mix(ref h, d.CopyKey);
        DeployableHash.Mix(ref h, d.X);
        DeployableHash.Mix(ref h, d.Y);
    }
}

/// <summary>
/// <c>deploy/guard-drone</c> (Hive, Swarm Host; Q-220): a small drone that belongs to a player, circles them and shoots with its
/// kind's gun. The <c>drones</c> stat keeps some out for good; the ones from <c>verb/spawn-drone</c> leave when their time is up.
/// </summary>
public class GuardDroneDeployable : DeployableBehaviour
{
    public override string Id => "deploy/guard-drone";
    public override bool KeptBetweenWaves => true;
    public override bool IsDrone => true;
    public override bool NeedsGun => true;

    public override bool Update(ref DeployableState d, IDeployableContext ctx)
    {
        ctx.RunDrone(ref d);
        return true;
    }

    public override void MixHash(ref ulong h, in DeployableState d)
    {
        DeployableHash.Mix(ref h, d.CopyKey);
        DeployableHash.Mix(ref h, d.X);
        DeployableHash.Mix(ref h, d.Y);
        DeployableHash.Mix(ref h, d.Elapsed);
    }
}

/// <summary><c>deploy/pod-turret</c> (Drop Pods; Q-220): the same gun, standing where it was put. Not a drone for "drones out", and gone at wave end.</summary>
public sealed class PodTurretDeployable : GuardDroneDeployable
{
    public override string Id => "deploy/pod-turret";
    public override bool KeptBetweenWaves => false;
    public override bool IsDrone => false;
}

/// <summary>
/// <c>deploy/turret</c> (Auto-Turret, Tesla Tower): one per weapon copy, planted by its delivery
/// (<see cref="IWeaponContext.Turret"/>). It counts down its set-up and stays put; it leaves at wave end.
/// </summary>
public sealed class TurretDeployable : DeployableBehaviour
{
    public const string BehaviourId = "deploy/turret";
    public override string Id => BehaviourId;

    public override bool Update(ref DeployableState d, IDeployableContext ctx)
    {
        if (d.ArmTicks > 0) d.ArmTicks--;
        return true;
    }

    public override void MixHash(ref ulong h, in DeployableState d)
    {
        DeployableHash.Mix(ref h, d.CopyKey);
        DeployableHash.Mix(ref h, d.X);
        DeployableHash.Mix(ref h, d.Y);
        DeployableHash.Mix(ref h, d.ArmTicks);
    }
}

/// <summary>
/// <c>deploy/leech</c> (Leech Swarm, Leech Nest, Parasite): flies at its host (<see cref="DeployableState.Target"/>), bites it
/// every <see cref="LeechParams.BiteTicks"/>, and jumps to another when it dies. With none in reach it waits where it fell
/// until its life runs out. <see cref="DeployableState.Data"/> is its <see cref="LeechParams"/>.
/// </summary>
public sealed class LeechDeployable : DeployableBehaviour
{
    public const string BehaviourId = "deploy/leech";
    private const int LookTicks = 10;
    public override string Id => BehaviourId;

    /// <summary>Point a leech at a host: it flies there from where it is.</summary>
    internal static void Jump(ref DeployableState d, int host, float hx, float hy)
    {
        float dx = hx - d.X, dy = hy - d.Y;
        (d.Target, d.FromX, d.FromY, d.Elapsed) = (host, d.X, d.Y, 0);
        d.Duration = Math.Max(4, (int)MathF.Round(SimMath.Sqrt(dx * dx + dy * dy) / ((LeechParams)d.Data!).Speed * SimConstants.TickRate));
        d.ArmTicks = 0;
    }

    public override bool Update(ref DeployableState d, IDeployableContext ctx)
    {
        var p = (LeechParams)d.Data!;
        if (d.ArmTicks > 0) d.ArmTicks--;
        if (d.Target < 0 || !ctx.EnemyAt(d.Target, out float hx, out float hy))
        {
            if (d.Target >= 0) (d.Target, d.ArmTicks) = (-1, 0);
            if (d.ArmTicks > 0) return true;
            int host = ctx.LeechHost(d, d.X, d.Y, p.HopRange);
            if (host >= 0 && ctx.EnemyAt(host, out hx, out hy)) Jump(ref d, host, hx, hy);
            else d.ArmTicks = LookTicks;
            return true;
        }
        if (d.Elapsed < d.Duration)
        {
            float t = ++d.Elapsed / (float)d.Duration;
            (d.X, d.Y) = (d.FromX + (hx - d.FromX) * t, d.FromY + (hy - d.FromY) * t);
            return true;
        }
        (d.X, d.Y) = (hx, hy);
        if (d.ArmTicks > 0) return true;
        d.ArmTicks = p.BiteTicks;
        ctx.Bite(d, d.Target, p.DamageScale);
        return true;
    }

    public override void MixHash(ref ulong h, in DeployableState d)
    {
        DeployableHash.Mix(ref h, d.CopyKey);
        DeployableHash.Mix(ref h, d.X);
        DeployableHash.Mix(ref h, d.Y);
        DeployableHash.Mix(ref h, d.Target);
        DeployableHash.Mix(ref h, d.ArmTicks);
    }
}

/// <summary><c>deploy/fuse</c> (Backdraft): a charge that burns down and bursts, whether or not anyone is there.</summary>
public sealed class FuseDeployable : DeployableBehaviour
{
    public const string BehaviourId = "deploy/fuse";
    public override string Id => BehaviourId;

    public override bool Update(ref DeployableState d, IDeployableContext ctx) => ++d.Elapsed < d.Duration;

    public override void End(in DeployableState d, IDeployableContext ctx) => ctx.Burst(d, d.X, d.Y, d.BurstRadius, d.Aimed);

    public override void MixHash(ref ulong h, in DeployableState d)
    {
        DeployableHash.Mix(ref h, d.X);
        DeployableHash.Mix(ref h, d.Y);
        DeployableHash.Mix(ref h, d.Elapsed);
    }
}
