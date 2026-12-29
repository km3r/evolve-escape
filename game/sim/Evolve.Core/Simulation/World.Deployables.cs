using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Effects;

namespace Evolve.Core.Simulation;

/// <summary>
/// N1 Issue 7: the generic deployable store's world side. Deliveries place deployables of a kind (lob, mine, drone, or an
/// add-on's kind from <c>registries/deployables.json</c>); the kind's behaviour plug-in runs them through
/// <see cref="Weapons.IDeployableContext"/>.
/// </summary>
public sealed partial class World
{
    /// <summary>The kind to place: <paramref name="id"/> if it runs on <paramref name="behaviour"/>, else the first kind that does.</summary>
    internal int DeployKind(string? id, string behaviour)
    {
        IReadOnlyList<DeployableKind> kinds = _content.DeployableKinds;
        if (id != null)
        {
            int k = _content.DeployableIndex(id);
            if (k >= 0 && kinds[k].Behaviour.Id == behaviour) return k;
        }
        for (int k = 0; k < kinds.Count; k++)
            if (kinds[k].Behaviour.Id == behaviour) return k;
        throw new InvalidOperationException($"no deployable kind runs on '{behaviour}' (registries/deployables.json)");
    }

    /// <summary>verb/detonate-deployables: the event weapon's (or its auto part's) detonatable deployables near the event burst now.</summary>
    internal int DetonateDeployables(in EffectEvent cause, float radius, bool onlyArmed)
    {
        int owner = cause.Source, weapon = cause.Weapon;
        if (owner < 0 || weapon < 0) return 0;
        int part = _content.WeaponList[weapon].AutoPart is string partId ? _content.WeaponIndex(partId) : -1;
        int n = 0;
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            Weapons.IDeployableBehaviour behaviour = _content.DeployableKinds[k].Behaviour;
            if (!behaviour.Detonates) continue;
            List<DeployableState> bucket = _deployables.Bucket(k);
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                if (i >= bucket.Count) continue;
                DeployableState d = bucket[i];
                if (d.Owner != owner || (d.Weapon != weapon && d.Weapon != part)) continue;
                if (onlyArmed && d.ArmTicks > 0) continue;
                float dx = d.X - cause.X, dy = d.Y - cause.Y;
                if (dx * dx + dy * dy > radius * radius) continue;
                bucket.RemoveAt(i);
                behaviour.Detonate(d, _deployRunner);
                n++;
            }
        }
        return n;
    }

    /// <summary>Tests: place an armed (or arming) mine of the first mine kind for a player's loadout slot.</summary>
    internal void AddMineForTest(int owner, int slot, string weaponId, float x, float y, int armTicks = 0, float trigger = 0.9f, float burst = 1.8f) =>
        _deployables.Add(new DeployableState { Kind = DeployKind(null, Weapons.MineDeployable.BehaviourId), Owner = owner, Weapon = _content.WeaponIndex(weaponId),
                                               Slot = slot, X = x, Y = y, ArmTicks = armTicks, TriggerRadius = trigger, BurstRadius = burst });

    /// <summary>Mines out, every kind that runs on <c>deploy/mine</c>.</summary>
    internal int MineCount
    {
        get
        {
            int n = 0;
            for (int k = 0; k < _deployables.KindCount; k++)
                if (_content.DeployableKinds[k].Behaviour.Id == Weapons.MineDeployable.BehaviourId) n += _deployables.Of(k).Length;
            return n;
        }
    }

    internal bool MineAt(float x, float y)
    {
        for (int k = 0; k < _deployables.KindCount; k++)
        {
            if (_content.DeployableKinds[k].Behaviour.Id != Weapons.MineDeployable.BehaviourId) continue;
            foreach (DeployableState d in _deployables.Of(k))
                if (MathF.Abs(d.X - x) < 0.01f && MathF.Abs(d.Y - y) < 0.01f) return true;
        }
        return false;
    }

    /// <summary>The world as deployable behaviours see it.</summary>
    private sealed class DeployRunner(World world) : Weapons.IDeployableContext
    {
        public ContentSet Content => world._content;
        public int Tick => world.Tick;

        public bool EnemyWithin(float x, float y, float radius)
        {
            foreach (EnemyState e in world._enemies)
            {
                if (e.Away) continue;
                float dx = e.X - x, dy = e.Y - y;
                if (dx * dx + dy * dy <= radius * radius && !world.IsObjectiveTarget(e)) return true; // proximity reads enemies
            }
            return false;
        }

        public int Burst(in DeployableState d, float x, float y, float radius, bool aimed, float damageScale = 1f, float coreRadius = 0f, int coreExtraStacks = 0)
        {
            world._weaponRunner.Begin(d.Owner, d.Slot, d.Weapon, 0f, aimed, 0f, 0f);
            world._weaponRunner.Extra = d.Extra;
            return world._weaponRunner.HitCircle(x, y, radius, damageScale, coreRadius, coreExtraStacks);
        }

        public void Cloud(in DeployableState d, float x, float y, float radius, float seconds, float damagePerTick, int cap) =>
            world.AddWeaponZone(d.Owner, d.Weapon, x, y, radius, seconds, damagePerTick * world.TierDamage(d.Owner, d.Slot), cap, d.Slot, d.Aimed);

        public (float X, float Y) Resolve(float x, float y, float margin) => world._arena.Resolve(x, y, margin);

        public void RunDrone(ref DeployableState d) => world.RunDrone(ref d);
    }
}
